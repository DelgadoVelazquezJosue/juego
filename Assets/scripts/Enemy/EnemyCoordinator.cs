using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coordination of the enemies around the player (P40), after the attack-token budgets of DOOM (2016) and
/// The Last of Us Part II: a player follows about one melee blow and a couple of shots at a time, so an
/// enemy must hold a token to attack and gives it back when its attack ends (or it is hit, or dies):
///  - melee: <see cref="MeleeTokens"/> at once; ranged: <see cref="RangedTokens"/> at once (an archer with its
///    dagger out counts as melee, P42);
///  - a boss fights alone in its arena and always has its token;
///  - the melee enemies around the player get spread slots (angles around the player, kept by each one
///    while it waits), so they surround instead of piling up; the slots are re-dealt by angle, so nobody
///    has to cross the circle;
///  - an enemy that waited longest gets the next token (no one is left out), and a token is never held
///    longer than <see cref="TokenTimeout"/> (a stuck attacker gives it back).
/// Since P58 (2026-11-27) one melee attacker at a time, with a short breath when the turn passes from one to another
/// (<see cref="MeleeGapMin"/>–<see cref="MeleeGapMax"/>; an enemy fighting alone keeps its own attack interval) so the blows come in succession instead of together; a token granted but not used
/// to attack within <see cref="UnusedTimeout"/> goes back; archers do not loose while a melee blow is under way
/// and a melee blow does not start right after an arrow (<see cref="ArrowGrace"/>), so a cut and an arrow never
/// land together; the enemy whose turn comes next waits closer (<see cref="IsNext"/>); and an enemy that enters
/// the fight alerts the others of its group (<see cref="Alert"/>), so they cannot be drawn out one by one.
/// One static registry; no allocations after warm-up.
/// </summary>
public static class EnemyCoordinator
{
    /// <summary>Melee attackers at once (P58: one; it was 2, and two blows at once could not be answered).</summary>
    public const int MeleeTokens = 1;
    /// <summary>Archers shooting at once.</summary>
    public const int RangedTokens = 2;
    /// <summary>Longest a token is held (s).</summary>
    public const float TokenTimeout = 4f;
    /// <summary>A token not turned into an attack (or a shot) within this (s) goes back: the holder could not reach.</summary>
    public const float UnusedTimeout = 1.5f;
    /// <summary>Seconds between the end of one melee turn and the start of another one's (random in this range).</summary>
    public const float MeleeGapMin = 0.6f, MeleeGapMax = 1f;   // (2026-11-28: was 0.35–0.75, the next blow started under the last one's recovery)
    /// <summary>Seconds after an arrow leaves the bow in which no melee blow starts (its flight, ~0.4 s at 10 m).</summary>
    public const float ArrowGrace = 0.6f;
    /// <summary>Farthest (m) from the enemy that entered the fight an ungrouped enemy is alerted (no zone).</summary>
    public const float AlertRadius = 15f;

    private static float _nextMeleeGrant, _lastArrow = -999f;
    /// <summary>The melee enemy that gave the last turn back: the breath before the next turn is for the others.</summary>
    private static Enemy _lastMeleeHolder;

    private static readonly List<Enemy> Enemies = new List<Enemy>(16);
    private static readonly List<Enemy> Holders = new List<Enemy>(8);
    private static readonly Dictionary<Enemy, float> TokenTime = new Dictionary<Enemy, float>(16);
    private static readonly Dictionary<Enemy, float> WaitingSince = new Dictionary<Enemy, float>(16);
    private static readonly List<Enemy> Melee = new List<Enemy>(16);
    private static float _nextSlots;

    /// <summary>Enemies alive and registered (tests).</summary>
    public static IReadOnlyList<Enemy> All => Enemies;

    /// <summary>How many hold a token now, by kind (tests).</summary>
    public static int Holding(bool ranged)
    {
        int n = 0;
        foreach (Enemy e in Holders) if (e != null && e.UsesBow == ranged && !e.IsBoss) n++;
        return n;
    }

    public static void Register(Enemy enemy)
    {
        if (!Enemies.Contains(enemy)) Enemies.Add(enemy);
    }

