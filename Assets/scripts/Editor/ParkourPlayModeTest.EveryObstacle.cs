using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Every obstacle instance of the scene, one by one (P45): whatever the scene (the test area or a level),
    /// each standard obstacle gets its main action from the side it is approached (its +Z): the vaults are
    /// vaulted, the mantle blocks climbed onto, the ledges and climb walls grabbed and climbed, the slide bars
    /// slid under, the jump gaps jumped and the steps walked up. Each case checks that the special animation
    /// starts, that the action ends back in Idle or Run on the ground, that the body is not left inside the
    /// obstacle and that nothing teleports. The enemies are switched off meanwhile (a fight is not parkour).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>Distances (m) before the approach face tried as a start: the first with free floor wins.</summary>
        private static readonly float[] ApproachRunUp = { 4.5f, 3.5f, 2.5f };

        private static IEnumerator EveryObstacle()
        {
            var enemies = new List<GameObject>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>())
                if (e.gameObject.activeSelf) { enemies.Add(e.gameObject); e.gameObject.SetActive(false); }
            OpenGates(true);   // P54: the guards are set aside alive; their gates would hide the obstacles behind them
            // P53: a previous section may leave the player dead behind the death screen (the forest's clearing)
            _playerHealth = _movement.GetComponent<HealthSystem>();
            yield return FreshPlayer();

            ParkourObstacle[] all = Object.FindObjectsByType<ParkourObstacle>();
            int total = 0, ok = 0, blockers = 0, hanging = 0;
            var unlisted = new List<string>();
            foreach (ParkourObstacle o in all)
            {
                if (o == null || o.Type == ParkourObstacleType.Combined) continue; // its parts are obstacles of their own
                // A block that takes no action (2026-11-17: the ditch's north lip, the second roof) is a barrier on purpose:
                // the level's own section checks that nothing gets over it
                if (o.Actions == ParkourActions.None)
                {
                    blockers++;
                    if (System.Array.IndexOf(DeliberateBarriers, o.name) < 0) unlisted.Add(o.name);   // lost its actions by mistake?
                    continue;
                }
                if (System.Array.IndexOf(ReachedHanging, o.name) >= 0 && o.Actions == ParkourActions.LedgeGrab) { hanging++; continue; }
                total++;
                bool passed = false;
                yield return ObstacleCase(o, r => passed = r);
                if (passed) ok++;
            }
            Check(total > 0 && ok == total, $"Obstáculos probados uno por uno en {SceneToTest}: {ok}/{total} ({blockers} barreras sin acciones y {hanging} cornisas que solo se alcanzan colgado aparte)");
            Check(unlisted.Count == 0, $"Los obstáculos sin acciones son las barreras a propósito ({string.Join(", ", DeliberateBarriers)}); sin acciones y sin estar en la lista: {string.Join(", ", unlisted)}");

            foreach (GameObject e in enemies) if (e != null) e.SetActive(true);
            OpenGates(false);
            yield return 0.5f;
        }

        private static IEnumerator ObstacleCase(ParkourObstacle o, System.Action<bool> result)
        {
            Transform t = o.transform;
            Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            Vector3 pivot = t.position;
            ParkourObstacleSpec spec = ParkourStandard.Spec(o.Type);
            string label = $"{PathOf(t)} ({ParkourStandard.Label(o.Type)})";
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            // Where it starts: on the floor in front of the face (on the take-off platform for a jump gap)
            Vector3 start;
            // A ledge with no floor before its face (the settlement's, over the cellar, 2026-11-16) is tried as it is reached:
            // from its top, dropping to hang with C, and climbed back
            bool fromAbove = false;
            if (o.Type == ParkourObstacleType.JumpGap)
                start = pivot + forward * 0.6f + Vector3.up * (spec.Height + OriginAboveFeet);
            else if (TryApproachSpot(o, pivot, forward, o.Type == ParkourObstacleType.SlideBar ? 6f : 0f, out start)) { }
            else if ((o.Type == ParkourObstacleType.Ledge || o.Type == ParkourObstacleType.ClimbWall) &&
                     (o.Actions & (ParkourActions.LedgeDrop | ParkourActions.Climb)) == (ParkourActions.LedgeDrop | ParkourActions.Climb))
            {
                fromAbove = true;
                start = pivot + forward * 0.5f + Vector3.up * (spec.Height + OriginAboveFeet);
            }
            else
            {
                Check(false, $"{label}: tiene suelo libre para llegar a él");
                result(false);
                yield break;
            }

            yield return Teleport(start, fromAbove ? yaw + 180f : yaw);
            Visited.Clear();
            ResetStep();
            float baseY = _movement.FeetY, maxStep = 0f, peakFeet = baseY;
            PlayerState expected = null, also = null;
            string action;
            // A ledge a level declares without Climb (2026-11-16) is hung from and let go, never climbed
            bool hangOnly = (o.Type == ParkourObstacleType.Ledge || o.Type == ParkourObstacleType.ClimbWall) && (o.Actions & ParkourActions.Climb) == 0;
            bool hungWithoutClimbing = false;
            string why = "";

            switch (o.Type)
            {
                case ParkourObstacleType.LowVault:
                case ParkourObstacleType.MediumVault:
                case ParkourObstacleType.HighVault:
                {
                    action = "vault";
                    expected = _movement.VaultState;
                    if (o.Type == ParkourObstacleType.MediumVault) also = _movement.MantleState; // it declares both
                    Key[] run = o.Type == ParkourObstacleType.HighVault ? new[] { Key.LeftShift, Key.W } : new[] { Key.W };
                    Keys(run);
                    // (the hall's vaults stand in a row, 2026-11-21) another obstacle on the run-up is vaulted on the way, as the
                    // player does; only this obstacle's own vault counts
                    bool chained = false;
                    for (float s = 0f; s < 6f && LocalZ(pivot, forward) < -2.2f; s += 0.02f)
                    {
                        maxStep = Mathf.Max(maxStep, StepSpeed());
                        if (s > 0.6f && _movement.HorizontalSpeed < 0.3f && _movement.IsGrounded && (Current == _movement.IdleState || Current == _movement.RunState))
                        {
                            yield return Tap(Key.Space, run);
                            Keys(run);
                            chained = true;
                            for (float u = 0f; u < 3f && Current != _movement.IdleState && Current != _movement.RunState; u += 0.02f) yield return 0.02f;
                        }
                        yield return 0.02f;
                    }
                    if (chained) { Visited.Clear(); maxStep = 0f; ResetStep(); }
                    // A short run-up (a vault in the hall's row, 2026-11-21) is walked up to the face: Space there plays the vault from
                    // a stop (2026-11-20, Axel: the parkour fires whether he runs or not), not a run's take-off from 2.2 m
                    if (Vector3.Dot(pivot - start, forward) < 3f)
                    {
                        // (the speed reached in 2.5 m varies, 1.5–2.7 m/s: a stop makes it the case Axel asked for, standing at it)
                        for (float s = 0f; s < 3f && LocalZ(pivot, forward) < -1.1f; s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                        Keys();
                        for (float s = 0f; s < 1.5f && _movement.HorizontalSpeed > 0.2f; s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                        Keys(run);
                    }
                    float pressedAt = -LocalZ(pivot, forward), pressedSpeed = _movement.HorizontalSpeed;
                    yield return Tap(Key.Space, run);
                    for (float s = 0f; s < 4f && !Started(expected, also); s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                    if (!Started(expected, also))
                        why = $"; salió de {Vector3.Dot(start - pivot, forward):F2} m, Space a {pressedAt:F2} m a {pressedSpeed:F2} m/s: {_movement.VaultState.LastReason} (alto {_movement.VaultState.LastEvaluation.MeasuredHeight:F2}, velocidad {_movement.VaultState.LastEvaluation.MeasuredSpeed:F2})";
                    Keys();
                    break;
                }
                case ParkourObstacleType.Mantle:
                case ParkourObstacleType.Ledge:
                case ParkourObstacleType.ClimbWall:
                {
                    // Standing at the face: Space starts it, a second Space chains the climb
                    action = o.Type == ParkourObstacleType.Mantle ? "mantle" : "agarre y subida";
                    expected = o.Type == ParkourObstacleType.Mantle ? (PlayerState)_movement.MantleState : _movement.LedgeGrabState;
                    if (fromAbove)
                    {
                        action = "bajar colgándose, agarre y subida";
                        yield return Tap(Key.C);
                        for (float s = 0f; s < 3f && !(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached); s += 0.02f) yield return 0.02f;
                        yield return 0.3f;
                        yield return Tap(Key.Space);
                        break;
                    }
                    yield return Tap(Key.Space);
                    yield return 0.15f;
                    if (o.Type != ParkourObstacleType.Mantle) yield return Tap(Key.Space);
                    if (hangOnly)
                    {
                        action = "agarre sin subida";
                        yield return 1.2f;
                        hungWithoutClimbing = Current == _movement.LedgeGrabState && !Visited.Contains(_movement.LedgeClimbState);
                        Keys(Key.S); // let go
                        yield return 0.3f;
                        Keys();
                    }
                    break;
                }
                case ParkourObstacleType.SlideBar:
                {
                    action = "slide";
                    expected = _movement.SlideState;
                    Keys(Key.LeftShift, Key.W);
                    for (float s = 0f; s < 3f && LocalZ(pivot, forward) < -1.0f; s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                    yield return Tap(Key.C, Key.LeftShift, Key.W);
                    for (float s = 0f; s < 2f && !Started(expected, null); s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                    Keys();
                    break;
                }
                case ParkourObstacleType.JumpGap:
                {
                    action = "salto del hueco";
                    expected = _movement.JumpState;
                    Keys(Key.LeftShift, Key.W);
                    float edge = ParkourStandard.JumpPlatformDepth - 0.6f;
                    for (float s = 0f; s < 2f && LocalZ(pivot, forward) < edge; s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                    yield return Tap(Key.Space, Key.LeftShift, Key.W);
                    for (float s = 0f; s < 1.5f && !(_movement.IsGrounded && Current != _movement.JumpState); s += 0.02f) { maxStep = Mathf.Max(maxStep, StepSpeed()); yield return 0.02f; }
                    Keys();
                    break;
                }
                default: // Step: walked up, never jumped
                {
                    action = "subir el escalón";
                    Keys(Key.W);
                    for (float s = 0f; s < 3f && LocalZ(pivot, forward) < spec.Depth * 0.5f; s += 0.02f)
                    {
                        peakFeet = Mathf.Max(peakFeet, _movement.FeetY);
                        maxStep = Mathf.Max(maxStep, StepSpeed());
                        yield return 0.02f;
                    }
                    Keys();
                    break;
                }
            }

            // The action runs to its end and gives the control back
            bool started = o.Type == ParkourObstacleType.Step ? peakFeet - baseY > spec.Height * 0.6f && !Visited.Contains(_movement.JumpState)
                                                              : Started(expected, also);
            for (float s = 0f; s < 6f && !(_movement.IsGrounded && (Current == _movement.IdleState || Current == _movement.RunState)); s += 0.02f)
            {
                maxStep = Mathf.Max(maxStep, StepSpeed());
                yield return 0.02f;
            }
            Keys();
            yield return 0.3f;

            bool back = _movement.IsGrounded && (Current == _movement.IdleState || Current == _movement.RunState);
            // Its real height: a level may build a ledge at another height within the standard's range (the settlement's cellar exit, 2 m)
            float height = o.TryMeasure(out float measured, out _, out _) ? measured : spec.Height;
            bool climbed = hangOnly ? hungWithoutClimbing
                : o.Type == ParkourObstacleType.Ledge || o.Type == ParkourObstacleType.ClimbWall
                ? Visited.Contains(_movement.LedgeClimbState) && Mathf.Abs(_movement.FeetY - (pivot.y + height)) < 0.08f
                : true;
            bool landed = o.Type != ParkourObstacleType.JumpGap ||
                          (Mathf.Abs(_movement.FeetY - (pivot.y + spec.Height)) < 0.08f && LocalZ(pivot, forward) > ParkourStandard.JumpPlatformDepth + spec.Depth);
            Collider inside = Inside(o);
            bool passed = started && climbed && landed && back && inside == null && maxStep < TeleportSpeed;
            Check(passed, $"{label}: {action} y vuelve a moverse (empieza {started}, completa {climbed && landed}, termina en " +
                          $"{Current.GetType().Name.Replace("Player", "").Replace("State", "")} en el suelo {_movement.IsGrounded}, " +
                          $"dentro de {(inside != null ? inside.name : "nada")}, máx. {maxStep:F1} m/s; estados: {VisitedNames()}{why}{(maxStep >= TeleportSpeed ? "; pico: " + LastSpike : "")})");
            result(passed);
            yield return 0.3f;
        }

        private static bool Started(PlayerState expected, PlayerState also) =>
            Visited.Contains(expected) || (also != null && Visited.Contains(also));

        /// <summary>The obstacles that take no action on purpose (none since level 1's settlement was redone, 2026-11-18).</summary>
        private static readonly string[] DeliberateBarriers = { };

        /// <summary>
        /// The ledges reached only hanging from the one before, with no floor in front of them (2026-11-20: the fallen
        /// bridge's side over the settlement's river, crossed from the south abutment): their level's section crosses them.
        /// </summary>
        private static readonly string[] ReachedHanging = { "Costado" };

        /// <summary>The body's distance (m) past the obstacle's approach face, along its +Z (negative: before it).</summary>
        private static float LocalZ(Vector3 pivot, Vector3 forward) => Vector3.Dot(_movement.transform.position - pivot, forward);

        /// <summary>
        /// A start in front of the obstacle's face: floor at the obstacle's base under it, and room for the body.
        /// <paramref name="runUp"/> &gt; 0 asks for that run-up (the slide needs speed); otherwise the vaults run
        /// up from the first spot of <see cref="ApproachRunUp"/> and the climbs start standing at the face. A climb whose
        /// centre is taken (P53: the settlement's ledge house, half covered by the rubble) starts at the first free spot
        /// along its face, half a metre at a time, at least 0.5 m from its sides.
        /// </summary>
        /// <summary>Something solid (not <paramref name="o"/>) between a run-up's start and the obstacle, at the body's knees and chest.</summary>
        private static bool BlockedOnTheWay(ParkourObstacle o, Vector3 feet, Vector3 forward, float distance)
        {
            foreach (float y in new[] { 0.5f, 1.3f })
                foreach (RaycastHit h in Physics.SphereCastAll(feet + Vector3.up * y, 0.25f, forward, distance, ~LayerMask.GetMask("Player", "Enemy"), QueryTriggerInteraction.Ignore))
                    if (h.distance > 0f && !h.transform.IsChildOf(o.transform) && h.collider.GetComponentInParent<ParkourObstacle>() != null) return true;
            return false;
        }

        private static bool TryApproachSpot(ParkourObstacle o, Vector3 pivot, Vector3 forward, float runUp, out Vector3 start)
        {
            bool standing = o.Type == ParkourObstacleType.Mantle || o.Type == ParkourObstacleType.Ledge || o.Type == ParkourObstacleType.ClimbWall;
            float[] distances = runUp > 0f ? new[] { runUp, runUp - 1f, runUp - 2f }
                              : standing ? new[] { 0.75f } : ApproachRunUp;
            var sideways = new List<float> { 0f };
            if (standing && o.TryMeasure(out _, out _, out float width))
                for (float s = 0.5f; s <= width * 0.5f - 0.5f + 0.001f; s += 0.5f) { sideways.Add(s); sideways.Add(-s); }
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            // First a run-up with nothing else in the way; failing that, one past another obstacle (walked over on the way)
            foreach (bool clearPass in new[] { true, false })
            foreach (float side in sideways)
            foreach (float d in distances)
            {
                Vector3 feet = pivot - forward * d + right * side;
                if (!Physics.Raycast(feet + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, Solid, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.point.y - pivot.y) > 0.15f) continue;
                Vector3 bottom = hit.point + Vector3.up * (ParkourStandard.StandCheckRadius + 0.1f);
                Vector3 top = hit.point + Vector3.up * (ParkourStandard.StandCheckHeight - ParkourStandard.StandCheckRadius);
                if (Physics.CheckCapsule(bottom, top, ParkourStandard.StandCheckRadius, ~LayerMask.GetMask("Player", "Enemy"), QueryTriggerInteraction.Ignore)) continue;
                // (2026-11-21: the hall's vaults stand 1.4–2 m apart) the run-up must reach this obstacle, not another one first
                if (clearPass && !standing && d > 0.8f && BlockedOnTheWay(o, hit.point, forward, d - 0.5f)) continue;
                start = hit.point + Vector3.up * OriginAboveFeet;
                return true;
            }
            start = default;
            return false;
        }

        /// <summary>A collider of the obstacle the body's capsule (2 cm thinner, lifted off what it stands on) is in, or null.</summary>
        private static Collider Inside(ParkourObstacle o)
        {
            CharacterController cc = _movement.GetComponent<CharacterController>();
            Vector3 c = _movement.transform.TransformPoint(cc.center);
            float r = cc.radius - 0.02f, half = Mathf.Max(cc.height * 0.5f - cc.radius, 0f);
            Vector3 bottom = c - Vector3.up * (half - 0.1f), top = c + Vector3.up * half;
            foreach (Collider hit in Physics.OverlapCapsule(bottom, top, r, Solid, QueryTriggerInteraction.Ignore))
                if (hit.GetComponentInParent<ParkourObstacle>() == o) return hit;
            return null;
        }

        private static string PathOf(Transform t) => t.parent != null ? $"{t.parent.name}/{t.name}" : t.name;
    }
}
