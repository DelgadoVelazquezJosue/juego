using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// What the player sees of their own health (GDD §16: no health bar, Uncharted style; decision P41), on
/// the Main Camera:
///  - Critical health: blood creeps in from the edges of the screen (a full-screen overlay whose texture is
///    clear in the centre) and a "danger" Volume darkens and desaturates the edges (red vignette). Both
///    grow as health drops under <see cref="criticalBelow"/>, pulse like a heartbeat that quickens near
///    death, and fade out slowly as health comes back (HealthRegen) or after a respawn.
///  - A hit taken: a camera shake proportional to the damage (CameraFollow.AddShake; weaker when the guard
///    held). A heavy hit (<see cref="heavyHit"/> or more) also flashes for an instant (an "impact" Volume:
///    chromatic aberration and a darker red edge) and spikes the blood.
///  - A blow dealt by the player that lands: a small shake, larger for a heavy one, a counter or the kanabo
///    (GDD §15, "ataques de gran impacto"), and a short one for a parry (P44); the values live in CombatFeel.
/// Everything follows the player's real HealthSystem (OnHealthChanged, OnDamageReceived) and CombatEvents.
/// No allocations per frame: it only writes a colour, a scale and two Volume weights.
/// </summary>
[RequireComponent(typeof(CameraFollow))]
public class DamageFeedback : MonoBehaviour
{
    [Header("Critical health")]
    [Tooltip("Health fraction where the effect starts.")]
    [SerializeField, Range(0f, 1f)] private float criticalBelow = 0.4f;
    [Tooltip("Health fraction where the effect is full.")]
    [SerializeField, Range(0f, 1f)] private float fullAt = 0.1f;
    [Tooltip("Seconds to reach a higher intensity (getting hurt).")]
    [SerializeField, Min(0.01f)] private float fadeIn = 0.25f;
    [Tooltip("Seconds to fade from full to nothing (recovering).")]
    [SerializeField, Min(0.01f)] private float fadeOut = 1.6f;
    [Tooltip("Heartbeat (Hz) when the effect starts and near death.")]
    [SerializeField] private Vector2 pulseRate = new Vector2(0.9f, 1.6f);
    [Tooltip("How much the heartbeat moves the effect (fraction of it).")]
    [SerializeField, Range(0f, 0.5f)] private float pulseDepth = 0.2f;

    [Header("Overlay and volumes")]
    [Tooltip("Full-screen blood overlay (its texture keeps the centre clear).")]
    [SerializeField] private RawImage bloodOverlay;
    [SerializeField, Range(0f, 1f)] private float overlayMaxAlpha = 0.85f;
    [Tooltip("Global Volume of the critical state (red vignette, less colour). Its weight is the intensity.")]
    [SerializeField] private Volume dangerVolume;
    [Tooltip("Global Volume of a heavy hit's flash.")]
    [SerializeField] private Volume impactVolume;

    [Header("Hits")]
    [Tooltip("Shake (trauma) per point of damage taken: 10 → 0.22, 25 → 0.55.")]
    [SerializeField] private float shakePerDamage = 0.022f;
    [SerializeField] private float minShake = 0.12f, maxShake = 0.7f;
    [Tooltip("Shake of a hit the guard held, relative to the same hit taken.")]
    [SerializeField, Range(0f, 1f)] private float guardedShake = 0.4f;
    [Tooltip("Damage from which a hit flashes.")]
    [SerializeField] private int heavyHit = 20;
    [Tooltip("Seconds the flash of a heavy hit lasts.")]
    [SerializeField, Min(0.05f)] private float flashDuration = 0.35f;
    [Tooltip("Combat's impact settings (P44): hit stops, the shakes of the blows the player deals and parries, the flinch. Published as CombatFeel.Active.")]
    [SerializeField] private CombatFeel combatFeel;

    private CameraFollow _camera;
    private HealthSystem _health;
    private Transform _player;
    private float _intensity, _flash, _beatTime;

    /// <summary>Critical-health intensity (0–1), smoothed, before the heartbeat.</summary>
    public float Intensity => _intensity;
    /// <summary>The overlay's alpha now.</summary>
    public float OverlayAlpha => bloodOverlay != null ? bloodOverlay.color.a : 0f;
    /// <summary>Weight of the danger volume now.</summary>
    public float DangerWeight => dangerVolume != null ? dangerVolume.weight : 0f;
    /// <summary>Weight of the impact flash now.</summary>
    public float FlashWeight => impactVolume != null ? impactVolume.weight : 0f;
    /// <summary>The intensity the health asks for now (0–1).</summary>
    public float TargetIntensity => Target();

