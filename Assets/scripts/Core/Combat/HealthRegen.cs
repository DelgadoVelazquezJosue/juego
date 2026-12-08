using UnityEngine;

/// <summary>
/// The player's health regeneration (GDD §5.11, §16: health comes back on its own after a few seconds
/// without damage, Uncharted style). The GDD gives no numbers: <see cref="delay"/> and <see cref="rate"/>
/// are editable (decision P41: 5 s and 10 HP/s, so 20 → 100 takes 8 s once the fight pauses). It heals in
/// whole points through HealthSystem.Heal, so OnHealthChanged reports it and the feedback (the blood on the
/// screen, the breathing) fades with it. Never revives: a dead body stays dead until its respawn.
/// No allocations; a timer, not a coroutine.
/// </summary>
[RequireComponent(typeof(HealthSystem))]
public class HealthRegen : MonoBehaviour
{
    [Tooltip("Seconds without damage before health starts coming back.")]
    [SerializeField, Min(0f)] private float delay = 5f;
    [Tooltip("Health points per second while regenerating.")]
    [SerializeField, Min(0f)] private float rate = 10f;

    private HealthSystem _health;
    private float _accumulated;

    /// <summary>Health is coming back now.</summary>
    public bool Regenerating { get; private set; }

    public float Delay => delay;
    public float Rate => rate;

    private void Awake() => _health = GetComponent<HealthSystem>();

    private void Update()
    {
        Regenerating = !_health.IsDead && _health.CurrentHealth < _health.MaxHealth &&
                       Time.time - _health.LastDamageTime >= delay;
        if (!Regenerating) { _accumulated = 0f; return; }
        _accumulated += rate * Time.deltaTime;
        int points = (int)_accumulated;
        if (points <= 0) return;
        _accumulated -= points;
        _health.Heal(points);
    }
}
