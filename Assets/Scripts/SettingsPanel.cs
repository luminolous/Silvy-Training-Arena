using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The Settings panel, shared by the main menu and the in-game pause menu. Built from code on a pixel canvas.
// Audio (master, SFX, music), mouse sensitivity, screen shake, fullscreen. Changes save immediately.
public class SettingsPanel : MonoBehaviour
{
    private RectTransform root;
    private Slider master;
    private Slider sfx;
    private Slider music;
    private Slider sensitivity;
    private Text masterValue;
    private Text sfxValue;
    private Text musicValue;
    private Text sensitivityValue;
    private Toggle fullscreen;
    private readonly PixelButton[] shakeButtons = new PixelButton[4];
    private PixelButton backButton;
    private System.Action onBack;

    public bool IsOpen => gameObject.activeSelf;

    // Frame the panel last closed, so a menu that also listens for Esc does not react to the same key press.
    public static int ClosedFrame { get; private set; } = -1;

    // Builds the panel inside `parent` (a pixel canvas). onBack runs when BACK (or Esc) closes it.
    public static SettingsPanel Create(RectTransform parent, Font titleFont, Font labelFont, Sprite panel, Sprite pixel, System.Action onBack)
    {
        GameObject go = new GameObject("Settings Panel", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        SettingsPanel settings = go.AddComponent<SettingsPanel>();
        settings.onBack = onBack;
        settings.Build((RectTransform)go.transform, titleFont, labelFont, panel, pixel);
        go.SetActive(false);
        return settings;
    }

    public void Open()
    {
        RefreshValues();
        gameObject.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Close()
    {
        ClosedFrame = Time.frameCount;
        gameObject.SetActive(false);
        onBack?.Invoke();
    }

    private void Build(RectTransform self, Font titleFont, Font labelFont, Sprite panel, Sprite pixel)
    {
        self.anchorMin = Vector2.zero;
        self.anchorMax = Vector2.one;
        self.offsetMin = Vector2.zero;
        self.offsetMax = Vector2.zero;

        // Dim whatever is behind.
        Image dim = PixelUI.MakeImage(self, "Dim", pixel, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.03f, 0.12f, 0.7f));
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.sizeDelta = Vector2.zero;
        dim.raycastTarget = true;

        root = PixelUI.MakePanel(self, "Panel", panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 214f)).rectTransform;

        PixelUI.MakeLabel(root, "Title", "SETTINGS", titleFont, 16, TextAnchor.UpperLeft, new Vector2(0f, 1f),
            new Vector2(12f, -10f), new Vector2(200f, 18f), PixelUI.PaleWhite).GetComponent<Shadow>().effectColor = PixelUI.HotPink;

        float y = -34f;
        Section("AUDIO", labelFont, ref y);
        master = Row("MASTER VOLUME", labelFont, titleFont, pixel, 0, 10, ref y, out masterValue, v => { GameSettings.MasterVolume = v / 10f; RefreshValues(); });
        sfx = Row("SFX VOLUME", labelFont, titleFont, pixel, 0, 10, ref y, out sfxValue, v => { GameSettings.SfxVolume = v / 10f; RefreshValues(); });
        music = Row("MUSIC VOLUME", labelFont, titleFont, pixel, 0, 10, ref y, out musicValue, v => { GameSettings.MusicVolume = v / 10f; RefreshValues(); });

        y -= 4f;
        Section("CONTROLS & CAMERA", labelFont, ref y);
        sensitivity = Row("MOUSE SENSITIVITY", labelFont, titleFont, pixel, 1, 10, ref y, out sensitivityValue, v => { GameSettings.MouseSensitivity = Mathf.RoundToInt(v); RefreshValues(); });

        PixelUI.MakeLabel(root, "Shake Label", "SCREEN SHAKE", labelFont, 8, TextAnchor.MiddleLeft, new Vector2(0f, 1f),
            new Vector2(12f, y), new Vector2(120f, 14f), PixelUI.PaleWhite);
        string[] shakeNames = { "OFF", "LOW", "NORMAL", "HIGH" };
        for (int i = 0; i < 4; i++)
        {
            int level = i;
            float width = i == 2 ? 40f : 30f;
            float x = 132f + (i == 0 ? 0f : i == 1 ? 33f : i == 2 ? 66f : 109f);
            shakeButtons[i] = PixelUI.MakeButton(root, "Shake " + shakeNames[i], shakeNames[i], labelFont, 8, panel,
                new Vector2(0f, 1f), new Vector2(x, y + 1f), new Vector2(width, 14f), () =>
                {
                    GameSettings.ScreenShake = (GameSettings.ShakeLevel)level;
                    RefreshValues();
                });
        }
        y -= 18f;

        y -= 4f;
        Section("DISPLAY", labelFont, ref y);
        PixelUI.MakeLabel(root, "Fullscreen Label", "FULLSCREEN", labelFont, 8, TextAnchor.MiddleLeft, new Vector2(0f, 1f),
            new Vector2(12f, y), new Vector2(120f, 14f), PixelUI.PaleWhite);
        fullscreen = PixelUI.MakeToggle(root, "Fullscreen", panel, pixel, new Vector2(0f, 1f), new Vector2(132f, y - 1f),
            GameSettings.Fullscreen, v => GameSettings.Fullscreen = v);
        PixelUI.MakeLabel(root, "Fullscreen Note", "BUILD ONLY", labelFont, 8, TextAnchor.MiddleLeft, new Vector2(0f, 1f),
            new Vector2(150f, y), new Vector2(100f, 14f), PixelUI.Lavender, false);

        PixelUI.MakeButton(root, "Reset", "RESET DEFAULTS", labelFont, 8, panel, new Vector2(0f, 0f), new Vector2(10f, 10f),
            new Vector2(100f, 20f), () => { GameSettings.ResetToDefaults(); RefreshValues(); });
        backButton = PixelUI.MakeButton(root, "Back", "BACK", titleFont, 8, panel, new Vector2(1f, 0f), new Vector2(-10f, 10f),
            new Vector2(70f, 20f), Close);

        RefreshValues();
    }

