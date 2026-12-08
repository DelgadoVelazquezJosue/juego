using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// The touch controls (Android, arquitectura.md §7.8 phase 1, 2026-12-01): a floating stick on the left, a camera drag
/// on the right and the buttons of the GDD's actions at the lower right (LIGERO, FUERTE, SALTO, ESQUIVA, GUARDIA held,
/// AGACHAR, TOMAR), CORRER next to the stick (a toggle; releasing the stick turns it off) and the pause at the upper
/// right. Touches are read directly (EnhancedTouch, no .inputactions, P6) and written to TouchInput, which
/// PlayerInputHandler and CameraFollow read. Each new finger goes to the first piece that takes it: the buttons, then
/// the stick's zone, then the camera. The canvas (order 25: over the HUD, under the prompts and the menus) is built at
/// runtime inside the screen's safe area. It exists only with a touch screen (created when the game starts with one, or
/// when one is connected) and shows only while the HUD may (GameplayHudVisibility) and a player is alive; hidden, it
/// releases everything and ignores the fingers that touched meanwhile.
/// </summary>
[DefaultExecutionOrder(-200)] // before the player reads its input
public sealed class TouchControls : MonoBehaviour
{
    public const string ObjectName = "ControlesTactiles";
    private const float FadeTime = 0.2f;

    private static TouchControls _instance;

    private readonly List<ITouchTarget> _targets = new List<ITouchTarget>();
    private readonly List<TouchButtonView> _buttons = new List<TouchButtonView>();
    private readonly Dictionary<int, ITouchTarget> _owners = new Dictionary<int, ITouchTarget>();
    private readonly List<int> _lifted = new List<int>();
    private readonly HashSet<int> _ignored = new HashSet<int>();

    private IHudVisibility _visibility;
    private CanvasGroup _group;
    private RectTransform _safeArea;
    private Rect _appliedSafeArea;
    private VirtualStick _stick;
    private bool _active;

    /// <summary>The controls exist (a touch screen is there).</summary>
    public static TouchControls Instance => _instance;

    /// <summary>The controls are on screen and take fingers.</summary>
    public bool Active => _active;

    /// <summary>Creates the controls once (kept across scenes).</summary>
    public static TouchControls Ensure()
    {
        if (_instance != null) return _instance;
        var go = new GameObject(ObjectName);
        DontDestroyOnLoad(go);
        return go.AddComponent<TouchControls>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        InputSystem.onDeviceChange += OnDeviceChange;
        if (Touchscreen.current != null) Ensure();
    }

