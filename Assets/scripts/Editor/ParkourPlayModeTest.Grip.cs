using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// How the player holds each weapon (2026-11-30, Axel: "las armas cuando las utilizas no se agarran bien con la
    /// mano, las animaciones de la katana tampoco coinciden y la pose de pelea se ve rígida"), section Grip:
    ///  - the fingers close round the handle (the mocap has no fingers: they hung open round the weapon);
    ///  - in a two-handed hold the left hand stays on the handle (not off its end, not on the blade);
    ///  - the blade never goes through the body (chest, hips, head);
    ///  - the feet do not slide while a blow is struck;
    ///  - the guard moves (it breathes and sways): not a frozen pose.
    /// Close-up sheets of the guard and of every blow (Logs/PlayModeGrip/{weapon}.png).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string GripFolder = "Logs/PlayModeGrip";

        /// <summary>The held foot's leg: hip to its lock against the leg's length (over 1: the IK cannot reach the lock).</summary>
        private static string LegStretch(GroundContactConstraint feet, bool left)
        {
            if (feet == null || feet.LockWeight(left) < 0.99f) return "";
            Transform up = _animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform low = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = _animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            float length = Vector3.Distance(up.position, low.position) + Vector3.Distance(low.position, foot.position);
            Vector3 lp = feet.LockPoint(left);
            return $", pierna al bloqueo {Vector3.Distance(up.position, new Vector3(lp.x, foot.position.y, lp.z)) / length:F2} de su largo";
        }

        private static IEnumerator GripSection()
        {
            _weapons = _movement.GetComponent<WeaponHolder>();
            _playerHealth = _movement.GetComponent<HealthSystem>();
            if (_dummy == null) FindDummy();
            if (!Check(_weapons != null && _dummy != null, "Agarre: el jugador tiene WeaponHolder y está el muñeco")) yield break;
            Directory.CreateDirectory(GripFolder);
            (string Name, string Asset)[] sets = { ("katana", WeaponSetup.KatanaData), ("kanabo", WeaponSetup.KanaboData), ("yari", WeaponSetup.YariData) };
            var lamp = new GameObject("GripLamp").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 1.6f;
            try
            {
                foreach (var set in sets)
                {
                    var data = AssetDatabase.LoadAssetAtPath<WeaponData>(set.Asset);
                    if (!Check(data != null, $"Agarre: existe {set.Asset}")) continue;
                    yield return GripWeapon(set.Name, data, lamp);
                }
            }
            finally
            {
                Object.Destroy(lamp.gameObject);
                _weapons.Equip(null);
            }
            yield return FreshPlayer();
        }

        private static IEnumerator GripWeapon(string name, WeaponData data, Light lamp)
        {
            yield return FreshPlayer();
            _weapons.Equip(data);
            Transform handR = _animator.GetBoneTransform(HumanBodyBones.RightHand), handL = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform chest = HandGrip.ChestOf(_animator), hips = _animator.GetBoneTransform(HumanBodyBones.Hips), head = _animator.GetBoneTransform(HumanBodyBones.Head);
            Transform footL = _animator.GetBoneTransform(HumanBodyBones.LeftFoot), footR = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            // The left fist's grip point (where it closes on the handle), not its wrist
            HandGrip.Frame(_animator, false, out Transform leftFist, out Vector3 leftGripLocal, out _);
            var feet = _movement.GetComponentInChildren<GroundContactConstraint>();
            Transform toeL = _animator.GetBoneTransform(HumanBodyBones.LeftToes), toeR = _animator.GetBoneTransform(HumanBodyBones.RightToes);

            var sheet = new PoseSheetRenderer(240, 300, 1.05f, studio: false);
            sheet.SetDepthRange(8f - 1.6f, 8f + 1.6f);
            const int columns = 6;
            sheet.Begin(columns, 5);
            int row = 0, col = 0;
            void Shot(Vector3 view, float size = 0f)
            {
                if (row >= 5) return;
                Vector3 focus = (chest.position + handR.position) * 0.5f;
                lamp.transform.rotation = Quaternion.LookRotation(view + Vector3.down * 0.6f);
                sheet.Capture(row, col, focus, view, Floor);
                if (++col >= columns) { col = 0; row++; }
            }
            try
            {
                // Every blow: the light chain (three presses, buffered) and the heavy one
                float leftOff = 0f, leftOffSum = 0f, bodyIn = 0f, slide = 0f, leftCurl = float.MaxValue;
                int twoHandedFrames = 0, blows = 0;
                string bodyAt = "-", slideAt = "-", leftAt = "-";
                var slideByClip = new Dictionary<string, float>();
                // (2026-12-01) how far in front of the body the blade's three-quarter point reaches in play, against the reach
                // WeaponSetup measured on the clip alone (the attack spaces the body from the target by it)
                var reachByClip = new Dictionary<string, (float play, float data)>();
                var locksAtStart = new Dictionary<string, int>();
                float lockOff = 0f; string lockOffAt = "-";
                void LeftOnHandle(string at)
                {
                    // both hands on it, and in the hand (drawing from the back, the left hand reaches it on the way)
                    if (_weapons.TwoHanded <= 0.9f || _weapons.SheathProgress > 0.01f || _weapons.Base == null) return;
                    float off = HandleDistance(leftFist.TransformPoint(leftGripLocal));
                    leftOffSum += off; twoHandedFrames++;
                    if (off > leftOff) { leftOff = off; leftAt = $"{at}, lado {_weapons.Lead:F0}, asiento {_weapons.SeatValid} a {_weapons.SeatMiss * 100f:F1} cm, manos a {Vector3.Distance(handL.position, handR.position) * 100f:F0} cm"; }
                    if (_weapons.FistLeft > 0.99f) leftCurl = Mathf.Min(leftCurl, FingerCurl(false)); // the fist closed (it eases in 0.12 s)
                }
                for (int press = 0; press < 2; press++)
                {
                    yield return FaceDummy(1.4f);
                    Key key = press == 0 ? Key.J : Key.K;
                    int count = press == 0 ? Mathf.Max(1, data.LightAttacks.Length) : 1;
                    float t0 = Time.time;
                    float[] at = { 0f, 0.15f, 0.3f };
                    int next = 0;
                    PlayerAttackState last = null;
                    float lastProgress = -1f;
                    float[] marks = { 0.2f, 0.45f, 0.7f };
                    Vector3 plantedL = footL.position, plantedR = footR.position, plantedTL = toeL.position, plantedTR = toeR.position;
                    int lastLocks = feet != null ? feet.LockCount : 0;
                    Vector3 bodyStart = _movement.transform.position;
                    float lastYaw = _movement.transform.eulerAngles.y, yawRate = 0f, bodyTurn = 0f;
                    while (Time.time - t0 < 3.4f)
                    {
                        float yawNow = _movement.transform.eulerAngles.y;
                        yawRate = Time.deltaTime > 0f ? Mathf.DeltaAngle(lastYaw, yawNow) / Time.deltaTime : 0f;
                        bodyTurn += Mathf.Abs(Mathf.DeltaAngle(lastYaw, yawNow));
                        lastYaw = yawNow;
                        float t = Time.time - t0;
                        if (next < count && t >= at[next]) { Keys(key); next++; }
                        else Keys();
                        if (Current is PlayerAttackState attack && attack.Data != null && attack.Data.Armed)
                        {
                            float n = attack.Progress;
                            if (attack != last || n < lastProgress - 0.3f)
                            {
                                last = attack; blows++;
                                if (col != 0) { col = 0; row++; }
                                lastProgress = -1f;
                            }
                            foreach (float m in marks)
                                if (lastProgress < m && n >= m) Shot(_movement.transform.right);
                            string clip = attack.Data.Clip ?? "?";
                            if (!_animator.IsInTransition(0)) LeftOnHandle($"{clip} n={n:F2}"); // past the cross-fade from the guard
                            // The blade clear of the body, from the striking part's base to the tip
                            if (_weapons.Base != null && _weapons.Tip != null && !_weapons.IsPutAway)
                            {
                                Vector3 a = _weapons.Base.position, b = _weapons.Tip.position;
                                float depth = Mathf.Max(0.13f - SegmentDistance(chest.position, a, b), 0.12f - SegmentDistance(hips.position, a, b),
                                                        0.1f - SegmentDistance(head.position, a, b));
                                if (depth > bodyIn) { bodyIn = depth; bodyAt = $"{clip} n={n:F2}, dos manos {_weapons.TwoHanded:F2}, lado {_weapons.Lead:F0}, guardando {(_weapons.Sheathed ? 1 : 0)} camino {(_weapons.IsPutAway ? "funda" : _weapons.SheathProgress.ToString("F2"))}, pecho {SegmentDistance(chest.position, a, b) * 100f:F0} cadera {SegmentDistance(hips.position, a, b) * 100f:F0} cabeza {SegmentDistance(head.position, a, b) * 100f:F0} cm, puño-pecho {Vector3.Distance(_weapons.Held.position, chest.position) * 100f:F0} puño-cabeza {Vector3.Distance(_weapons.Held.position, head.position) * 100f:F0}"; }
                            }
                            if (_weapons.Base != null && _weapons.Tip != null && n >= attack.Data.HitStart && n <= attack.Data.HitEnd)
                            {
                                Vector3 p3 = Vector3.Lerp(_weapons.Base.position, _weapons.Tip.position, 0.75f);
                                float up = p3.y - _animator.transform.position.y;
                                Vector3 fwd = Vector3.ProjectOnPlane(_movement.transform.forward, Vector3.up).normalized;
                                float f = Vector3.Dot(p3 - _movement.transform.position, fwd);
                                if (up >= 0.4f && up <= 1.8f && (!reachByClip.TryGetValue(clip, out var r) || f > r.play))
                                    reachByClip[clip] = (f, attack.Data.Reach);
                            }
                            // A foot flat on the ground does not slide (in the strike, not in the steps between)
                            // (the dash's clip glides its foot 3.2 m by design: not held, reported apart)
                            if (n > attack.Data.Impact - 0.15f && n < attack.Data.HitEnd && !CombatTimings.Glides(attack.Data))
                            {
                                // (2026-12-01) a held foot does not slide: measured from where its lock took it, while it holds.
                                // A foot the lock let go (the clip lifted it, a short step) or took again starts over
                                bool relocked = feet != null && feet.LockCount != lastLocks;
                                if (feet != null) lastLocks = feet.LockCount;
                                if (relocked) { bodyStart = _movement.transform.position; bodyTurn = 0f; }
                                if (feet == null || relocked || feet.LockWeight(true) < 0.99f) { plantedL = footL.position; plantedTL = toeL.position; }
                                if (feet == null || relocked || feet.LockWeight(false) < 0.99f) { plantedR = footR.position; plantedTR = toeR.position; }
                                // a foot rolling onto its heel or its ball keeps that point still: the one that moved least
                                float sl = Mathf.Min(Planted(footL, _animator.leftFeetBottomHeight, ref plantedL), Moved(toeL, ref plantedTL, plantedL == footL.position));
                                float sr = Mathf.Min(Planted(footR, _animator.rightFeetBottomHeight, ref plantedR), Moved(toeR, ref plantedTR, plantedR == footR.position));
                                float worst = Mathf.Max(sl, sr);
                                // the rendered contact point against the lock: the IK reaching it or not
                                if (feet != null)
                                    for (int footSide = 0; footSide < 2; footSide++)
                                    {
                                        bool lft = footSide == 0;
                                        if (feet.LockWeight(lft) < 0.99f) continue;
                                        Vector3 lp = feet.LockPoint(lft);
                                        Transform pivot = lp.y > 0.5f ? (lft ? toeL : toeR) : (lft ? footL : footR);
                                        float off = Vector2.Distance(new Vector2(pivot.position.x, pivot.position.z), new Vector2(lp.x, lp.z));
                                        if (off > lockOff) { lockOff = off; lockOffAt = $"{clip} n={n:F2} {(lft ? "izq" : "der")} {(lp.y > 0.5f ? "bola" : "talon")}"; }
                                    }
                                if (!slideByClip.TryGetValue(clip, out float had) || worst > had) slideByClip[clip] = worst;
                                if (feet != null && !locksAtStart.ContainsKey(clip)) locksAtStart[clip] = feet.LockCount;
                                if (worst > slide)
                                {
                                    slide = Mathf.Max(sl, sr);
                                    bool leftFoot = sl >= sr;
                                    slideAt = $"{clip} n={n:F2}, pie {(leftFoot ? "izq" : "der")}, bloqueo {(feet != null ? $"{feet.LockAllowed}/{feet.LockHold} peso {feet.weight:F2} fijo {feet.LockWeight(leftFoot):F2} altura/vel {feet.Contact(leftFoot).ToString("F2")} pie IK {feet.FootIKWeight:F2} rm {_movement.IsRootMotionDriven} bloqueos en el golpe {feet.LockCount - (locksAtStart.TryGetValue(clip, out int l0) ? l0 : feet.LockCount)}" : "sin pies")}, cuerpo a {new Vector2(_movement.Velocity.x, _movement.Velocity.z).magnitude:F2} m/s, golpes {attack.Hits}, hit stop {(_movement.CombatAnimation != null && _movement.CombatAnimation.IsHitStopped)}, recorrido del cuerpo {Flat(_movement.transform.position, bodyStart) * 100f:F0} cm, giro {yawRate:F0}°/s ({bodyTurn:F0}° desde el bloqueo){LegStretch(feet, leftFoot)}";
                                }
                            }
                            else { plantedL = footL.position; plantedR = footR.position; plantedTL = toeL.position; plantedTR = toeR.position; }
                            lastProgress = n;
                        }
                        else if (press == 1 && last != null) break;   // the heavy blow is over: its guard follows
                        yield return 0.01f;
                    }
                    Keys();
                    if (press == 0) yield return 0.3f;
                }
                Check(blows >= 2, $"Agarre {name}: golpea con la cadena y el golpe fuerte ({blows} golpes)");

                // The guard right after the blows (the combat mode holds the weapon out 1.5 s): weapon in hand, breathing
                if (col != 0) { col = 0; row++; }
                Vector3 side = _movement.transform.right, front = -_movement.transform.forward;
                var handPath = new List<Vector3>();
                float curl = float.MaxValue, stance = 1f;
                bool inHand = true;
                string guardLost = "-";
                // the stance coming in after the blow (the clip's recovery, then its blend)
                float waited = 0f;
                for (; waited < 1.2f && _playerAnimator.StanceWeight < 0.95f; waited += 0.03f) yield return 0.03f;
                for (int i = 8; i < 28; i++)   // inside the 1.5 s the combat mode holds the guard after a blow
                {
                    yield return 0.03f;
                    handPath.Add(_movement.transform.InverseTransformPoint(handR.position));
                    curl = Mathf.Min(curl, FingerCurl(true));
                    stance = Mathf.Min(stance, _playerAnimator.StanceWeight);
                    bool held = !_weapons.Sheathed && _weapons.Held != null && _weapons.Held.parent == handR;
                    if ((!held || _playerAnimator.StanceWeight <= 0.9f) && guardLost == "-")
                        guardLost = $"muestra {i}, esperó {waited:F2} s, estado {Current?.GetType().Name}, combate {_movement.InCombat}, guardada {_weapons.Sheathed}, postura {_playerAnimator.StanceWeight:F2}";
                    inHand &= held;
                    LeftOnHandle("guardia");
                    if (i == 12) Shot(side);
                    if (i == 18) Shot(front);
                    if (i == 24) Shot(-side);
                }
                float sway = 0f;
                foreach (Vector3 p in handPath) sway = Mathf.Max(sway, Vector3.Distance(p, handPath[0]));
                Check(stance > 0.9f && inHand, $"Agarre {name}: en guardia con el arma en la mano (postura {stance:F2}, en la mano {inHand}; {guardLost})");
                // 1 cm a second, over the 0.6 s the guard is sampled (a frozen pose moves nothing)
                Check(sway > 0.006f, $"Agarre {name}: la guardia respira, no es una pose congelada (la mano se mueve {sway * 100f:F1} cm en 0.6 s)");
                Check(curl > 100f && _weapons.FistRight > 0.99f, $"Agarre {name}: los dedos de la derecha rodean el mango (flexión {curl:F0}°, cierre {_weapons.FistRight:F2})");
                if (twoHandedFrames > 0)
                {
                    Check(leftOff < 0.07f, $"Agarre {name}: la mano izquierda va sobre el mango a dos manos (peor {leftOff * 100f:F1} cm en {leftAt}; media {leftOffSum / twoHandedFrames * 100f:F1} cm)");
                    Check(leftCurl > 100f, $"Agarre {name}: la mano izquierda se cierra sobre el mango ({leftCurl:F0}°)");
                }
Debug.Log($"{Tag} INFO  Agarre {name}: alcance de la hoja en juego / medido en el clip: {string.Join(", ", reachByClip.Select(kv => $"{kv.Key} {kv.Value.play:F2}/{kv.Value.data:F2} m"))}");
                Check(bodyIn < 0.02f, $"Agarre {name}: la hoja no atraviesa el cuerpo (entra {bodyIn * 100f:F1} cm en {bodyAt})");
                // 10 cm: in Katana_1's lunge the clip's own hips go forward and the back leg, stretched, keeps its locked heel
                // up to 9 cm short (measured 2026-12-01: rendered heel 6.1-9.4 cm from its lock while the body itself moved
                // 3 cm); a sliding foot went 75-115 cm, and one dragged after a knocked-back target 17-24 cm
                Check(slide < 0.10f, $"Agarre {name}: los pies no patinan al golpear (más {slide * 100f:F1} cm; {slideAt}; pie renderizado a {lockOff * 100f:F1} cm de su bloqueo en {lockOffAt}; por clip {string.Join(", ", slideByClip.Select(kv => $"{kv.Key} {kv.Value * 100f:F0}"))})");

                // Away from the fight: the weapon goes back to its place on the body and the hand opens
                yield return Teleport(Corridor(-40f));
                yield return 3.8f;
                if (col != 0) { col = 0; row++; }
                Shot(_movement.transform.right);
                Shot(-_movement.transform.forward);
                Check(_weapons.IsPutAway && _weapons.FistRight < 0.01f && _playerAnimator.StanceWeight < 0.05f,
                      $"Agarre {name}: lejos de la pelea el arma se guarda, la mano se abre y no hay guardia (guardada {_weapons.IsPutAway}, cierre {_weapons.FistRight:F2}, postura {_playerAnimator.StanceWeight:F2})");
            }
            finally
            {
                Keys();
                sheet.Save(Path.Combine(GripFolder, name + ".png"));
                sheet.Dispose();
            }
        }

        /// <summary>How far (m) a foot flat on the ground (its sole within 3 cm) has slid since it was planted; a lifted foot plants again.</summary>
        /// <summary>How far (m, flat) <paramref name="point"/> moved from where it was planted; planted again when <paramref name="lifted"/>.</summary>
        private static float Moved(Transform point, ref Vector3 planted, bool lifted)
        {
            if (lifted) { planted = point.position; return 0f; }
            Vector3 d = point.position - planted;
            d.y = 0f;
            return d.magnitude;
        }

        private static float Planted(Transform foot, float bottom, ref Vector3 planted)
        {
            if (foot.position.y - bottom - Floor > 0.03f) { planted = foot.position; return 0f; }
            Vector3 d = foot.position - planted;
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>
        /// Distance (m) from <paramref name="point"/> to the weapon's handle: from the right hand's grip back along
        /// the weapon (away from the striking part) as far as two hands need (0.32 m).
        /// </summary>
        private static float HandleDistance(Vector3 point)
        {
            Vector3 grip = _weapons.Held.position;
            Vector3 back = (_weapons.Base.position - _weapons.Tip.position).normalized;
            float toBase = Vector3.Dot(_weapons.Base.position - grip, -back);
            // the handle runs from just past the striking part's base, through the grip, to 0.32 m behind it
            Vector3 start = grip - back * Mathf.Max(0f, toBase);
            return SegmentDistance(point, start, grip + back * 0.32f);
        }

        private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>Mean bend (°) of the index, middle, ring and little fingers of a hand (0 = straight).</summary>
        private static float FingerCurl(bool right)
        {
            HumanBodyBones[] fingers = right
                ? new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal }
                : new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal };
            Transform hand = _animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            float sum = 0f;
            int n = 0;
            foreach (HumanBodyBones f in fingers)
            {
                Transform prox = _animator.GetBoneTransform(f);
                if (prox == null || prox.childCount == 0) continue;
                Transform mid = prox.GetChild(0);
                Transform tip = mid.childCount > 0 ? mid.GetChild(0) : null;
                Transform end = tip != null && tip.childCount > 0 ? tip.GetChild(0) : tip;
                if (end == null) continue;
                // From the hand's direction to the knuckle, to the knuckle's direction to the finger's end
                sum += Vector3.Angle(prox.position - hand.position, end.position - prox.position);
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }
    }
}
