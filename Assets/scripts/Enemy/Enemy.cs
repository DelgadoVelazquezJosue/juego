using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// An enemy of the GDD (§12, §13, §21; decisions P4, P40): the context of its state machine, like
/// PlayerMovement for the player (D2, D3). It owns the components the states use and the decisions that
/// are the archetype's (EnemyData, D5):
///  - movement: a NavMeshAgent moves the body on the baked NavMesh (with a kinematic Rigidbody, as AI
///    Navigation recommends); the body turns toward where it goes or toward the target at its own rate;
///  - perception (EnemyPerception), the zone it never leaves (EnemyZone), the attack tokens and the slots
///    around the player (EnemyCoordinator);
///  - its guard (IDamageModifier: a blocked frontal hit keeps only guardDamageKept of the damage; a heavy
///    hit breaks the guard) and its poise (damage taken within PoiseWindow that interrupts it: light
///    enemies flinch at every blow, the heavy one and the bosses only at heavy blows or a series);
///  - the choice of attack by kind: the light warrior chains fast cuts and lunges, the heavy one swings
///    hard and charges, the archer shoots, the clan leader presses with combos and charges, the Commander
///    adapts to how the player fights (blocks a lot → heavy blows that break the guard; dodges a lot →
///    held wind-ups and follow-up lunges; attacks a lot → guards and punishes);
///  - the archer's two modes (P42): the bow, and the dagger it draws when the target catches it
///    (<see cref="ArcherMode"/>: RangedCombat → SwitchingToMelee → MeleeCombat → SwitchingToRanged);
///  - what it leaves when it dies: its weapon on the ground (EnemyData.dropWeapon, a WeaponPickup), which
///    leaves its hand so it never exists twice.
/// The states (EnemyStates.cs) do the rest. No allocations in the loop.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(HealthSystem))]
[RequireComponent(typeof(EnemyPerception))]
[RequireComponent(typeof(EnemyAnimator))]
public class Enemy : MonoBehaviour, IDamageModifier
{
    [SerializeField] private EnemyData data;
    [SerializeField] private EnemyZone zone;
    [Tooltip("Where an archer shoots from (an elevated post); empty for the others.")]
    [SerializeField] private Transform[] archerPosts = new Transform[0];
    [Tooltip("Arrows of an archer's quiver (pooled, D6).")]
    [SerializeField] private Arrow[] quiver = new Arrow[0];
    [Tooltip("Where an arrow leaves the bow.")]
    [SerializeField] private Transform bowMuzzle;
    [Tooltip("The weapon model in its hand (it leaves the hand when the enemy dies and drops it).")]
    [SerializeField] private GameObject heldWeapon;
    [Tooltip("The archer's dagger model (hidden while it uses the bow).")]
    [SerializeField] private GameObject dagger;

    /// <summary>The archer's fighting mode (P42).</summary>
    public enum ArcherMode { RangedCombat, SwitchingToMelee, MeleeCombat, SwitchingToRanged }

    /// <summary>Seconds over which the damage taken adds up against the poise.</summary>
    public const float PoiseWindow = 1.5f;

    /// <summary>
    /// A heavy club blow (the kanabo, P50) knocks down a body that a heavy blow only pushes back (EnemyData.knockedDownByHeavy
    /// off: the heavy warrior) when it takes at least this fraction of its health: 50 of the heavy warrior's 150, not a boss.
    /// </summary>
    public const float ClubKnockdownFraction = 0.3f;

    public EnemyData Data => data;
    public NavMeshAgent Agent { get; private set; }
    public HealthSystem Health { get; private set; }
    public EnemyPerception Perception { get; private set; }
    public EnemyAnimator Anim { get; private set; }
    public EnemyWeapon Weapon { get; private set; }
    public EnemyZone Zone => zone;
    public Transform[] ArcherPosts => archerPosts;

    [Tooltip("Waits at its post kneeling in meditation until something engages it (a boss in its arena, 2026-11-28).")]
    [SerializeField] private bool meditatesAtPost;

    [Tooltip("Waits at its post celebrating (2026-11-29, the capital): sitting drinking, or standing and swaying drunk.")]
    [SerializeField] private CelebrationPose celebrates;

    /// <summary>How it waits at its post celebrating (None: it does not).</summary>
    public CelebrationPose Celebrates { get => celebrates; set => celebrates = value; }

    /// <summary>Celebrating now: it only notices the target close by, a noise or a blow (it is drunk).</summary>
    public bool Celebrating { get; set; }

    /// <summary>Kneeling in meditation now: it ignores what it sees and hears until engaged or hit.</summary>
    public bool Meditating { get; set; }

    /// <summary>Whether it waits in meditation at its post (the level builders).</summary>
    public bool MeditatesAtPost { get => meditatesAtPost; set => meditatesAtPost = value; }
    public Transform BowMuzzle => bowMuzzle;
    public GameObject HeldWeapon => heldWeapon;
    public GameObject Dagger => dagger;

