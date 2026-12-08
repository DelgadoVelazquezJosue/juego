using UnityEngine;

/// <summary>
/// Manages the player's equipped weapon and routes damage values to the Hitbox.
///
/// Responsibilities:
///  - Holds the currently equipped WeaponData asset.
///  - Shows it in the right hand (its held prefab at the fist's grip frame, HandGrip) and exposes the
///    blade's Base and Punta, which the armed attacks sweep (decision P42).
///  - Drops the weapon it held as a pickup when another one is picked up (GDD §5.10: one at a time).
///  - Fires OnWeaponChanged so HUD / animation systems can react.
///
/// Adheres to SRP and OCP: swapping a weapon requires only a WeaponData asset swap,
/// no code changes needed.
/// </summary>
[RequireComponent(typeof(Hitbox))]
[DefaultExecutionOrder(-50)] // after the animation and the motor, before PlayerAnimator sweeps the blade
public class WeaponHolder : MonoBehaviour
{
    // ─── Inspector ────────────────────────────────────────────────────────────────
    [Header("Starting Weapon")]
    [Tooltip("Default weapon equipped at game start. Can be null (unarmed).")]
    [SerializeField] private WeaponData startingWeapon;

    // ─── Events ───────────────────────────────────────────────────────────────────
    /// <summary>Fires whenever the active weapon changes. Arg: new WeaponData (may be null).</summary>
    public event System.Action<WeaponData> OnWeaponChanged;

    // ─── Runtime State ────────────────────────────────────────────────────────────
    public WeaponData CurrentWeapon { get; private set; }

    /// <summary>The weapon's model in the hand (null: unarmed).</summary>
    public Transform Held { get; private set; }

    /// <summary>Where the weapon's striking part starts and ends (null: unarmed).</summary>
    public Transform Base { get; private set; }
    public Transform Tip { get; private set; }

    // ─── Cached References ────────────────────────────────────────────────────────
    private Hitbox _hitbox;
    private Animator _animator;
    private float _defaultRadius;
    private Transform _handR, _handL, _chest;
    private Quaternion _gripRotation;
    private float _lead;

    /// <summary>
    /// How much the weapon follows both hands (P44: 0 = the right hand's grip, 1 = the line from the left hand
    /// through the right one). PlayerAnimator sets it: the two-handed blows and the guards of the katana and the kanabo.
    /// </summary>
    public float TwoHanded { get; set; }

    /// <summary>The side a blow keeps (+1: past the right hand, −1: past the left one; 0: chosen away from the chest, the guards).</summary>
    public float FixedLead { get; set; }

    /// <summary>
    /// The weapon is put away (2026-11-28, out of combat: PlayerMovement.InCombat): a short one hangs at the left hip, its
    /// blade back and down like a katana in its obi; a long one (yari, kanabo) is slung across the back.
    /// </summary>
    public bool Sheathed { get; set; }

    /// <summary>Longest striking part (m, base to tip) still worn at the hip; longer ones go on the back.</summary>
    public const float HipMaxLength = 1.2f;

    private Transform _hips, _head;

    // The hands closed round the handle (2026-11-30): the right one while the weapon is in it, the left one as much as
    // both hands hold it
    private FistGrip _fistR, _fistL;
    private LeftHandSeat _seat;
    private float _fistRWeight, _fistLWeight;

    /// <summary>How closed round the handle each hand is now (0–1, tests).</summary>
    public float FistRight => _fistRWeight;
    public float FistLeft => _fistLWeight;

    // The weapon's turn in the fist when the left hand last held it, how much it held, and last frame's hold
    private Quaternion _twoHandedTurn = Quaternion.identity;
    private float _letGoFrom, _lastTwoHanded;

    /// <summary>The side the blade runs past (+1 the right hand, −1 the left, 0 none) and how far the left fist missed its seat (tests).</summary>
    public float Lead => _lead;
    public float SeatMiss => _seat != null ? _seat.LastMiss : -1f;
    public bool SeatValid => _seat != null && _seat.Valid;

    /// <summary>
    /// How much the weapon in the hand is carried low (2026-11-29, Axel: "las animaciones de combate con las armas se
    /// rompen cuando tienes el arma sin golpear y cuando brincas con las armas puestas"): 0 = the grip the clip gives,
    /// 1 = the blade lowered in front and to the right, its tip toward the ground (the way a swordsman carries a drawn
    /// katana between cuts, sagetō). The locomotion, jump and fall clips are unarmed: their hand swing put the blade
    /// through the legs and the body. PlayerAnimator sets it: 1 with the weapon drawn and no blow, guard or stance.
    /// </summary>
    public float Carry { get; set; }

