using System.Collections;
using TMPro;
using UnityEngine;

// Runs the waves: spawns each wave's enemies, waits until they are all dead, then starts the next.
// Clearing the last wave wins the game.
public class WaveManager : MonoBehaviour
{
    [System.Serializable]
    public class Wave
    {
        public int enemyCount = 5;
        public int enemyHealth = 3;

        // Multiplies the enemy's NavMeshAgent speed.
        public float speedMultiplier = 1f;
    }

    [Header("References")]
    public GameObject enemyPrefab;
    public PlayerController player;

    // Enemies spawn on the NavMesh inside this renderer's bounds (the Ground).
    public Renderer spawnArea;

    // Big centered text for "Wave 1/3", "Wave Cleared!" and so on.
    public TextMeshProUGUI announcementText;

    [Header("Waves")]
    public Wave[] waves =
    {
        new Wave { enemyCount = 5, enemyHealth = 3, speedMultiplier = 1f },
        new Wave { enemyCount = 8, enemyHealth = 3, speedMultiplier = 1.15f },
        new Wave { enemyCount = 12, enemyHealth = 4, speedMultiplier = 1.3f },
    };

    [Header("Timing")]
    public float firstWaveDelay = 1.5f;
    public float timeBetweenWaves = 3f;

    // Seconds between two enemies of the same wave appearing.
    public float spawnInterval = 0.35f;

    // Seconds an enemy takes to grow in before it starts chasing.
    public float spawnInDuration = 0.6f;

    // Enemies spawn in a ring around the player, between these distances, so the fight comes to the player
    // even in a big arena.
    public float minSpawnDistance = 8f;
    public float maxSpawnDistance = 14f;

    [Header("Perfect Wave")]
    // Bonus points for clearing a wave without taking a hit.
    public int perfectBonus = 10;

    // Sticker that pops up above the player on a perfect wave, and the unlit sprite material it uses.
    public Sprite perfectSticker;
    public Material spriteMaterial;

    // Real-time seconds the perfect cut-in lasts.
    public float perfectDuration = 1.3f;

    [Header("Sword Buff Drop")]
    // Pickup that lengthens the sword, dropped by a random enemy.
    public GameObject buffPrefab;

    // Chance (0 to 1) for each killed enemy to drop the buff. At most one drops per wave.
    [Range(0f, 1f)] public float buffDropChance = 0.08f;

    // Height above the ground the dropped buff floats at.
    public float buffFloatHeight = 0.7f;

    // 1-based number of the wave in progress (0 before the first wave).
    public int CurrentWave { get; private set; }
    public int TotalWaves => waves.Length;

    // Enemies in the current wave, and how many of them are still to spawn or alive (for the HUD's progress bar).
    public int WaveEnemyTotal { get; private set; }
    public int WaveEnemiesRemaining => toSpawn + EnemyHealth.AliveCount;

    // Raised with each announcement ("Wave 1/3", "Wave Cleared!"...). The HUD shows it.
    public static event System.Action<string> Announced;

