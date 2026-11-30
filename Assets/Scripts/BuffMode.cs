using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// The sword buff:
// 1. Picking up the buff (from nothing): slow-motion cut-in, camera zoom, sticker above the player,
//    then buff mode starts: longer blade, glowing screen edges, and a stack counter (10 by default).
//    Picking it up again while active only refills the stacks.
// 2. Every swing (slash or spin, hit or miss) uses one stack.
// 3. At 0 stacks: "dead-eye" — the game slows right down, the camera zooms in, the colors change and a
//    heartbeat plays, until the player presses F (or B / Circle on a gamepad).
// 4. F throws the sword straight ahead (the way the camera faces). It pierces everything in its path.
//    Then buff mode ends.
public class BuffMode : MonoBehaviour
{
    public enum State { Inactive, Active, UltimateReady, Throwing }

    public static BuffMode Instance { get; private set; }

    [Header("References")]
    public SwordController sword;
    public PlayerController player;

    // Global volume with the dead-eye color grading; its weight fades in and out.
    public Volume deadEyeVolume;

    public Sprite stickerSprite;
    public Material spriteMaterial;

    [Header("Buff Look")]
    // Global volume with the buff color grading (warmer, more saturated); fades in while buffed.
    public Volume buffVolume;

    // Rotating magic circle on the floor under the player.
    public Sprite magicCircleSprite;

    // Soft orb left behind as an afterimage while moving fast or dashing.
    public Sprite ghostOrbSprite;

    // Tiny pixel ember for the aura flames rising from the player.
    public Sprite emberSprite;

    // Size of the magic circle (1 = 3 units across).
    public float magicCircleScale = 0.85f;

    // Degrees per second the circle turns (three times faster in dead-eye).
    public float magicCircleSpin = 60f;

    // Afterimages appear when the player moves faster than this (units per second), or dashes.
    public float afterimageSpeed = 4f;
    public float afterimageInterval = 0.05f;

    [Header("Buff")]
    // Swings available before the ultimate is ready.
    public int stacks = 10;
    public float lengthMultiplier = 1.8f;

    [Header("Cut-in")]
    // Game speed during the pickup cut-in.
    public float cutInSlowMo = 0.25f;

    // Real-time seconds the cut-in lasts (the sticker shows for this long).
    public float cutInDuration = 0.9f;

    // Camera distance during the cut-in (1 = normal, smaller = closer).
    public float cutInZoom = 0.6f;

    // How high above the player the sticker floats (world units).
    public float stickerHeight = 2.2f;

    [Header("Dead-eye")]
    public float deadEyeSlowMo = 0.2f;
    public float deadEyeZoom = 0.75f;

    // Real-time seconds the dead-eye colors take to fade in or out.
    public float deadEyeFadeTime = 0.25f;

    [Header("Throw")]
    public int throwDamage = 5;
    public float throwSpeed = 32f;
    public float throwRange = 26f;
    public float throwKnockback = 12f;

    // Half the width of the path the thrown sword clears.
    public float throwHitRadius = 0.9f;

    // Size of the thrown sword compared to the normal one.
    public float throwScale = 2.2f;

    public State CurrentState { get; private set; } = State.Inactive;
    public int StacksLeft { get; private set; }

    // While true, normal slashes and spins are disabled.
    public bool BlocksAttacks => CurrentState == State.UltimateReady || CurrentState == State.Throwing;

    private Coroutine cutInRoutine;
    private SpriteRenderer magicCircle;
    private float circleYaw;
    private float nextEmberAt;
    private float nextAfterimageAt;
    private bool afterimagePink;
    private Rigidbody playerBody;

    // Embers and afterimages get their own copy of the sprite material, so they are never batched together
    // with other effects (a batched slash arc could end up drawn with the ember's texture).
    private Material auraMaterial;

    void Awake()
    {
        Instance = this;
        if (spriteMaterial != null)
        {
            auraMaterial = new Material(spriteMaterial);
            auraMaterial.name = spriteMaterial.name + " (Aura)";
        }
        if (deadEyeVolume != null) deadEyeVolume.weight = 0f;
        if (buffVolume != null) buffVolume.weight = 0f;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (auraMaterial != null) Destroy(auraMaterial);
    }

