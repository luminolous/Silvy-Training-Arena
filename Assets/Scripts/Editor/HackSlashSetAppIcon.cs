using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Sets icon_G_planted_sword as the app icon and the Product Name for the Windows build.
public static class HackSlashSetAppIcon
{
    const string IconPath = "Assets/Art/Icons/icon_G_planted_sword.png";

    [MenuItem("Tools/Hack and Slash/Set App Icon (G)")]
    public static void Run()
    {
        var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError("[AppIcon] Icon not found: " + IconPath);
            return;
        }

        // Keep pixels crisp: point filter, no compression, no mipmaps.
        importer.textureType = TextureImporterType.Default;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();

        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        PlayerSettings.productName = "Silvy's Training Arena";

        AssetDatabase.SaveAssets();
        Debug.Log("[AppIcon] Default Icon set to " + IconPath + ", Product Name set.");
    }
}
