using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class MapCheck
{
    const string Sample = "Assets/Scenes/SampleScene.unity";
    const string Bazar = "Assets/Scenes/ShankhariBazar.unity";

    [MenuItem("Crosscurrent/Validate Maps")]
    public static void Validate()
    {
        try
        {
            foreach (var path in new[] { Sample, Bazar })
                if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path))
                    throw new InvalidOperationException($"[MapCheck] Missing or disabled in build: {path}");

            CheckMap(Sample);
            CheckMap(Bazar);
        }
        finally
        {
            if (SceneManager.GetActiveScene().path != Sample) Open(Sample);
        }
        Debug.Log("[MapCheck] Both maps passed and SampleScene is loaded.");
    }

    static void Open(string path)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("[MapCheck] Save unsaved scenes before validating.");
        var scene = EditorSceneManager.OpenScene(path);
        if (!scene.IsValid() || scene.path != path)
            throw new InvalidOperationException($"[MapCheck] Could not load {path}");
    }

    static void CheckMap(string path)
    {
        Open(path);
        void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException($"[MapCheck] {path}: {message}");
        }

        var arena = GameObject.Find("Arena");
        Require(arena && arena.transform.Find("Market"), "Missing Arena/Market");
        Require((arena.transform.Find("Ghat") != null) == (path == Sample), "Ghat belongs only in SampleScene");
        Physics.SyncTransforms();

        void CheckCover(Vector3 feet, float radius, string label)
        {
            var bottom = feet + Vector3.up * radius;
            var top = feet + Vector3.up * (2f - radius);
            foreach (var hit in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
                Require(!hit.transform.IsChildOf(arena.transform) || hit.name == "Floor",
                    $"{label} at {feet} overlaps {hit.name}");
        }

        var player = GameObject.FindWithTag("Player");
        Require(player, "Missing player");
        var position = player.transform.position;
        CheckCover(position, 0.4f, "Player");
        Require(NavMesh.SamplePosition(position, out var target, 0.25f, NavMesh.AllAreas),
            $"Player off NavMesh at {position}");

        var route = new NavMeshPath();
        int count = 0;
        foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>())
        {
            using var data = new SerializedObject(spawner);
            var points = data.FindProperty("spawnPoints");
            Require(points != null && points.arraySize > 0, $"{spawner.name} has no spawnPoints");
            for (int i = 0; i < points.arraySize; i++)
            {
                var label = $"{spawner.name}.spawnPoints[{i}]";
                var point = points.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                Require(point, $"{label} unassigned");
                CheckCover(point.position, 0.5f, label);
                Require(NavMesh.SamplePosition(point.position, out var spawn, 2f, NavMesh.AllAreas),
                    $"{label} off NavMesh at {point.position}");
                CheckCover(spawn.position, 0.5f, label);
                Require(NavMesh.CalculatePath(spawn.position, target.position, NavMesh.AllAreas, route)
                    && route.status == NavMeshPathStatus.PathComplete, $"{label} cannot reach player");
                count++;
            }
        }
        Require(count > 0, "Missing enemy spawner");
        Debug.Log($"[MapCheck] {path} passed. Player {position}, {count} clear and reachable spawns.");
    }
}
