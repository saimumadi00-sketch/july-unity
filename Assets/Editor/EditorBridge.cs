using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Lets an agent without a Unity license (Codex's sandbox) run the project's tests in the user's OPEN Editor.
// Write one allowlisted method name to Temp/EditorBridge/request.txt; the Editor runs it and writes
// Temp/EditorBridge/result.txt ("method=", "exit=", then the [Smoke]/[Combat]/[ArenaSlice] log lines).
// Only the methods in Allowed can run. Tests end via EditorBridge.Finish, which stops Play mode here
// instead of quitting the user's Editor (and still exits when run in batch mode).
[InitializeOnLoad]
public static class EditorBridge
{
    const string Dir = "Temp/EditorBridge";
    const string Request = Dir + "/request.txt";
    const string Result = Dir + "/result.txt";
    const string ActiveKey = "EditorBridge.Active";   // method name while a run is in progress
    const string LogKey = "EditorBridge.Log";         // log lines, survives the Play-mode domain reload

    static readonly Dictionary<string, Action> Allowed = new()
    {
        ["ArenaSliceBuilder.BuildBatch"] = ArenaSliceBuilder.BuildBatch,
        ["ArenaSliceBuilder.ValidateBatch"] = ArenaSliceBuilder.ValidateBatch,
        ["ArenaSmokeTest.Run"] = ArenaSmokeTest.Run,
        ["ArenaSmokeTest.RunBazar"] = ArenaSmokeTest.RunBazar,
        ["CodexCombatTest.Run"] = CodexCombatTest.Run,
        // Imports and recompiles changed scripts, which an unfocused Editor otherwise skips.
        ["AssetDatabase.Refresh"] = () => AssetDatabase.Refresh(),
    };

    public static bool Active => !Application.isBatchMode && SessionState.GetString(ActiveKey, "") != "";

    static EditorBridge()
    {
        if (Application.isBatchMode) return;
        EditorApplication.update += Poll;
        Application.logMessageReceived += Capture;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    // The user stopped Play mid-test: report it, and drop the test's resume state so it can't restart later.
    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode || !Active) return;
        Debug.LogWarning("[EditorBridge] Play mode ended before the test finished");
        Finish(1);
        SessionState.EraseBool("ArenaSmokeTest.Active");
        SessionState.EraseFloat("CodexCombatTest.Deadline");
        EditorUtility.RequestScriptReload(); // detaches the tests' update hooks
    }

    static void Poll()
    {
        if (Active || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
        string method = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        File.Delete(Result);

        if (!Allowed.TryGetValue(method, out var run)) { Write(method, 2, $"refused: '{method}' is not allowlisted"); return; }
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { Write(method, 2, "refused: the open Editor has unsaved scene changes"); return; }

        SessionState.SetString(ActiveKey, method);
        SessionState.SetString(LogKey, "");
        Debug.Log($"[EditorBridge] running {method}");
        try
        {
            run();
            if (!method.EndsWith(".Run")) Finish(0); // Build/Validate are synchronous; tests call Finish themselves
        }
        catch (Exception e)
        {
            Debug.LogError(e.Message);
            Finish(1);
        }
    }

    static void Capture(string msg, string stack, LogType type)
    {
        if (!Active) return;
        if (msg.StartsWith("[") || type is LogType.Error or LogType.Exception)
            SessionState.SetString(LogKey, SessionState.GetString(LogKey, "") + $"{type}: {msg}\n");
    }

    // Tests call this instead of EditorApplication.Exit.
    public static void Finish(int exitCode)
    {
        if (Application.isBatchMode) { EditorApplication.Exit(exitCode); return; }
        if (!Active)
        {
            // Run by hand in an interactive Editor (or a duplicate finish): never quit the user's Editor.
            Debug.Log($"[EditorBridge] test finished with exit={exitCode}");
            EditorApplication.isPlaying = false;
            return;
        }
        try { Write(SessionState.GetString(ActiveKey, ""), exitCode, SessionState.GetString(LogKey, "")); }
        catch (Exception e) { Debug.LogError($"[EditorBridge] could not write result: {e.Message}"); }
        finally
        {
            SessionState.EraseString(ActiveKey);
            EditorApplication.isPlaying = false;
        }
    }

    static void Write(string method, int exitCode, string body)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Result + ".tmp", $"method={method}\nexit={exitCode}\n{body}");
        if (File.Exists(Result)) File.Replace(Result + ".tmp", Result, null);
        else File.Move(Result + ".tmp", Result); // readers never see a partial result
    }
}
