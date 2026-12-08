using UnityEngine;

/// <summary>
/// Rain over the player (2026-11-17, GDD §22: the ambience lists rain; level 3's capital at night has it): the rain's
/// particle emitter, a box above the camera, follows the camera across the level (its drops simulate in world space,
/// so the rain does not slide with it), so a few thousand drops cover a level of any size. Its looping rain sound, if
/// any, is a 2D AudioSource on the same object. No allocations per frame.
/// </summary>
public class RainFollow : MonoBehaviour
{
    [Tooltip("Height (m) of the emitter above the camera.")]
    public float Height = 12f;

    [Tooltip("How far ahead of the camera (m, along its flat forward) the emitter is centred, so the view is covered.")]
    public float Ahead = 6f;

    private Transform _camera;

    private void LateUpdate()
    {
        if (_camera == null)
        {
            Camera main = Camera.main;
            if (main == null) return;
            _camera = main.transform;
        }
        Vector3 forward = _camera.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 1e-4f) forward.Normalize();
        transform.position = _camera.position + forward * Ahead + Vector3.up * Height;
    }
}
