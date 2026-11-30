using UnityEngine;
using UnityEngine.AI;

public class EnemyMovement : MonoBehaviour
{
 // Reference to the player's transform.
 public Transform player;

 // Reference to the NavMeshAgent component for pathfinding.
 private NavMeshAgent navMeshAgent;

 // Reference to this enemy's health, to pause chasing while stunned or dead.
 private EnemyHealth health;

 // Start is called before the first frame update.
 void Start()
    {
 // Get and store the NavMeshAgent component attached to this object.
        navMeshAgent = GetComponent<NavMeshAgent>();
        health = GetComponent<EnemyHealth>();

 // Enemies spawned from a prefab have no scene reference, so find the player at runtime.
 if (player == null)
        {
            PlayerController playerController = FindFirstObjectByType<PlayerController>();
 if (playerController != null) player = playerController.transform;
        }
    }

 // Update is called once per frame.
 void Update()
    {
 // Do not chase while knocked back or dying.
 if (health != null && (health.IsStunned || health.IsDead)) return;
 if (!navMeshAgent.enabled || !navMeshAgent.isOnNavMesh) return;

 // If there's a reference to the player...
 if (player != null)
        {    
 // Set the enemy's destination to the player's current position.
            navMeshAgent.SetDestination(player.position);
        }
    }
}
