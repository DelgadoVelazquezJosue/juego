using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The combat's feel of the Play Mode test (P44), section CombatFeel:
    ///  - the combat slide (Q): not a roll (the head stays over the hips, the Animator in the slide's blend), low
    ///    (the hips drop), fast (its distance in its time, peak speed at once, slowing down after), in the chosen
    ///    direction (forward, back, left, right, back without input), bent by a held direction, invulnerable at
    ///    first, its cooldown, a lowered capsule restored after, stopped by a wall and by an enemy's body; a sheet
    ///    of the four directions (Logs/PlayModeCombatFeel/slide.png);
    ///  - each weapon's own moves (the clips the Animator plays, none shared), one damage per blow and target, no
    ///    idle cutting into a blow, the guard of the weapon in the hand near an opponent and gone away from it; a
    ///    sheet of every move at its impact (armas.png);
    ///  - the parry: a guard raised just in time takes no damage and staggers the attacker, J answers with a stronger
    ///    counter, the stagger ends; a guard held long is the plain block;
    ///  - the reactions: a light blow from the front leans the body back, one from behind forward without snapping it
    ///    around, a heavy blow knocks a light enemy down (blows on the ground do not restart it) and it gets up and
    ///    fights again; the heavy warrior flinches without being interrupted; the player recoils too;
    ///  - deaths: backward from a frontal blow, forward from one from behind, no collisions, navigation or turns
    ///    after; the player dying mid-slide comes back standing with its whole capsule.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string CombatFeelFolder = "Logs/PlayModeCombatFeel";

        private static HitReaction _playerFlinch;
        private static string _stateBeforeSlide = "-";

        private static IEnumerator CombatFeelSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            _weapons = _movement.GetComponent<WeaponHolder>();
            _playerFlinch = _movement.GetComponent<HitReaction>();
            if (_dummy == null) FindDummy();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_weapons != null && _playerFlinch != null && _dummy != null && _padZone != null,
                       "Combate (P44): el jugador tiene WeaponHolder y HitReaction, y están el muñeco y la pista de pruebas"))
                yield break;
            Directory.CreateDirectory(CombatFeelFolder);
            yield return FreshPlayer();
            _weapons.Equip(null);

            yield return FeelSlide();
            yield return FeelSlideBlocked();
            yield return FeelWeapons();
            yield return FeelParry();
            yield return FeelReactions();
            yield return FeelDeaths();
            _weapons.Equip(null);
            yield return FreshPlayer();
        }

        // ─── The combat slide ────────────────────────────────────────────────────────

        /// <summary>What one slide did, sampled every 10 ms.</summary>
        private sealed class SlideLog
        {
            public float MinHips = float.MaxValue, MinHeadOverHips = float.MaxValue, MinCapsule = float.MaxValue, MaxStep;
            public float PeakSpeed, PeakAt = -1f, SpeedLate = -1f;
            public bool SawSlideAnim, SawOtherAnim, SawState;
        }

        private static IEnumerator FollowSlide(SlideLog log, float duration, PoseSheetRenderer sheet = null, int row = 0)
        {
            float t0 = Time.time;
            float[] shots = { 0.04f, 0.14f, 0.28f, 0.42f, 0.62f };
            int shot = 0;
            Vector3 last = _movement.transform.position;
            float lastTime = t0;
            ResetStep();
            while (Time.time - t0 < duration)
            {
                float t = Time.time - t0;
                bool sliding = Current == _movement.DodgeState;
                if (sliding)
                {
                    log.SawState = true;
                    if (AnimIs(PlayerAnimatorIds.Dodge)) log.SawSlideAnim = true;
                    else if (!_animator.IsInTransition(0)) log.SawOtherAnim = true;
                    log.MinHips = Mathf.Min(log.MinHips, _hips.position.y - _movement.FeetY);
                    log.MinHeadOverHips = Mathf.Min(log.MinHeadOverHips, _head.position.y - _hips.position.y);
                    log.MinCapsule = Mathf.Min(log.MinCapsule, _movement.Controller.height);
                }
                // Over the time since the last sample (several frames can pass between two samples)
                Vector3 p = _movement.transform.position;
                float speed = Flat(p, last) / Mathf.Max(0.001f, Time.time - lastTime);
                last = p;
                lastTime = Time.time;
                if (sliding && speed > log.PeakSpeed && t < 0.45f) { log.PeakSpeed = speed; log.PeakAt = t; }
                if (sliding && log.SpeedLate < 0f && t >= 0.4f) log.SpeedLate = speed;
                log.MaxStep = Mathf.Max(log.MaxStep, StepSpeed());
                if (sheet != null && shot < shots.Length && t >= shots[shot])
                {
                    Vector3 focus = _movement.transform.position;
                    focus.y = Floor + 0.8f;
                    sheet.Capture(row, shot, focus, Vector3.right, Floor);
                    shot++;
                }
                yield return 0.01f;
            }
        }

        private static IEnumerator FeelSlide()
        {
            var sheet = new PoseSheetRenderer(220, 280, 1.25f, studio: false);
            sheet.SetDepthRange(8f - 2f, 8f + 2f);
            sheet.Begin(5, 4);
            string[] names = { "adelante", "atrás", "a la izquierda", "a la derecha" };
            Key[] keys = { Key.W, Key.S, Key.A, Key.D };
            Vector2[] expected = { new Vector2(0f, 1f), new Vector2(0f, -1f), new Vector2(-1f, 0f), new Vector2(1f, 0f) };
            // Facing so that every slide runs down the corridor (−Z): sideways the strip is only ~2 m wide (S01's
            // platform stands 2 m to its +X side)
            float[] yaws = { 180f, 0f, 270f, 90f };
            float standingCapsule = _movement.Controller.height;
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    yield return Teleport(Corridor(-30f - 8f * i), yaws[i]);
                    // The cooldown of the previous slide; the standing hips are the highest of its last half second
                    // (one instant of the idle can sit lower)
                    float standingHips = float.MinValue;
                    for (float w = 0f; w < 1.0f; w += 0.02f)
                    {
                        if (w >= 0.5f) standingHips = Mathf.Max(standingHips, _hips.position.y - _movement.FeetY);
                        yield return 0.02f;
                    }
                    Vector3 p0 = _movement.transform.position;
                    Quaternion facing0 = _movement.transform.rotation;
                    Visited.Clear();
                    var log = new SlideLog();
                    _stateBeforeSlide = Current != null ? Current.GetType().Name : "-";
                    yield return Tap(Key.Q, keys[i]);
                    Keys();
                    yield return FollowSlide(log, 0.9f, sheet, i);
                    Vector3 moved = _movement.transform.position - p0;
                    moved.y = 0f;
                    Vector3 local = Quaternion.Inverse(facing0) * moved;
                    Vector2 dir = new Vector2(local.x, local.z).normalized;
                    float distance = moved.magnitude;
                    string label = $"Slide {names[i]}";
                    Check(log.SawState && log.SawSlideAnim && !log.SawOtherAnim && log.MinHeadOverHips > 0.35f,
                          $"{label}: no es una voltereta — el Animator está en el slide y la cabeza siempre sobre la cadera (mín {log.MinHeadOverHips:F2} m)");
                    Check(standingHips - log.MinHips >= 0.08f,
                          $"{label}: baja el centro de gravedad (la cadera baja {(standingHips - log.MinHips) * 100f:F0} cm: de {standingHips:F2} m de pie a {log.MinHips:F2} m; estado antes: {_stateBeforeSlide})");
                    Check(distance > 2.0f && distance < 3.2f && Vector2.Dot(dir, expected[i]) > 0.9f,
                          $"{label}: recorre {distance:F2} m en la dirección pedida (dirección local ({dir.x:F2}, {dir.y:F2}))");
                    Check(log.PeakAt >= 0f && log.PeakAt < 0.2f && log.PeakSpeed > 6f && log.SpeedLate >= 0f && log.SpeedLate < log.PeakSpeed * 0.5f,
                          $"{label}: arranca rápido y frena progresivamente (máx {log.PeakSpeed:F1} m/s a los {log.PeakAt:F2} s, {log.SpeedLate:F1} m/s a los 0.4 s)");
                    Check(log.MinCapsule < standingCapsule * 0.8f && Mathf.Abs(_movement.Controller.height - standingCapsule) < 0.01f,
                          $"{label}: la cápsula baja a {log.MinCapsule:F2} m y vuelve a {_movement.Controller.height:F2} m al terminar");
                    Check(log.MaxStep < TeleportSpeed && Current == _movement.IdleState,
                          $"{label}: sin teleport ({log.MaxStep:F1} m/s) y de vuelta a Idle");
                }
            }
            finally
            {
                sheet.Save(Path.Combine(CombatFeelFolder, "slide.png"));
                sheet.Dispose();
            }

            // Without a direction it slides back, away from what is in front (never into it)
            yield return Teleport(Corridor(-62f));
            yield return 1.0f;
            Vector3 b0 = _movement.transform.position;
            Vector3 forward0 = _movement.transform.forward;
            yield return Tap(Key.Q);
            yield return 0.8f;
            float back = Vector3.Dot(_movement.transform.position - b0, -forward0);
            Check(back > 2.0f, $"Q sin dirección: se desliza hacia atrás ({back:F2} m), nunca hacia lo que tiene delante");

            // Control of the direction: a held W bends a slide to the right toward the front
            yield return Teleport(Corridor(-70f));
            yield return 1.0f;
            Vector3 s0 = _movement.transform.position;
            Quaternion f0 = _movement.transform.rotation;
            yield return Tap(Key.Q, Key.D);
            Keys(Key.D, Key.W);
            yield return 0.3f;
            Keys();
            yield return 0.6f;
            Vector3 bent = Quaternion.Inverse(f0) * (_movement.transform.position - s0);
            Check(bent.x > 1.2f && bent.z > 0.3f, $"Slide con control: mantener W durante un slide a la derecha lo curva hacia delante ({bent.x:F2} m a la derecha, {bent.z:F2} m adelante)");

            // GDD §5.5: invulnerable at first, not after; one per second
            yield return Teleport(Corridor(-80f));
            yield return 1.0f;
            int c0 = _movement.DodgeState.Count;
            yield return Tap(Key.Q, Key.D);
            Keys();
            HitResult early = _playerHealth.TakeDamage(10, _movement.transform.position + _movement.transform.forward * 2f);
            yield return 0.25f;
            HitResult late = _playerHealth.TakeDamage(10, _movement.transform.position + _movement.transform.forward * 2f);
            yield return Tap(Key.Q, Key.A);
            Keys();
            Check(early == HitResult.Ignored && late != HitResult.Ignored,
                  $"Slide: invulnerable al empezar ({early}) y no después de 0.2 s ({late}) (GDD §5.5)");
            Check(_movement.DodgeState.Count == c0 + 1, $"Slide: no se repite antes de 1 s ({_movement.DodgeState.Count - c0} slides)");
            yield return 1.5f;
            yield return FreshPlayer();
        }

        private static IEnumerator FeelSlideBlocked()
        {
            // Into the pad's wall (its +Z face): the controller stops the body before it, nothing goes inside
            float face = ParkourTestCircuitBuilder.PadWallZ + ParkourTestCircuitBuilder.PadWallThickness * 0.5f;
            yield return Teleport(Body(new Vector3(ParkourTestCircuitBuilder.PadWallX, Floor, face + 1.2f)), 180f);
            yield return 1.0f;
            float minBody = float.MaxValue, minHead = float.MaxValue;
            yield return Tap(Key.Q, Key.W);
            Keys();
            for (float t = 0f; t < 0.9f; t += 0.01f)
            {
                minBody = Mathf.Min(minBody, _movement.transform.position.z - _movement.Controller.radius - face);
                minHead = Mathf.Min(minHead, _head.position.z - face);
                yield return 0.01f;
            }
            float r = _movement.Controller.radius * 0.9f;
            Vector3 feet = new Vector3(_movement.transform.position.x, _movement.FeetY, _movement.transform.position.z);
            bool inside = Physics.CheckCapsule(feet + Vector3.up * (r + 0.05f), feet + Vector3.up * (_movement.Controller.height - r), r,
                                               LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore);
            Check(minBody > -0.05f && minHead > -0.05f && !inside,
                  $"Slide contra un muro: se detiene ante él (cuerpo a {minBody * 100f:F0} cm, cabeza a {minHead * 100f:F0} cm de la cara) y se levanta fuera de él");

            // Into an enemy's body: it stops against it, never through it
            yield return FreshPlayer();
            Enemy e = SpawnEnemy(EnemySetup.LightPrefab, Pad(-6f, -2f), 0f, _padZone, noEvasion: true);
            e.enabled = false; // no AI: it stands still, only its body matters here
            yield return Teleport(Body(Pad(-6f, -0.6f)), 180f);
            yield return 0.5f;
            float minGap = float.MaxValue;
            yield return Tap(Key.Q, Key.W);
            Keys();
            for (float t = 0f; t < 0.9f; t += 0.01f)
            {
                minGap = Mathf.Min(minGap, Flat(_movement.transform.position, e.transform.position));
                yield return 0.01f;
            }
            float bodyRadius = e.GetComponentsInChildren<CapsuleCollider>().Where(c => c.gameObject.layer == 0).Select(c => c.radius * c.transform.lossyScale.x).DefaultIfEmpty(0.3f).Max();
            Check(minGap >= _movement.Controller.radius + bodyRadius - 0.08f,
                  $"Slide contra un enemigo: se detiene en su cuerpo (centros a {minGap:F2} m; los cuerpos miden {_movement.Controller.radius + bodyRadius:F2} m)");
            yield return ClearEnemies();
            yield return FreshPlayer();

            // Under a ceiling (a slab 1.6 m up: the slide passes, a standing body would not): a blow after the
            // invulnerability does not interrupt it, and it ends crouched, its capsule never back to full height there
            GameObject slab = TempSlab(CorridorX, -57f, 1.6f, 2.0f, 3f);
            try
            {
                yield return Teleport(Corridor(-56f));
                yield return 1.0f;
                float standingCapsule = _movement.Controller.height;
                yield return Tap(Key.Q, Key.W);
                Keys();
                yield return 0.3f;
                bool underCeiling = _movement.HasCeilingOverhead();
                _playerHealth.TakeDamage(15, _movement.transform.position + _movement.transform.forward * 1.5f);
                float maxCapsule = 0f;
                bool hurt = false;
                for (float t = 0f; t < 0.6f; t += 0.01f)
                {
                    hurt |= Current == _movement.HurtState;
                    if (_movement.HasCeilingOverhead()) maxCapsule = Mathf.Max(maxCapsule, _movement.Controller.height);
                    yield return 0.01f;
                }
                Check(underCeiling && !hurt && Current == _movement.CrouchState && maxCapsule < standingCapsule * 0.8f,
                      $"Slide bajo un techo: un golpe no lo interrumpe y termina agachado (bajo el techo: {underCeiling}, reacción: {hurt}, " +
                      $"estado {Current?.GetType().Name}, cápsula máxima bajo el techo {maxCapsule:F2} m de {standingCapsule:F2} m)");
            }
            finally
            {
                Object.Destroy(slab);
            }
            yield return 0.1f;
            Physics.SyncTransforms();
            if (Current == _movement.CrouchState) yield return Tap(Key.C); // stand up, the slab gone
            yield return 0.5f;
            yield return FreshPlayer();
        }

        // ─── Each weapon's own moves ─────────────────────────────────────────────────

        private static IEnumerator FeelWeapons()
        {
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);
            var kanabo = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KanaboData);
            if (!Check(katana != null && kanabo != null, "Existen los datos de la katana y del kanabo")) yield break;
            (string Name, WeaponData Data, string[] Light, string Heavy)[] sets =
            {
                ("Desarmado", null, new[] { CombatTimings.OiZukiRClip, CombatTimings.OiZukiLClip, CombatTimings.HookClip }, CombatTimings.KickClip),
                ("Katana", katana, new[] { CombatTimings.KatanaRisingClip, CombatTimings.KatanaDiagonalClip, CombatTimings.KatanaSpinClip }, CombatTimings.KatanaLungeClip),
                ("Kanabo", kanabo, new[] { CombatTimings.KanaboChopClip, CombatTimings.KanaboSwingClip }, "MeleeAttack_TwoHanded"),
            };
            var dummyHealth = _dummy.GetComponent<HealthSystem>();
            var played = new Dictionary<string, HashSet<string>>();
            var sheet = new PoseSheetRenderer(220, 280, 1.25f, studio: false);
            sheet.SetDepthRange(8f - 2.6f, 8f + 2.6f);
            sheet.Begin(4, sets.Length);
            try
            {
                for (int w = 0; w < sets.Length; w++)
                {
                    var set = sets[w];
                    _weapons.Equip(set.Data);
                    var clips = new HashSet<string>();
                    played[set.Name] = clips;
                    var damages = new List<int>();
                    System.Action<int, Vector3> onDamage = (amount, source) => damages.Add(amount);
                    dummyHealth.OnDamageReceived += onDamage;
                    int idleCuts = 0, blows = 0, captured = 0;
                    PlayerAttackState lastAttack = null;
                    float lastProgress = -1f;
                    try
                    {
                        // The light chain (three presses, buffered), then the heavy blow
                        yield return FaceDummy(set.Data != null ? 1.4f : 1.0f);
                        for (int press = 0; press < 2; press++)
                        {
                            Key key = press == 0 ? Key.J : Key.K;
                            int count = press == 0 ? set.Light.Length : 1;
                            if (press == 1) yield return FaceDummy(set.Data != null ? 1.4f : 1.0f);
                            float t0 = Time.time;
                            float[] at = { 0f, 0.15f, 0.3f };
                            int next = 0;
                            while (Time.time - t0 < 3.2f)
                            {
                                float t = Time.time - t0;
                                if (next < count && t >= at[next]) { Keys(key); next++; }
                                else Keys();
                                if (Current is PlayerAttackState attack)
                                {
                                    foreach (AnimatorClipInfo info in _animator.GetCurrentAnimatorClipInfo(0))
                                        if (info.weight > 0.5f) clips.Add(info.clip.name);
                                    float n = attack.Progress;
                                    if (attack != lastAttack || n < lastProgress - 0.3f) { blows++; lastAttack = attack; }
                                    // No idle may cut into a blow before its strike is over
                                    if (n >= 0f && n < attack.Data.HitEnd && LocomotionTakesOver()) idleCuts++;
                                    if (lastProgress < attack.Data.Impact && n >= attack.Data.Impact && captured < 4)
                                    {
                                        Vector3 focus = Vector3.Lerp(_movement.transform.position, _dummy.transform.position, 0.4f);
                                        focus.y = Floor + 0.9f;
                                        sheet.Capture(w, captured++, focus, Vector3.right, Floor);
                                    }
                                    lastProgress = n;
                                }
                                else lastAttack = null;
                                yield return 0.01f;
                            }
                            Keys();
                            yield return 0.3f;
                        }
                    }
                    finally
                    {
                        dummyHealth.OnDamageReceived -= onDamage;
                    }
                    int light = set.Data != null ? set.Data.LightAttackDamage : 10, heavy = set.Data != null ? set.Data.HeavyAttackDamage : 20;
                    bool lightClips = set.Light.All(clips.Contains), heavyClip = clips.Contains(set.Heavy);
                    Check(lightClips && heavyClip,
                          $"{set.Name}: usa sus propias animaciones ({string.Join(", ", clips.OrderBy(c => c))})");
                    // Every blow connects, once: the chain's light blows and then the heavy one
                    Check(damages.Count == set.Light.Length + 1 && damages.Take(set.Light.Length).All(d => d == light) && damages[set.Light.Length] == heavy,
                          $"{set.Name}: cada golpe conecta y daña una sola vez al muñeco ({damages.Count} daños: {string.Join(", ", damages)}; {set.Light.Length} ligeros y 1 fuerte)");
                    Check(idleCuts == 0, $"{set.Name}: ninguna animación de reposo interrumpe un golpe ({idleCuts} muestras)");
                }
            }
            finally
            {
                sheet.Save(Path.Combine(CombatFeelFolder, "armas.png"));
                sheet.Dispose();
            }
            // No clip is shared by two of them: each weapon moves its own way
            bool disjoint = true;
            foreach (var a in played)
                foreach (var b in played)
                    if (a.Key != b.Key && a.Value.Overlaps(b.Value.Where(c => c != "Idle")))
                        disjoint = false;
            Check(disjoint, "Ningún arma comparte animaciones de ataque con otra (ni con los puños)");

            // The weapon's guard while fighting, gone away from the fight. (2026-12-01) The guard holds the weapon drawn:
            // the dummy is no rival that draws it, so a blow puts the player in the fight (the guard follows it 1.5 s)
            _weapons.Equip(katana);
            yield return FaceDummy(2.2f);
            Keys(Key.J);
            yield return 0.05f;
            Keys();
            for (float wait = 0f; wait < 2f && Current is PlayerAttackState; wait += 0.05f) yield return 0.05f;
            for (float wait = 0f; wait < 0.8f && _playerAnimator.StanceWeight < 0.95f; wait += 0.05f) yield return 0.05f;
            float katanaGuard = _playerAnimator.StanceWeight;
            string katanaClip = _playerAnimator.StanceClip != null ? _playerAnimator.StanceClip.name : "-";
            _weapons.Equip(kanabo);
            yield return 0.3f;
            string kanaboClip = _playerAnimator.StanceClip != null ? _playerAnimator.StanceClip.name : "-";
            Check(katanaGuard > 0.9f && katanaClip == CombatTimings.KatanaGuardClip && kanaboClip == CombatTimings.KanaboGuardClip,
                  $"Postura de combate: con un rival cerca la katana se sostiene en guardia ({katanaGuard:F2}, {katanaClip}) y el kanabo en la suya ({kanaboClip})");
            yield return Teleport(Corridor(-40f));
            yield return 3.6f;
            Check(_playerAnimator.StanceWeight < 0.05f, $"Postura de combate: lejos de la pelea los brazos vuelven a la marcha ({_playerAnimator.StanceWeight:F2})");
            _weapons.Equip(null);
            yield return FreshPlayer();
        }

        /// <summary>
        /// The locomotion has the Animator during a blow: it is the state playing (not the one the blow's
        /// cross-fade is leaving), or the one a transition goes to.
        /// </summary>
        private static bool LocomotionTakesOver()
        {
            if (_animator.IsInTransition(0)) return _animator.GetNextAnimatorStateInfo(0).shortNameHash == PlayerAnimatorIds.Locomotion;
            return _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == PlayerAnimatorIds.Locomotion;
        }

        // ─── Parry and counter ───────────────────────────────────────────────────────

        private static IEnumerator FeelParry()
        {
            yield return FreshPlayer();
            Enemy e = SpawnEnemy(EnemySetup.LightPrefab, Pad(4f, -4f), 0f, _padZone, noEvasion: true);
            // Still until the player stands in place: the light warrior attacks at once, and a cut landing during
            // the teleport left the player hurt and invulnerable for the next one (nothing to parry)
            e.enabled = false;
            yield return Teleport(Body(Pad(4f, -2.4f)), 180f);
            yield return FreshPlayer();
            e.enabled = true;
            int hp = _playerHealth.CurrentHealth, parries = _movement.BlockState.Parries;
            bool guarded = false, counterOpen = false;
            var effects = new SoundLog();
            // L just before its blow lands
            for (float t = 0f; t < 8f && !guarded; t += 0.01f)
            {
                if (e.StateMachine.CurrentState == e.AttackState && e.AttackState.Attack != null &&
                    e.AttackState.Progress >= e.AttackState.Attack.activeStart - 0.08f)
                {
                    Keys(Key.L);
                    guarded = true;
                }
                yield return 0.01f;
            }
            float parriedAt = Time.time;
            for (float t = 0f; t < 0.6f && _movement.BlockState.Parries == parries; t += 0.01f) yield return 0.01f;
            counterOpen = _movement.CounterOpen;
            bool parried = _movement.BlockState.Parries == parries + 1;
            bool staggered = e.StateMachine.CurrentState == e.HitState && e.HitState.Current == EnemyHitState.Kind.Stagger;
            Check(guarded && parried && _playerHealth.CurrentHealth == hp && e.Parried == 1,
                  $"Parada: la guardia alzada justo antes del corte lo desvía sin daño (vida {hp} → {_playerHealth.CurrentHealth}, paradas {_movement.BlockState.Parries - parries})");
            Check(staggered && counterOpen, "Parada: el atacante queda aturdido (Aturdido) y se abre el contraataque");
            Check(effects.Count("VFX_Parry") == 1 && effects.Count("VFX_Body") == 0,
                  $"Parada: un destello y chispas en el choque, ningún impacto en el cuerpo ({effects.Describe()})");
            effects.Dispose();

            // J answers with the counter: stronger
            int enemyHp = e.Health.CurrentHealth;
            yield return Tap(Key.J, Key.L);
            Keys();
            bool counter = _movement.LightAttackState.Counter;
            for (float t = 0f; t < 0.8f && e.Health.CurrentHealth == enemyHp; t += 0.01f) yield return 0.01f;
            int dealt = enemyHp - e.Health.CurrentHealth;
            Check(counter && dealt == Mathf.RoundToInt(10 * CombatTimings.CounterDamageScale),
                  $"Contraataque: J tras la parada es un golpe más fuerte ({dealt} de daño, el jab hace 10)");

            // The stagger ends and the enemy fights on
            float until = parriedAt + CombatTimings.ParryStagger + 1.5f;
            while (Time.time < until && e.StateMachine.CurrentState == e.HitState) yield return 0.05f;
            Check(e.StateMachine.CurrentState != e.HitState && !e.IsDead, "El aturdimiento termina y el enemigo vuelve a pelear");

            // A guard held long is the plain block: −70 %, no parry
            yield return FreshPlayer();
            Keys(Key.L);
            yield return 0.5f;
            parries = _movement.BlockState.Parries;
            hp = _playerHealth.CurrentHealth;
            for (float t = 0f; t < 8f && _playerHealth.CurrentHealth == hp; t += 0.02f) yield return 0.02f;
            int taken = hp - _playerHealth.CurrentHealth;
            Check(_movement.BlockState.Parries == parries && taken > 0 && taken < 12,
                  $"Una guardia sostenida bloquea sin parar: pasa {taken} de 12");
            Keys();
            yield return ClearEnemies();

            // Mashing L is not a parry: a guard raised again right after being lowered only blocks; one raised after
            // the guard stayed down a while parries (CombatTimings.ParryRearm)
            yield return FreshPlayer();
            Vector3 front = _movement.transform.position + _movement.transform.forward * 1.2f;
            Keys(Key.L);
            yield return 0.15f;
            Keys();
            yield return 0.15f;
            Keys(Key.L);
            yield return 0.05f;
            HitResult mashed = _playerHealth.TakeDamage(12, front, true);
            Keys();
            yield return 0.8f;
            Keys(Key.L);
            yield return 0.05f;
            HitResult timed = _playerHealth.TakeDamage(12, front, true);
            Keys();
            yield return 0.3f;
            Check(mashed == HitResult.Guarded && timed == HitResult.Parried,
                  $"Parada: L en ráfaga solo bloquea ({mashed}); alzada a tiempo tras bajarla un rato, para ({timed})");
            yield return FreshPlayer();
        }

        // ─── Reactions ───────────────────────────────────────────────────────────────

        private static IEnumerator FeelReactions()
        {
            yield return Teleport(Body(Pad(0f, 6f)), 180f);
            Enemy e = SpawnEnemy(EnemySetup.LightPrefab, Pad(-4f, 0f), 0f, _padZone, noEvasion: true);
            var flinch = e.GetComponent<HitReaction>();
            yield return 0.5f;
            if (!Check(flinch != null, "Los enemigos tienen HitReaction")) { yield return ClearEnemies(); yield break; }

            // A light blow from the front: the body leans back; from behind: forward, without snapping around
            e.Health.TakeDamage(10, e.transform.position + e.transform.forward * 1.5f);
            float minLean = 0f;
            for (float t = 0f; t < 0.3f; t += 0.01f) { minLean = Mathf.Min(minLean, flinch.Angle.x); yield return 0.01f; }
            Check(e.HitState.Current == EnemyHitState.Kind.Light && e.HitState.Frontal && minLean < -1.5f,
                  $"Golpe leve de frente: reacción leve y el torso cede hacia atrás ({minLean:F1}°)");
            yield return 1.2f;
            float yaw0 = e.transform.eulerAngles.y, maxLean = 0f, maxTurn = 0f;
            e.Health.TakeDamage(10, e.transform.position - e.transform.forward * 1.5f);
            for (float t = 0f; t < 0.3f; t += 0.01f)
            {
                maxLean = Mathf.Max(maxLean, flinch.Angle.x);
                maxTurn = Mathf.Max(maxTurn, Mathf.Abs(Mathf.DeltaAngle(yaw0, e.transform.eulerAngles.y)));
                yield return 0.01f;
            }
            Check(!e.HitState.Frontal && maxLean > 1.5f && maxTurn < 20f,
                  $"Golpe leve por la espalda: el torso cede hacia delante ({maxLean:F1}°) sin girar de golpe ({maxTurn:F0}°)");
            yield return 1.2f;

            // P45: struck from behind by the player, it recovers facing the attacker (it never keeps its back to it)
            // Held still while the player is placed behind it (aware of the player, it would turn to face it first)
            e.enabled = false;
            Vector3 behind = e.transform.position - e.transform.forward * 1.6f;
            yield return Teleport(Body(behind), Quaternion.LookRotation(e.transform.position - behind).eulerAngles.y);
            e.enabled = true;
            e.Health.TakeDamage(10, _movement.transform.position);
            bool fromBehind = !e.HitState.Frontal;
            yield return 1.0f;
            Vector3 toPlayer = _movement.transform.position - e.transform.position;
            toPlayer.y = 0f;
            float facing = Vector3.Angle(Vector3.ProjectOnPlane(e.transform.forward, Vector3.up), toPlayer);
            Check(fromBehind && facing <= 30f, $"Tras un golpe por la espalda el enemigo se recupera mirando al atacante ({facing:F0}° a 1 s)");
            yield return Teleport(Body(Pad(0f, 6f)), 180f);
            yield return 1.0f;

            // A heavy blow knocks the light warrior down; a blow on the ground does not restart it; it gets up and fights
            int attacks = e.Attacks;
            e.Health.TakeDamage(25, e.transform.position + e.transform.forward * 1.5f);
            bool down = e.HitState.Current == EnemyHitState.Kind.Knockdown && e.StateMachine.CurrentState == e.HitState;
            yield return 0.6f;
            float elapsed = e.HitState.Elapsed;
            e.Health.TakeDamage(10, e.transform.position + e.transform.forward * 1.5f);
            yield return 0.05f;
            bool kept = e.StateMachine.CurrentState == e.HitState && e.HitState.Elapsed > elapsed;
            bool gotUp = false;
            for (float t = 0f; t < 4.5f && e.StateMachine.CurrentState == e.HitState; t += 0.02f)
            {
                gotUp |= e.HitState.GettingUp && e.Anim.Progress(EnemyAnimator.GetUp) >= 0f;
                yield return 0.02f;
            }
            Check(down && kept, "Golpe fuerte: derriba al ligero, y un golpe en el suelo no reinicia la caída");
            Check(gotUp && e.StateMachine.CurrentState != e.HitState, "Derribado: se levanta (Levantarse) y vuelve a pelear");
            yield return Teleport(Body(e.transform.position + e.transform.forward * 1.8f), e.transform.eulerAngles.y + 180f);
            for (float t = 0f; t < 6f && e.Attacks == attacks && !e.IsDead; t += 0.05f) yield return 0.05f;
            Check(e.Attacks > attacks, "La IA ataca otra vez después de recuperarse");
            yield return ClearEnemies();
            yield return FreshPlayer();

            // The heavy warrior: a light blow hurts it and makes it flinch without interrupting it
            Enemy h = SpawnEnemy(EnemySetup.HeavyPrefab, Pad(-4f, 0f), 0f, _padZone, noEvasion: true);
            var heavyFlinch = h.GetComponent<HitReaction>();
            yield return 0.5f;
            heavyFlinch.ResetPeak();
            EnemyState before = h.StateMachine.CurrentState;
            h.Health.TakeDamage(10, h.transform.position + h.transform.forward * 1.5f);
            yield return 0.2f;
            Check(h.StateMachine.CurrentState != h.HitState && heavyFlinch.Peak > 1f,
                  $"Pesado: un golpe leve le duele y lo sacude ({heavyFlinch.Peak:F1}°) sin interrumpirlo");
            yield return ClearEnemies();

            // The player recoils too
            yield return Teleport(Corridor(-40f));
            _playerFlinch.ResetPeak();
            _playerHealth.TakeDamage(15, _movement.transform.position - _movement.transform.forward * 2f);
            yield return 0.25f;
            Check(_playerFlinch.Peak > 2f, $"El jugador también cede con el golpe ({_playerFlinch.Peak:F1}°)");
            yield return 1f;
            yield return FreshPlayer();
        }

        // ─── Deaths ──────────────────────────────────────────────────────────────────

        private static IEnumerator FeelDeaths()
        {
            yield return Teleport(Body(Pad(0f, 8f)), 180f);
            Enemy front = SpawnEnemy(EnemySetup.LightPrefab, Pad(-4f, 0f), 0f, _padZone, noEvasion: true);
            Enemy back = SpawnEnemy(EnemySetup.LightPrefab, Pad(4f, 0f), 0f, _padZone, noEvasion: true);
            yield return 0.5f;
            front.Health.TakeDamage(999, front.transform.position + front.transform.forward * 1.5f);
            back.Health.TakeDamage(999, back.transform.position - back.transform.forward * 1.5f);
            yield return 0.5f;
            bool frontFalls = front.StateMachine.CurrentState == front.DeadState && !front.DeadState.FellForward && front.Anim.Progress(EnemyAnimator.Death) >= 0f;
            bool backFalls = back.StateMachine.CurrentState == back.DeadState && back.DeadState.FellForward && back.Anim.Progress(EnemyAnimator.DeathForward) >= 0f;
            Check(frontFalls && backFalls, "Muerte: cae hacia atrás con un golpe de frente y hacia delante con uno por la espalda");
            yield return 2f;
            bool consistent = true;
            foreach (Enemy d in new[] { front, back })
            {
                bool collidersOff = d.GetComponentsInChildren<Collider>().All(c => !c.enabled);
                consistent &= d.StateMachine.CurrentState == d.DeadState && collidersOff && !d.Agent.enabled &&
                              !EnemyCoordinator.All.Contains(d) && d.Anim.Progress(EnemyAnimator.Locomotion) < 0f;
            }
            Check(consistent, "Muerte: sigue muerto, sin colisiones, navegación ni turnos, y sin volver a la locomoción");
            yield return ClearEnemies();

            // The player dying mid-slide comes back standing with its whole capsule
            yield return Teleport(Corridor(-50f));
            yield return 1f;
            float standing = _movement.Controller.height;
            yield return Tap(Key.Q, Key.D);
            Keys();
            _playerHealth.InstantKill();
            yield return 0.2f;
            bool dead = Current == _movement.DeadState;
            for (float t = 0f; t < 6f && Current == _movement.DeadState; t += 0.1f) yield return 0.1f;
            Check(dead && Current == _movement.IdleState && _playerHealth.CurrentHealth == _playerHealth.MaxHealth &&
                  Mathf.Abs(_movement.Controller.height - standing) < 0.01f,
                  $"Morir a mitad del slide: reaparece de pie con la vida completa y la cápsula entera ({_movement.Controller.height:F2} m)");
        }
    }
}
