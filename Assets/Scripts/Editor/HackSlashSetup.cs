using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

// One-click scene setup for the hack-and-slash upgrade of the MiniGame scene.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 1. Running it again is safe;
// it only adds what is missing. Ctrl+Z undoes the whole setup.
public static class HackSlashSetup
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string PickUpPrefabPath = "Assets/Prefabs/PickUp.prefab";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
    private const int TestEnemyCount = 4;

    [MenuItem("Tools/Hack and Slash/Setup Stage 1")]
    private static void SetupStage1()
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

        GameObject player = GameObject.Find("Player");
        GameObject enemy = FindTemplateEnemy();
        GameObject ground = GameObject.Find("Ground");
        if (player == null || enemy == null || ground == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Could not find Player, Enemy or Ground in MiniGame.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 1");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. PickUps now come from enemies, so hide the ones placed by hand.
        GameObject pickUpParent = GameObject.Find("PickUp Parent");
        if (pickUpParent != null)
        {
            Undo.RecordObject(pickUpParent, "Hide placed PickUps");
            pickUpParent.SetActive(false);
        }

        // 2. Enemy health and drops, then save the enemy as a prefab for the wave spawner.
        GameObject pickUpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PickUpPrefabPath);
        EnemyHealth enemyHealth = enemy.GetComponent<EnemyHealth>();
        if (enemyHealth == null) enemyHealth = Undo.AddComponent<EnemyHealth>(enemy);
        Undo.RecordObject(enemyHealth, "Configure EnemyHealth");
        enemyHealth.pickUpPrefab = pickUpPrefab;
        EditorUtility.SetDirty(enemyHealth);

        if (!PrefabUtility.IsPartOfPrefabInstance(enemy))
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(enemy, EnemyPrefabPath, InteractionMode.UserAction);
        }

        // 3. A few extra enemies to test combat with (the wave spawner replaces these later).
        SpawnTestEnemies(scene, enemy, player, ground);

        // 4. Sword.
        PlayerController playerController = player.GetComponent<PlayerController>();
        SwordController sword = Object.FindFirstObjectByType<SwordController>(FindObjectsInactive.Include);
        if (sword == null) sword = BuildSword(player.transform);

        // 5. HP text under the score text.
        if (playerController != null && playerController.hpText == null && playerController.countText != null)
        {
            Undo.RecordObject(playerController, "Assign HP text");
            playerController.hpText = CreateHpText(playerController.countText, playerController.maxHealth);
            EditorUtility.SetDirty(playerController);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = sword.gameObject;
        Debug.Log("[Hack and Slash] Stage 1 setup done: sword, enemy health/drops, HP text, test enemies.");
    }

    // The original enemy, or any enemy already set up.
    private static GameObject FindTemplateEnemy()
    {
        EnemyHealth existing = Object.FindFirstObjectByType<EnemyHealth>();
        if (existing != null) return existing.gameObject;

        EnemyMovement movement = Object.FindFirstObjectByType<EnemyMovement>();
        return movement != null ? movement.gameObject : null;
    }

    private static void SpawnTestEnemies(UnityEngine.SceneManagement.Scene scene, GameObject template, GameObject player, GameObject ground)
    {
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (enemyPrefab == null) return;

        int existing = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Length;
        Bounds bounds = ground.GetComponent<Renderer>().bounds;

        for (int i = existing; i < TestEnemyCount; i++)
        {
            Vector3 position = template.transform.position;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                Vector3 candidate = new Vector3(
                    Random.Range(bounds.min.x, bounds.max.x) * 0.75f,
                    template.transform.position.y,
                    Random.Range(bounds.min.z, bounds.max.z) * 0.75f);

                // Keep test enemies away from the player's start so the first seconds are not a hit.
                if (Vector3.Distance(candidate, player.transform.position) < 5f) continue;

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    position = hit.position;
                    break;
                }
                position = candidate;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Spawn test enemy");
            instance.transform.SetPositionAndRotation(position, template.transform.rotation);
            instance.name = "Enemy (" + i + ")";

            EnemyMovement movement = instance.GetComponent<EnemyMovement>();
            if (movement != null) movement.player = player.transform;
        }
    }

    private static SwordController BuildSword(Transform player)
    {
        Material bladeMaterial = GetOrCreateMaterial("Assets/Materials/SwordBlade.mat", "Universal Render Pipeline/Lit",
            new Color(0.82f, 0.88f, 0.95f), 0.9f, 0.85f);
        Material hiltMaterial = GetOrCreateMaterial("Assets/Materials/SwordHilt.mat", "Universal Render Pipeline/Lit",
            new Color(0.75f, 0.55f, 0.2f), 0.6f, 0.5f);
        Material trailMaterial = GetOrCreateMaterial("Assets/Materials/SwordTrail.mat", "Sprites/Default",
            Color.white, 0f, 0f);

        GameObject pivot = new GameObject("SwordPivot");
        Undo.RegisterCreatedObjectUndo(pivot, "Create sword");
        pivot.transform.position = player.position;

        SwordController sword = pivot.AddComponent<SwordController>();
        sword.player = player;

        // Sword root sits on the ball's surface; its +Z scale is the blade length (the buff stretches it).
        GameObject visual = new GameObject("Sword");
        visual.transform.SetParent(pivot.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0f, sword.handleOffset);

        float innerLength = sword.swordLength - sword.handleOffset;   // grip start to blade tip
        float gripLength = 0.2f;
        float guardDepth = 0.06f;
        float bladeStart = gripLength + guardDepth;
        float bladeLength = innerLength - bladeStart;

        CreatePart("Grip", visual.transform, new Vector3(0f, 0f, gripLength * 0.5f), new Vector3(0.07f, 0.07f, gripLength), hiltMaterial);
        CreatePart("Guard", visual.transform, new Vector3(0f, 0f, gripLength + guardDepth * 0.5f), new Vector3(0.36f, 0.07f, guardDepth), hiltMaterial);
        CreatePart("Blade", visual.transform, new Vector3(0f, 0f, bladeStart + bladeLength * 0.5f), new Vector3(0.13f, 0.03f, bladeLength), bladeMaterial);

        GameObject tip = new GameObject("Tip");
        tip.transform.SetParent(visual.transform, false);
        tip.transform.localPosition = new Vector3(0f, 0f, innerLength);

        TrailRenderer trail = tip.AddComponent<TrailRenderer>();
        trail.time = 0.15f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, 0f));
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.85f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;
        trail.sharedMaterial = trailMaterial;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;

        sword.swordVisual = visual.transform;
        sword.trail = trail;
        EditorUtility.SetDirty(sword);
        return sword;
    }

    private static void CreatePart(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;

        // Visual only: the sword hits through SwordController, and a collider here would bump the ball and enemies.
        Object.DestroyImmediate(part.GetComponent<Collider>());

        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;

        MeshRenderer meshRenderer = part.GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.On;
    }

    private static TextMeshProUGUI CreateHpText(TextMeshProUGUI countText, int maxHealth)
    {
        GameObject hpObject = Object.Instantiate(countText.gameObject, countText.transform.parent);
        Undo.RegisterCreatedObjectUndo(hpObject, "Create HP text");
        hpObject.name = "HPText";

        RectTransform source = (RectTransform)countText.transform;
        RectTransform rect = (RectTransform)hpObject.transform;
        rect.anchoredPosition = source.anchoredPosition + new Vector2(0f, -(source.rect.height + 5f));

        TextMeshProUGUI hpText = hpObject.GetComponent<TextMeshProUGUI>();
        hpText.text = "HP: " + maxHealth;
        return hpText;
    }

    private static Material GetOrCreateMaterial(string path, string shaderName, Color color, float metallic, float smoothness)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Shader shader = Shader.Find(shaderName);
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

        material = new Material(shader);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);

        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
