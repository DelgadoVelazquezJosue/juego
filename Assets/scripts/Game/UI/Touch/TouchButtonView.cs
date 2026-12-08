using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A round on-screen button: an ink disc with a paper ring and its name. A finger that lands inside its circle (a
/// little larger than drawn, for thumbs) presses it until it lifts, wherever it slides. What a press and a release do
/// is given by the caller; <see cref="Lit"/> paints it gold (held, or a toggle that is on).
/// </summary>
public sealed class TouchButtonView : ITouchTarget
{
    private const float HitScale = 1.15f;

    private static readonly Color Ink = new Color(0.07f, 0.06f, 0.05f, 0.5f);
    private static readonly Color Paper = new Color(0.94f, 0.91f, 0.83f, 0.85f);
    private static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f, 0.95f);

    private readonly RectTransform _rect;
    private readonly float _radius;
    private readonly Image _disc, _ring;
    private readonly Text _label;
    private readonly System.Action _onPress, _onRelease;
    private readonly System.Func<bool> _isOn;
    private bool _held;

    public RectTransform Rect => _rect;

    /// <summary>A finger is on it.</summary>
    public bool Held => _held;

    /// <param name="anchor">The screen corner the position is measured from (0–1).</param>
    /// <param name="center">The button's center from that corner, in canvas units (1080 px high).</param>
    /// <param name="isOn">Optional: lit while it returns true (a toggle).</param>
    public TouchButtonView(Transform parent, string name, Vector2 anchor, Vector2 center, float radius, Font font,
                           System.Action onPress, System.Action onRelease = null, System.Func<bool> isOn = null)
    {
        _radius = radius;
        _onPress = onPress;
        _onRelease = onRelease;
        _isOn = isOn;
        _rect = HudWidgets.Rect(name, parent, anchor, new Vector2(0.5f, 0.5f), center, Vector2.one * radius * 2f);
        _disc = HudWidgets.Panel(_rect, Ink);
        _disc.sprite = TouchSprites.Disc;
        RectTransform ring = HudWidgets.Fill("Anillo", _rect);
        _ring = HudWidgets.Panel(ring, Paper);
        _ring.sprite = TouchSprites.Ring;
        _label = HudWidgets.Label(HudWidgets.Fill("Nombre", _rect), font, Mathf.RoundToInt(Mathf.Clamp(radius * 0.32f, 16f, 28f)), TextAnchor.MiddleCenter, Paper);
        _label.text = name;
        _label.fontStyle = FontStyle.Bold;
    }

    public bool TryCapture(Vector2 screenPosition)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screenPosition, null, out Vector2 local)) return false;
        if (local.magnitude > _radius * HitScale) return false;
        _held = true;
        _onPress?.Invoke();
        return true;
    }

    public void Drag(Vector2 screenPosition) { }

    public void Release()
    {
        if (!_held) return;
        _held = false;
        _onRelease?.Invoke();
    }

    /// <summary>Held, or its toggle is on.</summary>
    public bool Lit => _held || (_isOn != null && _isOn());

    /// <summary>Paints it for <see cref="Lit"/> (once a frame).</summary>
    public void Refresh()
    {
        bool lit = Lit;
        _ring.color = lit ? Gold : Paper;
        _label.color = lit ? Gold : Paper;
        _rect.localScale = Vector3.one * (_held ? 0.94f : 1f);
    }
}
