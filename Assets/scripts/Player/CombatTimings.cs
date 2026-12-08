using UnityEngine;

/// <summary>
/// One unarmed attack (decision P37): its clip, playback rate and the moments measured on Ch45 by
/// Tools → Warrior Woke → Revisar Clips de Combate (CombatClipReview, Logs/CombatClips/timeline.csv), as
/// normalized time (0–1) of the clip. The attack states follow the clip's progress through these
/// phases: anticipation until HitStart, the strike (the limb sweeps for targets) until HitEnd, then the
/// recovery, where the next attack of the chain may start from ChainOpen and moving or dodging
/// interrupts it from MoveCancel.
/// </summary>
public sealed class AttackData
{
    /// <summary>Name for logs and tests.</summary>
    public readonly string Name;
    /// <summary>Sub-clip name (the Animator state that plays it is chosen by PlayerAnimator).</summary>
    public readonly string Clip;
    /// <summary>Length of the clip at rate 1 (s).</summary>
    public readonly float Length;
    /// <summary>Playback rate of the clip (Animator state speed).</summary>
    public readonly float Rate;
    /// <summary>Where the clip starts playing (normalized): a long wind-up is entered later.</summary>
    public readonly float StartAt;
    /// <summary>The striking limb: its bone sweeps for targets during the strike.</summary>
    public readonly HumanBodyBones Limb;
    /// <summary>Radius (m) of the sphere swept along the limb's bone (wrist or ankle) for targets: the fist or the foot around it.</summary>
    public readonly float LimbRadius;
    /// <summary>Strike window (normalized): the limb leaves the guard … starts coming back.</summary>
    public readonly float HitStart, HitEnd;
    /// <summary>
    /// A second strike in the same clip (normalized; HitEnd2 &lt;= HitStart2: none), 2026-11-29 (Axel: "a veces solo pega
    /// una"): a turning cut or a combination that cuts twice. The targets struck by the first strike can be struck again.
    /// </summary>
    public readonly float HitStart2, HitEnd2;
    /// <summary>The clip strikes twice.</summary>
    public bool HasSecondStrike => HitEnd2 > HitStart2;
    /// <summary>Full extension of the strike (normalized): the body closes the distance to the target until here.</summary>
    public readonly float Impact;
    /// <summary>From here the next attack of the chain starts (a press buffered earlier fires here).</summary>
    public readonly float ChainOpen;
    /// <summary>From here moving, dodging or blocking ends the attack (the limb is back in the guard).</summary>
    public readonly float MoveCancel;
    /// <summary>Horizontal distance (m) from the hips to the striking limb's bone at full extension.</summary>
    public readonly float Reach;
    /// <summary>Root travel (m, forward) of the clip from StartAt to the impact: the step the clip itself takes.</summary>
    public readonly float StepToImpact;
    /// <summary>Seconds the attacker freezes when the strike connects (hit stop).</summary>
    public readonly float HitStop;
    /// <summary>Animator state that plays it, or null: the unarmed chain's states (PlayerAnimator).</summary>
    public readonly string State;
    /// <summary>A weapon strikes: the held weapon's blade (Base → Punta) sweeps, not the limb's bone (P42).</summary>
    public readonly bool Armed;
    /// <summary>The clip is mocap that plays with the Humanoid Foot IK (CMU): the feet rig takes its foot goals (PlayerRig).</summary>
    public readonly bool FootIK;
    /// <summary>A two-handed blow (P44): the weapon follows the line of both hands (HandGrip.AimTwoHanded).</summary>
    public readonly bool TwoHanded;
    /// <summary>In a two-handed blow the blade runs past the left hand (the actor's left hand led); otherwise past the right.</summary>
    public readonly bool LeftLeads;
    /// <summary>
    /// Shortest the clip's own step gets for a target already close (fraction): half by default, shorter the planted
    /// foot would skate. The karate blows (P46) step in on every blow of the chain and may give up their whole step.
    /// </summary>
    public readonly float MinStepScale;
    /// <summary>
    /// Pace of each phase (P50), on top of <see cref="Rate"/>: the wind-up until HitStart, the strike until HitEnd and
    /// the recovery. A weapon's weight shows in it: the kanabo loads slowly, strikes fast and settles with its inertia.
    /// </summary>
    public readonly float WindUpPace, StrikePace, RecoveryPace;
    /// <summary>
    /// Least the body steps forward into the blow (m) by the impact, with or without a target (P50): the weight going
    /// into a heavy weapon's swing. 0: only the clip's own step and the approach to a target.
    /// </summary>
    public readonly float CommitStep;
    /// <summary>
    /// Longest the clip's own step carries the body with no target in reach (m; 0: the whole step, P50). The katana's
    /// lunging thrust travels 3 m to its impact: with nobody in front it would cross half a room.
    /// </summary>
    public readonly float MaxFreeStep;

