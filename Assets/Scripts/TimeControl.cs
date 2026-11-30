using UnityEngine;

// One place that owns Time.timeScale, so slow motion (buff cut-in, dead-eye) and hit-stop never fight
// over it. Physics steps are scaled too, so slowed-down movement stays smooth.
public static class TimeControl
{
    private const float HitStopScale = 0.05f;

    private static float slowMo = 1f;
    private static bool hitStop;
    private static bool paused;
    private static float defaultFixedDeltaTime = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        slowMo = 1f;
        hitStop = false;
        paused = false;
        defaultFixedDeltaTime = -1f;
    }

    // Freezes the game completely (pause menu). Slow motion and hit-stop come back as they were on resume.
    public static bool Paused
    {
        get => paused;
        set { paused = value; Apply(); }
    }

    // Overall game speed for slow motion (1 = normal).
    public static float SlowMo
    {
        get => slowMo;
        set { slowMo = Mathf.Clamp(value, 0.01f, 1f); Apply(); }
    }

    // A very short near-freeze on hits, on top of any slow motion.
    public static bool HitStop
    {
        get => hitStop;
        set { hitStop = value; Apply(); }
    }

    // Back to normal speed (on restart or game over).
    public static void ResetAll()
    {
        slowMo = 1f;
        hitStop = false;
        paused = false;
        Apply();
    }

    private static void Apply()
    {
        if (defaultFixedDeltaTime < 0f) defaultFixedDeltaTime = Time.fixedDeltaTime;
        float scale = slowMo * (hitStop ? HitStopScale : 1f);
        if (paused)
        {
            // Time stops; physics keeps its normal step so nothing odd happens on resume.
            Time.timeScale = 0f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;
            return;
        }
        Time.timeScale = scale;
        Time.fixedDeltaTime = defaultFixedDeltaTime * scale;
    }
}
