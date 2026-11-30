using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stage 3 scene setup: sound effects, particle material and the GameFeedback component.
// Run it from the menu: Tools > Hack and Slash > Setup Stage 3 (after Stage 2). Running it again is safe.
public static class HackSlashSetupStage3
{
    private const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string AudioFolder = "Assets/Audio/";
    private const string ParticleMaterialPath = "Assets/Materials/VFXParticle.mat";

    [MenuItem("Tools/Hack and Slash/Setup Stage 3")]
    private static void SetupStage3()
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
        if (systems == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash", "Run Setup Stage 2 first (Game Systems is needed).", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Hack and Slash Setup Stage 3");
        int undoGroup = Undo.GetCurrentGroup();

        GameFeedback feedback = systems.GetComponent<GameFeedback>();
        if (feedback == null) feedback = Undo.AddComponent<GameFeedback>(systems);
        Undo.RecordObject(feedback, "Configure GameFeedback");

        feedback.slash = Clip("sfx_slash");
        feedback.spin = Clip("sfx_spin");
        feedback.hit = Clip("sfx_hit");
        feedback.enemyDeath = Clip("sfx_enemy_death");
        feedback.enemySpawn = Clip("sfx_enemy_spawn");
        feedback.pickUp = Clip("sfx_pickup");
        feedback.buff = Clip("sfx_buff");
        feedback.hurt = Clip("sfx_hurt");
        feedback.waveStart = Clip("sfx_wave_start");
        feedback.waveClear = Clip("sfx_wave_clear");
        feedback.win = Clip("sfx_win");
        feedback.lose = Clip("sfx_lose");
        feedback.particleMaterial = GetOrCreateParticleMaterial();
        EditorUtility.SetDirty(feedback);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = systems;
        Debug.Log("[Hack and Slash] Stage 3 setup done: sound effects, particles, camera shake, restart.");
    }

    private static AudioClip Clip(string name)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + name + ".wav");
        if (clip == null) Debug.LogWarning("[Hack and Slash] Missing sound: " + AudioFolder + name + ".wav");
        return clip;
    }

    // Soft round particle that takes the color of each particle (Sprites/Default works in URP and in builds).
    private static Material GetOrCreateParticleMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
        if (material != null) return material;

        material = new Material(Shader.Find("Sprites/Default"));
        Texture2D softDot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        if (softDot != null) material.mainTexture = softDot;
        AssetDatabase.CreateAsset(material, ParticleMaterialPath);
        return material;
    }
}
