using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stage 6 scene setup: pixel VFX sprites, chiptune sounds and the pixel HUD.
// - Imports the VFX sprites, UI sprites and pixel fonts with crisp settings.
// - Gives GameFeedback the effect sprites and the dash sound.
// - Adds the Pixel HUD and switches off the old HUD texts and dial.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 6 (VFX + HUD). Running it again is safe.
public static class HackSlashSetupStage6
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string VfxFolder = "Assets/Art/VFX/";
    private const string UiFolder = "Assets/Art/UI/";
    private const string FontFolder = "Assets/Art/Fonts/";
    private const string SpriteMaterialPath = "Assets/Materials/SpriteUnlit.mat";

    [MenuItem("Tools/Hack and Slash/Setup Stage 6 (VFX + HUD)")]
    private static void SetupStage6()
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

        GameObject systems = GameObject.Find("Game Systems");
        GameFeedback feedback = systems != null ? systems.GetComponent<GameFeedback>() : null;
        WaveManager waves = systems != null ? systems.GetComponent<WaveManager>() : null;
        GameObject playerObject = GameObject.Find("Player");
        PlayerController player = playerObject != null ? playerObject.GetComponent<PlayerController>() : null;
        SwordController sword = Object.FindFirstObjectByType<SwordController>(FindObjectsInactive.Include);
        if (feedback == null || waves == null || player == null || sword == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Run Setup Stages 1-5 first.", "OK");
            return;
        }

        ImportSprites(VfxFolder, 16f);
        ImportSprites(UiFolder, 100f);
        ImportFonts();

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 6");
        int undoGroup = Undo.GetCurrentGroup();

        // Effects and the dash sound.
        Undo.RecordObject(feedback, "Configure GameFeedback");
        feedback.spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
        feedback.slashArc = Vfx("slash_arc");
        feedback.spinRing = Vfx("spin_ring");
        feedback.shockwave = Vfx("shockwave");
        feedback.impactStar = Vfx("impact_star");
        feedback.digits = new Sprite[10];
        for (int i = 0; i < 10; i++) feedback.digits[i] = Vfx("digit_" + i);
        feedback.dash = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_dash.wav");
        EditorUtility.SetDirty(feedback);

        // Pixel HUD.
        PixelHUD hud = Object.FindFirstObjectByType<PixelHUD>(FindObjectsInactive.Include);
        if (hud == null)
        {
            GameObject hudObject = new GameObject("Pixel HUD");
            Undo.RegisterCreatedObjectUndo(hudObject, "Create Pixel HUD");
            hud = hudObject.AddComponent<PixelHUD>();
        }
        Undo.RecordObject(hud, "Configure Pixel HUD");
        hud.player = player;
        hud.sword = sword;
        hud.waveManager = waves;
        hud.titleFont = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "PressStart2P-Regular.ttf");
        hud.labelFont = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "Silkscreen-Regular.ttf");
        hud.heartFull = Ui("heart_full");
        hud.heartEmpty = Ui("heart_empty");
        hud.crystal = Ui("crystal");
        hud.panel = Ui("panel");
        hud.pixel = Ui("pixel");
        hud.iconSpin = Ui("icon_spin");
        hud.iconDash = Ui("icon_dash");
        hud.iconBuff = Ui("icon_buff");
        hud.arrow = Ui("arrow");
        hud.scanline = Ui("scanline");
        hud.iconSpinPower = Ui("icon_spin_power");
        hud.iconDashPower = Ui("icon_dash_power");
        hud.iconOverdrive = Ui("icon_overdrive");
        hud.iconKeyF = Ui("icon_key_f");
        hud.iconLock = Ui("icon_lock");
        hud.sparkle = Ui("sparkle");
        hud.cornerOrnament = Ui("corner_ornament");
        hud.edgeGlow = Ui("edge_glow");
        PixelCamera pixelCamera = Object.FindFirstObjectByType<PixelCamera>();
        if (pixelCamera != null) hud.virtualHeight = pixelCamera.pixelHeight;
        EditorUtility.SetDirty(hud);

        DisableOldHud(player, waves);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Hack and Slash] Stage 6 setup done: pixel VFX, chiptune sounds, pixel HUD.");
    }

    // The old TextMeshPro HUD stays in the scene (PlayerController still writes to it), but is no longer drawn.
    private static void DisableOldHud(PlayerController player, WaveManager waves)
    {
        HideText(player.countText);
        HideText(player.hpText);
        if (player.winTextObject != null) HideText(player.winTextObject.GetComponent<TextMeshProUGUI>());

        Transform canvas = player.countText != null ? player.countText.transform.parent : null;
        if (canvas != null)
        {
            foreach (string name in new[] { "WaveText", "BuffText", "AnnouncementText", "SpinSkill" })
            {
                Transform child = canvas.Find(name);
                if (child == null) continue;
                Undo.RecordObject(child.gameObject, "Hide old HUD");
                child.gameObject.SetActive(false);
            }

            CombatHUD oldHud = canvas.GetComponent<CombatHUD>();
            if (oldHud != null)
            {
                Undo.RecordObject(oldHud, "Disable old HUD");
                oldHud.enabled = false;
            }
        }

        Undo.RecordObject(waves, "Use Pixel HUD announcements");
        waves.announcementText = null;
        EditorUtility.SetDirty(waves);
    }

    private static void HideText(TextMeshProUGUI text)
    {
        if (text == null) return;
        Undo.RecordObject(text, "Hide old HUD text");
        text.enabled = false;
    }

    private static void ImportSprites(string folder, float pixelsPerUnit)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            // Scanlines are tiled across the whole screen: Repeat lets the UI tile them without a tile limit.
            importer.wrapMode = path.EndsWith("scanline.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            // The panel is 9-sliced: 3 px corners stay sharp while the middle stretches.
            importer.spriteBorder = path.EndsWith("panel.png") ? new Vector4(3f, 3f, 3f, 3f)
                : path.EndsWith("edge_glow.png") ? new Vector4(10f, 10f, 10f, 10f) : Vector4.zero;
            importer.SaveAndReimport();
        }
    }

    // Pixel fonts render without anti-aliasing.
    private static void ImportFonts()
    {
        foreach (string name in new[] { "PressStart2P-Regular.ttf", "Silkscreen-Regular.ttf" })
        {
            TrueTypeFontImporter importer = AssetImporter.GetAtPath(FontFolder + name) as TrueTypeFontImporter;
            if (importer == null) continue;
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;
            importer.SaveAndReimport();
        }
    }

    private static Sprite Vfx(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(VfxFolder + name + ".png");

    private static Sprite Ui(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(UiFolder + name + ".png");
}
