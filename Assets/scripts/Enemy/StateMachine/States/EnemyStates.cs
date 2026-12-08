using UnityEngine;

// The states of an enemy's AI (GDD §21: basic enemies Idle → Detect → Approach → Attack → Defend → Search →
// Return; bosses add analysis of the distance, repositioning, blocks and dodges; decisions P4, P40). One
// class per state, its transitions inside it (D2). Shared rules:
//  - an enemy notices the target inside its zone (EnemyZone); a fight follows it a leash beyond (P58: Enemy.KeepsFighting),
//    then the enemy searches where it lost it and goes back to its post, where it heals;
//  - it attacks only with a token (EnemyCoordinator) and gives it back when the attack ends;
//  - every attack has a wind-up (a heavy one holds it: the telegraph), a strike window that matches its
//    clip's measured active part (EnemyWeapon), and a recovery the player can punish;
//  - the archer fights with the bow (RangedCombat) until the target catches it, then draws its dagger
//    (SwitchingToMelee → MeleeCombat) and fights up close like the others; with the target far again it puts
//    the dagger away (SwitchingToRanged). It never shoots with the dagger out (P42).

// ────────────────────────────────────────────────────────────────────────────────
// Idle: guarding the post, or walking the zone's patrol route
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyIdleState : EnemyState
{
    private int _waypoint;
    private float _waitUntil, _lookYaw, _nextLook;

    public EnemyIdleState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    public override void Enter()
    {
        base.Enter();
        enemy.Stop();
        enemy.Anim.PlayLocomotion();
        enemy.Guarding = false;
        EnemyCoordinator.Release(enemy);
        EnemyCoordinator.StopWaiting(enemy);
        _lookYaw = enemy.PostRotation.eulerAngles.y;
        if (enemy.Meditating) enemy.Anim.PlayMeditation(0.3f);
        else if (enemy.Celebrating) enemy.Anim.PlayCelebration(enemy.Celebrates == CelebrationPose.Sitting, 0.3f);
    }

    public override void Exit()
    {
        base.Exit();
        // Out of its meditation for good once anything draws it away (Engage, a blow); ResetToPost kneels it again
        enemy.Meditating = false;
        // Sobered by the fight (the same): it gets up from its seat, not in a blink
        if (enemy.Celebrating && enemy.Celebrates == CelebrationPose.Sitting) enemy.Anim.PlayLocomotion(0.5f);
        enemy.Celebrating = false;
        enemy.Anim.SetSway(0f);
    }

    /// <summary>How near a celebrating enemy notices the target it sees (drunk, it does not look around).</summary>
    public const float CelebratingSight = 5f;

    public override void Tick(float dt)
    {
        // Kneeling at its post, it waits (its arena engages it, Enemy.Engage)
        if (enemy.Meditating)
        {
            enemy.Stop();
            enemy.Face(enemy.PostRotation * Vector3.forward, dt, 0.3f);
            return;
        }
        EnemyPerception p = enemy.Perception;
        if (enemy.Celebrating)
        {
            enemy.Stop();
            enemy.Anim.SetSway(enemy.Celebrates == CelebrationPose.Drunk ? 1f : 0f);
            enemy.Face(enemy.PostRotation * Vector3.forward, dt, 0.3f);
            bool near = p.Target != null && (p.Target.position - enemy.transform.position).sqrMagnitude < CelebratingSight * CelebratingSight;
            if (p.CanSee && near && enemy.TargetInZone && enemy.TargetAlive) { stateMachine.ChangeState(enemy.ChaseState); return; }
            if (p.HasNoise && (enemy.Zone == null || enemy.Zone.Contains(p.NoisePosition))) stateMachine.ChangeState(enemy.InvestigateState);
            return;
        }
        if (p.CanSee && enemy.TargetInZone && enemy.TargetAlive) { stateMachine.ChangeState(enemy.ChaseState); return; }
        if (p.HasNoise && (enemy.Zone == null || enemy.Zone.Contains(p.NoisePosition))) { stateMachine.ChangeState(enemy.InvestigateState); return; }

        Transform[] route = enemy.Zone != null ? enemy.Zone.Patrol : null;
        if (route != null && route.Length > 0)
        {
            Vector3 point = route[_waypoint % route.Length].position;
            if (Time.time < _waitUntil) { enemy.Stop(); return; }
            enemy.MoveTo(point, enemy.Data.walkSpeed);
            enemy.FaceMovement(dt);
            Vector3 to = point - enemy.transform.position;
            to.y = 0f;
            if (to.magnitude < 0.6f) { _waypoint++; _waitUntil = Time.time + 1.5f; }
            return;
        }

        // Standing guard: now and then it looks a little to one side and the other
        if (Time.time >= _nextLook)
        {
            _nextLook = Time.time + Random.Range(2.5f, 4f);
            _lookYaw = enemy.PostRotation.eulerAngles.y + Random.Range(-45f, 45f);
        }
        enemy.Face(Quaternion.Euler(0f, _lookYaw, 0f) * Vector3.forward, dt, 0.15f);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Investigate: goes to look where something was heard or the target was last seen
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyInvestigateState : EnemyState
{
    private Vector3 _point, _origin;
    private float _arrivedAt;
    private bool _arrived;
    private int _searchesLeft;

    /// <summary>Points around where the target was lost that a fighter searches before looking around (P58).</summary>
    public const int SearchPoints = 2;
    /// <summary>Farthest (m) from where the target was lost it searches.</summary>
    public const float SearchRadius = 5f;

    public EnemyInvestigateState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>Where it went to look (tests).</summary>
    public Vector3 Point => _point;

    public override void Enter()
    {
        base.Enter();
        EnemyPerception p = enemy.Perception;
        _point = _origin = p.HasNoise ? p.NoisePosition : p.LastKnownPosition;
        p.ClearNoise();
        _arrived = false;
        // A fighter that lost the target searches around where it was (P58); a guard that heard something only looks
        _searchesLeft = enemy.WasEngaged ? SearchPoints : 0;
        enemy.Anim.PlayLocomotion();
        EnemyCoordinator.Release(enemy);
        enemy.ResetEngagement();
    }

    public override void Tick(float dt)
    {
        EnemyPerception p = enemy.Perception;
        // Searching after a fight it takes the target up again within the leash; a guard, only inside its zone
        bool found = enemy.WasEngaged ? enemy.TargetInLeash : enemy.TargetInZone;
        if (p.CanSee && found && enemy.TargetAlive) { stateMachine.ChangeState(enemy.ChaseState); return; }
        if (p.HasNoise) { _point = p.NoisePosition; p.ClearNoise(); _arrived = false; }

        if (!_arrived)
        {
            enemy.MoveTo(_point, enemy.WasEngaged ? enemy.Data.runSpeed * 0.6f : enemy.Data.walkSpeed * 1.3f);
            enemy.FaceMovement(dt);
            Vector3 to = _point - enemy.transform.position;
            to.y = 0f;
            if (to.magnitude < 1f || Elapsed > 12f)
            {
                if (_searchesLeft > 0 && NextSearchPoint()) { _searchesLeft--; return; }
                _arrived = true; _arrivedAt = Time.time; enemy.Stop();
            }
            return;
        }
        // Looks around, then goes back to its post
        enemy.Face(Quaternion.Euler(0f, Mathf.Sin((Time.time - _arrivedAt) * 1.7f) * 80f, 0f) * enemy.transform.forward, dt, 0.25f);
        if (Time.time - _arrivedAt > enemy.Data.investigateTime) stateMachine.ChangeState(enemy.ReturnState);
    }

    /// <summary>A point on the NavMesh within SearchRadius of where the target was lost, to look next.</summary>
    private bool NextSearchPoint()
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 r = Random.insideUnitCircle * SearchRadius;
            Vector3 candidate = _origin + new Vector3(r.x, 0f, r.y);
            if (!UnityEngine.AI.NavMesh.SamplePosition(candidate, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            _point = hit.position;
            return true;
        }
        return false;
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Chase: runs to the target inside its zone
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyChaseState : EnemyState
{
    public EnemyChaseState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    public override void Enter()
    {
        base.Enter();
        enemy.Anim.PlayLocomotion();
        if (enemy.NextAttackTime < Time.time) enemy.ScheduleNextAttack(-0.3f);
        // Entering the fight (not from another of its fighting states): the engagement starts and the group is alerted
        EnemyState from = stateMachine.PreviousState;
        if (from == null || from == enemy.IdleState || from == enemy.InvestigateState || from == enemy.ReturnState)
        {
            enemy.ResetEngagement();
            enemy.WasEngaged = true;
            if (!enemy.AlertedByGroup && !enemy.IsBoss) EnemyCoordinator.Alert(enemy);
        }
    }

    public override void Tick(float dt)
    {
        EnemyPerception p = enemy.Perception;
        if (EnemyCombatState.GivesUp(enemy, stateMachine)) return;
        if (!p.CanSee && p.TimeSinceSeen > enemy.Data.loseTime) { stateMachine.ChangeState(enemy.InvestigateState); return; }

        Vector3 goal = p.CanSee ? p.TargetFeet : p.LastKnownPosition;
        // An archer fights from as far as it sees (it shoots, and walks closer only when out of its band)
        float engage = enemy.IsRanged ? enemy.Data.sightRange : enemy.Data.preferredMax + 0.6f;
        if (p.CanSee && p.Distance <= engage) { stateMachine.ChangeState(enemy.CombatState); return; }

        enemy.MoveTo(goal, enemy.Data.runSpeed);
        enemy.FaceMovement(dt);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Combat: keeps its distance and slot, defends, and attacks when it holds a token
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyCombatState : EnemyState
{
    private PlayerState _lastTargetState;
    private float _nextMove;
    private bool _punishRolled;

    public EnemyCombatState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    public override void Enter()
    {
        base.Enter();
        enemy.Anim.PlayLocomotion(0.15f);
        _nextMove = 0f;
    }

    public override void Tick(float dt)
    {
        EnemyPerception p = enemy.Perception;
        EnemyData d = enemy.Data;
        if (GivesUp(enemy, stateMachine)) return;
        if (!p.CanSee && p.TimeSinceSeen > d.loseTime) { stateMachine.ChangeState(enemy.InvestigateState); return; }

        float distance = p.Distance;
        Vector3 target = p.TargetFeet;
        enemy.FaceTarget(dt);

        if (React(distance)) return;

        if (enemy.IsRanged)
        {
            if (ArcherSwitch(distance)) return;
            if (enemy.UsesBow) { Ranged(distance, target); return; }
        }

        // The opening the player leaves (a whiffed blow's recovery, a hit reaction): punish it
        bool open = TargetOpen();
        if (!open) _punishRolled = false;
        bool punish = open && !_punishRolled && distance <= MaxReach() + 0.3f;
        if (punish) { _punishRolled = true; punish = Random.value < d.punishChance; }

        // A turn is asked for within a short run of its reach (P58: a far holder kept the only melee turn from the others)
        if ((Time.time >= enemy.NextAttackTime || punish) && distance <= MaxReach() + RequestMargin && EnemyCoordinator.Request(enemy))
        {
            // Its turn came while it waited on the outer ring: it steps in first, rather than lunging from there
            if (!enemy.IsBoss && distance > enemy.WaitingDistance + StepInMargin && EnemyCoordinator.HeldFor(enemy) < StepInTime)
            {
                enemy.MoveTo(target, d.runSpeed);
                return;
            }
            int attack = enemy.ChooseAttack(distance);
            if (attack >= 0)
            {
                enemy.AttackState.Prepare(attack);
                stateMachine.ChangeState(enemy.AttackState);
                return;
            }
            // Holding a token out of reach: close in
            enemy.MoveTo(target, d.runSpeed);
            return;
        }

        // Waiting: its slot around the target, in its distance band. Since P58 only the one whose turn comes next waits
        // there (ready to step in); the others keep an outer ring, circling slowly round their slots, so they press and
        // surround without crowding the player. A boss fights alone and always waits in its band
        if (Time.time < _nextMove) return;
        _nextMove = Time.time + 0.25f;
        float ring = enemy.WaitingDistance;
        if (!enemy.IsBoss && !EnemyCoordinator.HasToken(enemy) && !EnemyCoordinator.IsNext(enemy)) ring += OuterRing;
        float orbit = enemy.IsBoss ? 0f : Mathf.Sin((Time.time + _orbitPhase) * OrbitRate) * OrbitAngle;
        float yaw = (EnemyCoordinator.SlotAngle(enemy, target) + orbit) * Mathf.Deg2Rad;
        Vector3 slot = target + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * ring;
        // Too close: step back to where it waits (not a fixed 1.5 m: since P44 the bosses wait at ~0.9 m, and that
        // step left them out of their cuts' reach, with only the lunge to open with)
        if (distance < enemy.PreferredMin) slot = target - enemy.ToTarget * ring;
        enemy.MoveTo(slot, d.strafeSpeed);
    }

    /// <summary>Metres beyond its waiting distance the enemies without the next turn wait (P58).</summary>
    public const float OuterRing = 1.4f;
    /// <summary>How far (degrees) and how fast (rad/s) a waiting enemy drifts round its slot: it circles instead of standing.</summary>
    /// (±10°: two neighbours drifting toward each other still keep 40° of the 60° between slots.)
    private const float OrbitAngle = 10f, OrbitRate = 0.7f;
    /// <summary>A turn is asked for within this (m) beyond its farthest reach.</summary>
    private const float RequestMargin = 1.5f;
    /// <summary>A holder farther than its waiting distance plus this (m) steps in for up to StepInTime (s) before choosing.</summary>
    private const float StepInMargin = 0.4f, StepInTime = 0.8f;

    private readonly float _orbitPhase = Random.Range(0f, 10f);

    /// <summary>
    /// The fight ends for <paramref name="enemy"/> (Enemy.KeepsFighting, P58): a dead target sends it back to its post; a
    /// target beyond the leash or out of reach for too long, to search where it was last known. True if the state changed.
    /// </summary>
    public static bool GivesUp(Enemy enemy, EnemyStateMachine stateMachine)
    {
        if (enemy.KeepsFighting()) return false;
        stateMachine.ChangeState(enemy.TargetAlive ? (EnemyState)enemy.InvestigateState : enemy.ReturnState);
        return true;
    }

    /// <summary>
    /// The archer draws its dagger when the target comes within meleeEnterDistance and puts it away when the
    /// target is beyond meleeExitDistance again (farther: no flicker between the two).
    /// </summary>
    private bool ArcherSwitch(float distance)
    {
        EnemyData d = enemy.Data;
        if (!d.HasDagger) return false;
        // (2026-11-28, Axel: "los arqueros si te acercas mucho deben pelear, no huir") the dagger comes out where the
        // archer used to back away (retreatDistance), and goes back a few metres farther (no flicker)
        bool toMelee = enemy.Mode == Enemy.ArcherMode.RangedCombat && distance <= Mathf.Max(d.meleeEnterDistance, d.retreatDistance);
        bool toRanged = enemy.Mode == Enemy.ArcherMode.MeleeCombat && distance >= Mathf.Max(d.meleeExitDistance, d.retreatDistance + 3f);
        if (!toMelee && !toRanged) return false;
        enemy.SwitchWeaponState.Prepare(toMelee);
        stateMachine.ChangeState(enemy.SwitchWeaponState);
        return true;
    }

    /// <summary>Guards or dodges once, when the target starts an attack in front of it.</summary>
    private bool React(float distance)
    {
        PlayerMovement target = enemy.Perception.TargetMovement;
        PlayerState s = target != null ? target.StateMachine?.CurrentState : null;
        bool started = s is PlayerAttackState && s != _lastTargetState;
        _lastTargetState = s;
        if (!started || distance > 3.2f) return false;
        Vector3 toMe = enemy.transform.position - target.transform.position;
        toMe.y = 0f;
        if (Vector3.Angle(target.transform.forward, toMe) > 60f) return false; // not aimed at it

        float roll = Random.value;
        if (roll < enemy.Data.dodgeChance) { stateMachine.ChangeState(enemy.DodgeState); return true; }
        if (roll < enemy.Data.dodgeChance + enemy.BlockChance) { stateMachine.ChangeState(enemy.BlockState); return true; }
        return false;
    }

    /// <summary>The target cannot defend now: recovering from its own blow, hurt, or landing hard.</summary>
    private bool TargetOpen()
    {
        PlayerMovement target = enemy.Perception.TargetMovement;
        if (target == null) return false;
        PlayerState s = target.StateMachine?.CurrentState;
        if (s == target.HurtState) return true;
        return s is PlayerAttackState attack && attack.Progress >= 0.7f;
    }

    private float MaxReach()
    {
        float r = 0f;
        foreach (EnemyAttack a in enemy.Data.attacks)
            if (a.state != EnemyAnimator.ShootName) r = Mathf.Max(r, a.reach);
        return r;
    }

    private void Ranged(float distance, Vector3 target)
    {
        EnemyData d = enemy.Data;
        if (distance < d.retreatDistance)
        {
            // An archer with a dagger stands and fights; one without backs away
            if (d.HasDagger) { enemy.SwitchWeaponState.Prepare(true); stateMachine.ChangeState(enemy.SwitchWeaponState); }
            else stateMachine.ChangeState(enemy.RepositionState);
            return;
        }
        if (Time.time >= enemy.NextAttackTime && enemy.Perception.CanSee && EnemyShootState.ClearShot(enemy) && EnemyCoordinator.Request(enemy))
        {
            stateMachine.ChangeState(enemy.ShootState);
            return;
        }
        // Keep the band: a little closer if too far, otherwise hold the post; with the line blocked, walk to
        // the nearest point beside it with a clear line to the target (behind cover it looks for an angle)
        if (Time.time < _nextMove) return;
        _nextMove = Time.time + 0.4f;
        bool clear = EnemyShootState.ClearShot(enemy);
        if (!clear && (_hasFiringPoint || FindFiringPoint(target)))
        {
            enemy.MoveTo(_firingPoint, d.runSpeed);
            Vector3 left = _firingPoint - enemy.transform.position;
            left.y = 0f;
            if (left.magnitude < 0.6f || Time.time > _firingPointUntil) _hasFiringPoint = false;
            return;
        }
        _hasFiringPoint = false;
        if (distance > d.preferredMax) enemy.MoveTo(target, d.walkSpeed);
        else enemy.Stop();
    }

    private Vector3 _firingPoint;
    private bool _hasFiringPoint;
    private float _firingPointUntil;
    private static readonly float[] Offsets = { 3f, -3f, 5f, -5f, 7f, -7f, 9f, -9f };

    /// <summary>The closest point beside the archer (on the NavMesh, in its zone) with a clear line to the target.</summary>
    private bool FindFiringPoint(Vector3 target)
    {
        EnemyPerception p = enemy.Perception;
        Vector3 side = Vector3.Cross(Vector3.up, enemy.ToTarget);
        Vector3 chest = p.TargetChest;
        foreach (float offset in Offsets)
        {
            Vector3 candidate = enemy.transform.position + side * offset;
            if (enemy.Zone != null && !enemy.Zone.Contains(candidate)) continue;
            if (!UnityEngine.AI.NavMesh.SamplePosition(candidate, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            Vector3 eye = hit.position + Vector3.up * p.EyeHeight;
            if (!p.Visible(eye, chest)) continue;
            _firingPoint = hit.position;
            _hasFiringPoint = true;
            _firingPointUntil = Time.time + 4f;
            return true;
        }
        return false;
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Attack: wind-up → strike (the measured window) → recovery, chaining its combo
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyAttackState : EnemyState
{
    public enum Phase { Windup, Strike, Recovery }

    private int _index;
    private EnemyAttack _attack;
    private int _hash;
    private float _hold, _recoverUntil, _waitClip;
    private bool _struck, _closed, _clipDone;

    public EnemyAttackState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>The attack being played.</summary>
    public EnemyAttack Attack => _attack;
    public Phase Current { get; private set; }

    /// <summary>A heavy blow between its wind-up and its strike: only a heavy hit interrupts it (hyper armor).</summary>
    public bool Committed => _attack != null && _attack.heavy && Current != Phase.Recovery;

    /// <summary>Normalized clip time of the attack (−1 before it starts).</summary>
    public float Progress => _attack != null ? enemy.Anim.Progress(_hash) : -1f;

    /// <summary>Chooses the attack for the next Enter.</summary>
    public void Prepare(int index) => _index = index;

    public override void Enter()
    {
        base.Enter();
        enemy.NotifyOpener(_index);
        Begin(_index);
    }

    /// <summary>
    /// Shortest wind-up (s, from the start of the clip to its strike window) of an opening blow and of a blow that
    /// continues a combo, for the common enemies (P58, 2026-11-27). The clips' own wind-ups were 0.16–0.24 s (the light
    /// warrior's first cut, 0.16 s; the raider's punches, 0.23 s): under a person's reaction time to a seen movement
    /// (~0.25 s) plus the press, so its warning outline (AttackWarning) could not be answered. A shorter wind-up plays
    /// slower until its strike (the strike itself keeps the clip's pace), so every blow can be read and blocked,
    /// dodged or beaten. The bosses keep part of their speed (<see cref="BossWindupScale"/>).
    /// </summary>
    public const float MinOpenerWindup = 0.42f, MinFollowUpWindup = 0.3f, BossWindupScale = 0.85f;

    private float _windupRate;

    /// <summary>Seconds from the start of the attack's clip to its strike window, at the pace it plays (tests).</summary>
    public float WindupSeconds { get; private set; }

    private void Begin(int index, bool followUp = false)
    {
        _index = index;
        _attack = enemy.Data.attacks[index];
        _hash = Animator.StringToHash(_attack.state);
        _hold = enemy.WindupHold(_attack);
        _struck = _closed = _clipDone = false;
        _waitClip = Time.time + 1f;
        Current = Phase.Windup;
        startTime = Time.time;
        enemy.Stop();
        enemy.Anim.RootMotion = _attack.rootMotion; // a dash or a charge moves with its clip
        float natural = _attack.activeStart * _attack.length / Mathf.Max(0.1f, _attack.rate);
        float least = (followUp ? MinFollowUpWindup : MinOpenerWindup) * (enemy.IsBoss ? BossWindupScale : 1f);
        _windupRate = natural < least && natural > 0.01f ? _attack.rate * natural / least : _attack.rate;
        WindupSeconds = Mathf.Max(natural, least);
        // A two-handed blow (P44) starts from a side-on stance: a longer fade turns the hips into it
        enemy.Anim.Play(_hash, _attack.twoHanded ? 0.14f : 0.08f, _windupRate);
        enemy.NotifyAttack(_attack);
        CombatEvents.RaiseWindUp(enemy.transform, StrikeOf(_attack), _attack.heavy, WeaponPoint());
    }

    /// <summary>What the attack strikes with (the feedback's sound).</summary>
    private StrikeKind StrikeOf(EnemyAttack attack) =>
        attack.bodyHit ? StrikeKind.Charge : attack.Unarmed ? EnemyWeapon.LimbKind(attack.limb)
        : enemy.Weapon != null ? enemy.Weapon.Kind : StrikeKind.Blade;

    /// <summary>Where the weapon is (the blade's tip, the fist or foot of an unarmed blow, or the chest).</summary>
    private Vector3 WeaponPoint()
    {
        Transform limb = _attack.Unarmed && enemy.Anim != null && enemy.Anim.Animator != null ? enemy.Anim.Animator.GetBoneTransform(_attack.limb) : null;
        if (limb != null) return limb.position;
        return enemy.Weapon != null && enemy.Weapon.Tip != null ? enemy.Weapon.Tip.position : enemy.transform.position + Vector3.up * 1.3f;
    }

    public override void Tick(float dt)
    {
        float p = Progress;
        if (p < 0f)
        {
            if (Time.time > _waitClip) End(); // the clip never started: give up
            return;
        }

        switch (Current)
        {
            case Phase.Windup:
                enemy.FaceTarget(dt, 1.2f);
                // A heavy blow holds its wind-up just before the strike: the telegraph
                if (_hold > 0f && p >= _attack.activeStart * 0.85f)
                {
                    enemy.Anim.SetSpeed(_attack.rate * 0.12f);
                    _hold -= dt;
                    if (_hold <= 0f) enemy.Anim.SetSpeed(_windupRate);
                }
                // The strike waits for the held wind-up to end (a charge's window opens in its first frames)
                if (p >= _attack.activeStart && _hold <= 0f)
                {
                    Current = Phase.Strike;
                    enemy.Anim.SetSpeed(_attack.rate); // the strike and the recovery at the clip's own pace
                    if (enemy.Weapon != null) enemy.Weapon.BeginStrike(_attack.damage, _attack.bodyHit, _attack.heavy, _attack.limb);
                    _struck = true;
                    CombatEvents.RaiseSwung(enemy.transform, StrikeOf(_attack), _attack.heavy, WeaponPoint());
                }
                break;

            case Phase.Strike:
                enemy.FaceTarget(dt, 0.25f); // committed: barely tracks
                float window = Mathf.Max(0.05f, (_attack.activeEnd - _attack.activeStart) * _attack.length / Mathf.Max(0.1f, _attack.rate));
                if (_attack.lunge > 0f) enemy.Shift(enemy.transform.forward * (_attack.lunge * dt / window));
                if (p >= _attack.activeEnd)
                {
                    Current = Phase.Recovery;
                    if (enemy.Weapon != null) enemy.Weapon.EndStrike();
                    _closed = true;
                }
                break;

            case Phase.Recovery:
                if (!_clipDone && p >= 0.97f)
                {
                    _clipDone = true;
                    _recoverUntil = Time.time + _attack.vulnerableAfter;
                    enemy.Anim.PlayLocomotion(0.15f);
                }
                if (!_clipDone) break;
                // Its combo: the next blow if the target is still in its reach
                if (_attack.next >= 0 && Time.time >= _recoverUntil - _attack.vulnerableAfter)
                {
                    EnemyAttack next = enemy.Data.attacks[_attack.next];
                    if (enemy.TargetAlive && enemy.Perception.Distance <= next.reach + 0.1f && Random.value < 0.8f)
                    {
                        Begin(_attack.next, true);
                        return;
                    }
                }
                if (Time.time >= _recoverUntil) End();
                break;
        }
    }

    private void End()
    {
        EnemyCoordinator.Release(enemy);
        enemy.ScheduleNextAttack();
        stateMachine.ChangeState(enemy.TargetAlive ? (EnemyState)enemy.CombatState : enemy.ReturnState);
    }

    public override void Exit()
    {
        if (enemy.Weapon != null) enemy.Weapon.EndStrike();
        enemy.Anim.RootMotion = false;
        enemy.Anim.SetSpeed(1f);
        if (stateMachine.CurrentState != this) EnemyCoordinator.Release(enemy);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Shoot (archer): draws, aims and releases an arrow at the clip's release
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyShootState : EnemyState
{
    private EnemyAttack _shot;
    private int _hash;
    private bool _released;
    private Arrow _nocked;          // on the string from the draw to the release (2026-11-29)
    private Transform _drawHand;

    /// <summary>Part of the draw (until the release, normalized) after which the arrow is on the string.</summary>
    private const float NockAt = 0.3f;
    private float _kaiUntil = -1f;  // holding at full draw until (−1: not yet)

    /// <summary>
    /// The kai (2026-11-29): the full draw held before the release, as in kyudo, half the archer's aimTime (0.25 to
    /// 0.6 s). The clip drew and loosed in 0.45 s, too quick to read; the hold keeps the aim on the target and gives the
    /// player the moment the warning promises.
    /// </summary>
    private float KaiSeconds => Mathf.Clamp(enemy.Data.aimTime * 0.5f, 0.25f, 0.6f);

    public EnemyShootState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>Drawing and aiming, the arrow not yet loosed (AttackWarning shows it).</summary>
    public bool Aiming => !_released;

    private static int _enemyMask = -1, _arrowMask = -1;
    private static int EnemyMask => _enemyMask >= 0 ? _enemyMask : (_enemyMask = LayerMask.GetMask("Enemy"));
    private static int ArrowMask => _arrowMask >= 0 ? _arrowMask : (_arrowMask = LayerMask.GetMask("Player", "Ground", "Obstacle"));

    /// <summary>
    /// A clear line from the bow to the target's chest: nothing solid and no other enemy in the way (an
    /// archer does not shoot into a wall or an ally).
    /// </summary>
    public static bool ClearShot(Enemy enemy)
    {
        EnemyPerception p = enemy.Perception;
        if (p.Target == null) return false;
        Vector3 from = enemy.BowMuzzle != null ? enemy.BowMuzzle.position : enemy.transform.position + Vector3.up * 1.5f;
        Vector3 to = p.TargetChest;
        Vector3 d = to - from;
        float length = d.magnitude;
        if (length < 0.1f) return true;
        int mask = p.BlockingLayers.value | EnemyMask;
        if (!Physics.Raycast(from, d / length, out RaycastHit hit, length, mask, QueryTriggerInteraction.Ignore)) return true;
        return hit.collider.transform.IsChildOf(enemy.transform) &&
               !Physics.Raycast(hit.point + d / length * 0.05f, d / length, length - hit.distance - 0.05f, mask, QueryTriggerInteraction.Ignore);
    }

    public override void Enter()
    {
        base.Enter();
        _shot = enemy.Data.attacks.Length > 0 ? enemy.Data.attacks[0] : null;
        _hash = Animator.StringToHash(_shot != null ? _shot.state : EnemyAnimator.ShootName);
        _released = false;
        _nocked = null;
        _kaiUntil = -1f;
        if (_drawHand == null && enemy.Anim.Animator != null) _drawHand = enemy.Anim.Animator.GetBoneTransform(HumanBodyBones.RightHand);
        enemy.Stop();
        enemy.Anim.Play(_hash, 0.1f, _shot != null ? _shot.rate : 1f);
        CombatEvents.RaiseWindUp(enemy.transform, StrikeKind.Arrow, false, Muzzle()); // the bow drawn
    }

    private Vector3 Muzzle() => enemy.BowMuzzle != null ? enemy.BowMuzzle.position : enemy.transform.position + Vector3.up * 1.5f;

    public override void Tick(float dt)
    {
        enemy.FaceTarget(dt, 1.5f);
        float p = enemy.Anim.Progress(_hash);
        float release = _shot != null ? _shot.activeStart : 0.6f;
        // The arrow comes onto the string once the drawing hand reaches the bow, and draws back with it
        if (!_released && _nocked == null && p >= release * NockAt && _drawHand != null && enemy.BowMuzzle != null)
        {
            _nocked = enemy.TakeArrow();
            if (_nocked != null) _nocked.Nock(_drawHand, enemy.BowMuzzle);
        }
        if (!_released && p >= release && _kaiUntil < 0f)
        {
            _kaiUntil = Time.time + KaiSeconds;
            enemy.Anim.SetSpeed(0f);
        }
        if (!_released && _kaiUntil >= 0f && Time.time >= _kaiUntil)
        {
            _released = true;
            enemy.Anim.SetSpeed(_shot != null ? _shot.rate : 1f);
            // No clear line or no arrow left at the release (P46): the shot is called off and the bow lowered, so the
            // archer never mimes a silent release with nothing leaving the bow
            if (!Release())
            {
                EnemyCoordinator.Release(enemy);
                enemy.ScheduleNextAttack();
                stateMachine.ChangeState(enemy.CombatState);
                return;
            }
        }
        if (p >= 0.97f || Elapsed > 3.6f)
        {
            EnemyCoordinator.Release(enemy);
            enemy.ScheduleNextAttack();
            stateMachine.ChangeState(enemy.CombatState);
        }
    }

    /// <summary>Looses the arrow at the target; false if there was no clear line or no arrow (nothing was shot).</summary>
    private bool Release()
    {
        if (!ClearShot(enemy)) // the target moved behind cover: no wasted shot
        {
            if (_nocked != null) _nocked.Unnock();
            _nocked = null;
            return false;
        }
        Arrow arrow = _nocked != null ? _nocked : enemy.TakeArrow();
        _nocked = null;
        if (arrow == null) return false;
        EnemyData d = enemy.Data;
        Vector3 from = enemy.BowMuzzle != null ? enemy.BowMuzzle.position : enemy.transform.position + Vector3.up * 1.5f;
        Vector3 aim = enemy.Perception.TargetChest;
        float flight = (aim - from).magnitude / d.arrowSpeed;
        // Lead the target a little by its velocity over the flight
        PlayerMovement m = enemy.Perception.TargetMovement;
        if (m != null) aim += new Vector3(m.Velocity.x, 0f, m.Velocity.z) * (flight * 0.6f);
        // (2026-11-29) aimed above the target by what the arrow falls over its flight: at 25 m it fell 0.6 m and hit the legs
        aim += Vector3.up * (0.5f * arrow.Gravity * flight * flight);
        arrow.transform.position = from;
        arrow.Launch(aim - from, d.arrowSpeed, d.arrowDamage, ArrowMask, enemy.transform);
        enemy.NotifyShot();
        CombatEvents.RaiseSwung(enemy.transform, StrikeKind.Arrow, false, from); // the string's release
        return true;
    }

    public override void Exit()
    {
        // Hit, staggered or the shot called off while drawing: the arrow goes back to the quiver
        if (_nocked != null) _nocked.Unnock();
        if (_kaiUntil >= 0f && !_released) enemy.Anim.SetSpeed(1f);
        _nocked = null;
        if (stateMachine.CurrentState != this) EnemyCoordinator.Release(enemy);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Block: the guard up for a moment (heavy warrior, bosses)
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyBlockState : EnemyState
{
    private float _duration;
    private int _healthAtStart;

    public EnemyBlockState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    public override void Enter()
    {
        base.Enter();
        enemy.Stop();
        enemy.Guarding = true;
        _duration = Random.Range(0.6f, 1.1f);
        _healthAtStart = enemy.Health.CurrentHealth;
        enemy.Anim.Play(EnemyAnimator.Block, 0.08f);
    }

    public override void Tick(float dt)
    {
        enemy.FaceTarget(dt, 1.5f);
        if (Elapsed < _duration) return;
        // A blocked blow is answered at once by a boss (riposte)
        bool blockedSomething = enemy.Health.CurrentHealth < _healthAtStart;
        if (blockedSomething && enemy.IsBoss) enemy.NextAttackTime = Time.time;
        stateMachine.ChangeState(enemy.CombatState);
    }

    public override void Exit() => enemy.Guarding = false;
}

// ────────────────────────────────────────────────────────────────────────────────
// Dodge: out of the target's blow (light warrior, archer, bosses)
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Out of the target's blow, back and to a side, fast at first and slowing to a stop (like the player's). The
/// light warrior and the archers roll (agile); the bosses slide low with a swordsman's footwork, facing the
/// target, and get up out of it (P44: EnemyData.dodgeSlides) — not the player's own move with another look.
/// </summary>
public class EnemyDodgeState : EnemyState
{
    private const float Duration = 0.5f, Distance = 2.2f, IFrames = 0.2f;
    /// <summary>Seconds of the slide's recovery (its clip, with its exit to the locomotion).</summary>
    private const float SlideRecovery = 0.3f;
    private Vector3 _direction;

    public EnemyDodgeState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    public override void Enter()
    {
        base.Enter();
        enemy.Stop();
        Vector3 away = -enemy.ToTarget;
        Vector3 side = Vector3.Cross(Vector3.up, away) * (Random.value < 0.5f ? -1f : 1f);
        _direction = (away * 0.4f + side).normalized;
        Vector3 local = enemy.transform.InverseTransformDirection(_direction);
        enemy.Anim.SetDodge(new Vector2(local.x, local.z));
        enemy.Anim.Play(enemy.Data.dodgeSlides ? EnemyAnimator.DodgeSlide : EnemyAnimator.Dodge, 0.05f);
        enemy.Health.ActivateIFrames(IFrames);
    }

    public override void Tick(float dt)
    {
        // Fast at first, slowing to a stop (like the player's dodge); a slide keeps facing the target
        float t = Mathf.Clamp01(Elapsed / Duration);
        float v0 = 1.5f * Distance / Duration;
        enemy.Shift(_direction * (v0 * (1f - t * t) * dt));
        if (enemy.Data.dodgeSlides)
        {
            enemy.FaceTarget(dt, 1.5f);
            Vector3 local = enemy.transform.InverseTransformDirection(_direction);
            enemy.Anim.SetDodge(new Vector2(local.x, local.z));
        }
        if (Elapsed >= Duration)
        {
            if (enemy.Data.dodgeSlides) enemy.Anim.PlayRecovery(EnemyAnimator.DodgeSlideOut, 0.08f, SlideRecovery);
            enemy.NextAttackTime = Mathf.Min(enemy.NextAttackTime, Time.time + 0.2f); // a counter right after
            stateMachine.ChangeState(enemy.CombatState);
        }
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Hit: the body's reaction to a blow; the attack (and its token) is lost
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// The reaction to a blow that broke the enemy's poise (P40; by kind and direction since P44):
///  - Light: a flinch (Hit_Chest) and a short push;
///  - Heavy, on a big body (the heavy warrior, the bosses): a heavy hit (Hit_Head), pushed back half a metre;
///  - Knockdown, a heavy blow on a light body (EnemyData.knockedDownByHeavy): it is thrown back to the ground
///    (Hit_Knockback), lies a moment and gets up (LayToIdle), a long opening; blows meanwhile hurt it but do not
///    restart the fall (<see cref="Grounded"/>);
///  - Stagger, its blow parried by the player (P44): its guard broken (Idle_Shield_Break), open for
///    CombatTimings.ParryStagger seconds — the time of the player's counter.
/// The body turns toward a blow from the front (at a quick rate, never a snap) and reacts without turning to one
/// from behind (HitReaction leans it the other way); a knockdown always turns to fall away from the blow (its
/// clip falls backward). The push follows the blow's direction and fades out; the agent keeps it on the NavMesh.
/// By weapon (P50, decision 5): a club (the kanabo) pushes <see cref="ClubPush"/> farther and always takes the quick
/// step, and its heavy blow may knock down a big body (Enemy.ClubKnockdownFraction); a blade (katana, yari) never
/// knocks down and recovers early (<see cref="BladeRecoverProgress"/>). Fists, feet and untyped blows react as before.
/// </summary>
public class EnemyHitState : EnemyState
{
    public enum Kind { Light, Heavy, Knockdown, Stagger }
    private enum Phase { Reacting, Down, GettingUp }

    /// <summary>Extra push of a club blow (m) and the time it takes (s), on top of the step (P50).</summary>
    public const float ClubPush = 0.5f, ClubPushTime = 0.3f;
    /// <summary>A blade's reaction ends at this progress of its clip, and not before BladeMinTime (s) (P50).</summary>
    public const float BladeRecoverProgress = 0.45f, BladeMinTime = 0.2f;

    /// <summary>Turn rate (°/s) toward a frontal blow, and toward the one of a knockdown.</summary>
    private const float TurnRate = 900f, KnockdownTurnRate = 1800f;
    /// <summary>Seconds it lies on the ground before getting up.</summary>
    private const float LieTime = 0.35f;
    /// <summary>A knockdown that never ends (a missing clip) gives up here (s).</summary>
    private const float KnockdownTimeout = 4f;

    private Vector3 _source;
    private bool _heavy, _knockdown, _stagger, _turn;
    private StrikeKind _kind;
    private int _hash;
    private Vector3 _push, _face;
    private float _pushTime, _pushStart, _phaseStart;
    private Phase _phase;

    public EnemyHitState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>The blow that caused it: where from, heavy or not, whether it knocks down (Enemy decides) and what struck.</summary>
    public void Prepare(Vector3 source, bool heavy, bool knockdown, StrikeKind kind)
    {
        _source = source;
        _heavy = heavy;
        _knockdown = knockdown;
        _kind = kind;
        _stagger = false;
    }

    /// <summary>Its blow was parried: a stagger, open to the counter.</summary>
    public void PrepareStagger(Vector3 source)
    {
        _source = source;
        _heavy = false;
        _knockdown = false;
        _kind = StrikeKind.Punch;
        _stagger = true;
    }

    /// <summary>The reaction played (tests): Hit, HitHeavy, Knockback (then GetUp) or Stagger.</summary>
    public int Reaction => _hash;

    /// <summary>The kind of reaction playing.</summary>
    public Kind Current { get; private set; }

    /// <summary>Knocked to the ground or getting up: a new blow hurts it but does not restart the reaction.</summary>
    public bool Grounded => Current == Kind.Knockdown && enemy.StateMachine.CurrentState == this;

    /// <summary>It is getting up after a knockdown (tests).</summary>
    public bool GettingUp => Current == Kind.Knockdown && _phase == Phase.GettingUp;

    /// <summary>The blow came from in front of the body (tests).</summary>
    public bool Frontal { get; private set; }

    public override void Enter()
    {
        base.Enter();
        EnemyCoordinator.Release(enemy);
        if (enemy.Weapon != null) enemy.Weapon.EndStrike();
        enemy.Guarding = false;
        enemy.Stop();
        Vector3 away = enemy.transform.position - _source;
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : -enemy.transform.forward;
        Frontal = Vector3.Dot(enemy.transform.forward, -away) > -0.2f; // the source not behind (within ~100°)

        if (_stagger)
        {
            Current = Kind.Stagger;
            _hash = EnemyAnimator.Stagger;
            _push = away * 0.3f;
            _pushTime = 0.25f;
            _pushStart = 0f;
        }
        else if (!_knockdown)
        {
            // P47: a step away from the blow, by where it came from (HitDirection): its root motion moves the body; a
            // heavy blow (GDD §5.7) takes the quick step away, and so does any club blow (P50), which also pushes farther
            bool club = _kind == StrikeKind.Club;
            Current = _heavy ? Kind.Heavy : Kind.Light;
            _hash = HitDirection.Hash(HitDirection.Sector(enemy.transform, _source), _heavy || club);
            _push = club ? away * ClubPush : Vector3.zero;
            _pushTime = club ? ClubPushTime : 0f;
            // Once the step's root motion is on (Tick sets it): a push before it turned the step's first delta forward (P50)
            _pushStart = club ? -1f : 0f;
        }
        else
        {
            Current = Kind.Knockdown;
            _hash = EnemyAnimator.Knockback;
            _push = away * 1.2f;
            _pushTime = 0.45f;
            _pushStart = 0f;
        }
        _face = -away;
        // A step reaction turns toward a blow only from the front: a side step (P47) moves the body to its own side, and
        // turned toward the blow its side no longer points away from it (it stepped across the blow, 2026-11-14)
        bool stepReaction = Current == Kind.Light || Current == Kind.Heavy;
        _turn = Current == Kind.Knockdown ||
                (stepReaction ? HitDirection.Sector(enemy.transform, _source) == HitSector.Front : Frontal);
        _phase = Phase.Reacting;
        _phaseStart = Time.time;
        // The step moves the body (P47), once the cross-fade into it is over (Tick: EnemyAnimator.Settled): during it the
        // Animator's delta carried a jump of 0.3–1.4 m (the blend between clips whose roots are turned differently). Not
        // a fixed time after Play: the blow's hit stop freezes the cross-fade for 0.05–0.1 s (fixed in 2026-11-14)
        enemy.Anim.RootMotion = false;
        enemy.Anim.Play(_hash, StepCrossFade);
    }

    /// <summary>Cross-fade (s) into a reaction; its step moves the body from the end of it (P47).</summary>
    private const float StepCrossFade = 0.05f;

    public override void Tick(float dt)
    {
        if ((Current == Kind.Light || Current == Kind.Heavy) && !enemy.Anim.RootMotion && enemy.Anim.Settled(_hash))
        {
            enemy.Anim.RootMotion = true;
            if (_pushStart < 0f) _pushStart = Elapsed; // the club's push goes with the step
        }
        // The push: fast at once, fading out (its integral over the push time is the push)
        float pushed = _pushStart >= 0f ? Elapsed - _pushStart : -1f;
        if (pushed >= 0f && pushed < _pushTime) enemy.Shift(_push * (2f * (1f - pushed / _pushTime) * dt / _pushTime));
        if (_turn) enemy.Face(_face, dt, (Current == Kind.Knockdown ? KnockdownTurnRate : TurnRate) / Mathf.Max(1f, enemy.Data.turnRate));

        switch (Current)
        {
            case Kind.Knockdown:
                TickKnockdown();
                break;
            case Kind.Stagger:
                if (Elapsed >= CombatTimings.ParryStagger) Recover(0.2f);
                break;
            default:
                float p = enemy.Anim.Progress(_hash);
                bool blade = _kind == StrikeKind.Blade; // short and quick (P50)
                if ((p >= (blade ? BladeRecoverProgress : 0.8f) && Elapsed > (blade ? BladeMinTime : 0.25f)) || Elapsed > 1.6f) Recover(0.2f);
                break;
        }
    }

    private void TickKnockdown()
    {
        if (Elapsed > KnockdownTimeout) { Recover(0.3f); return; }
        switch (_phase)
        {
            case Phase.Reacting:
                if (enemy.Anim.Progress(EnemyAnimator.Knockback) >= 0.92f || Elapsed > 1.2f)
                {
                    _phase = Phase.Down;
                    _phaseStart = Time.time;
                }
                break;
            case Phase.Down:
                if (Time.time - _phaseStart >= LieTime)
                {
                    _phase = Phase.GettingUp;
                    _phaseStart = Time.time;
                    enemy.Anim.Play(EnemyAnimator.GetUp, 0.15f);
                }
                break;
            case Phase.GettingUp:
                if (enemy.Anim.Progress(EnemyAnimator.GetUp) >= 0.85f || Time.time - _phaseStart > 2.5f) Recover(0.3f);
                break;
        }
    }

    private void Recover(float extra)
    {
        enemy.ScheduleNextAttack(extra);
        stateMachine.ChangeState(enemy.CombatState);
    }

    public override void Exit()
    {
        base.Exit();
        enemy.Anim.RootMotion = false;
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Reposition: the archer backs away to its range (or to a post above); a crowded melee enemy moves aside
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyRepositionState : EnemyState
{
    private Vector3 _goal;

    public EnemyRepositionState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>Where it goes (tests).</summary>
    public Vector3 Goal => _goal;

    public override void Enter()
    {
        base.Enter();
        enemy.Anim.PlayLocomotion(0.15f);
        EnemyCoordinator.Release(enemy);
        Vector3 target = enemy.Perception.Target != null ? enemy.Perception.TargetFeet : enemy.transform.position;
        _goal = enemy.transform.position - enemy.ToTarget * enemy.Data.preferredMin;
        // A post (high ground) far from the target, if it has some
        float best = float.MinValue;
        foreach (Transform post in enemy.ArcherPosts)
        {
            if (post == null) continue;
            float score = Vector3.Distance(post.position, target) - Vector3.Distance(post.position, enemy.transform.position) * 0.5f;
            if (Vector3.Distance(post.position, target) < enemy.Data.retreatDistance + 1f) continue;
            if (score > best) { best = score; _goal = post.position; }
        }
    }

    public override void Tick(float dt)
    {
        // The target caught the archer while it backed away: it draws its dagger (P42)
        EnemyData d = enemy.Data;
        if (d.HasDagger && enemy.Mode == Enemy.ArcherMode.RangedCombat && enemy.Perception.Target != null &&
            enemy.Perception.Distance <= Mathf.Max(d.meleeEnterDistance, d.retreatDistance))
        {
            enemy.SwitchWeaponState.Prepare(true);
            stateMachine.ChangeState(enemy.SwitchWeaponState);
            return;
        }
        enemy.MoveTo(_goal, enemy.Data.runSpeed);
        enemy.FaceMovement(dt);
        Vector3 to = _goal - enemy.transform.position;
        to.y = 0f;
        if (to.magnitude < 0.7f || Elapsed > 3.5f) stateMachine.ChangeState(enemy.CombatState);
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Switch weapon (archer, P42): draws the dagger when the target catches it, or puts it away for the bow
// ────────────────────────────────────────────────────────────────────────────────

public class EnemySwitchWeaponState : EnemyState
{
    /// <summary>The dagger appears in (or leaves) the hand here (fraction of the motion): the hand at the belt.</summary>
    private const float SwapAt = 0.5f;

    private bool _toMelee, _swapped;

    public EnemySwitchWeaponState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>Drawing the dagger (true) or putting it away (false).</summary>
    public bool ToMelee => _toMelee;

    /// <summary>Chooses the direction for the next Enter.</summary>
    public void Prepare(bool toMelee) => _toMelee = toMelee;

    public override void Enter()
    {
        base.Enter();
        EnemyCoordinator.Release(enemy);
        enemy.Stop();
        enemy.Guarding = false;
        _swapped = false;
        enemy.BeginSwitch(_toMelee);
        // The guard raised to draw it; the same motion played backward to put it away
        if (_toMelee) enemy.Anim.Play(EnemyAnimator.DrawDagger, 0.1f);
        else enemy.Anim.PlayFromEnd(EnemyAnimator.SheatheDagger, 0.1f, enemy.Data.switchTime);
    }

    public override void Tick(float dt)
    {
        enemy.FaceTarget(dt);
        float t = Elapsed / Mathf.Max(0.1f, enemy.Data.switchTime);
        if (!_swapped && t >= SwapAt)
        {
            _swapped = true;
            enemy.SetMelee(_toMelee);
        }
        if (t < 1f) return;
        enemy.ScheduleNextAttack(_toMelee ? -0.3f : 0f); // the dagger answers at once
        stateMachine.ChangeState(enemy.CombatState);
    }

    public override void Exit()
    {
        if (!_swapped) enemy.CancelSwitch(); // cut short (a hit, death): the weapon it had stays
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Return: back to its post (the target left the zone or was lost)
// ────────────────────────────────────────────────────────────────────────────────

public class EnemyReturnState : EnemyState
{
    /// <summary>Seconds after which it takes where it stands as its post (a post it cannot reach).</summary>
    private const float ReturnTimeout = 30f;

    public EnemyReturnState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    public override void Enter()
    {
        base.Enter();
        EnemyCoordinator.Release(enemy);
        EnemyCoordinator.StopWaiting(enemy);
        enemy.Anim.PlayLocomotion();
        enemy.Guarding = false;
    }

    public override void Tick(float dt)
    {
        EnemyPerception p = enemy.Perception;
        if (p.CanSee && enemy.TargetInZone && enemy.TargetAlive && Elapsed > 0.5f) { stateMachine.ChangeState(enemy.ChaseState); return; }
        enemy.MoveTo(enemy.Post, enemy.Data.walkSpeed);
        enemy.FaceMovement(dt);
        Vector3 to = enemy.Post - enemy.transform.position;
        to.y = 0f;
        if (to.magnitude < 0.5f || Elapsed > ReturnTimeout)
        {
            // Back at its post after a fight it gave up (P58): it heals, so drawing it out and back does not wear it down
            if (enemy.WasEngaged && enemy.Health.CurrentHealth < enemy.Health.MaxHealth) enemy.Health.SetHealth(enemy.Health.MaxHealth);
            enemy.WasEngaged = false;
            p.Forget();
            stateMachine.ChangeState(enemy.IdleState);
        }
    }
}

// ────────────────────────────────────────────────────────────────────────────────
// Dead: falls, stops fighting, lets the player through, and is removed later
// ────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Dead (P40): it stops fighting, lets the player through (no colliders) and is removed after BodyTime. Since
/// P44 it falls away from the killing blow: backward for a blow from the front (Death01), forward for one from
/// behind (LowPoly Death), carried a little by the blow (FallPush, fading out on the NavMesh before the agent is
/// switched off), so the death continues the hit instead of starting from a stop.
/// </summary>
public class EnemyDeadState : EnemyState
{
    /// <summary>Seconds the body stays before it is removed.</summary>
    public const float BodyTime = 8f;
    /// <summary>How far (m) the killing blow carries the body, and over how long (s).</summary>
    private const float FallPush = 0.45f, FallPushTime = 0.35f;

    private Vector3 _push;
    private bool _agentOff;

    public EnemyDeadState(Enemy enemy, EnemyStateMachine sm) : base(enemy, sm) { }

    /// <summary>It fell forward (a blow from behind) rather than backward (tests).</summary>
    public bool FellForward { get; private set; }

    public override void Enter()
    {
        base.Enter();
        EnemyCoordinator.Unregister(enemy);
        if (enemy.Weapon != null) enemy.Weapon.EndStrike();
        enemy.Guarding = false;
        enemy.Stop();
        foreach (Collider c in enemy.GetComponentsInChildren<Collider>()) c.enabled = false;
        Vector3 away = enemy.transform.position - enemy.LastHitSource;
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : -enemy.transform.forward;
        FellForward = Vector3.Dot(enemy.transform.forward, away) > 0.2f; // pushed the way it faces: hit from behind
        _push = away * FallPush;
        _agentOff = false;
        enemy.Anim.Play(FellForward ? EnemyAnimator.DeathForward : EnemyAnimator.Death, 0.12f);
    }

    public override void Tick(float dt)
    {
        if (!_agentOff)
        {
            if (Elapsed < FallPushTime) enemy.Shift(_push * (2f * (1f - Elapsed / FallPushTime) * dt / FallPushTime));
            else
            {
                enemy.Agent.enabled = false;
                _agentOff = true;
            }
        }
        if (Elapsed > BodyTime) enemy.gameObject.SetActive(false);
    }
}