    private void Awake()
    {
        _camera = GetComponent<CameraFollow>();
        Apply(0f, 0f);
    }

    private void OnEnable()
    {
        if (combatFeel != null) CombatFeel.Active = combatFeel;
        Player.OnPlayerSpawned += Bind;
        CombatEvents.Hit += OnCombatHit;
    }

    private void OnDisable()
    {
        if (combatFeel != null && CombatFeel.Active == combatFeel) CombatFeel.Active = null; // back to the defaults
        Player.OnPlayerSpawned -= Bind;
        CombatEvents.Hit -= OnCombatHit;
        Bind(null);
    }

    private void Start()
    {
        if (_health == null && Player.Instance != null) Bind(Player.Instance);
    }

    private void Bind(Player player)
    {
        if (_health != null) _health.OnDamageReceived -= OnDamaged;
        _health = player != null ? player.GetComponent<HealthSystem>() : null;
        _player = player != null ? player.transform : null;
        if (_health != null) _health.OnDamageReceived += OnDamaged;
    }

    private float Target()
    {
        if (_health == null) return 0f;
        if (_health.IsDead) return 1f;
        float t = Mathf.InverseLerp(criticalBelow, fullAt, _health.Fraction);
        return t * t * (3f - 2f * t); // eases in: a scratch barely shows, the last hits do
    }

    private void Update()
    {
        float target = Target();
        float rate = target > _intensity ? 1f / fadeIn : 1f / fadeOut;
        _intensity = Mathf.MoveTowards(_intensity, target, rate * Time.deltaTime);
        _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime / flashDuration);

        // The heartbeat: a short swell each beat, quicker the closer to death
        _beatTime += Time.deltaTime * Mathf.Lerp(pulseRate.x, pulseRate.y, _intensity);
        float phase = _beatTime - Mathf.Floor(_beatTime);
        float beat = Mathf.Pow(Mathf.Sin(phase * Mathf.PI), 6f);
        Apply(_intensity * (1f - pulseDepth + pulseDepth * beat), beat);
    }

    private void Apply(float strength, float beat)
    {
        float flash = _flash * _flash; // fast in, eased out
        if (bloodOverlay != null)
        {
            Color c = bloodOverlay.color;
            c.a = Mathf.Clamp01(overlayMaxAlpha * strength + 0.35f * flash);
            bloodOverlay.color = c;
            bloodOverlay.enabled = c.a > 0.001f;
            // The edges breathe in with the beat (a few % of the screen); untouched while nothing shows
            float scale = 1.04f - 0.04f * beat * _intensity;
            Transform t = bloodOverlay.rectTransform;
            if (Mathf.Abs(t.localScale.x - scale) > 0.0001f) t.localScale = new Vector3(scale, scale, 1f);
        }
        if (dangerVolume != null) dangerVolume.weight = Mathf.Clamp01(strength);
        if (impactVolume != null) impactVolume.weight = flash;
    }

    private void OnDamaged(int amount, Vector3 source)
    {
        if (amount <= 0) return;
        bool guarded = _health.LastHitGuarded;
        // A guarded hit reports the reduced damage and shakes less still
        float shake = Mathf.Clamp(amount * shakePerDamage, minShake, maxShake) * (guarded ? guardedShake : 1f);
        _camera.AddShake(shake * CombatFeel.Active.shakeScale);
        if (!guarded && amount >= heavyHit) _flash = 1f;
    }

    /// <summary>
    /// The player's own blows (P44): one that lands shakes the camera a little (a light blow), more a heavy one or a
    /// counter, more still with the kanabo's weight; a parry gives its clash a short jolt. All of it through
    /// CombatFeel (its shakeScale turns them down or off).
    /// </summary>
    private void OnCombatHit(HitInfo hit)
    {
        if (_player == null) return;
        CombatFeel feel = CombatFeel.Active;
        if (hit.Result == HitResult.Parried && hit.Target != null && hit.Target.transform == _player)
        {
            _camera.AddShake(feel.parryShake * feel.shakeScale);
            return;
        }
        if (hit.Attacker != _player || hit.Result != HitResult.Taken) return;
        float shake = (hit.Heavy ? feel.dealtHeavyShake : feel.dealtLightShake) + (hit.Kind == StrikeKind.Club ? feel.clubExtraShake : 0f);
        _camera.AddShake(shake * feel.shakeScale);
    }
}
