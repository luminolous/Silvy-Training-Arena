// Game-wide flags other scripts check before reacting to input.
public static class GameState
{
    // The pause menu is open: no attacks, dashes, throws or camera turning.
    public static bool Paused { get; set; }

    // The run has been won or lost.
    public static bool Over { get; set; }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Paused = false;
        Over = false;
    }

    // Called when a game scene starts (fresh run).
    public static void NewRun()
    {
        Paused = false;
        Over = false;
    }
}
