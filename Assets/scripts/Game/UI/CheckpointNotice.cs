using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The checkpoint's notice (2026-11-28, Axel: "agrega como un logo cada que llegues a una sección de checkpoint"): when a
/// checkpoint activates, the game's logo and "Punto de control" fade in at the lower right corner, stay a moment and fade
/// out, in real time (a pause does not hold it on screen). On its own canvas (order 30: under the loading screen, the
/// death screen and the pause). StorySetup places it in Viaje with the logo and the brush font.
/// </summary>
public class CheckpointNotice : MonoBehaviour
{
    /// <summary>Seconds to appear, to stay and to fade out.</summary>
    public const float FadeIn = 0.35f, Hold = 1.8f, FadeOut = 0.7f;

    [Tooltip("The title's logo (MenuSetup's TitleLogo; StorySetup assigns it).")]
    [SerializeField] private Texture2D logo;
    [Tooltip("Yuji Mai (the menus' brush font; StorySetup assigns it).")]
    [SerializeField] private Font brushFont;

    /// <summary>The notice is on screen (tests).</summary>
    public bool Showing => _group != null && _group.alpha > 0f;

    private CanvasGroup _group;
    private float _shownAt = float.NegativeInfinity;

    private void Awake() => Build();

    private void OnEnable() => Checkpoint.Activated += OnActivated;

    private void OnDisable() => Checkpoint.Activated -= OnActivated;

    private void OnActivated(Checkpoint checkpoint) => _shownAt = Time.unscaledTime;

    private void Update()
    {
        float t = Time.unscaledTime - _shownAt;
        float alpha = t < 0f ? 0f : t < FadeIn ? t / FadeIn : t < FadeIn + Hold ? 1f : 1f - (t - FadeIn - Hold) / FadeOut;
        _group.alpha = Mathf.Clamp01(alpha);
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Aviso", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        var r = (RectTransform)panel.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
        r.anchoredPosition = new Vector2(-48f, 40f);
        r.sizeDelta = new Vector2(420f, 200f);
        _group = panel.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = _group.blocksRaycasts = false;

        if (logo != null)
        {
            var mark = new GameObject("Logotipo", typeof(RectTransform));
            mark.transform.SetParent(panel.transform, false);
            var m = (RectTransform)mark.transform;
            m.anchorMin = m.anchorMax = new Vector2(0.5f, 1f);
            m.pivot = new Vector2(0.5f, 1f);
            m.sizeDelta = new Vector2(320f, 320f * logo.height / logo.width);
            var img = mark.AddComponent<RawImage>();
            img.texture = logo;
            img.raycastTarget = false;
        }

        var label = new GameObject("Texto", typeof(RectTransform));
        label.transform.SetParent(panel.transform, false);
        var l = (RectTransform)label.transform;
        l.anchorMin = new Vector2(0f, 0f);
        l.anchorMax = new Vector2(1f, 0f);
        l.pivot = new Vector2(0.5f, 0f);
        l.sizeDelta = new Vector2(0f, 50f);
        var text = label.AddComponent<Text>();
        text.font = brushFont != null ? brushFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 36;
        text.text = "Punto de control";
        text.color = MenuPalette.White;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        var shadow = label.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }
}
