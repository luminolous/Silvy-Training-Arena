using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Central place for game feel: sound effects, particle bursts and camera shake, plus restarting
// after the game ends. Other scripts call the static methods (GameFeedback.EnemyDeath(...) and so on);
// they do nothing if there is no GameFeedback in the scene.
public class GameFeedback : MonoBehaviour
{
    public enum Sfx { Slash, Spin, Hit, EnemyDeath, EnemySpawn, PickUp, Buff, Hurt, WaveStart, WaveClear, Win, Lose, Dash }

    [Header("Audio")]
    public AudioClip slash;
    public AudioClip spin;
    public AudioClip hit;
    public AudioClip enemyDeath;
    public AudioClip enemySpawn;
    public AudioClip pickUp;
    public AudioClip buff;
    public AudioClip hurt;
    public AudioClip waveStart;
    public AudioClip waveClear;
    public AudioClip win;
    public AudioClip lose;

    // Falls back to a low-pitched slash when empty.
    public AudioClip dash;

    [Header("Buff Mode Audio")]
    public AudioClip buffActivate;
    public AudioClip ultimateReady;

    // Loops while the game waits for the throw.
    public AudioClip heartbeat;
    public AudioClip throwSword;

    // Played on a perfect wave (no hit taken).
    public AudioClip perfect;

    [Range(0f, 1f)] public float masterVolume = 0.8f;

    // How many sounds can play at the same time.
    public int voices = 12;

    [Header("VFX")]
    // Material for the particle bursts (vertex colors).
    public Material particleMaterial;

    // Unlit sprite material for the sprite effects below.
    public Material spriteMaterial;

    public Sprite slashArc;
    public Sprite spinRing;
    public Sprite shockwave;
    public Sprite impactStar;

    // Digit sprites 0-9, for damage numbers.
    public Sprite[] digits = new Sprite[10];

    // Raised when the game is won (true) or lost (false). The HUD shows the end screen.
    public static event System.Action<bool> Ended;

    // Raised for a brief full-screen color flash (color, seconds). The HUD draws it.
    public static event System.Action<Color, float> ScreenFlash;

    [Header("Restart")]
    // Seconds after winning or losing before R (or Start on a gamepad) restarts the scene.
    public float restartDelay = 1f;

