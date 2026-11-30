using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Stage 2 scene setup: wave system, sword-length buff, spin skill HUD.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 2 (after Stage 1). Running it again is safe;
// it only adds what is missing. Ctrl+Z undoes the whole setup.
public static class HackSlashSetupStage2
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
    private const string BuffPrefabPath = "Assets/Prefabs/SwordBuff.prefab";

    [MenuItem("Tools/Hack and Slash/Setup Stage 2")]
    private static void SetupStage2()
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

        SwordController sword = Object.FindFirstObjectByType<SwordController>(FindObjectsInactive.Include);
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        GameObject playerObject = GameObject.Find("Player");
        GameObject ground = GameObject.Find("Ground");
        PlayerController player = playerObject != null ? playerObject.GetComponent<PlayerController>() : null;
        if (sword == null || enemyPrefab == null || player == null || ground == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Run Setup Stage 1 first (sword, Enemy prefab, Player and Ground are needed).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 2");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Enemies now come from the WaveManager, so remove the ones placed in the scene.
        foreach (EnemyHealth enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.DestroyObjectImmediate(enemy.gameObject);
        }

        // 2. Buff pickup prefab.
        GameObject buffPrefab = GetOrCreateBuffPrefab();

        // 3. Game systems.
        GameObject systems = GameObject.Find("Game Systems");
        if (systems == null)
        {
            systems = new GameObject("Game Systems");
            Undo.RegisterCreatedObjectUndo(systems, "Create Game Systems");
        }

        Renderer groundRenderer = ground.GetComponent<Renderer>();

        WaveManager waves = systems.GetComponent<WaveManager>();
        if (waves == null) waves = Undo.AddComponent<WaveManager>(systems);
        Undo.RecordObject(waves, "Configure WaveManager");
        waves.enemyPrefab = enemyPrefab;
        waves.player = player;
        waves.spawnArea = groundRenderer;

        BuffSpawner buffs = systems.GetComponent<BuffSpawner>();
        if (buffs == null) buffs = Undo.AddComponent<BuffSpawner>(systems);
        Undo.RecordObject(buffs, "Configure BuffSpawner");
        buffs.buffPrefab = buffPrefab;
        buffs.player = player.transform;
        buffs.spawnArea = groundRenderer;
        EditorUtility.SetDirty(buffs);

        // 4. HUD.
        TextMeshProUGUI countText = player.countText;
        TextMeshProUGUI hpText = player.hpText != null ? player.hpText : countText;
        Transform canvas = countText.transform.parent;

        TextMeshProUGUI waveText = FindOrCreateRowText(canvas, "WaveText", countText, hpText, "Wave: -");
        TextMeshProUGUI buffText = FindOrCreateRowText(canvas, "BuffText", countText, waveText, "Long Blade");
        Undo.RecordObject(buffText.gameObject, "Hide BuffText");
        buffText.gameObject.SetActive(false);

        TextMeshProUGUI announcement = FindOrCreateAnnouncement(canvas, player.winTextObject);
        waves.announcementText = announcement;
        EditorUtility.SetDirty(waves);

        Image spinFill;
        TextMeshProUGUI spinLabel;
        FindOrCreateSpinWidget(canvas, countText, out spinFill, out spinLabel);

        CombatHUD hud = canvas.GetComponent<CombatHUD>();
        if (hud == null) hud = Undo.AddComponent<CombatHUD>(canvas.gameObject);
        Undo.RecordObject(hud, "Configure CombatHUD");
        hud.waveManager = waves;
        hud.sword = sword;
        hud.waveText = waveText;
        hud.buffText = buffText;
        hud.spinFill = spinFill;
        hud.spinLabel = spinLabel;
        EditorUtility.SetDirty(hud);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = systems;
        Debug.Log("[Hack and Slash] Stage 2 setup done: waves, sword buff, spin skill HUD.");
    }

    // A HUD line like the score text, placed one row under `above`.
    private static TextMeshProUGUI FindOrCreateRowText(Transform canvas, string name, TextMeshProUGUI template, TextMeshProUGUI above, string text)
    {
        Transform existing = canvas.Find(name);
        if (existing != null) return existing.GetComponent<TextMeshProUGUI>();

        GameObject copy = Object.Instantiate(template.gameObject, canvas);
        Undo.RegisterCreatedObjectUndo(copy, "Create " + name);
        copy.name = name;

        RectTransform aboveRect = above.rectTransform;
        RectTransform rect = (RectTransform)copy.transform;
        rect.anchoredPosition = aboveRect.anchoredPosition + new Vector2(0f, -(aboveRect.rect.height + 5f));

        TextMeshProUGUI tmp = copy.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        return tmp;
    }

    private static TextMeshProUGUI FindOrCreateAnnouncement(Transform canvas, GameObject winText)
    {
        Transform existing = canvas.Find("AnnouncementText");
        if (existing != null) return existing.GetComponent<TextMeshProUGUI>();

        GameObject copy = Object.Instantiate(winText, canvas);
        Undo.RegisterCreatedObjectUndo(copy, "Create AnnouncementText");
        copy.name = "AnnouncementText";

        RectTransform rect = (RectTransform)copy.transform;
        rect.anchoredPosition = new Vector2(0f, 180f);
        rect.sizeDelta = new Vector2(600f, 80f);

        TextMeshProUGUI tmp = copy.GetComponent<TextMeshProUGUI>();
        tmp.text = "Wave 1/3";
        tmp.fontSize *= 1.4f;
        tmp.alignment = TextAlignmentOptions.Center;
        copy.SetActive(false);
        return tmp;
    }

    // Round cooldown dial in the bottom-right corner: dark backing, radial fill ring, label, key hint.
    private static void FindOrCreateSpinWidget(Transform canvas, TextMeshProUGUI textTemplate, out Image fill, out TextMeshProUGUI label)
    {
        Transform existing = canvas.Find("SpinSkill");
        if (existing != null)
        {
            fill = existing.Find("Fill").GetComponent<Image>();
            label = existing.Find("Label").GetComponent<TextMeshProUGUI>();
            return;
        }

        Sprite circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        GameObject root = new GameObject("SpinSkill", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Create SpinSkill");
        root.layer = canvas.gameObject.layer;
        root.transform.SetParent(canvas, false);
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(1f, 0f);
        rootRect.anchorMax = new Vector2(1f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(-85f, 100f);
        rootRect.sizeDelta = new Vector2(110f, 110f);

        CreateImage("Background", root.transform, circle, new Color(0f, 0f, 0f, 0.55f), 0f);
        fill = CreateImage("Fill", root.transform, circle, new Color(1f, 0.82f, 0.25f, 1f), 5f);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top;
        fill.fillClockwise = true;
        fill.fillAmount = 1f;
        // Covers the middle of the fill so it reads as a ring.
        CreateImage("Inner", root.transform, circle, new Color(0.07f, 0.07f, 0.11f, 0.95f), 15f);

        label = CreateText("Label", root.transform, textTemplate, "SPIN", 26f);
        Stretch(label.rectTransform, 0f);

        TextMeshProUGUI hint = CreateText("Hint", root.transform, textTemplate, "RMB / K", 16f);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0.5f, 0f);
        hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 1f);
        hintRect.anchoredPosition = new Vector2(0f, -4f);
        hintRect.sizeDelta = new Vector2(140f, 24f);
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color, float inset)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        Stretch((RectTransform)go.transform, inset);
        return image;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, TextMeshProUGUI template, string text, float fontSize)
    {
        GameObject go = Object.Instantiate(template.gameObject, parent);
        go.name = name;
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    // A small floating glowing sword with a soft light, a trigger collider, and the SwordBuff script.
    private static GameObject GetOrCreateBuffPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(BuffPrefabPath);
        if (existing != null) return existing;

        Color glow = new Color(0.3f, 0.85f, 1f);
        Material glowMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SwordBuff.mat");
        if (glowMaterial == null)
        {
            glowMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            glowMaterial.SetColor("_BaseColor", glow);
            glowMaterial.SetFloat("_Smoothness", 0.9f);
            glowMaterial.EnableKeyword("_EMISSION");
            glowMaterial.SetColor("_EmissionColor", glow * 2.5f);
            glowMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(glowMaterial, "Assets/Materials/SwordBuff.mat");
        }
        Material hiltMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SwordHilt.mat");
        if (hiltMaterial == null) hiltMaterial = glowMaterial;

        GameObject root = new GameObject("SwordBuff");

        // Upright mini sword, tilted a little so it reads as a sword from the top-down camera.
        GameObject model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
        CreateBuffPart("Blade", model.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.12f, 0.6f, 0.04f), glowMaterial);
        CreateBuffPart("Guard", model.transform, new Vector3(0f, -0.14f, 0f), new Vector3(0.32f, 0.06f, 0.07f), hiltMaterial);
        CreateBuffPart("Grip", model.transform, new Vector3(0f, -0.26f, 0f), new Vector3(0.06f, 0.18f, 0.06f), hiltMaterial);

        GameObject lightObject = new GameObject("Glow");
        lightObject.transform.SetParent(root.transform, false);
        Light glowLight = lightObject.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = glow;
        glowLight.range = 3f;
        glowLight.intensity = 2f;
        glowLight.shadows = LightShadows.None;

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.6f;

        root.AddComponent<SwordBuff>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BuffPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void CreateBuffPart(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        MeshRenderer meshRenderer = part.GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
