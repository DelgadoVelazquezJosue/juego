using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The death screen (decision P53, GDD §17): ShowDelay seconds after the player dies (the death animation plays
/// first) it fades in over FadeTime on its own canvas (order 48: over the subtitles and the credits, under the pause):
/// an Ink veil, "HAS CAÍDO", "Tu camino aún no termina." and REINTENTAR, selected. The player stays dead until
/// REINTENTAR (PlayerDeadState does not respawn by itself while an instance exists); Retry asks for one respawn per
/// death (PlayerMovement.Respawn: the last checkpoint, full health, the checkpoint's weapon, the boss arenas reset by
/// the StoryDirector and BossArena). Any respawn hides it (a LevelExit in the middle of a death too). REINTENTAR works
/// with the keyboard (Enter), the mouse, a touch and a gamepad's submit through the scene's EventSystem; the cursor is
/// free while it shows. The pause does not open meanwhile (PauseMenu reads Blocking). StorySetup places it in Viaje.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    public const float ShowDelay = 1.6f, FadeTime = 0.4f;
    public const string Title = "HAS CAÍDO", Line = "Tu camino aún no termina.", ButtonLabel = "REINTENTAR";

    [Tooltip("Yuji Mai (the menus' brush font; StorySetup assigns it).")]
    [SerializeField] private Font brushFont;
    [Tooltip("Shippori Mincho (StorySetup assigns it).")]
    [SerializeField] private Font textFont;

    public static DeathScreen Instance { get; private set; }

    /// <summary>The screen is on (fading in or shown).</summary>
    public bool Showing => _panel != null && _panel.activeSelf;

    /// <summary>The player is dead and the screen is on or about to come: the pause stays closed.</summary>
    public static bool Blocking => Instance != null && Instance._dead;

    private GameObject _panel;
    private CanvasGroup _group;
    private Button _button;
    private HealthSystem _health;
    private PlayerMovement _player;
    private bool _dead, _requested;
    private float _diedAt;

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
        if (_health != null) _health.OnDeath -= OnDied;
        if (_player != null) _player.Respawned -= OnRespawned;
    }

    private void Update()
    {
        if (_player == null && Player.Instance != null) Bind(Player.Instance);
        if (!_dead) return;
        float since = Time.unscaledTime - _diedAt;
        if (since < ShowDelay) return;
        if (!_panel.activeSelf) Show();
        _group.alpha = Mathf.Clamp01((since - ShowDelay) / FadeTime);
        // A click on the veil leaves nothing selected: REINTENTAR again, so Enter and a gamepad always reach it
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && !_requested)
            EventSystem.current.SetSelectedGameObject(_button.gameObject);
    }

    private void Bind(Player player)
    {
        _player = player.GetComponent<PlayerMovement>();
        _health = player.GetComponent<HealthSystem>();
        if (_health != null) _health.OnDeath += OnDied;
        if (_player != null) _player.Respawned += OnRespawned;
    }

    private void OnDied()
    {
        if (_dead) return;
        _dead = true;
        _requested = false;
        _diedAt = Time.unscaledTime;
    }

    private void Show()
    {
        _group.alpha = 0f;
        _button.interactable = true;
        _panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_button.gameObject);
    }

    /// <summary>REINTENTAR: one respawn per death. False if the screen is not on or one was already asked for.</summary>
    public bool Retry()
    {
        if (!_dead || !Showing || _requested || _player == null) return false;
        _requested = true;
        _button.interactable = false;
        _player.Respawn(); // OnRespawned hides the screen
        GamePause.HoldInputUntilReleased(); // the key that pressed REINTENTAR is not a jump or a blow
        return true;
    }

    private void OnRespawned()
    {
        bool wasShowing = Showing;
        _dead = false;
        _requested = false;
        _panel.SetActive(false);
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _button.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        if (wasShowing)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // ─── The interface ───────────────────────────────────────────────────────────

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 48;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        _panel = Node(transform, "Pantalla");
        Stretch(_panel, Vector2.zero, Vector2.one);
        _group = _panel.AddComponent<CanvasGroup>();
        var veil = _panel.AddComponent<Image>();
        veil.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0.78f);

        // A dark ink band across the middle, edged by two thin olive rules
        GameObject band = Node(_panel.transform, "Banda");
        Stretch(band, new Vector2(0f, 0.26f), new Vector2(1f, 0.70f));
        var bandImg = band.AddComponent<Image>();
        bandImg.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0.9f);
        bandImg.raycastTarget = false;
        foreach ((string name, float y) in new[] { ("Filete_Superior", 0.70f), ("Filete_Inferior", 0.26f) })
        {
            GameObject rule = Node(_panel.transform, name);
            Stretch(rule, new Vector2(0.18f, y), new Vector2(0.82f, y));
            ((RectTransform)rule.transform).sizeDelta = new Vector2(0f, 2f);
            var img = rule.AddComponent<Image>();
            img.color = MenuPalette.Olive;
            img.raycastTarget = false;
        }

        Text title = Label(_panel.transform, "Titulo", Title, brushFont, 120, MenuPalette.White);
        Stretch(title.gameObject, new Vector2(0.1f, 0.50f), new Vector2(0.9f, 0.68f));
        Text line = Label(_panel.transform, "Linea", Line, textFont, 38, MenuPalette.WithAlpha(MenuPalette.White, 0.85f));
        Stretch(line.gameObject, new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.50f));

        // REINTENTAR: the menus' entry (the golden mark and golden text when selected; no hover look of its own)
        GameObject go = Node(_panel.transform, ButtonLabel);
        Stretch(go, new Vector2(0.5f, 0.33f), new Vector2(0.5f, 0.33f));
        ((RectTransform)go.transform).sizeDelta = new Vector2(420f, 72f);
        var hit = go.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f); // the area a click or a touch hits
        Text label = Label(go.transform, "Texto", ButtonLabel, brushFont, 52, MenuPalette.White);
        Stretch(label.gameObject, Vector2.zero, Vector2.one);
        GameObject mark = Node(go.transform, "Marca");
        Stretch(mark, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        ((RectTransform)mark.transform).sizeDelta = new Vector2(180f, 4f);
        var markImg = mark.AddComponent<Image>();
        markImg.color = MenuPalette.Gold;
        markImg.raycastTarget = false;
        mark.SetActive(false);
        _button = go.AddComponent<Button>();
        _button.targetGraphic = label;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = MenuPalette.White;
        colors.highlightedColor = MenuPalette.White;
        colors.selectedColor = MenuPalette.Gold;
        colors.pressedColor = MenuPalette.Gold;
        colors.disabledColor = MenuPalette.WithAlpha(MenuPalette.White, 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0f;
        _button.colors = colors;
        _button.navigation = new Navigation { mode = Navigation.Mode.None };
        _button.onClick.AddListener(() => Retry());
        var entry = go.AddComponent<MenuButton>();
        entry.SetMark(mark);
    }

    private Text Label(Transform parent, string name, string text, Font font, int size, Color color)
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
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = MenuPalette.WithAlpha(MenuPalette.Ink, 0.9f);
        shadow.effectDistance = new Vector2(2f, -2f);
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
