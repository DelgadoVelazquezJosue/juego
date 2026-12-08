using UnityEngine;

/// <summary>
/// The sounds of one character's body and voice (GDD §23, decision P41), for the player and the enemies.
/// Every sound follows something that really happened, never the mere start of an animation:
///  - Steps: when a foot really plants on the pose shown (its ankle comes down to its rest height after
///    lifting, the equivalent of a footstep animation event that works for motion matching and for every
///    clip), only on the ground and moving.
///  - Voice: pain when the HealthSystem takes a hit (a heavier cry for 20 or more, a grunt for a guarded
///    one), death on OnDeath, the effort of a heavy swing and, for the enemies, a shout in some wind-ups
///    (CombatEvents of this character). One voice line at a time per character.
///  - Body fall: after death, when the hips stop dropping (the body reached the ground).
///  - Player: landings by their severity (PlayerMovement.Landed), the jump's push-off, the slide's scrape
///    while it lasts, the hands on the obstacle at the measured contact of the vault (catalog), the mantle
///    and the ledge, the dodge, and labored breathing while badly hurt (it fades as health comes back).
/// No allocations per frame.
/// </summary>
public class CharacterAudio : MonoBehaviour
{
    [SerializeField] private CharacterSounds sounds;

    [Header("Steps")]
    [Tooltip("Slowest horizontal speed (m/s) whose steps sound.")]
    [SerializeField] private float stepMinSpeed = 0.35f;
    [Tooltip("Height (m) over its rest height that counts as a lifted foot.")]
    [SerializeField] private float liftHeight = 0.06f;
    [Tooltip("Height (m) over its rest height that counts as a planted foot.")]
    [SerializeField] private float plantHeight = 0.025f;
    [Tooltip("Shortest time (s) between two steps of the same foot.")]
    [SerializeField] private float stepMinInterval = 0.2f;

    [Header("Voice")]
    [Tooltip("Shortest time (s) between two pain cries.")]
    [SerializeField] private float hurtCooldown = 0.45f;

    [Header("Breathing (player)")]
    [Tooltip("Health fraction under which the breathing is heard.")]
    [SerializeField, Range(0f, 1f)] private float breathingBelow = 0.3f;

    public CharacterSounds Sounds => sounds;

    private HealthSystem _health;
    private PlayerMovement _player;
    private Enemy _enemy;
    private Animator _animator;
    private Transform _footL, _footR, _hips, _hand;

    private struct Foot { public float Rest; public bool Lifted; public float LastStep; }
    private Foot _left, _right;

    private int _voice, _slide, _breath;
    private float _lastHurt = -10f, _diedAt = -1f, _lowestHips, _hipsMoved;
    private bool _fallPlayed;
    private PlayerState _state;
    private float _lastParkourMark = -1f;

    /// <summary>Steps played (tests).</summary>
    public int StepCount { get; private set; }

    private void Awake()
    {
        _health = GetComponent<HealthSystem>();
        _player = GetComponent<PlayerMovement>();
        _enemy = GetComponent<Enemy>();
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null && _animator.isHuman)
        {
            _footL = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _footR = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
        _left.Rest = _right.Rest = float.MaxValue;
    }

    private void OnEnable()
    {
        if (_health != null)
        {
            _health.OnDamageReceived += OnDamaged;
            _health.OnDeath += OnDeath;
            _health.OnHealthChanged += OnHealthChanged;
        }
        if (_player != null)
        {
            _player.StateChanged += OnPlayerState;
            _player.Landed += OnLanded;
        }
        if (_enemy != null && _enemy.StateMachine != null) _enemy.StateMachine.OnStateChanged += OnEnemyState;
        CombatEvents.WindUp += OnWindUp;
        CombatEvents.Swung += OnSwung;
        _diedAt = -1f;
    }

    private void Start()
    {
        // Enemy's state machine is built in its Awake, which may run after this one's OnEnable
        if (_enemy != null && _enemy.StateMachine != null)
        {
            _enemy.StateMachine.OnStateChanged -= OnEnemyState;
            _enemy.StateMachine.OnStateChanged += OnEnemyState;
        }
    }

    private void OnDisable()
    {
        if (_health != null)
        {
            _health.OnDamageReceived -= OnDamaged;
            _health.OnDeath -= OnDeath;
            _health.OnHealthChanged -= OnHealthChanged;
        }
        if (_player != null)
        {
            _player.StateChanged -= OnPlayerState;
            _player.Landed -= OnLanded;
        }
        if (_enemy != null && _enemy.StateMachine != null) _enemy.StateMachine.OnStateChanged -= OnEnemyState;
        CombatEvents.WindUp -= OnWindUp;
        CombatEvents.Swung -= OnSwung;
        AudioManager.Stop(_slide);
        AudioManager.Stop(_breath);
        _slide = _breath = 0;
    }

