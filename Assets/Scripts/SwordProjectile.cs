using System.Collections.Generic;
using UnityEngine;

// The thrown sword of the buff ultimate: flies straight ahead, pierces every enemy in its path,
// and stops at a wall or at its maximum range with an impact burst.
public class SwordProjectile : MonoBehaviour
{
    private Vector3 direction;
    private float speed;
    private float range;
    private int damage;
    private float knockback;
    private float hitRadius;
    private float traveled;
    private bool finished;
    private float finishAge;
    private Vector3 startScale;
    private System.Action onFinished;
    private readonly HashSet<EnemyHealth> alreadyHit = new HashSet<EnemyHealth>();
    private readonly List<EnemyHealth> candidates = new List<EnemyHealth>();

    // visual: a copy of the sword model (blade along local +Z), parented to the projectile.
    public static SwordProjectile Launch(GameObject visual, Vector3 position, Vector3 direction, float speed, float range,
        int damage, float knockback, float hitRadius, System.Action onFinished)
    {
        GameObject go = new GameObject("Thrown Sword");
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        if (visual != null)
        {
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
        }

        SwordProjectile projectile = go.AddComponent<SwordProjectile>();
        projectile.direction = direction.normalized;
        projectile.speed = speed;
        projectile.range = range;
        projectile.damage = damage;
        projectile.knockback = knockback;
        projectile.hitRadius = hitRadius;
        projectile.onFinished = onFinished;
        projectile.startScale = go.transform.localScale;
        return projectile;
    }

    void Update()
    {
        if (finished)
        {
            // Shrink away after the impact.
            finishAge += Time.deltaTime;
            float x = Mathf.Clamp01(finishAge / 0.15f);
            transform.localScale = startScale * (1f - x);
            if (x >= 1f) Destroy(gameObject);
            return;
        }

        Vector3 from = transform.position;
        float step = speed * Time.deltaTime;

        // Stop at walls and pillars (anything solid that is not an enemy or the player).
        if (FindWall(from, step, out float wallDistance))
        {
            step = wallDistance;
            finished = true;
        }

        Vector3 to = from + direction * step;
        traveled += step;
        HitEnemiesAlong(from, to);
        transform.position = to;
        GameFeedback.ThrowTrail(to);

        if (traveled >= range) finished = true;
        if (finished)
        {
            GameFeedback.ThrowImpact(to);
            onFinished?.Invoke();
            onFinished = null;
        }
    }

    private bool FindWall(Vector3 from, float distance, out float hitDistance)
    {
        hitDistance = distance;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, direction, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<EnemyHealth>() != null) continue;
            if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (hit.distance < hitDistance)
            {
                hitDistance = hit.distance;
                found = true;
            }
        }
        return found;
    }

    // Every living enemy close enough to the path from `from` to `to` gets hit once.
    private void HitEnemiesAlong(Vector3 from, Vector3 to)
    {
        candidates.Clear();
        candidates.AddRange(EnemyHealth.Alive);

        Vector2 a = new Vector2(from.x, from.z);
        Vector2 b = new Vector2(to.x, to.z);
        foreach (EnemyHealth enemy in candidates)
        {
            if (enemy == null || enemy.IsDead || alreadyHit.Contains(enemy)) continue;

            Vector2 p = new Vector2(enemy.transform.position.x, enemy.transform.position.z);
            if (DistanceToSegment(p, a, b) > hitRadius + enemy.hitRadius) continue;

            alreadyHit.Add(enemy);
            Vector3 contact = new Vector3(p.x, transform.position.y, p.y);
            GameFeedback.SwordHit(contact, enemy.transform.position, direction, true, damage, true);
            enemy.TakeHit(damage, direction * knockback);
        }
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSqr = ab.sqrMagnitude;
        if (lengthSqr < 0.000001f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSqr);
        return Vector2.Distance(p, a + ab * t);
    }
}
