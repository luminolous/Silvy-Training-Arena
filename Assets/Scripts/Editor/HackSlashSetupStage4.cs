using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stage 4 scene setup: twice-as-big arena with pillars, rebaked NavMesh, bigger waves,
// and the sword buff dropped by enemies instead of the BuffSpawner.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 4 (Arena). Running it again is safe.
public static class HackSlashSetupStage4
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string BuffPrefabPath = "Assets/Prefabs/SwordBuff.prefab";
    private const string NavMeshPath = "Assets/Scenes/MiniGame/NavMesh-Arena.asset";

    // Half the arena's width: the Ground plane is 10 units at scale 1, so scale 4 gives 40 x 40.
    private const float GroundScale = 4f;
    private const float HalfSize = 20f;

    private static readonly Vector3[] PillarPositions =
    {
        new Vector3(8f, 0f, 8f), new Vector3(-8f, 0f, 8f), new Vector3(8f, 0f, -8f), new Vector3(-8f, 0f, -8f),
        new Vector3(0f, 0f, 14f), new Vector3(0f, 0f, -14f), new Vector3(14f, 0f, 0f), new Vector3(-14f, 0f, 0f),
    };

    [MenuItem("Tools/Hack and Slash/Setup Stage 4 (Arena)")]
    private static void SetupStage4()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Exit Play mode first.", "OK");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath);
        }

        GameObject ground = GameObject.Find("Ground");
        GameObject systems = GameObject.Find("Game Systems");
        WaveManager waves = systems != null ? systems.GetComponent<WaveManager>() : null;
        if (ground == null || waves == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Run Setup Stage 2 first (Ground and Game Systems are needed).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 4");
        int undoGroup = Undo.GetCurrentGroup();

        ResizeGround(ground);
        MoveWalls();
        AddPillars(ground.transform);
        MarkObstaclesNotWalkable(ground.transform);

        // Waves: bigger, faster spawning, ring spawn around the player, buff dropped by enemies.
        Undo.RecordObject(waves, "Configure WaveManager");
        waves.waves = new[]
        {
            new WaveManager.Wave { enemyCount = 10, enemyHealth = 3, speedMultiplier = 1f },
            new WaveManager.Wave { enemyCount = 18, enemyHealth = 3, speedMultiplier = 1.15f },
            new WaveManager.Wave { enemyCount = 30, enemyHealth = 4, speedMultiplier = 1.3f },
        };
        waves.spawnInterval = 0.2f;
        waves.minSpawnDistance = 8f;
        waves.maxSpawnDistance = 14f;
        waves.buffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BuffPrefabPath);
        waves.buffDropChance = 0.08f;
        EditorUtility.SetDirty(waves);

        BuffSpawner spawner = systems.GetComponent<BuffSpawner>();
        if (spawner != null) Undo.DestroyObjectImmediate(spawner);

        Undo.CollapseUndoOperations(undoGroup);

        // The NavMesh must match the new floor and pillars.
        BakeNavMesh(ground);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Hack and Slash] Stage 4 setup done: 40x40 arena, pillars, NavMesh rebaked, waves 10/18/30, buff drop 8%.");
    }

    // Scales the floor up while keeping its child obstacles at their current size and place.
    private static void ResizeGround(GameObject ground)
    {
        if (Mathf.Approximately(ground.transform.localScale.x, GroundScale)) return;

        List<Transform> children = new List<Transform>();
        foreach (Transform child in ground.transform) children.Add(child);
        foreach (Transform child in children) Undo.SetTransformParent(child, null, "Detach ground child");

        Undo.RecordObject(ground.transform, "Resize ground");
        ground.transform.localScale = new Vector3(GroundScale, ground.transform.localScale.y, GroundScale);

        foreach (Transform child in children) Undo.SetTransformParent(child, ground.transform, "Reattach ground child");
    }

    private static void MoveWalls()
    {
        SetWall("North Wall", new Vector3(0f, 0f, -HalfSize));
        SetWall("South Wall", new Vector3(0f, 0f, HalfSize));
        SetWall("West Wall", new Vector3(-HalfSize, 0f, 0f));
        SetWall("East Wall", new Vector3(HalfSize, 0f, 0f));
    }

    private static void SetWall(string name, Vector3 position)
    {
        GameObject wall = GameObject.Find(name);
        if (wall == null) return;
        Undo.RecordObject(wall.transform, "Move wall");
        wall.transform.localPosition = position;
        Vector3 scale = wall.transform.localScale;
        scale.z = HalfSize * 2f + 0.5f;
        wall.transform.localScale = scale;
    }

    // Pillars are children of the Ground so the NavMeshSurface (which collects the Ground's children) cuts holes for them.
    private static void AddPillars(Transform ground)
    {
        Material wallMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Walls.mat");

        for (int i = 0; i < PillarPositions.Length; i++)
        {
            string name = "Pillar " + (i + 1);
            if (ground.Find(name) != null) continue;

            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(pillar, "Create pillar");
            pillar.name = name;
            pillar.isStatic = true;
            pillar.transform.position = PillarPositions[i] + Vector3.up * 1f;
            pillar.transform.localScale = new Vector3(1.6f, 2f, 1.6f);
            pillar.transform.SetParent(ground, true);
            if (wallMaterial != null) pillar.GetComponent<MeshRenderer>().sharedMaterial = wallMaterial;
        }
    }

    // Without this, the flat tops of low boxes get baked as walkable islands and enemies end up stuck on them.
    // Every flat obstacle under the Ground is marked "Not Walkable": it still cuts a hole in the floor's NavMesh,
    // but nothing on top of it is walkable. Tilted objects (ramps) are left walkable.
    private static void MarkObstaclesNotWalkable(Transform ground)
    {
        int notWalkable = UnityEngine.AI.NavMesh.GetAreaFromName("Not Walkable");
        if (notWalkable < 0) notWalkable = 1;

        foreach (Transform child in ground)
        {
            NavMeshModifier modifier = child.GetComponent<NavMeshModifier>();

            // Tilted objects are ramps: they stay walkable, so remove any marker an earlier run added.
            if (Vector3.Angle(child.up, Vector3.up) > 2f)
            {
                if (modifier != null) Undo.DestroyObjectImmediate(modifier);
                continue;
            }

            if (modifier == null) modifier = Undo.AddComponent<NavMeshModifier>(child.gameObject);
            Undo.RecordObject(modifier, "Mark obstacle not walkable");
            modifier.overrideArea = true;
            modifier.area = notWalkable;
            EditorUtility.SetDirty(modifier);
        }
    }

    private static void BakeNavMesh(GameObject ground)
    {
        NavMeshSurface surface = ground.GetComponent<NavMeshSurface>();
        if (surface == null)
        {
            Debug.LogWarning("[Hack and Slash] No NavMeshSurface on Ground; bake the NavMesh by hand.");
            return;
        }

        surface.BuildNavMesh();
        if (surface.navMeshData == null)
        {
            Debug.LogWarning("[Hack and Slash] NavMesh bake failed; select Ground and press Bake on its NavMeshSurface.");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<Object>(NavMeshPath) != null) AssetDatabase.DeleteAsset(NavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        EditorUtility.SetDirty(surface);
    }
}
