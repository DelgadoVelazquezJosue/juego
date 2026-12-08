using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The credits at the end of the game (decision P52, GDD §17): Text rolls up over Ink (MenuPalette) on its own
/// canvas (order 45: over the fade and the subtitles, under the pause), in real time, for Seconds or until Escape;
/// then the saved game is deleted (the story is over) and the main menu loads (SceneFlow resets the pause and the
/// time). The pause does not open while they show (PauseMenu reads Showing). StorySetup places it in Viaje with the
/// text CampaignSetup writes.
/// </summary>
public class EndCredits : MonoBehaviour
{
    /// <summary>Seconds the credits roll before going back to the menu.</summary>
    public const float Seconds = 20f;

    [Tooltip("Shippori Mincho (StorySetup assigns it); the built-in font if empty.")]
    [SerializeField] private Font font;

    [TextArea(8, 40)] public string Text = "";

    private static EndCredits _instance;
    private GameObject _panel;
    private RectTransform _roll;
    private Text _label;
    private float _shownAt;
    private bool _showing;

    /// <summary>The credits are on screen.</summary>
    public static bool Showing => _instance != null && _instance._showing;

    /// <summary>Rolls the credits (without an EndCredits in the scene, straight to the main menu).</summary>
    public static void Play()
    {
        if (_instance != null) _instance.Show();
        else Finish();
    }

    private void Awake()
    {
        _instance = this;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _panel = new GameObject("Fondo", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        _panel.transform.SetParent(transform, false);
        var panel = (RectTransform)_panel.transform;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        _panel.GetComponent<Image>().color = MenuPalette.Ink;

        var text = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        text.transform.SetParent(_panel.transform, false);
        _roll = (RectTransform)text.transform;
        _roll.anchorMin = new Vector2(0.2f, 0f);
        _roll.anchorMax = new Vector2(0.8f, 0f);
        _roll.pivot = new Vector2(0.5f, 1f);
        _label = text.GetComponent<Text>();
        _label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _label.fontSize = 34;
        _label.lineSpacing = 1.2f;
        _label.alignment = TextAnchor.UpperCenter;
        _label.horizontalOverflow = HorizontalWrapMode.Wrap;
        _label.verticalOverflow = VerticalWrapMode.Overflow;
        _label.color = MenuPalette.White;
        _label.raycastTarget = false;
        _panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Show()
    {
        _label.text = Text;
        _roll.sizeDelta = new Vector2(0f, _label.preferredHeight);
        _shownAt = Time.unscaledTime;
        _showing = true;
        GamePause.CinematicLock = true;
        if (Narrator.Instance != null) Narrator.Instance.StopAll();
        _panel.SetActive(true);
        Roll(0f);
    }

    private void Update()
    {
        if (!_showing) return;
        float t = Time.unscaledTime - _shownAt;
        Roll(t / Seconds);
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        if (t >= Seconds || (kb != null && kb.escapeKey.wasPressedThisFrame) ||
            (pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame))) // 2026-11-19
        {
            _showing = false;
            Finish();
        }
    }

    /// <summary>The text from just below the screen (0) to just above it (1).</summary>
    private void Roll(float k)
    {
        float screen = ((RectTransform)_panel.transform).rect.height;
        _roll.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, screen + _roll.sizeDelta.y, Mathf.Clamp01(k)));
    }

    private static void Finish()
    {
        SaveGame.Delete();
        SceneFlow.ToMainMenu();
    }
}
