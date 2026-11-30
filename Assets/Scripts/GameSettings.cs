using UnityEngine;

// Player settings, saved between sessions (PlayerPrefs), shared by the main menu and the in-game pause menu.
public static class GameSettings
{
    public enum ShakeLevel { Off = 0, Low = 1, Normal = 2, High = 3 }

    private const string MasterKey = "settings.masterVolume";
    private const string SfxKey = "settings.sfxVolume";
    private const string MusicKey = "settings.musicVolume";
    private const string SensitivityKey = "settings.mouseSensitivity";
    private const string ShakeKey = "settings.screenShake";
    private const string FullscreenKey = "settings.fullscreen";

    public const float DefaultMaster = 0.8f;
    public const float DefaultSfx = 1f;
    public const float DefaultMusic = 0.7f;
    public const int DefaultSensitivity = 5;
    public const ShakeLevel DefaultShake = ShakeLevel.Normal;
    public const bool DefaultFullscreen = true;

    // Raised whenever a setting changes.
    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Changed = null;
    }

    // Apply the saved settings as soon as the game starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyOnStart()
    {
        Apply();
    }

    // 0 to 1.
    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(MasterKey, DefaultMaster);
        set { PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(value)); Save(); }
    }

    // 0 to 1.
    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, DefaultSfx);
        set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); Save(); }
    }

    // 0 to 1. Stored for when the game gets music.
    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, DefaultMusic);
        set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); Save(); }
    }

    // 1 to 10.
    public static int MouseSensitivity
    {
        get => PlayerPrefs.GetInt(SensitivityKey, DefaultSensitivity);
        set { PlayerPrefs.SetInt(SensitivityKey, Mathf.Clamp(value, 1, 10)); Save(); }
    }

    public static ShakeLevel ScreenShake
    {
        get => (ShakeLevel)PlayerPrefs.GetInt(ShakeKey, (int)DefaultShake);
        set { PlayerPrefs.SetInt(ShakeKey, (int)value); Save(); }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(FullscreenKey, DefaultFullscreen ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0); Save(); }
    }

    // Camera turn in degrees per pixel of mouse movement (5 = the original 0.15).
    public static float MouseDegreesPerPixel => 0.03f * MouseSensitivity;

    // Multiplier for camera shake and kick.
    public static float ShakeMultiplier
    {
        get
        {
            switch (ScreenShake)
            {
                case ShakeLevel.Off: return 0f;
                case ShakeLevel.Low: return 0.5f;
                case ShakeLevel.High: return 1.6f;
                default: return 1f;
            }
        }
    }

    public static void ResetToDefaults()
    {
        PlayerPrefs.SetFloat(MasterKey, DefaultMaster);
        PlayerPrefs.SetFloat(SfxKey, DefaultSfx);
        PlayerPrefs.SetFloat(MusicKey, DefaultMusic);
        PlayerPrefs.SetInt(SensitivityKey, DefaultSensitivity);
        PlayerPrefs.SetInt(ShakeKey, (int)DefaultShake);
        PlayerPrefs.SetInt(FullscreenKey, DefaultFullscreen ? 1 : 0);
        Save();
    }

    private static void Save()
    {
        PlayerPrefs.Save();
        Apply();
        Changed?.Invoke();
    }

    // Settings that act on the engine directly. Fullscreen only matters in a built game, not in the Editor.
    private static void Apply()
    {
        AudioListener.volume = MasterVolume;
#if !UNITY_EDITOR
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
#endif
    }
}