    // The sheath (2026-11-29, Axel: "la katana flota cuando cuelgas de las cornisas"): the weapon put away was still the
    // right hand's child, placed each frame before the ledge grip, the torso's lean and the hurt reactions turned the
    // hand: they carried it off the body. And its offset stayed in the hand once drawn again. Put away it is now the
    // hips' (a short one) or the chest's (a long one, across the back) child at a fixed pose in that bone's frame, the
    // way a sheath is tied to the obi: it follows the body in every animation and no later bone work moves it.
    private Transform _socket;
    private Vector3 _socketPosition, _gripPosition, _gripScale;
    private Quaternion _socketRotation;
    private float _sheathed;   // 0 = in the hand, 1 = at its place on the body (eased between: drawing and sheathing)
    // The body's frame (right, up, forward) in the hips' and the chest's space, from the model's rest pose
    private Vector3 _hipsRight, _hipsUp, _hipsForward, _chestRight, _chestUp, _chestForward, _hipsAt, _chestAt;

    /// <summary>How far (m) the weapon bows out from the chest halfway through drawing or sheathing.</summary>
    private const float DrawBow = 0.35f;

    /// <summary>Seconds drawing or sheathing takes.</summary>
    public const float SheathTime = 0.22f;


    // ─── Lifecycle ───────────────────────────────────────────────────────────────

    private void Awake()
    {
        _hitbox = GetComponent<Hitbox>();
        _animator = GetComponentInChildren<Animator>();
        if (_hitbox != null) _defaultRadius = _hitbox.Radius;
        if (_animator != null && _animator.isHuman)
        {
            _handR = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            _handL = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _chest = HandGrip.ChestOf(_animator);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _fistR = new FistGrip(_animator, true);
            _fistL = new FistGrip(_animator, false);
            _seat = new LeftHandSeat(_animator);
            // The rest pose (before the Animator's first pass): the body's frame is the root's
            if (_hips != null && _chest != null)
            {
                Quaternion toHips = Quaternion.Inverse(_hips.rotation), toChest = Quaternion.Inverse(_chest.rotation);
                _hipsRight = toHips * transform.right; _hipsUp = toHips * transform.up; _hipsForward = toHips * transform.forward;
                _chestRight = toChest * transform.right; _chestUp = toChest * transform.up; _chestForward = toChest * transform.forward;
                // At the left hip, and across the back, measured from the hips in the body's frame
                _hipsAt = _hips.InverseTransformPoint(_hips.position - transform.right * 0.22f + transform.forward * 0.08f - transform.up * 0.03f);
                _chestAt = _chest.InverseTransformPoint(_hips.position + transform.up * 0.55f - transform.forward * 0.3f + transform.right * 0.25f);
            }
        }
    }

    /// <summary>
    /// On the final pose: the weapon in the right hand's grip, turned toward both hands as much as asked, or carried
    /// low; put away, at its place on the body; drawing or sheathing, eased from one to the other.
    /// </summary>
    private void LateUpdate()
    {
        CloseHands();
        if (Held == null) return;
        _sheathed = Mathf.MoveTowards(_sheathed, Sheathed && _socket != null ? 1f : 0f, Time.deltaTime / SheathTime);
        if (_sheathed >= 1f)
        {
            if (Held.parent != _socket) AttachTo(_socket, _socketPosition, _socketRotation, _socket.lossyScale.x);
            // (2026-12-01) at its place, clear of the body as the body moves (the yari across the back went into the
            // hip): from the place's own pose every frame, so the correction never adds up
            Held.localPosition = _socketPosition;
            Held.localRotation = _socketRotation;
            HandGrip.ClearBody(Held, Base, Tip, _chest, _hips, _head, transform.forward, 1f);
            return;
        }
        if (Held.parent != _handR) AttachTo(_handR, _gripPosition, _gripRotation, -1f);
        // (2026-12-01) back in the fist every frame: the way to or from the body moved it last frame, and that drift
        // added up (the weapon ended up to 1.2 m from the hand that held it). AimTwoHanded resets its turn the same way.
        Held.localPosition = _gripPosition;
        if (FixedLead != 0f) _lead = FixedLead;
        else if (TwoHanded <= 0f) _lead = 0f; // a new two-handed hold chooses its side again
        if (TwoHanded < _lastTwoHanded && TwoHanded > 0f)
        {
            // (2026-12-01) letting go of the left hand: the weapon keeps the turn it had in the fist and eases back to the
            // one-handed grip. Aimed along the new pose's hands (a one-handed blow's left hand is anywhere) it swept
            // through the chest at the blow's start (the kanabo's heavy blow 7 cm in, the yari's 6.5)
            Held.localRotation = Quaternion.Slerp(_gripRotation, _twoHandedTurn, TwoHanded / Mathf.Max(0.001f, _letGoFrom));
        }
        else
        {
            HandGrip.AimTwoHanded(Held, _handR, _handL, _chest, _gripRotation, TwoHanded, ref _lead, FixedLead != 0f);
            _twoHandedTurn = Held.localRotation;
            _letGoFrom = TwoHanded;
        }
        _lastTwoHanded = TwoHanded;
        if (Carry > 0f && Base != null && Tip != null) CarryLow(Mathf.Clamp01(Carry));
        HandGrip.ClearBody(Held, Base, Tip, _chest, _hips, _head, transform.forward, 1f - _sheathed);
        // (2026-12-01) the left fist on the handle, behind the right one, once the weapon's line is final
        _seat?.Apply(Held, TwoHanded * (1f - _sheathed), _lead);
        if (_sheathed > 0f && _socket != null)
        {
            float w = Mathf.SmoothStep(0f, 1f, _sheathed);
            // (2026-12-01) on its way it goes round the body, not through it: the straight line from the back or the
            // hip to the hand crossed the chest; it bows out from the chest, most halfway
            Vector3 from = Held.position, to = _socket.TransformPoint(_socketPosition);
            Vector3 middle = (from + to) * 0.5f;
            Vector3 outward = _chest != null ? Vector3.ProjectOnPlane(middle - _chest.position, transform.up) : transform.forward;
            if (outward.sqrMagnitude < 0.0001f) outward = transform.forward;
            Vector3 bow = outward.normalized * (DrawBow * Mathf.Sin(Mathf.PI * w));
            Held.SetPositionAndRotation(Vector3.Lerp(from, to, w) + bow, Quaternion.Slerp(Held.rotation, _socket.rotation * _socketRotation, w));
            // and on its way, clear of the body too
            HandGrip.ClearBody(Held, Base, Tip, _chest, _hips, _head, transform.forward, 1f);
        }
    }

