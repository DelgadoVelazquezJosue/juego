using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The bosses' health bar (2026-12-02, Josue: "una barra de vida de los jefes de Aldea y el jefe de Capital en medio en
/// la parte superior de la pantalla"). It departs from the GDD §16 (no boss bar). Built at runtime on its own canvas
/// (order 25: under the notices, the fade, the loading and death screens and the pause): while a BossArena is shut (the
/// fight is on), its boss's name and health in the upper middle; the lost part lingers a moment as a pale trail before
/// it drains. It fades out when the boss dies or the arena opens. Josue's weapon emblem in the upper left was left out
/// on integration (Axel, 2026-12-02): the player's HUD (PlayerHud, P63) already shows the life and the weapon there.
/// It hides with no player (menus), in the pause, in a story sequence, on the loading and death screens and in the
/// credits. It creates itself once the first scene loads and lives across scenes (DontDestroyOnLoad).
/// </summary>
public class CombatHud : MonoBehaviour
{
    /// <summary>The bar's width (reference px, 1920×1080).</summary>
    public const float BarWidth = 720f;

    /// <summary>Seconds the lost health lingers before draining, and how fast it drains (fraction per second).</summary>
    public const float TrailDelay = 0.45f, TrailSpeed = 0.9f;

    public static CombatHud Instance { get; private set; }

    /// <summary>The boss's bar shows (tests).</summary>
    public bool BossShowing => _root != null && _root.alpha > 0.5f && _bossGroup != null && _bossGroup.alpha > 0.5f;
    public string BossLabel => _bossName != null ? _bossName.text : "";
    public float BossFill => _bossFill != null ? _bossFill.rectTransform.anchorMax.x : 0f;

    private CanvasGroup _root, _bossGroup;
    private Text _bossName;
    private Image _bossFill, _bossTrail;

    private Player _player;

    private BossArena _arena;
    private HealthSystem _bossHealth;
    private float _trail = 1f, _lastHitAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("HUD_Combate");
        DontDestroyOnLoad(go);
        go.AddComponent<CombatHud>();
    }

    private void Awake()
    {
        Instance = this;
        Build();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Player.Instance != _player) Bind(Player.Instance);

        bool visible = _player != null && !GamePause.IsPaused && !GamePause.CinematicLock && StorySequence.Active == null &&
                       !LoadingScreen.Visible && !DeathScreen.Blocking && !EndCredits.Showing;
        _root.alpha = Mathf.MoveTowards(_root.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 4f);

        UpdateBoss();
    }

    private void Bind(Player player)
    {
        _player = player;
        // Shippori Mincho, the font StorySetup gives the subtitles (Viaje is loaded once there is a player)
        Subtitles subtitles = player != null ? FindAnyObjectByType<Subtitles>(FindObjectsInactive.Include) : null;
        if (subtitles != null && subtitles.Font != null) _bossName.font = subtitles.Font;
    }

    // ─── The boss ──────────────────────────────────────────────────────────────────────────

    private void UpdateBoss()
    {
        BossArena fighting = null;
        foreach (BossArena arena in BossArena.All)
            if (arena != null && arena.Closed && !arena.Cleared && arena.Boss != null) { fighting = arena; break; }

        if (fighting != null && fighting != _arena)
        {
            _arena = fighting;
            _bossHealth = fighting.Boss.Health != null ? fighting.Boss.Health : fighting.Boss.GetComponent<HealthSystem>();
            EnemyData data = fighting.Boss.Data;
            _bossName.text = data != null && !string.IsNullOrEmpty(data.enemyName) ? data.enemyName : "Jefe";
            _trail = _bossHealth != null ? _bossHealth.Fraction : 1f;
        }

        float fraction = _bossHealth != null ? _bossHealth.Fraction : 0f;
        if (fraction < _trail - 0.0001f && fraction < BossFill - 0.0001f) _lastHitAt = Time.unscaledTime;
        if (fraction >= _trail) _trail = fraction;
        else if (Time.unscaledTime - _lastHitAt > TrailDelay) _trail = Mathf.MoveTowards(_trail, fraction, TrailSpeed * Time.unscaledDeltaTime);
        SetFill(_bossFill, fraction);
        SetFill(_bossTrail, _trail);

        bool show = fighting != null;
        _bossGroup.alpha = Mathf.MoveTowards(_bossGroup.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 3f : 1.2f));
        if (_bossGroup.alpha <= 0f && !show)
        {
            _arena = null;
            _bossHealth = null;
        }
    }

    private static void SetFill(Image image, float fraction)
    {
        RectTransform r = image.rectTransform;
        r.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
    }

    // ─── The canvas ────────────────────────────────────────────────────────────────────────

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _root = gameObject.AddComponent<CanvasGroup>();
        _root.alpha = 0f;
        _root.interactable = _root.blocksRaycasts = false;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // Bind gives it the subtitles' font

        // Upper middle: the boss's name over its bar
        RectTransform boss = Rect("Jefe", transform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(BarWidth + 16f, 84f));
        boss.pivot = new Vector2(0.5f, 1f);
        boss.anchoredPosition = new Vector2(0f, -36f);
        _bossGroup = boss.gameObject.AddComponent<CanvasGroup>();
        _bossGroup.alpha = 0f;
        RectTransform bossNameRect = Rect("Nombre", boss, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(BarWidth, 44f));
        bossNameRect.pivot = new Vector2(0.5f, 1f);
        bossNameRect.anchoredPosition = Vector2.zero;
        _bossName = Label(bossNameRect, font, 32, TextAnchor.MiddleCenter);

        RectTransform frame = Rect("Marco", boss, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(BarWidth + 8f, 26f));
        frame.pivot = new Vector2(0.5f, 0f);
        frame.anchoredPosition = new Vector2(0f, 6f);
        var frameImage = frame.gameObject.AddComponent<Image>();
        frameImage.color = MenuPalette.WithAlpha(MenuPalette.Gold, 0.85f);
        frameImage.raycastTarget = false;
        RectTransform back = Stretch("Fondo", frame, 2f);
        var backImage = back.gameObject.AddComponent<Image>();
        backImage.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0.9f);
        backImage.raycastTarget = false;
        _bossTrail = Fill("Rastro", back, new Color(0.95f, 0.88f, 0.72f, 0.85f));
        _bossFill = Fill("Vida", back, new Color(0.62f, 0.07f, 0.06f, 1f));
        RectTransform shine = Rect("Brillo", _bossFill.rectTransform, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        shine.anchorMin = new Vector2(0f, 0.55f);
        shine.anchorMax = Vector2.one;
        shine.offsetMin = shine.offsetMax = Vector2.zero;
        var shineImage = shine.gameObject.AddComponent<Image>();
        shineImage.color = new Color(1f, 0.45f, 0.35f, 0.25f);
        shineImage.raycastTarget = false;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(anchor.x, anchor.y);
        r.anchoredPosition = position;
        r.sizeDelta = size;
        return r;
    }

    private static RectTransform Stretch(string name, Transform parent, float inset)
    {
        RectTransform r = Rect(name, parent, Vector2.zero, Vector2.zero, Vector2.zero);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
        return r;
    }

    private static Image Fill(string name, Transform parent, Color color)
    {
        RectTransform r = Stretch(name, parent, 0f);
        r.pivot = new Vector2(0f, 0.5f);
        var image = r.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(RectTransform r, Font font, int size, TextAnchor alignment)
    {
        var text = r.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = MenuPalette.White;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.raycastTarget = false;
        var shadow = r.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }
}