    public EnemyStateMachine StateMachine { get; private set; }
    public EnemyIdleState IdleState { get; private set; }
    public EnemyInvestigateState InvestigateState { get; private set; }
    public EnemyChaseState ChaseState { get; private set; }
    public EnemyCombatState CombatState { get; private set; }
    public EnemyAttackState AttackState { get; private set; }
    public EnemyShootState ShootState { get; private set; }
    public EnemyBlockState BlockState { get; private set; }
    public EnemyDodgeState DodgeState { get; private set; }
    public EnemyHitState HitState { get; private set; }
    public EnemyRepositionState RepositionState { get; private set; }
    public EnemySwitchWeaponState SwitchWeaponState { get; private set; }
    public EnemyReturnState ReturnState { get; private set; }
    public EnemyDeadState DeadState { get; private set; }

    /// <summary>Where the enemy stands guard (where it was placed).</summary>
    public Vector3 Post { get; private set; }
    public Quaternion PostRotation { get; private set; }

    public bool IsDead => Health != null && Health.IsDead;
    public bool IsBoss => data != null && data.kind == EnemyKind.Boss;
    public bool IsRanged => data != null && data.kind == EnemyKind.Archer;

    /// <summary>The archer's mode: the bow, the dagger, or drawing / sheathing it (the others: always melee).</summary>
    public ArcherMode Mode { get; private set; } = ArcherMode.RangedCombat;

    /// <summary>It fights with the bow now (an archer whose dagger is sheathed).</summary>
    public bool UsesBow => IsRanged && Mode != ArcherMode.MeleeCombat;

    /// <summary>Its distance band to the target: the archetype's, or the dagger's while the archer holds it.</summary>
    public float PreferredMin => IsRanged && Mode == ArcherMode.MeleeCombat ? data.meleePreferredMin : data.preferredMin;
    public float PreferredMax => IsRanged && Mode == ArcherMode.MeleeCombat ? data.meleePreferredMax : data.preferredMax;

    /// <summary>The distance (m) it waits at in its current band (EnemyData.WaitingPoint).</summary>
    public float WaitingDistance => Mathf.Lerp(PreferredMin, PreferredMax, EnemyData.WaitingPoint);

    /// <summary>Times the archer drew or sheathed its dagger (tests).</summary>
    public int Switches { get; private set; }

    /// <summary>The weapon it left on the ground when it died, or null (tests).</summary>
    public WeaponPickup Dropped { get; private set; }

    /// <summary>Fighting the player (chasing, positioning, attacking, reacting).</summary>
    public bool IsEngaged
    {
        get
        {
            EnemyState s = StateMachine?.CurrentState;
            return s == ChaseState || s == CombatState || s == AttackState || s == ShootState || s == BlockState ||
                   s == DodgeState || s == HitState || s == RepositionState || s == SwitchWeaponState;
        }
    }

    /// <summary>Its slot around the player (world yaw, °), dealt by EnemyCoordinator.</summary>
    public float SlotYaw { get; set; }

    /// <summary>Earliest time of its next attack (GDD §5.14: one every ~0.5–1.5 s).</summary>
    public float NextAttackTime { get; set; }

    /// <summary>The guard is up (EnemyBlockState).</summary>
    public bool Guarding { get; set; }

    /// <summary>Damage taken since the last time the poise was spent.</summary>
    public int PoiseDamage { get; private set; }
    private float _poiseSince;

    /// <summary>The body's measured velocity this frame (m/s, horizontal).</summary>
    public Vector3 Velocity { get; private set; }
    private Vector3 _lastPosition;

    // What the Commander learned of the player (GDD §13: it adapts to the player's style)
    public int SeenBlocks { get; private set; }
    public int SeenDodges { get; private set; }
    public int SeenAttacks { get; private set; }
    private PlayerMovement _watched;

    /// <summary>Times each state was entered (tests).</summary>
    public int Attacks { get; private set; }
    public int Blocks { get; private set; }
    public int Dodges { get; private set; }
    public int Staggers { get; private set; }
    public int Shots { get; private set; }
    /// <summary>Its blows the player parried (P44, tests).</summary>
    public int Parried { get; private set; }

    /// <summary>Where the last blow it took came from (its reaction and its fall follow it, P44).</summary>
    public Vector3 LastHitSource { get; private set; }

    /// <summary>The last attack chosen (tests).</summary>
    public EnemyAttack LastAttack { get; private set; }

    /// <summary>Fires for every attack started (tests, the camera).</summary>
    public event System.Action<Enemy, EnemyAttack> AttackStarted;

