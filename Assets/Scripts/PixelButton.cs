using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Look of a pixel menu button: while the mouse is over it, it turns pink and shows ">".
// It can also be marked "on" (the chosen option in a row of choices).
public class PixelButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    public Button Button { get; private set; }
    public Text Label { get; private set; }

    private Image frame;
    private Text marker;
    private bool selected;
    private bool on;

    public void Init(Button button, Image frame, Text label, Text marker)
    {
        Button = button;
        this.frame = frame;
        Label = label;
        this.marker = marker;
        Refresh();
    }

    // Marks this button as the chosen option (cyan fill tint and dark text).
    public void SetOn(bool value)
    {
        on = value;
        Refresh();
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
        Refresh();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
        Refresh();
    }

    // Menus are used with the mouse: hovering highlights the button, leaving it clears the highlight.
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (Button != null && Button.interactable)
        {
            selected = true;
            Refresh();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        selected = false;
        Refresh();
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    void OnDisable()
    {
        selected = false;
        Refresh();
    }

    private void Refresh()
    {
        if (frame == null) return;
        if (on) frame.color = selected ? new Color(1f, 0.75f, 1f) : PixelUI.Cyan;
        else frame.color = selected ? PixelUI.Pink : Color.white;
        if (Label != null) Label.color = on ? PixelUI.Navy : (selected ? Color.white : PixelUI.PaleWhite);
        if (marker != null) marker.enabled = selected && !on && marker.text.Length > 0;
    }
}
