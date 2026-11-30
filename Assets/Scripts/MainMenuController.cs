using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main menu of Silvy's Training Arena: title, START / SETTINGS / EXIT, and a small arena diorama behind
// it with the camera slowly circling. The menu is built from code on a pixel canvas.
public class MainMenuController : MonoBehaviour
{
    [Header("Scenes")]
    public string gameScene = "MiniGame";

    [Header("Look")]
    public Font titleFont;
    public Font labelFont;
    public Sprite panel;
    public Sprite pixel;
    public Sprite cornerOrnament;

    [Header("Diorama")]
    // Rotated slowly so the camera (its child) circles the arena.
    public Transform cameraPivot;
    public float orbitSpeed = 6f;

    // Spins and bobs under the player orb.
    public Transform magicCircle;
    public Transform floatingSword;

    private RectTransform canvas;
    private RectTransform menu;
    private PixelButton startButton;
    private SettingsPanel settings;
    private Vector3 swordHome;

    void Awake()
    {
        // Coming back from a game: everything normal again, mouse free.
        GameState.NewRun();
        TimeControl.ResetAll();
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        PixelUI.EnsureEventSystem();
        canvas = PixelUI.CreateCanvas("Menu Canvas", transform, 10);
        BuildTitle();
        BuildMenu();
        BuildFooter();
        settings = SettingsPanel.Create(canvas, titleFont, labelFont, panel, pixel, OnSettingsClosed);

        if (floatingSword != null) swordHome = floatingSword.localPosition;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (cameraPivot != null) cameraPivot.Rotate(0f, orbitSpeed * dt, 0f, Space.World);
        if (magicCircle != null) magicCircle.Rotate(0f, 40f * dt, 0f, Space.World);
        if (floatingSword != null)
        {
            floatingSword.localPosition = swordHome + Vector3.up * (Mathf.Sin(Time.unscaledTime * 3f) * 0.08f);
        }

    }

    private void BuildTitle()
    {
        Text title = PixelUI.MakeLabel(canvas, "Title", "", titleFont, 24, TextAnchor.UpperCenter, new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(400f, 90f), PixelUI.PaleWhite, false);
        title.supportRichText = true;
        title.lineSpacing = 1.15f;
        title.text = "<color=#4DE8FF>SILVY'S</color>\nTRAINING\nARENA";
        Shadow pink = title.gameObject.AddComponent<Shadow>();
        pink.effectColor = PixelUI.HotPink;
        pink.effectDistance = new Vector2(2f, -2f);
        Shadow dark = title.gameObject.AddComponent<Shadow>();
        dark.effectColor = new Color32(0x2A, 0x0F, 0x3D, 0xFF);
        dark.effectDistance = new Vector2(3f, -3f);

        Color[] bars = { PixelUI.Pink, PixelUI.Cyan, PixelUI.Blue };
        for (int i = 0; i < 3; i++)
        {
            PixelUI.MakeImage(canvas, "Bar " + (i + 1), pixel, new Vector2(0.5f, 1f), new Vector2((i - 1) * 12f, -114f),
                new Vector2(9f, 2f), bars[i]);
        }

        if (cornerOrnament != null)
        {
            Image left = PixelUI.MakeImage(canvas, "Corner Left", cornerOrnament, new Vector2(0f, 1f), new Vector2(4f, -4f),
                new Vector2(cornerOrnament.rect.width, cornerOrnament.rect.height), Color.white);
            Image right = PixelUI.MakeImage(canvas, "Corner Right", cornerOrnament, new Vector2(1f, 1f), new Vector2(-4f, -4f),
                new Vector2(cornerOrnament.rect.width, cornerOrnament.rect.height), Color.white);
            right.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            right.rectTransform.pivot = new Vector2(0f, 1f);
        }
    }

    private void BuildMenu()
    {
        GameObject menuObject = new GameObject("Menu", typeof(RectTransform));
        menuObject.transform.SetParent(canvas, false);
        menu = (RectTransform)menuObject.transform;
        menu.anchorMin = new Vector2(0.5f, 1f);
        menu.anchorMax = new Vector2(0.5f, 1f);
        menu.pivot = new Vector2(0.5f, 1f);
        menu.anchoredPosition = new Vector2(0f, -126f);
        menu.sizeDelta = new Vector2(120f, 80f);

        startButton = PixelUI.MakeButton(menu, "Start", "START", titleFont, 8, panel, new Vector2(0.5f, 1f), new Vector2(0f, 0f),
            new Vector2(112f, 20f), StartGame);
        PixelUI.MakeButton(menu, "Settings", "SETTINGS", titleFont, 8, panel, new Vector2(0.5f, 1f), new Vector2(0f, -26f),
            new Vector2(112f, 20f), OpenSettings);
        PixelUI.MakeButton(menu, "Exit", "EXIT", titleFont, 8, panel, new Vector2(0.5f, 1f), new Vector2(0f, -52f),
            new Vector2(112f, 20f), ExitGame);
    }

    private void BuildFooter()
    {
        PixelUI.MakeLabel(canvas, "Controls", "CLICK TO SELECT", labelFont, 8, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(8f, 6f), new Vector2(300f, 10f), PixelUI.Lavender);
        PixelUI.MakeLabel(canvas, "Version", "V0.1", labelFont, 8, TextAnchor.LowerRight,
            new Vector2(1f, 0f), new Vector2(-8f, 6f), new Vector2(40f, 10f), new Color32(0x9C, 0x8B, 0xC9, 0xFF));
    }

    private void StartGame()
    {
        SceneManager.LoadScene(gameScene);
    }

    private void OpenSettings()
    {
        menu.gameObject.SetActive(false);
        settings.Open();
    }

    private void OnSettingsClosed()
    {
        menu.gameObject.SetActive(true);
    }

    private void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

}