    public AttackData(string name, string clip, float length, float rate, float startAt, HumanBodyBones limb, float limbRadius,
                      float hitStart, float impact, float hitEnd, float chainOpen, float moveCancel, float reach, float stepToImpact, float hitStop,
                      string state = null, bool armed = false, bool footIK = false, bool twoHanded = false, bool leftLeads = false,
                      float minStepScale = 0.5f, float windUpPace = 1f, float strikePace = 1f, float recoveryPace = 1f, float commitStep = 0f,
                      float maxFreeStep = 0f, float hitStart2 = 0f, float hitEnd2 = 0f)
    {
        HitStart2 = hitStart2; HitEnd2 = hitEnd2;
        MaxFreeStep = Mathf.Max(0f, maxFreeStep);
        MinStepScale = minStepScale;
        Name = name; Clip = clip; Length = length; Rate = rate; StartAt = startAt; Limb = limb; LimbRadius = limbRadius;
        HitStart = hitStart; Impact = impact; HitEnd = hitEnd; ChainOpen = chainOpen; MoveCancel = moveCancel; Reach = reach;
        StepToImpact = stepToImpact; HitStop = hitStop; State = state; Armed = armed; FootIK = footIK; TwoHanded = twoHanded; LeftLeads = leftLeads;
        WindUpPace = Mathf.Max(0.1f, windUpPace); StrikePace = Mathf.Max(0.1f, strikePace); RecoveryPace = Mathf.Max(0.1f, recoveryPace);
        CommitStep = Mathf.Max(0f, commitStep);
    }

    /// <summary>The pace (multiplier of the Animator's speed) at normalized time <paramref name="n"/> of the clip (P50).</summary>
    public float PaceAt(float n) => n < HitStart ? WindUpPace : n < HitEnd ? StrikePace
                                  : HasSecondStrike && n >= HitStart2 && n < HitEnd2 ? StrikePace : RecoveryPace;

    /// <summary>Seconds from the start of the attack to normalized time <paramref name="n"/> of its clip (each phase at its pace).</summary>
    public float SecondsTo(float n)
    {
        float from = StartAt;
        float seconds = Segment(ref from, Mathf.Min(n, HitStart), WindUpPace);
        seconds += Segment(ref from, Mathf.Min(n, HitEnd), StrikePace);
        seconds += Segment(ref from, n, RecoveryPace);
        return seconds * Length / Rate;
    }

    private static float Segment(ref float from, float to, float pace)
    {
        if (to <= from) return 0f;
        float span = (to - from) / pace;
        from = to;
        return span;
    }
}

/// <summary>
/// The unarmed attacks and hit reactions: since P46 karate, all CMU mocap of one actor — the light chain
/// oi-zuki → oi-zuki → mawashi-geri, the heavy front kick (P37) and the side kick that closes the chain — and the
/// reactions to a hit (Quaternius). The jab and cross clips (Quaternius) stay for the archer's tantō. Moments measured on Ch45 (CombatClipReview). Shared by the combat states,
/// PlayerAnimator and the Editor tool that builds the controller.
/// </summary>
public static class CombatTimings
{
    // ─── Clips (sub-clip names) ──────────────────────────────────────────────────
    public const string JabClip      = "Punch_Jab";
    public const string CrossClip    = "Punch_Cross";
    public const string KickClip     = "Kick_Front";
    // The karate chain (P46, CMU subject 135, the martial arts walks): stepping punches and kicks
    public const string OiZukiRClip  = "OiZuki_R";      // right lunge punch, stepping in (J1)
    public const string OiZukiLClip  = "OiZuki_L";      // left lunge punch, the next step (J2)
    public const string MawashiClip  = "Mawashi_Geri";  // right roundhouse kick to the head (J3)
    public const string YokoClip     = "Yoko_Geri";     // right side kick with a cross step (K closing the chain after J1)
    // P47 (ACCAD Male2): the circular hand strike and the spinning finisher
    public const string HookClip     = "Mawashi_Zuki";          // right hook, the rear hand's circular blow (J3)
    public const string SpinKickClip = "Ushiro_Mikazuki_Geri";  // right reverse spinning crescent kick (K closing the full chain)

