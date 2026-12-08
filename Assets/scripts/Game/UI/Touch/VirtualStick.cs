using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The movement stick on the left of the screen. It floats: a finger that touches anywhere in its zone (the left part
/// of the screen, under the HUD) becomes its center, and the knob follows the finger up to <see cref="Radius"/>. The
/// value is the knob's offset over the radius, zero inside a small dead zone. Released, it goes back to its home.
/// </summary>
public sealed class VirtualStick : ITouchTarget
{
    public const float Radius = 130f, DeadZone = 0.12f;

    /// <summary>The zone that takes a finger, as fractions of the screen (left, bottom, right, top).</summary>
    public static readonly Rect Zone = new Rect(0f, 0f, 0.42f, 0.72f);

    private static readonly Color Ink = new Color(0.07f, 0.06f, 0.05f, 0.35f);
    private static readonly Color Paper = new Color(0.94f, 0.91f, 0.83f, 0.6f);
    private static readonly Color Knob = new Color(0.94f, 0.91f, 0.83f, 0.75f);

    private readonly RectTransform _area, _base, _knob;
    private readonly Vector2 _home;
    private readonly System.Action<Vector2> _onMove;
    private readonly System.Action _onRelease;
    private Vector2 _center;   // in the area's local units
    private bool _held;

    public bool Held => _held;

    /// <param name="area">The rect the stick lives in (the safe area); positions are local to it.</param>
    /// <param name="home">Where the base rests, from the area's lower left corner, in canvas units.</param>
    /// <param name="onMove">Receives the value each time it changes (zero on release).</param>
    /// <param name="onRelease">Called when the finger lifts (not when it only crosses the dead zone).</param>
    public VirtualStick(RectTransform area, Vector2 home, System.Action<Vector2> onMove, System.Action onRelease = null)
    {
        _area = area;
        _home = home;
        _onMove = onMove;
        _onRelease = onRelease;
        _base = HudWidgets.Rect("Stick", area, Vector2.zero, new Vector2(0.5f, 0.5f), home, Vector2.one * Radius * 2f);
        HudWidgets.Panel(_base, Ink).sprite = TouchSprites.Disc;
        Image ring = HudWidgets.Panel(HudWidgets.Fill("Anillo", _base), Paper);
        ring.sprite = TouchSprites.Ring;
        _knob = HudWidgets.Rect("Pomo", _base, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Radius * 0.9f);
        HudWidgets.Panel(_knob, Knob).sprite = TouchSprites.Disc;
    }

    public bool TryCapture(Vector2 screenPosition)
    {
        float u = screenPosition.x / Screen.width, v = screenPosition.y / Screen.height;
        if (!Zone.Contains(new Vector2(u, v))) return false;
        if (!ToArea(screenPosition, out Vector2 local)) return false;
        _held = true;
        // The base under the finger, kept whole on screen
        _center = new Vector2(Mathf.Max(local.x, Radius), Mathf.Max(local.y, Radius));
        _base.anchoredPosition = _center;
        Drag(screenPosition);
        return true;
    }

    public void Drag(Vector2 screenPosition)
    {
        if (!_held || !ToArea(screenPosition, out Vector2 local)) return;
        Vector2 offset = Vector2.ClampMagnitude(local - _center, Radius);
        _knob.anchoredPosition = offset;
        Vector2 value = offset / Radius;
        _onMove?.Invoke(value.magnitude < DeadZone ? Vector2.zero : value);
    }

    public void Release()
    {
        _held = false;
        _base.anchoredPosition = _home;
        _knob.anchoredPosition = Vector2.zero;
        _onMove?.Invoke(Vector2.zero);
        _onRelease?.Invoke();
    }

    /// <summary>A screen point in the area's units, measured from its lower left corner.</summary>
    private bool ToArea(Vector2 screenPosition, out Vector2 local)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screenPosition, null, out local)) return false;
        local -= _area.rect.min;
        return true;
    }
}
