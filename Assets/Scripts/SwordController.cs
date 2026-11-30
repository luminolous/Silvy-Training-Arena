using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// A floating sword that only appears while attacking.
// - Slash: an arc that auto-aims at the nearest enemy (no mouse cursor), alternating direction each time.
//   Left mouse button, J on the keyboard, or the west face button on a gamepad.
// - Spin: one full 360° turn that hits everything around the player, with a cooldown.
//   Right mouse button, K on the keyboard, or the north face button on a gamepad.
// This lives on its own pivot object (not a child of the ball), so the ball's rotation never
// spins the sword.
public class SwordController : MonoBehaviour
{
    [Header("References")]
    // The player ball the sword follows.
    public Transform player;

    // Child holding the sword mesh. The blade points along its local +Z.
    public Transform swordVisual;

    // Trail on the blade tip, only emitting while slashing.
    public TrailRenderer trail;

    [Header("Shape")]
    // Distance from the ball's center to the ball's surface (where the floating gap starts).
    public float handleOffset = 0.55f;

    // Distance from the ball's center to the blade tip at normal length, not counting the floating gap.
    public float swordLength = 1.6f;

    [Header("Floating")]
    // Empty space between the ball and the grip, so the sword floats instead of touching the ball.
    public float floatGap = 0.25f;

    // Height above the ball's center the sword floats at.
    public float hoverHeight = 0.25f;

    // Gentle up-and-down drift while the sword is out.
    public float bobAmplitude = 0.05f;
    public float bobFrequency = 6f;

    // Degrees the tip dips toward the ground.
    public float pitchDown = 8f;

    // Degrees the blade rolls into the direction of the swing.
    public float swingRoll = 25f;

    [Header("Appear / Disappear")]
    // Seconds the sword takes to pop in when an attack starts.
    public float appearDuration = 0.08f;

    // Seconds the sword stays after the last slash, so quick combos do not flicker.
    public float lingerDuration = 0.15f;

    // Seconds the sword takes to shrink away.
    public float disappearDuration = 0.2f;

    // How far toward the ball the sword starts when popping in (it slides out into place).
    public float slideDistance = 0.35f;

    [Header("Slash")]
    // Degrees swept by one slash.
    public float slashArc = 150f;

    // Seconds one slash takes.
    public float slashDuration = 0.2f;

    public int slashDamage = 1;
    public float knockbackForce = 7f;

    // Extra degrees on both sides of the blade, so enemies at its edge still get hit.
    public float hitAnglePadding = 15f;

    [Header("Critical Hits")]
    // Chance (0 to 1) for each hit on an enemy to be critical.
    [Range(0f, 1f)] public float critChance = 0.1f;

    // Damage is multiplied by this on a critical hit (slash 1 becomes 2, spin 2 becomes 4).
    public int critMultiplier = 2;

    // Extra reach past the blade tip that still counts as a hit (the tip touching the slime's outline).
    public float tipTolerance = 0.3f;

    [Header("Spin Skill")]
    public int spinDamage = 2;
    public float spinKnockbackForce = 11f;

    // Seconds the full turn takes.
    public float spinDuration = 0.35f;

    // Seconds before the spin can be used again.
    public float spinCooldown = 5f;

    // Degrees the blade rolls while spinning (more than a slash, so the spin reads differently).
    public float spinRoll = 40f;

    [Header("Length Buff")]
    // How fast the blade grows or shrinks when the buff starts or ends (multiplier per second).
    public float lengthChangeSpeed = 4f;

    // Seconds the sword shows itself after picking up a buff, so the player sees the longer blade.
    public float buffShowDuration = 0.6f;

    [Header("Auto Aim")]
    // Enemies farther than this are ignored; with none in range the slash goes the way the player faces.
    public float autoAimRange = 8f;

    [Header("Feel")]
    // Short freeze when the blade connects, so hits feel heavy.
    public float hitStopDuration = 0.06f;

    private float lengthMultiplier = 1f;
    private float buffMultiplier = 1f;
    private bool buffActive;
    private bool hidden;
    private float currentYaw;
    private float facingYaw;
    private int swingDirection = 1;
    private bool isSwinging;
    private bool isSpinning;
    private bool attackBuffered;
    private bool spinBuffered;
    private bool hitStopActive;
    private bool currentSweepIsSpin;
    private float hideAt;
    private float spinReadyAt;
    private float appearProgress;     // 0 hidden, 1 fully out
    private float baseTrailWidth = 1f;
    private Rigidbody playerBody;
    private readonly HashSet<EnemyHealth> hitThisSwing = new HashSet<EnemyHealth>();

