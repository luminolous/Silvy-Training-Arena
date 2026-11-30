using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class PlayerController : MonoBehaviour
{
 // Rigidbody of the player.
 private Rigidbody rb; 

 // Variable to keep track of collected "PickUp" objects (the score).
 private int count;

 // Movement along X and Y axes.
 private float movementX;
 private float movementY;

 [Header("Movement")]
 // Top speed in units per second.
 public float moveSpeed = 7f;

 // How fast the player reaches top speed (units per second, per second).
 public float acceleration = 60f;

 // How fast the player stops when there is no input. Higher than acceleration so stops feel snappy.
 public float deceleration = 90f;

 // Seconds the player loses control after being knocked back by an enemy.
 public float hurtStunTime = 0.15f;

 // UI text component to display count of "PickUp" objects collected.
 public TextMeshProUGUI countText;

 // UI object to display winning text.
 public GameObject winTextObject;

 [Header("Health")]
 // Hits the player can take before losing.
 public int maxHealth = 5;

 // Seconds the player cannot be hurt again after a hit (the ball blinks meanwhile).
 public float invulnerabilityTime = 1f;

 // Speed the player is pushed away from the enemy that hit it.
 public float hurtKnockbackSpeed = 9f;

 // UI text component to display the player's health.
 public TextMeshProUGUI hpText;

 private int health;
 private float invulnerableUntil;
 private bool gameOver;
 private float controlLockedUntil;

 [Header("Dash")]
 // Distance covered by one dash (world units).
 public float dashDistance = 4f;

 // Seconds one dash takes.
 public float dashDuration = 0.15f;

 // Seconds before the next dash.
 public float dashCooldown = 1f;

 // Extra invulnerable time after the dash ends, so landing in a crowd is fair.
 public float dashGraceTime = 0.1f;

 private float dashUntil;
 private float dashReadyAt;
 private float dashInvulnerableUntil;
 private Vector3 dashVelocity;
 private Vector3 lastMoveDirection = Vector3.forward;
 private readonly System.Collections.Generic.List<Collider> ignoredDuringDash = new System.Collections.Generic.List<Collider>();
 private Collider playerCollider;

 public bool IsDashing => Time.time < dashUntil;

 // Read by the HUD.
 public int Health => health;
 public int Score => count;

 // How many times the player has been hurt this run (the WaveManager checks it for perfect waves).
 public int HitsTaken { get; private set; }

 // Bonus points (perfect waves).
 public void AddScore(int amount)
    {
 if (gameOver) return;
        count += amount;
        SetCountText();
    }

 // Seconds until the dash is ready again (0 when ready).
 public float DashCooldownRemaining => Mathf.Max(0f, dashReadyAt - Time.time);

 // 1 right after dashing, 0 when ready.
 public float DashCooldown01 => dashCooldown > 0f ? Mathf.Clamp01(DashCooldownRemaining / dashCooldown) : 0f;
 private Renderer bodyRenderer;

 // Second, smaller line under "You Win!" / "You Lose!".
 private const string RestartHint = "\n<size=45%>Press R to restart</size>";

 // Start is called before the first frame update.
 void Start()
    {
 // Get and store the Rigidbody component attached to the player.
        rb = GetComponent<Rigidbody>();

 // Move like a character, not a rolling ball: no tipping or rolling, smooth camera follow.
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        bodyRenderer = GetComponent<Renderer>();
        playerCollider = GetComponent<Collider>();

 // Initialize count to zero.
        count = 0;
        health = maxHealth;

 // Update the count display.
        SetCountText();
        SetHealthText();

 // Initially set the win text to be inactive.
        winTextObject.SetActive(false);
    }

 void Update()
    {
 // Blink while invulnerable after taking a hit.
 if (bodyRenderer != null)
        {
 bool invulnerable = Time.time < invulnerableUntil;
            bodyRenderer.enabled = !invulnerable || Mathf.Repeat(Time.time * 15f, 1f) < 0.5f;
        }

 if (!gameOver && !GameState.Paused && DashPressed() && Time.time >= dashReadyAt && !IsDashing)
        {
            StartDash();
        }

 // Pixel dust along the dash path.
 if (IsDashing) GameFeedback.DashTrail(transform.position);
 else if (ignoredDuringDash.Count > 0) RestoreEnemyCollisions();

 // Remember the last direction the player moved in, for dashing while standing still.
        Vector3 input = InputDirection();
 if (input.sqrMagnitude > 0.01f) lastMoveDirection = input.normalized;
    }

 // Move input as a world direction, relative to the camera's current turn.
 private Vector3 InputDirection()
    {
 return Quaternion.Euler(0f, CameraController.Yaw, 0f) * new Vector3(movementX, 0f, movementY);
    }

 // Space on the keyboard, or the south face button (A / Cross) on a gamepad.
 private static bool DashPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
 return (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
    }

 private void StartDash()
    {
 // Dash where the player is steering; standing still, dash at the nearest enemy, else the last direction moved.
        Vector3 direction = InputDirection();
 if (direction.sqrMagnitude < 0.01f) direction = NearestEnemyDirection();
 if (direction.sqrMagnitude < 0.01f) direction = lastMoveDirection;
        direction.Normalize();

        dashVelocity = direction * (dashDistance / dashDuration);
        dashUntil = Time.time + dashDuration;
        dashReadyAt = Time.time + dashCooldown;
        dashInvulnerableUntil = dashUntil + dashGraceTime;

 // Pass through enemies instead of bumping into them.
        IgnoreEnemyCollisions();

        GameFeedback.DashStarted(transform.position, direction);
    }

 private Vector3 NearestEnemyDirection()
    {
        Vector3 best = Vector3.zero;
 float bestSqr = float.MaxValue;
 foreach (EnemyHealth enemy in EnemyHealth.Alive)
        {
 if (enemy == null || enemy.IsDead) continue;
            Vector3 toEnemy = enemy.transform.position - transform.position;
            toEnemy.y = 0f;
 if (toEnemy.sqrMagnitude < bestSqr)
            {
                bestSqr = toEnemy.sqrMagnitude;
                best = toEnemy;
            }
        }
 return best;
    }

 private void IgnoreEnemyCollisions()
    {
 if (playerCollider == null) return;
 foreach (EnemyHealth enemy in EnemyHealth.Alive)
        {
 if (enemy == null) continue;
 foreach (Collider enemyCollider in enemy.GetComponentsInChildren<Collider>())
            {
                Physics.IgnoreCollision(playerCollider, enemyCollider, true);
                ignoredDuringDash.Add(enemyCollider);
            }
        }
    }

 private void RestoreEnemyCollisions()
    {
 if (playerCollider != null)
        {
 foreach (Collider enemyCollider in ignoredDuringDash)
            {
 if (enemyCollider != null) Physics.IgnoreCollision(playerCollider, enemyCollider, false);
            }
        }
        ignoredDuringDash.Clear();
    }
 
 // This function is called when a move input is detected.
 void OnMove(InputValue movementValue)
    {
 // Convert the input value into a Vector2 for movement.
        Vector2 movementVector = movementValue.Get<Vector2>();

 // Store the X and Y components of the movement.
        movementX = movementVector.x; 
        movementY = movementVector.y; 
    }

 // FixedUpdate is called once per fixed frame-rate frame.
 void FixedUpdate() 
    {
 // Dashing: move at the dash speed, then come out of it at normal running speed.
 if (IsDashing)
        {
            rb.linearVelocity = new Vector3(dashVelocity.x, rb.linearVelocity.y, dashVelocity.z);
 return;
        }
 if (dashVelocity != Vector3.zero)
        {
            Vector3 exit = dashVelocity.normalized * moveSpeed;
            rb.linearVelocity = new Vector3(exit.x, rb.linearVelocity.y, exit.z);
            dashVelocity = Vector3.zero;
        }

 // While knocked back, let the push play out instead of overriding it with input.
 if (Time.time < controlLockedUntil) return;

 // Create a 3D movement vector using the X and Y inputs, turned to match the camera so W is always "up the screen".
        Vector3 movement = InputDirection();
        movement = Vector3.ClampMagnitude(movement, 1f);

 // Steer the horizontal velocity toward the input direction (direct control, quick stops).
        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 target = movement * moveSpeed;
 float rate = movement.sqrMagnitude > 0.01f ? acceleration : deceleration;
        horizontal = Vector3.MoveTowards(horizontal, target, rate * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
    }

 
 void OnTriggerEnter(Collider other) 
    {
 // The score is final once the game has ended.
 if (gameOver) return;

 // Check if the object the player collided with has the "PickUp" tag.
 if (other.gameObject.CompareTag("PickUp")) 
        {
 // Deactivate the collided object (making it disappear).
            other.gameObject.SetActive(false);
            GameFeedback.PickUpCollected(other.transform.position);

 // Increment the count of "PickUp" objects collected.
            count = count + 1;

 // Update the count display.
            SetCountText();
        }
    }

 // Function to update the displayed count of "PickUp" objects collected.
 void SetCountText() 
    {
 // Update the count text with the current count.
        countText.text = "Score: " + count.ToString();
    }

 // Function to update the displayed health.
 void SetHealthText()
    {
 if (hpText != null)
        {
            hpText.text = "HP: " + health.ToString();
        }
    }

 // Called by the WaveManager once the last wave is cleared.
 public void Win()
    {
 if (gameOver) return;
        gameOver = true;

 // Display the win text.
        winTextObject.SetActive(true);
        winTextObject.GetComponent<TextMeshProUGUI>().text = "You Win!" + RestartHint;
        GameFeedback.GameEnded(true);
    }

private void OnCollisionEnter(Collision collision)
{
    HandleEnemyContact(collision);
}

// Staying in contact keeps hurting the player once the invulnerability time runs out.
private void OnCollisionStay(Collision collision)
{
    HandleEnemyContact(collision);
}

private void HandleEnemyContact(Collision collision)
{
 if (!collision.gameObject.CompareTag("Enemy")) return;
 if (gameOver || Time.time < invulnerableUntil || Time.time < dashInvulnerableUntil) return;

    EnemyHealth enemy = collision.gameObject.GetComponentInParent<EnemyHealth>();
 if (enemy != null && enemy.IsDead) return;

 // Push the player away from the enemy.
    Vector3 away = transform.position - collision.transform.position;
    away.y = 0f;
    TakeDamage(1, away.normalized);
}

// Removes health, starts the invulnerability window and knocks the player back.
public void TakeDamage(int amount, Vector3 knockbackDirection)
{
 if (gameOver) return;

    HitsTaken++;

    health = Mathf.Max(0, health - amount);
    invulnerableUntil = Time.time + invulnerabilityTime;
    SetHealthText();

    Vector3 velocity = rb.linearVelocity;
    Vector3 push = knockbackDirection * hurtKnockbackSpeed;
    rb.linearVelocity = new Vector3(push.x, velocity.y, push.z);
    controlLockedUntil = Time.time + hurtStunTime;
    GameFeedback.PlayerHurt(transform.position);

 if (health == 0)
    {
        Lose();
    }
}

private void Lose()
{
    gameOver = true;

 // Update the winText to display "You Lose!"
    winTextObject.gameObject.SetActive(true);
    winTextObject.GetComponent<TextMeshProUGUI>().text = "You Lose!" + RestartHint;
    GameFeedback.GameEnded(false);

 // Destroy the current object
    Destroy(gameObject); 
}


}
