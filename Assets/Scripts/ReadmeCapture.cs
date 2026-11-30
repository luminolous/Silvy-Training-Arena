#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only helper: plays through the menu and the arena and saves README screenshots
// to <project>/docs/preview. Started by Tools > Hack and Slash > Capture README Screenshots.
public class ReadmeCapture : MonoBehaviour
{
    string outDir;

    void Start()
    {
        DontDestroyOnLoad(gameObject);
        outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "docs", "preview");
        Directory.CreateDirectory(outDir);
        StartCoroutine(Run());
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
        Debug.Log("[ReadmeCapture] Saved " + name);
        yield return new WaitForSecondsRealtime(0.5f);
    }

    IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("main-menu.png");

        SceneManager.LoadScene("MiniGame");
        yield return new WaitForSecondsRealtime(7f);
        yield return Shot("gameplay.png");

        var player = FindFirstObjectByType<PlayerController>();
        if (BuffMode.Instance != null && player != null)
        {
            BuffMode.Instance.Activate(player.transform.position);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return Shot("buff-cutin.png");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("buff-mode.png");
        }

        Debug.Log("[ReadmeCapture] Done. Files are in " + outDir);
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
#endif
