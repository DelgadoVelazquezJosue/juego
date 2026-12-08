using UnityEngine;

/// <summary>
/// The enemy's animation (P40), driven by its AI like PlayerAnimator by the player's FSM (D10): the
/// locomotion blend follows the real velocity under the body (the "animation follows the agent" coupling of
/// AI Navigation: the agent moves the body, the animator shows it; beyond its fastest clip the blend plays
/// faster instead of sliding), and every action (attack, guard, dodge, hit reaction, death) is a
/// cross-fade to its Animator state, whose progress the states read. While <see cref="RootMotion"/> is on
/// (an attack that steps or charges), the clip's own travel moves the body along the NavMesh
/// (EnemyRootMotion forwards OnAnimatorMove); otherwise the root motion is dropped. A hit pauses the
/// Animator for an instant (hit stop), like the player's.
/// Since P44: a recovery (getting up out of a slide) plays to its end before the locomotion takes over (its
/// exit-time transition), so a state asking for the locomotion meanwhile does not cut it; and the arms hold the
/// enemy's guard (EnemyData.stance: the stance layer, masked to the arms) while it waits in a fight, never during
/// an action. No allocations.
/// </summary>
public class EnemyAnimator : MonoBehaviour
{
    public const string LocomotionName = "Locomotion", BlockName = "Block", DodgeName = "Dodge",
                        KnockbackName = "Knockback", DeathName = "Death",
                        DrawName = "Draw", ShootName = "Shoot",
                        DrawDaggerName = "Desenvainar", SheatheDaggerName = "Envainar",
                        // P44: a parried blow's stagger, getting up after a knockdown, a death falling forward (a blow
                        // from behind), a swordsman's slide and its recovery
                        StaggerName = "Aturdido", GetUpName = "Levantarse", DeathForwardName = "MuerteAdelante",
                        DodgeSlideName = "Deslizamiento", DodgeSlideOutName = "DeslizamientoSalida",
                        MeditateName = "Meditar", CelebrateName = "Festejar";

    /// <summary>
    /// The kneeling pose a boss waits in (2026-11-28, Axel: the leader "esperando meditando mi llegada"): the state Meditar
    /// (Quaternius "Fixing_Kneeling" at speed 0) held at this normalized time, where both hands rest on the thighs.
    /// </summary>
    public const float MeditateTime = 0.04f;
    /// <summary>The stance layer (P44) and its states, one per EnemyStance.</summary>
    public const int StanceLayer = 1;
    public const string StanceLayerName = "Postura";
    public static readonly string[] StanceNames = { "Postura_Ninguna", "Postura_Espada", "Postura_Katana", "Postura_Kanabo" };

    public static readonly int MoveX = Animator.StringToHash("MoveX"), MoveZ = Animator.StringToHash("MoveZ"),
                               DodgeX = Animator.StringToHash("DodgeX"), DodgeY = Animator.StringToHash("DodgeY"),
                               LocomotionRate = Animator.StringToHash("LocomotionRate");
    public static readonly int Locomotion = Animator.StringToHash(LocomotionName), Block = Animator.StringToHash(BlockName),
                               Dodge = Animator.StringToHash(DodgeName), Knockback = Animator.StringToHash(KnockbackName),
                               Death = Animator.StringToHash(DeathName), Draw = Animator.StringToHash(DrawName),
                               Shoot = Animator.StringToHash(ShootName),
                               DrawDagger = Animator.StringToHash(DrawDaggerName), SheatheDagger = Animator.StringToHash(SheatheDaggerName),
                               Stagger = Animator.StringToHash(StaggerName), GetUp = Animator.StringToHash(GetUpName),
                               DeathForward = Animator.StringToHash(DeathForwardName),
                               DodgeSlide = Animator.StringToHash(DodgeSlideName), DodgeSlideOut = Animator.StringToHash(DodgeSlideOutName),
                               Meditate = Animator.StringToHash(MeditateName), Celebrate = Animator.StringToHash(CelebrateName);

    [SerializeField] private Animator animator;
    [Tooltip("Seconds the locomotion parameters take to follow the velocity.")]
    [SerializeField] private float damping = 0.08f;
    [Tooltip("Ground speed (m/s) of the fastest locomotion clip (EnemySetup measures it): faster, the blend plays faster.")]
    [SerializeField] private float fastestClipSpeed = 4f;
    [Tooltip("Seconds the guard of the stance layer takes to come in or go (P44).")]
    [SerializeField] private float stanceBlendTime = 0.2f;

    private int _current;
    private float _hitStopUntil;
    private float _recoverUntil = -1f;
    private float _stanceWeight, _stanceTarget;
    private bool _hasStance;

