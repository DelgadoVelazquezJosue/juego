using UnityEngine;

/// <summary>What kind of blow made the body recoil (decision P47): it sets how much.</summary>
public enum HitKind { Light, Heavy, Interrupt, Guarded, Parried }

/// <summary>
/// The body's own recoil when it is struck (decision P44, a chain since P47), for the player and every enemy: on top
/// of the reaction step (or of whatever the body was doing, when the blow does not interrupt it: a heavy warrior hit
/// by a light blow, a guard that held) the body gives way in the direction the blow pushes it — back for a blow from
/// the front, forward for one from behind, to a side for one from a side — as far as the damage says, and springs
/// back. Since P47 it is a chain of damped springs: the hips and the torso take the blow at once, the head and the
/// arms a moment later (the arm on the blow's side most), and a blow that cuts the body's own attack short throws it
/// further than the same blow standing. Each spring leans two axes (forward/back and to the sides), written on the
/// final pose of the frame; every bone has its limit (no impossible twist), the hips' lean is taken back off the
/// thighs (the legs keep their contact), and the character never loses its footing or its place to it.
/// The strength scales with CombatFeel.flinchScale. No allocations.
/// </summary>
[DefaultExecutionOrder(100)] // after the animation, the IK, the rig and PlayerAnimator's posture
public class HitReaction : MonoBehaviour
{
    [Tooltip("Animator of the visual model. Found in children if left empty.")]
    [SerializeField] private Animator animator;
    [Tooltip("Degrees of the torso's recoil per point of damage.")]
    [SerializeField] private float degreesPerDamage = 0.8f;
    [Tooltip("Largest torso recoil (°) of one blow.")]
    [SerializeField] private float maxDegrees = 24f;
    [Tooltip("Recoil of a blow that cuts the body's own attack short, relative to the same blow at rest.")]
    [SerializeField] private float interruptScale = 1.35f;
    [Tooltip("Recoil of a blow a guard held, relative to the same blow taken.")]
    [SerializeField, Range(0f, 1f)] private float guardedScale = 0.35f;
    [Tooltip("Recoil (°) of a parried blow: the arms take it, the body barely moves.")]
    [SerializeField] private float parryDegrees = 4f;
    [Tooltip("Natural frequency (Hz) of the springs: how fast the body comes back.")]
    [SerializeField] private float frequency = 2.6f;
    [Tooltip("Damping ratio of the springs (1 = no overshoot).")]
    [SerializeField, Range(0.1f, 1.5f)] private float damping = 0.55f;

    /// <summary>
    /// Velocity kick (× angle × ω) whose first swing reaches the asked angle: a spring kicked from rest peaks at
    /// e^(−ζ·atan(√(1−ζ²)/ζ)/√(1−ζ²)) · v0/ω, 0.52 of it at the damping ratio 0.55.
    /// </summary>
    private const float FirstSwing = 1.9f;

    // Each group's share of the torso's recoil, and how late it takes the blow (s): the chain
    private const float PelvisScale = 0.3f, HeadScale = 1.2f, ArmScale = 1.8f;
    private const float HeadDelay = 0.05f, ArmDelay = 0.06f;
    // How each group spreads over its bones
    private const float SpineShare = 0.45f, ChestShare = 0.55f, NeckShare = 0.4f, HeadShare = 0.6f;
    /// <summary>The arm on the far side of the blow swings this much of the near one.</summary>
    private const float FarArmShare = 0.5f;

    /// <summary>Largest lean (°) each bone takes, whatever the blow.</summary>
    public const float MaxPelvis = 6f, MaxSpine = 12f, MaxChest = 14f, MaxNeck = 12f, MaxHead = 18f, MaxArm = 25f;

    private struct Spring
    {
        public Vector2 Angle, Velocity, Pending;
        public float PendingAt;
    }

    private HealthSystem _health;
    private PlayerMovement _player;
    private Enemy _enemy;
    private bool _wasAttacking;
    private Transform _hips, _thighL, _thighR, _spine, _chest, _neck, _head, _armL, _armR;
    private Spring _pelvis, _torso, _headSpring, _arms;
    private float _armSide; // +1: the blow came from the right (the right arm swings most), −1 the left, 0 front/back

