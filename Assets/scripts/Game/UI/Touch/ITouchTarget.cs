using UnityEngine;

/// <summary>
/// A piece of the touch controls that takes a finger (TouchControls hands each new touch to the first one that wants
/// it and keeps sending that finger to it until it lifts).
/// </summary>
public interface ITouchTarget
{
    /// <summary>Takes a finger that just touched <paramref name="screenPosition"/>, if it lands on this piece.</summary>
    bool TryCapture(Vector2 screenPosition);

    /// <summary>The captured finger moved (or stayed) at <paramref name="screenPosition"/>.</summary>
    void Drag(Vector2 screenPosition);

    /// <summary>The captured finger lifted, or the controls hid.</summary>
    void Release();
}
