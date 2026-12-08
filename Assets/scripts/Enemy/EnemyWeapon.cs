using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The blade (or club) of a melee enemy and its strike (P40). Hits are not "two colliders touching": only
/// while the attack's measured active window is open (EnemyAttackState opens and closes it), the blade's
/// path this frame — a capsule from its grip to its tip, also swept from where it was the frame before — is
/// checked against the target layers; every IDamageable in it takes the attack's damage once per attack,
/// and never through a wall: nothing solid (Ground, Obstacle) may stand between the enemy's chest and the
/// point struck. The blade is a pair of points under the hand bone, set by EnemySetup on the prefab. An unarmed
/// blow (the raider, P53) sweeps the fist or the foot of the attack instead, along its path, as the player's do.
/// Runs in LateUpdate, on the final pose of the frame. No allocations.
/// </summary>
public class EnemyWeapon : MonoBehaviour
{
    [Tooltip("Where the grip and the tip of the weapon are (children of the hand bone).")]
    [SerializeField] private Transform grip, tip;
    [Tooltip("Radius (m) of the blade's sweep.")]
    [SerializeField] private float radius = 0.08f;
    [SerializeField] private LayerMask targetLayers;
    [SerializeField] private LayerMask blockingLayers;

    private readonly Collider[] _buffer = new Collider[8];
    private readonly List<IDamageable> _struck = new List<IDamageable>(4);
    private Vector3 _lastGrip, _lastTip;
    private bool _active, _hasLast;
    private int _damage;
    private Transform _owner;
    private StrikeKind _kind = StrikeKind.Blade, _strikeKind = StrikeKind.Blade;
    private bool _heavy;
    // An unarmed blow (P53): the fist or the foot sweeps, as the player's (a sphere along the bone's path)
    private Animator _animator;
    private Transform _limb;
    private Vector3 _lastLimb;

    /// <summary>Radius (m) of the fist's and the foot's sweep (the player's: CombatTimings).</summary>
    private const float FistRadius = 0.12f, FootRadius = 0.15f;

    /// <summary>Fires for every hit: what was struck, how much, where.</summary>
    public event System.Action<IDamageable, int, Vector3> OnHit;

    /// <summary>The window is open (tests).</summary>
    public bool IsActive => _active;

    /// <summary>Targets the current (or last) strike reached (struck, guarded or dodged).</summary>
    public int StrikeHits => _struck.Count;

    /// <summary>What its weapon strikes with (the feedback's sound): a katana or a kanabo.</summary>
    public StrikeKind Kind => _kind;

    /// <summary>The limb of the current unarmed blow (null: the weapon strikes, tests).</summary>
    public Transform Limb => _limb;

    /// <summary>What a blow with <paramref name="limb"/> is: a kick if a foot strikes, a punch otherwise.</summary>
    public static StrikeKind LimbKind(HumanBodyBones limb) =>
        limb == HumanBodyBones.LeftFoot || limb == HumanBodyBones.RightFoot || limb == HumanBodyBones.LeftToes || limb == HumanBodyBones.RightToes
            ? StrikeKind.Kick : StrikeKind.Punch;

    public Transform Grip => grip;
    public Transform Tip => tip;

    private Enemy _enemy;
    private Transform _held, _handR, _handL, _chest, _hips, _head, _base, _tip;
    private Quaternion _gripRotation;
    private float _twoHanded, _lead;

    /// <summary>How much the weapon follows both hands now (P44, tests).</summary>
    public float TwoHanded => _twoHanded;

