using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Small toolkit for building the pixel-art menus from code (main menu, pause, settings).
// Everything is laid out on a virtual canvas 270 pixels tall, scaled by a whole number so pixels stay crisp.
public static class PixelUI
{
    public static readonly Color Navy = new Color32(0x1A, 0x10, 0x33, 0xFF);
    public static readonly Color Ink = new Color32(0x2A, 0x1B, 0x4D, 0xFF);
    public static readonly Color Violet = new Color32(0x7B, 0x4F, 0xBF, 0xFF);
    public static readonly Color Pink = new Color32(0xFF, 0x6A, 0xD5, 0xFF);
    public static readonly Color HotPink = new Color32(0xFF, 0x3E, 0x8A, 0xFF);
    public static readonly Color Cyan = new Color32(0x4D, 0xE8, 0xFF, 0xFF);
    public static readonly Color Blue = new Color32(0x3B, 0x6C, 0xFF, 0xFF);
    public static readonly Color PaleWhite = new Color32(0xFF, 0xF3, 0xFB, 0xFF);
    public static readonly Color Lavender = new Color32(0xC9, 0xB8, 0xF0, 0xFF);

    // A Screen Space - Overlay canvas whose scale follows the screen height in whole steps.
    public static RectTransform CreateCanvas(string name, Transform parent, int sortingOrder, int virtualHeight = 270)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        canvas.pixelPerfect = true;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.referencePixelsPerUnit = 100f;
        go.AddComponent<GraphicRaycaster>();
        PixelCanvasScale scale = go.AddComponent<PixelCanvasScale>();
        scale.virtualHeight = virtualHeight;
        scale.Apply();
        return (RectTransform)go.transform;
    }

    // Menus need an EventSystem for mouse, keyboard and gamepad navigation.
    public static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    public static Image MakeImage(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return image;
    }

    // 9-slice panel.
    public static Image MakePanel(RectTransform parent, string name, Sprite panel, Vector2 anchor, Vector2 position, Vector2 size)
    {
        Image image = MakeImage(parent, name, panel, anchor, position, size, Color.white);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    public static Text MakeLabel(RectTransform parent, string name, string text, Font font, int size, TextAnchor alignment,
        Vector2 anchor, Vector2 position, Vector2 box, Color color, bool shadow = true)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        Text label = go.GetComponent<Text>();
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.text = text;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = box;
        if (shadow)
        {
            Shadow drop = go.AddComponent<Shadow>();
            drop.effectColor = new Color32(0x2A, 0x0F, 0x3D, 0xFF);
            drop.effectDistance = new Vector2(1f, -1f);
        }
        return label;
    }

    // A menu button: panel frame, centered label and a ">" marker that shows while it is selected.
    public static PixelButton MakeButton(RectTransform parent, string name, string text, Font font, int fontSize, Sprite panel,
        Vector2 anchor, Vector2 position, Vector2 size, UnityAction onClick)
    {
        Image frame = MakePanel(parent, name, panel, anchor, position, size);
        frame.raycastTarget = true;
        Button button = frame.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        // Mouse only: no keyboard / gamepad focus moving between buttons.
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (onClick != null) button.onClick.AddListener(onClick);

        Text label = MakeLabel(frame.rectTransform, "Label", text, font, fontSize, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), Vector2.zero, size, PaleWhite);
        Text marker = MakeLabel(frame.rectTransform, "Marker", ">", font, fontSize, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(12f, size.y), Pink);

        PixelButton pixelButton = frame.gameObject.AddComponent<PixelButton>();
        pixelButton.Init(button, frame, label, marker);
        return pixelButton;
    }

    // Horizontal slider: dark track, pink fill, white handle.
    public static Slider MakeSlider(RectTransform parent, string name, Sprite pixel, Vector2 anchor, Vector2 position, float width,
        float min, float max, float value, UnityAction<float> onChange)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = anchor;
        rootRect.anchorMax = anchor;
        rootRect.pivot = anchor;
        rootRect.anchoredPosition = position;
        rootRect.sizeDelta = new Vector2(width, 10f);

        Image track = MakeImage(rootRect, "Track", pixel, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, 4f), Ink);
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 4f);
        track.raycastTarget = true;

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(rootRect, false);
        RectTransform fillAreaRect = (RectTransform)fillArea.transform;
        fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRect.sizeDelta = new Vector2(0f, 4f);
        Image fill = MakeImage(fillAreaRect, "Fill", pixel, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 4f), Pink);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;

        GameObject handleArea = new GameObject("Handle Area", typeof(RectTransform));
        handleArea.transform.SetParent(rootRect, false);
        RectTransform handleAreaRect = (RectTransform)handleArea.transform;
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(2f, 0f);
        handleAreaRect.offsetMax = new Vector2(-2f, 0f);
        Image handle = MakeImage(handleAreaRect, "Handle", pixel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 10f), PaleWhite);
        handle.raycastTarget = true;

        Slider slider = root.AddComponent<Slider>();
        slider.transition = Selectable.Transition.ColorTint;
        slider.targetGraphic = handle;
        ColorBlock colors = slider.colors;
        colors.normalColor = PaleWhite;
        colors.highlightedColor = Cyan;
        colors.selectedColor = Cyan;
        colors.pressedColor = Pink;
        slider.colors = colors;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(value);
        if (onChange != null) slider.onValueChanged.AddListener(onChange);
        return slider;
    }

    // Square checkbox.
    public static Toggle MakeToggle(RectTransform parent, string name, Sprite panel, Sprite pixel, Vector2 anchor, Vector2 position,
        bool value, UnityAction<bool> onChange)
    {
        Image box = MakePanel(parent, name, panel, anchor, position, new Vector2(12f, 12f));
        box.raycastTarget = true;
        Image check = MakeImage(box.rectTransform, "Check", pixel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), Pink);

        Toggle toggle = box.gameObject.AddComponent<Toggle>();
        toggle.transition = Selectable.Transition.ColorTint;
        toggle.targetGraphic = box;
        ColorBlock colors = toggle.colors;
        colors.highlightedColor = new Color(1f, 0.8f, 1f);
        colors.selectedColor = new Color(1f, 0.8f, 1f);
        toggle.colors = colors;
        toggle.graphic = check;
        toggle.SetIsOnWithoutNotify(value);
        if (onChange != null) toggle.onValueChanged.AddListener(onChange);
        return toggle;
    }
}

// Keeps a pixel canvas's scale a whole multiple of the virtual height.
public class PixelCanvasScale : MonoBehaviour
{
    public int virtualHeight = 270;
    private CanvasScaler scaler;

    void Update()
    {
        Apply();
    }

    public void Apply()
    {
        if (scaler == null) scaler = GetComponent<CanvasScaler>();
        if (scaler != null) scaler.scaleFactor = Mathf.Max(1, Mathf.FloorToInt(Screen.height / (float)Mathf.Max(1, virtualHeight)));
    }
}
