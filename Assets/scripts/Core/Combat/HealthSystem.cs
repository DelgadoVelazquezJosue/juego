using UnityEngine;

/// <summary>
/// Generic health management component. Implements IDamageable.
/// Reusable across Player, Enemies, and interactive objects.
///
/// Best practices applied:
///  - Zero GC: events use System.Action, no delegates allocated per call.
///  - Iframes enforced here, not in the state machine.
///  - Health is always clamped between 0 and MaxHealth (GDD §5.11).
/// </summary>
public class HealthSystem : MonoBehaviour, IDamageable
{
    // ─── Inspector Configuration ─────────────────────────────────────────────────
    [Header("Configuration")]
    [SerializeField] private int maxHealth = 100;

    [Header("Invincibility Frames")]
    [Tooltip("Seconds of invincibility after receiving damage. Player: ~0.5s (GDD §5.11). Enemies must stay below the 0.25s light-attack cadence or combo hits are ignored.")]
    [SerializeField] private float iFramesDuration = 0.5f;

    // ─── Events ───────────────────────────────────────────────────────────────────
    /// <summary>Fires when health changes. Args: currentHealth, maxHealth.</summary>
    public event System.Action<int, int> OnHealthChanged;

    /// <summary>Fires when health reaches zero.</summary>
    public event System.Action OnDeath;

    /// <summary>Fires when damage is received. Args: amount, source position.</summary>
    public event System.Action<int, Vector3> OnDamageReceived;

    /// <summary>Fires when a melee blow is parried (IParry, P44): no damage. Arg: source position.</summary>
    public event System.Action<Vector3> OnParried;

    // ─── IDamageable ─────────────────────────────────────────────────────────────
    public int  CurrentHealth { get; private set; }
    public bool IsDead        => CurrentHealth <= 0;

    // ─── Runtime State ────────────────────────────────────────────────────────────
    private float _lastDamageTime = -999f;   // the i-frames gate (ActivateIFrames moves it too)
    private float _lastHitTime = -999f;      // the last hit really taken
    private IDamageModifier _damageModifier;
    private IParry _parry;

    // ─── Lifecycle ───────────────────────────────────────────────────────────────

    private void Awake()
    {
        CurrentHealth   = maxHealth;
        _damageModifier = GetComponent<IDamageModifier>();
        _parry          = GetComponent<IParry>();
    }

    // ─── Public API ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Overrides the max health and resets current health.
    /// Call this in Awake of the owning entity (e.g., Enemy.cs) BEFORE Start() runs.
    /// </summary>
    public void InitializeHealth(int max)
    {
        maxHealth     = max;
        CurrentHealth = max;
    }

    /// <summary>
    /// Applies damage with iframes check. Clamps health to [0, MaxHealth].
    /// An IDamageModifier on the same GameObject (e.g. the player's block) can reduce it first: the hit
    /// is then Guarded.
    /// </summary>
    public HitResult TakeDamage(int amount, Vector3 source) => TakeDamage(amount, source, false);

    /// <summary>
    /// TakeDamage for a blow a timed guard can deflect (<paramref name="parryable"/>: a melee blade or club,
    /// not an arrow nor a charge; P44). An IParry on the same GameObject (the player's guard just raised) is
    /// asked first: a parried blow deals nothing, fires OnParried and is reported as Parried.
    /// </summary>
    public HitResult TakeDamage(int amount, Vector3 source, bool parryable) => TakeDamage(amount, source, parryable, StrikeKind.Punch);

    /// <summary>
    /// TakeDamage naming what strikes (P50): <see cref="LastHitKind"/> holds it for the OnDamageReceived listeners
    /// (the enemy's reaction depends on the weapon).
    /// </summary>
    public HitResult TakeDamage(int amount, Vector3 source, bool parryable, StrikeKind kind)
    {
        if (IsDead) return HitResult.Ignored;
        if (IsInIFrames()) return HitResult.Ignored;
        if (parryable && _parry != null && _parry.TryParry(source))
        {
            LastHitGuarded = true;
            OnParried?.Invoke(source);
            return HitResult.Parried;
        }

        int incoming = amount;
        if (_damageModifier != null)
            amount = _damageModifier.ModifyIncomingDamage(amount, source);
        LastHitGuarded = amount < incoming;

        LastHitKind     = kind;
        _lastDamageTime = Time.time;
        _lastHitTime    = Time.time;
        CurrentHealth   = Mathf.Clamp(CurrentHealth - amount, Mathf.Clamp(Floor, 0, maxHealth), maxHealth);

        OnDamageReceived?.Invoke(amount, source);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (IsDead)
            OnDeath?.Invoke();
        return LastHitGuarded ? HitResult.Guarded : HitResult.Taken;
    }

    /// <summary>
    /// Lowest health damage can leave (P51: 1 while a story sequence plays, so the player cannot die in it; 0
    /// normally). InstantKill ignores it: a fall out of the world still kills.
    /// </summary>
    public int Floor { get; set; }

    /// <summary>What struck the last hit taken (read it from OnDamageReceived; P50). Untyped blows are Punch.</summary>
    public StrikeKind LastHitKind { get; private set; }

    /// <summary>The last hit taken was reduced by a guard (read it from OnDamageReceived).</summary>
    public bool LastHitGuarded { get; private set; }

    /// <summary>Time.time of the last hit taken (−999 if none since the last revive; i-frames do not move it).</summary>
    public float LastDamageTime => _lastHitTime;

    /// <summary>Current health over max health (0–1).</summary>
    public float Fraction => maxHealth > 0 ? (float)CurrentHealth / maxHealth : 0f;

    /// <summary>Restores health, clamped to MaxHealth.</summary>
    public void Heal(int amount)
    {
        if (IsDead) return;
        CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0, maxHealth);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    /// <summary>Sets the health outright (a story moment: he starts the level hurt), between 1 and MaxHealth, without a hit.</summary>
    public void SetHealth(int value)
    {
        if (IsDead) return;
        CurrentHealth = Mathf.Clamp(value, 1, maxHealth);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    /// <summary>Back to full health after a death (a respawn): no invulnerability left over.</summary>
    public void Revive()
    {
        CurrentHealth   = maxHealth;
        _lastDamageTime = -999f;
        _lastHitTime    = -999f;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    /// <summary>Kills the entity immediately regardless of current health.</summary>
    public void InstantKill()
    {
        if (IsDead) return;
        CurrentHealth = 0;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        OnDeath?.Invoke();
    }

    public int MaxHealth => maxHealth;

    /// <summary>
    /// Grants temporary invincibility for <paramref name="duration"/> seconds.
    /// Call from DodgeState, ability triggers, or cutscene handlers.
    /// Zero GC: no Coroutine — reuses the existing Time.time iframes gate.
    /// </summary>
    public void ActivateIFrames(float duration)
    {
        // Push _lastDamageTime forward so the iframes gate stays active for 'duration' seconds.
        // Max() keeps longer iframes that are already running (e.g. from a hit just taken).
        _lastDamageTime = Mathf.Max(_lastDamageTime, Time.time - iFramesDuration + duration);
    }

    // ─── Private Helpers ─────────────────────────────────────────────────────────

    private bool IsInIFrames()
    {
        return Time.time - _lastDamageTime < iFramesDuration;
    }
}
