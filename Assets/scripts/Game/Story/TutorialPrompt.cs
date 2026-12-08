using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A tutorial prompt on screen (decision P51, chapter 1; the settlement's TutorialZone prompts since 2026-11-16). Since
/// 2026-11-23 (Axel: "que no sea un texto plano, que tenga estilo oriental minimalista") it is drawn in ink: a brush
/// stroke behind one row of text in Shippori Mincho, each key in a light paper square (with a gamepad, its button), the
/// opening tag ("[SALTO]") as a small gold title above, low in the middle of the screen (above the pickup prompt and the
/// subtitles), fading in and out in 0.4 s of real time. Show replaces what it says; with seconds above 0 it hides by
/// itself after them (in game time, so the pause holds it). The brush and the key square are drawn once at runtime (no
/// assets). The canvas is built the first time it is needed, under the pause (order 30).
/// </summary>
public class TutorialPrompt : MonoBehaviour
{
    private static TutorialPrompt _instance;

    private const float FadeSeconds = 0.4f, MaxRowWidth = 1700f, BrushPadding = 170f, BrushHeight = 118f;
    private const int TextSize = 30, KeySize = 26, TitleSize = 22;

    private static readonly Color Paper = new Color(0.94f, 0.91f, 0.83f);
    private static readonly Color Ink = new Color(0.07f, 0.06f, 0.05f);
    private static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f);

    private static readonly Regex TitleTag = new Regex(@"^\[([^\]]+)\]\s*", RegexOptions.CultureInvariant);
    // The keys as the prompts write them, and the gamepad's buttons once InputDevices.ForDevice has named them (single
    // capitals such as "A" only count as keys with a gamepad, where they are buttons, never as a Spanish word)
    private static readonly Regex DeskKeys = new Regex(@"\b(WASD|A/D|ESPACIO|SHIFT|Ratón|Clic izquierdo|Clic derecho|J|K|L|Q|C|E)\b", RegexOptions.CultureInvariant);
    private static readonly Regex PadKeys = new Regex(@"\b(Stick izquierdo|Stick derecho|LB|RB|LT|RT|X|Y|A|B)\b", RegexOptions.CultureInvariant);
    // The touch controls' buttons (2026-12-01), as InputDevices.ForDevice names them
    private static readonly Regex TouchKeys = new Regex(@"\b(Stick|Arrastrar|SALTO|CORRER|LIGERO|FUERTE|GUARDIA|ESQUIVA|AGACHAR|TOMAR)\b", RegexOptions.CultureInvariant);

    private static Sprite _brush, _keyCap;

    private string _text = string.Empty;   // as written
    private string _shown = string.Empty;  // for the device in use
    private Font _font;
    private GameObject _panel;
    private CanvasGroup _group;
    private RectTransform _row, _stroke;
    private Text _title;
    private float _alpha, _target, _hideAt = -1f;

    /// <summary>A prompt is on screen (or fading in): false from the moment it is hidden.</summary>
    public static bool Visible => _instance != null && _instance._target > 0f;

    /// <summary>What the prompt says (empty when there is none).</summary>
    public static string Text => Visible ? _instance._text : string.Empty;

    /// <summary>What it shows: <see cref="Text"/> with the gamepad's buttons when one is in use (2026-11-19), or the
    /// touch controls' (2026-12-01).</summary>
    public static string Shown => Visible ? _instance._shown : string.Empty;

    /// <summary>Shows <paramref name="text"/>; with <paramref name="seconds"/> above 0 it hides after them.</summary>
    public static void Show(string text, float seconds = 0f)
    {
        if (_instance == null) Build();
        _instance._text = text ?? string.Empty;
        _instance.Draw();
        _instance._hideAt = seconds > 0f ? Time.time + seconds : -1f;
        _instance._target = 1f;
        _instance._panel.SetActive(true);
    }

    public static void Hide()
    {
        if (_instance == null) return;
        _instance._hideAt = -1f;
        _instance._target = 0f;
    }

    private void Update()
    {
        if (_hideAt >= 0f && Time.time >= _hideAt) Hide();
        _alpha = Mathf.MoveTowards(_alpha, _target, Time.unscaledDeltaTime / FadeSeconds);
        _group.alpha = _alpha;
        if (_alpha <= 0f && _target <= 0f && _panel.activeSelf) _panel.SetActive(false);
    }

    private void OnEnable() => InputDevices.Changed += Draw;

    private void OnDestroy()
    {
        InputDevices.Changed -= Draw;
        if (_instance == this) _instance = null;
    }

    // ─── The row ───────────────────────────────────────────────────────────────────────────

    /// <summary>Writes the text for the device in use: the title, then text and keys in one row over the stroke.</summary>
    private void Draw()
    {
        bool pad = InputDevices.UsingGamepad;
        _shown = InputDevices.ForDevice(_text);
        if (pad) _shown = _shown.Replace("Ratón", "Stick derecho");
        Regex keys = pad ? PadKeys : InputDevices.UsingTouch ? TouchKeys : DeskKeys;

        string body = _shown;
        Match tag = TitleTag.Match(body);
        _title.text = tag.Success ? tag.Groups[1].Value : string.Empty;
        if (tag.Success) body = body.Substring(tag.Length);

        for (int i = _row.childCount - 1; i >= 0; i--)
        {
            GameObject old = _row.GetChild(i).gameObject;
            old.SetActive(false);   // (Destroy waits for the frame's end: the layout below must not count it)
            Destroy(old);
        }
        foreach ((string piece, bool key) in Split(body, keys))
        {
            if (!key) { Words(piece); continue; }
            if (piece == "WASD") foreach (char c in piece) Key(c.ToString());
            else if (piece == "A/D") { Key("A"); Key("D"); }
            else Key(piece);
        }

        _row.localScale = Vector3.one;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_row);
        float width = _row.rect.width;
        float scale = width > MaxRowWidth ? MaxRowWidth / width : 1f;
        _row.localScale = Vector3.one * scale;
        _stroke.sizeDelta = new Vector2(width * scale + BrushPadding, BrushHeight);
    }

    /// <summary><paramref name="text"/> cut into runs of words and keys, in order (blank runs dropped).</summary>
    private static List<(string piece, bool key)> Split(string text, Regex keys)
    {
        var pieces = new List<(string, bool)>();
        int at = 0;
        foreach (Match m in keys.Matches(text))
        {
            if (m.Index > at) AddWords(pieces, text.Substring(at, m.Index - at));
            pieces.Add((m.Value, true));
            at = m.Index + m.Length;
        }
        if (at < text.Length) AddWords(pieces, text.Substring(at));
        return pieces;
    }

    private static void AddWords(List<(string, bool)> pieces, string words)
    {
        words = words.Trim();
        if (words.Length > 0) pieces.Add((words, false));
    }

    private void Words(string words)
    {
        Text label = Label("Texto", _row, TextSize, Paper);
        label.text = words;
    }

    private void Key(string name)
    {
        var cap = new GameObject("Tecla", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
        cap.transform.SetParent(_row, false);
        var image = cap.GetComponent<Image>();
        image.sprite = _keyCap;
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        var layout = cap.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 6, 6);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        Text label = Label("Nombre", cap.transform, KeySize, Ink);
        label.text = name;
        label.fontStyle = FontStyle.Bold;
        cap.AddComponent<LayoutElement>().minWidth = 44f;
    }

    private Text Label(string name, Transform parent, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<Text>();
        label.font = _font;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    // ─── The canvas ────────────────────────────────────────────────────────────────────────

    private static void Build()
    {
        if (_brush == null) _brush = BrushSprite();
        if (_keyCap == null) _keyCap = KeyCapSprite();

        var root = new GameObject("Aviso_Entrenamiento");
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _instance = root.AddComponent<TutorialPrompt>();
        // Shippori Mincho, the font StorySetup gives the subtitles (the built-in one where there are none)
        Subtitles subtitles = FindAnyObjectByType<Subtitles>(FindObjectsInactive.Include);
        _instance._font = subtitles != null && subtitles.Font != null ? subtitles.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Low in the middle: above the pickup prompt (0.22) and the subtitles' paper (the bottom)
        var panel = new GameObject("Aviso", typeof(RectTransform), typeof(CanvasGroup));
        panel.transform.SetParent(root.transform, false);
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.32f);
        rect.sizeDelta = Vector2.zero;
        var group = panel.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = group.interactable = false;

        var stroke = new GameObject("Pincelada", typeof(RectTransform), typeof(Image));
        stroke.transform.SetParent(panel.transform, false);
        var strokeImage = stroke.GetComponent<Image>();
        strokeImage.sprite = _brush;
        strokeImage.raycastTarget = false;

        var title = _instance.Label("Titulo", panel.transform, TitleSize, Gold);
        ((RectTransform)title.transform).anchoredPosition = new Vector2(0f, BrushHeight * 0.5f + 10f);

        var row = new GameObject("Fila", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        row.transform.SetParent(panel.transform, false);
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = row.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _instance._panel = panel;
        _instance._group = group;
        _instance._stroke = (RectTransform)stroke.transform;
        _instance._row = (RectTransform)row.transform;
        _instance._title = title;
        panel.SetActive(false);
    }

    /// <summary>
    /// A horizontal stroke of ink (1024 × 160): ragged top and bottom edges, dry streaks along it and frayed ends, from
    /// Perlin noise with fixed offsets (the same stroke every run).
    /// </summary>
    private static Sprite BrushSprite()
    {
        const int w = 1024, h = 160;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Pincelada" };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (h - 1f);
            float endReach = 0.05f + 0.07f * Mathf.PerlinNoise(v * 9f, 3.7f);   // the ends fray unevenly
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f);
                float half = 0.36f + 0.08f * (Mathf.PerlinNoise(u * 7f, 1.3f) - 0.5f) + 0.03f * (Mathf.PerlinNoise(u * 31f, 5.1f) - 0.5f);
                float edge = 1f - Mathf.SmoothStep(half - 0.05f, half, Mathf.Abs(v - 0.5f));
                float streak = Mathf.Lerp(0.7f, 1f, Mathf.PerlinNoise(u * 2.5f + 11f, v * 38f));
                float ends = Mathf.SmoothStep(0f, endReach, u) * Mathf.SmoothStep(0f, endReach * 1.6f, 1f - u);
                float a = Mathf.Clamp01(edge * streak * ends) * 0.86f;
                pixels[y * w + x] = new Color(Ink.r, Ink.g, Ink.b, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>A light paper square with rounded corners (64 × 64, 9-sliced at 16 px) and a slightly darker rim.</summary>
    private static Sprite KeyCapSprite()
    {
        const int size = 64;
        const float radius = 14f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Tecla" };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Distance inside the rounded square (negative outside)
                float dx = Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (size - radius), 0f);
                float dy = Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (size - radius), 0f);
                float inside = radius - Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(inside);
                Color c = Color.Lerp(Paper * 0.82f, Paper, Mathf.Clamp01((inside - 1f) / 3f));
                c.a = a * 0.95f;
                pixels[y * size + x] = c;
            }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
    }
}