    void Update()
    {
        // Esc (or B / Circle) also goes back.
        UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
        UnityEngine.InputSystem.Gamepad gamepad = UnityEngine.InputSystem.Gamepad.current;
        if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
        {
            Close();
        }
    }

    private void Section(string title, Font font, ref float y)
    {
        PixelUI.MakeLabel(root, title, title, font, 8, TextAnchor.MiddleLeft, new Vector2(0f, 1f),
            new Vector2(12f, y), new Vector2(200f, 10f), PixelUI.Cyan, false);
        y -= 12f;
    }

    private Slider Row(string title, Font labelFont, Font valueFont, Sprite pixel, float min, float max, ref float y,
        out Text value, UnityEngine.Events.UnityAction<float> onChange)
    {
        PixelUI.MakeLabel(root, title, title, labelFont, 8, TextAnchor.MiddleLeft, new Vector2(0f, 1f),
            new Vector2(12f, y), new Vector2(120f, 14f), PixelUI.PaleWhite);
        Slider slider = PixelUI.MakeSlider(root, title + " Slider", pixel, new Vector2(0f, 1f), new Vector2(132f, y - 2f), 120f, min, max, min, onChange);
        value = PixelUI.MakeLabel(root, title + " Value", "0", valueFont, 8, TextAnchor.MiddleRight, new Vector2(1f, 1f),
            new Vector2(-12f, y), new Vector2(30f, 14f), PixelUI.PaleWhite);
        y -= 15f;
        return slider;
    }

    private void RefreshValues()
    {
        if (master == null) return;
        master.SetValueWithoutNotify(Mathf.Round(GameSettings.MasterVolume * 10f));
        sfx.SetValueWithoutNotify(Mathf.Round(GameSettings.SfxVolume * 10f));
        music.SetValueWithoutNotify(Mathf.Round(GameSettings.MusicVolume * 10f));
        sensitivity.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        masterValue.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f).ToString();
        sfxValue.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100f).ToString();
        musicValue.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f).ToString();
        sensitivityValue.text = GameSettings.MouseSensitivity.ToString();
        fullscreen.SetIsOnWithoutNotify(GameSettings.Fullscreen);
        for (int i = 0; i < shakeButtons.Length; i++)
        {
            if (shakeButtons[i] != null) shakeButtons[i].SetOn((int)GameSettings.ScreenShake == i);
        }
    }
}
