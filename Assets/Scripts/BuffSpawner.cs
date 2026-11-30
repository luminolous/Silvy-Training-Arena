using System.Collections;
using UnityEngine;

// Keeps one sword-length buff in the arena at a time: spawns it at a random spot, and after it is
// collected or expires, waits a while and spawns the next one somewhere else.
public class BuffSpawner : MonoBehaviour
{
    public GameObject buffPrefab;
    public Transform player;

    // The buff spawns on the NavMesh inside this renderer's bounds (the Ground).
    public Renderer spawnArea;

    public float firstSpawnDelay = 8f;
    public float respawnDelay = 12f;

    // Height above the ground the buff floats at.
    public float floatHeight = 0.7f;

    // The buff never spawns closer than this to the player.
    public float minDistanceFromPlayer = 4f;

    IEnumerator Start()
    {
        if (player == null)
        {
            PlayerController playerController = FindFirstObjectByType<PlayerController>();
            if (playerController != null) player = playerController.transform;
        }

        yield return new WaitForSeconds(firstSpawnDelay);

        while (player != null && buffPrefab != null)
        {
            bool gone = false;
            SwordBuff buff = Spawn();
            if (buff != null) buff.Gone += () => gone = true;

            yield return new WaitUntil(() => gone || buff == null || player == null);
            yield return new WaitForSeconds(respawnDelay);
        }
    }

    private SwordBuff Spawn()
    {
        Bounds area = spawnArea != null ? spawnArea.bounds : new Bounds(Vector3.zero, new Vector3(20f, 0f, 20f));
        Vector3 position = ArenaUtility.RandomPointOnNavMesh(area, player.position, minDistanceFromPlayer);
        position.y += floatHeight;

        GameObject instance = Instantiate(buffPrefab, position, Quaternion.identity);
        instance.AddComponent<PickUpDrop>();
        return instance.GetComponent<SwordBuff>();
    }
}
