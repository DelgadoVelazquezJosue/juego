using UnityEngine;

/// <summary>
/// The flicker of a fire's light (Axel, 2026-11-20: a more realistic fire): its intensity follows two layers of Perlin
/// noise around the intensity it was built with, and it wanders a few centimetres, so the shadows and the glow on the
/// walls breathe with the flames. Each light has its own seed, so no two fires beat together. FireEffects adds it to
/// every fire's and torch's light.
/// </summary>
[RequireComponent(typeof(Light))]
public class FireFlicker : MonoBehaviour
{
    [Tooltip("Share of the intensity the flicker takes away or adds (0 to 1).")]
    [SerializeField, Range(0f, 1f)] private float amount = 0.3f;
    [Tooltip("How fast it flickers.")]
    [SerializeField] private float speed = 6f;
    [Tooltip("How far it wanders (m).")]
    [SerializeField] private float wander = 0.08f;

    private Light _light;
    private float _base, _seed;
    private Vector3 _home;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _base = _light.intensity;
        _home = transform.localPosition;
        _seed = (transform.position.x * 13.7f + transform.position.z * 7.3f) % 100f;
    }

    private void Update()
    {
        float t = Time.time * speed;
        float n = Mathf.PerlinNoise(t, _seed) * 0.65f + Mathf.PerlinNoise(t * 2.9f, _seed + 31f) * 0.35f;
        _light.intensity = _base * (1f - amount + 2f * amount * n);
        transform.localPosition = _home + new Vector3(Mathf.PerlinNoise(t * 0.5f, _seed + 7f) - 0.5f,
                                                      Mathf.PerlinNoise(t * 0.5f, _seed + 17f) - 0.5f,
                                                      Mathf.PerlinNoise(t * 0.5f, _seed + 27f) - 0.5f) * (2f * wander);
    }
}
