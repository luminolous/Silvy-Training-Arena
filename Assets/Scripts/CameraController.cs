using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
 // Reference to the player GameObject.
 public GameObject player;

 [Header("Orbit")]
 // Degrees the camera turns around the player per pixel of horizontal mouse movement.
 public float mouseSensitivity = 0.15f;

 // Locks and hides the cursor while playing. The pause menu (Esc) frees it, clicking in the game locks it again.
 public bool lockCursor = true;

 [Header("Follow")]
 // Seconds the camera takes to catch up with the player. Small values follow tightly, larger ones feel floatier.
 public float followSmoothTime = 0.12f;

 [Header("Shake")]
 // Largest distance (world units) the camera drifts when shaking at full strength.
 public float maxShakeOffset = 0.25f;

 // Largest tilt (degrees) around the view direction at full strength.
 public float maxShakeRoll = 2.5f;

 // How fast the shake strength fades (per second).
 public float shakeDecay = 2f;

 // How fast the shake wanders. Low values sway, high values jitter.
 public float shakeFrequency = 12f;

 [Header("Kick")]
 // How fast a directional kick (a jolt along the hit direction) springs back.
 public float kickReturnSpeed = 14f;

 // The distance between the camera and the player.
 private Vector3 offset;

 // Where the camera would be without shake.
 private Vector3 basePosition;
 private Vector3 followVelocity;
 private Quaternion baseRotation;

 // Current shake strength (0 to 1). Squared when applied, so small hits shake much less than big ones.
 private static float trauma;

 // Current directional jolt, springing back to zero.
 private static Vector3 kick;

 // Camera distance from the player (1 = normal, smaller = closer), and the distance it is easing toward.
 private static float zoom = 1f;
 private static float targetZoom = 1f;

 [Header("Zoom")]
 // How fast the camera eases to a new zoom (higher = snappier). Runs on real time, so it works in slow motion.
 public float zoomSpeed = 10f;

 // Offset and rotation as they would be with the camera turned to yaw 0.
 private Vector3 offsetAtZeroYaw;
 private Quaternion rotationAtZeroYaw;
 // The point the camera looks after (the player, eased). The orbit turns around it with no easing.
 private Vector3 focus;

 // The camera's current turn around the player (degrees around Y). Movement and dashing are relative to it.
 public static float Yaw { get; private set; }

 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
 private static void ResetStatics()
    {
        trauma = 0f;
        kick = Vector3.zero;
        Yaw = 0f;
        zoom = 1f;
        targetZoom = 1f;
    }

 // Adds shake strength (0 to 1). Called by GameFeedback on hits, deaths and damage.
 public static void AddShake(float amount)
    {
 // Scaled by the Screen Shake setting (Off / Low / Normal / High).
        amount *= GameSettings.ShakeMultiplier;
        trauma = Mathf.Clamp01(trauma + amount);
    }

 // Moves the camera closer (below 1) or back to normal (1). Used by the buff cut-in and dead-eye.
 public static void SetZoom(float distanceScale)
    {
        targetZoom = Mathf.Clamp(distanceScale, 0.2f, 2f);
    }

 // Jolts the camera along a world direction (e.g. the way a hit pushed the enemy), then springs back.
 public static void AddKick(Vector3 direction, float distance)
    {
        direction.y = 0f;
 if (direction.sqrMagnitude < 0.0001f) return;
        kick += direction.normalized * distance * GameSettings.ShakeMultiplier;
        kick = Vector3.ClampMagnitude(kick, 0.6f);
    }

 // Start is called before the first frame update.
 void Start()
    {
 // Static state survives a restart (scene reload), so start clean: no zoom, shake or kick left over
 // from the previous run (e.g. winning during dead-eye left the camera zoomed in).
        zoom = 1f;
        targetZoom = 1f;
        trauma = 0f;
        kick = Vector3.zero;

 // Calculate the initial offset between the camera's position and the player's position.
        offset = transform.position - player.transform.position; 
        basePosition = transform.position;
        baseRotation = transform.rotation;

        Yaw = transform.eulerAngles.y;
        focus = player.transform.position;
        Quaternion undoYaw = Quaternion.Euler(0f, -Yaw, 0f);
        offsetAtZeroYaw = undoYaw * offset;
        rotationAtZeroYaw = undoYaw * baseRotation;

 if (lockCursor) SetCursorLocked(true);
    }

 void Update()
    {
 // Clicking in the game takes the mouse back, unless a menu or the end screen is up.
 if (!lockCursor || GameState.Paused || GameState.Over) return;

        Mouse mouse = Mouse.current;
 if (mouse != null && Cursor.lockState != CursorLockMode.Locked
            && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            SetCursorLocked(true);
        }
    }

 void OnDisable()
    {
 if (lockCursor) SetCursorLocked(false);
    }

 public static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

 // LateUpdate is called once per frame after all Update functions have been completed.
 void LateUpdate()
    {
 // Unscaled time, so following and shaking keep going during hit-stop.
 float dt = Time.unscaledDeltaTime;

 // Turn around the player with the mouse, directly with no easing (only while the cursor is locked,
 // so a free cursor never spins the view).
        Mouse mouse = Mouse.current;
 if (mouse != null && !GameState.Paused && (!lockCursor || Cursor.lockState == CursorLockMode.Locked))
        {
 // Sensitivity comes from Settings; mouseSensitivity in the Inspector is the value at the default setting (5).
            Yaw += mouse.delta.ReadValue().x * mouseSensitivity * (GameSettings.MouseDegreesPerPixel / 0.15f);
        }
        zoom = Mathf.Lerp(zoom, targetZoom, 1f - Mathf.Exp(-zoomSpeed * dt));
        Quaternion turn = Quaternion.Euler(0f, Yaw, 0f);
        offset = turn * offsetAtZeroYaw * zoom;
        baseRotation = turn * rotationAtZeroYaw;

 // Stop following once the player has been destroyed (e.g. after losing), but keep shaking.
 if (player != null)
        {
 // Ease the followed point toward the player so movement is not rigid.
            focus = Vector3.SmoothDamp(focus, player.transform.position, ref followVelocity, followSmoothTime, Mathf.Infinity, dt);
        }

 // Maintain the same offset between the camera and player throughout the game. The offset is applied
 // after the easing, so turning the camera is instant and never swings.
        basePosition = focus + offset;

        trauma = Mathf.Max(0f, trauma - shakeDecay * dt);
        kick = Vector3.Lerp(kick, Vector3.zero, 1f - Mathf.Exp(-kickReturnSpeed * dt));

 float strength = trauma * trauma;
 float t = Time.unscaledTime * shakeFrequency;
        Vector3 sway = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, 0f, Mathf.PerlinNoise(0.7f, t) - 0.5f) * (2f * strength * maxShakeOffset);
 float roll = (Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 2f * strength * maxShakeRoll;

        transform.position = basePosition + sway + kick;
        transform.rotation = baseRotation * Quaternion.Euler(0f, 0f, roll);
    }
}
