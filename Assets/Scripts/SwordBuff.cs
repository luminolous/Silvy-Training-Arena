using System.Collections;
using UnityEngine;

// Pickup that starts the sword buff (see BuffMode). Floats and spins until the player touches it,
// and blinks before it expires.
public class SwordBuff : MonoBehaviour
{
    // Seconds the pickup stays in the arena before it disappears by itself.
    public float lifetime = 15f;

    // Seconds before expiring that it starts blinking.
    public float blinkTime = 3f;

    public float spinSpeed = 90f;
    public float bobAmplitude = 0.15f;
    public float bobFrequency = 2.5f;

    // Raised once when the pickup is collected or expires (the BuffSpawner waits for this).
    public event System.Action Gone;

    private Vector3 basePosition;
    private float expiresAt;
    private bool finished;
    private Renderer[] renderers;

    void Start()
    {
        basePosition = transform.position;
        expiresAt = Time.time + lifetime;
        renderers = GetComponentsInChildren<Renderer>();
    }

    void Update()
    {
        if (finished) return;

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        // Let the drop animation finish before bobbing.
        if (GetComponent<PickUpDrop>() == null)
        {
            transform.position = basePosition + Vector3.up * (Mathf.Sin(Time.time * bobFrequency) * bobAmplitude);
        }

        float remaining = expiresAt - Time.time;
        if (remaining <= 0f)
        {
            Finish(false);
            return;
        }

        bool visible = remaining > blinkTime || Mathf.Repeat(Time.time * 8f, 1f) < 0.6f;
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = visible;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (finished) return;
        if (other.GetComponentInParent<PlayerController>() == null) return;

        if (BuffMode.Instance != null) BuffMode.Instance.Activate(transform.position);
        else GameFeedback.BuffCollected(transform.position);
        Finish(true);
    }

    private void Finish(bool collected)
    {
        finished = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Renderer r in renderers)
        {
            if (r != null) r.enabled = true;
        }
        Gone?.Invoke();
        StartCoroutine(Vanish(collected));
    }

    // Collected: shoots up while shrinking. Expired: just shrinks away.
    private IEnumerator Vanish(bool collected)
    {
        Vector3 startScale = transform.localScale;
        Vector3 startPosition = transform.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.25f;
            float x = Mathf.Clamp01(t);
            transform.localScale = startScale * (1f - x * x);
            if (collected) transform.position = startPosition + Vector3.up * (1.2f * x);
            transform.Rotate(0f, spinSpeed * 6f * Time.deltaTime, 0f, Space.World);
            yield return null;
        }
        Destroy(gameObject);
    }
}
