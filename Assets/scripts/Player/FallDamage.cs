using UnityEngine;

/// <summary>
/// Falling from a height (GDD §5.11 and §5.12, decision P52): a landing after a drop of 6 m or more hurts, from 20 HP at
/// 6 m to 80 HP just under 10 m, and a drop of 10 m or more kills at once (the GDD's only instant death besides the
/// fall limits, KillZone). The drop is the one PlayerMovement measures from the highest point of the flight to the
/// landing (LastDropHeight), so a jump that ends lower counts from its peak; the damage is applied on the next Update
/// (the Fall state still changes state after reporting the landing). Player adds it on waking.
/// </summary>
[RequireComponent(typeof(PlayerMovement), typeof(HealthSystem))]
public class FallDamage : MonoBehaviour
{
    public const float DamageHeight = 6f, LethalHeight = 10f;
    public const int MinDamage = 20, MaxDamage = 80;

    private PlayerMovement _movement;
    private HealthSystem _health;

    /// <summary>The damage of a landing after <paramref name="drop"/> metres: 0, 20 to 80, or int.MaxValue (death).</summary>
    public static int DamageFor(float drop)
    {
        if (drop < DamageHeight) return 0;
        if (drop >= LethalHeight) return int.MaxValue;
        return Mathf.RoundToInt(Mathf.Lerp(MinDamage, MaxDamage, (drop - DamageHeight) / (LethalHeight - DamageHeight)));
    }

    private void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _health = GetComponent<HealthSystem>();
    }

    private void OnEnable() => _movement.Landed += OnLanded;
    private void OnDisable() => _movement.Landed -= OnLanded;

    private int _pending;

    /// <summary>
    /// The landing is reported from inside the Fall state, which then changes to the landing state: applied at once, a
    /// death would be overwritten by that change (dead but standing). The damage waits for the next Update.
    /// </summary>
    private void OnLanded()
    {
        if (_health.IsDead || GamePause.CinematicLock) return;
        _pending = DamageFor(_movement.LastDropHeight);
    }

    private void Update()
    {
        if (_pending == 0) return;
        int damage = _pending;
        _pending = 0;
        if (_health.IsDead) return;
        if (damage == int.MaxValue) _health.InstantKill();
        else _health.TakeDamage(damage, transform.position + Vector3.down);
    }
}
