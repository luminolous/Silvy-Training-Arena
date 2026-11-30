using UnityEngine;

// A short-lived pixel sprite effect (slash arc, spin ring, shockwave, impact star, damage number).
// It scales, fades and optionally spins or drifts, then destroys itself. Created through SpriteEffect.Spawn.
public class SpriteEffect : MonoBehaviour
{
    public enum Facing
    {
        // Lies flat on the ground, turned to a yaw angle (sprite "up" points along that yaw).
        Flat,
        // Always faces the camera.
        Billboard,
    }

    private Facing facing;
    private float duration;
    private float age;
    private float startScale;
    private float endScale;
    private float yaw;
    private float spinSpeed;
    private float roll;
    private Vector3 velocity;
    private Transform follow;
    private Vector3 followOffset;
    private bool fadeLate;
    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private Camera mainCamera;

    // Creates an effect. With follow set, it stays at follow's position plus its starting offset.
    // fadeLate keeps it fully visible for most of its life (damage numbers); otherwise it fades from the start.
    public static SpriteEffect Spawn(Sprite sprite, Material material, Vector3 position, Facing facing, float duration,
        float startScale, float endScale, Color color, float yaw = 0f, float spinSpeed = 0f, Transform follow = null,
        Vector3 velocity = default, bool fadeLate = false)
    {
        GameObject go = new GameObject("FX " + (sprite != null ? sprite.name : "Effect"));
        go.transform.position = position;

        if (sprite != null)
        {
            SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            if (material != null) spriteRenderer.sharedMaterial = material;
            spriteRenderer.color = color;
            spriteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spriteRenderer.receiveShadows = false;
        }

        SpriteEffect effect = go.AddComponent<SpriteEffect>();
        effect.facing = facing;
        effect.duration = Mathf.Max(0.01f, duration);
        effect.startScale = startScale;
        effect.endScale = endScale;
        effect.yaw = yaw;
        effect.spinSpeed = spinSpeed;
        effect.velocity = velocity;
        effect.follow = follow;
        effect.followOffset = follow != null ? position - follow.position : Vector3.zero;
        effect.fadeLate = fadeLate;
        effect.roll = facing == Facing.Billboard ? Random.Range(-20f, 20f) * (spinSpeed != 0f ? 1f : 0f) : 0f;
        effect.Refresh();
        effect.Apply(0f);
        return effect;
    }

    // Call after adding child sprites so they fade together with the effect.
    public void Refresh()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        float t = age / duration;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        Apply(t);
    }

    private void Apply(float t)
    {
        if (follow != null) transform.position = follow.position + followOffset;
        else transform.position += velocity * Time.deltaTime;

        yaw += spinSpeed * Time.deltaTime;
        if (facing == Facing.Flat)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
        }
        else
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null) transform.rotation = mainCamera.transform.rotation * Quaternion.Euler(0f, 0f, roll + (spinSpeed != 0f ? yaw : 0f));
        }

        // Ease out: grows fast, then settles.
        float eased = 1f - (1f - t) * (1f - t);
        transform.localScale = Vector3.one * Mathf.LerpUnclamped(startScale, endScale, eased);

        float alpha = fadeLate ? (t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f) : 1f - t * t;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = baseColors[i];
            c.a *= alpha;
            renderers[i].color = c;
        }
    }
}