    private int toSpawn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Announced = null;
    }

    private Coroutine announceRoutine;
    private bool buffDroppedThisWave;

    void OnEnable()
    {
        EnemyHealth.Died += HandleEnemyDied;
    }

    void OnDisable()
    {
        EnemyHealth.Died -= HandleEnemyDied;
    }

    // Rolls the buff drop for each kill, until one has dropped this wave.
    private void HandleEnemyDied(EnemyHealth enemy)
    {
        if (buffPrefab == null || buffDroppedThisWave || CurrentWave == 0) return;
        if (Random.value >= buffDropChance) return;

        buffDroppedThisWave = true;
        Vector3 position = enemy.transform.position;
        position.y = buffFloatHeight;
        GameObject buff = Instantiate(buffPrefab, position, Quaternion.identity);
        buff.AddComponent<PickUpDrop>();
    }

    IEnumerator Start()
    {
        if (announcementText != null) announcementText.gameObject.SetActive(false);
        if (player == null) player = FindFirstObjectByType<PlayerController>();

        yield return new WaitForSeconds(firstWaveDelay);

        for (int i = 0; i < waves.Length; i++)
        {
            if (player == null) yield break;

            CurrentWave = i + 1;
            buffDroppedThisWave = false;
            Announce(i == waves.Length - 1 ? "Final Wave" : "Wave " + CurrentWave + "/" + waves.Length);
            GameFeedback.WaveStarted();
            yield return new WaitForSeconds(0.8f);

            WaveEnemyTotal = waves[i].enemyCount;
            toSpawn = waves[i].enemyCount;
            int hitsAtWaveStart = player.HitsTaken;
            for (int n = 0; n < waves[i].enemyCount; n++)
            {
                if (player == null) yield break;
                toSpawn--;
                SpawnEnemy(waves[i]);
                yield return new WaitForSeconds(spawnInterval);
            }

            yield return new WaitUntil(() => EnemyHealth.AliveCount == 0 || player == null);
            if (player == null) yield break;

            bool perfect = player.HitsTaken == hitsAtWaveStart;
            if (perfect)
            {
                yield return PerfectWave();
                if (player == null) yield break;
            }

            if (i < waves.Length - 1)
            {
                if (!perfect)
                {
                    Announce("Wave Cleared!");
                    GameFeedback.WaveCleared();
                }
                yield return new WaitForSeconds(timeBetweenWaves);
            }
        }

        if (player != null) player.Win();
    }

    // No hit taken this wave: bonus points, "PERFECT!" and the sticker cut-in (slow motion and zoom,
    // unless the sword buff's dead-eye or throw is running, which keep their own timing).
    private IEnumerator PerfectWave()
    {
        player.AddScore(perfectBonus);
        Announce("PERFECT! +" + perfectBonus);
        GameFeedback.PerfectWave(player.transform.position);

        if (perfectSticker != null)
        {
            BuffSticker.Spawn(perfectSticker, spriteMaterial, player.transform, perfectDuration, 2.2f);
        }

        BuffMode buff = BuffMode.Instance;
        bool canSlowDown = buff == null || buff.CurrentState == BuffMode.State.Inactive || buff.CurrentState == BuffMode.State.Active;
        const float perfectSlowMo = 0.35f;
        if (canSlowDown && Mathf.Approximately(TimeControl.SlowMo, 1f))
        {
            TimeControl.SlowMo = perfectSlowMo;
            CameraController.SetZoom(0.65f);
        }
        else
        {
            canSlowDown = false;
        }

        yield return new WaitForSecondsRealtime(perfectDuration);

        // Undo only what this cut-in set (something else may have taken over meanwhile).
        if (canSlowDown && Mathf.Approximately(TimeControl.SlowMo, perfectSlowMo))
        {
            TimeControl.SlowMo = 1f;
            CameraController.SetZoom(1f);
        }
    }

    private void SpawnEnemy(Wave wave)
    {
        if (enemyPrefab == null) return;

        Bounds area = spawnArea != null ? spawnArea.bounds : new Bounds(Vector3.zero, new Vector3(20f, 0f, 20f));
        Vector3 position = ArenaUtility.RandomPointInRing(player.transform.position, minSpawnDistance, maxSpawnDistance, area);

        GameObject enemy = Instantiate(enemyPrefab, position, Quaternion.identity);
        EnemyHealth health = enemy.GetComponent<EnemyHealth>();
        if (health != null)
        {
            health.Configure(wave.enemyHealth, wave.speedMultiplier);
            health.BeginSpawn(spawnInDuration);
        }
    }

    private void Announce(string message)
    {
        Announced?.Invoke(message);
        if (announcementText == null) return;
        if (announceRoutine != null) StopCoroutine(announceRoutine);
        announceRoutine = StartCoroutine(AnnounceRoutine(message));
    }

    // Pops the text in (shrinking from big while fading in), holds it, then fades it out.
    private IEnumerator AnnounceRoutine(string message)
    {
        announcementText.gameObject.SetActive(true);
        announcementText.text = message;
        RectTransform rect = announcementText.rectTransform;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.25f;
            float x = Mathf.Clamp01(t);
            rect.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, 1f - (1f - x) * (1f - x));
            announcementText.alpha = x;
            yield return null;
        }

        yield return new WaitForSecondsRealtime(1f);

        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.3f;
            announcementText.alpha = 1f - Mathf.Clamp01(t);
            yield return null;
        }

        announcementText.gameObject.SetActive(false);
        announceRoutine = null;
    }
}