    /// <summary>
    /// The fingers round the handle: the right hand while the weapon is in it (not put away), the left one as much as
    /// both hands hold it; eased (a fist does not snap shut).
    /// </summary>
    private void CloseHands()
    {
        bool inHand = Held != null && !(Sheathed && _sheathed >= 1f);
        float step = Time.deltaTime / FistTime;
        _fistRWeight = Mathf.MoveTowards(_fistRWeight, inHand ? 1f : 0f, step);
        _fistLWeight = Mathf.MoveTowards(_fistLWeight, inHand ? Mathf.Clamp01(TwoHanded) : 0f, step);
        _fistR?.Apply(_fistRWeight);
        _fistL?.Apply(_fistLWeight);
    }

    /// <summary>Seconds a hand takes to close round the handle or to open.</summary>
    private const float FistTime = 0.12f;

    /// <summary>Parents the weapon to <paramref name="parent"/> at a local pose (parent scale 0 or less: the grip's own scale).</summary>
    private void AttachTo(Transform parent, Vector3 position, Quaternion rotation, float parentScale)
    {
        Held.SetParent(parent, false);
        Held.localPosition = position;
        Held.localRotation = rotation;
        Held.localScale = parentScale > 0f ? Vector3.one * (HeldWorldScale / Mathf.Max(0.0001f, parentScale)) : _gripScale;
    }

    /// <summary>The weapon's world size (its scale in the hand times the hand's).</summary>
    private float HeldWorldScale => _gripScale.x * (_handR != null ? _handR.lossyScale.x : 1f);

    /// <summary>
    /// The blade lowered (Carry): the grip stays in the hand, the blade turns to point forward, down and out to the
    /// right of the body, its edge down. Only the weapon turns about the fist: the arm keeps its clip.
    /// </summary>
    private void CarryLow(float weight)
    {
        Vector3 up = transform.up, right = transform.right, forward = transform.forward;
        Vector3 along = (forward * 0.62f - up * 0.62f + right * 0.48f).normalized;
        Quaternion wanted = Quaternion.LookRotation(along, -forward) * Quaternion.Inverse(BladeFrame());
        Vector3 grip = Held.position;
        Held.rotation = Quaternion.Slerp(Held.rotation, wanted, Mathf.SmoothStep(0f, 1f, weight));
        Held.position = grip;
    }

    /// <summary>The blade's axis (Base to Tip) as a rotation in the weapon's frame, with a fixed side.</summary>
    private Quaternion BladeFrame()
    {
        Vector3 bladeLocal = Tip.localPosition - Base.localPosition;
        Vector3 sideLocal = Vector3.Cross(bladeLocal, Vector3.up).sqrMagnitude > 0.0001f ? Vector3.up : Vector3.forward;
        return Quaternion.LookRotation(bladeLocal, sideLocal);
    }

    /// <summary>The weapon is at its place on the body (not in the hand, not on its way).</summary>
    public bool IsPutAway => Held != null && _sheathed >= 1f;

