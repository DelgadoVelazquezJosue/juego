using System.Collections.Generic;
using UnityEngine;

// ────────────────────────────────────────────────────────────────────────────────
// PlayerAttackState (light and heavy attacks)
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// An unarmed attack (decision P37): a clip played through its measured phases (AttackData) — the
/// anticipation, the strike and the recovery — instead of a fixed time. The state follows the clip's
/// progress (ICombatAnimation), so a hit stop, which freezes the animation, also holds the state.
///
/// On Enter it picks the direction of the strike: toward the nearest target in front of the input (or of
/// the facing), within reach of a short step. Until the end of the strike the body turns toward it and
/// closes the distance so the limb arrives there at full extension (the clip's own step, if it has
/// one, is root motion the motor applies, scaled so the body does not walk into the target). During the strike
/// the striking limb's bone sweeps for targets every frame (Hitbox.Sweep): a hit is real contact, once
/// per target and attack, and freezes the attacker for a moment (hit stop). Attack presses are buffered
/// from the start and fire when the chain window opens; moving, dodging or blocking only interrupt the
/// recovery, once the limb is back.
/// With a weapon in the hand (WeaponHolder, P42) the attacks are the weapon's own (WeaponData: its light
/// chain and its heavy blow, measured with the weapon in the hand) and what sweeps is the blade, from its
/// Base to its Punta, also along its path since the last frame (a fast swing would pass a target in between).
/// </summary>
public abstract class PlayerAttackState : PlayerState
{
    /// <summary>Largest angle (°) between the aim and a target the attack turns toward.</summary>
    private const float AssistAngle = 60f;
    /// <summary>How far (m) the swept fist or foot goes into the target's surface at full extension: the spacing aimed for.</summary>
    private const float Overlap = 0.12f;

    /// <summary>Largest turn (°) of the blade between two of the sweeps that fill its path since the last frame.</summary>
    private const float ArcStep = 15f;

    /// <summary>Most sweeps that fill the blade's path in one frame (a turn past 120° is cut in that many).</summary>
    private const int MaxArcSteps = 8;
    /// <summary>Turn rate (°/s) toward the target during the anticipation.</summary>
    private const float TurnRate = 900f;
    /// <summary>Fastest the body closes the distance to the target (m/s): a lunge into the blow.</summary>
    private const float MaxApproachSpeed = 5f;
    /// <summary>
    /// A blow with its own step begun too close (P45, T28: after J → J the body stands ~0.8 m from the target, and the
    /// clip's step only shrinks to half; since P46 every karate blow steps in): during its wind-up the body sets back,
    /// at most this far (m) and this fast (m/s), so the fist or foot meets the surface instead of going into it. The
    /// controller's collisions still apply.
    /// </summary>
    private const float MaxSetBack = 0.25f, SetBackSpeed = 1.5f;

    /// <summary>Farthest (m) a kick with no step of its own sets back (P47: the spinning crescent's long wind-up allows it).</summary>
    private const float MaxSetBackInPlace = 0.65f;
    /// <summary>Seconds without the clip playing before the attack gives up (a missing animation).</summary>
    private const float AnimationTimeout = 2f;
    /// <summary>A counter's hit stop, relative to the attack's own.</summary>
    private const float CounterHitStop = 1.4f;

    protected readonly Hitbox       hitbox;
    protected readonly WeaponHolder weapons;
    private readonly List<IDamageable> _struck = new List<IDamageable>(4);

    private Vector3   _aim;
    private float     _spacing;        // distance (m) from the target's axis the body should be at the impact
    private Vector3   _lastLimb;       // the limb (or the blade's tip) last frame
    private Vector3   _lastBase;       // the blade's base last frame
    private bool      _hasLimb;
    private float     _rootMotionScale = 1f;

    /// <summary>The attack playing (clip, phases, reach).</summary>
    public AttackData Data { get; private set; }

    /// <summary>Normalized time of the attack's clip, or −1 if it is not playing yet.</summary>
    public float Progress => player.CombatAnimation != null ? player.CombatAnimation.ActionProgress : -1f;

    /// <summary>The target the attack turned toward (null: struck at the air in front).</summary>
    public Transform Target { get; private set; }

    /// <summary>Targets this attack has struck.</summary>
    public int Hits { get; private set; }

    /// <summary>A counter after a parry (P44): stronger (CombatTimings.CounterDamageScale), and it lands as a heavy blow.</summary>
    public bool Counter { get; private set; }

    /// <summary>Damage of this attack.</summary>
    protected abstract int Damage { get; }

    /// <summary>Damage this attack deals: its own, or more as a counter.</summary>
    public int StrikeDamage => Counter ? Mathf.RoundToInt(Damage * CombatTimings.CounterDamageScale) : Damage;

    /// <summary>The blow lands as a heavy one (the reactions, the sound, the camera): a heavy attack or a counter.</summary>
    public bool LandsHeavy => IsHeavy || Counter;

    /// <summary>The recovery can be interrupted from here (normalized).</summary>
    protected virtual float MoveCancel => Data.MoveCancel;

    /// <summary>Most the body steps toward a target to reach it (m), on top of the clip's own step.</summary>
    protected abstract float MaxAssist { get; }

    /// <summary>The weapon in the hand whose moves the attacks use, or null (unarmed: fists and kick).</summary>
    protected WeaponData Weapon =>
        weapons != null && weapons.CurrentWeapon != null && weapons.CurrentWeapon.LightAttacks.Length > 0 ? weapons.CurrentWeapon : null;

