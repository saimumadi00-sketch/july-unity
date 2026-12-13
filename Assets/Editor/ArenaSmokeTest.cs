using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch play-mode smoke test: -executeMethod ArenaSmokeTest.Run (no -quit). Exits 0 on pass, 1 on fail.
// Survives the play-mode domain reload via SessionState + InitializeOnLoad.
[InitializeOnLoad]
public static class ArenaSmokeTest
{
    const string Key = "ArenaSmokeTest.Active";
    const double Seconds = 15;
    static readonly List<string> problems = new();
    static double start;
    static float playerStartHealth = -1f;
    static bool killedOne;
    static System.Threading.Tasks.Task<GameManager.Progress> cloudLoad;

    static ArenaSmokeTest()
    {
        if (SessionState.GetBool(Key, false)) Hook();
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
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
        var player = GameObject.FindWithTag("Player");
        if (playerStartHealth < 0 && player) playerStartHealth = player.GetComponent<Health>().Current;
        if (!killedOne && EditorApplication.timeSinceStartup - start > 5)
        {
            var victim = Object.FindAnyObjectByType<EnemyAI>();
            if (victim) { victim.GetComponent<Health>().TakeDamage(10000f, null); killedOne = true; }
        }
        if (EditorApplication.timeSinceStartup - start < Seconds) return;

        // Cloud Save round-trip: GameManager saved bestWave on death; read it back from the service.
        if (GameManager.Instance && GameManager.Instance.IsGameOver)
        {
            cloudLoad ??= PlayerSave.LoadAsync<GameManager.Progress>(null);
            if (!cloudLoad.IsCompleted && EditorApplication.timeSinceStartup - start < Seconds + 20) return;
            var saved = cloudLoad.IsCompletedSuccessfully ? cloudLoad.Result : null;
            Debug.Log($"[Smoke] cloud bestWave={(saved != null ? saved.bestWave.ToString() : "none")}");
            if (saved == null || saved.bestWave < 1) problems.Add("Cloud Save round-trip: no bestWave >= 1 read back");
        }

        var game = GameManager.Instance;
        var enemies = Object.FindObjectsByType<EnemyAI>();
        if (!game) problems.Add("no GameManager.Instance");
        else if (game.Wave < 1) problems.Add($"no wave started (Wave={game.Wave})");
        if (enemies.Length == 0 && (!game || game.Kills == 0)) problems.Add("no enemies spawned");
        if (!killedOne) problems.Add("no enemy alive at 5s to kill");
        else if (game && game.Kills < 1) problems.Add("killed an enemy but GameManager.Kills stayed 0");
        float closest = enemies.Length > 0 && player ? enemies.Min(e => Vector3.Distance(e.transform.position, player.transform.position)) : -1f;
        float hp = player ? player.GetComponent<Health>().Current : -1f;

        Debug.Log($"[Smoke] wave={game?.Wave} kills={game?.Kills} enemies={enemies.Length} closestEnemy={closest:F1}m playerHP {playerStartHealth}->{hp} gameOver={game?.IsGameOver}");
        if (enemies.Length > 0 && closest > 20f) problems.Add($"enemies not chasing (closest {closest:F1}m)");

        SessionState.EraseBool(Key);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        foreach (var p in problems) Debug.Log("[Smoke] PROBLEM " + p);
        Debug.Log(problems.Count == 0 ? "[Smoke] PASSED" : $"[Smoke] FAILED ({problems.Count})");
        EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
    }
}