    /// <summary>How far along the way to its place on the body the weapon is (0 in the hand, 1 put away).</summary>
    public float SheathProgress => _sheathed;

    private void Start()
    {
        if (startingWeapon != null)
            Equip(startingWeapon);
    }

    // ─── Public API ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Equips a new weapon and updates the Hitbox accordingly.
    /// Passing null represents unarmed (bare-hand values applied).
    /// </summary>
    public void Equip(WeaponData newWeapon)
    {
        CurrentWeapon = newWeapon;

        // Update hitbox radius if the weapon specifies one
        if (_hitbox != null)
            _hitbox.SetRadius(newWeapon != null && newWeapon.HitboxRadius > 0f ? newWeapon.HitboxRadius : _defaultRadius);

        ShowHeld(newWeapon);
        OnWeaponChanged?.Invoke(CurrentWeapon);
    }

    /// <summary>
    /// Leaves the current weapon on the ground at <paramref name="position"/> (a WeaponPickup another press of
    /// E can take back) and goes unarmed. Returns the pickup, or null if nothing was held.
    /// </summary>
    public WeaponPickup Drop(Vector3 position, Quaternion rotation)
    {
        WeaponData dropped = CurrentWeapon;
        if (dropped == null) return null;
        Equip(null);
        return WeaponPickup.Spawn(dropped, position, rotation);
    }

    /// <summary>
    /// Returns the correct damage for the current weapon and attack type.
    /// Falls back to bare-hand values if no weapon is equipped (GDD §5.11: punch 10, kick 20).
    /// </summary>
    public int GetLightDamage()  => CurrentWeapon != null ? CurrentWeapon.LightAttackDamage : 10;
    public int GetHeavyDamage()  => CurrentWeapon != null ? CurrentWeapon.HeavyAttackDamage : 20;
    public float GetKnockback()  => CurrentWeapon != null ? CurrentWeapon.KnockbackForce    : 3f;

    /// <summary>The light chain of the current weapon (empty: unarmed).</summary>
    public WeaponAttack[] LightAttacks => CurrentWeapon != null ? CurrentWeapon.LightAttacks : System.Array.Empty<WeaponAttack>();

    // ─── Model in the hand ───────────────────────────────────────────────────────

    private void ShowHeld(WeaponData weapon)
    {
        if (Held != null) Destroy(Held.gameObject);
        Held = Base = Tip = null;
        if (weapon == null || weapon.HeldPrefab == null || _animator == null) return;
        Transform held = Instantiate(weapon.HeldPrefab).transform;
        held.name = weapon.HeldPrefab.name;
        foreach (Collider c in held.GetComponentsInChildren<Collider>()) Destroy(c);
        if (!HandGrip.Hold(held, _animator, true))
        {
            Destroy(held.gameObject);
            return;
        }
        SetLayer(held, gameObject.layer);
        _gripRotation = held.localRotation;
        _gripPosition = held.localPosition;
        _gripScale = held.localScale;
        Held = held;
        Base = held.Find("Base");
        Tip = held.Find("Punta");
        _sheathed = 0f;
        PlanSheath();
    }

    /// <summary>
    /// The weapon's pose at its place on the body, in its bone's frame (from the rest pose): a short one at the left hip,
    /// the hilt forward and the blade down, back and out, clear of the cape (2026-11-28); a long one (yari, kanabo)
    /// across the back, from the right shoulder down to the left hip. Base (where the striking part starts) sits at the
    /// place; the weapon keeps its world size.
    /// </summary>
    private void PlanSheath()
    {
        _socket = null;
        if (Held == null || Base == null || Tip == null || _hips == null || _chest == null) return;
        Vector3 bladeLocal = Tip.localPosition - Base.localPosition;
        float length = Vector3.Scale(bladeLocal, Held.lossyScale).magnitude;
        bool hip = length <= HipMaxLength;
        Transform bone = hip ? _hips : _chest;
        Vector3 right = hip ? _hipsRight : _chestRight, up = hip ? _hipsUp : _chestUp, forward = hip ? _hipsForward : _chestForward;
        Vector3 along = hip ? (-forward * 0.55f - up * 0.72f - right * 0.42f).normalized : (-up * 0.75f - right * 0.62f).normalized;
        Vector3 edge = hip ? up : -forward;
        _socketRotation = Quaternion.LookRotation(along, edge) * Quaternion.Inverse(BladeFrame());
        // In the bone's frame the weapon's scale is its world size over the bone's: Base's offset scales with it
        float scale = HeldWorldScale / Mathf.Max(0.0001f, bone.lossyScale.x);
        _socketPosition = (hip ? _hipsAt : _chestAt) - _socketRotation * (Base.localPosition * scale);
        _socket = bone;
    }

    private static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayer(child, layer);
    }
}
