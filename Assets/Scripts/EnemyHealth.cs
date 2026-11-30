using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Health for an enemy: takes sword hits, flashes, gets knocked back, and drops PickUps when it dies.
public class EnemyHealth : MonoBehaviour
{
    public int maxHealth = 3;

    // Radius of the enemy's body as it looks on screen (the slime sprite), used for sword hits.
    // Wider than the physics collider so a hit with the blade tip on the visible slime counts.
    public float hitRadius = 0.5f;

    [Header("Drops")]
    // Prefab dropped on death (the "PickUp" prefab).
    public GameObject pickUpPrefab;
    public int pickUpsDropped = 1;

    // Height the dropped PickUps rest at (the ball's center height).
    public float dropHeight = 0.5f;

    [Header("Feedback")]
    public Color flashColor = Color.white;
    public float flashDuration = 0.1f;

    // Seconds the enemy stops chasing after being hit.
    public float stunDuration = 0.2f;

    // Seconds the death shrink takes before the enemy is removed.
    public float deathDuration = 0.15f;

    // Every living enemy, so other scripts can tell when all of them are dead.
    private static readonly List<EnemyHealth> alive = new List<EnemyHealth>();
    public static int AliveCount => alive.Count;
    public static IReadOnlyList<EnemyHealth> Alive => alive;

    // Raised once when any enemy dies.
    public static event System.Action<EnemyHealth> Died;

    // Static state survives Play mode restarts when domain reload is off, so clear it on every start.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        alive.Clear();
        Died = null;
    }

    public bool IsDead { get; private set; }
    public bool IsStunned { get; private set; }

    private int health;
    private NavMeshAgent agent;
    private Renderer[] renderers;
    private EnemySprite enemySprite;
    private MaterialPropertyBlock propertyBlock;
    private Coroutine flashRoutine;
    private Coroutine knockbackRoutine;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    void Awake()
    {
        health = maxHealth;
        agent = GetComponent<NavMeshAgent>();
        // Mesh renderers only: sprites flash by swapping to a white frame (EnemySprite), and shadows stay dark.
        renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => !(r is SpriteRenderer));
        enemySprite = GetComponent<EnemySprite>();
        propertyBlock = new MaterialPropertyBlock();
    }

    void OnEnable()
    {
        if (!IsDead) alive.Add(this);
    }

    void OnDisable()
    {
        alive.Remove(this);
    }

    // Sets this enemy's health and speed for the current wave. Call right after spawning.
    public void Configure(int newMaxHealth, float speedMultiplier)
    {
        maxHealth = Mathf.Max(1, newMaxHealth);
        health = maxHealth;
        if (agent != null) agent.speed *= speedMultiplier;
    }

    // Grows the enemy in from nothing; it does not chase until fully spawned.
    public void BeginSpawn(float duration)
    {
        StartCoroutine(SpawnIn(duration));
    }

    private IEnumerator SpawnIn(float duration)
    {
        IsStunned = true;
        GameFeedback.EnemySpawn(transform.position);
        Vector3 targetScale = transform.localScale;
        transform.localScale = Vector3.zero;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            transform.localScale = targetScale * EaseOutBack(Mathf.Clamp01(t));
            yield return null;
        }

        transform.localScale = targetScale;
        if (!IsDead) IsStunned = false;
    }

    // Overshoots slightly past 1 before settling.
    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // Applies damage and pushes the enemy along knockbackVelocity (world units per second).
    public void TakeHit(int damage, Vector3 knockbackVelocity)
    {
        if (IsDead) return;

        health -= damage;

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(Flash());

        if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
        knockbackRoutine = StartCoroutine(Knockback(knockbackVelocity));

        if (health <= 0) Die();
    }

    private IEnumerator Flash()
    {
        if (enemySprite != null) enemySprite.Hit(flashDuration);

        propertyBlock.Clear();
        propertyBlock.SetColor(BaseColorId, flashColor);
        propertyBlock.SetColor(ColorId, flashColor);
        foreach (Renderer r in renderers)
        {
            if (r != null) r.SetPropertyBlock(propertyBlock);
        }

        yield return new WaitForSeconds(flashDuration);

        foreach (Renderer r in renderers)
        {
            if (r != null) r.SetPropertyBlock(null);
        }
        flashRoutine = null;
    }

    private IEnumerator Knockback(Vector3 velocity)
    {
        IsStunned = true;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();

        float elapsed = 0f;
        while (elapsed < stunDuration)
        {
            Vector3 step = velocity * Time.deltaTime;
            // Moving through the agent keeps the enemy on the NavMesh (it cannot be pushed through walls).
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(step);
            else transform.position += step;

            velocity = Vector3.Lerp(velocity, Vector3.zero, 10f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        IsStunned = false;
        knockbackRoutine = null;
    }

    private void Die()
    {
        IsDead = true;
        alive.Remove(this);

        // Stop colliding and chasing right away; the body only plays its death shrink from here on.
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (agent != null) agent.enabled = false;

        DropPickUps();
        GameFeedback.EnemyDeath(transform.position + Vector3.up * 0.5f, BodyColor());
        Died?.Invoke(this);
        StartCoroutine(DeathRoutine());
    }

    // The enemy's material color, for the death burst.
    private Color BodyColor()
    {
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            Material material = r.sharedMaterial;
            if (material == null) continue;
            if (material.HasProperty(BaseColorId)) return material.GetColor(BaseColorId);
            if (material.HasProperty(ColorId)) return material.GetColor(ColorId);
        }
        return new Color(1f, 0.3f, 0.3f);
    }

    private void DropPickUps()
    {
        if (pickUpPrefab == null) return;

        for (int i = 0; i < pickUpsDropped; i++)
        {
            Vector2 scatter = pickUpsDropped > 1 ? Random.insideUnitCircle * 0.6f : Vector2.zero;
            Vector3 position = new Vector3(transform.position.x + scatter.x, dropHeight, transform.position.z + scatter.y);
            GameObject pickUp = Instantiate(pickUpPrefab, position, Quaternion.identity);
            pickUp.AddComponent<PickUpDrop>();
        }
    }

    private IEnumerator DeathRoutine()
    {
        Vector3 startScale = transform.localScale;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, deathDuration);
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
            yield return null;
        }
        Destroy(gameObject);
    }
}
