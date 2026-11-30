using UnityEditor;
using UnityEngine;

// Switches the shared sprite material (slimes, sticker, sword effects, sigil) from the legacy
// "Sprites/Default" shader to URP's own unlit sprite shader. With the legacy shader, sprites drawn in the
// same batch could pick up each other's textures (the slash arc showed up as a big white "+",
// the ember's texture). Run once from Tools > Hack and Slash > Fix Sprite Material.
public static class HackSlashFixSpriteMaterial
{
    private const string MaterialPath = "Assets/Materials/SpriteUnlit.mat";
    private const string UrpSpriteShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

    [MenuItem("Tools/Hack and Slash/Fix Sprite Material")]
    private static void Fix()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Shader shader = Shader.Find(UrpSpriteShader);
        if (material == null || shader == null)
        {
            EditorUtility.DisplayDialog("Hack and Slash",
                "Could not find " + (material == null ? MaterialPath : "the shader '" + UrpSpriteShader + "'") + ".", "OK");
            return;
        }

        Undo.RecordObject(material, "Fix sprite material");
        material.shader = shader;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        Debug.Log("[Hack and Slash] SpriteUnlit.mat now uses " + UrpSpriteShader + ".");
    }
}
