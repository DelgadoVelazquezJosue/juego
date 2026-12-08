using UnityEngine;

/// <summary>
/// Sways its transform in the wind (2026-11-21, Axel's rice fields brief: "bambú moviéndose con el viento"): a slow lean
/// about its base, two sines of different period so the canes of a grove do not move together. Scenery: no physics.
/// CamposLevelBuilder adds it to each bamboo cane with its own phase.
/// </summary>
public class WindSway : MonoBehaviour
{
    [Tooltip("Largest lean (degrees).")]
    [SerializeField] private float amplitude = 2.5f;
    [Tooltip("Sway speed (radians per second).")]
    [SerializeField] private float speed = 0.9f;
    [SerializeField] private float phase;

    private Quaternion _rest;

    public void Setup(float lean, float rate, float offset)
    {
        amplitude = lean;
        speed = rate;
        phase = offset;
    }

    private void Awake() => _rest = transform.localRotation;

    private void Update()
    {
        float t = Time.time * speed + phase;
        float x = Mathf.Sin(t) * amplitude, z = Mathf.Sin(t * 0.63f + 1.7f) * amplitude * 0.6f;
        transform.localRotation = _rest * Quaternion.Euler(x, 0f, z);
    }
}
