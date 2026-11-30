using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Updates the combat HUD: current wave, length-buff timer, and the spin skill's cooldown dial.
public class CombatHUD : MonoBehaviour
{
    public WaveManager waveManager;
    public SwordController sword;

    public TextMeshProUGUI waveText;

    // Shown only while the length buff is active.
    public TextMeshProUGUI buffText;

    // Radial image that fills up as the spin recharges.
    public Image spinFill;

    // Text in the middle of the dial: seconds left, or "SPIN" when ready.
    public TextMeshProUGUI spinLabel;

    public Color spinReadyColor = new Color(1f, 0.82f, 0.25f, 1f);
    public Color spinCoolingColor = new Color(0.55f, 0.55f, 0.6f, 0.85f);

    private bool wasSpinReady = true;

    void Update()
    {
        if (waveText != null && waveManager != null)
        {
            waveText.text = waveManager.CurrentWave > 0
                ? "Wave: " + waveManager.CurrentWave + "/" + waveManager.TotalWaves
                : "Get Ready";
        }

        if (sword == null) return;

        if (buffText != null)
        {
            bool buffed = sword.IsBuffed;
            if (buffText.gameObject.activeSelf != buffed) buffText.gameObject.SetActive(buffed);
            if (buffed && BuffMode.Instance != null) buffText.text = "Long Blade: " + BuffMode.Instance.StacksLeft;
        }

        bool ready = sword.SpinReady;
        if (spinFill != null)
        {
            spinFill.fillAmount = 1f - sword.SpinCooldown01;
            spinFill.color = ready ? spinReadyColor : spinCoolingColor;
        }
        if (spinLabel != null)
        {
            spinLabel.text = ready ? "SPIN" : Mathf.CeilToInt(sword.SpinCooldownRemaining).ToString();
        }

        // Little pop when the skill comes back.
        if (ready && !wasSpinReady && spinFill != null) StartCoroutine(Pop(spinFill.transform.parent));
        wasSpinReady = ready;
    }

    private IEnumerator Pop(Transform target)
    {
        if (target == null) yield break;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.25f;
            float x = Mathf.Clamp01(t);
            target.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(x * Mathf.PI));
            yield return null;
        }
        target.localScale = Vector3.one;
    }
}
