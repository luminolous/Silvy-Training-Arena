using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Stage 5 scene setup: pixel-art look in the pink / purple / blue palette.
// - Pixel camera (low-resolution orthographic render, no filtering).
// - Palette colors for the floor, walls, obstacles, player, sword, pickups and buff.
// - Pixel slime sprites for enemies (in the Enemy prefab), with a blob shadow.
// - Lighting, background and bloom to match.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 5 (Pixel Theme). Running it again is safe.
public static class HackSlashSetupStage5
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
    private const string SpriteFolder = "Assets/Art/Sprites/";
    private const string FloorTexturePath = "Assets/Art/Textures/floor_tile.png";
    private const string SpriteMaterialPath = "Assets/Materials/SpriteUnlit.mat";
    private const string ObstacleMaterialPath = "Assets/Materials/Obstacle.mat";
    private const string VolumeProfilePath = "Assets/Settings/PixelArenaVolume.asset";
    private const float PixelsPerUnit = 16f;

    // Palette.
    private static readonly Color Navy = Hex("#1A1033");
    private static readonly Color Ink = Hex("#2A1B4D");
    private static readonly Color DeepPurple = Hex("#3D2A6B");
    private static readonly Color WallPurple = Hex("#5A3F99");
    private static readonly Color Violet = Hex("#7B4FBF");
    private static readonly Color Pink = Hex("#FF6AD5");
    private static readonly Color Cyan = Hex("#4DE8FF");
    private static readonly Color Blue = Hex("#3B6CFF");
    private static readonly Color PaleWhite = Hex("#FFF3FB");
    private static readonly Color Gold = Hex("#FFE08A");

    [MenuItem("Tools/Hack and Slash/Setup Stage 5 (Pixel Theme)")]
    private static void SetupStage5()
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

        ImportPixelArt();
        Material spriteMaterial = GetOrCreateMaterial(SpriteMaterialPath, "Sprites/Default");
        RecolorMaterials();
        SetupEnemyPrefab(spriteMaterial);

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 5");
        int undoGroup = Undo.GetCurrentGroup();

        RecolorObstacles();
        SetupCamera();
        SetupLighting();
        SetupVolume();
        RecolorSwordTrail();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Hack and Slash] Stage 5 setup done: pixel camera, palette, slime sprites, lighting, bloom.");
    }

    // ---------- Assets ----------

    // Pixel-art import settings: no filtering, no compression, no mipmaps, 16 pixels per unit.
    private static void ImportPixelArt()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteFolder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = path.Contains("shadow") ? (int)SpriteAlignment.Center : (int)SpriteAlignment.BottomCenter;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        TextureImporter floor = AssetImporter.GetAtPath(FloorTexturePath) as TextureImporter;
        if (floor != null)
        {
            floor.textureType = TextureImporterType.Default;
            floor.filterMode = FilterMode.Point;
            floor.wrapMode = TextureWrapMode.Repeat;
            floor.textureCompression = TextureImporterCompression.Uncompressed;
            floor.mipmapEnabled = false;
            floor.SaveAndReimport();
        }
    }

    private static void RecolorMaterials()
    {
        // Floor: tiled pixel grid, 16 texture pixels per world unit (the 32 px texture covers 2 units).
        Material floor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Background.mat");
        if (floor != null)
        {
            Texture2D floorTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTexturePath);
            SetColor(floor, Color.white);
            if (floor.HasProperty("_BaseMap"))
            {
                floor.SetTexture("_BaseMap", floorTexture);
                floor.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
            }
            floor.mainTexture = floorTexture;
            floor.mainTextureScale = new Vector2(20f, 20f);
            SetSurface(floor, 0f, 0f);
            EditorUtility.SetDirty(floor);
        }

        Recolor("Assets/Materials/Walls.mat", WallPurple, Color.black, 0f);
        Recolor("Assets/Materials/DynamicObstacle.mat", Blue, Color.black, 0.2f);
        Recolor("Assets/Materials/Player.mat", Cyan, Cyan * 0.6f, 0.6f);
        Recolor("Assets/Materials/Enemy.mat", Pink, Color.black, 0.2f);
        Recolor("Assets/Materials/PickUp.mat", Gold, Gold * 1.4f, 0.5f);
        Recolor("Assets/Materials/SwordBlade.mat", PaleWhite, Cyan * 1.8f, 0.8f);
        Recolor("Assets/Materials/SwordHilt.mat", Pink, Pink * 0.4f, 0.4f);
        Recolor("Assets/Materials/SwordBuff.mat", Blue, Cyan * 2.2f, 0.8f);

        Material obstacle = GetOrCreateMaterial(ObstacleMaterialPath, "Universal Render Pipeline/Lit");
        SetColor(obstacle, Violet);
        SetSurface(obstacle, 0f, 0.1f);
        EditorUtility.SetDirty(obstacle);

        // Particles become hard square pixels instead of soft dots.
        Material particles = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFXParticle.mat");
        if (particles != null)
        {
            particles.mainTexture = null;
            EditorUtility.SetDirty(particles);
        }
    }

    private static void Recolor(string path, Color color, Color emission, float smoothness)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) return;

        SetColor(material, color);
        SetSurface(material, 0f, smoothness);
        if (emission.maxColorComponent > 0.001f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            material.DisableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(material);
    }

    // Swaps the enemy's box for a billboard slime sprite with a blob shadow. The box collider stays.
    private static void SetupEnemyPrefab(Material spriteMaterial)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);
        try
        {
            Transform body = root.transform.Find("EnemyBody");
            if (body != null)
            {
                MeshRenderer bodyRenderer = body.GetComponent<MeshRenderer>();
                if (bodyRenderer != null) bodyRenderer.enabled = false;
            }

            SpriteRenderer sprite = FindOrCreateSprite(root.transform, "Sprite", spriteMaterial);
            sprite.sprite = LoadSprite("slime_idle_0");
            sprite.transform.localPosition = Vector3.zero;

            SpriteRenderer shadow = FindOrCreateSprite(root.transform, "Shadow", spriteMaterial);
            shadow.sprite = LoadSprite("blob_shadow");
            shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.sortingOrder = -1;

            EnemySprite enemySprite = root.GetComponent<EnemySprite>();
            if (enemySprite == null) enemySprite = root.AddComponent<EnemySprite>();
            enemySprite.spriteRenderer = sprite;
            enemySprite.idleFrames = new[]
            {
                LoadSprite("slime_idle_0"), LoadSprite("slime_idle_1"), LoadSprite("slime_idle_2"), LoadSprite("slime_idle_3"),
            };
            enemySprite.flashFrame = LoadSprite("slime_flash");

            PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static SpriteRenderer FindOrCreateSprite(Transform parent, string name, Material material)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
        }
        SpriteRenderer spriteRenderer = child.GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = child.gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sharedMaterial = material;
        spriteRenderer.shadowCastingMode = ShadowCastingMode.Off;
        spriteRenderer.receiveShadows = false;
        return spriteRenderer;
    }

    private static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + name + ".png");
    }

    // ---------- Scene ----------

    // The obstacles under the Ground use a built-in default material; give them the palette violet.
    private static void RecolorObstacles()
    {
        GameObject ground = GameObject.Find("Ground");
        Material obstacle = AssetDatabase.LoadAssetAtPath<Material>(ObstacleMaterialPath);
        if (ground == null || obstacle == null) return;

        foreach (Transform child in ground.transform)
        {
            if (child.name.StartsWith("Pillar")) continue;   // pillars keep the wall material
            MeshRenderer meshRenderer = child.GetComponent<MeshRenderer>();
            if (meshRenderer == null) continue;
            Undo.RecordObject(meshRenderer, "Recolor obstacle");
            meshRenderer.sharedMaterial = obstacle;
        }
    }

    private static void SetupCamera()
    {
        Camera camera = Camera.main;
        if (camera == null) return;

        Undo.RecordObject(camera, "Pixel camera");
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Navy;
        camera.orthographic = false;   // keep the angled perspective look; PixelCamera.useOrthographic switches it

        if (camera.GetComponent<PixelCamera>() == null) Undo.AddComponent<PixelCamera>(camera.gameObject);

        UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
        if (cameraData != null)
        {
            Undo.RecordObject(cameraData, "Camera post-processing");
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.None;
        }
    }

    private static void SetupLighting()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("#4B3B7A");
        RenderSettings.fog = false;

        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional) continue;
            Undo.RecordObject(light, "Tint light");
            light.color = Hex("#FFE6F7");
        }
    }

    // Global bloom (glowing blade, pickups, buff) and a soft navy vignette.
    private static void SetupVolume()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.6f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.color.Override(Navy);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vignette, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        Volume volume = null;
        foreach (Volume candidate in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            if (candidate.isGlobal) { volume = candidate; break; }
        }
        if (volume == null)
        {
            GameObject volumeObject = new GameObject("Pixel Arena Volume");
            Undo.RegisterCreatedObjectUndo(volumeObject, "Create volume");
            volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
        }
        Undo.RecordObject(volume, "Assign volume profile");
        volume.sharedProfile = profile;
    }

    // Sword trail: pink to cyan.
    private static void RecolorSwordTrail()
    {
        SwordController sword = Object.FindFirstObjectByType<SwordController>(FindObjectsInactive.Include);
        if (sword == null || sword.trail == null) return;

        Undo.RecordObject(sword.trail, "Recolor trail");
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(PaleWhite, 0f), new GradientColorKey(Pink, 0.35f), new GradientColorKey(Cyan, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        sword.trail.colorGradient = gradient;
    }

    // ---------- Helpers ----------

    private static Material GetOrCreateMaterial(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(shaderName));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void SetColor(Material material, Color color)
    {
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
    }

    private static void SetSurface(Material material, float metallic, float smoothness)
    {
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }
}
