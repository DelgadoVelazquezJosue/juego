using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The story's dialogue on screen (decision P51, spec §7): the Spanish text of the line playing, from
/// Narrator.LineStarted to LineEnded; nothing in the silences. Since 2026-11-29 (Axel: "que el diálogo se sienta vivo
/// y cinematográfico, no texto en un papel", inspired by Undertale) it is a dialogue box of black lacquer with a thin
/// gold rim, low in the middle of the screen: it opens (it grows from a line and fades in, 0.18 s), the text is
/// written letter by letter in Shippori Mincho (CharsPerSecond, a little pause after each comma and stop) and every
/// letter that appears sounds a short voice blip, its pitch the line's VoicePitch (each speaker his own voice) with a
/// small random variation, as Undertale's characters speak; once the line is written a small gold diamond blinks at
/// the box's corner. Lines with a recorded voice (Clip) are written without blips. Letters not yet written are
/// transparent in the same text, so the words never jump from one line to the next while they appear. The typing runs
/// on real time but stops while the game is paused. The box and the blip are made at runtime (no assets). It builds
/// its own canvas (under the pause menu). Shown is the whole line (for the tests); Typed what is written so far.
/// </summary>
public class Subtitles : MonoBehaviour
{
    public const float FadeTime = 0.18f;
    /// <summary>Letters written per second, and the extra pauses (s) after a comma and after a stop.</summary>
    public const float CharsPerSecond = 34f, CommaPause = 0.12f, StopPause = 0.28f;
    /// <summary>Padding (canvas units) between the box's edge and the text.</summary>
    private const float PadX = 64f, PadY = 28f, MinHeight = 104f;
    /// <summary>Shortest time (s) between two blips: fast text sounds as a voice, not as a buzz.</summary>
    private const float BlipGap = 0.055f;

    private static readonly Color Lacquer = new Color(0.035f, 0.03f, 0.028f, 0.94f);
    private static readonly Color Rim = new Color(0.80f, 0.64f, 0.34f);
    private static readonly Color Paper = new Color(0.95f, 0.92f, 0.85f);

    [Tooltip("Shippori Mincho (StorySetup assigns it); the built-in font if empty.")]
    [SerializeField] private Font font;

    /// <summary>The narration's font (TutorialPrompt writes in it too, 2026-11-23).</summary>
    public Font Font => font;

    private Text _label;
    private Image _box, _marker;
    private CanvasGroup _group;
    private RectTransform _canvasRect, _boxRect;
    private AudioSource _voice;
    private AudioClip _blip;
    private Narrator _narrator;
    private NarrationLine _line;
    private string _full = "";
    private int _typed;
    private float _wait, _lastBlip = -1f, _open;
    private bool _on;

    /// <summary>The whole line on screen (written or still being written), empty in a silence.</summary>
    public string Shown => _label != null && _label.enabled ? _full : "";

    /// <summary>The part of the line written so far.</summary>
    public string Typed => _label != null && _label.enabled ? _full.Substring(0, _typed) : "";

    /// <summary>The whole line is written.</summary>
    public bool Finished => _typed >= _full.Length;

    /// <summary>The box's opacity now (0 hidden, 1 shown).</summary>
    public float BackgroundAlpha => _group != null ? _group.alpha : 0f;

    /// <summary>The box behind the text.</summary>
    public Image Background => _box;

    public Color TextColor => _label != null ? _label.color : Color.clear;

    /// <summary>The text on screen fits inside the box (tests).</summary>
    public bool TextFits
    {
        get
        {
            if (_label == null) return false;
            Canvas.ForceUpdateCanvases();
            return _label.preferredHeight <= _label.rectTransform.rect.height + 0.5f;
        }
    }

