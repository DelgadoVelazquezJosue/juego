using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Moving along a ledge while hanging (decision P47, the braced hang shimmy of the Dynamic Parkour System), on
    /// the test area's ledge (4 m wide): A and D carry the body along the edge with the hands on it, it stops where
    /// the edge ends or where something stands against the wall, Space climbs from wherever it hangs, and on the ledge
    /// turned 30° it follows that edge. A pose sheet of the shimmy: Logs/PlayModeShimmy/shimmy.png.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string ShimmySheetFolder = "Logs/PlayModeShimmy";

        /// <summary>Largest gap (m) allowed between a holding hand and the edge while shimmying.</summary>
        private const float ShimmyHandTolerance = 0.03f;

        private static IEnumerator Shimmy()
        {
            float x = ParkourTestCircuitBuilder.LedgeX, front = ParkourTestCircuitBuilder.LedgeFront;
            Vector3 start = new Vector3(x, Floor + OriginAboveFeet, front + 0.75f);

            Directory.CreateDirectory(ShimmySheetFolder);
            var sheet = new PoseSheetRenderer(320, 260, 0.6f, studio: false);
            sheet.Begin(2, 4);

            // To each side, from the middle of the ledge
            yield return ShimmyCase(start, Key.D, +1f, "a la derecha", sheet, 0);
            yield return ShimmyCase(start, Key.A, -1f, "a la izquierda", sheet, 1);

            // Held to the end: it stops with the hand still on the edge, and keeps hanging
            yield return Hang(start);
            if (Check(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached, "Shimmy hasta el final: colgado de la cornisa"))
            {
                Keys(Key.D);
                yield return 6f;
                Keys();
                yield return 0.3f;
                LedgeInfo l = _movement.CurrentLedge;
                float edgeEnd = EdgeEnd(l, +1f);
                float hand = Mathf.Max(Vector3.Dot(_handL.position - l.Edge, l.Tangent), Vector3.Dot(_handR.position - l.Edge, l.Tangent));
                Check(Current == _movement.LedgeGrabState && edgeEnd - hand >= 0.10f && edgeEnd - hand <= 0.45f,
                      $"Shimmy hasta el final: se detiene con la mano a {edgeEnd - hand:F2} m del extremo (0.10–0.45) y sigue colgado ({Current?.GetType().Name})");
                sheet.SetMarker(l.EdgeAt(_handR.position));
                sheet.Capture(2, 0, _movement.transform.position + Vector3.up * 0.6f, -l.Normal, Floor);
            }

            // Space climbs from a shifted place: the feet end on the top, beside where the hang started
            yield return Hang(start);
            if (Check(Current == _movement.LedgeGrabState, "Subir tras el shimmy: colgado"))
            {
                Vector3 hangAt = _movement.transform.position;
                Vector3 tangent = _movement.CurrentLedge.Tangent;
                float topY = _movement.CurrentLedge.TopY;
                Keys(Key.D);
                yield return 1.0f;
                Keys();
                yield return 0.2f;
                Visited.Clear();
                yield return Tap(Key.Space);
                for (float t = 0f; t < 4f && !(_movement.IsGrounded && Current == _movement.IdleState); t += 0.1f) yield return 0.1f;
                float shifted = Vector3.Dot(_movement.transform.position - hangAt, tangent);
                Check(Visited.Contains(_movement.LedgeClimbState) && _movement.IsGrounded && Mathf.Abs(_movement.FeetY - topY) < 0.1f && shifted >= 0.3f,
                      $"Subir tras el shimmy: sube desde el punto desplazado {shifted:F2} m y queda de pie arriba (pies {_movement.FeetY - topY:+0.00;-0.00} m) ({VisitedNames()})");
            }

            // A ledge without Climb (2026-11-16, the settlement's broken roof): it is hung from, Space does not climb it
            yield return Hang(start);
            ParkourObstacle ledgeObstacle = _movement.CurrentLedge.Top != null ? _movement.CurrentLedge.Top.GetComponentInParent<ParkourObstacle>() : null;
            if (Check(Current == _movement.LedgeGrabState && ledgeObstacle != null, "Cornisa sin subida: colgado de una cornisa estándar"))
            {
                ParkourActions before = ledgeObstacle.Actions;
                ledgeObstacle.EditorSetActions(before & ~ParkourActions.Climb);
                int refused = _movement.LedgeGrabState.ClimbRefusedCount;
                float topY = _movement.CurrentLedge.TopY;
                Visited.Clear();
                yield return Tap(Key.Space);
                yield return 0.3f;
                yield return Tap(Key.Space);
                yield return 1.5f;
                Check(Current == _movement.LedgeGrabState && !Visited.Contains(_movement.LedgeClimbState) &&
                      _movement.LedgeGrabState.ClimbRefusedCount > refused && _head.position.y < topY,
                      $"Cornisa sin subida: Espacio no sube y sigue colgado ({VisitedNames()}; rechazos {_movement.LedgeGrabState.ClimbRefusedCount - refused}, cabeza {_head.position.y - topY:+0.00;-0.00} m del borde)");
                ledgeObstacle.EditorSetActions(before);
            }

            // Something against the wall beside the hang stops the shimmy before it
            yield return Hang(start);
            if (Check(Current == _movement.LedgeGrabState, "Obstáculo junto a la pared: colgado"))
            {
                LedgeInfo l = _movement.CurrentLedge;
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = "PruebaTemporal";
                pillar.layer = LayerMask.NameToLayer("Obstacle");
                float pillarTop = l.TopY - 0.15f;
                Vector3 at = l.EdgeAt(_movement.transform.position) + l.Tangent * 1.0f + l.Normal * 0.35f;
                pillar.transform.SetPositionAndRotation(new Vector3(at.x, (Floor + pillarTop) * 0.5f, at.z), l.FacingRotation);
                pillar.transform.localScale = new Vector3(0.3f, pillarTop - Floor, 0.7f);
                Physics.SyncTransforms();
                int blockedBefore = _movement.LedgeGrabState.ShimmyBlockedCount;
                Keys(Key.D);
                yield return 2.5f;
                Keys();
                yield return 0.2f;
                var cc = _movement.Controller;
                Vector3 c = _movement.transform.TransformPoint(cc.center);
                float half = Mathf.Max(0f, cc.height * 0.5f - cc.radius);
                bool overlaps = false;
                foreach (Collider hit in Physics.OverlapCapsule(c + Vector3.up * half, c - Vector3.up * half, cc.radius - 0.02f, Solid, QueryTriggerInteraction.Ignore))
                    overlaps |= hit.gameObject == pillar;
                Check(Current == _movement.LedgeGrabState && !overlaps && _movement.LedgeGrabState.ShimmyBlockedCount > blockedBefore,
                      $"Obstáculo junto a la pared: el shimmy se detiene antes, sin meterse en él (solapa: {overlaps}, bloqueos: {_movement.LedgeGrabState.ShimmyBlockedCount - blockedBefore})");
                Object.Destroy(pillar);
                yield return null;
            }

            // The ledge turned 30°: the body follows that edge, not the world's axes
            Quaternion rot = Quaternion.Euler(0f, 180f + ParkourTestCircuitBuilder.LedgeAngle, 0f);
            Vector3 normal = -(rot * Vector3.forward);
            Vector3 angled = new Vector3(x, 0f, ParkourTestCircuitBuilder.LedgeAngledFront) + normal * 0.8f;
            yield return Hang(new Vector3(angled.x, Floor + OriginAboveFeet, angled.z), Quaternion.LookRotation(-normal).eulerAngles.y);
            if (Check(Current == _movement.LedgeGrabState, "Cornisa en ángulo de 30°: colgado"))
            {
                Vector3 tangent = _movement.CurrentLedge.Tangent;
                Vector3 from = _movement.transform.position;
                Keys(Key.D);
                yield return 1.2f;
                Keys();
                yield return 0.2f;
                Vector3 moved = _movement.transform.position - from;
                moved.y = 0f;
                float angle = moved.sqrMagnitude > 0.0001f ? Vector3.Angle(moved, tangent) : 180f;
                Check(moved.magnitude >= 0.3f && angle <= 10f,
                      $"Cornisa en ángulo de 30°: sigue el borde ({moved.magnitude:F2} m a {angle:F1}° del borde)");
            }

            string sheetPath = $"{ShimmySheetFolder}/shimmy.png";
            sheet.Save(sheetPath);
            sheet.Dispose();
            Debug.Log($"{Tag} INFO  Hoja del shimmy: {sheetPath}");
            Keys();
            for (float t = 0f; t < 4f && Current != _movement.IdleState; t += 0.1f)
            {
                if (Current == _movement.LedgeGrabState) { Keys(Key.S); yield return 0.2f; Keys(); }
                yield return 0.1f;
            }
        }

        /// <summary>Lets go of any hang, teleports to <paramref name="start"/> facing the ledge and grabs it with Space.</summary>
        private static IEnumerator Hang(Vector3 start, float yaw = 180f)
        {
            for (float t = 0f; t < 3f && Current == _movement.LedgeGrabState; t += 0.1f)
            {
                Keys(Key.S); // let go of a previous hang
                yield return 0.2f;
                Keys();
                yield return 0.1f;
            }
            yield return Teleport(start, yaw);
            yield return Tap(Key.Space);
            for (float t = 0f; t < 3f && !(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached); t += 0.05f)
                yield return 0.05f;
            yield return 0.4f;
        }

        /// <summary>
        /// Hangs from the middle of the ledge and holds <paramref name="key"/> 1.5 s: the body moves along the edge
        /// (≥ 0.6 m toward <paramref name="side"/>), the hips, chest and head never go into the wall, a holding hand
        /// stays on the edge in every sample, nothing teleports, and once the key is released the body settles back
        /// within 5 cm of the distance to the wall it hung at (the shimmy sways the body toward the wall and down
        /// with each pull, ~10 cm, as the clip does; it must not drift).
        /// </summary>
        private static IEnumerator ShimmyCase(Vector3 start, Key key, float side, string label, PoseSheetRenderer sheet, int column)
        {
            yield return Hang(start);
            if (!Check(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached, $"Shimmy {label}: colgado de la cornisa ({VisitedNames()})"))
                yield break;
            yield return 0.8f; // the body settles under the hands after the grab
            LedgeInfo l0 = _movement.CurrentLedge;
            Vector3 from = _movement.transform.position;
            float wall0 = Vector3.Dot(from - l0.Edge, l0.Normal);
            float worstHand = 0f, closestBody = float.MaxValue, maxSpeed = 0f;
            // Brief section 3 (2026-11-17): the chest leads the hips toward where the body goes, the hips swing under the
            // hands, the head looks ahead, and the start and the stop ease in and out
            float lean = 0f, swingMin = float.MaxValue, swingMax = float.MinValue, look = 0f, firstStep = 0f;
            int samples = 0;
            Transform chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            bool moving = false;
            Vector3 last = from;
            Keys(key);
            for (float t = 0f; t < 1.5f; t += 0.05f)
            {
                yield return 0.05f;
                Vector3 p = _movement.transform.position;
                maxSpeed = Mathf.Max(maxSpeed, (p - last).magnitude / 0.05f);
                last = p;
                LedgeInfo l = _movement.CurrentLedge;
                foreach (Transform bone in new[] { _hips, _animator.GetBoneTransform(HumanBodyBones.Chest), _head })
                    if (bone != null) closestBody = Mathf.Min(closestBody, Vector3.Dot(bone.position - l.Edge, l.Normal));
                worstHand = Mathf.Max(worstHand, Mathf.Min(HandGap(l, _handL.position), HandGap(l, _handR.position)));
                moving |= _movement.LedgeGrabState.ShimmyInput == side;
                if (t < 0.06f) firstStep = Vector3.Dot(p - from, l.Tangent) * side;
                if (t > 0.3f && chest != null && _hips != null && _head != null)
                {
                    lean += Vector3.Dot(chest.position - _hips.position, l.Tangent) * side;
                    float swing = Vector3.Dot(_hips.position - p, l.Tangent);
                    swingMin = Mathf.Min(swingMin, swing);
                    swingMax = Mathf.Max(swingMax, swing);
                    look += Vector3.Dot(_head.forward, l.Tangent) * side;
                    samples++;
                }
                if (Mathf.Abs(t - 0.75f) < 0.026f)
                {
                    sheet.SetMarker(l.EdgeAt(side > 0f ? _handR.position : _handL.position));
                    sheet.Capture(column, 0, p + Vector3.up * 0.6f, -l.Normal, Floor);
                    sheet.Capture(column, 1, p + Vector3.up * 0.6f, Quaternion.Euler(0f, 45f, 0f) * -l.Normal, Floor);
                }
            }
            Keys();
            float moved = Vector3.Dot(_movement.transform.position - from, l0.Tangent) * side;
            Vector3 released = _movement.transform.position;
            yield return 0.4f;
            float coast = Vector3.Dot(_movement.transform.position - released, l0.Tangent) * side;
            Vector3 settled = _movement.transform.position;
            yield return 0.6f;
            float after = Mathf.Abs(Vector3.Dot(_movement.transform.position - settled, l0.Tangent)); // along the edge (it settles off the wall)
            float drift = Vector3.Dot(_movement.transform.position - _movement.CurrentLedge.Edge, _movement.CurrentLedge.Normal) - wall0;
            Check(Current == _movement.LedgeGrabState && moving && moved >= 0.6f && closestBody > 0.05f && Mathf.Abs(drift) < 0.05f &&
                  worstHand <= ShimmyHandTolerance && maxSpeed < 13f,
                  $"Shimmy {label}: {moved:F2} m por el borde (≥ 0.6), torso a ≥ {closestBody:F2} m de la pared, vuelve a {drift:+0.000;-0.000} m de su distancia, mano ≤ {worstHand:F3} m del borde, {maxSpeed:F1} m/s máx.");
            if (samples > 0)
            {
                lean /= samples;
                look /= samples;
                // (the clip alone: chest 0.013 m ahead, hips 0.052 m side to side, head 0.32)
                Check(lean > 0.03f && swingMax - swingMin > 0.07f && look > 0.45f,
                      $"Shimmy {label}: el pecho va delante de la cadera hacia donde avanza ({lean:F3} m, > 0.030), la cadera se balancea bajo las manos ({swingMax - swingMin:F3} m de lado a lado, > 0.070) y la cabeza mira hacia allí ({look:F2}, > 0.45)");
            }
            // (the clip alone: first step 0.017 to 0.026 m, and it halted on release: -0.004 m)
            Check(firstStep < 0.02f && coast > 0.01f && coast < 0.15f && after < 0.01f,
                  $"Shimmy {label}: arranca y se detiene sin tirón (primer paso de 0.05 s: {firstStep:F3} m, < 0.020; al soltar sigue {coast:F3} m en 0.4 s, entre 0.010 y 0.150; después {after:F3} m por el borde, < 0.010)");
        }

        /// <summary>How far (m) a wrist is from its place on the edge (the IK goal of a holding hand).</summary>
        private static float HandGap(LedgeInfo l, Vector3 wrist)
        {
            Vector3 goal = l.EdgeAt(wrist) + Vector3.up * ParkourTimings.WristAboveSurface + l.Normal * ParkourTimings.WristOutOfFace;
            return Vector3.Distance(goal, wrist);
        }

        /// <summary>Where the ledge's face ends toward <paramref name="side"/> (m along its tangent from its Edge).</summary>
        private static float EdgeEnd(LedgeInfo l, float side)
        {
            Bounds b = l.Face != null ? l.Face.bounds : new Bounds(l.Edge, Vector3.zero);
            float end = side > 0f ? float.MinValue : float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                float d = Vector3.Dot(corner - l.Edge, l.Tangent);
                end = side > 0f ? Mathf.Max(end, d) : Mathf.Min(end, d);
            }
            return end * side;
        }
    }
}
