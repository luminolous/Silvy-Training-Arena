using System.Collections;
using UnityEngine;

// Pop-in animation for a PickUp dropped by an enemy: it scales up with a slight overshoot while hopping.
// Added at runtime by EnemyHealth; it removes itself when done.
public class PickUpDrop : MonoBehaviour
{
    public float duration = 0.35f;
    public float hopHeight = 1f;

    private Vector3 targetScale;
    private Vector3 restPosition;

    void Awake()
    {
        // Start invisible so the full-size PickUp never shows for a frame before the animation.
        targetScale = transform.localScale;
        transform.localScale = Vector3.zero;
    }

    IEnumerator Start()
    {
        restPosition = transform.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float x = Mathf.Clamp01(t);
            transform.localScale = targetScale * BackOut(x);
            transform.position = restPosition + Vector3.up * (4f * hopHeight * x * (1f - x));
            yield return null;
        }

        transform.localScale = targetScale;
        transform.position = restPosition;
        Destroy(this);
    }

    // Ease that overshoots slightly past 1 before settling.
    private static float BackOut(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