    /// <summary>The box lies inside the screen (tests).</summary>
    public bool InsideScreen
    {
        get
        {
            if (_box == null || _canvasRect == null) return false;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            _box.rectTransform.GetWorldCorners(corners);
            Rect screen = _canvasRect.rect;
            foreach (Vector3 c in corners)
            {
                Vector3 local = _canvasRect.InverseTransformPoint(c);
                if (!screen.Contains(new Vector2(local.x, local.y))) return false;
            }
            return true;
        }
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40; // under the pause menu (50)
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasRect = (RectTransform)transform;

        // The box: low in the middle, 62 % of the screen's width, its height set by the text (Show)
        var box = new GameObject("Dialogo", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        box.transform.SetParent(transform, false);
        _boxRect = (RectTransform)box.transform;
        _boxRect.anchorMin = new Vector2(0.19f, 0f);
        _boxRect.anchorMax = new Vector2(0.81f, 0f);
        _boxRect.pivot = new Vector2(0.5f, 0f);
        _boxRect.anchoredPosition = new Vector2(0f, 44f);
        _boxRect.sizeDelta = new Vector2(0f, MinHeight);
        _box = box.GetComponent<Image>();
        _box.sprite = BoxSprite();
        _box.type = Image.Type.Sliced;
        _box.raycastTarget = false;
        _group = box.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;

        var text = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        text.transform.SetParent(box.transform, false);
        var rect = (RectTransform)text.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(PadX, PadY);
        rect.offsetMax = new Vector2(-PadX, -PadY);
        _label = text.GetComponent<Text>();
        _label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _label.fontSize = 33;
        _label.lineSpacing = 1.1f;
        _label.alignment = TextAnchor.MiddleLeft;
        _label.horizontalOverflow = HorizontalWrapMode.Wrap;
        _label.verticalOverflow = VerticalWrapMode.Truncate;
        _label.supportRichText = true;
        _label.color = Paper;
        _label.raycastTarget = false;
        _label.text = "";
        _label.enabled = false;

        // The written line's mark: a small gold diamond at the box's lower right corner, blinking
        var marker = new GameObject("Marca", typeof(RectTransform), typeof(Image));
        marker.transform.SetParent(box.transform, false);
        var markerRect = (RectTransform)marker.transform;
        markerRect.anchorMin = markerRect.anchorMax = new Vector2(1f, 0f);
        markerRect.anchoredPosition = new Vector2(-30f, 22f);
        markerRect.sizeDelta = new Vector2(11f, 11f);
        markerRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        _marker = marker.GetComponent<Image>();
        _marker.color = Rim;
        _marker.raycastTarget = false;
        _marker.enabled = false;

        // The voice: a 2D source of its own (the narrator's carries the recorded lines), paused with the game
        _voice = gameObject.AddComponent<AudioSource>();
        _voice.playOnAwake = false;
        _voice.spatialBlend = 0f;
        _voice.volume = 0.32f;
        _voice.ignoreListenerPause = false;
        _blip = BlipClip();
    }

    private void Update()
    {
        if (_narrator == null && Narrator.Instance != null)
        {
            _narrator = Narrator.Instance;
            _narrator.LineStarted += Show;
            _narrator.LineEnded += Hide;
            if (_narrator.Current != null) Show(_narrator.Current);
        }
        float dt = GamePause.IsPaused ? 0f : Time.unscaledDeltaTime;
        float target = _on ? 1f : 0f;
        _open = Mathf.MoveTowards(_open, target, dt / FadeTime);
        _group.alpha = _open;
        // It opens from a line: grows in height and settles a little upward
        float ease = 1f - (1f - _open) * (1f - _open);
        _boxRect.localScale = new Vector3(1f, Mathf.Lerp(0.15f, 1f, ease), 1f);
        _boxRect.anchoredPosition = new Vector2(0f, 44f - 14f * (1f - ease));
        if (_on && _open >= 1f) Type(dt);
        _marker.enabled = _on && Finished && _full.Length > 0 && Mathf.Repeat(Time.unscaledTime, 0.9f) < 0.6f;
    }

    /// <summary>Writes the letters due in <paramref name="dt"/>, each with its blip, pausing after commas and stops.</summary>
    private void Type(float dt)
    {
        if (Finished) return;
        _wait -= dt;
        bool changed = false;
        while (_wait <= 0f && !Finished)
        {
            char c = _full[_typed++];
            changed = true;
            _wait += 1f / CharsPerSecond;
            if (c == ',' || c == ';' || c == ':') _wait += CommaPause;
            else if (c == '.' || c == '!' || c == '?' || c == '»') _wait += StopPause;
            if (char.IsLetterOrDigit(c)) Blip();
        }
        if (changed) _label.text = Written();
    }

    private void Blip()
    {
        if (_line == null || _line.Clip != null || _blip == null) return;
        if (Time.unscaledTime - _lastBlip < BlipGap) return;
        _lastBlip = Time.unscaledTime;
        _voice.pitch = Mathf.Max(0.3f, _line.VoicePitch) * Random.Range(0.94f, 1.06f);
        _voice.PlayOneShot(_blip);
    }

    /// <summary>The line with its unwritten part transparent: the words keep their place while they appear.</summary>
    private string Written()
    {
        if (Finished) return _full;
        return _full.Substring(0, _typed) + "<color=#00000000>" + _full.Substring(_typed) + "</color>";
    }

    private void OnDestroy()
    {
        if (_narrator == null) return;
        _narrator.LineStarted -= Show;
        _narrator.LineEnded -= Hide;
    }

    private void Show(NarrationLine line)
    {
        _line = line;
        // (rich text of the line itself is not used: a stray '<' would break the transparent tail)
        _full = (line.Spanish ?? "").Replace("<", "‹").Replace(">", "›");
        _typed = 0;
        _wait = 0.05f;
        _label.text = Written();
        _label.enabled = true;
        _on = true;
        // The box's height follows the text at the box's width
        Canvas.ForceUpdateCanvases();
        float width = Mathf.Max(1f, _boxRect.rect.width - 2f * PadX);
        TextGenerationSettings settings = _label.GetGenerationSettings(new Vector2(width, 0f));
        float textHeight = _label.cachedTextGeneratorForLayout.GetPreferredHeight(_full, settings) / _label.pixelsPerUnit;
        _boxRect.sizeDelta = new Vector2(0f, Mathf.Max(MinHeight, textHeight + 2f * PadY + 6f));
    }

    private void Hide(NarrationLine line)
    {
        _label.text = "";
        _label.enabled = false;
        _full = "";
        _typed = 0;
        _line = null;
        _on = false;
    }

    // ─── Made at runtime ────────────────────────────────────────────────────────────────

    /// <summary>
    /// The voice's blip (60 ms): a soft square wave at 196 Hz with its octave, a quick attack and an exponential fall, as
    /// the speech sounds of old games; the speaker's pitch is the source's.
    /// </summary>
    private static AudioClip BlipClip()
    {
        const int rate = 44100;
        int n = Mathf.RoundToInt(rate * 0.06f);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float phase = Mathf.Repeat(t * 196f, 1f);
            float square = phase < 0.5f ? 1f : -1f;
            float body = Mathf.Lerp(square, Mathf.Sin(2f * Mathf.PI * 196f * t), 0.45f) + 0.3f * Mathf.Sin(2f * Mathf.PI * 392f * t);
            float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 38f);
            data[i] = body * env * 0.5f;
        }
        var clip = AudioClip.Create("Voz_Dialogo", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>A box of black lacquer (64 × 64, 9-sliced at 20 px): rounded corners and a thin gold rim inside its edge.</summary>
    private static Sprite BoxSprite()
    {
        const int size = 64;
        const float radius = 10f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Dialogo" };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (size - radius), 0f);
                float dy = Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (size - radius), 0f);
                float inside = radius - Mathf.Sqrt(dx * dx + dy * dy);   // distance inside the edge
                Color c = Lacquer;
                float rim = 1f - Mathf.Clamp01(Mathf.Abs(inside - 5f) - 0.6f);   // the gold line 5 px in
                c = Color.Lerp(c, Rim, rim * 0.9f);
                c.a = Mathf.Clamp01(inside) * (rim > 0.01f ? 1f : Lacquer.a);
                pixels[y * size + x] = c;
            }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20f, 20f, 20f, 20f));
    }
}
