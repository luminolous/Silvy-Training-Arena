using UnityEngine;

// The sticker that pops up above the player during the buff cut-in. It is a world-space sprite,
// so the pixel camera pixelates it like everything else. Animates on real time (it plays during slow motion).
public class BuffSticker : MonoBehaviour
{
    private Transform follow;
    private SpriteRenderer spriteRenderer;
    private float lifetime;
    private float age;
    private float height;
    private Camera mainCamera;

    private const float PopIn = 0.25f;
    private const float PopOut = 0.25f;

    public static BuffSticker Spawn(Sprite sprite, Material material, Transform follow, float lifetime, float height)
    {
        GameObject go = new GameObject("Buff Sticker");
        SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        if (material != null) spriteRenderer.sharedMaterial = material;
        spriteRenderer.sortingOrder = 50;
        spriteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        BuffSticker sticker = go.AddComponent<BuffSticker>();
        sticker.follow = follow;
        sticker.spriteRenderer = spriteRenderer;
        sticker.lifetime = Mathf.Max(PopIn + PopOut, lifetime);
        sticker.height = height;
        sticker.Apply();
        return sticker;
    }

    void LateUpdate()
    {
        age += Time.unscaledDeltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        Apply();
    }

    private void Apply()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        float scale;
        float wobble;
        float rise = 0f;
        float alpha = 1f;

        if (age < PopIn)
        {
            // Pop in: overshoot and wobble.
            float x = age / PopIn;
            scale = EaseOutBack(x);
            wobble = Mathf.Sin(x * Mathf.PI * 3f) * 12f * (1f - x);
        }
        else if (age > lifetime - PopOut)
        {
            // Pop out: shrink, float up and fade.
            float x = (age - (lifetime - PopOut)) / PopOut;
            scale = 1f + 0.15f * Mathf.Sin(x * Mathf.PI * 0.5f) - x * x;
            rise = 0.6f * x;
            alpha = 1f - x;
            wobble = 0f;
        }
        else
        {
            // Hold: gentle bounce.
            float t = age - PopIn;
            scale = 1f + 0.04f * Mathf.Sin(t * 10f);
            wobble = Mathf.Sin(t * 6f) * 3f;
        }

        Vector3 basePosition = follow != null ? follow.position : transform.position;
        transform.position = basePosition + Vector3.up * (height + rise);
        if (mainCamera != null) transform.rotation = mainCamera.transform.rotation * Quaternion.Euler(0f, 0f, wobble);
        transform.localScale = Vector3.one * Mathf.Max(0f, scale);

        Color c = spriteRenderer.color;
        c.a = alpha;
        spriteRenderer.color = c;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
