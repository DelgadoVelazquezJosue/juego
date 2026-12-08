using UnityEngine;

/// <summary>What strikes: decides the sound of the swing and of the impact.</summary>
public enum StrikeKind { Punch, Kick, Blade, Club, Charge, Arrow }

/// <summary>An attack's moment (its wind-up, or the limb or weapon starting its strike).</summary>
public struct StrikeInfo
{
    public Transform Attacker;
    public StrikeKind Kind;
    /// <summary>A heavy blow (the kick, the heavy warrior's swings, a boss's heavy attack).</summary>
    public bool Heavy;
    /// <summary>Where it sounds (the striking limb, the weapon, the bow).</summary>
    public Vector3 Position;
}

/// <summary>A blow that reached a target (or, with no Target, an arrow that hit the world).</summary>
public struct HitInfo
{
    public Transform Attacker;
    /// <summary>What was struck (its HealthSystem), or null: the world.</summary>
    public HealthSystem Target;
    public StrikeKind Kind;
    public bool Heavy;
    public Vector3 Point;
    /// <summary>Damage the attack carried (before a guard).</summary>
    public int Damage;
    public HitResult Result;
    /// <summary>Struck at head height (the top 20 % of the target's body).</summary>
    public bool Head;
}

/// <summary>
/// The combat's feedback channel (D7, decision P41): the attacks report their wind-up, the start of their
/// strike (synchronized with the clip's measured strike phase, as an animation event would be) and every
/// blow that reaches a target with what became of it (HealthSystem.TakeDamage). Audio and camera listen
/// here without the attacks knowing them. A swing always sounds; an impact only for a blow that landed
/// (Taken) and a block for one that a guard stopped (Guarded): a punch at the air or into a dodge has no
/// impact. Static C# events with struct arguments: no allocations.
/// </summary>
public static class CombatEvents
{
    public static event System.Action<StrikeInfo> WindUp;
    public static event System.Action<StrikeInfo> Swung;
    public static event System.Action<HitInfo> Hit;

    public static void RaiseWindUp(Transform attacker, StrikeKind kind, bool heavy, Vector3 position) =>
        WindUp?.Invoke(new StrikeInfo { Attacker = attacker, Kind = kind, Heavy = heavy, Position = position });

    public static void RaiseSwung(Transform attacker, StrikeKind kind, bool heavy, Vector3 position) =>
        Swung?.Invoke(new StrikeInfo { Attacker = attacker, Kind = kind, Heavy = heavy, Position = position });

    /// <summary>A blow reached <paramref name="target"/> (a HealthSystem, or a world surface if null).</summary>
    public static void RaiseHit(Transform attacker, IDamageable target, StrikeKind kind, bool heavy, Vector3 point, int damage, HitResult result)
    {
        if (Hit == null) return;
        var health = target as HealthSystem;
        bool head = false;
        if (health != null)
        {
            // Head height: the top fifth of the body (its root is at the feet, or at the centre for the player)
            Collider c = health.GetComponent<Collider>();
            if (c != null)
            {
                Bounds b = c.bounds;
                head = point.y > b.max.y - b.size.y * 0.2f;
            }
        }
        Hit.Invoke(new HitInfo
        {
            Attacker = attacker, Target = health, Kind = kind, Heavy = heavy,
            Point = point, Damage = damage, Result = result, Head = head
        });
    }
}
