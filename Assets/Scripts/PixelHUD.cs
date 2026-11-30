using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Pixel-art HUD, built from code when the game starts:
// hearts (top left), score (top right), wave + progress bar (top center), skill slots for spin, dash and
// the sword buff with its stack pips (bottom right), wave announcements, arrows to off-screen enemies,
// screen flashes, the glowing buff frame with edge sparkles, the "PRESS F" dead-eye prompt and the end screen.
// Everything is laid out on a virtual 270-pixel-tall canvas scaled by a whole number, so HUD pixels
// line up with the game's pixels.
public class PixelHUD : MonoBehaviour
{
    [Header("Game")]
    public PlayerController player;
    public SwordController sword;
    public WaveManager waveManager;
    public BuffMode buffMode;

    [Header("Fonts")]
    // Big titles (Press Start 2P, drawn at 8 px multiples).
    public Font titleFont;
    // Small labels (Silkscreen, 8 px).
    public Font labelFont;

    [Header("Sprites")]
    public Sprite heartFull;
    public Sprite heartEmpty;
    public Sprite crystal;
    // 9-slice panel (border 3 px).
    public Sprite panel;
    // Plain white square for bars and flashes.
    public Sprite pixel;
    public Sprite iconSpin;
    public Sprite iconDash;
    public Sprite iconBuff;
    public Sprite arrow;

    // 9-slice glow (transparent middle) drawn around the screen edges during buff mode.
    public Sprite edgeGlow;

    // Tiled scanline pattern for the glitch effect.
    public Sprite scanline;

    [Header("Buff Mode Icons")]
    // Glowing versions of the spin and dash icons, used while buff mode is on.
    public Sprite iconSpinPower;
    public Sprite iconDashPower;

    // Buff slot icon during buff mode, and the F key shown in it during dead-eye.
    public Sprite iconOverdrive;
    public Sprite iconKeyF;

    // Padlock over the spin and dash slots during dead-eye (they are disabled then).
    public Sprite iconLock;

    // Twinkling star around the skill slots.
    public Sprite sparkle;

    // Pixel filigree for the screen corners in buff mode (drawn for the top-left corner, mirrored for the others).
    public Sprite cornerOrnament;

    [Header("Buff Effects")]
    // Thickness of the charge border in HUD pixels (it also gets a soft halo three times as wide).
    public float chargeBorderThickness = 5f;

    // Seconds between glitches (random in this range); much shorter during dead-eye.
    public Vector2 glitchInterval = new Vector2(0.5f, 1.6f);

    // Speed lines shown during dead-eye.
    public int speedLineCount = 40;

    [Header("Layout")]
    // Height of the virtual canvas in HUD pixels (match PixelCamera.pixelHeight).
    public int virtualHeight = 270;

    // Most arrows shown at once for off-screen enemies (nearest first).
    public int maxArrows = 10;

    private static readonly Color Pink = new Color32(0xFF, 0x6A, 0xD5, 0xFF);
    private static readonly Color HotPink = new Color32(0xFF, 0x3E, 0x8A, 0xFF);
    private static readonly Color Cyan = new Color32(0x4D, 0xE8, 0xFF, 0xFF);
    private static readonly Color Gold = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
    private static readonly Color PaleWhite = new Color32(0xFF, 0xF3, 0xFB, 0xFF);
    private static readonly Color Navy = new Color32(0x1A, 0x10, 0x33, 0xFF);
    private static readonly Color Ink = new Color32(0x2A, 0x1B, 0x4D, 0xFF);

    private Canvas canvas;
    private CanvasScaler scaler;
    private RectTransform root;

    private readonly List<Image> hearts = new List<Image>();
    private int shownHealth = -1;

    private Text scoreText;
    private RectTransform scoreRoot;
    private int shownScore = -1;

    private Text waveText;
    private RectTransform waveBarFill;
    private float waveBarWidth;

    private SkillSlot spinSlot;
    private SkillSlot dashSlot;
    private SkillSlot buffSlot;

    private Text announceText;
    private Coroutine announceRoutine;

    private Image flashImage;
    private Coroutine flashRoutine;

    private RectTransform endPanel;
    private Text endTitle;
    private Text endScore;

    private readonly List<Image> buffPips = new List<Image>();
    // Buff-mode screen effects.
    private RectTransform buffEffects;
    private readonly Image[] chargeTrack = new Image[4];   // left side, left top, right side, right top
    private readonly Image[] chargeFill = new Image[4];
    private readonly Image[] chargeHeads = new Image[2];
    private readonly Image[] chargeHalo = new Image[4];
    private readonly List<Image> headSparks = new List<Image>();
    private readonly List<Vector2> headSparkVelocity = new List<Vector2>();
    private readonly List<float> headSparkLife = new List<float>();
    private float nextHeadSparkAt;