    public static void Unregister(Enemy enemy)
    {
        Enemies.Remove(enemy);
        Release(enemy);
        WaitingSince.Remove(enemy);
    }

    /// <summary>
    /// Asks for an attack token. Granted if a token of its kind is free and no other enemy of its kind has
    /// been waiting clearly longer (fairness). Holding one already is a grant.
    /// </summary>
    public static bool Request(Enemy enemy)
    {
        ExpireTokens();
        if (Holders.Contains(enemy)) return true;
        // (2026-11-28, Axel: "que un enemigo golpee a la vez para que se pueda pelear") one turn for everyone: no blow, no
        // arrow and no boss's attack while another enemy holds the turn
        if (Holders.Count > 0) return false;
        if (enemy.IsBoss) { if (MeleeBlowUnderWay()) return false; Grant(enemy); return true; }
        if (!WaitingSince.ContainsKey(enemy)) WaitingSince[enemy] = Time.time;
        int held = Holding(enemy.UsesBow), budget = enemy.UsesBow ? RangedTokens : MeleeTokens;
        if (held >= budget) return false;
        if (enemy.UsesBow)
        {
            // No arrow while a melee blow (a boss's too) is winding up or striking: they would land together
            if (MeleeBlowUnderWay()) return false;
        }
        else if ((Time.time < _nextMeleeGrant && enemy != _lastMeleeHolder) || Time.time - _lastArrow < ArrowGrace || MeleeBlowUnderWay()) return false;
        // Fairness: another of its kind, engaged, waiting 1 s longer goes first
        float mine = WaitingSince[enemy];
        foreach (var pair in WaitingSince)
        {
            Enemy other = pair.Key;
            if (other == enemy || other == null || other.UsesBow != enemy.UsesBow || !other.IsEngaged || Holders.Contains(other)) continue;
            if (pair.Value < mine - 1f) return false;
        }
        Grant(enemy);
        return true;
    }

    /// <summary>Gives the token back (the attack ended, the enemy was hit or died).</summary>
    public static void Release(Enemy enemy)
    {
        if (!Holders.Remove(enemy)) return;
        TokenTime.Remove(enemy);
        // The next melee turn after a breath (the blows come in succession)
        if (!enemy.UsesBow && !enemy.IsBoss) { _nextMeleeGrant = Time.time + Random.Range(MeleeGapMin, MeleeGapMax); _lastMeleeHolder = enemy; }
    }

    /// <summary>An arrow left a bow (EnemyShootState): no melee blow starts during its flight.</summary>
    public static void NotifyArrow() => _lastArrow = Time.time;

    /// <summary>Some enemy is winding up or striking a melee blow now.</summary>
    public static bool MeleeBlowUnderWay()
    {
        foreach (Enemy e in Enemies)
            if (e != null && !e.IsDead && e.StateMachine?.CurrentState == e.AttackState && e.AttackState.Current != EnemyAttackState.Phase.Recovery)
                return true;
        return false;
    }

    /// <summary>
    /// <paramref name="enemy"/> is the engaged melee enemy (not a boss, without a token) whose turn comes next: the one
    /// that has asked for it longest, or, while nobody has asked yet (their attack intervals still running), the
    /// closest to its target. It waits closer, ready to step in. A lone enemy is always next: before, only those that
    /// had already asked counted, so a lone one waited on the outer ring between its attacks and only its longest
    /// blow (the light warrior's lunge, the raider's kicks) reached from there.
    /// </summary>
    public static bool IsNext(Enemy enemy)
    {
        Enemy next = null;
        float since = float.MaxValue, closest = float.MaxValue;
        for (int i = 0; i < Enemies.Count; i++)
        {
            Enemy e = Enemies[i];
            if (e == null || e.IsDead || e.UsesBow || e.IsBoss || !e.IsEngaged || Holders.Contains(e)) continue;
            float asked = WaitingSince.TryGetValue(e, out float t) ? t : float.MaxValue;
            float distance = e.Perception != null ? e.Perception.Distance : float.MaxValue;
            if (asked < since || (asked == since && distance < closest)) { since = asked; closest = distance; next = e; }
        }
        return next == enemy;
    }

