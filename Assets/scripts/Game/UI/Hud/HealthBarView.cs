using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The player's health at the upper left (2026-12-01, Axel: "pon la barra verde tradicional pero dale un aspecto oriental",
/// in place of the dragon of 2026-11-30): a green bar in the channel of a lacquered plaque with the clan's emblem and the kanji of life at its left
/// (HudArt), filled from the left with the health left. A pale trail behind the fill drains after a short delay, so the
/// size of each hit reads. Green, red under <see cref="YellowFraction"/>. "current / max" sits at the channel's right.
/// It only draws: <see cref="PlayerHud"/> binds it to a HealthSystem.
/// </summary>
public sealed class HealthBarView
{
    /// <summary>Green from just under full down to here, yellow down to YellowFraction, red under it.</summary>
    public const float GreenFraction = 0.6f, YellowFraction = 0.3f;
    private const float TrailDelay = 0.45f, TrailSpeed = 0.6f;
    private const float Width = 420f;

    /// <summary>The bar's height on screen (the weapon's icon goes under it).</summary>
    public const float Height = Width * HudArt.BarHeight / HudArt.BarWidth;

    public static readonly Color Gold = new Color(0.93f, 0.74f, 0.27f);
    public static readonly Color Green = new Color(0.36f, 0.68f, 0.28f);
    public static readonly Color Yellow = new Color(0.96f, 0.84f, 0.22f);
    public static readonly Color Red = new Color(0.78f, 0.12f, 0.1f);
    private static readonly Color Trail = new Color(0.97f, 0.93f, 0.8f, 0.75f);

    private readonly Image _fill, _trail;
    private readonly Text _value;
    private HealthSystem _health;
    private float _trailHoldUntil;

    public HealthBarView(Transform parent, Font font)
    {
        RectTransform root = HudWidgets.Rect("Vida", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(Width, Height));
        HudWidgets.Panel(root, Color.white).sprite = HudArt.BarFrame;
        // the clan's emblem in gold at the bar's left (2026-12-01, in place of the tsuba)
        if (HudArt.Emblem != null)
        {
            RectTransform emblem = HudWidgets.Fill("Emblema", root);
            Vector2 c = HudArt.EmblemCenter, r = Vector2.one * HudArt.EmblemRadius;
            emblem.anchorMin = new Vector2((c.x - r.x) / HudArt.BarWidth, (c.y - r.y) / HudArt.BarHeight);
            emblem.anchorMax = new Vector2((c.x + r.x) / HudArt.BarWidth, (c.y + r.y) / HudArt.BarHeight);
            emblem.offsetMin = emblem.offsetMax = Vector2.zero;
            Image image = HudWidgets.Panel(emblem, Gold);
            image.sprite = HudArt.Emblem;
            image.preserveAspect = true;
        }
        // the kanji 命 (inochi, life) in gold between the emblem and the bar (Axel, 2026-12-01)
        RectTransform kanji = HudWidgets.Fill("Kanji", root);
        Rect k = HudArt.LifeKanji;
        kanji.anchorMin = new Vector2(k.xMin / HudArt.BarWidth, k.yMin / HudArt.BarHeight);
        kanji.anchorMax = new Vector2(k.xMax / HudArt.BarWidth, k.yMax / HudArt.BarHeight);
        kanji.offsetMin = kanji.offsetMax = Vector2.zero;
        Text life = HudWidgets.Label(kanji, font, 30, TextAnchor.MiddleCenter, Gold);
        life.text = "\u547D";
        life.resizeTextForBestFit = true;
        life.resizeTextMinSize = 12;
        life.resizeTextMaxSize = 40;
        _trail = Body(Channel("Rastro", root), Trail);
        _fill = Body(Channel("Relleno", root), Green);
        RectTransform value = Channel("Valor", root);
        value.offsetMax = new Vector2(-8f, 0f);
        _value = HudWidgets.Label(value, font, 15, TextAnchor.MiddleRight, MenuPalette.White);
    }

    /// <summary>The body's current fill (tests).</summary>
    public float Shown => _fill.fillAmount;

    /// <summary>The body's colour now (tests).</summary>
    public Color ShownColor => _fill.color;

    /// <summary>The colour of the body with <paramref name="fraction"/> of the health left.</summary>
    public static Color ColorFor(float fraction) =>
        fraction >= YellowFraction ? Green : Red;

    public void Bind(HealthSystem health)
    {
        if (_health != null) _health.OnHealthChanged -= OnHealthChanged;
        _health = health;
        if (_health == null) return;
        _health.OnHealthChanged += OnHealthChanged;
        Snap();
    }

    /// <summary>Fill and trail at the current health with no animation (bind, respawn).</summary>
    public void Snap()
    {
        float f = _health != null ? _health.Fraction : 0f;
        _fill.fillAmount = _trail.fillAmount = f;
        Refresh(f);
    }

    /// <summary>Drains the trail toward the fill (real time: a hit stop does not freeze it).</summary>
    public void Tick(float unscaledDeltaTime)
    {
        if (_trail.fillAmount <= _fill.fillAmount)
        {
            _trail.fillAmount = _fill.fillAmount;   // healing: the trail never lags under the fill
            return;
        }
        if (Time.unscaledTime < _trailHoldUntil) return;
        _trail.fillAmount = Mathf.MoveTowards(_trail.fillAmount, _fill.fillAmount, TrailSpeed * unscaledDeltaTime);
    }

    private void OnHealthChanged(int current, int max)
    {
        float f = max > 0 ? (float)current / max : 0f;
        if (f < _fill.fillAmount) _trailHoldUntil = Time.unscaledTime + TrailDelay;
        _fill.fillAmount = f;
        Refresh(f);
    }

    private void Refresh(float fraction)
    {
        _fill.color = ColorFor(fraction);
        _value.text = _health != null ? $"{_health.CurrentHealth} / {_health.MaxHealth}" : "";
    }

    /// <summary>A rect over the plaque's channel.</summary>
    private static RectTransform Channel(string name, RectTransform root)
    {
        RectTransform r = HudWidgets.Fill(name, root);
        Rect c = HudArt.BarChannel;
        r.anchorMin = new Vector2(c.xMin / HudArt.BarWidth, c.yMin / HudArt.BarHeight);
        r.anchorMax = new Vector2(c.xMax / HudArt.BarWidth, c.yMax / HudArt.BarHeight);
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    /// <summary>The health, filled from the left.</summary>
    private static Image Body(RectTransform rect, Color color)
    {
        Image image = HudWidgets.Panel(rect, color);
        image.sprite = HudArt.BarFill;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.fillAmount = 1f;
        return image;
    }
}