    public Animator Animator => animator;

    /// <summary>The clip's root motion moves the body (an attack that steps or charges).</summary>
    public bool RootMotion { get; set; }

    /// <summary>Weight of the stance layer now (tests).</summary>
    public float StanceWeight => _stanceWeight;

    private Enemy _enemy;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        _enemy = GetComponent<Enemy>();
        // The root motion is handled by script (EnemyRootMotion on the model): the agent moves the body
        if (animator != null) animator.applyRootMotion = true;
    }

    private void Start()
    {
        // The enemy's guard on its stance layer (none: the layer stays off)
        EnemyStance stance = _enemy != null && _enemy.Data != null ? _enemy.Data.stance : EnemyStance.None;
        _hasStance = animator != null && animator.layerCount > StanceLayer && stance != EnemyStance.None;
        if (_hasStance) animator.Play(StanceNames[(int)stance], StanceLayer, 0f);
        if (animator != null && animator.layerCount > StanceLayer) animator.SetLayerWeight(StanceLayer, 0f);
    }

    /// <summary>Called by EnemyRootMotion with the frame's root motion.</summary>
    public void OnRootMotion(Vector3 delta)
    {
        if (RootMotion && _enemy != null) _enemy.StepToward(delta);
    }

    /// <summary>Locomotion from the body's velocity (world), in the character's frame.</summary>
    public void Move(Vector3 velocity)
    {
        if (animator == null) return;
        // A bigger body takes longer strides: the blend reads the speed at the clips' scale
        float scale = Mathf.Max(0.01f, transform.lossyScale.y * (animator.transform.localScale.y));
        Vector3 local = transform.InverseTransformDirection(velocity) / scale;
        animator.SetFloat(MoveX, local.x, damping, Time.deltaTime);
        animator.SetFloat(MoveZ, local.z, damping, Time.deltaTime);
        animator.SetFloat(LocomotionRate, Mathf.Max(1f, local.magnitude / fastestClipSpeed));
    }

    /// <summary>
    /// Back to the locomotion (the guard of its stance comes in while it fights). A recovery still playing
    /// (getting up out of a slide) ends first: its own transition takes it to the locomotion.
    /// </summary>
    public void PlayLocomotion(float fade = 0.2f)
    {
        if (Time.time >= _recoverUntil) Play(Locomotion, fade);
        _stanceTarget = _hasStance && _enemy != null && _enemy.IsEngaged ? 1f : 0f;
    }

    /// <summary>Cross-fades to a state (from its start), at <paramref name="speed"/>.</summary>
    public void Play(int state, float fade, float speed = 1f)
    {
        if (animator == null) return;
        _current = state;
        _recoverUntil = -1f;
        _stanceTarget = 0f; // an action owns the arms
        // A reaction started by the blow itself keeps the blow's freeze (the hit stop), then plays at its speed
        if (Time.time < _hitStopUntil) { _speedBeforeStop = speed; animator.speed = 0f; }
        else animator.speed = speed;
        animator.CrossFadeInFixedTime(state, fade, 0, 0f);
    }

    public void Play(string state, float fade, float speed = 1f) => Play(Animator.StringToHash(state), fade, speed);

    /// <summary>
    /// (2026-11-29, Axel: in the capital the old clan "celebra alcoholizado su victoria") sits drinking (the state Festejar,
    /// Quaternius "Sitting_Idle") or, standing, keeps the idle and sways on its feet (<see cref="SetSway"/>).
    /// </summary>
    public void PlayCelebration(bool sitting, float fade)
    {
        if (animator == null) return;
        _stanceTarget = 0f;
        if (!sitting) { PlayLocomotion(fade); return; }
        _current = Celebrate;
        _recoverUntil = -1f;
        animator.speed = 1f;
        animator.CrossFade(Celebrate, fade, 0, Random.value);
    }

    /// <summary>A drunk's sway (0 = none, 1 = full): the spine and the head roll and lean, slow and uneven.</summary>
    public void SetSway(float amount) => _sway = Mathf.Clamp01(amount);

    private float _sway, _swaySeed = -1f;

    private void LateUpdate()
    {
        if (_sway <= 0f || animator == null || !animator.isHuman) return;
        if (_swaySeed < 0f) _swaySeed = Random.value * 10f;
        float t = Time.time + _swaySeed;
        Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine), head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (spine != null)
            spine.localRotation *= Quaternion.Euler(Mathf.Sin(t * 0.9f) * 6f * _sway + 4f * _sway, 0f, Mathf.Sin(t * 1.3f) * 9f * _sway);
        if (head != null)
            head.localRotation *= Quaternion.Euler(Mathf.Sin(t * 0.7f + 1f) * 10f * _sway + 8f * _sway, Mathf.Sin(t * 0.5f) * 12f * _sway, Mathf.Sin(t * 1.1f) * 8f * _sway);
    }

    /// <summary>Kneels in meditation (the held pose of the state Meditar), cross-fading into it.</summary>
    public void PlayMeditation(float fade)
    {
        if (animator == null) return;
        _current = Meditate;
        _recoverUntil = -1f;
        _stanceTarget = 0f;
        animator.speed = 1f;
        animator.CrossFade(Meditate, fade, 0, MeditateTime);
    }

    /// <summary>
    /// A recovery (<paramref name="state"/>, with its exit-time transition to the locomotion in the controller):
    /// asking for the locomotion during its <paramref name="seconds"/> does not cut it.
    /// </summary>
    public void PlayRecovery(int state, float fade, float seconds)
    {
        Play(state, fade);
        _recoverUntil = Time.time + seconds;
    }

    /// <summary>
    /// Cross-fades to a state that plays its clip backward (state speed −1: the archer putting its dagger
    /// away), from the clip's end: <paramref name="seconds"/> is the clip's length.
    /// </summary>
    public void PlayFromEnd(int state, float fade, float seconds)
    {
        if (animator == null) return;
        _current = state;
        _recoverUntil = -1f;
        _stanceTarget = 0f;
        animator.speed = 1f;
        animator.CrossFadeInFixedTime(state, fade, 0, Mathf.Max(0f, seconds - 0.01f));
    }

    /// <summary>Playback speed of the current action (1 = the clip's).</summary>
    public void SetSpeed(float speed)
    {
        if (animator == null) return;
        // During a hit stop the new speed is the one it resumes at (before P58 it was lost: a wind-up slowed or held
        // then went on at the old speed)
        if (Time.time >= _hitStopUntil) animator.speed = speed;
        else _speedBeforeStop = speed;
    }

    /// <summary>Normalized time of <paramref name="state"/> if it is playing (or the target of the cross-fade), else −1.</summary>
    public float Progress(int state)
    {
        if (animator == null) return -1f;
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        if (animator.IsInTransition(0) && next.shortNameHash == state) return next.normalizedTime;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        return info.shortNameHash == state ? info.normalizedTime : -1f;
    }

    /// <summary>
    /// <paramref name="state"/> plays on its own: the cross-fade into it is over. A hit stop freezes the cross-fade, so a
    /// fixed time after Play does not tell it (the hit reaction's step, which jumped up to 1.4 m in a frame).
    /// </summary>
    public bool Settled(int state) =>
        animator != null && !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == state;

    /// <summary>Progress of the state last played.</summary>
    public float CurrentProgress => Progress(_current);

    /// <summary>The state last played (tests).</summary>
    public int Current => _current;

    /// <summary>The dodge's direction in the character's frame (x right, y forward).</summary>
    public void SetDodge(Vector2 local)
    {
        if (animator == null) return;
        animator.SetFloat(DodgeX, local.x);
        animator.SetFloat(DodgeY, local.y);
    }

    /// <summary>Freezes the animation for <paramref name="seconds"/> (the impact of a blow).</summary>
    public void HitStop(float seconds)
    {
        if (animator == null || seconds <= 0f) return;
        _hitStopUntil = Time.time + seconds;
        _speedBeforeStop = animator.speed > 0f ? animator.speed : _speedBeforeStop;
        animator.speed = 0f;
    }

    private float _speedBeforeStop = 1f;

    private void Update()
    {
        if (animator == null) return;
        if (animator.speed == 0f && _hitStopUntil > 0f && Time.time >= _hitStopUntil)
        {
            animator.speed = _speedBeforeStop;
            _hitStopUntil = 0f;
        }
        // A recovery that played out went on to the locomotion through its own transition
        if (_recoverUntil > 0f && Time.time >= _recoverUntil)
        {
            _current = Locomotion;
            _recoverUntil = -1f;
        }
        if (_hasStance)
        {
            // The guard follows the fight: it comes in while the enemy waits engaged, and an action takes the
            // arms at once (hidden in its cross-fade)
            if (_current == Locomotion && Time.time >= _recoverUntil)
                _stanceTarget = _enemy != null && _enemy.IsEngaged ? 1f : 0f;
            _stanceWeight = _stanceTarget <= 0f && _current != Locomotion ? 0f
                          : Mathf.MoveTowards(_stanceWeight, _stanceTarget, Time.deltaTime / Mathf.Max(0.01f, stanceBlendTime));
            animator.SetLayerWeight(StanceLayer, _stanceWeight);
        }
    }
}