    private void Start()
    {
        _held = _enemy != null && _enemy.HeldWeapon != null ? _enemy.HeldWeapon.transform : null;
        if (_held != null) _gripRotation = _held.localRotation;
        Animator animator = _enemy != null && _enemy.Anim != null ? _enemy.Anim.Animator : GetComponentInChildren<Animator>();
        _animator = animator;
        if (animator != null && animator.isHuman)
        {
            _handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            _handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _chest = HandGrip.ChestOf(animator);
            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (_held != null)
            {
                _base = _held.Find("Base");
                _tip = _held.Find("Punta");
                _fistR = new FistGrip(animator, true);
                _fistL = new FistGrip(animator, false);
                _seat = new LeftHandSeat(animator);
            }
        }
    }

    // The hands closed round the handle (2026-11-30): the right one always, the left one as much as both hands hold it
    private FistGrip _fistR, _fistL;
    private LeftHandSeat _seat;

    /// <summary>
    /// Both hands on the weapon (P44): during a two-handed blow (EnemyAttack.twoHanded) and while the guard of the
    /// katana or the kanabo holds it (its stance layer), eased; the right hand alone otherwise.
    /// </summary>
    private void AimHeld()
    {
        if (_held == null || _enemy == null || _enemy.Data == null) return;
        EnemyAttack attack = _enemy.StateMachine?.CurrentState == _enemy.AttackState ? _enemy.AttackState.Attack : null;
        bool twoHandedGuard = _enemy.Data.stance == EnemyStance.Katana || _enemy.Data.stance == EnemyStance.Kanabo;
        float target = attack != null ? (attack.twoHanded ? 1f : 0f) : twoHandedGuard ? _enemy.Anim.StanceWeight : 0f;
        _twoHanded = Mathf.MoveTowards(_twoHanded, target, Time.deltaTime / 0.08f);
        // A blow keeps the side measured for its clip; the guard chooses it away from the chest
        bool blow = attack != null && attack.twoHanded;
        if (blow) _lead = attack.leftLeads ? -1f : 1f;
        else if (_twoHanded <= 0f) _lead = 0f; // a new two-handed hold chooses its side again
        HandGrip.AimTwoHanded(_held, _handR, _handL, _chest, _gripRotation, _twoHanded, ref _lead, blow);
        HandGrip.ClearBody(_held, _base, _tip, _chest, _hips, _head, transform.forward, 1f);
        _seat?.Apply(_held, _twoHanded, _lead);
        _fistR?.Apply(1f);
        _fistL?.Apply(_twoHanded);
    }

    private void Awake()
    {
        _owner = transform;
        // The feedback's sound: the heavy warrior swings a kanabo, the others a katana
        var enemy = GetComponent<Enemy>();
        _enemy = enemy;
        if (enemy != null && enemy.Data != null && enemy.Data.kind == EnemyKind.Heavy) _kind = StrikeKind.Club;
        if (targetLayers.value == 0) targetLayers = LayerMask.GetMask("Player");
        if (blockingLayers.value == 0) blockingLayers = LayerMask.GetMask("Ground", "Obstacle");
    }

    /// <summary>Wires the blade (EnemySetup).</summary>
    public void Configure(Transform gripPoint, Transform tipPoint, float bladeRadius)
    {
        grip = gripPoint;
        tip = tipPoint;
        radius = bladeRadius;
    }

    /// <summary>
    /// Opens the strike window: the attack's damage, its targets struck at most once. A charge
    /// (<paramref name="body"/>) strikes with the front of the body instead of the weapon; an unarmed blow with the
    /// fist or the foot <paramref name="limb"/> (P53; LastBone: the weapon).
    /// </summary>
    public void BeginStrike(int damage, bool body = false, bool heavy = false, HumanBodyBones limb = HumanBodyBones.LastBone)
    {
        _damage = damage;
        _heavy = heavy;
        _struck.Clear();
        _active = true;
        _hasLast = false;
        _body = body;
        if (_animator == null) _animator = _enemy != null && _enemy.Anim != null ? _enemy.Anim.Animator : GetComponentInChildren<Animator>();
        _limb = !body && limb != HumanBodyBones.LastBone && _animator != null && _animator.isHuman ? _animator.GetBoneTransform(limb) : null;
        _strikeKind = body ? StrikeKind.Charge : _limb != null ? LimbKind(limb) : _kind;
    }