    /// <summary>Current torso recoil (°): forward lean and lean to the right (tests).</summary>
    public Vector2 Angle => _torso.Angle;

    /// <summary>Largest torso recoil (°) since <see cref="ResetPeak"/> (tests).</summary>
    public float Peak { get; private set; }

    /// <summary>Largest lean (°) since ResetPeak of the torso's most bent bone, of the head's, of an arm and of the hips (tests).</summary>
    public float PeakTorso { get; private set; }
    public float PeakHead { get; private set; }
    public float PeakArm { get; private set; }
    public float PeakPelvis { get; private set; }

    /// <summary>When (Time.time) the torso and the head reached their largest lean since ResetPeak (tests).</summary>
    public float TorsoPeakTime { get; private set; }
    public float HeadPeakTime { get; private set; }

    /// <summary>The largest lean of any bone since ResetPeak, as a share of its limit (tests: never above 1).</summary>
    public float WorstLimitShare { get; private set; }

    /// <summary>Blows that made the body recoil (tests).</summary>
    public int Flinches { get; private set; }

    public void ResetPeak()
    {
        Peak = PeakTorso = PeakHead = PeakArm = PeakPelvis = WorstLimitShare = 0f;
        TorsoPeakTime = HeadPeakTime = 0f;
    }

    private void Awake()
    {
        _health = GetComponent<HealthSystem>();
        _player = GetComponent<PlayerMovement>();
        _enemy = GetComponent<Enemy>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            _thighL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _thighR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            _chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            _neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }
    }

    private void OnEnable()
    {
        if (_health == null) return;
        _health.OnDamageReceived += OnDamaged;
        _health.OnParried += OnParried;
        _pelvis = _torso = _headSpring = _arms = default;
    }

    private void OnDisable()
    {
        if (_health == null) return;
        _health.OnDamageReceived -= OnDamaged;
        _health.OnParried -= OnParried;
    }

    private void OnDamaged(int amount, Vector3 source)
    {
        if (amount <= 0) return;
        HitKind kind = _health.LastHitGuarded ? HitKind.Guarded
                     : _wasAttacking ? HitKind.Interrupt
                     : amount >= PlayerHurtState.HeavyHitDamage ? HitKind.Heavy
                     : HitKind.Light;
        Push(source, Mathf.Min(maxDegrees, amount * degreesPerDamage), kind);
    }

    private void OnParried(Vector3 source) => Push(source, parryDegrees, HitKind.Parried);

    /// <summary>A blow from <paramref name="source"/> pushes the torso away from it by about <paramref name="degrees"/>.</summary>
    public void Push(Vector3 source, float degrees) => Push(source, degrees, HitKind.Light);

    /// <summary>
    /// A blow of <paramref name="kind"/> from <paramref name="source"/> pushes the torso away from it by about
    /// <paramref name="degrees"/> (× the kind's scale), the hips less and at once, the head and the arms more and a moment later.
    /// </summary>
    public void Push(Vector3 source, float degrees, HitKind kind)
    {
        Vector3 away = transform.position - source;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
        Vector3 local = transform.InverseTransformDirection(away.normalized);
        float scale = kind == HitKind.Interrupt ? interruptScale : kind == HitKind.Guarded ? guardedScale : 1f;
        float scaled = degrees * scale * CombatFeel.Active.flinchScale;
        if (scaled <= 0f) return;
        // A kick to each spring's velocity: its first swing reaches about the asked angle
        float omega = 2f * Mathf.PI * frequency;
        Vector2 kick = new Vector2(local.z, local.x) * (scaled * omega * FirstSwing);
        _torso.Velocity += kick;
        _pelvis.Velocity += kick * PelvisScale;
        Delay(ref _headSpring, kick * HeadScale, HeadDelay);
        Delay(ref _arms, kick * ArmScale, ArmDelay);
        _armSide = Mathf.Abs(local.x) > 0.5f ? -Mathf.Sign(local.x) : 0f; // pushed to the left: the blow came from the right
        Flinches++;
    }

    private static void Delay(ref Spring spring, Vector2 kick, float delay)
    {
        spring.Pending += kick;
        spring.PendingAt = Time.time + delay;
    }

    private void LateUpdate()
    {
        _wasAttacking = (_player != null && _player.StateMachine != null && _player.StateMachine.CurrentState is PlayerAttackState) ||
                        (_enemy != null && _enemy.StateMachine != null && _enemy.StateMachine.CurrentState == _enemy.AttackState);
        float dt = Time.deltaTime;
        if (dt <= 0f || _spine == null) return;
        Step(ref _pelvis, dt);
        Step(ref _torso, dt);
        Step(ref _headSpring, dt);
        Step(ref _arms, dt);
        if (Resting(_pelvis) && Resting(_torso) && Resting(_headSpring) && Resting(_arms)) return;

        float now = Time.time;
        Peak = Mathf.Max(Peak, _torso.Angle.magnitude);

        // The hips lean, and the thighs take it back: the legs keep their world pose (and their contact)
        float pelvis = Lean(_hips, _pelvis.Angle, 1f, MaxPelvis);
        if (_hips != null)
        {
            Quaternion back = Quaternion.Inverse(LeanRotation(_pelvis.Angle, 1f, MaxPelvis));
            if (_thighL != null) _thighL.rotation = back * _thighL.rotation;
            if (_thighR != null) _thighR.rotation = back * _thighR.rotation;
        }
        float torso = Mathf.Max(Lean(_spine, _torso.Angle, SpineShare, MaxSpine), Lean(_chest, _torso.Angle, ChestShare, MaxChest));
        float head = Mathf.Max(Lean(_neck, _headSpring.Angle, NeckShare, MaxNeck), Lean(_head, _headSpring.Angle, HeadShare, MaxHead));
        float nearArm = _armSide == 0f ? 0.75f : 1f, farArm = _armSide == 0f ? 0.75f : FarArmShare;
        float arm = Mathf.Max(Lean(_armR, _arms.Angle, _armSide < 0f ? farArm : nearArm, MaxArm),
                              Lean(_armL, _arms.Angle, _armSide > 0f ? farArm : nearArm, MaxArm));

        PeakPelvis = Mathf.Max(PeakPelvis, pelvis);
        PeakArm = Mathf.Max(PeakArm, arm);
        if (torso > PeakTorso) { PeakTorso = torso; TorsoPeakTime = now; }
        if (head > PeakHead) { PeakHead = head; HeadPeakTime = now; }
    }

    private static bool Resting(Spring s) =>
        s.Angle.sqrMagnitude < 0.0001f && s.Velocity.sqrMagnitude < 0.0001f && s.Pending.sqrMagnitude < 0.0001f;

    /// <summary>Semi-implicit Euler of a damped spring toward zero, in small steps (stable at any frame rate).</summary>
    private void Step(ref Spring s, float dt)
    {
        if (s.Pending.sqrMagnitude > 0f && Time.time >= s.PendingAt)
        {
            s.Velocity += s.Pending;
            s.Pending = Vector2.zero;
        }
        float omega = 2f * Mathf.PI * frequency;
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8);
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector2 accel = -omega * omega * s.Angle - 2f * damping * omega * s.Velocity;
            s.Velocity += accel * h;
            s.Angle += s.Velocity * h;
        }
    }

    /// <summary>The lean of <paramref name="angle"/> × <paramref name="share"/>, never past <paramref name="limit"/> (°).</summary>
    private Quaternion LeanRotation(Vector2 angle, float share, float limit)
    {
        Vector2 lean = Vector2.ClampMagnitude(angle * share, limit);
        return Quaternion.AngleAxis(lean.x, transform.right) * Quaternion.AngleAxis(-lean.y, transform.forward);
    }

    /// <summary>Leans <paramref name="bone"/> and returns how far (°), recording it against its limit.</summary>
    private float Lean(Transform bone, Vector2 angle, float share, float limit)
    {
        if (bone == null) return 0f;
        float degrees = Mathf.Min((angle * share).magnitude, limit);
        bone.rotation = LeanRotation(angle, share, limit) * bone.rotation;
        WorstLimitShare = Mathf.Max(WorstLimitShare, degrees / limit);
        return degrees;
    }
}