    // ─── Each weapon's own moves (P44, CMU mocap) ─────────────────────────────────
    // The katana: two-handed cuts of one continuous practice (subject 2), so the chain flows from one into the next
    public const string KatanaKesaClip  = "Katana_Kesa";   // diagonal cut from the upper right (J1)
    public const string KatanaGyakuClip = "Katana_Gyaku";  // diagonal cut back from the upper left (J2)
    public const string KatanaYokoClip  = "Katana_Yoko";   // horizontal cut (J3)
    public const string KatanaMenClip   = "Katana_Men";    // overhead vertical cut (K)
    public const string KatanaGuardClip = "Katana_Guard";  // the guard, both hands on the hilt (stance)
    // Since P50 (2026-11-03) the katana's chain and heavy blow are Quaternius's hand-keyed sword series (UAL2), shared
    // with the light warrior; the CMU cuts above stay for the bosses
    public const string KatanaRisingClip   = "Sword_Regular_A"; // rising cut from the hip into a deep lunge (J1)
    public const string KatanaDiagonalClip = "Sword_Regular_B"; // descending diagonal from the high guard, into a lunge (J2)
    public const string KatanaSpinClip     = "Sword_Regular_C"; // spinning cut, the body turning round (J3)
    public const string KatanaLungeClip    = "Sword_Dash";      // a lunging thrust that carries the body in (K)
    // The kanabo: the whole body behind each blow
    public const string KanaboChopClip  = "Kanabo_Chop";   // overhead two-handed chop (subject 79)
    public const string KanaboSwingClip = "Kanabo_Swing";  // full horizontal swing, the hips turning through (subject 124)
    public const string KanaboGuardClip = "Kanabo_Guard";  // the club loaded on the shoulder (stance)

    // ─── The combat slide (Q, P44): in place, the dodge state moves the body ─────
    public const string SlideSideInClip   = "Slide_Side_In";   // a deep sidestep to the right, down into the low stance
    public const string SlideSideOutClip  = "Slide_Side_Out";  // the trailing foot closing in, back up
    public const string SlideLungeInClip  = "Slide_Lunge_In";  // down into a deep lunge forward
    public const string SlideLungeOutClip = "Slide_Lunge_Out"; // back up from it

    // ─── Attacks ─────────────────────────────────────────────────────────────────
    // GDD §5.6: light attacks ~0.25 s apart, up to 3; §5.7: the kick is slower (0.8 s) and leaves the
    // player open if it misses; §5.9: J → J → K. The rates make the chain land a blow every ~0.25 s.
    // Measured (rate 1): jab — the left fist goes out at 0.15–0.20 and holds 0.59 m out to 0.35;
    // cross — the right fist goes out at 0.15–0.25 and holds 0.52 m out to 0.50; hook — a step in of
    // 0.38 m, then the right fist sweeps from the right side to the center, 0.56 m out at head height, at
    // 0.42–0.60; kick — the right foot rises from 0.30, reaches 0.77 m out at hip height at 0.48 while the
    // body steps 0.37 m in, and comes down by 0.80.

    // P46, the karate chain (rate 1, measured on Ch45 with CombatClipReview, Logs/CombatClips/timeline.csv): oi-zuki R —
    // the body steps in 0.40 m and the right fist goes out at 0.40–0.50 to 0.63 m at head height, then holds (a kata
    // holds the punch: the left one starts from that same pose); oi-zuki L — the same, mirrored, the fist out at
    // 0.45–0.55 to 0.65 m; mawashi-geri — from the left-forward stance the right foot rises at 0.20–0.32 to 0.82 m out
    // at head height (1.40 m) while the body steps 0.50 m in, comes down by 0.54 into a low stance and rises back up,
    // turning into the stance, by the end; yoko-geri — a cross step, the right foot chambers at 0.25–0.38 and goes out sideways at 0.43, 0.90 m at
    // 1.26 m high, back down by 0.62. Each clip is turned so its strike points forward (PlayerAnimationSetup).

