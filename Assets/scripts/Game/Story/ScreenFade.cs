using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A full-screen Ink Black veil for the story's only fade (decision P51: T2, Dorian falls and wakes in the ashes).
/// One in the Viaje scene; it builds its own canvas (under the subtitles, so a line can be read over black, and under
/// the pause), transparent until asked. To(alpha, seconds) runs in scaled time, so a pause holds it.
/// </summary>
public class ScreenFade : MonoBehaviour
{
    public static ScreenFade Instance { get; private set; }

    private Image _veil;

    /// <summary>The veil's alpha now (0: clear, 1: black).</summary>
    public static float Alpha => Instance != null ? Instance._veil.color.a : 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 35;
        var go = new GameObject("Velo", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        _veil = go.AddComponent<Image>();
        _veil.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0f);
        _veil.raycastTarget = false;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Takes the veil to <paramref name="alpha"/> over <paramref name="seconds"/> of scaled time.</summary>
    public static IEnumerator To(float alpha, float seconds)
    {
        if (Instance == null) yield break;
        Image veil = Instance._veil;
        float from = veil.color.a;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (veil == null) yield break;
            veil.color = MenuPalette.WithAlpha(MenuPalette.Ink, Mathf.Lerp(from, alpha, t / seconds));
            yield return null;
        }
        if (veil != null) veil.color = MenuPalette.WithAlpha(MenuPalette.Ink, alpha);
    }

    /// <summary>Clear at once (Reiniciar capítulo in the middle of a fade).</summary>
    public static void Clear()
    {
        if (Instance != null) Instance._veil.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0f);
    }
}
