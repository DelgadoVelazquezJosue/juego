using UnityEngine;

/// <summary>What an impact effect shows: a blow on the body, a blow on a guard, or a parry.</summary>
public enum ImpactKind { Body, Guard, Parry }

/// <summary>
/// The particles of the blows (decision P45, debt T28): listens to CombatEvents.Hit, like CombatAudio, and plays
/// one effect per blow that reached a target, at the point of contact and facing the attacker: red blood for a blow
/// that landed (Taken; P50, more drops from a blade), golden sparks for one a guard stopped (Guarded) and a white flash with sparks for
/// a parry (Parried). A dodged or ignored blow shows nothing, and an attack reports each target once, so a blow
/// never shows twice. The effects come from a pool built on Awake: no instantiation or allocation per blow.
/// Lives on the GameManager prefab, next to CombatAudio; FeedbackSetup builds its prefabs.
/// </summary>
public class ImpactEffects : MonoBehaviour
{
    [SerializeField] private ParticleSystem body;
    [SerializeField] private ParticleSystem guard;
    [SerializeField] private ParticleSystem parry;
    [Tooltip("Instances of each effect: blows closer together than an effect lasts reuse the oldest.")]
    [SerializeField, Range(1, 12)] private int poolSize = 6;
    [Tooltip("Scale of the effect of a heavy blow.")]
    [SerializeField] private float heavyScale = 1.4f;
    [Tooltip("Extra drops of blood when a blade lands (P50: blades bleed more than the club). Up to 12: the body's effect holds 28 (ImpactEffectsSetup: twice its 14) and its burst reaches 16, so more would be cut off.")]
    [SerializeField, Range(0, 12)] private int bladeExtraParticles = 10;

    /// <summary>An effect started (tests).</summary>
    public static event System.Action<ImpactKind, Vector3> Played;

    /// <summary>The effect started last (tests: its particles).</summary>
    public static ParticleSystem LastPlayed { get; private set; }

    private ParticleSystem[][] _pools;
    private int[] _next;

    private void Awake()
    {
        _pools = new[] { Build(body), Build(guard), Build(parry) };
        _next = new int[3];
    }

    private ParticleSystem[] Build(ParticleSystem prefab)
    {
        if (prefab == null) return new ParticleSystem[0];
        var pool = new ParticleSystem[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            pool[i] = Instantiate(prefab, transform);
            pool[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        return pool;
    }

    private void OnEnable() => CombatEvents.Hit += OnHit;
    private void OnDisable() => CombatEvents.Hit -= OnHit;

    private void OnHit(HitInfo h)
    {
        if (h.Target == null) return; // an arrow into the world
        ImpactKind kind;
        switch (h.Result)
        {
            case HitResult.Taken:   kind = ImpactKind.Body; break;
            case HitResult.Guarded: kind = ImpactKind.Guard; break;
            case HitResult.Parried: kind = ImpactKind.Parry; break;
            default: return;
        }
        ParticleSystem[] pool = _pools[(int)kind];
        if (pool.Length == 0) return;

        int i = _next[(int)kind];
        _next[(int)kind] = (i + 1) % pool.Length;
        ParticleSystem fx = pool[i];
        Transform t = fx.transform;
        // Toward the attacker: the spatter and the sparks fly back from the struck surface
        Vector3 toAttacker = h.Attacker != null ? h.Attacker.position - h.Point : -Vector3.forward;
        toAttacker.y = 0f;
        t.SetPositionAndRotation(h.Point, toAttacker.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toAttacker) : Quaternion.identity);
        t.localScale = Vector3.one * (h.Heavy ? heavyScale : 1f);
        fx.Clear(true);
        fx.Play(true);
        if (kind == ImpactKind.Body && h.Kind == StrikeKind.Blade) fx.Emit(bladeExtraParticles);
        LastPlayed = fx;
        Played?.Invoke(kind, h.Point);
    }
}
