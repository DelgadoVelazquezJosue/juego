/// <summary>
/// Contract for any entity that can receive damage.
/// Implemented by Player, Enemy, and any damageable object.
/// Decouples the damage source (Hitbox) from the damage receiver — Dependency Inversion.
/// </summary>
public interface IDamageable
{
    /// <summary>Current hit points.</summary>
    int CurrentHealth { get; }

    /// <summary>Whether the entity has no remaining hit points.</summary>
    bool IsDead { get; }

    /// <summary>
    /// Applies damage to the entity. Implementations must enforce the
    /// min/max health clamp and iframes logic internally.
    /// </summary>
    /// <param name="amount">Damage points to subtract (always positive).</param>
    /// <param name="source">World position of the damage source (used for knockback direction).</param>
    /// <returns>What became of the blow: ignored (dead, invulnerable), taken, or taken through a guard.</returns>
    HitResult TakeDamage(int amount, UnityEngine.Vector3 source);

    /// <summary>
    /// Like TakeDamage, for a melee blow that a timed guard can parry (<paramref name="parryable"/>; decision
    /// P44): an IParry on the target may deflect it, and then nothing is taken.
    /// </summary>
    HitResult TakeDamage(int amount, UnityEngine.Vector3 source, bool parryable);

    /// <summary>
    /// Like TakeDamage, naming what strikes (<paramref name="kind"/>; decision P50): the target's reaction can depend
    /// on it (a club pushes farther than a blade). The overloads without it strike as <see cref="StrikeKind.Punch"/>.
    /// </summary>
    HitResult TakeDamage(int amount, UnityEngine.Vector3 source, bool parryable, StrikeKind kind);
}

/// <summary>
/// What became of a blow (the feedback needs it: an impact sounds only when the blow really landed, and a
/// guarded one sounds as a block).
/// </summary>
public enum HitResult
{
    /// <summary>Nothing happened: the target was dead or invulnerable (i-frames, a dodge).</summary>
    Ignored,
    /// <summary>The damage was taken.</summary>
    Taken,
    /// <summary>A guard held and reduced the damage (IDamageModifier).</summary>
    Guarded,
    /// <summary>A guard raised just in time deflected the blow (IParry, P44): no damage, the attacker staggers.</summary>
    Parried
}