    protected PlayerAttackState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine)
    {
        // Cache components once — never inside the loop
        hitbox  = player.GetComponent<Hitbox>();
        weapons = player.GetComponent<WeaponHolder>();
    }

    /// <summary>Starts <paramref name="data"/>: picks the target and the direction, the step to take.</summary>
    protected void Begin(AttackData data)
    {
        Data = data;
        Hits = 0;
        _entry = player.transform.position;
        Counter = player.ConsumeCounter();
        _struck.Clear();
        _hasLimb = false;
        _swung = false;
        _second = false;
        player.CancelSprint(); // GDD §5.2: attacking cancels the sprint

        Vector3 aim = player.HasMoveInput ? player.MoveDirection : player.transform.forward;
        aim.y = 0f;
        aim.Normalize();
        Target = null;
        // A kick with no step of its own plays in place (P47): the spinning crescent's root swings ±0.3 m as the body
        // turns round, and that swing moved the body toward the target while it set back (its foot went 12 cm in).
        // An unarmed blow in place too (P58, 2026-11-28): with the faster pace the hook's cross-fade carried the
        // previous oi-zuki's step at full scale, from 0.73 to 0.50 m while it set back, and the fist went 13 cm in
        _rootMotionScale = data.StepToImpact <= 0.1f && (CombatTimings.IsKick(data) || !data.Armed) ? 0f : 1f;
        Vector3 center = player.transform.position;
        float range = data.Reach + data.StepToImpact + MaxAssist + 0.6f;
        if (hitbox != null && hitbox.FindTarget(center, aim, range, AssistAngle, out Transform target, out float targetRadius))
        {
            Target = target;
            Vector3 to = target.position - center;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > 0.01f) aim = to / distance;
            // Where the limb arrives at full extension, a little into the target's surface
            _spacing = data.Reach + data.LimbRadius + targetRadius - Overlap;
            float gap = distance - _spacing;
            // A step of at most MaxAssist (on top of the clip's own): a farther target is struck short
            _spacing = Mathf.Max(_spacing, distance - data.StepToImpact - MaxAssist);
            // A target closer than the clip's own step: the step shrinks so the body stops in front of it
            if (data.StepToImpact > 0.1f)
                _rootMotionScale = Mathf.Clamp(gap / data.StepToImpact, data.MinStepScale, 1f);
        }
        // No one in reach (P50): a long lunge carries the body at most MaxFreeStep
        else if (data.MaxFreeStep > 0f && data.StepToImpact > data.MaxFreeStep)
            _rootMotionScale = Mathf.Min(_rootMotionScale, data.MaxFreeStep / data.StepToImpact);
        _aim = aim;
        player.ActionRootMotionScale = _rootMotionScale;
        player.TurnToward(_aim, TurnRate);
        // An attack begun on the run keeps part of its speed into the blow and sheds it over CarryTime (P50): the body
        // flows from the run into the strike instead of stopping dead (only the part along the blow's direction)
        Vector3 v = player.Velocity;
        float along = Vector3.Dot(new Vector3(v.x, 0f, v.z), _aim);
        _carry = along > CarryMinSpeed ? along * CarryShare : 0f;
        player.StopHorizontal(player.Velocity.y);
    }

    /// <summary>Speed (m/s) of the run carried into a blow, and how long it takes to shed it (s) (P50).</summary>
    private float _carry;
    private const float CarryMinSpeed = 2f, CarryShare = 0.6f, CarryTime = 0.3f;

    /// <summary>
    /// The body's own push this tick with no target to close in on (P50): what is left of the run it came from, and a
    /// heavy weapon's committed step (Data.CommitStep, measured along the aim from where the attack began, on top of
    /// the clip's own step). Zero once the impact is past.
    /// </summary>
    private float FreeSpeed(float n)
    {
        float elapsed = Data.SecondsTo(Mathf.Max(n, Data.StartAt));
        float speed = _carry * Mathf.Clamp01(1f - elapsed / CarryTime);
        if (Data.CommitStep > 0f && n < Data.Impact)
        {
            float moved = Vector3.Dot(player.transform.position - _entry, _aim);
            float left = Data.CommitStep - moved;
            if (left > 0.01f)
            {
                float timeLeft = Mathf.Max(0.05f, Data.SecondsTo(Data.Impact) - elapsed);
                speed = Mathf.Max(speed, left / timeLeft);
            }
        }
        return Mathf.Min(speed, MaxApproachSpeed);
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        float n = Progress;
        bool frozen = player.CombatAnimation != null && player.CombatAnimation.IsHitStopped;
        // (2026-12-01) once the blow has landed it no longer chases: the target it knocked back drew the body after it at
        // up to 5 m/s with its feet planted (they skated 17-24 cm once the hit reach let the katana's cuts land)
        // An armed blow closes in during its wind-up only (2026-12-01): in its strike the clip plants the feet, and the
        // body drawn on toward the target dragged a held foot 16-24 cm
        if (Target != null && !frozen && Hits == 0 && n >= 0f && n < (Data.Armed ? Data.HitStart : Data.HitEnd))
        {
            // Close the distance, stepping into the blow, measured every tick on the real distance (the
            // locomotion fades out under the first frames): what is left once the clip's own remaining
            // step is counted, over the time left until the limb's full extension (and while it holds
            // there, what a long lunge still lacks)
            Vector3 to = Target.position - player.transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            float stepLeft = Data.StepToImpact * _rootMotionScale * (1f - Mathf.InverseLerp(Data.StartAt, Data.Impact, n));
            float remaining = distance - _spacing - stepLeft;
            if (remaining > 0.01f && distance > 0.01f)
            {
                float timeLeft = Mathf.Max(0.05f, Data.SecondsTo(Data.Impact) - Data.SecondsTo(n));
                // A blow whose wind-up plays faster than its clip (P58) has less time to close in: the lunge keeps up
                // with it (from 1.6 m the faster oi-zuki fell 14 cm short at 5 m/s), never slower than the base cap
                float speed = Mathf.Min(MaxApproachSpeed * Mathf.Max(1f, Data.WindUpPace), remaining / timeLeft);
                _aim = to / distance;
                player.TurnToward(_aim, TurnRate);
                player.SetVelocity(_aim * speed, player.Velocity.y);
                return;
            }
            // Too close for a blow that steps in, or for a kick (P47: the spinning crescent has no step of its own and,
            // after the hook, its foot went 18 cm into the target): set back during the wind-up, never past the blow's
            // start (how far it has set back is measured along the aim: the clip's own step forward does not use it up)
            float setBack = Vector3.Dot(_entry - player.transform.position, to / Mathf.Max(distance, 0.01f));
            // An unarmed blow in place sets back too (2026-11-03: the hook, thrown where the second oi-zuki's step left
            // the body, 0.56 m away, put the fist up to 14 cm into the dummy)
            bool steps = Data.StepToImpact > 0.1f;
            bool kick = CombatTimings.IsKick(Data);
            bool setsBack = steps || kick || !Data.Armed;
            float maxSetBack = !steps && kick ? MaxSetBackInPlace : MaxSetBack;
            if (setsBack && remaining < -0.03f && n < Data.HitStart && setBack < maxSetBack && distance > 0.01f)
            {
                float timeLeft = Mathf.Max(0.05f, Data.SecondsTo(Data.HitStart) - Data.SecondsTo(n));
                _aim = to / distance;
                player.TurnToward(_aim, TurnRate);
                // As the lunge (P58): a faster wind-up leaves less time to set back (the fist went 14 cm into the dummy)
                player.SetVelocity(-_aim * Mathf.Min(SetBackSpeed * Mathf.Max(1f, Data.WindUpPace), -remaining / timeLeft), player.Velocity.y);
                return;
            }
        }
        if (Target == null && !frozen)
        {
            float free = FreeSpeed(n);
            if (free > 0.01f)
            {
                player.SetVelocity(_aim * free, player.Velocity.y);
                return;
            }
        }
        player.StopHorizontal(player.Velocity.y);
    }

    /// <summary>Where the attack started (the set-back is measured from it).</summary>
    private Vector3 _entry;

    /// <summary>
    /// Every frame, on the final pose (PlayerAnimator.LateUpdate): during the strike the limb's bone
    /// sweeps from where it was last frame to where it is now, and every target it touches is struck once.
    /// The strike's start is reported once (CombatEvents.Swung: the whoosh, at the clip's measured strike
    /// phase), and so is every blow that landed or was guarded (CombatEvents.Hit): a blow at the air only
    /// whooshes.
    /// </summary>
    public void Sweep(Vector3 limb)
    {
        if (InStrike(limb)) Strike(_hasLimb ? _lastLimb : limb, limb, Data.LimbRadius);
        _lastLimb = limb;
        _hasLimb = true;
    }

    /// <summary>
    /// The armed strike (P42), on the final pose: the blade from <paramref name="bladeBase"/> to
    /// <paramref name="tip"/> with <paramref name="radius"/>, and its path since the last frame (its middle and
    /// its tip's arc), so a fast swing does not pass a target between two frames.
    /// </summary>
    public void SweepBlade(Vector3 bladeBase, Vector3 tip, float radius)
    {
        if (InStrike(tip))
        {
            Strike(bladeBase, tip, radius);
            if (_hasLimb)
            {
                // (2026-12-01) the blade's path since the last frame follows its arc: turned about its base in steps of at
                // most ArcStep. A straight line from the last blade to this one cut the arc's chord, and a fast cut at a
                // low frame rate (the diagonal cut swung its tip from behind the body to 1.6 m in front in one frame)
                // passed beside a body it went through
                Vector3 lastDir = _lastLimb - _lastBase, dir = tip - bladeBase;
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(lastDir, dir) / ArcStep), 1, MaxArcSteps);
                Vector3 previousTip = _lastLimb;
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    Vector3 stepBase = Vector3.Lerp(_lastBase, bladeBase, t);
                    Vector3 stepTip = stepBase + Vector3.Slerp(lastDir, dir, t);
                    if (k < steps) Strike(stepBase, stepTip, radius);
                    Strike(previousTip, stepTip, radius);
                    previousTip = stepTip;
                }
            }
            // (2026-12-01, Axel: "los enemigos sí me dan pero yo no les puedo dar a ellos") from the blow's impact on, a
            // cut that has touched nothing lands on the target it was aimed at if that one stands within the weapon's
            // reach and AssistReach more, in front: a capsule from the chest to it (the enemies step and turn while the
            // blade swings, and the blade's own path missed them by a hand)
            if (Hits == 0 && Target != null && Progress >= Data.Impact)
            {
                Vector3 chest = player.transform.position + Vector3.up * AssistHeight;
                Vector3 to = Target.position - player.transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance > 0.01f && distance <= Data.Reach + AssistReach && Vector3.Angle(player.transform.forward, to) <= AssistCone)
                    Strike(chest, chest + to, radius + AssistRadius);
            }
        }
        _lastBase = bladeBase;
        _lastLimb = tip;
        _hasLimb = true;
    }

    /// <summary>
    /// A strike window is open; the start of each is reported once (the whoosh). The second strike of a clip that cuts
    /// twice (2026-11-29) may strike again what the first one did.
    /// </summary>
    private bool InStrike(Vector3 at)
    {
        float n = Progress;
        if (hitbox == null) return false;
        bool first = n >= Data.HitStart && n <= Data.HitEnd;
        bool second = Data.HasSecondStrike && n >= Data.HitStart2 && n <= Data.HitEnd2;
        if (!first && !second) return false;
        if (second && !first && !_second)
        {
            _second = true;
            _swung = true;
            _struck.Clear();
            CombatEvents.RaiseSwung(player.transform, Kind, LandsHeavy, at);
        }
        if (!_swung)
        {
            _swung = true;
            CombatEvents.RaiseSwung(player.transform, Kind, LandsHeavy, at);
        }
        return true;
    }

    private bool _second;

    /// <summary>The cut's assist (2026-12-01): metres past the weapon's reach, its cone (°), the chest's height and the capsule's extra radius.</summary>
    private const float AssistReach = 0.7f, AssistCone = 70f, AssistHeight = 1.1f, AssistRadius = 0.25f;

    /// <summary>Strikes what the capsule from <paramref name="from"/> to <paramref name="to"/> touches (each target once).</summary>
    private void Strike(Vector3 from, Vector3 to, float radius)
    {
        int damage = StrikeDamage;
        int hits = hitbox.Sweep(from, to, radius, damage, _struck, Kind);
        if (hits <= 0) return;
        Hits += hits;
        // The blow lands: the attacker freezes for a moment (longer for a counter), scaled by CombatFeel
        player.CombatAnimation?.HitStop(Data.HitStop * (Counter ? CounterHitStop : 1f) * CombatFeel.Active.hitStopScale);
        for (int i = 0; i < hitbox.SweepHits; i++)
        {
            hitbox.SweepHit(i, out IDamageable target, out Vector3 point, out HitResult result);
            CombatEvents.RaiseHit(player.transform, target, Kind, LandsHeavy, point, damage, result);
        }
    }

    private bool _swung;

    /// <summary>What strikes (the feedback's sound): a fist, a foot or the weapon in the hand.</summary>
    protected abstract StrikeKind Kind { get; }

    /// <summary>A heavy blow (the kick).</summary>
    protected virtual bool IsHeavy => false;

    /// <summary>The strike of this attack has started (its whoosh sounded).</summary>
    public bool Swung => _swung;

    /// <summary>
    /// The end of the attack, shared by both: off the ground it falls; past the recovery point moving,
    /// dodging or blocking take over; when the clip ends it returns to the locomotion. Returns true if the
    /// state changed.
    /// </summary>
    protected bool TryEnd(float n)
    {
        if (!player.IsGrounded && player.AirTime > player.FallGraceTime)
        {
            stateMachine.ChangeState(player.FallState);
            return true;
        }
        // The mouse pair (P54) rose the guard: a blow still in its wind-up gives way to it before it can land; one
        // already striking finishes, and the guard takes over at its move-cancel point below
        if (player.BlockChordTriggered && n < Data.HitStart)
        {
            stateMachine.ChangeState(player.BlockState);
            return true;
        }
        if (n < 0f)
        {
            if (Time.time - startTime < AnimationTimeout) return false;
            stateMachine.ChangeState(player.IdleState);
            return true;
        }
        if (n >= MoveCancel)
        {
            if (player.DodgeTriggered && player.DodgeState.CanDodge) { stateMachine.ChangeState(player.DodgeState); return true; }
            if (player.IsBlockHeld) { stateMachine.ChangeState(player.BlockState); return true; }
            if (player.HasMoveInput) { stateMachine.ChangeState(player.RunState); return true; }
        }
        if (n >= EndOfClip)
        {
            stateMachine.ChangeState(player.HasMoveInput ? (PlayerState)player.RunState : player.IdleState);
            return true;
        }
        return false;
    }

    /// <summary>The clip is over (normalized): its last frames are the guard, the locomotion blends in from it.</summary>
    protected const float EndOfClip = 0.97f;

    public override void Exit()
    {
        base.Exit();
        player.ActionRootMotionScale = 1f;
        player.StopTurning();
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// PlayerLightAttackState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Light attack (J, GDD §5.6): the chain jab → cross → hook, up to 3 blows (CombatTimings), or the light
/// chain of the weapon in the hand (WeaponData, P42). A press
/// during a blow is buffered and the next blow starts when the chain window opens (~0.25 s apart); the
/// chain restarts at the jab if more than 0.5 s pass between two presses (GDD §5.9). K in the chain
/// window ends the combo with the heavy attack (J → J → K). The hook ends the chain: there is no fourth
/// light blow; J during it starts a new chain once its recovery can be interrupted.
/// </summary>
public class PlayerLightAttackState : PlayerAttackState
{
    private int   _chainCount;
    private bool  _chaining;
    private float _lastPressTime = -10f;
    private float _chainPress;                                   // the press that starts the next blow
    private float _pendingLight = -10f, _nextLight = -10f;       // queued J presses, oldest first (−10: none)
    private float _bufferedHeavy = -10f;                         // K press time (−10: none)
    private float _chainOpenedAt = -10f;                         // when the last blow let the next one start

    /// <summary>Position of the current blow in the chain (1..3).</summary>
    public int ChainIndex => _chainCount;

    protected override int Damage => weapons != null ? weapons.GetLightDamage() : 10;
    protected override float MaxAssist => 0.7f;
    protected override StrikeKind Kind => Data != null && Data.Armed && Weapon != null ? Weapon.Strike
        : CombatTimings.IsKick(Data) ? StrikeKind.Kick : StrikeKind.Punch; // the chain's third blow is a kick (P46)

    /// <summary>Most blows in the chain: the weapon's (up to 3) or the fists' 3 (GDD §5.6).</summary>
    private int MaxChain => Weapon != null ? Mathf.Min(CombatTimings.MaxLightChain, Weapon.LightAttacks.Length) : CombatTimings.MaxLightChain;

    public PlayerLightAttackState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    public override void Enter()
    {
        base.Enter();
        // The press that started this blow: a queued one when chaining (the presses still queued after it
        // stay for the next blows), otherwise now
        float press = _chaining ? _chainPress : Time.time;
        // (2026-11-29, Axel: "a veces solo pega una") the GDD's 0.5 s between presses also counts from the moment the
        // last blow let the next one start: a katana cut lasts longer than 0.5 s, and pressing in its rhythm restarted the
        // chain on its first cut every time
        bool inTime = press - _lastPressTime <= CombatTimings.ComboResetTime || press - _chainOpenedAt <= CombatTimings.ComboResetTime;
        bool continues = _chaining && inTime && _chainCount < MaxChain;
        _chainCount = continues ? _chainCount + 1 : 1;
        _lastPressTime = press;
        if (!_chaining) _pendingLight = _nextLight = -10f;
        _chaining = false;
        _bufferedHeavy = -10f;
        WeaponData weapon = Weapon;
        Begin(weapon != null ? weapon.LightAttacks[_chainCount - 1].Data : CombatTimings.LightChain(_chainCount));
    }

    /// <summary>
    /// A chain blow that strikes within the mouse pair's window (the katana's second cut, 0.03 s) waits while one
    /// mouse button could still become the pair (P54): started at once, it could land before the guard.
    /// </summary>
    private bool WaitsForPair()
    {
        if (!player.ChordPending || _chainCount >= MaxChain) return false;
        WeaponData weapon = Weapon;
        AttackData next = weapon != null
            ? (_chainCount < weapon.LightAttacks.Length ? weapon.LightAttacks[_chainCount].Data : null)
            : CombatTimings.LightChain(_chainCount + 1);
        return next != null && next.SecondsTo(next.HitStart) <= PlayerInputHandler.MouseChordWindow;
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // Buffer presses from the start of the blow; they fire when the chain window opens
        if (player.LightAttackTriggered)
        {
            if (_pendingLight < 0f) _pendingLight = Time.time;
            else _nextLight = Time.time;
        }
        if (player.HeavyAttackTriggered) _bufferedHeavy = Time.time;
        // The mouse pair (P54): the click it began with was a guard, not the next blow
        if (player.BlockChordTriggered) _pendingLight = _nextLight = _bufferedHeavy = -10f;

        float n = Progress;
        if (n >= Data.ChainOpen && _chainOpenedAt < startTime) _chainOpenedAt = Time.time;
        if (n >= Data.ChainOpen && !WaitsForPair())
        {
            // J → J → K: the kick ends the combo from any blow of the chain (a combo if it came in time)
            if (_bufferedHeavy > 0f)
            {
                player.HeavyAttackState.FromCombo = _bufferedHeavy - _lastPressTime <= CombatTimings.ComboResetTime;
                player.HeavyAttackState.ComboIndex = _chainCount;
                stateMachine.ChangeState(player.HeavyAttackState);
                return;
            }
            // The next blow (re-entering the state); after the third, a new chain once it can be interrupted
            bool chainFull = _chainCount >= MaxChain;
            if (_pendingLight > 0f && (!chainFull || n >= MoveCancel))
            {
                _chainPress = _pendingLight;
                _pendingLight = _nextLight;
                _nextLight = -10f;
                _chaining = !chainFull;
                stateMachine.ChangeState(this);
                return;
            }
        }
        TryEnd(n);
    }

    public override void Exit()
    {
        base.Exit();
        if (!_chaining) _pendingLight = _nextLight = _bufferedHeavy = -10f;
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// PlayerHeavyAttackState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Heavy attack (K, GDD §5.7): the front kick (CMU mocap), or the heavy blow of the weapon in the hand
/// (WeaponData, P42). Slower than the punches (its anticipation
/// shifts the weight and chambers the leg), its step is root motion, it knocks the target back (the
/// target reacts to 20 damage or more) and it leaves the player open if it misses: a kick that struck
/// recovers at its measured MoveCancel, one that missed only at the end of the clip.
/// </summary>
public class PlayerHeavyAttackState : PlayerAttackState
{
    /// <summary>The kick that missed can only be left here (normalized): the player stays open (GDD §5.7).</summary>
    private const float MissedRecovery = 0.93f;

    /// <summary>Entered from the light chain (J → J → K) rather than on its own.</summary>
    public bool FromCombo { get; set; }

    /// <summary>The J blow the chain was cut after (P47): it picks the finishing kick (CombatTimings.ComboFinisher).</summary>
    public int ComboIndex { get; set; }

    protected override int Damage => weapons != null ? weapons.GetHeavyDamage() : 20;
    protected override float MaxAssist => 0.9f;
    protected override StrikeKind Kind => Data != null && Data.Armed && Weapon != null ? Weapon.Strike : StrikeKind.Kick;
    protected override bool IsHeavy => true;
    protected override float MoveCancel => Hits > 0 ? Data.MoveCancel : MissedRecovery;

    public PlayerHeavyAttackState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    public override void Enter()
    {
        base.Enter();
        WeaponData weapon = Weapon;
        // Unarmed: the front kick on its own; closing the chain, the kick its last blow leads into (P46, P47)
        Begin(weapon != null && weapon.HeavyAttack != null && !string.IsNullOrEmpty(weapon.HeavyAttack.state)
            ? weapon.HeavyAttack.Data : FromCombo ? CombatTimings.ComboFinisher(ComboIndex) : CombatTimings.Kick);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        TryEnd(Progress);
    }

    public override void Exit()
    {
        base.Exit();
        FromCombo = false;
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// PlayerHurtState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Hit reaction (GDD §5.1, §5.5): taking damage on the ground interrupts what the player was doing —
/// moving, attacking or the end of a dodge — with a short reaction (Quaternius "Hit_Chest", or
/// "Hit_Head" for a heavy hit). The body turns toward where the hit came from and is pushed a little
/// away from it; it cannot move, attack or dodge until the reaction ends (GDD §5.5: no dodge during a
/// damage animation). A hit blocked from the front does not interrupt the guard.
/// </summary>
// ────────────────────────────────────────────────────────────────────────────────
// PlayerDeadState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Dead (GDD §5.11: health 0 or a fatal fall): the body falls with the death clip and takes no input
/// (GDD §5.1: it does not move while dead); after RespawnDelay the player reappears at the respawn point
/// with full health (GDD §17).
/// </summary>
public class PlayerDeadState : PlayerState
{
    /// <summary>Seconds from the death to the respawn.</summary>
    public const float RespawnDelay = 3f;

    /// <summary>
    /// How far (m) the dead body may fall below where it died before it stops (P53): enough to reach the ground after a
    /// death in a jump; a fall into the void stops here instead of going on for ever behind the death screen.
    /// </summary>
    public const float MaxFallAfterDeath = 2f;

    public PlayerDeadState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    /// <summary>Seconds since the death.</summary>
    public float Elapsed => Time.time - startTime;

    /// <summary>
    /// Metres a body that died falling (a kill zone in a ravine or the void) goes on falling, in the fall's clip, while the
    /// camera watches from the edge (2026-11-28, Axel: an animation before it reaches the bottom; it froze in the air).
    /// </summary>
    public const float FallDeathDepth = 22f;

    /// <summary>It died in the air, falling: it keeps falling (FallDeathDepth) in the fall's clip, not the death's.</summary>
    public bool FellToDeath { get; private set; }

    private float _diedAtY, _depth;

    public override void Enter()
    {
        base.Enter();
        player.CancelSprint();
        player.StopTurning();
        player.StopHorizontal(player.Velocity.y);
        FellToDeath = !player.IsGrounded && player.Velocity.y < -4f;
        _depth = FellToDeath ? FallDeathDepth : MaxFallAfterDeath;
        _diedAtY = player.transform.position.y;
        player.FallFloorY = _diedAtY - _depth;
    }

    public override void PhysicsUpdate()
    {
        // The body only falls: no steering, no momentum (gravity keeps acting) until its depth below its death
        bool tooFar = _diedAtY - player.transform.position.y >= _depth;
        player.StopHorizontal(tooFar ? 0f : player.Velocity.y);
    }

    public override void Exit()
    {
        base.Exit();
        FellToDeath = false;
        player.FallFloorY = float.NegativeInfinity;
    }

    public override void LogicUpdate()
    {
        // In the game the death screen's REINTENTAR respawns (P53); where there is none (the test area) it is automatic
        if (DeathScreen.Instance == null && Elapsed >= RespawnDelay) player.Respawn();
    }
}

public class PlayerHurtState : PlayerState
{
    /// <summary>Damage from which the reaction is the heavy one (a longer, quicker step).</summary>
    public const int HeavyHitDamage = 20;
    /// <summary>The reaction ends here (normalized) or after MaxTime seconds.</summary>
    private const float EndAt = 0.9f, MaxTime = 1f;
    /// <summary>
    /// The reaction can be left (normalized) from here with a dodge or the guard, and from <see cref="ActAt"/> with an
    /// attack or by moving (P58, 2026-11-27). Until then the hit commits the body (GDD §5.5: no dodge during the damage
    /// animation). Before P58 nothing left it before EndAt (~0.7 s), longer than the player's 0.5 s of invulnerability
    /// after a hit: a second enemy's blow caught the body still reacting and chained the reactions.
    /// </summary>
    public const float EscapeAt = 0.4f, ActAt = 0.6f;
    /// <summary>A press this many seconds before the reaction can be left still fires when it can (buffered).</summary>
    private const float Buffer = 0.3f;

    private float _dodgePress, _lightPress, _heavyPress;

    /// <summary>The reaction to a heavy hit (the quick step) instead of the light one.</summary>
    public bool Heavy { get; private set; }

    /// <summary>Where the blow came from (P47): the body steps away from it (HitDirection).</summary>
    public HitSector Sector { get; private set; }

    public PlayerHurtState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    /// <summary>Sets up the reaction to a hit of <paramref name="damage"/> from <paramref name="source"/>, before entering.</summary>
    public void Prepare(int damage, Vector3 source)
    {
        Heavy = damage >= HeavyHitDamage;
        Sector = HitDirection.Sector(player.transform, source);
    }

    public override void Enter()
    {
        base.Enter();
        player.CancelSprint();
        _dodgePress = _lightPress = _heavyPress = -10f;
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        if (player.DodgeTriggered) _dodgePress = Time.time;
        if (player.LightAttackTriggered) _lightPress = Time.time;
        if (player.HeavyAttackTriggered) _heavyPress = Time.time;
        float n = player.CombatAnimation != null ? player.CombatAnimation.ActionProgress : -1f;
        float now = Time.time;
        if (n >= EscapeAt)
        {
            if (now - _dodgePress <= Buffer && player.IsGrounded && player.DodgeState.CanDodge) { stateMachine.ChangeState(player.DodgeState); return; }
            if (player.IsBlockHeld) { stateMachine.ChangeState(player.BlockState); return; }
        }
        if (n >= ActAt)
        {
            if (now - _lightPress <= Buffer) { stateMachine.ChangeState(player.LightAttackState); return; }
            if (now - _heavyPress <= Buffer) { stateMachine.ChangeState(player.HeavyAttackState); return; }
            if (player.HasMoveInput) { stateMachine.ChangeState(player.RunState); return; }
        }
        if (n >= EndAt || Time.time - startTime > MaxTime)
            stateMachine.ChangeState(player.HasMoveInput ? (PlayerState)player.RunState : player.IdleState);
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        // The step's root motion moves the body (PlayerAnimator → the motor, with collisions): no velocity of its own
        player.SetVelocity(Vector3.zero, player.Velocity.y);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// PlayerBlockState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Defensive state (L held, GDD §5.8): the body stands its ground and a blow from the front (±60°) keeps only
/// 30 % of its damage; from behind or a side it passes whole and breaks the guard (the hit reaction).
/// Parry (decision P44, outside the GDD): a melee blow from the front within CombatTimings.ParryWindow of
/// raising the guard is deflected — no damage, the attacker staggers (Enemy) — and opens a counter: J or K
/// within CombatTimings.CounterWindow answer with a stronger blow (PlayerAttackState.Counter). Holding the guard
/// longer is the plain block. J while blocking still attacks (a counter if one is open); Q slides out of it.
/// HealthSystem asks through IParry and IDamageModifier (both on PlayerMovement), which forward here while blocking.
/// </summary>
public class PlayerBlockState : PlayerState
{
    private const float DamageReductionFactor = 0.3f; // absorbs 70%, player takes 30% (GDD §5.8)

    // cos(60°): hits within ±60° of the facing direction count as frontal.
    private const float FrontalDotThreshold = 0.5f;

    public float DamageReductionMultiplier => DamageReductionFactor;

    /// <summary>The last hit taken while blocking came from the front (it was blocked).</summary>
    public bool LastHitBlocked { get; private set; }

    /// <summary>Blows parried so far (tests).</summary>
    public int Parries { get; private set; }

    /// <summary>Time.time of the last parry (−10 if none).</summary>
    public float LastParryTime { get; private set; } = -10f;

    /// <summary>Seconds the guard has been up.</summary>
    public float GuardTime => Time.time - startTime;

    private float _loweredAt = -10f;   // Time.time the guard was last lowered
    private bool  _parryArmed;         // this guard can parry (it was down long enough before, CombatTimings.ParryRearm)

    public PlayerBlockState(PlayerMovement player, PlayerStateMachine stateMachine)
        : base(player, stateMachine) { }

    private bool IsFrontal(Vector3 source)
    {
        Vector3 toSource = source - player.transform.position;
        toSource.y = 0f;
        // A source at the player's own position has no direction: treat it as not frontal.
        return toSource.sqrMagnitude >= 0.0001f &&
               Vector3.Dot(player.transform.forward, toSource.normalized) >= FrontalDotThreshold;
    }

    /// <summary>Applies the block reduction if the source is in front of the player.</summary>
    public int ModifyIncomingDamage(int amount, Vector3 source)
    {
        LastHitBlocked = IsFrontal(source);
        return LastHitBlocked ? Mathf.RoundToInt(amount * DamageReductionFactor) : amount;
    }

    /// <summary>
    /// A melee blow from <paramref name="source"/> is parried if the guard rose within the parry window and the
    /// blow comes from the front: it is deflected and a counter opens.
    /// </summary>
    public bool TryParry(Vector3 source)
    {
        if (!_parryArmed || GuardTime > CombatTimings.ParryWindow || !IsFrontal(source)) return false;
        Parries++;
        LastParryTime = Time.time;
        LastHitBlocked = true;
        player.OpenCounter();
        return true;
    }

    public override void Enter()
    {
        base.Enter();
        LastHitBlocked = false;
        _parryArmed = Time.time - _loweredAt >= CombatTimings.ParryRearm;
        player.StopHorizontal(player.Velocity.y);
    }

    public override void Exit()
    {
        base.Exit();
        _loweredAt = Time.time;
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // Attack from the guard: a counter if a parry opened one (PlayerAttackState takes it), a plain blow otherwise
        if (player.LightAttackTriggered)
        {
            stateMachine.ChangeState(player.LightAttackState);
            return;
        }
        if (player.HeavyAttackTriggered && player.CounterOpen)
        {
            stateMachine.ChangeState(player.HeavyAttackState);
            return;
        }

        // Slide out of the guard (P44)
        if (player.DodgeTriggered && player.IsGrounded && player.DodgeState.CanDodge)
        {
            stateMachine.ChangeState(player.DodgeState);
            return;
        }

        // Exit when L is released
        if (!player.IsBlockHeld)
            stateMachine.ChangeState(player.IdleState);
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        // Block anchors the player in place
        player.StopHorizontal(player.Velocity.y);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// PlayerDodgeState: the combat slide
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// The combat slide (Q + direction, GDD §5.5; decision P44): a low, fast slide in the chosen direction to change
/// position in a fight — a tactical move, not the acrobatic roll it was. The body drops into a deep stance (the
/// CMU sidestep for a side, the CMU lunge forward and back, each mirrored for the other side) and glides with
/// both feet on the ground: it reaches its top speed at once (SlideDodgeRise of the glide) and slows down
/// progressively to a stop over SlideDodgeTime (~0.5 s, GDD), SlideDodgeDistance in all.
///  - Direction: the camera-relative input when Q is pressed; without input, straight back (away from what is in
///    front: never into it). A held direction keeps bending the glide (SlideDodgeSteer °/s, never a U-turn).
///  - Facing: the body keeps facing the nearest opponent within SlideDodgeFacingRange (it slides around it); with
///    none it keeps its facing. The blend follows the slide's direction relative to the body every frame.
///  - Body: the capsule lowers to SlideDodgeCapsule of standing (keeping its bottom on the ground) and comes back
///    when the glide ends; under a ceiling the body stays crouched. The CharacterController stops it against
///    walls and the enemies' bodies, as any motion.
///  - GDD §5.5: SlideDodgeIFrames (0.2 s) invulnerable from its start, SlideDodgeCooldown (1 s) between two; not
///    during a blow nor a hit reaction (those states have no transition to it), yes in an attack's recovery and
///    from the guard.
///  - After the invulnerability (SlideDodgeAttackFrom), J or K answer with an attack; from SlideDodgeMoveOutFrom a
///    held direction hands over to the run with the speed the glide still carries; at its end, the body gets up
///    (PlayerAnimator plays the recovery, "DodgeOut") into the locomotion.
/// No allocations; the cooldown is a timestamp (no coroutine).
/// </summary>
public class PlayerDodgeState : PlayerState
{
    /// <summary>Most a target may be off the body's front to be faced (°): the whole circle (the slide goes around it).</summary>
    private const float FacingAngle = 180f;
    /// <summary>Turn rate (°/s) toward the opponent during the slide.</summary>
    private const float FacingTurnRate = 720f;
    /// <summary>A held direction this far (°) from the slide's is a reversal: it does not bend it.</summary>
    private const float MaxSteerAngle = 150f;

    private float _lastDodgeTime = -999f;
    private readonly HealthSystem _healthSystem;
    private readonly Hitbox _hitbox;
    private HealthSystem _opponentHealth;
    private Vector3 _direction;
    private bool _bufferedLight, _bufferedHeavy;
    private float _topSpeed;

    /// <summary>Returns true if the cooldown has elapsed (GDD §5.5: 1 s).</summary>
    public bool CanDodge => Time.time - _lastDodgeTime >= CombatTimings.SlideDodgeCooldown;

    /// <summary>Direction of the slide relative to the body (x = right, y = forward), normalized: the blend's parameters.</summary>
    public Vector2 LocalDirection { get; private set; }

    /// <summary>The slide's direction in the world (horizontal, unit).</summary>
    public Vector3 Direction => _direction;

    /// <summary>The opponent the body keeps facing, or null.</summary>
    public Transform Opponent { get; private set; }

    /// <summary>Speed (m/s) of the glide this tick.</summary>
    public float Speed { get; private set; }

    /// <summary>Top speed (m/s) of this slide.</summary>
    public float TopSpeed => _topSpeed;

    /// <summary>Slides started (tests).</summary>
    public int Count { get; private set; }

    /// <summary>Seconds since the slide started.</summary>
    public float Elapsed => Time.time - startTime;

    public PlayerDodgeState(PlayerMovement player, PlayerStateMachine stateMachine)
        : base(player, stateMachine)
    {
        _healthSystem = player.GetComponent<HealthSystem>();
        _hitbox = player.GetComponent<Hitbox>();
    }

    public override void Enter()
    {
        base.Enter();
        _lastDodgeTime = Time.time;
        _bufferedLight = _bufferedHeavy = false;
        Count++;
        player.CancelSprint();

        // Where to: the input, or straight back from the facing (never forward into what is in front)
        _direction = player.HasMoveInput ? player.MoveDirection : -player.transform.forward;
        _direction.y = 0f;
        _direction = _direction.sqrMagnitude > 0.0001f ? _direction.normalized : -player.transform.forward;

        // Who to keep facing: the nearest opponent around (the slide goes around it)
        Opponent = null;
        _opponentHealth = null;
        if (_hitbox != null && _hitbox.FindTarget(player.transform.position, player.transform.forward, CombatTimings.SlideDodgeFacingRange,
                                                  FacingAngle, out Transform target, out _))
        {
            Opponent = target;
            _opponentHealth = target.GetComponentInParent<HealthSystem>();
        }

        // The speed that covers the distance with this profile: a rise to the top over the first share, then a
        // progressive slow-down to a stop (the profile's integral over the glide is rise/2 + 2/3 of the rest)
        float rise = CombatTimings.SlideDodgeRise;
        float integral = rise * 0.5f + (1f - rise) * (2f / 3f);
        _topSpeed = CombatTimings.SlideDodgeDistance / (CombatTimings.SlideDodgeTime * integral);

        player.ShrinkCollider(CombatTimings.SlideDodgeCapsule);
        _healthSystem?.ActivateIFrames(CombatTimings.SlideDodgeIFrames);
        UpdateLocalDirection();
    }

    /// <summary>The glide's speed at <paramref name="u"/> (0–1 of the glide), as a share of its top speed.</summary>
    public static float Profile(float u)
    {
        float rise = CombatTimings.SlideDodgeRise;
        if (u <= 0f || u >= 1f) return 0f;
        if (u < rise) return u / rise;
        float w = (u - rise) / (1f - rise);
        return 1f - w * w;
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        float t = Elapsed;

        if (!player.IsGrounded && player.AirTime > player.FallGraceTime)
        {
            stateMachine.ChangeState(player.FallState);
            return;
        }

        // Answer with an attack once the invulnerability is spent (GDD §5.5)
        if (player.LightAttackTriggered) _bufferedLight = true;
        if (player.HeavyAttackTriggered) _bufferedHeavy = true;
        bool ceiling = player.HasCeilingOverhead();
        if (t >= CombatTimings.SlideDodgeAttackFrom && (_bufferedLight || _bufferedHeavy) && !ceiling)
        {
            stateMachine.ChangeState(_bufferedHeavy ? (PlayerState)player.HeavyAttackState : player.LightAttackState);
            return;
        }

        // A direction held: run out of the slide while it still moves (no dead stop at its end)
        if (player.HasMoveInput && t >= CombatTimings.SlideDodgeMoveOutFrom && !ceiling)
        {
            stateMachine.ChangeState(player.RunState);
            return;
        }
        if (t >= CombatTimings.SlideDodgeTime)
        {
            // Under something low the body cannot stand up: it stays crouched
            stateMachine.ChangeState(ceiling ? player.CrouchState : player.HasMoveInput ? (PlayerState)player.RunState : player.IdleState);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        float dt = Time.fixedDeltaTime;

        // A held direction bends the slide (control of the direction), never into a reversal
        if (player.HasMoveInput && Vector3.Angle(_direction, player.MoveDirection) < MaxSteerAngle)
            _direction = Vector3.RotateTowards(_direction, player.MoveDirection, CombatTimings.SlideDodgeSteer * Mathf.Deg2Rad * dt, 0f);

        // Keep facing the opponent while it lives; otherwise the body keeps its facing
        if (Opponent != null && Opponent.gameObject.activeInHierarchy && (_opponentHealth == null || !_opponentHealth.IsDead))
            player.TurnToward(Opponent.position - player.transform.position, FacingTurnRate);
        else
            player.StopTurning();

        Speed = _topSpeed * Profile(Elapsed / CombatTimings.SlideDodgeTime);
        player.SetVelocity(_direction * Speed, player.Velocity.y);
        UpdateLocalDirection();
    }

    private void UpdateLocalDirection()
    {
        Vector3 local = player.transform.InverseTransformDirection(_direction);
        Vector2 d = new Vector2(local.x, local.z);
        LocalDirection = d.sqrMagnitude > 0.0001f ? d.normalized : new Vector2(0f, -1f);
    }

    public override void Exit()
    {
        base.Exit();
        player.StopTurning();
        player.ResetCollider();
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// PlayerPickUpState
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Picks up a weapon from the ground (E, GDD §5.10; decision P42): the one PlayerInteraction has in reach and
/// in sight. The body turns to it and steps in so the right hand reaches it while the clip bends down
/// (CombatTimings.PickUp…, measured on Ch45; PlayerContactIK takes the wrist the last centimetres onto the
/// handle); at the grab the weapon leaves the ground and appears in the hand
/// (WeaponHolder.Equip), and the one held before is left where it lay (one weapon at a time). A hit before
/// the grab interrupts it and the weapon stays on the ground; moving ends it once the body is back up.
/// </summary>
public class PlayerPickUpState : PlayerState
{
    /// <summary>Seconds without the clip playing before the weapon is taken anyway (a missing animation).</summary>
    private const float AnimationTimeout = 1.5f;
    private const float TurnRate = 720f;
    /// <summary>Fastest the body steps toward the weapon (m/s).</summary>
    private const float MaxApproachSpeed = 2.5f;

    private PlayerInteraction _interaction;
    private WeaponHolder      _weapons;
    private WeaponPickup      _pickup;

    public PlayerPickUpState(PlayerMovement player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    /// <summary>The weapon being picked up.</summary>
    public WeaponPickup Pickup => _pickup;

    /// <summary>The weapon has left the ground for the hand in this pickup.</summary>
    public bool Taken { get; private set; }

    /// <summary>Where the weapon's handle lay when the pickup started (the hand's IK goal, PlayerContactIK).</summary>
    public Vector3 GrabPoint { get; private set; }

    /// <summary>Weapons picked up so far (tests).</summary>
    public int PickedUp { get; private set; }

    /// <summary>Normalized time of the pickup clip, or −1 if it is not playing yet.</summary>
    public float Progress => player.CombatAnimation != null ? player.CombatAnimation.ActionProgress : -1f;

    /// <summary>Length (s) of the pickup clip at rate 1 (PlayerAnimator reads it from the controller).</summary>
    public float ClipLength { get; set; } = 1.5f;

    /// <summary>Whether there is a weapon to pick up now (it is kept for Enter).</summary>
    public bool TryStart()
    {
        if (_interaction == null) _interaction = player.GetComponent<PlayerInteraction>();
        if (_weapons == null) _weapons = player.GetComponent<WeaponHolder>();
        _pickup = _interaction != null ? _interaction.Focus : null;
        return _pickup != null && _pickup.Available && _weapons != null;
    }

    public override void Enter()
    {
        base.Enter();
        Taken = false;
        GrabPoint = _pickup != null ? _pickup.GripPoint : player.transform.position;
        player.CancelSprint();
        player.StopHorizontal(player.Velocity.y);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        if (!player.IsGrounded && player.AirTime > player.FallGraceTime)
        {
            stateMachine.ChangeState(player.FallState);
            return;
        }
        float n = Progress;
        if (n < 0f)
        {
            if (Time.time - startTime < AnimationTimeout) return;
            Grab();
            stateMachine.ChangeState(player.IdleState);
            return;
        }
        if (!Taken && n >= CombatTimings.PickUpGrab) Grab();
        if (Taken && n >= CombatTimings.PickUpMoveCancel && player.HasMoveInput)
        {
            stateMachine.ChangeState(player.RunState);
            return;
        }
        if (n >= CombatTimings.PickUpEnd)
            stateMachine.ChangeState(player.HasMoveInput ? (PlayerState)player.RunState : player.IdleState);
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        if (Taken || _pickup == null)
        {
            player.StopHorizontal(player.Velocity.y);
            return;
        }
        // Turn to the weapon and step in until its handle is where the hand reaches at the grab
        Vector3 to = GrabPoint - player.transform.position;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance < 0.01f)
        {
            player.StopHorizontal(player.Velocity.y);
            return;
        }
        Vector3 dir = to / distance;
        player.TurnToward(dir, TurnRate);
        float remaining = distance - CombatTimings.PickUpReach;
        float n = Mathf.Max(0f, Progress);
        float timeLeft = Mathf.Max(0.05f, (CombatTimings.PickUpGrab - n) * ClipLength / CombatTimings.PickUpRate);
        if (remaining > 0.02f) player.SetVelocity(dir * Mathf.Min(MaxApproachSpeed, remaining / timeLeft), player.Velocity.y);
        else player.StopHorizontal(player.Velocity.y);
    }

    /// <summary>The weapon leaves the ground for the hand; the one held before is left in its place.</summary>
    private void Grab()
    {
        Taken = true;
        if (_pickup == null || !_pickup.Available || _weapons == null) return;
        Vector3 at = _pickup.transform.position;
        Quaternion heading = player.transform.rotation;
        WeaponData weapon = _pickup.Take();
        if (weapon == null) return;
        if (_weapons.CurrentWeapon != null) _weapons.Drop(at, heading);
        _weapons.Equip(weapon);
        PickedUp++;
    }

    public override void Exit()
    {
        base.Exit();
        player.StopTurning();
        _pickup = null;
    }
}
