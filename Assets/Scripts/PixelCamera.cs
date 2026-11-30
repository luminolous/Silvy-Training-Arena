using UnityEngine;
using UnityEngine.UI;

// Renders the game camera into a small render texture and stretches it over the screen with no filtering,
// so the whole 3D scene looks like pixel art. By default the camera keeps its perspective view (the original
// angled 3D look). With useOrthographic on, it switches to orthographic, sized so one world unit is exactly
// pixelsPerUnit pixels tall, and snaps to whole pixels so the image does not shimmer (flatter, top-down feel).
// The HUD (a separate Screen Space - Overlay canvas) is drawn on top at full resolution.
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(1000)]   // after CameraController, so the snap uses this frame's final position
public class PixelCamera : MonoBehaviour
{
    // Height of the low-resolution image in pixels. The width follows the screen's aspect ratio.
    public int pixelHeight = 270;

    // Off: keep the camera's perspective (angled 3D look). On: orthographic, flatter and more top-down.
    public bool useOrthographic = false;

    // Pixels per world unit (vertically on screen), used only in orthographic mode. 16 matches the 16 px sprites.
    public float pixelsPerUnit = 16f;

    // Orthographic mode only: moves the camera to whole pixels so still objects never wobble while it follows.
    public bool snapToPixelGrid = true;

    private Camera gameCamera;
    private RenderTexture renderTexture;
    private RawImage display;
    private Canvas displayCanvas;
    private Camera blankCamera;
    private int lastScreenWidth;
    private int lastScreenHeight;

    void OnEnable()
    {
        gameCamera = GetComponent<Camera>();
        gameCamera.orthographic = useOrthographic;
        if (useOrthographic) gameCamera.orthographicSize = pixelHeight / (2f * pixelsPerUnit);
        CreateDisplay();
        Rebuild();
    }

    void OnDisable()
    {
        if (gameCamera != null) gameCamera.targetTexture = null;
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
        if (displayCanvas != null) Destroy(displayCanvas.gameObject);
        if (blankCamera != null) Destroy(blankCamera.gameObject);
    }

    void Update()
    {
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight) Rebuild();
    }

    void LateUpdate()
    {
        if (!useOrthographic || !snapToPixelGrid) return;

        // Round the position along the camera's own right and up axes to whole pixels.
        float unitsPerPixel = 1f / pixelsPerUnit;
        Quaternion rotation = transform.rotation;
        Vector3 local = Quaternion.Inverse(rotation) * transform.position;
        local.x = Mathf.Round(local.x / unitsPerPixel) * unitsPerPixel;
        local.y = Mathf.Round(local.y / unitsPerPixel) * unitsPerPixel;
        transform.position = rotation * local;
    }

    private void Rebuild()
    {
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;

        int height = Mathf.Max(16, pixelHeight);
        int width = Mathf.Max(16, Mathf.RoundToInt(height * (float)Screen.width / Mathf.Max(1, Screen.height)));

        if (renderTexture != null)
        {
            gameCamera.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
        }

        renderTexture = new RenderTexture(width, height, 24)
        {
            name = "Pixel Camera Target",
            filterMode = FilterMode.Point,
            antiAliasing = 1,
        };
        renderTexture.Create();

        gameCamera.targetTexture = renderTexture;
        display.texture = renderTexture;
    }

    // A full-screen image behind the HUD showing the low-resolution render, plus an empty camera
    // so the Game view always has something rendering to the screen.
    private void CreateDisplay()
    {
        GameObject canvasObject = new GameObject("Pixel Display");
        displayCanvas = canvasObject.AddComponent<Canvas>();
        displayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        displayCanvas.sortingOrder = -1000;

        GameObject imageObject = new GameObject("Image", typeof(RectTransform));
        imageObject.transform.SetParent(canvasObject.transform, false);
        display = imageObject.AddComponent<RawImage>();
        display.raycastTarget = false;
        RectTransform rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        GameObject blankObject = new GameObject("Screen Clear Camera");
        blankCamera = blankObject.AddComponent<Camera>();
        blankCamera.cullingMask = 0;
        blankCamera.clearFlags = CameraClearFlags.SolidColor;
        blankCamera.backgroundColor = Color.black;
        blankCamera.depth = gameCamera.depth - 10f;
    }
}