    // P58 (2026-11-27): the unarmed blows play each phase faster than the measured clip (AttackData.PaceAt, at runtime):
    // the wind-up and the return to the guard, which made the punches feel slow next to the enemies; the strike keeps
    // most of its pace so the blow still reads. The heavy kick that misses still leaves the player open (MissedRecovery).
    private const float PunchWindUp = 1.3f, PunchStrike = 1.1f, PunchRecovery = 1.3f;
    private const float KickWindUp = 1.2f, KickStrike = 1.05f, KickRecovery = 1.2f;

    /// <summary>J1: right lunge punch (oi-zuki), stepping in, straight to the head. Its step is entered at 0.20.</summary>
    public static readonly AttackData OiZukiR = new AttackData("OiZuki R", OiZukiRClip, 1.0f, 1.4f, 0.20f, HumanBodyBones.RightHand, 0.12f,
        0.40f, 0.50f, 0.58f, 0.55f, 0.70f, 0.63f, 0.40f, 0.06f, footIK: true, minStepScale: 0f, windUpPace: PunchWindUp, strikePace: PunchStrike, recoveryPace: PunchRecovery);

    /// <summary>J2: left lunge punch, the next step in, from the pose J1 holds.</summary>
    public static readonly AttackData OiZukiL = new AttackData("OiZuki L", OiZukiLClip, 1.067f, 1.4f, 0.20f, HumanBodyBones.LeftHand, 0.12f,
        0.45f, 0.55f, 0.62f, 0.60f, 0.72f, 0.65f, 0.43f, 0.06f, footIK: true, minStepScale: 0f, windUpPace: PunchWindUp, strikePace: PunchStrike, recoveryPace: PunchRecovery);

    /// <summary>Animator states of the kicks that close the chain after J2 and after J3 (P47).</summary>
    public const string MawashiState = "HeavyComboMawashi", SpinKickState = "HeavyComboSpin";

    /// <summary>
    /// K closing the chain after J2 (P47; J3 until then): right roundhouse kick to the head (mawashi-geri), from the
    /// left-foot-forward stance the second oi-zuki leaves.
    /// </summary>
    public static readonly AttackData Mawashi = new AttackData("Mawashi-geri", MawashiClip, 2.267f, 1.6f, 0.092f, HumanBodyBones.RightFoot, 0.15f,
        0.264f, 0.321f, 0.367f, 0.516f, 0.574f, 0.82f, 0.50f, 0.08f, MawashiState, footIK: true, minStepScale: 0f, windUpPace: KickWindUp, strikePace: KickStrike, recoveryPace: KickRecovery);

    /// <summary>
    /// J3 (P47): right hook (mawashi-zuki), the rear hand's circular blow with the hips turning into it, from the
    /// left-foot-forward stance the second oi-zuki leaves (ACCAD Male2, E6). The chain stays at three blows (GDD §5.6).
    /// Measured on Ch45 (CombatClipReview, 2026-10-31): the fist leaves the chamber at 0.28, reaches 0.59 m at head
    /// height (1.45 m) at 0.35 and is back by 0.45; the body settles into the guard by 0.65; no step of its own.
    /// </summary>
    public static readonly AttackData Hook = new AttackData("Mawashi-zuki", HookClip, 1.2f, 1.4f, 0.12f, HumanBodyBones.RightHand, 0.12f,
        0.28f, 0.35f, 0.40f, 0.50f, 0.65f, 0.59f, 0f, 0.07f, footIK: true, minStepScale: 0f, windUpPace: PunchWindUp, strikePace: PunchStrike, recoveryPace: PunchRecovery);