    private void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Health = GetComponent<HealthSystem>();
        Perception = GetComponent<EnemyPerception>();
        Anim = GetComponent<EnemyAnimator>();
        Weapon = GetComponent<EnemyWeapon>();
        Meditating = meditatesAtPost;
        Celebrating = celebrates != CelebrationPose.None;
        if (data != null) Health.InitializeHealth(data.maxHealth);
        Agent.updateRotation = false;
        foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true)) WidenBounds(skin);
        // Far and out of the fight it is not drawn nor animated (2026-12-01); added here so no prefab changes
        if (!TryGetComponent(out EnemyDistanceCulling _)) gameObject.AddComponent<EnemyDistanceCulling>();
        Post = transform.position;
        PostRotation = transform.rotation;
        _lastPosition = transform.position;

        StateMachine = new EnemyStateMachine();
        IdleState = new EnemyIdleState(this, StateMachine);
        InvestigateState = new EnemyInvestigateState(this, StateMachine);
        ChaseState = new EnemyChaseState(this, StateMachine);
        CombatState = new EnemyCombatState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
        ShootState = new EnemyShootState(this, StateMachine);
        BlockState = new EnemyBlockState(this, StateMachine);
        DodgeState = new EnemyDodgeState(this, StateMachine);
        HitState = new EnemyHitState(this, StateMachine);
        RepositionState = new EnemyRepositionState(this, StateMachine);
        SwitchWeaponState = new EnemySwitchWeaponState(this, StateMachine);
        ReturnState = new EnemyReturnState(this, StateMachine);
        DeadState = new EnemyDeadState(this, StateMachine);
        StateMachine.OnStateChanged += CountState;
        ShowDagger(false);

        // The quiver's arrows fly in the world: they leave the archer's hierarchy (pooled, D6)
        foreach (Arrow a in quiver)
        {
            if (a == null) continue;
            a.transform.SetParent(null, true);
            a.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        foreach (Arrow a in quiver) if (a != null) Destroy(a.gameObject);
    }

    private void OnEnable()
    {
        Health.OnDamageReceived += OnDamaged;
        Health.OnDeath += OnDeath;
        EnemyCoordinator.Register(this);
    }

    private void OnDisable()
    {
        Health.OnDamageReceived -= OnDamaged;
        Health.OnDeath -= OnDeath;
        EnemyCoordinator.Unregister(this);
        if (_watched != null) _watched.StateChanged -= WatchPlayer;
        _watched = null;
    }

    private void Start()
    {
        if (data != null) Health.InitializeHealth(data.maxHealth);
        // (2026-12-02, Axel: "el arquero antes de entrar a la montaña aparece justo debajo de su estructura") the agent,
        // switched on with no NavMesh on the tower's deck, dropped itself onto the ground under it before Start: an archer
        // well under the post it was set on goes back up there, standing on the deck without an agent
        foreach (Transform post in archerPosts)
        {
            if (post == null) continue;
            Vector3 off = post.position - transform.position;
            if (off.y < 0.6f || new Vector2(off.x, off.z).magnitude > 2.5f) continue;
            if (NavMesh.SamplePosition(post.position, out NavMeshHit deck, 0.5f, NavMesh.AllAreas) && Agent.isActiveAndEnabled) Agent.Warp(deck.position);
            else
            {
                Agent.enabled = false;
                transform.position = post.position;
            }
            Post = _lastPosition = transform.position;
            break;
        }
        // Placed a little off the NavMesh (by hand, by a spawner): onto the closest point of it
        if (Agent.isActiveAndEnabled && !Agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            // (2026-12-01, Axel: "que el arquero antes de entrar a la montaña esté arriba de su columna") an archer set on
            // its tower's deck with no NavMesh up there was carried down to the ground under it: it stays where it was put,
            // without an agent (it shoots and turns from there)
            if (archerPosts.Length > 0 && transform.position.y - hit.position.y > 0.6f) Agent.enabled = false;
            else
            {
                Agent.Warp(hit.position);
                Post = hit.position;
            }
        }
        StateMachine.Initialize(IdleState);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || data == null) return;
        Perception.Tick();
        WatchTarget();
        if (Time.time - _poiseSince > PoiseWindow) PoiseDamage = 0;
        StateMachine.CurrentState?.Tick(dt);
        if (!IsDead) KeepApart(dt);

        Vector3 moved = transform.position - _lastPosition;
        moved.y = 0f;
        Velocity = moved / dt;
        _lastPosition = transform.position;
        if (!IsDead) Anim.Move(Velocity);
    }

    // ─── Movement ────────────────────────────────────────────────────────────────

    /// <summary>Walks or runs toward <paramref name="point"/> on the NavMesh (kept inside its zone; fighting, inside its leash).</summary>
    public void MoveTo(Vector3 point, float speed)
    {
        if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh) return;
        if (zone != null) point = zone.Clamp(point, IsEngaged || StateMachine?.CurrentState == InvestigateState ? LeashMargin : 0f);
        Agent.speed = speed;
        Agent.isStopped = false;
        if ((Agent.destination - point).sqrMagnitude > 0.04f || !Agent.hasPath) Agent.SetDestination(point);
    }

    /// <summary>Half the size (m) of the box a body's skin is culled by, on every axis at least.</summary>
    public const float SkinBoundsExtent = 1.2f;

    /// <summary>
    /// (2026-11-28, Axel: "los primeros enemigos se renderizan mal y se teletransportan") the scans' skins came with a box
    /// 0.27 m deep around the hips: an arm or a lunge out of it was culled at the screen's edge, and the body popped in and
    /// out. The box covers a body that reaches and lunges.
    /// </summary>
    public static void WidenBounds(SkinnedMeshRenderer skin)
    {
        if (skin == null) return;
        Bounds b = skin.localBounds;
        b.extents = Vector3.Max(b.extents, Vector3.one * SkinBoundsExtent);
        skin.localBounds = b;
    }

    /// <summary>Stands still.</summary>
    public void Stop()
    {
        if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh) return;
        Agent.isStopped = true;
        Agent.ResetPath();
        Agent.velocity = Vector3.zero;
    }

    /// <summary>Moves the body by <paramref name="delta"/> along the NavMesh (a lunge, a dodge, a knockback).</summary>
    public void Shift(Vector3 delta)
    {
        if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh) return;
        delta.y = 0f;
        // (2026-12-01, Axel: "que los enemigos no se teletransporten o hagan cambios de lugar muy bruscos") no lunge, dodge,
        // knockback or clip step moves the body faster than MaxShiftSpeed: one long frame carried it a metre at once
        float cap = MaxShiftSpeed * Mathf.Max(Time.deltaTime, 0.0001f);
        if (delta.sqrMagnitude > cap * cap) delta = delta.normalized * cap;
        // (2026-11-28) a step never carries the body into another enemy: Agent.Move skips the agents' avoidance, and the
        // lunges and dodges went through one another
        IReadOnlyList<Enemy> all = EnemyCoordinator.All;
        for (int i = 0; i < all.Count; i++)
        {
            Enemy other = all[i];
            if (other == null || other == this || other.IsDead || !other.isActiveAndEnabled) continue;
            Vector3 to = other.transform.position - transform.position;
            to.y = 0f;
            float distance = to.magnitude, gap = Agent.radius + other.Agent.radius + PersonalSpace;
            if (distance < 0.001f || distance > gap + delta.magnitude + 0.1f) continue;
            Vector3 dir = to / distance;
            float closer = Vector3.Dot(delta, dir), room = Mathf.Max(0f, distance - gap);
            if (closer > room) delta -= dir * (closer - room);
        }
        Agent.Move(delta);
    }

    /// <summary>Metres per second at which two overlapping enemies are pushed apart.</summary>
    private const float SeparationSpeed = 2.5f; // 4.5 until 2026-12-01: two enemies pushed apart jumped

    /// <summary>Fastest (m/s) a lunge, a dodge, a knockback or a clip's step moves the body (2026-12-01).</summary>
    private const float MaxShiftSpeed = 5f;

    /// <summary>
    /// Room (m) kept between two enemies' agents beyond their radii (2026-11-28, Axel: "siguen atravesándose cuando pelean y
    /// se ven mal renderizados"): the agents' radii are the trunk; arms, blades and capes reached into each other.
    /// </summary>
    private const float PersonalSpace = 0.5f;

    /// <summary>
    /// Two enemies never stand inside each other (2026-11-28, Axel: "los enemigos se atraviesan entre sí"): an overlap
    /// left by a step, a stop or the avoidance is opened up along the NavMesh, each taking half.
    /// </summary>
    private void KeepApart(float dt)
    {
        if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh) return;
        IReadOnlyList<Enemy> all = EnemyCoordinator.All;
        Vector3 push = Vector3.zero;
        for (int i = 0; i < all.Count; i++)
        {
            Enemy other = all[i];
            if (other == null || other == this || other.IsDead || !other.isActiveAndEnabled) continue;
            Vector3 away = transform.position - other.transform.position;
            away.y = 0f;
            if (Mathf.Abs(transform.position.y - other.transform.position.y) > 1.5f) continue;
            float distance = away.magnitude, gap = Agent.radius + other.Agent.radius + PersonalSpace;
            if (distance >= gap) continue;
            // (exactly on top of each other: apart along a side, decided by their names so the two go opposite ways)
            Vector3 dir = distance > 0.001f ? away / distance : (string.CompareOrdinal(name, other.name) < 0 || (name == other.name && transform.position.x <= other.transform.position.x) ? Vector3.left : Vector3.right);
            push += dir * ((gap - distance) * 0.5f);
        }
        if (push.sqrMagnitude < 1e-6f) return;
        Agent.Move(Vector3.ClampMagnitude(push, SeparationSpeed * dt));
    }

    /// <summary>Closest the body steps toward the target's centre (m): arm's length, never into it.</summary>
    public const float MinGap = 0.85f;

    /// <summary>
    /// The clip's own travel (an attack's step or charge, EnemyAnimator.RootMotion): moves the body along
    /// the NavMesh, but the part that would bring it closer than <see cref="MinGap"/> to the target is
    /// dropped (the charge stops at the player instead of passing through).
    /// </summary>
    public void StepToward(Vector3 delta)
    {
        delta.y = 0f;
        if (Perception.Target != null)
        {
            Vector3 to = Perception.TargetFeet - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > 0.001f)
            {
                Vector3 dir = to / distance;
                float closer = Vector3.Dot(delta, dir);
                float room = Mathf.Max(0f, distance - MinGap);
                if (closer > room) delta -= dir * (closer - room);
            }
        }
        Shift(delta);
    }

    /// <summary>Turns toward <paramref name="direction"/> at the archetype's rate (×<paramref name="rateScale"/>).</summary>
    public void Face(Vector3 direction, float dt, float rateScale = 1f)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, data.turnRate * rateScale * dt);
    }

    /// <summary>Turns toward where the path goes (moving) or keeps its facing.</summary>
    public void FaceMovement(float dt)
    {
        if (Agent.isActiveAndEnabled && Agent.velocity.sqrMagnitude > 0.05f) Face(Agent.velocity, dt);
    }

    /// <summary>Turns toward the target.</summary>
    public void FaceTarget(float dt, float rateScale = 1f)
    {
        if (Perception.Target != null) Face(Perception.Target.position - transform.position, dt, rateScale);
    }

    /// <summary>Horizontal direction to the target (unit), or the facing.</summary>
    public Vector3 ToTarget
    {
        get
        {
            if (Perception.Target == null) return transform.forward;
            Vector3 to = Perception.Target.position - transform.position;
            to.y = 0f;
            return to.sqrMagnitude > 0.0001f ? to.normalized : transform.forward;
        }
    }

    /// <summary>The target is inside its zone (or it has none): where the enemy notices it.</summary>
    public bool TargetInZone => Perception.Target != null && (zone == null || zone.Contains(Perception.TargetFeet));

    // ─── Engagement (P58, 2026-11-27) ───────────────────────────────────────────
    // A fight that began in the zone follows the player a leash beyond it; the enemy gives up only after
    // LeashGiveUp seconds out of it, UnreachableGiveUp seconds without a way to the target, or when the target dies.
    // Giving up it searches (EnemyInvestigateState) and then goes back to its post, where it heals (the encounter
    // recovers: hit and run does not wear a group down).

    /// <summary>
    /// Metres beyond its zone a fight follows the player (2026-11-28, Axel: "te siguen pero si avanzas de más no hacen
    /// nada": 10 m left them standing at the leash's edge; now they keep running after him well past it).
    /// </summary>
    public const float LeashMargin = 40f;
    /// <summary>Seconds the target may stay beyond the leash before the enemy gives up the chase.</summary>
    public const float LeashGiveUp = 6f;
    /// <summary>Seconds without a complete path to the target (a roof, a ledge) before it gives up.</summary>
    public const float UnreachableGiveUp = 8f;

    /// <summary>The target is inside the leash of the fight (its zone grown by LeashMargin, or it has no zone).</summary>
    public bool TargetInLeash => Perception.Target != null && (zone == null || zone.Contains(Perception.TargetFeet, LeashMargin));

    private float _outOfLeashSince = -1f, _unreachableSince = -1f;

    /// <summary>
    /// Whether the fight goes on (called by the fighting states every frame): false when the target died, or stayed beyond
    /// the leash or out of the NavMesh's reach for too long. Brief excursions (a jump, a vault over a wall) do not end it.
    /// </summary>
    public bool KeepsFighting()
    {
        if (!TargetAlive) return false;
        float now = Time.time;
        if (TargetInLeash) _outOfLeashSince = -1f;
        else if (_outOfLeashSince < 0f) _outOfLeashSince = now;
        if (_outOfLeashSince >= 0f && now - _outOfLeashSince > LeashGiveUp) return false;
        // No way to the target (an archer shoots from where it is)
        bool unreachable = !IsRanged && !TargetReachable();
        if (!unreachable) _unreachableSince = -1f;
        else if (_unreachableSince < 0f) _unreachableSince = now;
        return _unreachableSince < 0f || now - _unreachableSince <= UnreachableGiveUp;
    }

    private NavMeshPath _reachPath;
    private float _nextReachCheck;
    private bool _reachable = true;

    /// <summary>
    /// A complete NavMesh path leads from the enemy to the target's feet (checked twice a second, no allocations): false
    /// with the target on a roof, a high ledge or across water the enemies cannot cross.
    /// </summary>
    private bool TargetReachable()
    {
        if (Time.time < _nextReachCheck) return _reachable;
        _nextReachCheck = Time.time + 0.5f;
        if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh) return _reachable = true;
        if (_reachPath == null) _reachPath = new NavMeshPath();
        if (!NavMesh.SamplePosition(Perception.TargetFeet, out NavMeshHit hit, 1.5f, Agent.areaMask)) return _reachable = false;
        return _reachable = NavMesh.CalculatePath(transform.position, hit.position, Agent.areaMask, _reachPath) &&
                            _reachPath.status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>The fight ended for this enemy (it searches, then goes back): the engagement timers start over.</summary>
    public void ResetEngagement()
    {
        _outOfLeashSince = _unreachableSince = -1f;
        _reachable = true;
        _nextReachCheck = 0f;
    }

    /// <summary>It fought or searched since it last stood at its post: back there it heals (EnemyReturnState).</summary>
    public bool WasEngaged { get; set; }

    /// <summary>
    /// A member of its group entered the fight (EnemyCoordinator.Alert): it learns where the target is and comes. A boss
    /// waits for its arena; one already fighting or dead ignores it.
    /// </summary>
    public void Alerted(Vector3 targetPosition)
    {
        if (IsDead || IsBoss || IsEngaged || data == null) return;
        Perception.Alert(targetPosition);
        Alerts++;
        AlertedByGroup = true;
        StateMachine.ChangeState(ChaseState);
        AlertedByGroup = false;
    }

    /// <summary>True while it enters the fight because of an alert (it does not alert the group again).</summary>
    public bool AlertedByGroup { get; private set; }

    /// <summary>Times it was alerted by its group (tests).</summary>
    public int Alerts { get; private set; }

    /// <summary>The target is alive and known.</summary>
    public bool TargetAlive => Perception.Target != null && Perception.TargetHealth != null && !Perception.TargetHealth.IsDead;

    // ─── Decisions ───────────────────────────────────────────────────────────────

    /// <summary>Schedules the next attack (GDD: every ~0.5–1.5 s; the archetype's interval).</summary>
    public void ScheduleNextAttack(float extra = 0f) =>
        NextAttackTime = Time.time + Random.Range(data.attackIntervalMin, data.attackIntervalMax) + extra;

    /// <summary>
    /// The attack to start now at <paramref name="distance"/> (m) from the target, or −1. The opening attack
    /// of each archetype: the closest-reaching ones when near, the lunges and charges from farther.
    /// </summary>
    public int ChooseAttack(float distance)
    {
        EnemyAttack[] attacks = data.attacks;
        if (attacks == null || attacks.Length == 0) return -1;
        int best = -1;
        float bestScore = float.MinValue;
        for (int i = 0; i < attacks.Length; i++)
        {
            EnemyAttack a = attacks[i];
            if (IsFollowUp(i)) continue;  // only reached from its combo
            if (a.state == EnemyAnimator.ShootName) continue; // the bow is not a melee attack (EnemyShootState)
            if (distance > a.reach) continue; // out of its measured reach (it closes in first)
            // Lunges close distance: from afar they are the opener of choice; near, an enemy with other blows steps in
            // and strikes (a 4 m lunge from 1–2 m only moves a few centimetres)
            if (a.IsLunge && distance <= LungeDistance && HasCloseOpener()) continue;
            float score = Random.value;
            if (a.IsLunge) score += distance > LungeDistance ? 1.2f : -0.6f;
            // A boss varies its openings, except the Commander's answer to a player who blocks (since P44 its only
            // guard-breaking blow is the overhead cut: the variety would undo what it learnt)
            if (VariesOpeners && i == _lastOpener && !(a.heavy && AgainstBlocker)) score -= 0.5f;
            if (a.heavy) score += HeavyBias();
            if (a.next >= 0) score += ComboBias();
            if (score > bestScore) { bestScore = score; best = i; }
        }
        // A boss does not repeat its last opening just because the fight left it a little out of the others' reach
        // (P45: the Commander cut "Tajo" six times in a row from 1.05–1.4 m): when no other opener reaches from here
        // but one would a short step closer, it closes in (−1) instead. With others in reach the choice stands (the
        // leader's combos are its identity), and so does the Commander's answer to a blocker (P44).
        if (VariesOpeners && best >= 0 && best == _lastOpener && !(attacks[best].heavy && AgainstBlocker) &&
            !OpenerWithin(distance, best) && OpenerWithin(distance - StepIn, best))
            return -1;
        return best;
    }

    private int _lastOpener = -1;

    /// <summary>
    /// It avoids repeating its last opening (P45): the bosses, and since P53 the unarmed raider, whose side kick
    /// reaches farther than its other blows and, pushing the player out of their reach, was all it threw.
    /// </summary>
    private bool VariesOpeners => IsBoss || data.weapon == EnemyWeaponKind.Unarmed;

    /// <summary>How far (m) a boss steps in for another opening rather than repeat its last one.</summary>
    private const float StepIn = 0.6f;

    /// <summary>An opener other than <paramref name="except"/> (not a lunge, a follow-up or the bow) that reaches <paramref name="distance"/>.</summary>
    private bool OpenerWithin(float distance, int except)
    {
        EnemyAttack[] attacks = data.attacks;
        for (int i = 0; i < attacks.Length; i++)
        {
            if (i == except || IsFollowUp(i) || attacks[i].IsLunge || attacks[i].state == EnemyAnimator.ShootName) continue;
            if (attacks[i].reach >= distance) return true;
        }
        return false;
    }

    /// <summary>Distance (m) beyond which a lunge is the opener of choice.</summary>
    private const float LungeDistance = 2.2f;

    /// <summary>It has an opening blow that is neither a lunge nor the bow.</summary>
    private bool HasCloseOpener()
    {
        EnemyAttack[] attacks = data.attacks;
        for (int i = 0; i < attacks.Length; i++)
            if (!attacks[i].IsLunge && attacks[i].state != EnemyAnimator.ShootName && !IsFollowUp(i)) return true;
        return false;
    }

    /// <summary>Called by EnemyAttackState when an opening attack (not a follow-up) starts.</summary>
    public void NotifyOpener(int index) => _lastOpener = index;

    /// <summary>Whether attack <paramref name="index"/> follows another one in a combo.</summary>
    public bool IsFollowUp(int index)
    {
        foreach (EnemyAttack a in data.attacks) if (a.next == index) return true;
        return false;
    }

    /// <summary>The Commander has learnt that the player blocks: it answers with blows that break the guard.</summary>
    private bool AgainstBlocker => data.bossStyle == BossStyle.Commander && SeenBlocks > SeenDodges && SeenBlocks >= 2;

    private float HeavyBias()
    {
        if (AgainstBlocker) return 0.8f; // breaks a turtle's guard
        return data.kind == EnemyKind.Heavy ? 0.4f : 0f;
    }

    // The light warrior presses with its cuts; the unarmed raider (P53) mixes its punches and kicks evenly
    private float ComboBias() => (data.kind == EnemyKind.Light && data.weapon != EnemyWeaponKind.Unarmed) || data.bossStyle == BossStyle.ClanLeader ? 0.4f : 0f;

    /// <summary>
    /// Seconds an attack's wind-up is held: a heavy blow's telegraph, and the Commander's delay against a
    /// player who dodges early.
    /// </summary>
    public float WindupHold(EnemyAttack attack)
    {
        float hold = attack.windupHold;
        if (data.bossStyle == BossStyle.Commander && SeenDodges > SeenBlocks && SeenDodges >= 2) hold += Random.Range(0.15f, 0.35f);
        return hold;
    }

    /// <summary>Chance to guard against the target's attack (the Commander guards more against a player who attacks a lot).</summary>
    public float BlockChance => data.bossStyle == BossStyle.Commander && SeenAttacks >= 6 ? Mathf.Max(data.blockChance, 0.55f) : data.blockChance;

    /// <summary>Called by EnemyAttackState: an attack started.</summary>
    public void NotifyAttack(EnemyAttack attack)
    {
        LastAttack = attack;
        Attacks++;
        AttackStarted?.Invoke(this, attack);
    }

    /// <summary>Called by EnemyShootState: an arrow left.</summary>
    public void NotifyShot()
    {
        Shots++;
        EnemyCoordinator.NotifyArrow();
    }

    /// <summary>A free arrow of the quiver, or null.</summary>
    public Arrow TakeArrow()
    {
        foreach (Arrow a in quiver) if (a != null && !a.gameObject.activeSelf) return a;
        return null;
    }

    // ─── Damage, guard, poise ────────────────────────────────────────────────────

    /// <summary>A blocked frontal hit keeps a share of its damage; a heavy hit (20 or more) breaks the guard.</summary>
    public int ModifyIncomingDamage(int amount, Vector3 source)
    {
        if (!Guarding) return amount;
        Vector3 from = source - transform.position;
        from.y = 0f;
        bool frontal = from.sqrMagnitude < 0.0001f || Vector3.Angle(transform.forward, from) < 70f;
        if (!frontal || amount >= 20) return amount;
        return Mathf.Max(1, Mathf.RoundToInt(amount * data.guardDamageKept));
    }

    private void OnDamaged(int amount, Vector3 source)
    {
        LastHitSource = source;
        if (IsDead) return;
        Perception.OnHitBy(source);
        if (Time.time - _poiseSince > PoiseWindow) { PoiseDamage = 0; _poiseSince = Time.time; }
        PoiseDamage += amount;
        bool heavy = amount >= 20;
        // The blow's impact: the body freezes for an instant, longer under a heavy blow (CombatFeel, P44)
        CombatFeel feel = CombatFeel.Active;
        Anim.HitStop((heavy ? feel.victimHitStopHeavy : feel.victimHitStopLight) * feel.hitStopScale);

        bool guarded = Guarding && !heavy;
        if (guarded) return; // the guard holds: no reaction (the body still recoils a little: HitReaction)
        // Knocked down or getting up: the blow hurts it, but it does not start the fall again (P44)
        if (StateMachine.CurrentState == HitState && HitState.Grounded) return;
        // Hyper armor of a committed heavy swing: only a heavy blow interrupts it
        if (StateMachine.CurrentState == AttackState && AttackState.Committed && !heavy) return;
        if (PoiseDamage >= data.poise || heavy)
        {
            PoiseDamage = 0;
            _poiseSince = Time.time;
            // By weapon (P50): a blade never knocks down (its reactions are short and quick); a club's heavy blow also
            // knocks down a big body when the damage is a large part of its health
            StrikeKind kind = Health.LastHitKind;
            bool knockdown = heavy && kind != StrikeKind.Blade &&
                             (data.knockedDownByHeavy || (kind == StrikeKind.Club && amount >= data.maxHealth * ClubKnockdownFraction));
            HitState.Prepare(source, heavy, knockdown, kind);
            StateMachine.ChangeState(HitState);
        }
        else if (!IsEngaged)
            StateMachine.ChangeState(ChaseState); // struck from its blind side: it turns to fight
    }

    private void OnDeath()
    {
        StateMachine.ChangeState(DeadState);
        DropWeapon();
        Died?.Invoke(this);
    }

    /// <summary>Any enemy died (P59: the StoryDirector records the level's defeated enemies in the saved game).</summary>
    public static event System.Action<Enemy> Died;

    private string _persistentId;

    /// <summary>
    /// The enemy's name in the saved game (P59): its scene and its path in the hierarchy, stable across loads of the same
    /// scene (the level builders give every enemy its own name).
    /// </summary>
    public string PersistentId
    {
        get
        {
            if (_persistentId != null) return _persistentId;
            var path = new System.Text.StringBuilder(name);
            for (Transform t = transform.parent; t != null; t = t.parent) path.Insert(0, t.name + "/");
            _persistentId = gameObject.scene.name + ":" + path;
            return _persistentId;
        }
    }

    /// <summary>
    /// The player parried its blow (EnemyWeapon, P44): the blade is thrown off, the body freezes for an instant
    /// and staggers, open to the counter, whatever it was doing (a heavy swing's hyper armor does not hold it).
    /// </summary>
    public void OnParried(Vector3 by)
    {
        if (IsDead) return;
        Parried++;
        LastHitSource = by;
        CombatFeel feel = CombatFeel.Active;
        Anim.HitStop(feel.parryHitStop * feel.hitStopScale);
        HitState.PrepareStagger(by);
        StateMachine.ChangeState(HitState);
    }

    // ─── Archer's dagger, dropped weapon (P42) ───────────────────────────────────

    /// <summary>Called by EnemySwitchWeaponState: the archer is drawing (or sheathing) its dagger.</summary>
    public void BeginSwitch(bool toMelee) => Mode = toMelee ? ArcherMode.SwitchingToMelee : ArcherMode.SwitchingToRanged;

    /// <summary>The dagger is in the hand (or put away) now: the mode the archer fights in.</summary>
    public void SetMelee(bool melee)
    {
        Mode = melee ? ArcherMode.MeleeCombat : ArcherMode.RangedCombat;
        ShowDagger(melee);
        Switches++;
    }

    /// <summary>A switch cut short (a hit, death): back to the mode it was in.</summary>
    public void CancelSwitch()
    {
        if (Mode == ArcherMode.SwitchingToMelee) Mode = ArcherMode.RangedCombat;
        else if (Mode == ArcherMode.SwitchingToRanged) Mode = ArcherMode.MeleeCombat;
    }

    private void ShowDagger(bool shown)
    {
        if (dagger != null && dagger.activeSelf != shown) dagger.SetActive(shown);
    }

    /// <summary>Its weapon stays where it is when it dies (the Commander's own blade in him, CommanderRemorse): nothing drops.</summary>
    public bool KeepsWeapon { get; set; }

    /// <summary>Leaves its weapon on the ground (EnemyData.dropWeapon, by its chance): it leaves the hand.</summary>
    private void DropWeapon()
    {
        if (KeepsWeapon) return;
        if (data == null || data.dropWeapon == null || Dropped != null || Random.value > data.dropChance) return;
        Vector3 at = heldWeapon != null ? heldWeapon.transform.position : transform.position + transform.forward * 0.5f;
        at.y = transform.position.y;
        // In front of the body and to its side: not under the corpse, nor inside a wall it died against
        at += transform.right * 0.45f + transform.forward * 0.35f;
        Vector3 from = transform.position + Vector3.up * 0.5f, to = new Vector3(at.x, from.y, at.z);
        if (Physics.Linecast(from, to, out RaycastHit wall, Perception.BlockingLayers, QueryTriggerInteraction.Ignore))
            at = new Vector3(wall.point.x, at.y, wall.point.z) - (to - from).normalized * 0.5f;
        if (heldWeapon != null) heldWeapon.SetActive(false);
        Dropped = WeaponPickup.Spawn(data.dropWeapon, at, transform.rotation * Quaternion.Euler(0f, 70f, 0f));
    }

    // ─── Arena and learning ──────────────────────────────────────────────────────

    /// <summary>Starts fighting at once (a boss whose arena closed).</summary>
    public void Engage()
    {
        if (IsDead) return;
        bool kneeling = Meditating;
        Meditating = false;
        Perception.OnHitBy(transform.position);
        if (!IsEngaged) StateMachine.ChangeState(ChaseState);
        if (kneeling) Anim.PlayLocomotion(0.8f);   // rises out of its meditation, not in a blink
    }

    /// <summary>Back to its post with full health (the player died during its fight).</summary>
    public void ResetToPost()
    {
        if (IsDead) return;
        EnemyCoordinator.Release(this);
        Perception.Forget();
        Health.Revive();
        WasEngaged = false;
        ResetEngagement();
        if (Agent.isActiveAndEnabled && Agent.isOnNavMesh) Agent.Warp(Post);
        transform.rotation = PostRotation;
        SeenBlocks = SeenDodges = SeenAttacks = 0;
        Meditating = meditatesAtPost;
        Celebrating = celebrates != CelebrationPose.None;
        StateMachine.ChangeState(IdleState);
        if (IsRanged && Mode != ArcherMode.RangedCombat)
        {
            Mode = ArcherMode.RangedCombat;
            ShowDagger(false);
        }
    }

    private void WatchTarget()
    {
        PlayerMovement target = Perception.TargetMovement;
        if (target == _watched || data.bossStyle != BossStyle.Commander) return;
        if (_watched != null) _watched.StateChanged -= WatchPlayer;
        _watched = target;
        if (_watched != null) _watched.StateChanged += WatchPlayer;
    }

    /// <summary>The Commander keeps count of what the player does while fighting it.</summary>
    private void WatchPlayer(PlayerState state)
    {
        if (!IsEngaged || _watched == null || Perception.Distance > 6f) return;
        if (state == _watched.BlockState) SeenBlocks++;
        else if (state == _watched.DodgeState) SeenDodges++;
        else if (state is PlayerAttackState) SeenAttacks++;
    }

    private void CountState(EnemyState state)
    {
        if (state == BlockState) Blocks++;
        else if (state == DodgeState) Dodges++;
        else if (state == HitState) Staggers++;
    }

    /// <summary>Its zone and its posts (an enemy placed at runtime: the tests, a spawner).</summary>
    public void SetZone(EnemyZone enemyZone, Transform[] posts = null)
    {
        zone = enemyZone;
        if (posts != null) archerPosts = posts;
    }

    /// <summary>Wires the enemy (EnemySetup and the area builder).</summary>
    public void Configure(EnemyData enemyData, EnemyZone enemyZone, Transform[] posts, Arrow[] arrows, Transform muzzle)
    {
        data = enemyData;
        zone = enemyZone;
        archerPosts = posts ?? new Transform[0];
        quiver = arrows ?? new Arrow[0];
        bowMuzzle = muzzle;
    }

    /// <summary>Wires its weapon models (EnemySetup): the one in its hand and the archer's dagger.</summary>
    public void ConfigureWeapons(GameObject held, GameObject daggerModel)
    {
        heldWeapon = held;
        dagger = daggerModel;
    }
}

/// <summary>How an enemy waits at its post celebrating (2026-11-29, the capital's troops after their victory).</summary>
public enum CelebrationPose { None, Sitting, Drunk }