    // Copy of the living enemies, because a hit can kill an enemy and change the original list.
    private readonly List<EnemyHealth> hitCandidates = new List<EnemyHealth>();

    // Distance from the ball's center to the blade tip, including the floating gap and any length buff.
    public float Reach => handleOffset + floatGap + (swordLength - handleOffset) * lengthMultiplier;

    public bool IsSwinging => isSwinging;

    // Seconds until the spin is ready again (0 when ready).
    public float SpinCooldownRemaining => Mathf.Max(0f, spinReadyAt - Time.time);

    // 1 right after spinning, 0 when ready.
    public float SpinCooldown01 => spinCooldown > 0f ? Mathf.Clamp01(SpinCooldownRemaining / spinCooldown) : 0f;

    public bool SpinReady => SpinCooldownRemaining <= 0f;

    public bool IsBuffed => buffActive;

    void Start()
    {
        if (player != null) playerBody = player.GetComponent<Rigidbody>();
        if (trail != null)
        {
            trail.emitting = false;
            baseTrailWidth = trail.widthMultiplier;
        }
        appearProgress = 0f;
        UpdateVisual();
    }

    void Update()
    {
        // Hide the sword once the player is gone (e.g. after losing).
        if (player == null)
        {
            gameObject.SetActive(false);
            return;
        }

        // The buff's dead-eye and throw replace normal attacks.
        BuffMode buffMode = BuffMode.Instance;
        bool attacksBlocked = (buffMode != null && buffMode.BlocksAttacks) || GameState.Paused;

        if (!attacksBlocked && AttackPressed())
        {
            // A press during a swing is remembered and fires right after it, so fast pressing chains slashes.
            if (isSwinging) attackBuffered = true;
            else StartCoroutine(Slash());
        }

        if (!attacksBlocked && SpinPressed() && SpinReady)
        {
            if (isSwinging) spinBuffered = true;
            else StartCoroutine(Spin());
        }

        // Grow toward the buffed length while the buff lasts, shrink back after.
        float targetLength = buffActive ? buffMultiplier : 1f;
        lengthMultiplier = Mathf.MoveTowards(lengthMultiplier, targetLength, lengthChangeSpeed * Time.deltaTime);
        if (trail != null) trail.widthMultiplier = baseTrailWidth * lengthMultiplier;

        // Pop in quickly when attacking, shrink away after the linger time.
        bool shouldShow = isSwinging || Time.time < hideAt;
        float duration = shouldShow ? appearDuration : disappearDuration;
        float direction = shouldShow ? 1f : -1f;
        appearProgress = Mathf.Clamp01(appearProgress + direction * Time.deltaTime / Mathf.Max(0.01f, duration));
    }

