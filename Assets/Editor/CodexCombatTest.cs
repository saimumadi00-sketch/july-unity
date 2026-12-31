using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// -executeMethod CodexCombatTest.Run (no -quit)
[InitializeOnLoad]
public static class CodexCombatTest
{
    const string Key = "CodexCombatTest.Deadline";
    static float deadline;
    static bool started;
    static string phase = "entering Play Mode";
    static Mouse mouse;
    static Keyboard keyboard;
    static bool settingsSaved;
    static InputSettings.EditorInputBehaviorInPlayMode savedBehavior;
    static InputSettings.BackgroundBehavior savedBackground;

    static CodexCombatTest()
    {
        deadline = SessionState.GetFloat(Key, 0);
        if (deadline > 0) EditorApplication.update += Tick;
    }

    public static void Run()
    {
        // Play Mode keeps statics alive when domain reload is disabled.
        EditorApplication.update -= Tick;
        SessionState.EraseFloat(Key);
        deadline = 0;
        started = false;
        phase = "entering Play Mode";
        mouse = null;
        settingsSaved = false;
        savedBehavior = default;
        savedBackground = default;

        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        deadline = (float)EditorApplication.timeSinceStartup + 90;
        SessionState.SetFloat(Key, deadline);
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup >= deadline) { Finish("90s timeout"); return; }
        if (started || !Application.isPlaying || Time.frameCount < 2) return;
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (!player) return;
        started = true;
        player.StartCoroutine(RunChecks(player));
    }

    static void Finish(string error)
    {
        EditorApplication.update -= Tick;
        SessionState.EraseFloat(Key);
        try { RestoreInput(); }
        catch (System.Exception e) { error += $" Input cleanup failed: {e}"; }
        Debug.Log(error == null ? "[Combat] PASSED" : $"[Combat] FAILED during {phase}: {error}");
        EditorBridge.Finish(error == null ? 0 : 1);
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingPlayMode) RestoreInput();
    }

    static void RestoreInput()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        try
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        }
        finally
        {
            mouse = null;
            if (settingsSaved)
            {
                settingsSaved = false;
                try { InputSystem.settings.editorInputBehaviorInPlayMode = savedBehavior; }
                finally { InputSystem.settings.backgroundBehavior = savedBackground; }
            }
        }
    }

    static IEnumerator RunChecks(PlayerController player)
    {
        var checks = CheckCombat(player);
        while (true)
        {
            try { if (!checks.MoveNext()) break; }
            catch (System.Exception e) { Finish(e.ToString()); yield break; }
            yield return checks.Current;
        }
        Finish(null);
    }

    static void Require(bool ok, string message)
    {
        if (!ok) throw new System.InvalidOperationException(message);
    }

    static GameObject Spawn(string name, Transform player, float distance)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Enemies/{name}.prefab");
        return Object.Instantiate(prefab, player.position + player.forward * distance + Vector3.up,
            Quaternion.LookRotation(-player.forward));
    }

    static IEnumerator CheckCombat(PlayerController player)
    {
        // Keep slow batch frames shorter than the dodge and combo timing margins.
        Time.maximumDeltaTime = 1f / 30f;
        Object.FindAnyObjectByType<EnemySpawner>().gameObject.SetActive(false);
        foreach (var enemy in Object.FindObjectsByType<EnemyAgent>()) Object.Destroy(enemy.gameObject);
        yield return null;
        var hp = player.GetComponent<Health>();
        var body = player.transform;
        float before = hp.Current;
        Require(before > 18, "player needs enough HP for both control hits");

        phase = "melee";
        var melee = Spawn("Enemy", body, 1.4f);
        var ai = melee.GetComponent<EnemyAI>();
        // Observe the actual wind-up deadline without changing AI state.
        var strike = typeof(EnemyAgent).GetField("strikeAt", BindingFlags.Instance | BindingFlags.NonPublic);
        float StrikeAt() => (float)strike.GetValue(ai);
        foreach (bool dodge in new[] { false, true })
        {
            while (StrikeAt() <= 0) yield return null;
            float due = StrikeAt();
            while (Time.time < due - 0.15f) yield return null;
            Require(Time.time < due && StrikeAt() == due, "missed melee wind-up");
            if (dodge) Require(player.TryDodge(body.forward), "TryDodge rejected");
            while (StrikeAt() > 0) yield return null;
            Require(Time.time >= due && player.IsDodging == dodge, "strike cancelled or mistimed");
            Require(Vector3.Distance(body.position + Vector3.up, melee.transform.position) <= 1.8f,
                "player left melee range");
            Debug.Log($"[Combat] melee dodge={dodge} damage={before - hp.Current}");
            Require(before - hp.Current == (dodge ? 0 : 10), "wrong melee damage");
            before = hp.Current;
        }
        Object.Destroy(melee);
        while (player.DodgeCooldown01 > 0) yield return null;

        phase = "ranged";
        var ranged = Spawn("RangedEnemy", body, 8);
        foreach (bool dodge in new[] { false, true })
        {
            EnemyProjectile shot;
            while (!(shot = Object.FindAnyObjectByType<EnemyProjectile>())) yield return null;
            while (shot && Vector3.Distance(shot.transform.position, body.position + Vector3.up) > 3)
                yield return null;
            Require(shot, "projectile vanished before approach");
            if (dodge) Require(player.TryDodge(body.forward), "TryDodge rejected");
            while (shot) yield return null;
            Require(player.IsDodging == dodge, "projectile missed dodge window");
            Debug.Log($"[Combat] projectile dodge={dodge} damage={before - hp.Current}");
            Require(before - hp.Current == (dodge ? 0 : 8), "wrong projectile damage");
            before = hp.Current;
        }
        Object.Destroy(ranged);
        while (player.IsDodging) yield return null;

        phase = "virtual mouse";
        // Batch mode is never focused: by default the mouse is disabled and its input dropped. Ignore focus for the test.
        savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        savedBackground = InputSystem.settings.backgroundBehavior;
        settingsSaved = true;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        mouse = InputSystem.AddDevice<Mouse>();
        InputSystem.EnableDevice(mouse);
        var attack = InputSystem.actions.FindAction("Player/Attack", true);
        var target = Spawn("Enemy", body, 1.5f);
        target.GetComponent<EnemyAI>().enabled = false;
        var health = target.GetComponent<Health>();
        health.SetMax(200);
        yield return null;
        foreach (int expected in new[] { 50, 25, 25, 40 })
        {
            phase = $"attack expecting {expected}";
            before = health.Current;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            Require(attack.IsPressed() && attack.activeControl == mouse.leftButton,
                "virtual mouse press did not reach Player/Attack");
            if (expected == 50)
            {
                yield return new WaitForSeconds(0.48f);
                Require(before - health.Current == 50, "held attack did not deal 50 before release");
            }
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Require(attack.WasReleasedThisFrame(), "virtual mouse release did not reach Player/Attack");
            yield return new WaitForSeconds(expected == 50 ? 1f : 0.32f);
            Debug.Log($"[Combat] expected={expected} damage={before - health.Current}");
            Require(before - health.Current == expected, "wrong attack damage");
        }

        phase = "walk and sprint";
        Object.Destroy(target);
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard);
        var mesh = body.Find("Body").GetComponent<MeshFilter>().sharedMesh;
        var rest = mesh.vertices;
        int foot = System.Array.FindIndex(rest, v => v.y < -0.93f);
        Require(foot >= 0, "Runner has no shoe vertices");
        var vertices = new System.Collections.Generic.List<Vector3>(rest.Length);
        float previous = 0;
        foreach (var state in new[] { new KeyboardState(UnityEngine.InputSystem.Key.S),
            new KeyboardState(UnityEngine.InputSystem.Key.S, UnityEngine.InputSystem.Key.LeftShift) })
        {
            InputSystem.QueueStateEvent(keyboard, state);
            float peak = 0;
            for (float end = Time.time + 0.55f; Time.time < end;)
            {
                yield return null;
                mesh.GetVertices(vertices);
                peak = Mathf.Max(peak, Mathf.Abs(vertices[foot].z - rest[foot].z));
            }
            Debug.Log($"[Combat] stride peak {peak:F2}m");
            Require(peak > previous + 0.1f, "missing walk or longer sprint stride");
            previous = peak;
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return new WaitForSeconds(0.2f);
        Require(mesh.vertices[foot] == rest[foot], "foot did not settle after stopping");
    }
}