    /// <summary>
    /// <paramref name="enemy"/> entered the fight: the others of its group (the same EnemyZone, or within
    /// <see cref="AlertRadius"/> without one) that are not fighting yet learn where the target is and come (P58).
    /// </summary>
    public static void Alert(Enemy enemy)
    {
        for (int i = 0; i < Enemies.Count; i++)
        {
            Enemy other = Enemies[i];
            if (other == null || other == enemy || other.IsDead || other.IsEngaged || !other.isActiveAndEnabled) continue;
            bool group = enemy.Zone != null ? other.Zone == enemy.Zone
                       : other.Zone == null && (other.transform.position - enemy.transform.position).sqrMagnitude <= AlertRadius * AlertRadius;
            if (group) other.Alerted(enemy.Perception.LastKnownPosition);
        }
    }

    /// <summary>The enemy no longer waits for a token (it left the fight).</summary>
    public static void StopWaiting(Enemy enemy) => WaitingSince.Remove(enemy);

    public static bool HasToken(Enemy enemy) => Holders.Contains(enemy);

    /// <summary>Seconds since <paramref name="enemy"/> was given its token (infinity without one).</summary>
    public static float HeldFor(Enemy enemy) => TokenTime.TryGetValue(enemy, out float since) ? Time.time - since : float.PositiveInfinity;

    private static void Grant(Enemy enemy)
    {
        Holders.Add(enemy);
        TokenTime[enemy] = Time.time;
        WaitingSince.Remove(enemy);
    }

    private static void ExpireTokens()
    {
        for (int i = Holders.Count - 1; i >= 0; i--)
        {
            Enemy e = Holders[i];
            float held = e != null && TokenTime.TryGetValue(e, out float since) ? Time.time - since : float.MaxValue;
            bool unused = e != null && e.StateMachine != null && e.StateMachine.CurrentState != e.AttackState &&
                          e.StateMachine.CurrentState != e.ShootState && held > UnusedTimeout;
            if (e == null || !e.isActiveAndEnabled || e.IsDead || held > TokenTimeout || unused)
            {
                if (e != null) TokenTime.Remove(e);
                Holders.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// The angle (°, around the target, world yaw) this melee enemy should wait at: the engaged melee enemies
    /// sorted by their current angle get evenly spread slots (at least 60° apart), re-dealt twice a second.
    /// </summary>
    public static float SlotAngle(Enemy enemy, Vector3 target)
    {
        if (Time.time >= _nextSlots) DealSlots(target);
        return enemy.SlotYaw;
    }

    private static void DealSlots(Vector3 target)
    {
        _nextSlots = Time.time + 0.5f;
        Melee.Clear();
        foreach (Enemy e in Enemies)
            if (e != null && !e.IsDead && e.IsEngaged && !e.UsesBow && !e.IsBoss) Melee.Add(e);
        if (Melee.Count == 0) return;
        _sortTarget = target;
        Melee.Sort(ByAngle);
        float step = Mathf.Max(60f, 360f / Melee.Count);
        // Keep the arc centred where they already are: the first one stays, the others spread from it
        float start = Yaw(Melee[0].transform.position - target);
        for (int i = 0; i < Melee.Count; i++) Melee[i].SlotYaw = start + step * i;
    }

    private static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

    private static Vector3 _sortTarget;
    private static readonly System.Comparison<Enemy> ByAngle = (a, b) =>
        Yaw(a.transform.position - _sortTarget).CompareTo(Yaw(b.transform.position - _sortTarget));

    /// <summary>Starts empty in every Play session (also with Enter Play Mode Options skipping the domain reload).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Clear();

    /// <summary>Forgets everything (a scene load, the tests).</summary>
    public static void Clear()
    {
        Enemies.Clear();
        Holders.Clear();
        TokenTime.Clear();
        WaitingSince.Clear();
        _nextSlots = 0f;
        _nextMeleeGrant = 0f;
        _lastMeleeHolder = null;
        _lastArrow = -999f;
    }
}