    private readonly Image[] corners = new Image[4];
    private readonly Vector2[] cornerSigns =
    {
        new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f),
    };
    private float cornersShownAt = -10f;

    private static readonly string[] GlyphTexts =
    {
        "0x3F", "A9", "FF", "<>", "01", "10110", "#", "0xC0DE", "7E", "::", "//", "SYNC", "1F", "0x00", "B4", "{ }",
    };
    private readonly List<Text> glyphs = new List<Text>();
    private readonly List<float> glyphLife = new List<float>();
    private readonly List<float> glyphMaxAlpha = new List<float>();
    private float chargeShown;
    private float chargeFlashUntil;
    private BuffMode.State lastBuffState = BuffMode.State.Inactive;

    private Image scanlines;
    private readonly List<Image> glitchBars = new List<Image>();
    private readonly List<Vector2> glitchBase = new List<Vector2>();
    private float nextGlitchAt;
    private float glitchEndsAt;

    private RectTransform speedLineRoot;
    private readonly List<Image> speedLines = new List<Image>();
    private float speedLinesAlpha;
    private float nextSpeedLineShuffle;
    private RectTransform throwPrompt;
    private Text throwPromptText;

    private readonly List<RectTransform> arrows = new List<RectTransform>();
    private readonly List<EnemyHealth> offscreen = new List<EnemyHealth>();

    private class SkillSlot
    {
        public RectTransform root;
        public Image frame;
        public Image cooldownShade;
        public Text timer;
        public Image icon;
        public Sprite normalIcon;
        public Sprite powerIcon;
        public Image lockIcon;
        public Image shine;
        public readonly List<Image> dots = new List<Image>();
        public float shineOffset;
        public bool wasReady = true;
    }

    // Buff-mode slot effects.
    private Text overdriveLabel;
    private readonly Text[] overdriveGhosts = new Text[2];
    private readonly List<Image> slotSparkles = new List<Image>();
    private readonly List<float> sparkleAge = new List<float>();
    private float nextSparkleAt;
    private int lastStacks = -1;
    private bool flyToLeft;
    private Vector2 leftHeadPosition;
    private Vector2 rightHeadPosition;

    // ---------- Lifecycle ----------

    void Awake()
    {
        BuildCanvas();
        BuildHearts();
        BuildScore();
        BuildWave();
        spinSlot = BuildSkillSlot("Spin", iconSpin, iconSpinPower, "RMB", new Vector2(-36f, 14f), 0.15f);
        dashSlot = BuildSkillSlot("Dash", iconDash, iconDashPower, "SPACE", new Vector2(-6f, 14f), 0.3f);
        buffSlot = BuildSkillSlot("Buff", iconBuff, iconOverdrive, "BUFF", new Vector2(-66f, 14f), 0f);
        BuildSlotExtras();
        BuildBuffPips();
        buffSlot.root.gameObject.SetActive(false);
        BuildBuffFrame();
        BuildThrowPrompt();
        BuildAnnouncement();
        BuildArrows();
        BuildEndScreen();
        BuildFlash();
    }

    void OnEnable()
    {
        WaveManager.Announced += ShowAnnouncement;
        GameFeedback.Ended += ShowEnd;
        GameFeedback.ScreenFlash += Flash;
    }

    void OnDisable()
    {
        WaveManager.Announced -= ShowAnnouncement;
        GameFeedback.Ended -= ShowEnd;
        GameFeedback.ScreenFlash -= Flash;
    }

    void Update()
    {
        scaler.scaleFactor = Mathf.Max(1, Mathf.FloorToInt(Screen.height / (float)virtualHeight));

        UpdateHearts();
        UpdateScore();
        UpdateWave();
        UpdateSkills();
        UpdateBuffFrame();
        UpdateSlotEffects();
        UpdateThrowPrompt();
        UpdateArrows();
    }

    // ---------- Updates ----------

    private void UpdateHearts()
    {
        if (player == null) return;   // after losing, the hearts keep their last state
        int health = player.Health;
        if (health == shownHealth) return;

        for (int i = 0; i < hearts.Count; i++)
        {
            bool full = i < health;
            bool wasFull = shownHealth < 0 || i < shownHealth;
            if (!full && wasFull && shownHealth >= 0) StartCoroutine(BreakHeart(hearts[i]));
            else hearts[i].sprite = full ? heartFull : heartEmpty;
        }
        shownHealth = health;
    }

    private void UpdateScore()
    {
        if (player == null) return;
        int score = player.Score;
        if (score == shownScore) return;
        if (shownScore >= 0) StartCoroutine(Punch(scoreRoot, 1.35f, 0.18f));
        shownScore = score;
        scoreText.text = score.ToString("000");
    }

    private void UpdateWave()
    {
        if (waveManager == null) return;
        waveText.text = waveManager.CurrentWave > 0
            ? "WAVE " + waveManager.CurrentWave + "/" + waveManager.TotalWaves
            : "GET READY";

        float fraction = 0f;
        if (waveManager.CurrentWave > 0 && waveManager.WaveEnemyTotal > 0)
        {
            fraction = 1f - waveManager.WaveEnemiesRemaining / (float)waveManager.WaveEnemyTotal;
        }
        // Whole pixels only.
        waveBarFill.sizeDelta = new Vector2(Mathf.Round(waveBarWidth * Mathf.Clamp01(fraction)), waveBarFill.sizeDelta.y);
    }

    private void UpdateSkills()
    {
        if (sword != null) UpdateSlot(spinSlot, sword.SpinCooldown01, sword.SpinCooldownRemaining);
        if (player != null) UpdateSlot(dashSlot, player.DashCooldown01, player.DashCooldownRemaining);

        if (buffMode != null)
        {
            bool buffed = buffMode.CurrentState != BuffMode.State.Inactive;
            if (buffSlot.root.gameObject.activeSelf != buffed)
            {
                buffSlot.root.gameObject.SetActive(buffed);
                if (buffed) StartCoroutine(Punch(buffSlot.root, 1.4f, 0.2f));
            }
            if (buffed)
            {
                int left = buffMode.StacksLeft;
                int total = Mathf.Max(1, buffMode.stacks);

                // The shade grows from the top as stacks are used.
                buffSlot.cooldownShade.fillAmount = 1f - left / (float)total;
                // During dead-eye the slot shows the F key instead of a number.
                buffSlot.timer.text = buffMode.CurrentState == BuffMode.State.Active ? left.ToString() : "";

                // Blink when only a few stacks are left.
                bool blink = buffMode.CurrentState == BuffMode.State.Active && left <= 3;
                buffSlot.icon.enabled = !blink || Mathf.Repeat(Time.unscaledTime * 6f, 1f) < 0.6f;

                for (int i = 0; i < buffPips.Count; i++)
                {
                    bool lit = i < left;
                    buffPips[i].color = lit ? (i % 2 == 0 ? Pink : Cyan) : Ink;
                }
            }
        }
    }

    // Buff-mode screen effects:
    // - Charge border: energy climbs from both bottom corners up the sides and along the top, meeting in the
    //   middle when the stacks run out (one tenth per swing). It flashes white when full.
    // - Glitch: scanlines plus short bursts of sliding pink/cyan bars at the screen edges (more often in dead-eye).
    // - Speed lines: flickering anime focus lines from the edges toward the center, during dead-eye only.
    private void UpdateBuffFrame()
    {
        BuffMode.State state = buffMode != null ? buffMode.CurrentState : BuffMode.State.Inactive;
        bool on = state != BuffMode.State.Inactive;
        bool deadEye = state == BuffMode.State.UltimateReady;

        if (buffEffects.gameObject.activeSelf != on) buffEffects.gameObject.SetActive(on);

        if (!on)
        {
            chargeShown = 0f;
            speedLinesAlpha = 0f;
            lastBuffState = state;
            return;
        }

        float now = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        // ---- Charge border ----
        float target = 1f;
        if (state == BuffMode.State.Active && buffMode.stacks > 0)
        {
            target = 1f - buffMode.StacksLeft / (float)buffMode.stacks;
        }
        if (state == BuffMode.State.Active && lastBuffState == BuffMode.State.Inactive)
        {
            chargeShown = 0f;
            cornersShownAt = now;
        }
        if (state == BuffMode.State.UltimateReady && lastBuffState == BuffMode.State.Active) chargeFlashUntil = now + 0.25f;
        lastBuffState = state;

        chargeShown = Mathf.MoveTowards(chargeShown, target, dt * 2.5f);
        LayoutCharge(chargeShown, now, deadEye);
        UpdateCorners(now, deadEye);
        UpdateGlyphs(dt, deadEye);

        // ---- Glitch ----
        if (now >= nextGlitchAt)
        {
            float min = deadEye ? glitchInterval.x * 0.3f : glitchInterval.x;
            float max = deadEye ? glitchInterval.y * 0.3f : glitchInterval.y;
            nextGlitchAt = now + Random.Range(min, max);
            glitchEndsAt = now + Random.Range(0.06f, 0.16f);
            StartGlitch(deadEye);
        }
        bool glitching = now < glitchEndsAt;
        for (int i = 0; i < glitchBars.Count; i++)
        {
            Image bar = glitchBars[i];
            if (!glitching)
            {
                if (bar.gameObject.activeSelf) bar.gameObject.SetActive(false);
                continue;
            }
            if (!bar.gameObject.activeSelf) continue;

            // Jitter sideways every frame.
            bar.rectTransform.anchoredPosition = glitchBase[i] + new Vector2(Random.Range(-3, 4), 0f);
        }
        if (scanlines != null)
        {
            Color c = scanlines.color;
            c.a = glitching ? 1f : (deadEye ? 0.8f : 0.5f);
            scanlines.color = c;
            // Roll the scanlines a pixel at a time.
            scanlines.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Floor(now * 20f) % 2f);
        }

        // ---- Speed lines ----
        speedLinesAlpha = Mathf.MoveTowards(speedLinesAlpha, deadEye ? 1f : 0f, dt * 4f);
        bool showLines = speedLinesAlpha > 0.01f;
        if (speedLineRoot.gameObject.activeSelf != showLines) speedLineRoot.gameObject.SetActive(showLines);
        if (showLines && now >= nextSpeedLineShuffle)
        {
            nextSpeedLineShuffle = now + 0.06f;
            ShuffleSpeedLines();
        }
        if (showLines)
        {
            foreach (Image line in speedLines)
            {
                Color c = line.color;
                c.a = speedLinesAlpha * 0.55f;
                line.color = c;
            }
        }
    }

    // Places the charge bars for fill fraction 0..1. Each half runs from a bottom corner up its side, then
    // along the top to the middle.
    private void LayoutCharge(float fill, float now, bool deadEye)
    {
        Vector2 size = root.rect.size;
        float side = size.y;
        float top = size.x * 0.5f;
        float travelled = fill * (side + top);

        float sideLength = Mathf.Round(Mathf.Min(travelled, side));
        float topLength = Mathf.Round(Mathf.Clamp(travelled - side, 0f, top));

        bool flashing = now < chargeFlashUntil;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * (deadEye ? 10f : 4f));
        Color energy = flashing ? Color.white : Color.Lerp(Pink, Cyan, 0.5f + 0.5f * Mathf.Sin(now * 1.5f));
        if (deadEye && !flashing) energy = Color.Lerp(energy, Color.white, pulse * 0.5f);

        float thickness = chargeBorderThickness;
        // Left: side bar grows up from the bottom-left corner, top bar grows right from the top-left corner.
        chargeFill[0].rectTransform.sizeDelta = new Vector2(thickness, sideLength);
        chargeFill[1].rectTransform.sizeDelta = new Vector2(topLength, thickness);
        // Right: mirrored.
        chargeFill[2].rectTransform.sizeDelta = new Vector2(thickness, sideLength);
        chargeFill[3].rectTransform.sizeDelta = new Vector2(topLength, thickness);
        for (int i = 0; i < 4; i++)
        {
            chargeFill[i].color = energy;
            chargeFill[i].enabled = chargeFill[i].rectTransform.sizeDelta.x > 0f && chargeFill[i].rectTransform.sizeDelta.y > 0f;

            // Soft halo: same length, three times as thick, faint and breathing.
            Vector2 fillSize = chargeFill[i].rectTransform.sizeDelta;
            bool sideBar = i % 2 == 0;
            chargeHalo[i].rectTransform.sizeDelta = sideBar ? new Vector2(thickness * 3f, fillSize.y) : new Vector2(fillSize.x, thickness * 3f);
            Color halo = energy;
            halo.a = (deadEye ? 0.35f : 0.2f) + 0.1f * pulse;
            chargeHalo[i].color = halo;
            chargeHalo[i].enabled = chargeFill[i].enabled;
        }

        // Bright flickering heads at the leading tips.
        bool onTop = travelled > side;
        Vector2 leftHead = onTop ? new Vector2(-size.x * 0.5f + topLength, size.y * 0.5f - thickness * 0.5f)
                                 : new Vector2(-size.x * 0.5f + thickness * 0.5f, -size.y * 0.5f + sideLength);
        Vector2 rightHead = new Vector2(-leftHead.x, leftHead.y);
        bool showHeads = fill > 0.001f && fill < 0.999f;
        float flicker = Mathf.Repeat(now * 14f, 1f) < 0.5f ? 1f : 0.6f;
        leftHeadPosition = leftHead;
        rightHeadPosition = rightHead;
        chargeHeads[0].rectTransform.anchoredPosition = new Vector2(Mathf.Round(leftHead.x), Mathf.Round(leftHead.y));
        chargeHeads[1].rectTransform.anchoredPosition = new Vector2(Mathf.Round(rightHead.x), Mathf.Round(rightHead.y));
        for (int i = 0; i < 2; i++)
        {
            chargeHeads[i].enabled = showHeads;
            chargeHeads[i].color = new Color(1f, 1f, 1f, flicker);
        }

        UpdateHeadSparks(showHeads, leftHead, rightHead, onTop, now);
    }

    // A glitch burst: a few sliding bars near the left/right edges, each with a pink and cyan copy split apart.
    private void StartGlitch(bool deadEye)
    {
        foreach (Image bar in glitchBars) bar.gameObject.SetActive(false);

        Vector2 half = root.rect.size * 0.5f;
        int bursts = deadEye ? Random.Range(3, 6) : Random.Range(1, 4);
        int used = 0;
        for (int b = 0; b < bursts && used + 2 < glitchBars.Count; b++)
        {
            bool left = Random.value < 0.5f;
            float width = Mathf.Round(Random.Range(20f, deadEye ? 160f : 90f));
            float height = Random.Range(1, 5);
            float y = Mathf.Round(Random.Range(-half.y + 10f, half.y - 10f));
            float x = left ? -half.x + width * 0.5f : half.x - width * 0.5f;

            // White core with a pink copy shifted left and a cyan copy shifted right (RGB split).
            Color[] colors = { new Color(1f, 0.24f, 0.54f, 0.7f), new Color(0.3f, 0.91f, 1f, 0.7f), new Color(1f, 1f, 1f, 0.5f) };
            float[] shifts = { -2f, 2f, 0f };
            for (int k = 0; k < 3; k++)
            {
                Image bar = glitchBars[used];
                bar.rectTransform.sizeDelta = new Vector2(width, height);
                glitchBase[used] = new Vector2(Mathf.Round(x + shifts[k]), y);
                bar.rectTransform.anchoredPosition = glitchBase[used];
                bar.color = colors[k];
                bar.gameObject.SetActive(true);
                used++;
            }
        }
    }

    // New random speed lines: thin streaks starting at the screen edge and pointing at the center.
    private void ShuffleSpeedLines()
    {
        Vector2 half = root.rect.size * 0.5f;
        foreach (Image line in speedLines)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // Where that direction leaves the screen rectangle.
            float scale = Mathf.Min(half.x / Mathf.Max(0.0001f, Mathf.Abs(direction.x)), half.y / Mathf.Max(0.0001f, Mathf.Abs(direction.y)));
            Vector2 edge = direction * scale;

            RectTransform rect = line.rectTransform;
            rect.anchoredPosition = new Vector2(Mathf.Round(edge.x), Mathf.Round(edge.y));
            rect.sizeDelta = new Vector2(Random.value < 0.3f ? 2f : 1f, Mathf.Round(Random.Range(30f, 110f)));
            // Pivot at the outer end; local +Y points back toward the center.
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-direction.y, -direction.x) * Mathf.Rad2Deg - 90f);
            Color c = Random.value < 0.7f ? PaleWhite : Pink;
            c.a = line.color.a;
            line.color = c;
        }
    }

    private void UpdateThrowPrompt()
    {
        bool show = buffMode != null && buffMode.CurrentState == BuffMode.State.UltimateReady;
        if (throwPrompt.gameObject.activeSelf != show)
        {
            throwPrompt.gameObject.SetActive(show);
            if (show) StartCoroutine(Punch(throwPrompt, 1.5f, 0.25f));
        }
        if (show)
        {
            // Pulsing "PRESS F" (real time, the game itself is slowed down).
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            throwPromptText.color = Color.Lerp(PaleWhite, Pink, pulse);
        }
    }

    private void UpdateSlot(SkillSlot slot, float cooldown01, float secondsLeft)
    {
        bool ready = cooldown01 <= 0f;
        // Stepped fill so it moves in whole pixels.
        slot.cooldownShade.fillAmount = Mathf.Ceil(cooldown01 * 20f) / 20f;
        slot.timer.text = ready ? "" : Mathf.CeilToInt(secondsLeft).ToString();
        slot.icon.color = ready ? Color.white : new Color(0.6f, 0.55f, 0.75f, 1f);
        if (ready && !slot.wasReady) StartCoroutine(Punch(slot.root, 1.3f, 0.18f));
        slot.wasReady = ready;
    }

    // Small arrows on the screen edge pointing at the nearest off-screen enemies.
    private void UpdateArrows()
    {
        Camera cam = Camera.main;
        offscreen.Clear();
        Vector3 playerPosition = player != null ? player.transform.position : Vector3.zero;

        if (cam != null)
        {
            foreach (EnemyHealth enemy in EnemyHealth.Alive)
            {
                if (enemy == null || enemy.IsDead) continue;
                Vector3 viewport = cam.WorldToViewportPoint(enemy.transform.position + Vector3.up * 0.4f);
                bool onScreen = viewport.z > 0f && viewport.x > 0f && viewport.x < 1f && viewport.y > 0f && viewport.y < 1f;
                if (!onScreen) offscreen.Add(enemy);
            }
            offscreen.Sort((a, b) =>
                (a.transform.position - playerPosition).sqrMagnitude.CompareTo((b.transform.position - playerPosition).sqrMagnitude));
        }

        Vector2 half = root.rect.size * 0.5f;
        Vector2 limit = half - new Vector2(10f, 10f);
        for (int i = 0; i < arrows.Count; i++)
        {
            bool show = cam != null && i < offscreen.Count;
            if (arrows[i].gameObject.activeSelf != show) arrows[i].gameObject.SetActive(show);
            if (!show) continue;

            Vector3 viewport = cam.WorldToViewportPoint(offscreen[i].transform.position);
            Vector2 direction = new Vector2(viewport.x - 0.5f, viewport.y - 0.5f);
            if (viewport.z < 0f) direction = -direction;   // behind the camera: flip
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.down;

            // Push the point out to the edge of the screen rectangle.
            Vector2 scaled = new Vector2(direction.x * root.rect.width, direction.y * root.rect.height);
            float scale = Mathf.Min(limit.x / Mathf.Max(0.0001f, Mathf.Abs(scaled.x)), limit.y / Mathf.Max(0.0001f, Mathf.Abs(scaled.y)));
            Vector2 position = scaled * scale;
            arrows[i].anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            arrows[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(scaled.y, scaled.x) * Mathf.Rad2Deg - 90f);
        }
    }

    // ---------- Events ----------

    private void ShowAnnouncement(string message)
    {
        if (announceRoutine != null) StopCoroutine(announceRoutine);
        announceRoutine = StartCoroutine(AnnounceRoutine(message.ToUpperInvariant()));
    }

    private IEnumerator AnnounceRoutine(string message)
    {
        announceText.text = message;
        announceText.gameObject.SetActive(true);
        RectTransform rect = announceText.rectTransform;

        // Drop in from above with a bounce, hold, then slide up and fade.
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;
            float x = Mathf.Clamp01(t);
            rect.anchoredPosition = new Vector2(0f, Mathf.Round(Mathf.LerpUnclamped(110f, 60f, EaseOutBack(x))));
            SetAlpha(announceText, x);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.9f);

        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.3f;
            float x = Mathf.Clamp01(t);
            rect.anchoredPosition = new Vector2(0f, Mathf.Round(60f + 20f * x * x));
            SetAlpha(announceText, 1f - x);
            yield return null;
        }

        announceText.gameObject.SetActive(false);
        announceRoutine = null;
    }

    private void ShowEnd(bool won)
    {
        StartCoroutine(EndRoutine(won));
    }

    private IEnumerator EndRoutine(bool won)
    {
        yield return new WaitForSecondsRealtime(0.4f);
        endTitle.text = won ? "YOU WIN!" : "YOU LOSE";
        endTitle.color = won ? Gold : Pink;
        endScore.text = "SCORE " + Mathf.Max(0, shownScore).ToString("000");
        endPanel.gameObject.SetActive(true);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;
            endPanel.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(t));
            yield return null;
        }
        endPanel.localScale = Vector3.one;
    }

    private void Flash(Color color, float duration)
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(color, duration));
    }

    private IEnumerator FlashRoutine(Color color, float duration)
    {
        flashImage.gameObject.SetActive(true);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            Color c = color;
            c.a *= 1f - Mathf.Clamp01(t);
            flashImage.color = c;
            yield return null;
        }
        flashImage.gameObject.SetActive(false);
        flashRoutine = null;
    }

    private IEnumerator BreakHeart(Image heart)
    {
        RectTransform rect = heart.rectTransform;
        Vector2 home = rect.anchoredPosition;
        heart.sprite = heartFull;
        heart.color = Color.white;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;
            float x = Mathf.Clamp01(t);
            rect.localScale = Vector3.one * (1f + 0.6f * Mathf.Sin(x * Mathf.PI));
            rect.anchoredPosition = home + new Vector2(Mathf.Round(Mathf.Sin(x * 60f) * 2f * (1f - x)), 0f);
            heart.color = Color.Lerp(PaleWhite, Color.white, x);
            if (x > 0.5f) heart.sprite = heartEmpty;
            yield return null;
        }
        rect.localScale = Vector3.one;
        rect.anchoredPosition = home;
        heart.sprite = heartEmpty;
    }

    private IEnumerator Punch(RectTransform target, float peak, float duration)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / duration;
            float x = Mathf.Clamp01(t);
            target.localScale = Vector3.one * (1f + (peak - 1f) * Mathf.Sin(x * Mathf.PI));
            yield return null;
        }
        target.localScale = Vector3.one;
    }

    // ---------- Building ----------

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject("Pixel HUD Canvas");
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        canvas.pixelPerfect = true;
        scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.referencePixelsPerUnit = 100f;
        scaler.scaleFactor = Mathf.Max(1, Mathf.FloorToInt(Screen.height / (float)virtualHeight));
        root = (RectTransform)canvasObject.transform;
    }

    private void BuildHearts()
    {
        int count = player != null ? player.maxHealth : 5;
        float heartWidth = heartFull != null ? heartFull.rect.width : 11f;
        float heartHeight = heartFull != null ? heartFull.rect.height : 10f;
        RectTransform panelRect = Panel("Hearts", root, new Vector2(0f, 1f), new Vector2(6f, -6f),
            new Vector2(count * (heartWidth + 1f) + 7f, heartHeight + 8f));

        for (int i = 0; i < count; i++)
        {
            Image heart = MakeImage("Heart " + (i + 1), panelRect, heartFull, new Vector2(0f, 0.5f),
                new Vector2(4f + i * (heartWidth + 1f), 0f));
            hearts.Add(heart);
        }
    }

    private void BuildScore()
    {
        scoreRoot = Panel("Score", root, new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(52f, 18f));
        MakeImage("Crystal", scoreRoot, crystal, new Vector2(0f, 0.5f), new Vector2(5f, 0f));
        scoreText = Label("Value", scoreRoot, "000", titleFont, 8, TextAnchor.MiddleRight, new Vector2(1f, 0.5f),
            new Vector2(-5f, 0f), new Vector2(40f, 10f), Gold);
    }

    private void BuildWave()
    {
        RectTransform panelRect = Panel("Wave", root, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(100f, 24f));
        waveText = Label("Label", panelRect, "GET READY", titleFont, 8, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
            new Vector2(0f, -4f), new Vector2(96f, 10f), PaleWhite);

        waveBarWidth = 84f;
        Image back = MakeImage("Bar", panelRect, pixel, new Vector2(0.5f, 0f), new Vector2(0f, 5f));
        back.rectTransform.sizeDelta = new Vector2(waveBarWidth + 2f, 5f);
        back.color = Ink;

        Image fill = MakeImage("Fill", back.rectTransform, pixel, new Vector2(0f, 0.5f), new Vector2(1f, 0f));
        fill.rectTransform.pivot = new Vector2(0f, 0.5f);
        fill.rectTransform.sizeDelta = new Vector2(0f, 3f);
        fill.color = Pink;
        waveBarFill = fill.rectTransform;
    }

    private SkillSlot BuildSkillSlot(string name, Sprite icon, Sprite powerIcon, string key, Vector2 position, float shineOffset)
    {
        SkillSlot slot = new SkillSlot();
        slot.root = Panel(name + " Slot", root, new Vector2(1f, 0f), position, new Vector2(26f, 26f));
        slot.frame = slot.root.GetComponent<Image>();
        slot.normalIcon = icon;
        slot.powerIcon = powerIcon;
        slot.shineOffset = shineOffset;

        slot.icon = MakeImage("Icon", slot.root, icon, new Vector2(0.5f, 0.5f), Vector2.zero);

        // Dark shade over the icon, shrinking from the top as the skill recharges.
        Image shade = MakeImage("Cooldown", slot.root, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
        shade.rectTransform.sizeDelta = new Vector2(20f, 20f);
        shade.color = new Color(0.1f, 0.06f, 0.2f, 0.7f);
        shade.type = Image.Type.Filled;
        shade.fillMethod = Image.FillMethod.Vertical;
        shade.fillOrigin = (int)Image.OriginVertical.Top;
        shade.fillAmount = 0f;
        slot.cooldownShade = shade;

        // Shine: a white diagonal streak that sweeps across the icon in buff mode, clipped to the slot.
        GameObject maskObject = new GameObject("Shine Mask", typeof(RectTransform), typeof(RectMask2D));
        maskObject.transform.SetParent(slot.root, false);
        RectTransform maskRect = (RectTransform)maskObject.transform;
        maskRect.sizeDelta = new Vector2(22f, 22f);
        slot.shine = MakeImage("Shine", maskRect, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
        slot.shine.rectTransform.sizeDelta = new Vector2(4f, 40f);
        slot.shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -30f);
        slot.shine.color = new Color(1f, 1f, 1f, 0.55f);
        slot.shine.gameObject.SetActive(false);

        slot.timer = Label("Timer", slot.root, "", titleFont, 8, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(24f, 10f), PaleWhite);

        // Padlock in the top-right corner (dead-eye).
        slot.lockIcon = MakeImage("Lock", slot.root, iconLock, new Vector2(1f, 1f), new Vector2(3f, 3f));
        slot.lockIcon.gameObject.SetActive(false);

        // Marching dots around the slot's edge (buff mode).
        for (int i = 0; i < 12; i++)
        {
            Image dot = MakeImage("Dot " + (i + 1), slot.root, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
            dot.rectTransform.sizeDelta = new Vector2(2f, 2f);
            dot.gameObject.SetActive(false);
            slot.dots.Add(dot);
        }

        Label("Key", slot.root, key, labelFont, 8, TextAnchor.UpperCenter, new Vector2(0.5f, 0f),
            new Vector2(0f, -2f), new Vector2(40f, 9f), Cyan).rectTransform.pivot = new Vector2(0.5f, 1f);
        return slot;
    }

    // Buff-mode look for the skill slots:
    // glowing icons, marching dots around each slot, a shine sweeping across the icons, twinkling stars,
    // the OVERDRIVE label, pips flying from the buff slot to the charge border on every swing, and during
    // dead-eye padlocks on spin and dash with a pulsing F key in the buff slot.
    private void UpdateSlotEffects()
    {
        BuffMode.State state = buffMode != null ? buffMode.CurrentState : BuffMode.State.Inactive;
        bool on = state != BuffMode.State.Inactive;
        bool deadEye = state == BuffMode.State.UltimateReady;
        float now = Time.unscaledTime;

        UpdateSlotLook(spinSlot, on, deadEye, false, now);
        UpdateSlotLook(dashSlot, on, deadEye, false, now);
        UpdateSlotLook(buffSlot, on, deadEye, true, now);

        // OVERDRIVE label with a glitchy pink/cyan split.
        if (overdriveLabel.gameObject.activeSelf != on) overdriveLabel.gameObject.SetActive(on);
        if (on)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (deadEye ? 10f : 4f));
            overdriveLabel.color = Color.Lerp(PaleWhite, Pink, pulse);
            bool glitch = now < glitchEndsAt || Random.value < 0.02f;
            for (int i = 0; i < 2; i++)
            {
                overdriveGhosts[i].enabled = glitch;
                overdriveGhosts[i].rectTransform.anchoredPosition = new Vector2(i == 0 ? -1f - Random.Range(0, 2) : 1f + Random.Range(0, 2), 0f);
            }
            overdriveLabel.rectTransform.anchoredPosition = new Vector2(-49f + (glitch ? Random.Range(-1, 2) : 0), 52f);
        }

        // Twinkling stars around the skill slots.
        if (on && now >= nextSparkleAt)
        {
            nextSparkleAt = now + (deadEye ? 0.06f : 0.14f);
            SpawnSparkle();
        }
        for (int i = 0; i < slotSparkles.Count; i++)
        {
            Image star = slotSparkles[i];
            if (!star.gameObject.activeSelf) continue;
            sparkleAge[i] += Time.unscaledDeltaTime / 0.5f;
            if (sparkleAge[i] >= 1f || !on)
            {
                star.gameObject.SetActive(false);
                continue;
            }
            float size = Mathf.Sin(sparkleAge[i] * Mathf.PI);
            star.rectTransform.localScale = Vector3.one * Mathf.Round(size * 2f) / 2f;
        }

        // A pip flies to the charge border for every stack used.
        int stacksNow = on && buffMode != null ? buffMode.StacksLeft : -1;
        if (state == BuffMode.State.Active || deadEye)
        {
            if (lastStacks >= 0 && stacksNow < lastStacks)
            {
                for (int k = stacksNow; k < lastStacks; k++)
                {
                    if (k >= 0 && k < buffPips.Count) StartCoroutine(FlyPip(buffPips[k].rectTransform));
                }
            }
        }
        lastStacks = stacksNow;
    }

    private void UpdateSlotLook(SkillSlot slot, bool on, bool deadEye, bool isBuffSlot, float now)
    {
        bool locked = deadEye && !isBuffSlot;

        // Icon: glowing version in buff mode; the F key in the buff slot during dead-eye.
        Sprite wanted = slot.normalIcon;
        if (isBuffSlot) wanted = deadEye && iconKeyF != null ? iconKeyF : (slot.powerIcon != null ? slot.powerIcon : slot.normalIcon);
        else if (on && slot.powerIcon != null) wanted = slot.powerIcon;
        if (slot.icon.sprite != wanted && wanted != null)
        {
            slot.icon.sprite = wanted;
            slot.icon.SetNativeSize();
        }

        if (locked) slot.icon.color = new Color(0.45f, 0.42f, 0.55f, 1f);
        if (slot.lockIcon.gameObject.activeSelf != locked) slot.lockIcon.gameObject.SetActive(locked);

        // The F key pulses.
        float keyPulse = isBuffSlot && deadEye ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(now * 8f)) : 1f;
        slot.icon.rectTransform.localScale = Vector3.one * keyPulse;

        // Frame tint.
        slot.frame.color = on && !locked
            ? Color.Lerp(Color.white, new Color(1f, 0.75f, 0.95f), 0.5f + 0.5f * Mathf.Sin(now * 3f))
            : Color.white;

        // Marching dots around the edge.
        bool dotsOn = on && !locked;
        const float half = 12f;
        for (int i = 0; i < slot.dots.Count; i++)
        {
            Image dot = slot.dots[i];
            if (dot.gameObject.activeSelf != dotsOn) dot.gameObject.SetActive(dotsOn);
            if (!dotsOn) continue;

            float p = Mathf.Repeat(i / (float)slot.dots.Count + now * 0.35f, 1f) * 4f;
            int side = Mathf.FloorToInt(p);
            float t = p - side;
            Vector2 position;
            if (side == 0) position = new Vector2(Mathf.Lerp(-half, half, t), half);
            else if (side == 1) position = new Vector2(half, Mathf.Lerp(half, -half, t));
            else if (side == 2) position = new Vector2(Mathf.Lerp(half, -half, t), -half);
            else position = new Vector2(-half, Mathf.Lerp(-half, half, t));
            dot.rectTransform.anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            dot.color = i % 3 == 0 ? PaleWhite : (i % 2 == 0 ? Pink : Cyan);
        }

        // Shine sweep: once every 1.5 s, staggered per slot.
        bool shineOn = on && !locked;
        float cycle = Mathf.Repeat(now / 1.5f + slot.shineOffset, 1f);
        bool sweeping = shineOn && cycle < 0.25f;
        if (slot.shine.gameObject.activeSelf != sweeping) slot.shine.gameObject.SetActive(sweeping);
        if (sweeping)
        {
            float x = Mathf.Lerp(-20f, 20f, cycle / 0.25f);
            slot.shine.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x), 0f);
        }
    }

    private void SpawnSparkle()
    {
        for (int i = 0; i < slotSparkles.Count; i++)
        {
            Image star = slotSparkles[i];
            if (star.gameObject.activeSelf) continue;

            // Anywhere around the three slots (they sit in the bottom-right corner).
            SkillSlot slot = i % 3 == 0 ? spinSlot : (i % 3 == 1 ? dashSlot : buffSlot);
            if (!slot.root.gameObject.activeInHierarchy) slot = spinSlot;
            Vector2 center = root.InverseTransformPoint(slot.root.TransformPoint(slot.root.rect.center));
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(12f, 20f);
            star.rectTransform.anchoredPosition = new Vector2(Mathf.Round(center.x + offset.x), Mathf.Round(center.y + offset.y));
            star.color = Random.value < 0.5f ? PaleWhite : (Random.value < 0.5f ? Pink : Cyan);
            star.rectTransform.localScale = Vector3.zero;
            star.gameObject.SetActive(true);
            sparkleAge[i] = 0f;
            return;
        }
    }

    // A copy of a used pip flies in an arc to the leading tip of the charge border, then pops.
    private IEnumerator FlyPip(RectTransform pip)
    {
        Image flyer = MakeImage("Flying Pip", root, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
        flyer.rectTransform.sizeDelta = new Vector2(3f, 3f);
        Vector2 start = root.InverseTransformPoint(pip.TransformPoint(pip.rect.center));
        bool toLeft = flyToLeft;
        flyToLeft = !flyToLeft;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.4f;
            float x = Mathf.Clamp01(t);
            float eased = x * x;   // speeds up toward the border
            Vector2 target = toLeft ? leftHeadPosition : rightHeadPosition;
            Vector2 position = Vector2.Lerp(start, target, eased) + Vector2.up * (40f * Mathf.Sin(x * Mathf.PI));
            flyer.rectTransform.anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            flyer.color = Color.Lerp(PaleWhite, toLeft ? Pink : Cyan, x);
            yield return null;
        }

        // Pop at the border.
        flyer.rectTransform.sizeDelta = new Vector2(7f, 7f);
        flyer.color = Color.white;
        yield return new WaitForSecondsRealtime(0.05f);
        Destroy(flyer.gameObject);
    }

    private void BuildSlotExtras()
    {
        overdriveLabel = Label("Overdrive", root, "OVERDRIVE", titleFont, 8, TextAnchor.LowerCenter, new Vector2(1f, 0f),
            new Vector2(-49f, 52f), new Vector2(90f, 10f), PaleWhite);
        overdriveLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
        Color[] ghostColors = { HotPink, Cyan };
        for (int i = 0; i < 2; i++)
        {
            Text ghost = Label("Ghost", overdriveLabel.rectTransform, "OVERDRIVE", titleFont, 8, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 10f), ghostColors[i]);
            Destroy(ghost.GetComponent<Shadow>());
            ghost.transform.SetAsFirstSibling();
            ghost.enabled = false;
            overdriveGhosts[i] = ghost;
        }
        overdriveLabel.gameObject.SetActive(false);

        for (int i = 0; i < 10; i++)
        {
            Image star = MakeImage("Sparkle " + (i + 1), root, sparkle != null ? sparkle : pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
            star.gameObject.SetActive(false);
            slotSparkles.Add(star);
            sparkleAge.Add(0f);
        }
    }

    // Ten small pips above the buff slot: one per remaining stack.
    private void BuildBuffPips()
    {
        int count = buffMode != null ? Mathf.Max(1, buffMode.stacks) : 10;
        const float pipWidth = 2f;
        const float gap = 1f;
        float total = count * pipWidth + (count - 1) * gap;
        for (int i = 0; i < count; i++)
        {
            Image pip = MakeImage("Pip " + (i + 1), buffSlot.root, pixel, new Vector2(0.5f, 1f),
                new Vector2(-total * 0.5f + pipWidth * 0.5f + i * (pipWidth + gap), 3f));
            pip.rectTransform.pivot = new Vector2(0.5f, 0f);
            pip.rectTransform.sizeDelta = new Vector2(pipWidth, 5f);
            pip.color = Pink;
            buffPips.Add(pip);
        }
    }

    private void BuildBuffFrame()
    {
        GameObject effectsObject = new GameObject("Buff Effects", typeof(RectTransform));
        effectsObject.transform.SetParent(root, false);
        buffEffects = (RectTransform)effectsObject.transform;
        buffEffects.anchorMin = Vector2.zero;
        buffEffects.anchorMax = Vector2.one;
        buffEffects.offsetMin = Vector2.zero;
        buffEffects.offsetMax = Vector2.zero;
        buffEffects.SetAsFirstSibling();   // behind the HUD widgets

        // Drifting code glyphs (furthest back).
        for (int i = 0; i < 16; i++)
        {
            Text glyph = Label("Glyph " + (i + 1), buffEffects, "", labelFont, 8, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 10f), Cyan);
            Destroy(glyph.GetComponent<Shadow>());
            glyph.color = new Color(0f, 0f, 0f, 0f);
            glyphs.Add(glyph);
            glyphLife.Add(Random.Range(0f, 2f));
            glyphMaxAlpha.Add(0.2f);
        }

        // Scanlines over the whole screen.
        if (scanline != null)
        {
            scanlines = MakeImage("Scanlines", buffEffects, scanline, new Vector2(0.5f, 0.5f), Vector2.zero);
            scanlines.type = Image.Type.Tiled;
            RectTransform rect = scanlines.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, -2f);
            rect.offsetMax = new Vector2(0f, 2f);
        }

        // Speed lines (dead-eye).
        GameObject linesObject = new GameObject("Speed Lines", typeof(RectTransform));
        linesObject.transform.SetParent(buffEffects, false);
        speedLineRoot = (RectTransform)linesObject.transform;
        for (int i = 0; i < speedLineCount; i++)
        {
            Image line = MakeImage("Line " + (i + 1), speedLineRoot, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.color = new Color(1f, 1f, 1f, 0f);
            speedLines.Add(line);
        }
        speedLineRoot.gameObject.SetActive(false);

        // Glitch bars (pool).
        for (int i = 0; i < 18; i++)
        {
            Image bar = MakeImage("Glitch " + (i + 1), buffEffects, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
            bar.gameObject.SetActive(false);
            glitchBars.Add(bar);
            glitchBase.Add(Vector2.zero);
        }

        // Charge border: dim track along the whole path, bright fill growing along it.
        Vector2[] anchors = { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f) };
        for (int i = 0; i < 4; i++)
        {
            bool sideBar = i % 2 == 0;
            Image track = MakeImage("Charge Track " + i, buffEffects, pixel, anchors[i], Vector2.zero);
            track.color = new Color(0.16f, 0.11f, 0.3f, 0.6f);
            RectTransform trackRect = track.rectTransform;
            if (sideBar)
            {
                // Full height of the side.
                trackRect.anchorMin = new Vector2(anchors[i].x, 0f);
                trackRect.anchorMax = new Vector2(anchors[i].x, 1f);
                trackRect.sizeDelta = new Vector2(chargeBorderThickness, 0f);
            }
            else
            {
                // From the top corner to the middle.
                trackRect.anchorMin = new Vector2(anchors[i].x == 0f ? 0f : 0.5f, 1f);
                trackRect.anchorMax = new Vector2(anchors[i].x == 0f ? 0.5f : 1f, 1f);
                trackRect.sizeDelta = new Vector2(0f, chargeBorderThickness);
            }
            chargeTrack[i] = track;

            Image halo = MakeImage("Charge Halo " + i, buffEffects, pixel, anchors[i], Vector2.zero);
            chargeHalo[i] = halo;

            Image fill = MakeImage("Charge " + i, buffEffects, pixel, anchors[i], Vector2.zero);
            chargeFill[i] = fill;
        }

        for (int i = 0; i < 2; i++)
        {
            Image head = MakeImage("Charge Head " + i, buffEffects, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
            head.rectTransform.sizeDelta = new Vector2(chargeBorderThickness + 2f, chargeBorderThickness + 2f);
            chargeHeads[i] = head;
        }

        for (int i = 0; i < 40; i++)
        {
            Image spark = MakeImage("Head Spark " + (i + 1), buffEffects, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
            spark.rectTransform.sizeDelta = new Vector2(2f, 2f);
            spark.gameObject.SetActive(false);
            headSparks.Add(spark);
            headSparkVelocity.Add(Vector2.zero);
            headSparkLife.Add(0f);
        }

        if (cornerOrnament != null)
        {
            for (int i = 0; i < 4; i++)
            {
                corners[i] = MakeImage("Corner " + (i + 1), buffEffects, cornerOrnament, new Vector2(0.5f, 0.5f), Vector2.zero);
            }
        }

        buffEffects.gameObject.SetActive(false);
    }

    // Sparks thrown off the moving tips of the charge border, drifting into the screen.
    private void UpdateHeadSparks(bool emit, Vector2 leftHead, Vector2 rightHead, bool onTop, float now)
    {
        float dt = Time.unscaledDeltaTime;
        if (emit && now >= nextHeadSparkAt)
        {
            nextHeadSparkAt = now + 0.025f;
            for (int side = 0; side < 2; side++)
            {
                int index = headSparkLife.FindIndex(life => life <= 0f);
                if (index < 0) break;
                Vector2 origin = side == 0 ? leftHead : rightHead;
                Vector2 inward = onTop ? Vector2.down : (side == 0 ? Vector2.right : Vector2.left);
                headSparkVelocity[index] = inward * Random.Range(20f, 45f) + new Vector2(Random.Range(-15f, 15f), Random.Range(-15f, 15f));
                headSparkLife[index] = Random.Range(0.3f, 0.5f);
                headSparks[index].rectTransform.anchoredPosition = origin;
                headSparks[index].color = Random.value < 0.4f ? PaleWhite : (side == 0 ? Pink : Cyan);
                headSparks[index].gameObject.SetActive(true);
            }
        }

        for (int i = 0; i < headSparks.Count; i++)
        {
            if (headSparkLife[i] <= 0f) continue;
            headSparkLife[i] -= dt;
            Image spark = headSparks[i];
            if (headSparkLife[i] <= 0f)
            {
                spark.gameObject.SetActive(false);
                continue;
            }
            Vector2 next = spark.rectTransform.anchoredPosition + headSparkVelocity[i] * dt;
            spark.rectTransform.anchoredPosition = next;
            Color c = spark.color;
            c.a = Mathf.Clamp01(headSparkLife[i] / 0.3f);
            spark.color = c;
        }
    }

    // Corner filigree: pops in when buff mode starts, then its colors breathe.
    private void UpdateCorners(float now, bool deadEye)
    {
        Vector2 half = root.rect.size * 0.5f;
        float appear = Mathf.Clamp01((now - cornersShownAt) / 0.4f);
        float pop = appear < 1f ? EaseOutBack(appear) : 1f;
        for (int i = 0; i < 4; i++)
        {
            Image corner = corners[i];
            if (corner == null) continue;
            Vector2 sign = cornerSigns[i];
            Vector2 size = corner.rectTransform.sizeDelta;

            // Slides in from outside the screen while popping.
            float slide = (1f - Mathf.Clamp01(appear)) * 14f;
            Vector2 position = new Vector2(-sign.x * (half.x - size.x * 0.5f - 1f + slide), sign.y * (half.y - size.y * 0.5f - 1f + slide));
            corner.rectTransform.anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            corner.rectTransform.localScale = new Vector3(sign.x * pop, sign.y * pop, 1f);

            float breathe = 0.5f + 0.5f * Mathf.Sin(now * (deadEye ? 9f : 3f) + i);
            corner.color = Color.Lerp(Color.white, deadEye ? Pink : new Color(0.8f, 0.95f, 1f), breathe * 0.6f);
        }
    }

    // Faint hex and code glyphs drifting up the screen.
    private void UpdateGlyphs(float dt, bool deadEye)
    {
        Vector2 half = root.rect.size * 0.5f;
        for (int i = 0; i < glyphs.Count; i++)
        {
            Text glyph = glyphs[i];
            glyphLife[i] -= dt;
            if (glyphLife[i] <= 0f)
            {
                glyphLife[i] = Random.Range(2f, 4f);
                glyphMaxAlpha[i] = Random.Range(0.12f, 0.3f);
                glyph.text = GlyphTexts[Random.Range(0, GlyphTexts.Length)];
                glyph.rectTransform.anchoredPosition = new Vector2(Mathf.Round(Random.Range(-half.x + 20f, half.x - 20f)),
                    Mathf.Round(Random.Range(-half.y, half.y - 30f)));
                Color fresh = Random.value < 0.5f ? Cyan : Pink;
                fresh.a = 0f;
                glyph.color = fresh;
            }

            RectTransform rect = glyph.rectTransform;
            rect.anchoredPosition += new Vector2(0f, (deadEye ? 16f : 8f) * dt);

            // Fade in, hold, fade out; flicker to a new value now and then.
            float life = glyphLife[i];
            float alpha = Mathf.Min(1f, life / 0.6f) * glyphMaxAlpha[i];
            Color c = glyph.color;
            c.a = alpha;
            glyph.color = c;
            if (Random.value < 0.01f) glyph.text = GlyphTexts[Random.Range(0, GlyphTexts.Length)];
        }
    }

    private void BuildThrowPrompt()
    {
        throwPrompt = Panel("Throw Prompt", root, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(150f, 40f));
        throwPromptText = Label("Press", throwPrompt, "PRESS F", titleFont, 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
            new Vector2(0f, -6f), new Vector2(146f, 18f), PaleWhite);
        Outline outline = throwPromptText.gameObject.AddComponent<Outline>();
        outline.effectColor = HotPink;
        outline.effectDistance = new Vector2(1f, -1f);
        Label("Hint", throwPrompt, "TURN CAMERA TO AIM", labelFont, 8, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f),
            new Vector2(0f, 6f), new Vector2(146f, 9f), Cyan);
        throwPrompt.gameObject.SetActive(false);
    }

    private void BuildAnnouncement()
    {
        announceText = Label("Announcement", root, "", titleFont, 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 60f), new Vector2(400f, 24f), PaleWhite);
        Outline outline = announceText.gameObject.AddComponent<Outline>();
        outline.effectColor = HotPink;
        outline.effectDistance = new Vector2(1f, -1f);
        announceText.gameObject.SetActive(false);
    }

    private void BuildArrows()
    {
        for (int i = 0; i < maxArrows; i++)
        {
            Image image = MakeImage("Arrow " + (i + 1), root, arrow, new Vector2(0.5f, 0.5f), Vector2.zero);
            image.gameObject.SetActive(false);
            arrows.Add(image.rectTransform);
        }
    }

    private void BuildEndScreen()
    {
        endPanel = Panel("End Screen", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(180f, 68f));
        endTitle = Label("Title", endPanel, "YOU WIN!", titleFont, 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(176f, 20f), Gold);
        Outline outline = endTitle.gameObject.AddComponent<Outline>();
        outline.effectColor = Navy;
        outline.effectDistance = new Vector2(1f, -1f);
        endScore = Label("Score", endPanel, "SCORE 000", titleFont, 8, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -2f), new Vector2(176f, 10f), PaleWhite);
        Label("Hint", endPanel, "R: RESTART   ESC: MENU", labelFont, 8, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f),
            new Vector2(0f, 10f), new Vector2(176f, 10f), Cyan);
        endPanel.gameObject.SetActive(false);
    }

    private void BuildFlash()
    {
        flashImage = MakeImage("Flash", root, pixel, new Vector2(0.5f, 0.5f), Vector2.zero);
        RectTransform rect = flashImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.SetAsFirstSibling();   // behind the HUD widgets
        flashImage.gameObject.SetActive(false);
    }

    // ---------- Widget helpers ----------

    // A 9-slice panel anchored at `anchor` (also its pivot), offset by `position`.
    private RectTransform Panel(string name, RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        Image image = MakeImage(name, parent, panel, anchor, position);
        image.type = Image.Type.Sliced;
        image.rectTransform.sizeDelta = size;
        return image.rectTransform;
    }

    private Image MakeImage(string name, RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 position)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        if (sprite != null) image.SetNativeSize();
        return image;
    }

    private Text Label(string name, RectTransform parent, string text, Font font, int size, TextAnchor alignment,
        Vector2 anchor, Vector2 position, Vector2 boxSize, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        Text label = go.GetComponent<Text>();
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.text = text;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = boxSize;

        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = Navy;
        shadow.effectDistance = new Vector2(1f, -1f);
        return label;
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
