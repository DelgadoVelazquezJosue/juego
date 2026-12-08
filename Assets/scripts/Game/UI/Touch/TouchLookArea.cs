using UnityEngine;

/// <summary>
/// The camera drag: a finger that touches the right part of the screen, off the buttons, turns the camera as it moves
/// (TouchInput.AddLook, read by CameraFollow). The movement is scaled to a 1080 px high screen, so a swipe turns the
/// same on every phone.
/// </summary>
public sealed class TouchLookArea : ITouchTarget
{
    /// <summary>Where the drag starts: right of this fraction of the screen's width.</summary>
    public const float LeftEdge = 0.42f;

    private Vector2 _last;
    private bool _held;

    public bool Held => _held;

    public bool TryCapture(Vector2 screenPosition)
    {
        if (screenPosition.x < Screen.width * LeftEdge) return false;
        _held = true;
        _last = screenPosition;
        return true;
    }

    public void Drag(Vector2 screenPosition)
    {
        if (!_held) return;
        Vector2 delta = screenPosition - _last;
        _last = screenPosition;
        if (delta.sqrMagnitude > 0f) TouchInput.AddLook(delta * (1080f / Mathf.Max(1, Screen.height)));
    }

    public void Release() => _held = false;
}
