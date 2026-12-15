using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch play-mode smoke test: -executeMethod ArenaSmokeTest.Run (no -quit). Exits 0 on pass, 1 on fail.
// Survives the play-mode domain reload via SessionState + InitializeOnLoad.
// Timeline: 1s real dodge i-frame check; 5s chase check + first kill; then melee enemies are cleared so the
// spawner reaches wave 3 (which must contain a RangedEnemyAI that fires); then the player is killed to test
// game over and the Cloud Save round-trip.
[InitializeOnLoad]
public static class ArenaSmokeTest
{
    const string Key = "ArenaSmokeTest.Active";
    const double Deadline = 45;   // the player is killed by then at the latest
    const float DodgeProbe = 5f;
    static readonly List<string> problems = new();
    static double start;
    static float playerStartHealth = -1f, closestAt5s = -1f, hpBeforeDodge;
    static int dodgePhase; // 0 not started, 1 dodging, 2 done
    static bool killedOne, rangedSeen, projectileSeen, playerKilled;
    static double playerKilledAt;
    static System.Threading.Tasks.Task<GameManager.Progress> cloudLoad;

    static System.Type TypeNamed(string n) => TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == n);

    static ArenaSmokeTest()
    {
        if (SessionState.GetBool(Key, false)) Hook();
    }

    public static void Run() => RunMap("SampleScene");
    public static void RunBazar() => RunMap("ShankhariBazar");

    static void RunMap(string scene)
    {
        EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity");
        // Domain reload is off in this project, so statics survive between runs in one Editor session.
        problems.Clear();
        start = 0; playerStartHealth = -1f; closestAt5s = -1f; hpBeforeDodge = 0f;
        dodgePhase = 0; killedOne = rangedSeen = projectileSeen = playerKilled = false;
        playerKilledAt = 0; cloudLoad = null;
        Application.logMessageReceived -= OnLog; EditorApplication.update -= Tick; // never hook twice
        SessionState.SetBool(Key, true);
        Hook();
        EditorApplication.isPlaying = true;
    }

    static void Hook()
    {
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        if (type is LogType.Error or LogType.Exception or LogType.Assert) problems.Add($"{type}: {msg}");
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (start == 0) start = EditorApplication.timeSinceStartup;
        double t = EditorApplication.timeSinceStartup - start;
        var game = GameManager.Instance;
        var player = GameObject.FindWithTag("Player");
        var health = player ? player.GetComponent<Health>() : null;
        var controller = player ? player.GetComponent<PlayerController>() : null;
        if (playerStartHealth < 0 && health) playerStartHealth = health.Current;

        // Real dodge path: i-frames block a hit while dodging, and clear afterwards.
        if (dodgePhase == 0 && t > 1 && controller && !health.IsDead)
        {
            hpBeforeDodge = health.Current;
            if (!controller.TryDodge(Vector3.zero) || !controller.IsDodging) { problems.Add("TryDodge did not start a dodge"); dodgePhase = 2; }
            else
            {
                health.TakeDamage(DodgeProbe, null);
                if (health.Current != hpBeforeDodge) problems.Add("damage landed during dodge i-frames");
                dodgePhase = 1;
            }
        }
        else if (dodgePhase == 1 && !controller.IsDodging)
        {
            float before = health.Current;
            if (health.Invulnerable) problems.Add("Health.Invulnerable still set after the dodge ended");
            health.TakeDamage(DodgeProbe, null);
            if (health.Current > before - DodgeProbe + 0.01f) problems.Add("damage did not land after the dodge ended");
            dodgePhase = 2;
        }

        var melee = Object.FindObjectsByType<EnemyAI>();
        if (!killedOne && t > 5)
        {
            closestAt5s = melee.Length > 0 && player ? melee.Min(e => Vector3.Distance(e.transform.position, player.transform.position)) : -1f;
            if (melee.Length > 0) { melee[0].GetComponent<Health>().TakeDamage(10000f, null); killedOne = true; }
        }
        // Clear melee so waves advance to 3, where the spawner must mix in a ranged enemy.
        if (killedOne && !playerKilled)
            foreach (var e in melee) e.GetComponent<Health>().TakeDamage(10000f, null);

        var rangedType = TypeNamed("RangedEnemyAI");
        if (rangedType != null && Object.FindAnyObjectByType(rangedType)) rangedSeen = true;
        var projectileType = TypeNamed("EnemyProjectile");
        if (projectileType != null && Object.FindAnyObjectByType(projectileType)) projectileSeen = true;

        if (!playerKilled && health && ((rangedSeen && projectileSeen) || t > Deadline - 10))
        {
            health.TakeDamage(10000f, null);
            playerKilled = true;
            playerKilledAt = t;
        }
        if (!playerKilled || t - playerKilledAt < 2) return;

        // Cloud Save round-trip: GameManager saved bestWave on death; read it back from the service.
        if (game && game.IsGameOver)
        {
            cloudLoad ??= PlayerSave.LoadAsync<GameManager.Progress>(null);
            if (!cloudLoad.IsCompleted && t < Deadline + 20) return;
            var saved = cloudLoad.IsCompletedSuccessfully ? cloudLoad.Result : null;
            Debug.Log($"[Smoke] cloud bestWave={(saved != null ? saved.bestWave.ToString() : "none")}");
            if (saved == null || saved.bestWave < 3) problems.Add("Cloud Save round-trip: no bestWave >= 3 read back");
        }

        if (!game) problems.Add("no GameManager.Instance");
        else
        {
            if (game.Wave < 3) problems.Add($"waves did not reach 3 (Wave={game.Wave})");
            if (!game.IsGameOver) problems.Add("player died but IsGameOver is false");
        }
        if (dodgePhase != 2) problems.Add("dodge check never completed");
        if (!killedOne) problems.Add("no melee enemy alive at 5s");
        else if (game && game.Kills < 1) problems.Add("killed enemies but GameManager.Kills stayed 0");
        if (closestAt5s < 0 || closestAt5s > 20f) problems.Add($"melee enemies not chasing (closest at 5s {closestAt5s:F1}m)");
        if (!rangedSeen) problems.Add("spawner never produced a RangedEnemyAI by wave 3");
        if (!projectileSeen) problems.Add("no EnemyProjectile was ever fired");

        Debug.Log($"[Smoke] wave={game?.Wave} kills={game?.Kills} closestAt5s={closestAt5s:F1}m ranged={rangedSeen} projectile={projectileSeen} playerHP {playerStartHealth}->{health?.Current} gameOver={game?.IsGameOver} t={t:F1}s");

        SessionState.EraseBool(Key);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        foreach (var p in problems) Debug.Log("[Smoke] PROBLEM " + p);
        Debug.Log(problems.Count == 0 ? "[Smoke] PASSED" : $"[Smoke] FAILED ({problems.Count})");
        EditorBridge.Finish(problems.Count == 0 ? 0 : 1);
    }
}