    private static GameFeedback instance;
    private AudioSource[] sources;
    private int nextSource;
    private ParticleSystem particles;
    private float restartAllowedAt = -1f;
    private AudioSource heartbeatSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Ended = null;
        ScreenFlash = null;
    }

    void Awake()
    {
        instance = this;
        GameState.NewRun();
        TimeControl.ResetAll();

        sources = new AudioSource[Mathf.Max(1, voices)];
        for (int i = 0; i < sources.Length; i++)
        {
            sources[i] = gameObject.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].spatialBlend = 0f;   // 2D: the camera always sees the whole fight
        }

        heartbeatSource = gameObject.AddComponent<AudioSource>();
        heartbeatSource.playOnAwake = false;
        heartbeatSource.loop = true;
        heartbeatSource.spatialBlend = 0f;

        CreateParticleSystem();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        if (restartAllowedAt < 0f || Time.unscaledTime < restartAllowedAt || GameState.Paused) return;

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        if ((keyboard != null && keyboard.rKey.wasPressedThisFrame) || (gamepad != null && gamepad.startButton.wasPressedThisFrame))
        {
            TimeControl.ResetAll();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    // ---------- Events other scripts call ----------

    public static void SwordSwing(bool isSpin)
    {
        Play(isSpin ? Sfx.Spin : Sfx.Slash, isSpin ? 0.9f : 0.6f, 0.12f);
    }

    // The arc (slash) or ring (spin) drawn on the ground around the player for one swing.
    public static void SwordSwing(Transform player, float centerYaw, float reach, bool isSpin, int swingDirection, float duration)
    {
        SwordSwing(isSpin);
        if (instance == null || player == null) return;

        // The sprites are 64 px at 16 px per unit (4 units wide), so a scale of reach / 1.95 reaches the blade tip.
        float scale = reach / 1.95f;
        Vector3 position = player.position + Vector3.up * 0.05f;
        if (isSpin)
        {
            SpriteEffect.Spawn(instance.spinRing, instance.spriteMaterial, position, SpriteEffect.Facing.Flat,
                duration + 0.15f, scale * 0.7f, scale * 1.1f, Color.white, centerYaw, swingDirection * 900f, player);
            Flash(new Color(1f, 0.42f, 0.84f, 0.18f), 0.15f);
        }
        else
        {
            SpriteEffect.Spawn(instance.slashArc, instance.spriteMaterial, position, SpriteEffect.Facing.Flat,
                duration + 0.08f, scale * 0.85f, scale * 1.05f, Color.white, centerYaw, 0f, player);
        }
    }

    // contact: where the blade met the enemy (sparks). enemyPosition: the enemy's feet (critical star, damage number).
    public static void SwordHit(Vector3 contact, Vector3 enemyPosition, Vector3 direction, bool isSpin, int damage, bool critical)
    {
        SwordHit(contact, direction, isSpin);
        if (instance == null) return;

        Vector3 above = enemyPosition + Vector3.up * 0.5f;
        if (critical)
        {
            // Critical: big star on the enemy, higher-pitched second hit sound, extra shake, hot pink number.
            SpriteEffect.Spawn(instance.impactStar, instance.spriteMaterial, above, SpriteEffect.Facing.Billboard,
                0.28f, 0.8f, 2.2f, Color.white, 0f, 1f);
            Burst(above, 12, new Color(1f, 0.88f, 0.54f), 3f, 7f, 0.2f, 0.35f, Vector3.up, 0.9f);
            Play(Sfx.Hit, 0.7f, 0.05f, 1.6f);
            CameraController.AddShake(0.15f);
            DamageNumber(above + Vector3.up * 0.5f, damage, new Color(1f, 0.24f, 0.54f), 2.4f);
        }
        else
        {
            DamageNumber(above + Vector3.up * 0.5f, damage, isSpin ? new Color(1f, 0.88f, 0.54f) : Color.white);
        }
    }

    // Pixel digits that pop up, float and fade.
    public static void DamageNumber(Vector3 position, int value, Color color, float popScale = 1.6f)
    {
        if (instance == null || instance.digits == null || instance.digits.Length < 10) return;

        string text = Mathf.Max(0, value).ToString();
        GameObject root = new GameObject("FX Damage " + text);
        root.transform.position = position;
        const float digitWidth = 5f / 16f;   // 5 px digits at 16 px per unit, touching outlines
        for (int i = 0; i < text.Length; i++)
        {
            Sprite sprite = instance.digits[text[i] - '0'];
            if (sprite == null) continue;
            GameObject digit = new GameObject(text[i].ToString());
            digit.transform.SetParent(root.transform, false);
            digit.transform.localPosition = new Vector3((i - (text.Length - 1) * 0.5f) * digitWidth, 0f, 0f);
            SpriteRenderer spriteRenderer = digit.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sharedMaterial = instance.spriteMaterial;
            spriteRenderer.color = color;
            spriteRenderer.sortingOrder = 10;
        }

        SpriteEffect effect = SpriteEffect.Spawn(null, null, position + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f),
            SpriteEffect.Facing.Billboard, 0.6f, popScale, popScale > 2f ? 1.5f : 1f, color, 0f, 0f, null, Vector3.up * 1.4f, true);
        root.transform.SetParent(effect.transform, false);
        root.transform.localPosition = Vector3.zero;
        root.name = "Digits";
        effect.Refresh();
    }

    private static void Flash(Color color, float duration)
    {
        ScreenFlash?.Invoke(color, duration);
    }

    public static void SwordHit(Vector3 position, Vector3 direction, bool isSpin)
    {
        Play(Sfx.Hit, 0.9f, 0.15f);
        Burst(position, isSpin ? 22 : 14, new Color(1f, 0.95f, 0.7f), 4f, 10f, 0.18f, 0.25f, direction, 0.6f);
        Burst(position, 6, new Color(1f, 0.42f, 0.84f), 2f, 6f, 0.22f, 0.3f, direction, 0.9f);
        CameraController.AddShake(isSpin ? 0.22f : 0.12f);
        CameraController.AddKick(direction, isSpin ? 0.08f : 0.12f);
    }

    public static void EnemyDeath(Vector3 position, Color color)
    {
        Play(Sfx.EnemyDeath, 0.8f, 0.1f);
        Burst(position, 34, color, 2.5f, 8f, 0.3f, 0.6f, Vector3.zero, 1f);
        Burst(position, 12, new Color(0.3f, 0.91f, 1f), 3f, 7f, 0.2f, 0.45f, Vector3.zero, 1f);
        Burst(position, 8, Color.white, 1f, 3f, 0.45f, 0.25f, Vector3.zero, 1f);
        if (instance != null)
        {
            Vector3 ground = new Vector3(position.x, 0.05f, position.z);
            SpriteEffect.Spawn(instance.shockwave, instance.spriteMaterial, ground, SpriteEffect.Facing.Flat,
                0.35f, 0.3f, 2.2f, Color.white);
        }
        CameraController.AddShake(0.18f);
    }

    public static void EnemySpawn(Vector3 position)
    {
        Play(Sfx.EnemySpawn, 0.35f, 0.15f);
        Burst(position + Vector3.up * 0.1f, 14, new Color(0.75f, 0.35f, 1f), 1.5f, 3.5f, 0.2f, 0.6f, Vector3.up, 0.5f);
    }

    public static void PickUpCollected(Vector3 position)
    {
        Play(Sfx.PickUp, 0.5f, 0.05f);
        Burst(position, 14, new Color(1f, 0.88f, 0.54f), 1.5f, 5f, 0.15f, 0.45f, Vector3.up, 0.6f);
        Burst(position, 4, Color.white, 0.5f, 2f, 0.2f, 0.3f, Vector3.up, 0.4f);
    }

    public static void BuffCollected(Vector3 position)
    {
        Play(Sfx.Buff, 0.7f, 0f);
        Burst(position, 30, new Color(0.3f, 0.85f, 1f), 2f, 7f, 0.2f, 0.65f, Vector3.up, 0.8f);
        Burst(position, 12, new Color(0.23f, 0.42f, 1f), 1f, 4f, 0.25f, 0.5f, Vector3.zero, 1f);
        Flash(new Color(0.3f, 0.91f, 1f, 0.15f), 0.2f);
    }

    public static void PlayerHurt(Vector3 position)
    {
        Play(Sfx.Hurt, 0.8f, 0.08f);
        Burst(position, 20, new Color(1f, 0.24f, 0.54f), 2f, 7f, 0.22f, 0.45f, Vector3.zero, 1f);
        Flash(new Color(1f, 0.24f, 0.54f, 0.25f), 0.2f);
        CameraController.AddShake(0.4f);
    }

    public static void DashStarted(Vector3 position, Vector3 direction)
    {
        if (instance != null && instance.dash == null) Play(Sfx.Slash, 0.6f, 0f, 0.7f);
        else Play(Sfx.Dash, 0.7f, 0.08f);
        Burst(position + Vector3.down * 0.4f, 10, new Color(0.48f, 0.31f, 0.75f), 1f, 3f, 0.18f, 0.35f, -direction, 0.7f);
    }

    // Called every frame while dashing: faint cyan pixels left behind.
    public static void DashTrail(Vector3 position)
    {
        Burst(position, 2, new Color(0.3f, 0.91f, 1f, 0.8f), 0.1f, 0.6f, 0.22f, 0.25f, Vector3.zero, 1f);
    }

    // ---------- Buff mode ----------

    // First pickup: the slow-motion cut-in.
    public static void BuffActivated(Vector3 position)
    {
        if (instance != null && instance.buffActivate != null) PlayClip(instance.buffActivate, 0.8f);
        else Play(Sfx.Buff, 0.7f, 0f);
        Burst(position, 40, new Color(0.3f, 0.85f, 1f), 3f, 9f, 0.22f, 0.7f, Vector3.up, 0.9f);
        Burst(position, 24, new Color(1f, 0.42f, 0.84f), 2f, 7f, 0.22f, 0.6f, Vector3.zero, 1f);
        Flash(new Color(0.3f, 0.91f, 1f, 0.35f), 0.35f);
        CameraController.AddShake(0.25f);
    }

    // Stacks used up: dead-eye starts.
    public static void UltimateReady()
    {
        if (instance == null) return;
        if (instance.ultimateReady != null) PlayClip(instance.ultimateReady, 0.8f);
        Flash(new Color(1f, 0.42f, 0.84f, 0.3f), 0.3f);
        if (instance.heartbeat != null)
        {
            instance.heartbeatSource.clip = instance.heartbeat;
            instance.heartbeatSource.volume = 0.8f * instance.masterVolume * GameSettings.SfxVolume;
            instance.heartbeatSource.Play();
        }
    }

    public static void StopHeartbeat()
    {
        if (instance != null && instance.heartbeatSource != null) instance.heartbeatSource.Stop();
    }

    public static void UltimateThrow(Vector3 position, Vector3 direction)
    {
        StopHeartbeat();
        if (instance != null && instance.throwSword != null) PlayClip(instance.throwSword, 0.9f);
        else Play(Sfx.Spin, 0.9f, 0f, 0.7f);
        Burst(position, 20, Color.white, 3f, 8f, 0.25f, 0.4f, -direction, 0.8f);
        Flash(new Color(1f, 1f, 1f, 0.35f), 0.2f);
        CameraController.AddShake(0.45f);
        CameraController.AddKick(direction, 0.3f);
    }

    // Called every frame while the thrown sword flies.
    public static void ThrowTrail(Vector3 position)
    {
        Burst(position, 3, new Color(1f, 0.42f, 0.84f), 0.5f, 2f, 0.25f, 0.35f, Vector3.zero, 1f);
        Burst(position, 2, new Color(0.3f, 0.91f, 1f), 0.5f, 2f, 0.2f, 0.3f, Vector3.zero, 1f);
    }

    public static void ThrowImpact(Vector3 position)
    {
        Play(Sfx.EnemyDeath, 0.9f, 0f, 0.7f);
        Burst(position, 40, new Color(1f, 0.42f, 0.84f), 3f, 9f, 0.3f, 0.6f, Vector3.zero, 1f);
        Burst(position, 20, new Color(0.3f, 0.91f, 1f), 2f, 7f, 0.25f, 0.5f, Vector3.zero, 1f);
        if (instance != null)
        {
            Vector3 ground = new Vector3(position.x, 0.05f, position.z);
            SpriteEffect.Spawn(instance.shockwave, instance.spriteMaterial, ground, SpriteEffect.Facing.Flat, 0.45f, 0.5f, 4f, Color.white);
        }
        CameraController.AddShake(0.35f);
    }

    private static void PlayClip(AudioClip clip, float volume)
    {
        if (instance == null || clip == null) return;
        AudioSource source = instance.sources[instance.nextSource];
        instance.nextSource = (instance.nextSource + 1) % instance.sources.Length;
        source.pitch = 1f;
        source.PlayOneShot(clip, volume * instance.masterVolume * GameSettings.SfxVolume);
    }

    public static void PerfectWave(Vector3 position)
    {
        if (instance != null && instance.perfect != null) PlayClip(instance.perfect, 0.8f);
        else Play(Sfx.WaveClear, 0.7f, 0f);
        Burst(position, 36, new Color(1f, 0.88f, 0.54f), 3f, 9f, 0.22f, 0.7f, Vector3.up, 0.9f);
        Burst(position, 24, new Color(1f, 0.42f, 0.84f), 2f, 7f, 0.2f, 0.6f, Vector3.zero, 1f);
        Flash(new Color(1f, 0.88f, 0.54f, 0.3f), 0.35f);
    }

    public static void WaveStarted() => Play(Sfx.WaveStart, 0.6f, 0f);

    public static void WaveCleared() => Play(Sfx.WaveClear, 0.6f, 0f);

    public static void GameEnded(bool won)
    {
        GameState.Over = true;
        // Winning in the middle of dead-eye (or the cut-in) must not leave the game slowed down or zoomed in.
        if (BuffMode.Instance != null) BuffMode.Instance.ForceEnd();

        StopHeartbeat();
        Play(won ? Sfx.Win : Sfx.Lose, 0.7f, 0f);
        Ended?.Invoke(won);
        if (!won) CameraController.AddShake(0.6f);
        if (instance != null) instance.restartAllowedAt = Time.unscaledTime + instance.restartDelay;

        // Free the mouse on the end screen.
        CameraController.SetCursorLocked(false);
    }

    // ---------- Audio ----------

    // Plays a sound with a random pitch in [1 - pitchVariance, 1 + pitchVariance], so repeats don't sound identical.
    public static void Play(Sfx sfx, float volume = 1f, float pitchVariance = 0f, float basePitch = 1f)
    {
        if (instance == null) return;
        AudioClip clip = instance.ClipFor(sfx);
        if (clip == null) return;

        AudioSource source = instance.sources[instance.nextSource];
        instance.nextSource = (instance.nextSource + 1) % instance.sources.Length;
        source.pitch = basePitch + Random.Range(-pitchVariance, pitchVariance);
        source.PlayOneShot(clip, volume * instance.masterVolume * GameSettings.SfxVolume);
    }

    private AudioClip ClipFor(Sfx sfx)
    {
        switch (sfx)
        {
            case Sfx.Slash: return slash;
            case Sfx.Spin: return spin;
            case Sfx.Hit: return hit;
            case Sfx.EnemyDeath: return enemyDeath;
            case Sfx.EnemySpawn: return enemySpawn;
            case Sfx.PickUp: return pickUp;
            case Sfx.Buff: return buff;
            case Sfx.Hurt: return hurt;
            case Sfx.WaveStart: return waveStart;
            case Sfx.WaveClear: return waveClear;
            case Sfx.Win: return win;
            case Sfx.Lose: return lose;
            case Sfx.Dash: return dash;
            default: return null;
        }
    }

    // ---------- Particles ----------

    // One shared particle system; every burst emits into it with its own position, velocity, color and size.
    private void CreateParticleSystem()
    {
        GameObject go = new GameObject("VFX Particles");
        go.transform.SetParent(transform, false);
        particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1500;
        main.gravityModifier = 0.9f;
        main.startSpeed = 0f;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;

        // Shrink and fade out over each particle's life.
        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = fade;

        // Air drag so bursts spread fast, then slow down.
        ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = 3f;
        limit.multiplyDragByParticleSize = false;
        limit.multiplyDragByParticleVelocity = false;

        ParticleSystemRenderer particleRenderer = go.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sharedMaterial = particleMaterial != null ? particleMaterial : new Material(Shader.Find("Sprites/Default"));
        particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        particles.Play();
    }

    // Emits count particles at position. direction biases them (zero = all around);
    // spread 0 sends them exactly along direction, 1 ignores it.
    private static void Burst(Vector3 position, int count, Color color, float speedMin, float speedMax,
        float size, float lifetime, Vector3 direction, float spread)
    {
        if (instance == null || instance.particles == null) return;

        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
        Vector3 bias = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            Vector3 random = Random.onUnitSphere;
            random.y = Mathf.Abs(random.y) * 0.8f + 0.2f;   // mostly upward, never into the floor
            Vector3 velocityDirection = bias == Vector3.zero ? random : Vector3.Slerp(bias, random, spread);

            emit.position = position;
            emit.velocity = velocityDirection.normalized * Random.Range(speedMin, speedMax);
            emit.startColor = color;
            emit.startSize = size * Random.Range(0.6f, 1.2f);
            emit.startLifetime = lifetime * Random.Range(0.7f, 1.2f);
            instance.particles.Emit(emit, 1);
        }
    }
}