    private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (change == InputDeviceChange.Added && device is Touchscreen && Application.isPlaying) Ensure();
    }

    /// <summary>Replaces the visibility rule (tests).</summary>
    public void SetVisibility(IHudVisibility visibility) => _visibility = visibility ?? new GameplayHudVisibility();

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        _visibility ??= new GameplayHudVisibility();
        Build();
    }

    private void OnEnable() => EnhancedTouchSupport.Enable();

    private void OnDisable()
    {
        ReleaseAll();
        EnhancedTouchSupport.Disable();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        FitSafeArea();
        bool show = _visibility.CanShow && Player.Instance != null;
        if (show != _active)
        {
            _active = show;
            ReleaseAll();
            if (show) IgnoreCurrentTouches();
        }
        _group.alpha = Mathf.MoveTowards(_group.alpha, _active ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);
        if (_active) Route();
        for (int i = 0; i < _buttons.Count; i++) _buttons[i].Refresh();
    }

    /// <summary>
    /// Hands new fingers to their piece, moves the held ones and releases the lifted ones. A finger is new the first
    /// time it is seen, whatever its phase: a Began can be missed between two frames, and a quick tap can begin and end
    /// within one (its button is then pressed and released at once, and the press still counts).
    /// </summary>
    private void Route()
    {
        foreach (ETouch touch in ETouch.activeTouches)
        {
            int id = touch.touchId;
            if (_ignored.Contains(id)) continue;
            Vector2 at = touch.screenPosition;
            UnityEngine.InputSystem.TouchPhase phase = touch.phase;
            bool lifted = phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled;
            if (!_owners.TryGetValue(id, out ITouchTarget owner))
            {
                owner = Capture(touch.startScreenPosition);
                if (owner == null) { _ignored.Add(id); continue; } // on nothing: never asked again
                _owners[id] = owner;
            }
            if (lifted)
            {
                owner.Release();
                _owners.Remove(id);
            }
            else owner.Drag(at);
        }
        // A finger the touch screen no longer reports (lost focus, device gone) lets go too
        _lifted.Clear();
        foreach (int id in _owners.Keys) if (!IsActive(id)) _lifted.Add(id);
        foreach (int id in _lifted)
        {
            _owners[id].Release();
            _owners.Remove(id);
        }
        _ignored.RemoveWhere(id => !IsActive(id));
    }

    private ITouchTarget Capture(Vector2 screenPosition)
    {
        for (int i = 0; i < _targets.Count; i++)
            if (_targets[i].TryCapture(screenPosition)) return _targets[i];
        return null;
    }

    /// <summary>The fingers already on the screen when the controls show (the tap on "Continuar") are not theirs.</summary>
    private void IgnoreCurrentTouches()
    {
        _ignored.Clear();
        foreach (ETouch touch in ETouch.activeTouches) _ignored.Add(touch.touchId);
    }

    private static bool IsActive(int id)
    {
        foreach (ETouch touch in ETouch.activeTouches) if (touch.touchId == id) return true;
        return false;
    }

    private void ReleaseAll()
    {
        foreach (ITouchTarget target in _owners.Values) target.Release();
        _owners.Clear();
        TouchInput.ReleaseAll();
    }

    // ─── Layout ─────────────────────────────────────────────────────────────────────────────

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f; // sized by the height: the same thumb reach on wide phones

        _safeArea = HudWidgets.Fill("ZonaSegura", transform);
        _group = _safeArea.gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = _group.blocksRaycasts = false;
        FitSafeArea();

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Vector2 lowerRight = new Vector2(1f, 0f), lowerLeft = Vector2.zero, upperRight = Vector2.one;

        // The buttons first: they take a finger before the stick's zone and the camera
        Action(font, InputDevices.TouchLight,    TouchButton.LightAttack, lowerRight, new Vector2(-200f, 190f), 96f);
        Action(font, InputDevices.TouchHeavy,    TouchButton.HeavyAttack, lowerRight, new Vector2(-405f, 135f), 74f);
        Action(font, InputDevices.TouchJump,     TouchButton.Jump,        lowerRight, new Vector2(-150f, 405f), 78f);
        Action(font, InputDevices.TouchDodge,    TouchButton.Dodge,       lowerRight, new Vector2(-355f, 320f), 66f);
        Action(font, InputDevices.TouchBlock,    TouchButton.Block,       lowerRight, new Vector2(-590f, 110f), 64f);
        Action(font, InputDevices.TouchSlide,    TouchButton.Slide,       lowerRight, new Vector2(-560f, 270f), 56f);
        Action(font, InputDevices.TouchInteract, TouchButton.Interact,    lowerRight, new Vector2(-300f, 500f), 54f);
        Add(new TouchButtonView(_safeArea, InputDevices.TouchSprint, lowerLeft, new Vector2(470f, 110f), 58f, font,
                                () => TouchInput.SetSprint(!TouchInput.SprintOn), null, () => TouchInput.SprintOn));
        Add(new TouchButtonView(_safeArea, "II", upperRight, new Vector2(-80f, -80f), 46f, font, OpenPause));

        _stick = new VirtualStick(_safeArea, new Vector2(240f, 240f), TouchInput.SetMove, () => TouchInput.SetSprint(false));
        _targets.Add(_stick);
        _targets.Add(new TouchLookArea());
    }

    private void Action(Font font, string name, TouchButton button, Vector2 anchor, Vector2 center, float radius) =>
        Add(new TouchButtonView(_safeArea, name, anchor, center, radius, font,
                                () => TouchInput.Press(button), () => TouchInput.Release(button)));

    private void Add(TouchButtonView button)
    {
        _buttons.Add(button);
        _targets.Add(button);
    }

    private static void OpenPause()
    {
        if (GamePause.IsPaused || DeathScreen.Blocking || EndCredits.Showing) return;
        PauseMenu menu = FindAnyObjectByType<PauseMenu>();
        if (menu != null) menu.Open();
    }

    /// <summary>Keeps the controls inside the screen's safe area (notches, rounded corners).</summary>
    private void FitSafeArea()
    {
        Rect safe = Screen.safeArea;
        if (safe == _appliedSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
        _appliedSafeArea = safe;
        _safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        _safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
    }
}