    private bool _body;

    /// <summary>Height (m, unscaled) of the shoulder line a charge strikes with, and how far ahead of the body's axis.</summary>
    private const float ChargeLow = 0.9f, ChargeHigh = 1.5f, ChargeAhead = 0.35f, ChargeRadius = 0.4f;

    /// <summary>Closes the strike window.</summary>
    public void EndStrike() => _active = false;

    private void LateUpdate()
    {
        if (_enemy != null && !_enemy.IsDead) AimHeld();
        if (!_active) return;
        if (_body)
        {
            float s = _owner.lossyScale.y;
            Vector3 front = _owner.position + _owner.forward * (ChargeAhead * s);
            float keep = radius;
            radius = ChargeRadius * s;
            Sweep(front + Vector3.up * (ChargeLow * s), front + Vector3.up * (ChargeHigh * s));
            radius = keep;
            return;
        }
        if (_limb != null)
        {
            Vector3 p = _limb.position;
            float keep = radius;
            radius = (_strikeKind == StrikeKind.Kick ? FootRadius : FistRadius) * _owner.lossyScale.y;
            Sweep(_hasLast ? _lastLimb : p, p);
            radius = keep;
            _lastLimb = p;
            _hasLast = true;
            return;
        }
        if (grip == null || tip == null) return;
        Vector3 g = grip.position, t = tip.position;
        Sweep(g, t);
        // The path between frames: a fast swing would pass a target in between
        if (_hasLast)
        {
            Sweep(Vector3.Lerp(_lastGrip, g, 0.5f), Vector3.Lerp(_lastTip, t, 0.5f));
            Sweep(_lastTip, t);
        }
        _lastGrip = g;
        _lastTip = t;
        _hasLast = true;
    }

    private void Sweep(Vector3 a, Vector3 b)
    {
        // Every blow reaches CombatFeel.hitReach past the blade, the fist or the body (2026-12-01)
        int count = Physics.OverlapCapsuleNonAlloc(a, b, radius + CombatFeel.Active.hitReach, _buffer, targetLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = _buffer[i];
            if (col.transform.IsChildOf(_owner)) continue;
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target == null || target.IsDead || _struck.Contains(target)) continue;
            Vector3 point = col.ClosestPoint(b);
            // Never through a wall: the target's side facing the attacker must be in the open (a two-handed cut's
            // tip goes through the body and can end in a wall behind it, P44). Its bounds, not ClosestPoint: the
            // player's body is a CharacterController, which ClosestPoint does not support
            if (!ClearPath(col.bounds.ClosestPoint(Chest))) continue;
            _struck.Add(target);
            // A blade or a club can be parried by a guard raised just in time (P44); a charge cannot
            HitResult result = target.TakeDamage(_damage, _owner.position, !_body);
            if (result == HitResult.Ignored) continue; // dodged: the blade passes through
            OnHit?.Invoke(target, _damage, point);
            CombatEvents.RaiseHit(_owner, target, _strikeKind, _heavy, point, _damage, result);
            if (result == HitResult.Parried)
            {
                // Deflected: the strike is over and the attacker staggers, open to the counter
                _active = false;
                if (_enemy != null) _enemy.OnParried(target is Component c ? c.transform.position : point);
                return;
            }
        }
    }

    private Vector3 Chest => _owner.position + Vector3.up * 1.3f;

    /// <summary>Nothing solid between the owner's chest and <paramref name="point"/>.</summary>
    public bool ClearPath(Vector3 point)
    {
        Vector3 chest = Chest;
        Vector3 d = point - chest;
        float length = d.magnitude;
        return length < 0.05f || !Physics.Raycast(chest, d / length, length - 0.02f, blockingLayers, QueryTriggerInteraction.Ignore);
    }
}
