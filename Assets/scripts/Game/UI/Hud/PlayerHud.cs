using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The in-game HUD (decision P63, 2026-11-30; it reverses P7, which had removed the old PlayerHUD):
/// the player's health at the upper left, a green bar on a lacquered plaque since 2026-12-01 (<see cref="HealthBarView"/>), and under it the
/// white icon of the weapon in his hands (<see cref="WeaponIconView"/>, which replaced the row of every weapon on the
/// same day). On its own canvas (order 20: under the checkpoint notice, the loading screen, the
/// death screen and the pause). It follows the live player (Player.OnPlayerSpawned) and fades out whenever
/// <see cref="IHudVisibility"/> says something else owns the screen. StorySetup places it in Viaje with the brush font.
/// </summary>
public class PlayerHud : MonoBehaviour
{
    private const float FadeTime = 0.25f;

    [Tooltip("Yuji Mai (the menus' brush font; StorySetup assigns it).")]
    [SerializeField] private Font brushFont;

    [Tooltip("Show the health bar.")]
    [SerializeField] private bool showHealth = true;

    [Tooltip("Show the weapon in the hands.")]
    [SerializeField] private bool showWeapon = true;

    private CanvasGroup _group;
    private HealthBarView _healthBar;
    private WeaponIconView _weaponIcon;
    private IHudVisibility _visibility;

    /// <summary>The HUD is on screen (tests).</summary>
    public bool Showing => _group != null && _group.alpha > 0f;
    public HealthBarView HealthBar => _healthBar;
    public WeaponIconView WeaponIcon => _weaponIcon;

    /// <summary>Replaces the visibility rule (tests, a future touch layout).</summary>
    public void SetVisibility(IHudVisibility visibility) => _visibility = visibility ?? new GameplayHudVisibility();

    private void Awake()
    {
        _visibility ??= new GameplayHudVisibility();
        Build();
    }

    private void OnEnable() => Player.OnPlayerSpawned += Bind;

    private void OnDisable()
    {
        Player.OnPlayerSpawned -= Bind;
        Bind(null);
    }

    private void Start()
    {
        if (Player.Instance != null) Bind(Player.Instance);
    }

    private void Bind(Player player)
    {
        _healthBar?.Bind(player != null ? player.GetComponent<HealthSystem>() : null);
        _weaponIcon?.Bind(player != null ? player.GetComponent<WeaponHolder>() : null);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _healthBar?.Tick(dt);
        float target = _visibility.CanShow && Player.Instance != null ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, dt / FadeTime);
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = HudWidgets.Fill("HUD", transform);
        _group = root.gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = _group.blocksRaycasts = false;

        if (showHealth) _healthBar = new HealthBarView(root, brushFont);
        if (showWeapon) _weaponIcon = new WeaponIconView(root, new Vector2(40f, showHealth ? -20f - HealthBarView.Height - 4f : -24f));
    }
}