    /// <summary>
    /// K closing the full chain (after J3, P47): a right reverse spinning crescent kick (ushiro mikazuki-geri), the
    /// body turning round as the foot sweeps across at head height (ACCAD Male2, G20). The most elaborate finisher.
    /// Measured on Ch45 (2026-10-31): the body spins until 0.40, the foot sweeps across the front at 0.43–0.57 and
    /// meets it at 0.50, 0.87 m out at 1.22 m high, and is down by 0.75; no step forward of its own.
    /// </summary>
    public static readonly AttackData SpinKick = new AttackData("Ushiro mikazuki-geri", SpinKickClip, 1.6f, 1.15f, 0.10f, HumanBodyBones.RightFoot, 0.15f,
        0.43f, 0.50f, 0.57f, 0.80f, 0.80f, 0.87f, 0f, 0.10f, SpinKickState, footIK: true, minStepScale: 0f, windUpPace: KickWindUp, strikePace: KickStrike, recoveryPace: KickRecovery);

    /// <summary>K: right front kick (mae-geri: weight shift, chamber, kick, step down into the stance).</summary>
    public static readonly AttackData Kick = new AttackData("Kick", KickClip, 1.133f, 1.2f, 0f, HumanBodyBones.RightFoot, 0.15f,
        0.38f, 0.48f, 0.58f, 0.82f, 0.82f, 0.77f, 0.37f, 0.09f, footIK: true, windUpPace: KickWindUp, strikePace: KickStrike, recoveryPace: KickRecovery);

    /// <summary>Animator state of the side kick (it is not the heavy attack's own state, the front kick's).</summary>
    public const string YokoState = "HeavyComboAttack";

    /// <summary>K closing the light chain (J → J → K): a right side kick (yoko-geri) with a cross step, the hardest blow.</summary>
    public static readonly AttackData Yoko = new AttackData("Yoko-geri", YokoClip, 1.467f, 1.15f, 0.12f, HumanBodyBones.RightFoot, 0.15f,
        0.38f, 0.43f, 0.48f, 0.75f, 0.75f, 0.90f, 0.41f, 0.09f, YokoState, footIK: true, minStepScale: 0f, windUpPace: KickWindUp, strikePace: KickStrike, recoveryPace: KickRecovery);

    /// <summary>The light chain's blows, in order (GDD §5.6: up to 3).</summary>
    public static AttackData LightChain(int index) => index <= 1 ? OiZukiR : index == 2 ? OiZukiL : Hook;

    /// <summary>
    /// The kick that closes the chain (K after the J blow <paramref name="chainIndex"/>, P47): the side kick after the
    /// first oi-zuki, the roundhouse after the second (its own stance), the spinning crescent after the hook.
    /// </summary>
    public static AttackData ComboFinisher(int chainIndex) => chainIndex <= 1 ? Yoko : chainIndex == 2 ? Mawashi : SpinKick;

    /// <summary>The blow lands with a foot (a kick's sound, reactions and camera).</summary>
    public static bool IsKick(AttackData attack) =>
        attack != null && (attack.Limb == HumanBodyBones.RightFoot || attack.Limb == HumanBodyBones.LeftFoot);

    /// <summary>
    /// The attack's clip is mocap (CMU) and plays with the Humanoid Foot IK, as PlayerAnimationSetup and
    /// WeaponSetup set its state; the feet rig takes the clip's foot goals for it (PlayerRig, P31).
    /// </summary>
    public static bool UsesFootIK(AttackData attack) => attack != null && attack.FootIK;

    /// <summary>
    /// The blow's clip glides on its feet (2026-12-01): Sword_Dash, the katana's and the yari's heavy blow, skids its
    /// front foot 3.2 m along the ground with the body. Its feet are not held (held, the leg stretched behind the body).
    /// </summary>
    public static bool Glides(AttackData attack) => attack != null && attack.StepToImpact > GlideStep;

    /// <summary>A step (m) longer than a lunge can take on planted feet: the clip glides.</summary>
    public const float GlideStep = 2f;

    /// <summary>Most light attacks in a chain (GDD §5.6).</summary>
    public const int MaxLightChain = 3;

    /// <summary>The chain restarts if more than this passes between two attack inputs (GDD §5.9).</summary>
    public const float ComboResetTime = 0.5f;

