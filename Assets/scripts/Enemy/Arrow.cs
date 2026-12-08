using UnityEngine;

/// <summary>
/// An archer's arrow (GDD §12: 10 damage per arrow). Flies straight at its speed with a little gravity,
/// checked by a ray each frame along its path (no tunneling at speed): the first collider it meets on the
/// target or blocking layers ends it, and a living IDamageable there takes its damage. It stays a moment
/// where it hit and is deactivated: its archer's quiver reuses it (pooled, D6). No allocations.
/// </summary>
public class Arrow : MonoBehaviour
{
    [Tooltip("Downward acceleration (m/s²): a flat, fast shot.")]
    [SerializeField] private float gravity = 3f;
    [Tooltip("Seconds it stays stuck where it hit before returning to the quiver.")]
    [SerializeField] private float stuckTime = 1.5f;
    [Tooltip("Seconds it stays in a body it struck, moving with it (2026-12-01).")]
    [SerializeField] private float stuckInBodyTime = 5f;
    [Tooltip("How deep (m) its head goes into a body.")]
    [SerializeField] private float bodyDepth = 0.12f;
    [Tooltip("Longest flight (s).")]
    [SerializeField] private float maxFlightTime = 3f;
    [Tooltip("Length (m) from the head (the pivot) to the nock: a Japanese ya is long, about 0.95 m.")]
    [SerializeField] private float length = 0.95f;

    /// <summary>Gravity (m/s²) the flight falls by (the archer aims above the target to make up for it).</summary>
    public float Gravity => gravity;

    // On the string (2026-11-29, Axel: "los arqueros se ven demasiado mal"): from the draw to the release the arrow
    // rests on the bow, its nock in the drawing hand and its shaft through the bow; the release looses it from there
    private Transform _nockHand, _rest;
    private bool _nocked;

    /// <summary>On the string, not yet loosed.</summary>
    public bool Nocked => _nocked;

    private Vector3 _velocity;
    private int _damage;
    private LayerMask _mask;
    private Transform _owner;
    private float _launched, _stuckAt, _stuckFor;
    private bool _flying;

    // (2026-12-01, Axel: "que una vez que te disparen los arqueros las flechas se queden contigo pegadas y después
    // desaparezcan") the bone it is stuck in and its pose there, kept each frame after the animation
    private Transform _stuckIn;
    private Vector3 _stuckPosition;
    private Quaternion _stuckRotation;

    private static readonly HumanBodyBones[] StickBones =
    {
        HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck,
        HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm,
        HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg,
        HumanBodyBones.RightLowerLeg,
    };

    /// <summary>Fires when the arrow strikes something living (tests).</summary>
    public event System.Action<IDamageable> OnHit;

    /// <summary>In the air.</summary>
    public bool Flying => _flying;

    /// <summary>
    /// Puts the arrow on the string: each frame after the animation its nock follows <paramref name="hand"/> and its
    /// shaft points through <paramref name="rest"/> (where it lies on the bow), so it draws back with the hand.
    /// </summary>
    public void Nock(Transform hand, Transform rest)
    {
        _nockHand = hand;
        _rest = rest;
        _nocked = hand != null && rest != null;
        _flying = false;
        if (_nocked) { gameObject.SetActive(true); Place(); }
    }

    /// <summary>The shot was called off (a hit, a lost target): the arrow goes back to the quiver.</summary>
    public void Unnock()
    {
        if (!_nocked) return;
        _nocked = false;
        gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (_nocked) Place();
        else if (_stuckIn != null) transform.SetPositionAndRotation(_stuckIn.TransformPoint(_stuckPosition), _stuckIn.rotation * _stuckRotation);
    }

    /// <summary>Sticks in the bone of <paramref name="body"/> closest to where it struck (the body itself without a humanoid).</summary>
    private void StickIn(Component body, Vector3 point, Vector3 along)
    {
        transform.SetPositionAndRotation(point + along * bodyDepth, Quaternion.LookRotation(along));
        Transform bone = body.transform;
        Animator animator = body.GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            float best = float.MaxValue;
            foreach (HumanBodyBones b in StickBones)
            {
                Transform t = animator.GetBoneTransform(b);
                if (t == null) continue;
                float d = (t.position - point).sqrMagnitude;
                if (d < best) { best = d; bone = t; }
            }
        }
        _stuckIn = bone;
        _stuckPosition = bone.InverseTransformPoint(transform.position);
        _stuckRotation = Quaternion.Inverse(bone.rotation) * transform.rotation;
        _stuckFor = stuckInBodyTime;
    }

    private void Place()
    {
        if (_nockHand == null || _rest == null) return;
        Vector3 nock = _nockHand.position;
        Vector3 along = _rest.position - nock;
        if (along.sqrMagnitude < 1e-6f) return;
        along.Normalize();
        transform.SetPositionAndRotation(nock + along * length, Quaternion.LookRotation(along));
    }

    /// <summary>Shoots from where it is toward <paramref name="direction"/>.</summary>
    public void Launch(Vector3 direction, float speed, int damage, LayerMask mask, Transform owner)
    {
        _nocked = false;
        _velocity = direction.normalized * speed;
        _damage = damage;
        _mask = mask;
        _owner = owner;
        _launched = Time.time;
        _flying = true;
        _stuckIn = null;
        _stuckFor = stuckTime;
        transform.rotation = Quaternion.LookRotation(_velocity);
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (_nocked) return;
        float dt = Time.deltaTime;
        if (!_flying)
        {
            if (Time.time - _stuckAt > _stuckFor || (_stuckIn == null && _stuckFor > stuckTime)) gameObject.SetActive(false);
            return;
        }
        if (Time.time - _launched > maxFlightTime) { gameObject.SetActive(false); _flying = false; return; }

        _velocity += Vector3.down * (gravity * dt);
        Vector3 step = _velocity * dt;
        float length = step.magnitude;
        if (length > 0f && Physics.Raycast(transform.position, step / length, out RaycastHit hit, length, _mask, QueryTriggerInteraction.Ignore) &&
            (_owner == null || !hit.collider.transform.IsChildOf(_owner)))
        {
            transform.position = hit.point;
            _flying = false;
            _stuckAt = Time.time;
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null && !target.IsDead)
            {
                HitResult result = target.TakeDamage(_damage, _owner != null ? _owner.position : hit.point - step);
                if (result == HitResult.Taken && target is Component body) StickIn(body, hit.point, step / length); // a guarded one falls
                OnHit?.Invoke(target);
                CombatEvents.RaiseHit(_owner, target, StrikeKind.Arrow, false, hit.point, _damage, result);
            }
            else CombatEvents.RaiseHit(_owner, null, StrikeKind.Arrow, false, hit.point, _damage, HitResult.Ignored); // into the world
            return;
        }
        transform.position += step;
        transform.rotation = Quaternion.LookRotation(_velocity);
    }

    private void OnDisable() { _flying = false; _nocked = false; _stuckIn = null; }
}
