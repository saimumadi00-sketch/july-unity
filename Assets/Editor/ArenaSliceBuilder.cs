using System;
using System.Linq;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using Object = UnityEngine.Object;

// Rebuild the two playable Dhaka maps, preserving unrelated scene roots.
// Menu: Crosscurrent/Build Arena Slice, Crosscurrent/Validate Arena Slice.
// Batch: -executeMethod ArenaSliceBuilder.BuildBatch / ArenaSliceBuilder.ValidateBatch
public static class ArenaSliceBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string MatDir = "Assets/Materials/Arena";
    const string EnemyPrefabPath = "Assets/Prefabs/Enemies/Enemy.prefab";
    const string RangedPrefabPath = "Assets/Prefabs/Enemies/RangedEnemy.prefab";
    const string BazarPath = "Assets/Scenes/ShankhariBazar.unity";
    static readonly string[] OwnedRoots = { "Arena", "Player", "Player Camera", "Game", "Spawner", "EventSystem" };

    // Codex-owned types, looked up by name so this file compiles before they exist.
    static Type CodexType(string name) => TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.Name == name);

    [MenuItem("Crosscurrent/Build Arena Slice")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildMap(ScenePath);
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(BazarPath) && !AssetDatabase.CopyAsset(ScenePath, BazarPath))
            throw new Exception("Could not initialize Shankhari Bazar");
        BuildMap(BazarPath);
        EditorSceneManager.OpenScene(ScenePath);
    }

    static void BuildMap(string path)
    {
        bool bazar = path == BazarPath;
        var scene = EditorSceneManager.OpenScene(path);
        var navPath = $"Assets/Scenes/{scene.name}/NavMesh-Arena.asset";
        foreach (var root in scene.GetRootGameObjects())
            if (OwnedRoots.Contains(root.name)) Object.DestroyImmediate(root);

        var floorMat = Mat("Floor", Color.white);
        floorMat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Dhaka3D/Asphalt.png");
        floorMat.mainTextureScale = new Vector2(4, 4);
        floorMat.SetFloat("_Smoothness", 0.86f);
        floorMat.SetFloat("_SmoothnessTextureChannel", 1);
        floorMat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        var wallMat = Mat("Wall", new Color32(255, 212, 96, 255));
        var paint = Mat("Dhaka", Color.white);
        paint.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Dhaka3D/Palette.png");
        var shops = Mat("Shankhari", Color.white, true);
        shops.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Dhaka3D/Shankhari.png");
        var river = Mat("Sadarghat", Color.white, true);
        river.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Dhaka3D/Sadarghat.png");

        // Arena: 40x40 floor, perimeter walls, cover pillars. NavMesh is baked from these children only.
        var arena = new GameObject("Arena");
        Block("Floor", arena, new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), floorMat);
        Block("Wall N", arena, new Vector3(0, 1.5f, 20.5f), new Vector3(42, 3, 1), wallMat);
        Block("Wall S", arena, new Vector3(0, 1.5f, -20.5f), new Vector3(42, 3, 1), wallMat);
        Block("Wall E", arena, new Vector3(20.5f, 1.5f, 0), new Vector3(1, 3, 40), wallMat);
        Block("Wall W", arena, new Vector3(-20.5f, 1.5f, 0), new Vector3(1, 3, 40), wallMat);
        foreach (Transform part in arena.transform)
            if (part.name.StartsWith("Wall ")) part.GetComponent<Renderer>().enabled = false;
        Model("Road", arena.transform, paint, Vector3.zero);
        if (bazar) ShankhariLayout.Build(arena.transform, paint, shops, river);
        else SadarghatLayout.Build(arena.transform, paint, shops, river);

        var surface = arena.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(navPath));
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);

        var sun = Object.FindAnyObjectByType<Light>();
        if (sun)
        {
            sun.transform.rotation = Quaternion.Euler(38, 132, 0);
            sun.color = new Color32(255, 231, 196, 255);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.84f;
            sun.shadowBias = 0.12f;
            sun.shadowNormalBias = 0.16f;
            RenderSettings.sun = sun;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color32(177, 203, 214, 255);
        RenderSettings.ambientEquatorColor = new Color32(141, 158, 174, 255);
        RenderSettings.ambientGroundColor = new Color32(110, 101, 97, 255);

        // Player: CharacterController root with feet at origin; visual + weapon children without colliders.
        var player = new GameObject("Player") { tag = "Player" };
        var cc = player.AddComponent<CharacterController>();
        cc.center = Vector3.up; cc.height = 2f; cc.radius = 0.4f;
        Model("Runner", player.transform, paint, Vector3.up).name = "Body";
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
        var lens = mainCam.GetComponent<Camera>();
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = new Color32(186, 208, 215, 255);
        UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(lens).renderPostProcessing = false;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = lens.backgroundColor;
        RenderSettings.fogStartDistance = 17;
        RenderSettings.fogEndDistance = 96;
        if (!mainCam.GetComponent<CinemachineBrain>()) mainCam.AddComponent<CinemachineBrain>();
        var vcam = new GameObject("Player Camera");
        var cm = vcam.AddComponent<CinemachineCamera>();
        cm.Follow = camTarget;
        var orbit = vcam.AddComponent<CinemachineOrbitalFollow>();
        orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
        orbit.Radius = 6f;
        orbit.VerticalAxis.Value = orbit.VerticalAxis.Center = 5f;
        cm.Lens.FieldOfView = 50f;
        vcam.AddComponent<CinemachineRotationComposer>();
        var obstruction = vcam.AddComponent<CinemachineDeoccluder>();
        obstruction.IgnoreTag = "Player";
        obstruction.AvoidObstacles.Enabled = true;
        obstruction.AvoidObstacles.CameraRadius = 0.22f;
        var axes = vcam.AddComponent<CinemachineInputAxisController>();
        axes.SynchronizeControllers();
        // In an interactive Editor SynchronizeControllers can leave the actions null (it finds Cinemachine's
        // default asset only in batch). Fall back to the project's own actions.
        var refs = AssetDatabase.LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions").OfType<InputActionReference>().ToArray();
        foreach (var c in axes.Controllers)
            if (c.Input.InputAction == null)
                c.Input.InputAction = refs.FirstOrDefault(r => r.name == (c.Name.StartsWith("Look") ? "Player/Look" : "UI/ScrollWheel"));
        EditorUtility.SetDirty(axes);

        var enemyPrefab = EnemyPrefab("Enemy", EnemyPrefabPath, paint, 100f, 3.2f, "EnemyAI");
        var rangedPrefab = CodexType("RangedEnemyAI") != null
            ? EnemyPrefab("RangedEnemy", RangedPrefabPath, paint, 60f, 3.6f, "RangedEnemyAI") : null;

        var spawner = new GameObject("Spawner");
        var points = (bazar ? ShankhariLayout.Spawns : SadarghatLayout.Spawns)
            .Select((p, i) => { var t = new GameObject($"Spawn {i + 1}").transform; t.SetParent(spawner.transform, false); t.position = p; return t; })
            .ToArray();
        var spawnerComp = AddIfExists(spawner, "EnemySpawner");
        if (spawnerComp)
        {
            var so = new SerializedObject(spawnerComp);
            so.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            var ranged = so.FindProperty("rangedPrefab");
            if (ranged != null) ranged.objectReferenceValue = rangedPrefab;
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
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ValidateMap(ScenePath);
        ValidateMap(BazarPath);
        MapCheck.Validate();
    }

    static void ValidateMap(string path)
    {
        EditorSceneManager.OpenScene(path);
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
        Check(player && player.transform.Find("Body")?.GetComponent<MeshFilter>()?.sharedMesh == ArtMesh("Runner"), "missing Runner mesh");
        foreach (var name in new[] { "Market", "Wires", "Road" })
        {
            var mesh = ArtMesh(name);
            var art = GameObject.Find("Arena").GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.sharedMesh == mesh);
            Check(art &&
                art.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, $"missing {name} model or artwork");
        }

        Check(Camera.main && Camera.main.GetComponent<CinemachineBrain>(), "Main Camera missing CinemachineBrain");
        var vcam = Object.FindAnyObjectByType<CinemachineCamera>();
        Check(vcam && vcam.Follow, "CinemachineCamera missing or has no Follow target");
        var axes = vcam ? vcam.GetComponent<CinemachineInputAxisController>() : null;
        Check(axes && axes.Controllers.Count > 0 && axes.Controllers.All(c => c.Input.InputAction != null), "camera input axes have no InputAction");

        Check(NavMesh.SamplePosition(Vector3.zero, out _, 2f, NavMesh.AllAreas), "no NavMesh at arena centre");


        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        Check(prefab, "enemy prefab missing");
        if (prefab) { Need<NavMeshAgent>(prefab); Need<Health>(prefab); Need<EnemyAI>(prefab); Need<Collider>(prefab); Has(prefab, "EnemyHitFlash"); }

        var spawner = GameObject.Find("Spawner");
        if (Has(spawner, "EnemySpawner"))
        {
            var so = new SerializedObject(spawner.GetComponent(CodexType("EnemySpawner")));
            Check(so.FindProperty("enemyPrefab")?.objectReferenceValue == prefab, "EnemySpawner.enemyPrefab not the Enemy prefab");
            var arr = so.FindProperty("spawnPoints");
            var rangedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangedPrefabPath);
            Check(rangedPrefab, "ranged enemy prefab missing");
            if (rangedPrefab) { Need<NavMeshAgent>(rangedPrefab); Need<Health>(rangedPrefab); Need<Collider>(rangedPrefab); Has(rangedPrefab, "RangedEnemyAI"); Has(rangedPrefab, "EnemyHitFlash"); }
            Check(so.FindProperty("rangedPrefab")?.objectReferenceValue == rangedPrefab, "EnemySpawner.rangedPrefab not the RangedEnemy prefab");
            Check(arr != null && arr.arraySize > 0 && Enumerable.Range(0, arr.arraySize).All(i => arr.GetArrayElementAtIndex(i).objectReferenceValue), "EnemySpawner.spawnPoints empty or has nulls");
        }

        var game = GameObject.Find("Game");
        Need<GameManager>(game); Has(game, "GameHud");
        Check(Object.FindAnyObjectByType<EventSystem>() && Object.FindAnyObjectByType<InputSystemUIInputModule>(), "EventSystem with InputSystemUIInputModule missing");

        if (errors.Count > 0) throw new Exception("[ArenaSlice] Validation FAILED:\n- " + string.Join("\n- ", errors));
        Debug.Log("[ArenaSlice] Validation passed.");
    }

    public static void BuildBatch() => Build();
    public static void ValidateBatch() => Validate();

    static Mesh ArtMesh(string model) =>
        AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Dhaka3D/{model}.obj")
        ?? throw new Exception($"Missing Dhaka model {model}");

    public static Transform Model(string model, Transform parent, Material paint, Vector3 position)
    {
        var go = new GameObject(model, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var scale = parent.lossyScale;
        go.transform.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
        go.GetComponent<MeshFilter>().sharedMesh = ArtMesh(model);
        go.GetComponent<MeshRenderer>().sharedMaterial = paint;
        return go.transform;
    }

    public static Material Mat(string name, Color color, bool unlit = false)
    {
        System.IO.Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        if (!unlit) mat.SetFloat("_Smoothness", 0.19f);
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static GameObject Block(string name, GameObject parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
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

    // Capsule enemy with collider, NavMeshAgent, Health(maxHp), the given AI and the hit flash, saved as a prefab.
    static GameObject EnemyPrefab(string name, string path, Material mat, float maxHp, float speed, string ai)
    {
        var enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        enemy.name = name;
        enemy.GetComponent<MeshFilter>().sharedMesh = ArtMesh(name == "Enemy" ? "Bruiser" : "Scout");
        enemy.GetComponent<Renderer>().sharedMaterial = mat;
        var agent = enemy.AddComponent<NavMeshAgent>();
        agent.baseOffset = 1f; agent.height = 2f; agent.radius = 0.5f; agent.speed = speed;
        var so = new SerializedObject(enemy.AddComponent<Health>());
        so.FindProperty("max").floatValue = maxHp;
        so.ApplyModifiedPropertiesWithoutUndo();
        AddIfExists(enemy, ai);
        AddIfExists(enemy, "EnemyHitFlash");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        var prefab = PrefabUtility.SaveAsPrefabAsset(enemy, path);
        Object.DestroyImmediate(enemy);
        return prefab;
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