    // ─── Per frame, on the final pose ────────────────────────────────────────────

    private void LateUpdate()
    {
        if (sounds == null) return;
        if (_health != null && _health.IsDead) { BodyFall(); return; }
        UpdateSteps();
        if (_player != null) PlayerActions();
    }

    private void UpdateSteps()
    {
        if (_footL == null || sounds.footstep == null) return;
        bool moving;
        float ground;
        if (_player != null)
        {
            ground = _player.FeetY;
            moving = _player.IsGrounded && !_player.IsRootMotionDriven && _state != _player.SlideState && _state != _player.DodgeState &&
                     _player.HorizontalSpeed > stepMinSpeed;
        }
        else
        {
            ground = transform.position.y;
            moving = _enemy == null || (_enemy.Agent != null && _enemy.Agent.enabled && _enemy.Velocity.magnitude > stepMinSpeed);
        }
        Step(ref _left, _footL, ground, moving);
        Step(ref _right, _footR, ground, moving);
    }

    /// <summary>
    /// A foot planted: its ankle came down to its rest height (the lowest it reaches, tracked slowly so a
    /// slope or a scale change re-calibrate it) after lifting above it.
    /// </summary>
    private void Step(ref Foot foot, Transform bone, float ground, bool moving)
    {
        float h = bone.position.y - ground;
        foot.Rest = Mathf.Min(foot.Rest == float.MaxValue ? h : foot.Rest + 0.05f * Time.deltaTime, h);
        float over = h - foot.Rest;
        if (over > liftHeight) { foot.Lifted = true; return; }
        if (!foot.Lifted || over > plantHeight) return;
        foot.Lifted = false;
        if (!moving || Time.time - foot.LastStep < stepMinInterval) return;
        foot.LastStep = Time.time;
        StepCount++;
        float speed = _player != null ? _player.HorizontalSpeed : _enemy != null ? _enemy.Velocity.magnitude : 2f;
        float volume = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(1f, 6f, speed));
        Vector3 at = new Vector3(bone.position.x, ground, bone.position.z);
        AudioManager.Play(sounds.footstep, at, volume);
        if (sounds.footstepLayer != null) AudioManager.Play(sounds.footstepLayer, at, volume);
    }

    /// <summary>After death, the hips stop dropping: the body is on the ground.</summary>
    private void BodyFall()
    {
        if (_fallPlayed || _diedAt < 0f || _hips == null) return;
        float y = _hips.position.y;
        if (y < _lowestHips - 0.005f) { _lowestHips = y; _hipsMoved = Time.time; }
        float since = Time.time - _diedAt;
        // Still for a moment after dropping (or it never dropped much: a crumple)
        bool settled = since > 0.35f && Time.time - _hipsMoved > 0.12f;
        if (settled || since > 2f)
        {
            _fallPlayed = true;
            AudioManager.Play(sounds.bodyFall, _hips.position);
        }
    }

    // ─── Voice ───────────────────────────────────────────────────────────────────

    private void Say(SoundCue cue, float volume = 1f)
    {
        if (cue == null) return;
        AudioManager.Stop(_voice, 0.06f);
        _voice = AudioManager.Play(cue, VoicePoint, volume, transform, sounds.voicePitch);
    }

    private Vector3 VoicePoint => _hips != null ? _hips.position + Vector3.up * 0.5f : transform.position + Vector3.up * 1.5f;

    private void OnDamaged(int amount, Vector3 source)
    {
        if (sounds == null || _health.IsDead) return;
        if (Time.time - _lastHurt < hurtCooldown) return;
        _lastHurt = Time.time;
        if (_health.LastHitGuarded) Say(sounds.effort, 0.7f);
        else Say(amount >= 20 && sounds.hurtHeavy != null ? sounds.hurtHeavy : sounds.hurt);
    }

    private void OnDeath()
    {
        if (sounds == null) return;
        Say(sounds.death);
        _diedAt = Time.time;
        _fallPlayed = false;
        _lowestHips = _hips != null ? _hips.position.y : 0f;
        _hipsMoved = Time.time;
        AudioManager.Stop(_slide);
        AudioManager.Stop(_breath, 0.5f);
        _slide = _breath = 0;
    }

    private void OnWindUp(StrikeInfo s)
    {
        if (sounds == null || s.Attacker != transform || s.Kind == StrikeKind.Arrow) return;
        if (Random.value < Mathf.Clamp01(sounds.shoutChance + (s.Heavy ? 0.3f : 0f))) Say(sounds.attackShout);
    }

    private void OnSwung(StrikeInfo s)
    {
        if (sounds == null || s.Attacker != transform || !s.Heavy) return;
        if (!AudioManager.IsPlaying(_voice)) Say(sounds.effort, 0.85f);
    }

    // ─── Player ──────────────────────────────────────────────────────────────────

    /// <summary>The combat slide's scrape: the slide's sound, softer and a little higher (P44).</summary>
    private const float DodgeScrapeVolume = 0.65f, DodgeScrapePitch = 1.15f;

    private void OnPlayerState(PlayerState state)
    {
        PlayerState previous = _state;
        _state = state;
        _lastParkourMark = -1f;
        if (sounds == null) return;
        bool sliding = previous == _player.SlideState || previous == _player.DodgeState;
        if (sliding && state != previous) { AudioManager.Stop(_slide, 0.12f); _slide = 0; }
        if (state == _player.SlideState) _slide = AudioManager.Play(sounds.slide, transform.position, 1f, transform, 1f, true); // looped until it ends
        else if (state == _player.JumpState) AudioManager.Play(sounds.footstep, FeetPoint, 0.9f);
        else if (state == _player.DodgeState)
        {
            // The combat slide (P44): the feet scrape the ground while it glides (shorter and lighter than the slide's)
            _slide = AudioManager.Play(sounds.slide, transform.position, DodgeScrapeVolume, transform, DodgeScrapePitch, true);
            AudioManager.Play(sounds.cloth, transform.position);
        }
        else if (state == _player.LedgeClimbState || state == _player.LedgeDropState)
            AudioManager.Play(sounds.cloth, transform.position);
    }

    private Vector3 FeetPoint => _player != null ? new Vector3(transform.position.x, _player.FeetY, transform.position.z) : transform.position;

    private void OnLanded()
    {
        if (sounds == null) return;
        float drop = _player.LastDropHeight;
        if (drop < 0.2f) return; // a step down: the steps cover it
        if (_player.LandingSeverity >= 0.6f && !_player.LandedWithRoll) AudioManager.Play(sounds.landHard, FeetPoint);
        else AudioManager.Play(sounds.land, FeetPoint, Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0.2f, 2f, drop)));
        if (_player.LandedWithRoll) AudioManager.Play(sounds.cloth, transform.position);
    }

    /// <summary>The hands on the obstacle, at the measured contact of each action.</summary>
    private void PlayerActions()
    {
        if (_lastParkourMark >= 0f) return; // this action's contact already sounded
        PlayerState s = _state;
        if (s == _player.VaultState)
        {
            VaultPlan plan = _player.VaultState.Plan;
            if (plan.Variant != null && _player.VaultState.ClipTime >= plan.Variant.Plant) Plant();
        }
        else if (s == _player.MantleState)
        {
            if (_player.ParkourProgress >= ParkourTimings.MantleHandPlant) Plant();
        }
        else if (s == _player.LedgeGrabState)
        {
            if (_player.ParkourProgress >= ParkourTimings.GrabHandContact) Plant();
        }
    }

    private void Plant()
    {
        _lastParkourMark = Time.time;
        Vector3 at = _hand != null ? _hand.position : transform.position;
        AudioManager.Play(sounds.handPlant, at);
        AudioManager.Play(sounds.cloth, transform.position, 0.6f);
    }

    private void OnHealthChanged(int current, int max)
    {
        if (sounds == null || sounds.breathing == null || _player == null) return;
        float fraction = max > 0 ? (float)current / max : 1f;
        bool low = current > 0 && fraction < breathingBelow;
        if (low)
        {
            // Louder the closer to death
            float volume = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(breathingBelow, 0.05f, fraction));
            if (!AudioManager.IsPlaying(_breath)) _breath = AudioManager.Play(sounds.breathing, transform.position, volume, transform, 1f, true);
            else AudioManager.SetVolume(_breath, volume);
        }
        else if (_breath != 0)
        {
            AudioManager.Stop(_breath, 1.2f);
            _breath = 0;
        }
    }

    // ─── Enemy ───────────────────────────────────────────────────────────────────

    private void OnEnemyState(EnemyState state)
    {
        if (sounds == null || _enemy == null) return;
        if (state == _enemy.DodgeState) AudioManager.Play(sounds.cloth, transform.position);
    }
}