    void Update()
    {
        // Dead-eye colors follow the state.
        if (deadEyeVolume != null)
        {
            float target = CurrentState == State.UltimateReady ? 1f : 0f;
            deadEyeVolume.weight = Mathf.MoveTowards(deadEyeVolume.weight, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, deadEyeFadeTime));
        }

        // Buff colors: full while buffed, half during dead-eye (its own grading takes over), none otherwise.
        if (buffVolume != null)
        {
            float target = CurrentState == State.Active ? 1f : (CurrentState == State.UltimateReady ? 0.5f : 0f);
            buffVolume.weight = Mathf.MoveTowards(buffVolume.weight, target, Time.unscaledDeltaTime / 0.4f);
        }

        if (CurrentState != State.Inactive && player != null) UpdateAura();

        // The player died mid-buff: put everything back.
        if (player == null && CurrentState != State.Inactive)
        {
            EndBuff();
            return;
        }

        if (CurrentState == State.UltimateReady && !GameState.Paused && ThrowPressed()) Throw();
    }

    // Called by the SwordBuff pickup.
    public void Activate(Vector3 pickupPosition)
    {
        if (CurrentState == State.UltimateReady || CurrentState == State.Throwing) return;

        if (CurrentState == State.Active)
        {
            // Already buffed: just refill the stacks, no cut-in.
            StacksLeft = stacks;
            GameFeedback.BuffCollected(pickupPosition);
            return;
        }

        CurrentState = State.Active;
        StacksLeft = stacks;
        if (sword != null) sword.SetLengthBuff(true, lengthMultiplier);
        CreateAura();
        GameFeedback.BuffActivated(pickupPosition);
        cutInRoutine = StartCoroutine(CutIn());
    }

    // Called by SwordController at the start of every slash and spin.
    public void RegisterSwing()
    {
        if (CurrentState != State.Active) return;
        StacksLeft = Mathf.Max(0, StacksLeft - 1);
        if (StacksLeft == 0) EnterDeadEye();
    }

    private IEnumerator CutIn()
    {
        if (stickerSprite != null && player != null)
        {
            BuffSticker.Spawn(stickerSprite, spriteMaterial, player.transform, cutInDuration, stickerHeight);
        }

        TimeControl.SlowMo = cutInSlowMo;
        CameraController.SetZoom(cutInZoom);
        yield return new WaitForSecondsRealtime(cutInDuration);

        // Dead-eye may have taken over (very fast swinging); only undo what the cut-in set.
        if (CurrentState == State.Active)
        {
            TimeControl.SlowMo = 1f;
            CameraController.SetZoom(1f);
        }
        cutInRoutine = null;
    }

    private void EnterDeadEye()
    {
        if (cutInRoutine != null)
        {
            StopCoroutine(cutInRoutine);
            cutInRoutine = null;
        }

        CurrentState = State.UltimateReady;
        TimeControl.SlowMo = deadEyeSlowMo;
        CameraController.SetZoom(deadEyeZoom);
        GameFeedback.UltimateReady();
    }

    private static bool ThrowPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        return (keyboard != null && keyboard.fKey.wasPressedThisFrame)
            || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
    }

    private void Throw()
    {
        CurrentState = State.Throwing;
        TimeControl.SlowMo = 1f;
        CameraController.SetZoom(1f);

        // Straight ahead, the way the camera faces ("up the screen").
        Vector3 direction = Quaternion.Euler(0f, CameraController.Yaw, 0f) * Vector3.forward;
        Vector3 start = player.transform.position + Vector3.up * 0.2f + direction * 0.6f;
        GameFeedback.UltimateThrow(start, direction);

        GameObject visual = null;
        if (sword != null && sword.swordVisual != null)
        {
            visual = Instantiate(sword.swordVisual.gameObject);
            visual.SetActive(true);
            visual.transform.localScale = Vector3.one * throwScale;
            TrailRenderer trail = visual.GetComponentInChildren<TrailRenderer>();
            if (trail != null)
            {
                trail.Clear();
                trail.emitting = true;
                trail.widthMultiplier *= throwScale;
            }
            sword.SetHidden(true);
        }

        SwordProjectile.Launch(visual, start, direction, throwSpeed, throwRange, throwDamage, throwKnockback,
            throwHitRadius, EndBuff);
    }

    // ---------- Aura ----------

    private void CreateAura()
    {
        if (player != null) playerBody = player.GetComponent<Rigidbody>();
        if (magicCircleSprite == null || magicCircle != null) return;

        GameObject circleObject = new GameObject("Buff Magic Circle");
        magicCircle = circleObject.AddComponent<SpriteRenderer>();
        magicCircle.sprite = magicCircleSprite;
        if (spriteMaterial != null) magicCircle.sharedMaterial = spriteMaterial;
        magicCircle.shadowCastingMode = ShadowCastingMode.Off;
        magicCircle.receiveShadows = false;
        magicCircle.sortingOrder = -2;
        circleObject.transform.localScale = Vector3.zero;
    }

    private void DestroyAura()
    {
        if (magicCircle != null) Destroy(magicCircle.gameObject);
        magicCircle = null;
    }

    // Magic circle under the player, embers rising from the ball, afterimages when moving fast.
    // Runs on real time so it stays lively in slow motion.
    private void UpdateAura()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        bool deadEye = CurrentState == State.UltimateReady;
        Vector3 position = player.transform.position;

        if (magicCircle != null)
        {
            circleYaw += magicCircleSpin * (deadEye ? 3f : 1f) * dt;
            magicCircle.transform.position = new Vector3(position.x, 0.04f, position.z);
            magicCircle.transform.rotation = Quaternion.Euler(0f, circleYaw, 0f) * Quaternion.Euler(90f, 0f, 0f);

            // Grows in when buff starts, breathes, and swells during dead-eye.
            float target = magicCircleScale * (deadEye ? 1.25f : 1f) * (1f + 0.05f * Mathf.Sin(now * 4f));
            float current = magicCircle.transform.localScale.x;
            float scale = Mathf.Lerp(current, target, 1f - Mathf.Exp(-8f * dt));
            magicCircle.transform.localScale = Vector3.one * scale;
            Color c = Color.white;
            c.a = 0.65f + 0.25f * Mathf.Sin(now * (deadEye ? 10f : 3f));
            magicCircle.color = c;
        }

        // Embers drifting up from the ball.
        if (emberSprite != null && now >= nextEmberAt)
        {
            nextEmberAt = now + (deadEye ? 0.02f : 0.04f);
            Vector2 offset = Random.insideUnitCircle * 0.45f;
            Vector3 start = position + new Vector3(offset.x, -0.3f, offset.y);
            Color color = Random.value < 0.5f ? new Color(1f, 0.42f, 0.84f) : new Color(0.3f, 0.91f, 1f);
            SpriteEffect.Spawn(emberSprite, auraMaterial, start, SpriteEffect.Facing.Billboard,
                Random.Range(0.4f, 0.7f), 1.6f, 0.4f, color, 0f, 0f, null,
                new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.5f, 2.6f), Random.Range(-0.3f, 0.3f)));
        }

        // Afterimages while moving fast or dashing.
        if (ghostOrbSprite != null && playerBody != null && Time.time >= nextAfterimageAt)
        {
            Vector3 velocity = playerBody.linearVelocity;
            velocity.y = 0f;
            if (velocity.magnitude >= afterimageSpeed || player.IsDashing)
            {
                nextAfterimageAt = Time.time + afterimageInterval;
                afterimagePink = !afterimagePink;
                Color color = afterimagePink ? new Color(1f, 0.42f, 0.84f, 0.55f) : new Color(0.3f, 0.91f, 1f, 0.55f);
                SpriteEffect.Spawn(ghostOrbSprite, auraMaterial, position, SpriteEffect.Facing.Billboard,
                    0.25f, 1f, 0.75f, color);
            }
        }
    }

    // Ends buff mode right away (game over). Normal speed, normal camera, no prompt.
    public void ForceEnd()
    {
        if (CurrentState != State.Inactive) EndBuff();
    }

    private void EndBuff()
    {
        if (cutInRoutine != null)
        {
            StopCoroutine(cutInRoutine);
            cutInRoutine = null;
        }

        CurrentState = State.Inactive;
        StacksLeft = 0;
        DestroyAura();
        TimeControl.SlowMo = 1f;
        CameraController.SetZoom(1f);
        GameFeedback.StopHeartbeat();
        if (sword != null)
        {
            sword.SetLengthBuff(false, 1f);
            sword.SetHidden(false);
        }
    }
}
