using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Stage 8 setup: main menu scene, in-game pause menu with settings, and the perfect-wave sticker.
// - Builds Assets/Scenes/MainMenu.unity (arena diorama + MainMenuController) and puts it first in the build.
// - Adds PauseMenu to MiniGame's Game Systems; gives WaveManager the perfect sticker and GameFeedback its sound.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 8 (Menus). Running it again rebuilds the main menu scene.
public static class HackSlashSetupStage8
{
    private const string GameScenePath = "Assets/Scenes/MiniGame.unity";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string PerfectStickerPath = "Assets/Art/Sticker/perfect_sticker.png";
    private const string SpriteMaterialPath = "Assets/Materials/SpriteUnlit.mat";
    private const string FontFolder = "Assets/Art/Fonts/";
    private const string UiFolder = "Assets/Art/UI/";

    [MenuItem("Tools/Hack and Slash/Setup Stage 8 (Menus)")]
    private static void SetupStage8()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Exit Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        ImportSticker(PerfectStickerPath, 2f);

        BuildMainMenuScene();
        SetBuildScenes();
        SetupGameScene();

        Debug.Log("[Hack and Slash] Stage 8 setup done: MainMenu scene, pause menu + settings, perfect-wave sticker.");
    }

    // ---------- Main menu scene ----------

    private static void BuildMainMenuScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("#4B3B7A");
        RenderSettings.skybox = null;
        RenderSettings.fog = false;

        GameObject lightObject = new GameObject("Directional Light");
        Light sun = lightObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Hex("#FFE6F7");
        sun.intensity = 1.1f;
        sun.shadows = LightShadows.Soft;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        Material floor = Load<Material>("Assets/Materials/Background.mat");
        Material walls = Load<Material>("Assets/Materials/Walls.mat");
        Material boxes = Load<Material>("Assets/Materials/DynamicObstacle.mat");
        Material playerMaterial = Load<Material>("Assets/Materials/Player.mat");
        Material blade = Load<Material>("Assets/Materials/SwordBlade.mat");
        Material hilt = Load<Material>("Assets/Materials/SwordHilt.mat");
        Material spriteMaterial = Load<Material>(SpriteMaterialPath);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(2f, 1f, 2f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = floor;

        Vector3[] pillars = { new Vector3(-6f, 1f, 4f), new Vector3(6f, 1f, 5f), new Vector3(-5f, 1f, -5f), new Vector3(7f, 1f, -3f) };
        foreach (Vector3 position in pillars)
        {
            GameObject pillar = Prop(PrimitiveType.Cube, "Pillar", position, new Vector3(1.6f, 2f, 1.6f), walls);
            pillar.isStatic = true;
        }
        Vector3[] crates = { new Vector3(3f, 0.5f, 2.5f), new Vector3(-3.5f, 0.5f, 3f), new Vector3(4f, 0.5f, -4f) };
        foreach (Vector3 position in crates) Prop(PrimitiveType.Cube, "Box", position, Vector3.one, boxes);

        // The player orb on its sigil, with the floating sword.
        Prop(PrimitiveType.Sphere, "Player Orb", new Vector3(0f, 0.5f, 0f), Vector3.one, playerMaterial);

        GameObject circle = new GameObject("Magic Circle");
        SpriteRenderer circleRenderer = circle.AddComponent<SpriteRenderer>();
        circleRenderer.sprite = Load<Sprite>("Assets/Art/VFX/magic_circle.png");
        circleRenderer.sharedMaterial = spriteMaterial;
        circleRenderer.color = new Color(1f, 1f, 1f, 0.8f);
        circle.transform.position = new Vector3(0f, 0.04f, 0f);
        circle.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        circle.transform.localScale = Vector3.one * 0.85f;

        GameObject sword = new GameObject("Floating Sword");
        sword.transform.position = new Vector3(0.75f, 0.75f, 0f);
        sword.transform.rotation = Quaternion.Euler(0f, 90f, 8f);
        Prop(PrimitiveType.Cube, "Grip", Vector3.zero, new Vector3(0.07f, 0.07f, 0.2f), hilt, sword.transform, new Vector3(0f, 0f, 0.1f));
        Prop(PrimitiveType.Cube, "Guard", Vector3.zero, new Vector3(0.36f, 0.07f, 0.06f), hilt, sword.transform, new Vector3(0f, 0f, 0.23f));
        Prop(PrimitiveType.Cube, "Blade", Vector3.zero, new Vector3(0.13f, 0.03f, 0.8f), blade, sword.transform, new Vector3(0f, 0f, 0.66f));

        // Idle slimes (the enemy prefab without its AI).
        GameObject enemyPrefab = Load<GameObject>("Assets/Prefabs/Enemy.prefab");
        if (enemyPrefab != null)
        {
            Vector3[] slimes = { new Vector3(-2.5f, 0f, 2f), new Vector3(3f, 0f, -1.5f), new Vector3(-1.8f, 0f, -3f), new Vector3(2f, 0f, 3.8f) };
            foreach (Vector3 position in slimes)
            {
                GameObject slime = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
                PrefabUtility.UnpackPrefabInstance(slime, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                slime.name = "Slime";
                slime.transform.position = position;
                Strip<EnemyMovement>(slime);
                Strip<EnemyHealth>(slime);
                Strip<UnityEngine.AI.NavMeshAgent>(slime);
            }
        }

        // Camera on a pivot that the menu turns slowly.
        GameObject pivot = new GameObject("Camera Pivot");
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(pivot.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 6f, -9f);
        cameraObject.transform.LookAt(new Vector3(0f, 2.4f, 0f));
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Hex("#1A1033");
        cameraObject.AddComponent<AudioListener>();
        UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
        if (cameraData != null)
        {
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.None;
        }
        cameraObject.AddComponent<PixelCamera>();

        VolumeProfile profile = Load<VolumeProfile>("Assets/Settings/PixelArenaVolume.asset");
        if (profile != null)
        {
            Volume volume = new GameObject("Pixel Arena Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        MainMenuController menu = new GameObject("Main Menu").AddComponent<MainMenuController>();
        menu.titleFont = Load<Font>(FontFolder + "PressStart2P-Regular.ttf");
        menu.labelFont = Load<Font>(FontFolder + "Silkscreen-Regular.ttf");
        menu.panel = Load<Sprite>(UiFolder + "panel.png");
        menu.pixel = Load<Sprite>(UiFolder + "pixel.png");
        menu.cornerOrnament = Load<Sprite>(UiFolder + "corner_ornament.png");
        menu.cameraPivot = pivot.transform;
        menu.magicCircle = circle.transform;
        menu.floatingSword = sword.transform;

        EditorSceneManager.SaveScene(scene, MenuScenePath);
    }

    private static GameObject Prop(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material,
        Transform parent = null, Vector3 localPosition = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
        }
        else
        {
            go.transform.position = position;
        }
        go.transform.localScale = scale;
        if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static void Strip<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        if (component != null) Object.DestroyImmediate(component);
    }

    // Main menu first, then the game.
    private static void SetBuildScenes()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
    }

    // ---------- Game scene ----------

    private static void SetupGameScene()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath);
        GameObject systems = GameObject.Find("Game Systems");
        if (systems == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Game Systems not found in MiniGame. Run the earlier setup stages first.", "OK");
            return;
        }

        PauseMenu pause = systems.GetComponent<PauseMenu>();
        if (pause == null) pause = systems.AddComponent<PauseMenu>();
        pause.titleFont = Load<Font>(FontFolder + "PressStart2P-Regular.ttf");
        pause.labelFont = Load<Font>(FontFolder + "Silkscreen-Regular.ttf");
        pause.panel = Load<Sprite>(UiFolder + "panel.png");
        pause.pixel = Load<Sprite>(UiFolder + "pixel.png");
        EditorUtility.SetDirty(pause);

        WaveManager waves = systems.GetComponent<WaveManager>();
        if (waves != null)
        {
            waves.perfectSticker = Load<Sprite>(PerfectStickerPath);
            waves.spriteMaterial = Load<Material>(SpriteMaterialPath);
            EditorUtility.SetDirty(waves);
        }

        GameFeedback feedback = systems.GetComponent<GameFeedback>();
        if (feedback != null)
        {
            feedback.perfect = Load<AudioClip>("Assets/Audio/sfx_perfect.wav");
            EditorUtility.SetDirty(feedback);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // A smooth (non-pixel) sprite of the given height in world units; the pixel camera pixelates it in game.
    private static void ImportSticker(string path, float worldHeight)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        importer.spritePixelsPerUnit = Mathf.Max(1f, height / worldHeight);
        importer.SaveAndReimport();
    }

    private static T Load<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) Debug.LogWarning("[Hack and Slash] Missing asset: " + path);
        return asset;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }
}
