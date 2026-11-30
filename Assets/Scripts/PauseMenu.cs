using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// In-game pause menu: Esc (or Start on a gamepad) freezes the game and shows
// RESUME / SETTINGS / RESTART / MAIN MENU / QUIT GAME. Built from code on its own pixel canvas.
public class PauseMenu : MonoBehaviour
{
    public const string MainMenuScene = "MainMenu";

    [Header("Look")]
    public Font titleFont;
    public Font labelFont;
    public Sprite panel;
    public Sprite pixel;

    private RectTransform canvas;
    private RectTransform pausePanel;
    private Image dim;
    private PixelButton resumeButton;
    private SettingsPanel settings;

    void Awake()
    {
        GameState.Paused = false;
        AudioListener.pause = false;

        PixelUI.EnsureEventSystem();
        canvas = PixelUI.CreateCanvas("Pause Canvas", transform, 50);

        dim = PixelUI.MakeImage(canvas, "Dim", pixel, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.03f, 0.12f, 0.72f));
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.raycastTarget = true;

        pausePanel = PixelUI.MakePanel(canvas, "Pause Panel", panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 190f)).rectTransform;
        Text title = PixelUI.MakeLabel(pausePanel, "Title", "PAUSED", titleFont, 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
            new Vector2(0f, -10f), new Vector2(140f, 18f), PixelUI.PaleWhite);
        title.GetComponent<Shadow>().effectColor = PixelUI.Blue;

        float y = -36f;
        resumeButton = AddButton("RESUME", ref y, Resume);
        AddButton("SETTINGS", ref y, OpenSettings);
        AddButton("RESTART", ref y, Restart);
        AddButton("MAIN MENU", ref y, GoToMainMenu);
        AddButton("QUIT GAME", ref y, QuitGame);
        PixelUI.MakeLabel(pausePanel, "Hint", "ESC: RESUME", labelFont, 8, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f),
            new Vector2(0f, 8f), new Vector2(140f, 10f), PixelUI.Lavender, false);

        settings = SettingsPanel.Create(canvas, titleFont, labelFont, panel, pixel, OnSettingsClosed);

        canvas.gameObject.SetActive(false);
    }

    private PixelButton AddButton(string text, ref float y, UnityEngine.Events.UnityAction onClick)
    {
        PixelButton button = PixelUI.MakeButton(pausePanel, text, text, titleFont, 8, panel, new Vector2(0.5f, 1f),
            new Vector2(0f, y), new Vector2(120f, 20f), onClick);
        y -= 26f;
        return button;
    }

    void Update()
    {
        if (settings != null && settings.IsOpen) return;
        if (SettingsPanel.ClosedFrame == Time.frameCount) return;

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        bool start = gamepad != null && gamepad.startButton.wasPressedThisFrame && !GameState.Over;
        if (!escape && !start) return;

        if (GameState.Paused) Resume();
        else Pause();
    }

    void OnDestroy()
    {
        // Never leave the next scene frozen or muted.
        if (GameState.Paused)
        {
            GameState.Paused = false;
            TimeControl.Paused = false;
            AudioListener.pause = false;
        }
    }

    public void Pause()
    {
        GameState.Paused = true;
        TimeControl.Paused = true;
        AudioListener.pause = true;
        CameraController.SetCursorLocked(false);

        canvas.gameObject.SetActive(true);
        pausePanel.gameObject.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Resume()
    {
        canvas.gameObject.SetActive(false);
        GameState.Paused = false;
        TimeControl.Paused = false;
        AudioListener.pause = false;
        if (!GameState.Over) CameraController.SetCursorLocked(true);
    }

    private void OpenSettings()
    {
        pausePanel.gameObject.SetActive(false);
        settings.Open();
    }

    private void OnSettingsClosed()
    {
        pausePanel.gameObject.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Restart()
    {
        LeaveScene();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void GoToMainMenu()
    {
        LeaveScene();
        SceneManager.LoadScene(MainMenuScene);
    }

    private void QuitGame()
    {
        LeaveScene();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void LeaveScene()
    {
        GameState.Paused = false;
        TimeControl.ResetAll();
        AudioListener.pause = false;
    }
}
