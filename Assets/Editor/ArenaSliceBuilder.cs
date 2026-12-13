using System;
using System.Linq;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Object = UnityEngine.Object;

// Builds the "Arena slice" into SampleScene (idempotent: rerun replaces what it made), and validates it.
// Menu: Crosscurrent/Build Arena Slice, Crosscurrent/Validate Arena Slice.
// Batch: -executeMethod ArenaSliceBuilder.BuildBatch / ArenaSliceBuilder.ValidateBatch
public static class ArenaSliceBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string MatDir = "Assets/Materials/Arena";
    const string EnemyPrefabPath = "Assets/Prefabs/Enemies/Enemy.prefab";
    const string NavMeshPath = "Assets/Scenes/SampleScene/NavMesh-Arena.asset";
    static readonly string[] OwnedRoots = { "Arena", "Player", "Player Camera", "Game", "Spawner", "EventSystem" };

    // Codex-owned types, looked up by name so this file compiles before they exist.
    static Type CodexType(string name) => TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == name);

    [MenuItem("Crosscurrent/Build Arena Slice")]
    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (var root in scene.GetRootGameObjects())
            if (OwnedRoots.Contains(root.name)) Object.DestroyImmediate(root);

        var floorMat = Mat("Floor", new Color32(46, 52, 64, 255));
        var wallMat = Mat("Wall", new Color32(88, 84, 100, 255));
        var playerMat = Mat("Player", new Color32(94, 228, 195, 255));
        var enemyMat = Mat("Enemy", new Color32(255, 108, 82, 255));

        // Arena: 40x40 floor, perimeter walls, cover pillars. NavMesh is baked from these children only.
        var arena = new GameObject("Arena");
        Block("Floor", arena, new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), floorMat);
        Block("Wall N", arena, new Vector3(0, 1.5f, 20.5f), new Vector3(42, 3, 1), wallMat);
        Block("Wall S", arena, new Vector3(0, 1.5f, -20.5f), new Vector3(42, 3, 1), wallMat);
        Block("Wall E", arena, new Vector3(20.5f, 1.5f, 0), new Vector3(1, 3, 40), wallMat);
        Block("Wall W", arena, new Vector3(-20.5f, 1.5f, 0), new Vector3(1, 3, 40), wallMat);
        foreach (var p in new[] { new Vector3(7, 0, 7), new Vector3(-7, 0, 7), new Vector3(7, 0, -7), new Vector3(-7, 0, -7), new Vector3(0, 0, 12), new Vector3(0, 0, -12) })
            Block("Pillar", arena, p + Vector3.up * 1.5f, new Vector3(2, 3, 2), wallMat);

        var surface = arena.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(NavMeshPath));
        AssetDatabase.DeleteAsset(NavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);

        // Player: CharacterController root with feet at origin; visual + weapon children without colliders.
        var player = new GameObject("Player") { tag = "Player" };
        var cc = player.AddComponent<CharacterController>();
        cc.center = Vector3.up; cc.height = 2f; cc.radius = 0.4f;
        Visual(PrimitiveType.Capsule, "Body", player.transform, Vector3.up, Vector3.one, playerMat);
        var weapon = new GameObject("Weapon").transform;
        weapon.SetParent(player.transform, false);
        weapon.localPosition = new Vector3(0, 1.1f, 0.2f);
        Visual(PrimitiveType.Cube, "Blade", weapon, new Vector3(0, 0, 0.7f), new Vector3(0.08f, 0.08f, 1.1f), wallMat);
        var camTarget = new GameObject("Camera Target").transform;
        camTarget.SetParent(player.transform, false);
        camTarget.localPosition = Vector3.up * 1.6f;
        player.AddComponent<Health>();
        player.AddComponent<PlayerController>();
        var combat = player.AddComponent<PlayerCombat>();
        SetRef(combat, "weapon", weapon);
        AddIfExists(player, "PlayerHealthBar");

        // Camera: Brain on Main Camera, orbiting CinemachineCamera driven by the Look action.
        var mainCam = Camera.main ? Camera.main.gameObject : new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
        if (!mainCam.GetComponent<CinemachineBrain>()) mainCam.AddComponent<CinemachineBrain>();
        var vcam = new GameObject("Player Camera");
        var cm = vcam.AddComponent<CinemachineCamera>();
        cm.Follow = camTarget;
        var orbit = vcam.AddComponent<CinemachineOrbitalFollow>();
        orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
        orbit.Radius = 6f;
        vcam.AddComponent<CinemachineRotationComposer>();
        var axes = vcam.AddComponent<CinemachineInputAxisController>();
        axes.SynchronizeControllers();

        // Enemy prefab.
        var enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        enemy.name = "Enemy";
        enemy.GetComponent<Renderer>().sharedMaterial = enemyMat;
        var agent = enemy.AddComponent<NavMeshAgent>();
        agent.baseOffset = 1f; agent.height = 2f; agent.radius = 0.5f; agent.speed = 3.2f;
        enemy.AddComponent<Health>();
        enemy.AddComponent<EnemyAI>();
        AddIfExists(enemy, "EnemyHitFlash");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(EnemyPrefabPath));
        var enemyPrefab = PrefabUtility.SaveAsPrefabAsset(enemy, EnemyPrefabPath);
        Object.DestroyImmediate(enemy);

        // Spawner with corner spawn points.
        var spawner = new GameObject("Spawner");
        var points = new[] { new Vector3(16, 0, 16), new Vector3(-16, 0, 16), new Vector3(16, 0, -16), new Vector3(-16, 0, -16) }
            .Select((p, i) => { var t = new GameObject($"Spawn {i + 1}").transform; t.SetParent(spawner.transform, false); t.position = p; return t; })
            .ToArray();
        var spawnerComp = AddIfExists(spawner, "EnemySpawner");
        if (spawnerComp)
        {
            var so = new SerializedObject(spawnerComp);
            so.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            var arr = so.FindProperty("spawnPoints");
            arr.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var game = new GameObject("Game");
        game.AddComponent<GameManager>();
        AddIfExists(game, "GameHud");

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[ArenaSlice] Built.");
    }

    [MenuItem("Crosscurrent/Validate Arena Slice")]
    public static void Validate()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var errors = new System.Collections.Generic.List<string>();
        void Check(bool ok, string msg) { if (!ok) errors.Add(msg); }
        T Need<T>(GameObject go) where T : Component { var c = go ? go.GetComponent<T>() : null; Check(c, $"{(go ? go.name : "?")} missing {typeof(T).Name}"); return c; }
        bool Has(GameObject go, string type) { var t = CodexType(type); bool ok = t != null && go && go.GetComponent(t); Check(ok, $"{(go ? go.name : "?")} missing {type}"); return ok; }

        var player = GameObject.FindWithTag("Player");
        Check(player, "no GameObject tagged Player");
        Need<CharacterController>(player); Need<Health>(player); Need<PlayerController>(player);
        var combat = Need<PlayerCombat>(player);
        if (combat) Check(new SerializedObject(combat).FindProperty("weapon").objectReferenceValue, "PlayerCombat.weapon unassigned");
        Has(player, "PlayerHealthBar");

        Check(Camera.main && Camera.main.GetComponent<CinemachineBrain>(), "Main Camera missing CinemachineBrain");
        var vcam = Object.FindFirstObjectByType<CinemachineCamera>();
        Check(vcam && vcam.Follow, "CinemachineCamera missing or has no Follow target");
        var axes = vcam ? vcam.GetComponent<CinemachineInputAxisController>() : null;
        Check(axes && axes.Controllers.Count > 0 && axes.Controllers.All(c => c.Input.InputAction != null), "camera input axes have no InputAction");

        Check(NavMesh.SamplePosition(Vector3.zero, out _, 2f, NavMesh.AllAreas), "no NavMesh at arena centre");
        Check(NavMesh.SamplePosition(new Vector3(16, 0, 16), out _, 2f, NavMesh.AllAreas), "no NavMesh at spawn point");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        Check(prefab, "enemy prefab missing");
        if (prefab) { Need<NavMeshAgent>(prefab); Need<Health>(prefab); Need<EnemyAI>(prefab); Need<Collider>(prefab); Has(prefab, "EnemyHitFlash"); }

        var spawner = GameObject.Find("Spawner");
        if (Has(spawner, "EnemySpawner"))
        {
            var so = new SerializedObject(spawner.GetComponent(CodexType("EnemySpawner")));
            Check(so.FindProperty("enemyPrefab")?.objectReferenceValue == prefab, "EnemySpawner.enemyPrefab not the Enemy prefab");
            var arr = so.FindProperty("spawnPoints");
            Check(arr != null && arr.arraySize > 0 && Enumerable.Range(0, arr.arraySize).All(i => arr.GetArrayElementAtIndex(i).objectReferenceValue), "EnemySpawner.spawnPoints empty or has nulls");
        }

        var game = GameObject.Find("Game");
        Need<GameManager>(game); Has(game, "GameHud");
        Check(Object.FindFirstObjectByType<EventSystem>() && Object.FindFirstObjectByType<InputSystemUIInputModule>(), "EventSystem with InputSystemUIInputModule missing");

        if (errors.Count > 0) throw new Exception("[ArenaSlice] Validation FAILED:\n- " + string.Join("\n- ", errors));
        Debug.Log("[ArenaSlice] Validation passed.");
    }

    public static void BuildBatch() => Build();
    public static void ValidateBatch() => Validate();

    static Material Mat(string name, Color color)
    {
        System.IO.Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Block(string name, GameObject parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.isStatic = true;
    }

    static void Visual(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // CharacterController is the only player collider
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Component AddIfExists(GameObject go, string typeName)
    {
        var t = CodexType(typeName);
        if (t == null) { Debug.LogWarning($"[ArenaSlice] {typeName} not found yet; rerun Build when it exists."); return null; }
        var existing = go.GetComponent(t); // Unity fake-null: don't use ??
        return existing ? existing : go.AddComponent(t);
    }

    static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