    // ─── The combat slide (Q, GDD §5.5; P44) ──────────────────────────────────────
    // A low, fast slide in the chosen direction instead of the roll it was: the body drops into a deep
    // stance (the CMU sidestep or lunge, mirrored for the other side) and glides, accelerating at once and
    // slowing down progressively, while it keeps facing its opponent.

    /// <summary>Seconds of the glide (GDD: ~0.5 s of displacement).</summary>
    public const float SlideDodgeTime = 0.5f;
    /// <summary>Seconds invulnerable from its start (GDD: ~0.2 s).</summary>
    public const float SlideDodgeIFrames = 0.2f;
    /// <summary>Seconds before another one (GDD: 1 s).</summary>
    public const float SlideDodgeCooldown = 1f;
    /// <summary>Distance (m) of the whole glide.</summary>
    public const float SlideDodgeDistance = 2.6f;
    /// <summary>Share of the glide spent accelerating to its top speed (the rest slows it down to a stop).</summary>
    public const float SlideDodgeRise = 0.15f;
    /// <summary>Fastest the held direction bends the glide (°/s): control of the direction without a U-turn.</summary>
    public const float SlideDodgeSteer = 240f;
    /// <summary>Height of the body's capsule during the glide (fraction of standing): the stance is low.</summary>
    public const float SlideDodgeCapsule = 0.72f;
    /// <summary>Seconds the drop into the stance lasts (the "in" clip, fitted to it).</summary>
    public const float SlideDodgeDrop = 0.2f;
    /// <summary>Seconds the recovery out of the stance lasts (the "out" clip, fitted to it).</summary>
    public const float SlideDodgeRecover = 0.3f;
    /// <summary>From here (s) an attack press answers with the attack (after the invulnerability).</summary>
    public const float SlideDodgeAttackFrom = 0.22f;
    /// <summary>From here (s) a held direction hands the glide over to the run with the speed it carries.</summary>
    public const float SlideDodgeMoveOutFrom = 0.38f;
    /// <summary>Farthest (m) an opponent the slide keeps facing.</summary>
    public const float SlideDodgeFacingRange = 6f;

    // ─── Parry and counter (L, P44: outside the GDD) ──────────────────────────────
    /// <summary>
    /// Seconds after raising the guard in which a frontal melee blow is parried instead of blocked: no
    /// damage and the attacker staggers. Holding the guard longer is the GDD's block (−70 %).
    /// </summary>
    public const float ParryWindow = 0.2f;
    /// <summary>
    /// Seconds the guard must stay down before raising it again opens a parry window: mashing L (or a slide out of
    /// the guard and back) is not a parry, only a guard raised in time is.
    /// </summary>
    public const float ParryRearm = 0.4f;
    /// <summary>Seconds after a parry in which J or K answer with a counter.</summary>
    public const float CounterWindow = 0.8f;
    /// <summary>Damage of a counter, relative to the attack's own.</summary>
    public const float CounterDamageScale = 1.5f;
    /// <summary>Seconds the attacker stays staggered after its blow was parried.</summary>
    public const float ParryStagger = 1.1f;

    // ─── Picking a weapon up (E, P42) ─────────────────────────────────────────────
    // Measured on Ch45 by WeaponSetup (Logs/WeaponClips/recoger.png): the right hand's lowest point and
    // how far in front of the body it is there.

    /// <summary>The clip (LowPoly "Gathering": a deep crouch, a hand down to the ground).</summary>
    public const string PickUpClip = "Gathering";
    /// <summary>The clip reaches down with the left hand: played mirrored, the right hand (that holds the weapon) does.</summary>
    public const bool PickUpMirror = true;
    /// <summary>Playback rate of the pickup.</summary>
    public const float PickUpRate = 1.4f;
    /// <summary>The right hand is at its lowest (0.26 m above the floor), on the weapon: it is taken here (normalized).</summary>
    public const float PickUpGrab = 0.35f;
    /// <summary>Horizontal distance (m) from the body's axis to the right hand at the grab.</summary>
    public const float PickUpReach = 0.35f;
    /// <summary>From here moving ends the pickup (normalized): the body is back up.</summary>
    public const float PickUpMoveCancel = 0.6f;
    /// <summary>The pickup is over (normalized).</summary>
    public const float PickUpEnd = 0.68f;
}