    void LateUpdate()
    {
        if (player == null) return;

        transform.position = player.position;

        // Remember which way the player moves, for attacks with no enemy in range.
        if (playerBody != null)
        {
            Vector3 velocity = playerBody.linearVelocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude > 0.25f)
            {
                facingYaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            }
        }

        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        UpdateVisual();
    }

    void OnDisable()
    {
        // Never leave the game frozen if this object goes away mid hit-stop.
        if (hitStopActive)
        {
            TimeControl.HitStop = false;
            hitStopActive = false;
        }
        isSwinging = false;
        isSpinning = false;
        attackBuffered = false;
        spinBuffered = false;
    }

    // Turns the longer blade on or off (called by BuffMode). The blade grows and shrinks smoothly.
    public void SetLengthBuff(bool active, float multiplier)
    {
        buffActive = active;
        if (active)
        {
            buffMultiplier = Mathf.Max(1f, multiplier);

            // Flash the sword out so the player sees it grow.
            hideAt = Mathf.Max(hideAt, Time.time + buffShowDuration);
        }
    }

    // Hides the sword completely (while its copy is thrown).
    public void SetHidden(bool value)
    {
        hidden = value;
        if (hidden && trail != null) trail.emitting = false;
    }

    private static bool AttackPressed()
    {
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        return (mouse != null && mouse.leftButton.wasPressedThisFrame)
            || (keyboard != null && keyboard.jKey.wasPressedThisFrame)
            || (gamepad != null && gamepad.buttonWest.wasPressedThisFrame);
    }

    private static bool SpinPressed()
    {
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        return (mouse != null && mouse.rightButton.wasPressedThisFrame)
            || (keyboard != null && keyboard.kKey.wasPressedThisFrame)
            || (gamepad != null && gamepad.buttonNorth.wasPressedThisFrame);
    }

    // Places, scales and tilts the sword for the current appear progress.
    private void UpdateVisual()
    {
        if (swordVisual == null) return;

        bool visible = appearProgress > 0.001f && !hidden;
        if (swordVisual.gameObject.activeSelf != visible) swordVisual.gameObject.SetActive(visible);
        if (!visible) return;

        // Appearing overshoots a little and settles (a "pop"); disappearing starts slow and speeds up.
        bool appearing = isSwinging || Time.time < hideAt;
        float shown = appearing ? EaseOutBack(appearProgress) : EaseOutQuad(appearProgress);
        float placement = Mathf.Clamp01(shown);

        float bob = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
        swordVisual.localPosition = new Vector3(
            0f,
            hoverHeight + bob,
            handleOffset + floatGap - (1f - placement) * slideDistance);

        float roll = 0f;
        if (isSpinning) roll = spinRoll * swingDirection;
        else if (isSwinging) roll = swingRoll * swingDirection;
        swordVisual.localRotation = Quaternion.Euler(pitchDown, 0f, roll);
        swordVisual.localScale = new Vector3(shown, shown, shown * lengthMultiplier);
    }

    // Yaw (degrees around Y) toward the nearest living enemy in range, or the player's facing if none.
    private float ChooseTargetYaw()
    {
        EnemyHealth nearest = null;
        float bestSqr = autoAimRange * autoAimRange;
        Vector3 center = player.position;

        foreach (EnemyHealth enemy in EnemyHealth.Alive)
        {
            if (enemy == null || enemy.IsDead) continue;
            Vector3 toEnemy = enemy.transform.position - center;
            toEnemy.y = 0f;
            float sqr = toEnemy.sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                nearest = enemy;
            }
        }

        if (nearest == null) return facingYaw;

        Vector3 direction = nearest.transform.position - center;
        return direction.sqrMagnitude > 0.0001f ? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg : facingYaw;
    }

    private IEnumerator Slash()
    {
        float centerYaw = ChooseTargetYaw();
        float startYaw = centerYaw - swingDirection * slashArc * 0.5f;
        float endYaw = centerYaw + swingDirection * slashArc * 0.5f;
        yield return Sweep(startYaw, endYaw, slashDuration, slashDamage, knockbackForce, false);
    }

    private IEnumerator Spin()
    {
        spinReadyAt = Time.time + spinCooldown;

        // Start a little behind the nearest enemy so the blade reaches it early in the turn.
        float startYaw = ChooseTargetYaw() - swingDirection * 30f;
        float endYaw = startYaw + swingDirection * 360f;
        yield return Sweep(startYaw, endYaw, spinDuration, spinDamage, spinKnockbackForce, true);
    }

    // Moves the blade from startYaw to endYaw, hitting every enemy it passes once.
    private IEnumerator Sweep(float startYaw, float endYaw, float duration, int damage, float knockback, bool spin)
    {
        isSwinging = true;
        isSpinning = spin;
        hitThisSwing.Clear();
        bool hitStopUsed = false;

        currentYaw = startYaw;
        float previousYaw = startYaw;

        // Jump the sword to the start of the swing right now, before the trail starts recording.
        // Otherwise the trail draws one long straight streak from the previous swing's end to this
        // swing's start, right across the ball (very visible with the long buffed blade).
        transform.SetPositionAndRotation(player.position, Quaternion.Euler(0f, currentYaw, 0f));
        UpdateVisual();

        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }

        GameFeedback.SwordSwing(player, (startYaw + endYaw) * 0.5f, Reach, spin, swingDirection, duration);
        if (BuffMode.Instance != null) BuffMode.Instance.RegisterSwing();
        currentSweepIsSpin = spin;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;

            // Slash: ease-out (fast start, soft finish). Spin: ease-in-out (winds up, whips round, settles).
            float x = Mathf.Clamp01(t);
            float eased = spin ? EaseInOutQuad(x) : 1f - Mathf.Pow(1f - x, 3f);
            currentYaw = Mathf.LerpUnclamped(startYaw, endYaw, eased);

            if (DetectHits(previousYaw, currentYaw, damage, knockback) && !hitStopUsed && hitStopDuration > 0f)
            {
                hitStopUsed = true;
                StartCoroutine(HitStop());
            }

            previousYaw = currentYaw;
            yield return null;
        }

        if (trail != null) trail.emitting = false;
        swingDirection = -swingDirection;
        isSwinging = false;
        isSpinning = false;
        hideAt = Mathf.Max(hideAt, Time.time + lingerDuration);

        // The spin goes first if both were queued, since it is the deliberate move.
        if (spinBuffered)
        {
            spinBuffered = false;
            attackBuffered = false;
            if (SpinReady) StartCoroutine(Spin());
        }
        else if (attackBuffered)
        {
            attackBuffered = false;
            StartCoroutine(Slash());
        }
    }

    // Hits every enemy the blade swept over between fromYaw and toYaw this frame.
    // Each enemy is treated as a circle the size of its sprite (EnemyHealth.hitRadius), so the blade tip
    // touching the visible slime counts. A math test is used instead of a collider on the blade,
    // because a fast-spinning collider can pass through enemies between physics steps.
    private bool DetectHits(float fromYaw, float toYaw, int damage, float knockback)
    {
        bool hitAny = false;
        Vector3 center = player.position;
        float sweep = toYaw - fromYaw;
        float sweepSign = sweep >= 0f ? 1f : -1f;
        float reach = Reach;

        hitCandidates.Clear();
        hitCandidates.AddRange(EnemyHealth.Alive);

        foreach (EnemyHealth enemy in hitCandidates)
        {
            if (enemy == null || enemy.IsDead || hitThisSwing.Contains(enemy)) continue;

            Vector3 toEnemy = enemy.transform.position - center;
            toEnemy.y = 0f;
            float distance = toEnemy.magnitude;
            float radius = enemy.hitRadius;

            // Out of reach: the nearest edge of the enemy is past the blade tip.
            if (distance - radius > reach + tipTolerance) continue;

            float enemyYaw = distance > 0.0001f ? Mathf.Atan2(toEnemy.x, toEnemy.z) * Mathf.Rad2Deg : fromYaw;

            // Half the angle the enemy covers as seen from the ball, so wide or close enemies are easier to hit.
            float enemyHalfAngle = distance > radius ? Mathf.Asin(radius / distance) * Mathf.Rad2Deg : 180f;
            float padding = hitAnglePadding + enemyHalfAngle;

            // How far past the blade's previous angle the enemy is, measured in the swing direction.
            float offset = Mathf.DeltaAngle(fromYaw, enemyYaw) * sweepSign;
            if (offset < -padding || offset > Mathf.Abs(sweep) + padding) continue;

            hitThisSwing.Add(enemy);
            Vector3 pushDirection = distance > 0.0001f ? toEnemy / distance : transform.forward;

            bool critical = Random.value < critChance;
            int dealt = critical ? damage * critMultiplier : damage;

            // Sparks at the point where the blade meets the enemy's edge; the critical star sits on the enemy itself.
            float contactDistance = Mathf.Clamp(distance - radius * 0.5f, 0f, reach);
            Vector3 contact = center + pushDirection * contactDistance + Vector3.up * 0.3f;
            GameFeedback.SwordHit(contact, enemy.transform.position, pushDirection, currentSweepIsSpin, dealt, critical);
            enemy.TakeHit(dealt, pushDirection * knockback);
            hitAny = true;
        }

        return hitAny;
    }

    private IEnumerator HitStop()
    {
        if (hitStopActive) yield break;
        hitStopActive = true;
        TimeControl.HitStop = true;
        yield return new WaitForSecondsRealtime(hitStopDuration);
        TimeControl.HitStop = false;
        hitStopActive = false;
    }

    // Scene view (and Game view with Gizmos on): the real hit range. Yellow ring = blade tip,
    // orange ring = tip plus tolerance. An enemy counts as hit when its hitRadius circle reaches the orange ring.
    void OnDrawGizmosSelected()
    {
        Vector3 center = player != null ? player.position : transform.position;
        Gizmos.color = Color.yellow;
        DrawCircle(center, Reach);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        DrawCircle(center, Reach + tipTolerance);
    }

    private static void DrawCircle(Vector3 center, float radius)
    {
        const int segments = 48;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }

    // Overshoots slightly past 1 before settling.
    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private static float EaseOutQuad(float x)
    {
        return 1f - (1f - x) * (1f - x);
    }

    private static float EaseInOutQuad(float x)
    {
        return x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) * 0.5f;
    }
}
