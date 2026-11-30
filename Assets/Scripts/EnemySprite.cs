using UnityEngine;
using UnityEngine.AI;

// Pixel sprite for an enemy: always faces the camera, plays a looping idle animation, faces the way it
// moves, and squashes with a white flash when hit.
public class EnemySprite : MonoBehaviour
{
    public SpriteRenderer spriteRenderer;
    public Sprite[] idleFrames;

    // Solid white version of the sprite, shown briefly on a hit.
    public Sprite flashFrame;

    // Idle animation speed (frames per second).
    public float frameRate = 8f;

    // How strongly the sprite squashes on a hit (0 = not at all).
    public float hitSquash = 0.35f;

    private float flashUntil;
    private float squash;
    private float animationOffset;
    private Vector3 baseScale;
    private NavMeshAgent agent;
    private Camera mainCamera;

    void Awake()
    {
        animationOffset = Random.value * 10f;
        agent = GetComponent<NavMeshAgent>();
        if (spriteRenderer != null) baseScale = spriteRenderer.transform.localScale;
    }

    void LateUpdate()
    {
        if (spriteRenderer == null) return;
        if (mainCamera == null) mainCamera = Camera.main;

        Transform spriteTransform = spriteRenderer.transform;

        // Billboard: face the camera.
        if (mainCamera != null) spriteTransform.rotation = mainCamera.transform.rotation;

        if (Time.time < flashUntil && flashFrame != null)
        {
            spriteRenderer.sprite = flashFrame;
        }
        else if (idleFrames != null && idleFrames.Length > 0)
        {
            int frame = (int)((Time.time + animationOffset) * frameRate) % idleFrames.Length;
            spriteRenderer.sprite = idleFrames[frame];
        }

        // Face left or right on screen, following movement.
        if (agent != null && agent.enabled && mainCamera != null)
        {
            float sideways = Vector3.Dot(agent.velocity, mainCamera.transform.right);
            if (Mathf.Abs(sideways) > 0.1f) spriteRenderer.flipX = sideways < 0f;
        }

        // Squash wide and short, then spring back.
        squash = Mathf.MoveTowards(squash, 0f, Time.deltaTime * 5f);
        float amount = squash * hitSquash;
        spriteTransform.localScale = new Vector3(baseScale.x * (1f + amount), baseScale.y * (1f - amount), baseScale.z);
    }

    // Called by EnemyHealth when the enemy takes a hit.
    public void Hit(float flashDuration)
    {
        flashUntil = Time.time + flashDuration;
        squash = 1f;
    }
}
