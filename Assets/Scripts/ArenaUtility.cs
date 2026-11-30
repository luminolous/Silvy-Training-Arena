using UnityEngine;
using UnityEngine.AI;

// Shared helpers for placing things in the arena.
public static class ArenaUtility
{
    // A random point on the NavMesh inside area, at least minDistance away from avoid (ignoring height).
    // Falls back to any NavMesh point, then to the area's center, if no such point is found.
    public static Vector3 RandomPointOnNavMesh(Bounds area, Vector3 avoid, float minDistance, float edgeMargin = 1.5f)
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            bool needDistance = attempt < 40;
            Vector3 candidate = new Vector3(
                Random.Range(area.min.x + edgeMargin, area.max.x - edgeMargin),
                area.center.y,
                Random.Range(area.min.z + edgeMargin, area.max.z - edgeMargin));

            Vector3 flat = candidate - avoid;
            flat.y = 0f;
            if (needDistance && flat.magnitude < minDistance) continue;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas) && IsOnFloor(hit.position, area))
            {
                return hit.position;
            }
        }
        return area.center;
    }

    // True when a NavMesh point is at floor level, not on top of a box.
    private static bool IsOnFloor(Vector3 point, Bounds area)
    {
        return Mathf.Abs(point.y - area.center.y) < 0.3f;
    }

    // A random point on the NavMesh between minRadius and maxRadius around center, inside area.
    // Falls back to RandomPointOnNavMesh when the ring is mostly outside the arena (e.g. player in a corner).
    public static Vector3 RandomPointInRing(Vector3 center, float minRadius, float maxRadius, Bounds area, float edgeMargin = 1.5f)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(minRadius, maxRadius);
            Vector3 candidate = new Vector3(
                center.x + Mathf.Cos(angle) * radius,
                area.center.y,
                center.z + Mathf.Sin(angle) * radius);

            if (candidate.x < area.min.x + edgeMargin || candidate.x > area.max.x - edgeMargin) continue;
            if (candidate.z < area.min.z + edgeMargin || candidate.z > area.max.z - edgeMargin) continue;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) && IsOnFloor(hit.position, area))
            {
                return hit.position;
            }
        }
        return RandomPointOnNavMesh(area, center, minRadius, edgeMargin);
    }
}
