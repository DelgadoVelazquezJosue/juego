using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The loading screen (Axel, 2026-11-18): an Ink Black screen with the logo, the level's title, its tip and a bar of the
/// load's progress, on its own canvas (order 47: over the fade, the subtitles and the credits, under the death screen and
/// the pause). The StoryDirector shows it while the first level of a game loads (Nueva partida and Continuar, after the
/// menu's fade) and LevelExit while the next level loads (behind its fade to black). It stays at least MinSeconds and
/// holds the player meanwhile (CinematicLock, cleared by its owner). No animation but the bar: up to LoadShare it follows
/// the scenes' asynchronous load, the rest the SceneWarmup that draws the level once before the screen goes (2026-11-29;
/// the line under the bar says which). StorySetup places it in Viaje.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    /// <summary>Seconds the screen stays at least (real time), so its title and tip can be read.</summary>
    public const float MinSeconds = 1.6f;

    /// <summary>Share of the bar the scenes' load fills (2026-11-29); the level's warm-up fills the rest.</summary>
    public const float LoadShare = 0.8f;

    private const string LoadingText = "Cargando", PreparingText = "Preparando el escenario";

    [Tooltip("The title's logo (MenuSetup's TitleLogo; StorySetup assigns it).")]
    [SerializeField] private Texture2D logo;
    [Tooltip("Yuji Mai (the menus' brush font; StorySetup assigns it).")]
    [SerializeField] private Font brushFont;
    [Tooltip("Shippori Mincho (StorySetup assigns it).")]
    [SerializeField] private Font textFont;

    public static LoadingScreen Instance { get; private set; }

    /// <summary>The screen is on.</summary>
    public static bool Visible => Instance != null && Instance._panel != null && Instance._panel.activeSelf;

    /// <summary>The title and the tip shown now (empty when hidden).</summary>
    public static string Shown => Visible ? $"{Instance._title.text} | {Instance._tip.text}" : "";

    private GameObject _panel;
    private Text _title, _tip, _status;
    private RectTransform _fill;
    private float _shownAt;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Build();
        _panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Shows the screen for <paramref name="chapter"/> ("Nivel N: its title" and its tip), the bar empty.</summary>
    public static void Show(ChapterData chapter)
    {
        if (Instance == null) return;
        Instance._title.text = chapter == null ? "" : Heading(chapter);
        Instance._tip.text = chapter != null ? chapter.LoadingTip : "";
        Progress(0f);
        Instance._status.text = LoadingText;
        Instance._panel.SetActive(true);
        Instance._shownAt = Time.unscaledTime;
    }

    /// <summary>
    /// "Nivel N: title", N the chapter's place in the director's journey (2026-11-30: the level's name is no longer the
    /// first dialogue line, which is typed in the dialogue box); only the title if the chapter is not in the journey.
    /// </summary>
    private static string Heading(ChapterData chapter)
    {
        StoryDirector director = StoryDirector.Instance;
        int index = director != null ? System.Array.IndexOf(director.Chapters, chapter) : -1;
        return index >= 0 ? $"Nivel {index + 1}: {chapter.Title}" : chapter.Title;
    }

    /// <summary>The bar at <paramref name="progress"/> (0 to 1).</summary>
    public static void Progress(float progress)
    {
        if (Instance == null) return;
        Instance._fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    /// <summary>The scenes are in: the bar goes on with the level's warm-up (<paramref name="progress"/> 0 to 1 of it).</summary>
    public static void Preparing(float progress)
    {
        if (Instance == null) return;
        Instance._status.text = PreparingText;
        Progress(LoadShare + (1f - LoadShare) * Mathf.Clamp01(progress));
    }

    /// <summary>Fills the bar, waits until the screen has stayed <see cref="MinSeconds"/> and hides it.</summary>
    public static IEnumerator Hide()
    {
        if (!Visible) yield break;
        Progress(1f);
        while (Instance != null && Time.unscaledTime - Instance._shownAt < MinSeconds) yield return null;
        if (Instance != null) Instance._panel.SetActive(false);
    }

    // ─── The interface ───────────────────────────────────────────────────────────

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 47;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _panel = Node(transform, "Pantalla");
        Stretch(_panel, Vector2.zero, Vector2.one);
        var veil = _panel.AddComponent<Image>();
        veil.color = MenuPalette.Ink;
        veil.raycastTarget = true;   // nothing behind it is clicked while it shows

        if (logo != null)
        {
            GameObject mark = Node(_panel.transform, "Logotipo");
            var r = (RectTransform)mark.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.68f);
            r.sizeDelta = new Vector2(900f, 900f * logo.height / logo.width);
            var img = mark.AddComponent<RawImage>();
            img.texture = logo;
            img.raycastTarget = false;
        }

        _title = Label(_panel.transform, "Titulo", "", brushFont, 72, MenuPalette.White);
        Stretch(_title.gameObject, new Vector2(0.1f, 0.38f), new Vector2(0.9f, 0.48f));
        GameObject rule = Node(_panel.transform, "Filete");
        Stretch(rule, new Vector2(0.38f, 0.375f), new Vector2(0.62f, 0.375f));
        ((RectTransform)rule.transform).sizeDelta = new Vector2(0f, 2f);
        var ruleImg = rule.AddComponent<Image>();
        ruleImg.color = MenuPalette.Olive;
        ruleImg.raycastTarget = false;
        _tip = Label(_panel.transform, "Consejo", "", textFont, 32, MenuPalette.WithAlpha(MenuPalette.White, 0.85f));
        Stretch(_tip.gameObject, new Vector2(0.18f, 0.26f), new Vector2(0.82f, 0.36f));

        // The bar: a thin olive track, filled in gold as the level loads
        GameObject track = Node(_panel.transform, "Barra");
        Stretch(track, new Vector2(0.3f, 0.14f), new Vector2(0.7f, 0.14f));
        ((RectTransform)track.transform).sizeDelta = new Vector2(0f, 6f);
        var trackImg = track.AddComponent<Image>();
        trackImg.color = MenuPalette.WithAlpha(MenuPalette.Olive, 0.6f);
        trackImg.raycastTarget = false;
        GameObject fill = Node(track.transform, "Relleno");
        Stretch(fill, Vector2.zero, new Vector2(0f, 1f));
        var fillImg = fill.AddComponent<Image>();
        fillImg.color = MenuPalette.Gold;
        fillImg.raycastTarget = false;
        _fill = (RectTransform)fill.transform;
        _status = Label(_panel.transform, "Cargando", LoadingText, textFont, 26, MenuPalette.WithAlpha(MenuPalette.White, 0.6f));
        Stretch(_status.gameObject, new Vector2(0.3f, 0.15f), new Vector2(0.7f, 0.2f));
    }

    private static Text Label(Transform parent, string name, string text, Font font, int size, Color color)
    {
        GameObject go = Node(parent, name);
        var t = go.AddComponent<Text>();
        t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.text = text;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static GameObject Node(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(GameObject go, Vector2 min, Vector2 max)
    {
        var r = (RectTransform)go.transform;
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
