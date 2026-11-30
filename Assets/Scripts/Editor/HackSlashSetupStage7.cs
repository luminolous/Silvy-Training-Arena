using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Stage 7 scene setup: the stack-based sword buff with cut-in, dead-eye and sword throw.
// - Imports the sticker and the edge-glow frame sprite.
// - Adds BuffMode to Game Systems and a "Dead-eye" global volume (color grading that fades in during dead-eye).
// - Gives GameFeedback the new sounds and the Pixel HUD its new references.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 7 (Buff Mode). Running it again is safe.
public static class HackSlashSetupStage7
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string StickerPath = "Assets/Art/Sticker/buff_sticker.png";
    private const string EdgeGlowPath = "Assets/Art/UI/edge_glow.png";
    private const string SpriteMaterialPath = "Assets/Materials/SpriteUnlit.mat";
    private const string DeadEyeProfilePath = "Assets/Settings/DeadEyeVolume.asset";
    private const string BuffProfilePath = "Assets/Settings/BuffVolume.asset";
    private const string VfxFolder = "Assets/Art/VFX/";

    // Height of the sticker in world units (before the pixel camera downsizes it).
    private const float StickerWorldHeight = 2f;

    [MenuItem("Tools/Hack and Slash/Setup Stage 7 (Buff Mode)")]
    private static void SetupStage7()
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
        GameObject playerObject = GameObject.Find("Player");
        PlayerController player = playerObject != null ? playerObject.GetComponent<PlayerController>() : null;
        SwordController sword = Object.FindFirstObjectByType<SwordController>(FindObjectsInactive.Include);
        PixelHUD hud = Object.FindFirstObjectByType<PixelHUD>(FindObjectsInactive.Include);
        if (feedback == null || player == null || sword == null || hud == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Run Setup Stages 1-6 first.", "OK");
            return;
        }

        ImportSticker();
        ImportEdgeGlow();

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 7");
        int undoGroup = Undo.GetCurrentGroup();

        Volume deadEye = GetOrCreateDeadEyeVolume();
        Volume buffLook = GetOrCreateBuffVolume();

        BuffMode buffMode = systems.GetComponent<BuffMode>();
        if (buffMode == null) buffMode = Undo.AddComponent<BuffMode>(systems);
        Undo.RecordObject(buffMode, "Configure BuffMode");
        buffMode.sword = sword;
        buffMode.player = player;
        buffMode.deadEyeVolume = deadEye;
        buffMode.stickerSprite = AssetDatabase.LoadAssetAtPath<Sprite>(StickerPath);
        buffMode.spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
        buffMode.buffVolume = buffLook;
        buffMode.magicCircleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(VfxFolder + "magic_circle.png");
        buffMode.ghostOrbSprite = AssetDatabase.LoadAssetAtPath<Sprite>(VfxFolder + "ghost_orb.png");
        buffMode.emberSprite = AssetDatabase.LoadAssetAtPath<Sprite>(VfxFolder + "ember.png");
        EditorUtility.SetDirty(buffMode);

        Undo.RecordObject(feedback, "Buff mode sounds");
        feedback.buffActivate = Clip("sfx_buff_activate");
        feedback.ultimateReady = Clip("sfx_ultimate_ready");
        feedback.heartbeat = Clip("sfx_heartbeat");
        feedback.throwSword = Clip("sfx_throw");
        EditorUtility.SetDirty(feedback);

        Undo.RecordObject(hud, "Buff mode HUD");
        hud.buffMode = buffMode;
        hud.edgeGlow = AssetDatabase.LoadAssetAtPath<Sprite>(EdgeGlowPath);
        EditorUtility.SetDirty(hud);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Hack and Slash] Stage 7 setup done: stack buff, cut-in sticker, dead-eye, sword throw (F).");
    }

    private static AudioClip Clip(string name)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + ".wav");
        if (clip == null) Debug.LogWarning("[Hack and Slash] Missing sound: " + name);
        return clip;
    }

    // The sticker is a normal (smooth) sprite: the pixel camera pixelates it in the game.
    private static void ImportSticker()
    {
        TextureImporter importer = AssetImporter.GetAtPath(StickerPath) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Pixels per unit so the sticker is StickerWorldHeight units tall.
        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        importer.spritePixelsPerUnit = Mathf.Max(1f, height / StickerWorldHeight);

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static void ImportEdgeGlow()
    {
        TextureImporter importer = AssetImporter.GetAtPath(EdgeGlowPath) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);

        // 10 px glowing border, transparent middle.
        importer.spriteBorder = new Vector4(10f, 10f, 10f, 10f);
        importer.SaveAndReimport();
    }

    // Buff look: a little more saturated and pink (weight 0 until buff mode starts).
    private static Volume GetOrCreateBuffVolume()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(BuffProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, BuffProfilePath);

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(20f);
            color.contrast.Override(8f);
            color.colorFilter.Override(new Color(1f, 0.93f, 1f));
            AssetDatabase.AddObjectToAsset(color, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        // No extra bloom in buff mode: it washed the critical-hit star out to white.
        // (Removes it from profiles made by an earlier version of this setup.)
        if (profile.TryGet(out Bloom extraBloom))
        {
            profile.Remove<Bloom>();
            AssetDatabase.RemoveObjectFromAsset(extraBloom);
            Object.DestroyImmediate(extraBloom, true);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        GameObject existing = GameObject.Find("Buff Volume");
        Volume volume = existing != null ? existing.GetComponent<Volume>() : null;
        if (volume == null)
        {
            GameObject volumeObject = new GameObject("Buff Volume");
            Undo.RegisterCreatedObjectUndo(volumeObject, "Create buff volume");
            volume = volumeObject.AddComponent<Volume>();
        }
        Undo.RecordObject(volume, "Configure buff volume");
        volume.isGlobal = true;
        volume.priority = 5f;
        volume.weight = 0f;
        volume.sharedProfile = profile;
        return volume;
    }

    // Purple-tinted, desaturated grading with a strong vignette and a little chromatic aberration,
    // on its own global volume (weight 0 until dead-eye starts).
    private static Volume GetOrCreateDeadEyeVolume()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DeadEyeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, DeadEyeProfilePath);

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-50f);
            color.contrast.Override(15f);
            color.postExposure.Override(-0.1f);
            color.colorFilter.Override(new Color(0.92f, 0.84f, 1f));
            AssetDatabase.AddObjectToAsset(color, profile);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.29f, 0.06f, 0.29f));
            vignette.intensity.Override(0.45f);
            vignette.smoothness.Override(0.5f);
            AssetDatabase.AddObjectToAsset(vignette, profile);

            ChromaticAberration aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.Override(0.35f);
            AssetDatabase.AddObjectToAsset(aberration, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        GameObject existing = GameObject.Find("Dead-eye Volume");
        Volume volume = existing != null ? existing.GetComponent<Volume>() : null;
        if (volume == null)
        {
            GameObject volumeObject = new GameObject("Dead-eye Volume");
            Undo.RegisterCreatedObjectUndo(volumeObject, "Create dead-eye volume");
            volume = volumeObject.AddComponent<Volume>();
        }
        Undo.RecordObject(volume, "Configure dead-eye volume");
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.weight = 0f;
        volume.sharedProfile = profile;
        return volume;
    }
}
