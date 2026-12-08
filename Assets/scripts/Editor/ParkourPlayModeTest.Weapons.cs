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
    /// The weapons, the archer's dagger and the models of the Play Mode test (P42):
    ///  - Weapons: the prompt only in reach and in sight, E picks up (the pickup clip, the hand on the handle,
    ///    the weapon in the right hand at the measured moment, gone from the ground), the weapon's own moves on
    ///    the dummy with the GDD's damage, one weapon at a time (taking another leaves the first where the new
    ///    one lay), never through a wall, and what the enemies drop when they die.
    ///  - ArcherDagger: the bow from afar, the dagger drawn when the player catches the archer (it never shoots
    ///    with it out), the cuts' damage, no flicker between the two distances, back to the bow, and death in
    ///    the middle of the switch; the heavy archer (P43) the same cycle with its own damage.
    ///  - Models (P43): every enemy wears its model (the light warrior the Ninja Raw Scan, the archers the Cult
    ///    Member and the Night Hunter, the heavy warrior and the bosses the samurai with their clan's materials),
    ///    whole and with its textured materials, its weapons in its hands; the player wears the Samurai Character
    ///    on Ch45's skeleton; a sheet of the six archetypes in the real scene (Logs/PlayModeWeapons).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string WeaponSheetFolder = "Logs/PlayModeWeapons";

        private static WeaponHolder _weapons;
        private static PlayerInteraction _interaction;
        private static readonly List<WeaponPickup> SpawnedPickups = new List<WeaponPickup>();

        private static WeaponPickup FindPickup(WeaponData weapon)
        {
            foreach (WeaponPickup p in WeaponPickup.All)
                if (p != null && p.Available && p.Weapon == weapon) return p;
            return null;
        }

        private static int CountPickups(WeaponData weapon) => WeaponPickup.All.Count(p => p != null && p.Available && p.Weapon == weapon);

        /// <summary>Feet <paramref name="distance"/> m from the pickup on its +Z side, so a yaw of 180° faces it.</summary>
        private static Vector3 InFrontOf(WeaponPickup pickup, float distance) =>
            Body(new Vector3(pickup.Center.x, Floor, pickup.Center.z + distance));

        /// <summary>Weapon models (a Base and a Punta) under the right hand.</summary>
        private static int WeaponsInHand() => _handR.GetComponentsInChildren<Transform>().Count(t => t.name == "Punta");

        /// <summary>
        /// Weapons the player carries, in the hand or put away on the body: away from a fight the weapon taken goes to its
        /// place on the body (35c7a37, 2026-11-29), so right after E it may already be sheathed.
        /// </summary>
        private static int WeaponsCarried() => _movement.GetComponentsInChildren<Transform>().Count(t => t.name == "Punta");

        /// <summary>The weapon is in the right hand, or put away because there is no fight (see <see cref="WeaponsCarried"/>).</summary>
        private static bool HeldOrPutAway => _weapons.Held != null && (_weapons.Held.IsChildOf(_handR) || _weapons.Sheathed);

        private static void FindDummy()
        {
            _dummy = Object.FindAnyObjectByType<TrainingDummy>();
            if (_dummy == null) return;
            foreach (CapsuleCollider c in _dummy.GetComponentsInChildren<CapsuleCollider>())
                if (c.gameObject.layer == LayerMask.NameToLayer("Enemy")) _dummyBody = c;
        }

        /// <summary>What a press of E did: the pickup clip, the grab and the hand, sampled every 10 ms.</summary>
        private sealed class PickUpLog
        {
            public bool SawState, SawAnim, PromptDuring, SawTeleport;
            public float EquippedAt = -1f, EquippedProgress = -1f, IdleAt = -1f, HandMin = float.MaxValue, MinSole = float.MaxValue;
            public WeaponData Equipped;
        }

        /// <summary>Presses E and follows the pickup for up to <paramref name="duration"/> s (capturing the grab in the sheet's column 0).</summary>
        private static IEnumerator PickUp(PickUpLog log, float duration = 2.5f, bool capture = false)
        {
            WeaponData before = _weapons.CurrentWeapon;
            Visited.Clear();
            Vector3 grab = _interaction.Focus != null ? _interaction.Focus.GripPoint : _movement.transform.position;
            yield return Tap(Key.E);
            float t0 = Time.time;
            ResetStep();
            while (Time.time - t0 < duration)
            {
                float t = Time.time - t0;
                PlayerState s = Current;
                if (s == _movement.PickUpState)
                {
                    log.SawState = true;
                    if (AnimIs(PlayerAnimatorIds.PickUp)) log.SawAnim = true;
                    if (_interaction.PromptVisible) log.PromptDuring = true;
                    if (!_movement.PickUpState.Taken || _movement.PickUpState.Progress < CombatTimings.PickUpGrab + 0.05f)
                        log.HandMin = Mathf.Min(log.HandMin, Vector3.Distance(_handR.position, grab));
                }
                if (StepSpeed() > TeleportSpeed) log.SawTeleport = true;
                if (_movement.IsGrounded) log.MinSole = Mathf.Min(log.MinSole, SoleClearance);
                if (log.EquippedAt < 0f && _weapons.CurrentWeapon != before)
                {
                    log.EquippedAt = t;
                    log.Equipped = _weapons.CurrentWeapon;
                    log.EquippedProgress = _movement.PickUpState.Progress;
                    if (capture && _combatSheet != null)
                    {
                        Vector3 focus = _movement.transform.position + _movement.transform.forward * 0.3f;
                        focus.y = Floor + 0.8f;
                        _combatSheet.Capture(0, 0, focus, Vector3.right, Floor);
                        _combatSheet.Capture(1, 0, focus, new Vector3(1f, 0f, -1f), Floor);
                    }
                }
                if (log.SawState && log.IdleAt < 0f && (s == _movement.IdleState || s == _movement.RunState)) log.IdleAt = t;
                if (log.IdleAt >= 0f && t > log.IdleAt + 0.2f) break;
                yield return 0.01f;
            }
        }

        // ─── Weapons ─────────────────────────────────────────────────────────────────

        private static IEnumerator Weapons()
        {
            _weapons = _movement.GetComponent<WeaponHolder>();
            _interaction = _movement.GetComponent<PlayerInteraction>();
            _playerHealth = _movement.GetComponent<HealthSystem>();
            if (!Check(_weapons != null && _interaction != null, "El jugador tiene WeaponHolder y PlayerInteraction")) yield break;
            yield return FreshPlayer();
            _weapons.Equip(null);
            // Only the area's weapons (S12): what the enemies of earlier sections dropped is removed
            foreach (WeaponPickup p in WeaponPickup.All.ToArray())
                if (p != null && p.transform.parent == null) Object.Destroy(p.gameObject);
            yield return null;
            FindDummy();
            var katanaData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);
            var kanaboData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KanaboData);
            WeaponPickup katana = FindPickup(katanaData), kanabo = FindPickup(kanaboData);
            if (!Check(_dummy != null && katana != null && kanabo != null, "S12: el muñeco, una katana y un kanabo en el suelo para recoger")) yield break;
            Directory.CreateDirectory(WeaponSheetFolder);
            _combatSheet = new PoseSheetRenderer(260, 300, 1.25f, studio: false);
            _combatSheet.SetDepthRange(8f - 2.6f, 8f + 2.6f);
            _combatSheet.Begin(5, 2);

            // The prompt: not from 4 m, yes from 1.2 m, not just past the range, not while attacking
            yield return Teleport(InFrontOf(katana, 4f), 180f);
            yield return 0.2f;
            Check(_interaction.Focus == null && !_interaction.PromptVisible, "A 4 m de la katana no aparece el aviso");
            yield return Teleport(InFrontOf(katana, PlayerInteraction.Range + 0.4f), 180f);
            yield return 0.2f;
            Check(_interaction.Focus == null && !_interaction.PromptVisible, $"Justo fuera del alcance ({PlayerInteraction.Range + 0.4f:F1} m) tampoco");
            yield return Teleport(InFrontOf(katana, 1.2f), 180f);
            yield return 0.2f;
            Check(_interaction.Focus == katana && _interaction.PromptVisible && _interaction.PromptLabel.Contains(PlayerInteraction.PromptText) &&
                  _interaction.PromptLabel.Contains("Katana"),
                  $"A 1.2 m aparece el aviso \"{_interaction.PromptLabel.Replace('\n', ' ')}\"");
            yield return Tap(Key.J);
            yield return 0.1f;
            bool hiddenAttacking = Current is PlayerAttackState && !_interaction.PromptVisible;
            yield return 1.2f;
            Check(hiddenAttacking, "Atacando no se puede recoger: el aviso se oculta");

            // E: the pickup clip, the hand on the handle, the katana in the right hand at the grab
            yield return Teleport(InFrontOf(katana, 1.2f), 180f);
            yield return 0.2f;
            var pick = new PickUpLog();
            yield return PickUp(pick, capture: true);
            Check(pick.SawState && pick.SawAnim, "E: el personaje recoge el arma con su animación (LowPoly Gathering en espejo)");
            Check(pick.Equipped == katanaData && Mathf.Abs(pick.EquippedProgress - CombatTimings.PickUpGrab) < 0.08f,
                  $"La katana pasa a la mano en el momento medido (n = {pick.EquippedProgress:F2}; agarre en {CombatTimings.PickUpGrab:F2})");
            Check(pick.HandMin < 0.15f, $"La mano derecha llega al mango antes de tomarlo ({pick.HandMin * 100f:F0} cm)");
            Check(katana == null && CountPickups(katanaData) == 0, "La katana desaparece del suelo: no queda duplicada");
            Check(HeldOrPutAway && _weapons.Base != null && _weapons.Tip != null && WeaponsCarried() == 1,
                  $"La katana está en la mano derecha (o enfundada, sin pelea), con su base y su punta ({WeaponsCarried()} arma encima)");
            Check(!pick.PromptDuring && !pick.SawTeleport && pick.IdleAt > 0f && pick.IdleAt < 2.2f,
                  $"Sin aviso ni teleport durante el movimiento, y de vuelta a la locomoción a los {pick.IdleAt:F2} s");
            Check(pick.MinSole > -Penetration, $"Agachado, los pies no atraviesan el suelo ({pick.MinSole * 100f:F1} cm)");

            // The katana's moves on the dummy: its cuts (20) and its heavy cut (35), struck with the blade
            yield return FaceDummy(1.4f);
            var log = new CombatLog { Columns = new Dictionary<string, int> { ["Corte 1"] = 1 } };
            yield return CombatRun(2.4f, log, null, (0f, Key.J), (0.15f, Key.J), (0.3f, Key.J));
            Check(log.Anims.Contains(Animator.StringToHash("Katana_1")) && log.Anims.Contains(Animator.StringToHash("Katana_2")) &&
                  log.Anims.Contains(Animator.StringToHash("Katana_3")), "Con katana, J → J → J usa sus tres cortes (no los puños)");
            Check(log.Hits.Count == 3 && log.Hits.TrueForAll(h => h.Damage == katanaData.LightAttackDamage),
                  $"Cada corte conecta y hace {katanaData.LightAttackDamage} (GDD §18) ({log.Describe()})");
            Check(log.Hits.Count > 0 && log.Hits[0].Distance > 0.9f,
                  $"La hoja alcanza más que un puño: primer corte a {(log.Hits.Count > 0 ? log.Hits[0].Distance : 0f):F2} m del eje del muñeco");
            Check(log.MinDistance >= ParkourTestCircuitBuilder.DummyPostRadius + 0.3f && log.MaxStepSpeed < TeleportSpeed,
                  $"Los cortes avanzan sin teleport ni meterse en el muñeco (distancia mínima {log.MinDistance:F2} m)");
            yield return SettleDummy();
            yield return FaceDummy(1.5f);
            log = new CombatLog { Columns = new Dictionary<string, int> { ["Tajo"] = 2 } };
            yield return CombatRun(2.0f, log, null, (0f, Key.K));
            Check(log.Anims.Contains(Animator.StringToHash("Katana_Fuerte")) && log.Hits.Count == 1 && log.Hits[0].Damage == katanaData.HeavyAttackDamage,
                  $"Con katana, K es su tajo fuerte de {katanaData.HeavyAttackDamage} ({log.Describe()})");
            yield return SettleDummy();

            // One weapon at a time: taking the kanabo leaves the katana where the kanabo lay
            Vector3 kanaboAt = kanabo.transform.position;
            yield return Teleport(InFrontOf(kanabo, 1.2f), 180f);
            yield return 0.2f;
            Check(_interaction.Focus == kanabo && _interaction.PromptLabel.Contains("Kanabo"), "Junto al kanabo el aviso lo nombra");
            pick = new PickUpLog();
            yield return PickUp(pick);
            WeaponPickup left = FindPickup(katanaData);
            Check(_weapons.CurrentWeapon == kanaboData && _weapons.Held != null && _weapons.Held.name == "Kanabo" && WeaponsCarried() == 1,
                  $"E con katana en la mano: ahora lleva el kanabo, una sola arma ({WeaponsCarried()} encima)");
            Check(kanabo == null && CountPickups(kanaboData) == 0 && left != null && CountPickups(katanaData) == 1 && Flat(left.transform.position, kanaboAt) < 0.8f,
                  $"La katana queda en el suelo donde estaba el kanabo (a {(left != null ? Flat(left.transform.position, kanaboAt) : -1f):F2} m), sin duplicados");
            if (left != null) SpawnedPickups.Add(left);

            // The kanabo's moves: slower, heavier
            yield return FaceDummy(1.6f);
            log = new CombatLog { Columns = new Dictionary<string, int> { ["Golpe 1"] = 3 } };
            yield return CombatRun(2.0f, log, null, (0f, Key.J));
            Check(log.Anims.Contains(Animator.StringToHash("Kanabo_1")) && log.Hits.Count == 1 && log.Hits[0].Damage == kanaboData.LightAttackDamage,
                  $"Con kanabo, J es su golpe de {kanaboData.LightAttackDamage} ({log.Describe()})");
            yield return SettleDummy();
            yield return FaceDummy(1.6f);
            log = new CombatLog { Columns = new Dictionary<string, int> { ["Golpe alto"] = 4 } };
            yield return CombatRun(2.4f, log, null, (0f, Key.K));
            Check(log.Anims.Contains(Animator.StringToHash("Kanabo_Fuerte")) && log.Hits.Count == 1 && log.Hits[0].Damage == kanaboData.HeavyAttackDamage,
                  $"Con kanabo, K es su golpe alto de {kanaboData.HeavyAttackDamage} ({log.Describe()})");
            yield return SettleDummy();

            // P51: the bokken of chapter 1, the katana's moves in light wood with low damage (given, never on the ground)
            var bokkenData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.BokkenData);
            if (Check(bokkenData != null, $"Existe {WeaponSetup.BokkenData}"))
            {
                Check(bokkenData.Kind == WeaponKind.Katana && bokkenData.LightAttackDamage == 5 && bokkenData.HeavyAttackDamage == 10 &&
                      bokkenData.LightAttackDamage < katanaData.LightAttackDamage &&
                      bokkenData.LightAttacks.Length == katanaData.LightAttacks.Length && bokkenData.HeavyAttack != null &&
                      bokkenData.HeavyAttack.state == katanaData.HeavyAttack.state,
                      $"El bokken usa los golpes de la katana con daño {bokkenData.LightAttackDamage}/{bokkenData.HeavyAttackDamage} (katana {katanaData.LightAttackDamage}/{katanaData.HeavyAttackDamage})");
                _weapons.Equip(bokkenData);
                yield return 0.2f;
                Renderer[] wood = _weapons.Held != null ? _weapons.Held.GetComponentsInChildren<Renderer>() : new Renderer[0];
                Check(_weapons.CurrentWeapon == bokkenData && _weapons.Held != null && _weapons.Held.IsChildOf(_handR) && WeaponsInHand() == 1 &&
                      wood.Length > 0 && wood.All(r => r.sharedMaterials.All(m => m != null && m.name == "Bokken")),
                      $"Equipar el bokken lo pone en la mano derecha, todo de madera ({wood.Length} piezas, {WeaponsInHand()} arma en la mano)");
                yield return FaceDummy(1.4f);
                log = new CombatLog();
                yield return CombatRun(1.6f, log, null, (0f, Key.J));
                Check(log.Anims.Contains(Animator.StringToHash("Katana_1")) && log.Hits.Count == 1 && log.Hits[0].Damage == 5,
                      $"Con bokken, J es el corte de la katana y al muñeco le resta 5 ({log.Describe()})");
                yield return SettleDummy();
                yield return FaceDummy(1.5f);
                log = new CombatLog();
                yield return CombatRun(2.0f, log, null, (0f, Key.K));
                Check(log.Anims.Contains(Animator.StringToHash("Katana_Fuerte")) && log.Hits.Count == 1 && log.Hits[0].Damage == 10,
                      $"Con bokken, K es la estocada de la katana y resta 10 ({log.Describe()})");
                yield return SettleDummy();
                _weapons.Equip(kanaboData); // what the rest of the section expects in the hand
                yield return 0.2f;
            }

            // P52: the yari of the GDD (§5.10, §18): 18/30, the katana's moves with a longer reach, picked up with E
            var yariData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.YariData);
            if (Check(yariData != null && yariData.Kind == WeaponKind.Yari && yariData.LightAttackDamage == 18 && yariData.HeavyAttackDamage == 30 &&
                      yariData.Strike == StrikeKind.Blade, $"Existe {WeaponSetup.YariData}: yari de 18/30, golpea con hoja"))
            {
                Transform yariTip = yariData.HeldPrefab != null ? yariData.HeldPrefab.transform.Find("Punta") : null;
                Transform katanaTip = katanaData.HeldPrefab.transform.Find("Punta");
                Check(yariTip != null && yariTip.localPosition.magnitude > katanaTip.localPosition.magnitude + 0.5f,
                      $"La punta de la yari queda más lejos de la mano ({(yariTip != null ? yariTip.localPosition.magnitude : 0f):F2} m) que la de la katana ({katanaTip.localPosition.magnitude:F2} m)");
                // The body steps in toward a target, but the approach speed caps that step at ~0.7 m before the rising
                // cut's impact: from 3.1 m the katana's blade passes 90 cm short and the yari's ~0.3 m (sometimes hits).
                // At 2.6 m (the katana steps in 0.7 to 0.9 m, the yari up to ~0.4 m) the katana missed and the yari hit. Since
                // every blow reaches 10 cm farther and the blade's sweep follows its arc (2026-12-01) the katana's tip touched
                // the dummy from 2.6 m (body at 1.59 m): 2.8 m
                const float FarReach = 2.8f;
                _weapons.Equip(katanaData);
                yield return 0.2f;
                yield return FaceDummy(FarReach);
                log = new CombatLog();
                yield return CombatRun(1.6f, log, null, (0f, Key.J));
                Check(log.Hits.Count == 0, $"Con katana, a {FarReach} m del eje del muñeco J no conecta ({log.Describe()})");
                yield return SettleDummy();

                WeaponPickup yari = WeaponPickup.Spawn(yariData, new Vector3(_dummy.transform.position.x + 3f, Floor, _dummy.transform.position.z + 3f), Quaternion.identity);
                SpawnedPickups.Add(yari);
                yield return Teleport(InFrontOf(yari, 1.2f), 180f);
                yield return 0.2f;
                bool named = _interaction.Focus == yari && _interaction.PromptLabel.Contains("Yari");
                pick = new PickUpLog();
                yield return PickUp(pick);
                Check(named && pick.SawState && _weapons.CurrentWeapon == yariData && HeldOrPutAway && WeaponsCarried() == 1,
                      $"Recoger_Yari: el aviso la nombra y E la pone en la mano derecha o enfundada ({WeaponsCarried()} arma encima)");

                yield return FaceDummy(FarReach);
                log = new CombatLog();
                yield return CombatRun(1.6f, log, null, (0f, Key.J));
                Check(log.Anims.Contains(Animator.StringToHash("Katana_1")) && log.Hits.Count == 1 && log.Hits[0].Damage == 18,
                      $"Con yari, a {FarReach} m J conecta con el corte de la katana y resta 18 ({log.Describe()})");
                yield return SettleDummy();
                // K from where the katana's own K is tried: the dash's blade sweeps from overhead and ends across the
                // shoulders, so from afar whether the long arc crosses the dummy in the window depends on the frame
                yield return FaceDummy(1.5f);
                log = new CombatLog();
                yield return CombatRun(2.0f, log, null, (0f, Key.K));
                Check(log.Anims.Contains(Animator.StringToHash("Katana_Fuerte")) && log.Hits.Count == 1 && log.Hits[0].Damage == 30,
                      $"Con yari, K es la estocada y resta 30 ({log.Describe()})");
                yield return SettleDummy();
                _weapons.Equip(kanaboData); // what the rest of the section expects in the hand (the katana left on the ground is cleared at the end)
                yield return 0.2f;
            }

            // Never through a wall: a katana 1.4 m away behind the 3 m wall of S13's pad
            float wx = ParkourTestCircuitBuilder.PadWallX, wz = ParkourTestCircuitBuilder.PadWallZ;
            WeaponPickup behind = WeaponPickup.Spawn(katanaData, new Vector3(wx, Floor, wz - 0.6f), Quaternion.Euler(0f, 90f, 0f));
            SpawnedPickups.Add(behind);
            yield return Teleport(Body(new Vector3(wx, Floor, wz + 0.8f)), 180f);
            yield return 0.2f;
            float across = Flat(_movement.transform.position, behind.Center);
            bool noPrompt = _interaction.Focus == null && !_interaction.PromptVisible;
            Visited.Clear();
            yield return Tap(Key.E);
            yield return 0.6f;
            Check(noPrompt && !Visited.Contains(_movement.PickUpState) && _weapons.CurrentWeapon == kanaboData && behind != null && behind.Available,
                  $"Con el muro en medio, la katana a {across:F2} m no se ve ni se recoge");

            // What the enemies drop when they die (GDD §12): the light warrior its katana, the heavy one its kanabo,
            // the archers and the bosses nothing
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (Check(_padZone != null, "S13: la pista de pruebas para los enemigos"))
            {
                yield return Teleport(Body(Pad(0f, 14f)), 180f);
                Enemy light = SpawnEnemy(EnemySetup.LightPrefab, Pad(-3f, 0f), 0f, _padZone);
                Enemy heavy = SpawnEnemy(EnemySetup.HeavyPrefab, Pad(3f, 0f), 0f, _padZone);
                Enemy archer = SpawnEnemy(EnemySetup.ArcherPrefab, Pad(0f, -6f), 0f, _padZone);
                yield return 0.5f;
                foreach (Enemy e in new[] { light, heavy, archer }) e.Health.TakeDamage(9999, e.transform.position + e.transform.forward);
                yield return 0.6f;
                Check(light.Dropped != null && light.Dropped.Weapon == katanaData && !light.HeldWeapon.activeSelf && Flat(light.Dropped.Center, light.transform.position) < 1.5f &&
                      Mathf.Abs(light.Dropped.Center.y - Floor) < 0.15f,
                      $"El guerrero ligero muere y su katana queda en el suelo a su lado (y no en su mano)");
                Check(heavy.Dropped != null && heavy.Dropped.Weapon == kanaboData && !heavy.HeldWeapon.activeSelf,
                      "El guerrero pesado suelta su kanabo");
                var heavyArcher = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySetup.HeavyArcherPrefab).GetComponent<Enemy>();
                Check(archer.Dropped == null && archer.Data.dropWeapon == null && heavyArcher.Data.dropWeapon == null, "Los arqueros no sueltan nada (GDD §12)");
                var leader = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySetup.LeaderPrefab).GetComponent<Enemy>();
                var commander = AssetDatabase.LoadAssetAtPath<GameObject>(EnemySetup.CommanderPrefab).GetComponent<Enemy>();
                Check(leader.Data.dropWeapon == null && commander.Data.dropWeapon == null, "Los jefes no sueltan su katana (GDD §13)");
                if (light.Dropped != null) SpawnedPickups.Add(light.Dropped);
                if (heavy.Dropped != null) SpawnedPickups.Add(heavy.Dropped);

                // The dropped katana can be picked up: the kanabo stays in its place
                WeaponPickup dropped = light.Dropped;
                if (dropped != null)
                {
                    yield return Teleport(InFrontOf(dropped, 1.1f), 180f);
                    yield return 0.2f;
                    pick = new PickUpLog();
                    yield return PickUp(pick);
                    Check(_weapons.CurrentWeapon == katanaData && dropped == null && WeaponsCarried() == 1,
                          "La katana que soltó el enemigo se recoge con E");
                }
                yield return ClearEnemies();
            }

            // Back to bare hands for the rest of the run
            _weapons.Equip(null);
            foreach (WeaponPickup p in WeaponPickup.All.ToArray())
                if (p != null && (SpawnedPickups.Contains(p) || p.transform.parent == null)) Object.Destroy(p.gameObject);
            SpawnedPickups.Clear();
            yield return 0.2f;
            Check(_weapons.CurrentWeapon == null && _weapons.Held == null && WeaponsInHand() == 0, "Sin arma: vuelve a los puños");

            string path = $"{WeaponSheetFolder}/armas.png";
            _combatSheet.Save(path);
            _combatSheet.Dispose();
            _combatSheet = null;
            File.WriteAllText(Path.ChangeExtension(path, ".txt"),
                "Columnas: recoger (agarre) · katana corte 1 · katana tajo · kanabo golpe 1 · kanabo golpe alto (en el impacto). Fila 1: de lado; fila 2: en diagonal.\n");
            Debug.Log($"{Tag} INFO  Hoja de armas: {path}");
        }

        // ─── The archer's dagger ──────────────────────────────────────────────────────

        /// <summary>Metres from the archer at which it surely puts its dagger away: its exit distance (EnemyCombatState.
        /// ArcherSwitch) and 4 m more, as the archer runs toward the player in the frame before it decides.</summary>
        private static float FarFromArcher(Enemy archer) =>
            Mathf.Max(archer.Data.meleeExitDistance, archer.Data.retreatDistance + 3f) + 4f;

        private static IEnumerator ArcherDagger()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (!Check(_padZone != null, "S13: la pista de pruebas para el arquero")) yield break;
            yield return FreshPlayer();

            // The bow from afar, the dagger put away
            yield return Teleport(Body(Pad(0f, 10f)), 180f);
            Enemy a = SpawnEnemy(EnemySetup.ArcherPrefab, Pad(0f, 0f), 0f, _padZone);
            for (float t = 0f; t < 5f && a.Shots == 0; t += 0.1f) yield return 0.1f;
            Check(a.Shots > 0 && a.Mode == Enemy.ArcherMode.RangedCombat && a.Dagger != null && !a.Dagger.activeSelf,
                  $"Arquero: a 10 m dispara con el arco y la daga está guardada ({a.Shots} flechas, modo {a.Mode})");

            // Caught at 2 m: it draws the dagger, which appears in its hand halfway through the motion. The player
            // is placed at once (Teleport waits 0.7 s for the camera, and the switch would start unseen); when the
            // dagger appears is read on the switch's own clock
            yield return FreshPlayer();
            _movement.Teleport(Body(Pad(0f, 2f)), Quaternion.Euler(0f, 180f, 0f));
            float switchStart = -1f, half = -1f, meleeAt = -1f, t0 = Time.time;
            for (float t = 0f; t < 4f && meleeAt < 0f; t += 0.02f)
            {
                if (switchStart < 0f && a.Mode == Enemy.ArcherMode.SwitchingToMelee) switchStart = Time.time - t0;
                if (half < 0f && a.Dagger.activeSelf && a.StateMachine.CurrentState == a.SwitchWeaponState) half = a.SwitchWeaponState.Elapsed;
                if (a.Mode == Enemy.ArcherMode.MeleeCombat && a.StateMachine.CurrentState != a.SwitchWeaponState) meleeAt = Time.time - t0;
                yield return 0.02f;
            }
            Check(switchStart >= 0f && meleeAt >= 0f && a.Dagger.activeSelf,
                  $"Arquero: con el jugador a 2 m saca la daga (empieza a los {switchStart:F2} s, lista a los {meleeAt:F2} s)");
            Check(half > a.Data.switchTime * 0.3f && half < a.Data.switchTime * 0.75f,
                  $"La daga aparece en la mano a mitad del movimiento ({half:F2} s de {a.Data.switchTime:F2} s)");

            // With the dagger out: cuts of 8, never an arrow
            int shots = a.Shots;
            var log = new EnemyLog(a, _playerHealth);
            for (float t = 0f; t < 5f; t += 0.02f)
            {
                log.Sample();
                yield return 0.02f;
            }
            log.Dispose();
            Check(a.Shots == shots, $"Con la daga en la mano no dispara ({a.Shots - shots} flechas)");
            Check(log.Attacks > 0 && log.AttackNames.All(n => n.StartsWith("Tajo corto")),
                  $"Ataca con la daga: {string.Join(", ", log.AttackNames)}");
            Check(log.Damage.Count > 0 && log.Damage.All(d => d == 8), $"Cada cuchillada hace 8 ({string.Join(", ", log.Damage)})");

            // Between the two distances nothing changes: no flicker
            yield return FreshPlayer();
            yield return Teleport(Body(a.transform.position + a.transform.forward * 4.5f), 180f);
            bool steady = true;
            for (float t = 0f; t < 2f; t += 0.05f)
            {
                float d = Flat(a.transform.position, _movement.transform.position);
                if (d > a.Data.meleeEnterDistance && d < a.Data.meleeExitDistance && a.Mode != Enemy.ArcherMode.MeleeCombat) steady = false;
                yield return 0.05f;
            }
            Check(steady, $"Entre {a.Data.meleeEnterDistance:F0} y {a.Data.meleeExitDistance:F0} m no alterna entre arco y daga");

            // Far again: the dagger goes away and the bow shoots. Since 35c7a37 (2026-11-28) it puts the dagger away beyond
            // max(meleeExitDistance, retreatDistance + 3) = 8 m, not 6: 9 m from its last spot left the player at 7.9 m
            Vector3 away = a.transform.position + (a.transform.position - _movement.transform.position).normalized * -FarFromArcher(a);
            Enemy.ArcherMode before = a.Mode;
            _movement.Teleport(Body(new Vector3(away.x, Floor, away.z)), Quaternion.Euler(0f, 180f, 0f));
            float rangedAt = -1f;
            for (float t = 0f; t < 4f && rangedAt < 0f; t += 0.05f)
            {
                if (a.Mode == Enemy.ArcherMode.RangedCombat) rangedAt = t;
                yield return 0.05f;
            }
            shots = a.Shots;
            for (float t = 0f; t < 5f && a.Shots == shots; t += 0.1f) yield return 0.1f;
            Check(before == Enemy.ArcherMode.MeleeCombat && rangedAt > 0f && !a.Dagger.activeSelf && a.Shots > shots,
                  $"Con el jugador lejos guarda la daga y vuelve a disparar (de {before} al arco en {rangedAt:F2} s)");
            yield return ClearEnemies();

            // Death in the middle of the switch: it dies and the dagger does not stay half drawn
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 9f)), 180f);
            a = SpawnEnemy(EnemySetup.ArcherPrefab, Pad(0f, 0f), 0f, _padZone);
            yield return 1.5f;
            _movement.Teleport(Body(Pad(0f, 2f)), Quaternion.Euler(0f, 180f, 0f));
            for (float t = 0f; t < 3f && a.Mode != Enemy.ArcherMode.SwitchingToMelee; t += 0.02f) yield return 0.02f;
            bool switching = a.Mode == Enemy.ArcherMode.SwitchingToMelee && !a.Dagger.activeSelf;
            a.Health.TakeDamage(9999, _movement.transform.position);
            yield return 0.5f;
            Check(switching && a.StateMachine.CurrentState == a.DeadState && a.Mode == Enemy.ArcherMode.RangedCombat && !a.Dagger.activeSelf,
                  $"Morir mientras saca la daga interrumpe el cambio ({a.StateMachine.CurrentState?.Name}, modo {a.Mode})");
            yield return ClearEnemies();

            // The heavy archer (P43, Night Hunter): the same cycle, with its own damage
            yield return FreshPlayer();
            yield return Teleport(Body(Pad(0f, 10f)), 180f);
            Enemy h = SpawnEnemy(EnemySetup.HeavyArcherPrefab, Pad(0f, 0f), 0f, _padZone);
            for (float t = 0f; t < 6f && h.Shots == 0; t += 0.1f) yield return 0.1f;
            bool bowFirst = h.Shots > 0 && h.Mode == Enemy.ArcherMode.RangedCombat && h.Dagger != null && !h.Dagger.activeSelf;
            yield return FreshPlayer();
            _movement.Teleport(Body(Pad(0f, 2f)), Quaternion.Euler(0f, 180f, 0f));
            for (float t = 0f; t < 4f && !(h.Mode == Enemy.ArcherMode.MeleeCombat && h.StateMachine.CurrentState != h.SwitchWeaponState); t += 0.02f) yield return 0.02f;
            bool drawn = h.Mode == Enemy.ArcherMode.MeleeCombat && h.Dagger.activeSelf;
            shots = h.Shots;
            log = new EnemyLog(h, _playerHealth);
            for (float t = 0f; t < 5f; t += 0.02f)
            {
                log.Sample();
                yield return 0.02f;
            }
            log.Dispose();
            int cut = h.Data.attacks.First(x => x.name.StartsWith("Tajo corto")).damage;
            Check(bowFirst && drawn && h.Shots == shots && log.Attacks > 0 && log.AttackNames.All(n => n.StartsWith("Tajo corto")) &&
                  log.Damage.Count > 0 && log.Damage.All(d => d == cut),
                  $"Arquero pesado: dispara de lejos, a 2 m saca la daga y corta ({string.Join(", ", log.Damage)} de daño, {h.Shots - shots} flechas con la daga)");
            yield return FreshPlayer();
            Vector3 far = h.transform.position + (h.transform.position - _movement.transform.position).normalized * -FarFromArcher(h);
            _movement.Teleport(Body(new Vector3(far.x, Floor, far.z)), Quaternion.Euler(0f, 180f, 0f));
            shots = h.Shots;
            for (float t = 0f; t < 6f && h.Shots == shots; t += 0.1f) yield return 0.1f;
            Check(h.Mode == Enemy.ArcherMode.RangedCombat && !h.Dagger.activeSelf && h.Shots > shots,
                  $"Arquero pesado: con el jugador lejos guarda la daga y vuelve al arco (modo {h.Mode})");
            yield return ClearEnemies();
            yield return FreshPlayer();
        }

        // ─── The models ───────────────────────────────────────────────────────────────

        /// <summary>The model each enemy wears (P43), by its EnemyData asset: null is the samurai.</summary>
        private static CharacterModelSetup.RiggedModel ModelOfEnemy(Enemy e) => e.Data.name switch
        {
            "Ligero" => CharacterModelSetup.Ninja,
            "Arquero" => CharacterModelSetup.CultMemberBody,
            "ArqueroPesado" => CharacterModelSetup.NightHunter,
            _ => null,
        };

        private static Avatar AvatarOf(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();

        private static IEnumerator Models()
        {
            Avatar samurai = AvatarOf(CharacterModelSetup.SamuraiPath);
            Enemy[] placed = Object.FindObjectsByType<Enemy>();
            int ok = 0;
            var problems = new List<string>();
            var kinds = new HashSet<string>();
            foreach (Enemy e in placed)
            {
                Animator anim = e.Anim.Animator;
                bool bow = e.Data.weapon == EnemyWeaponKind.Bow;
                Transform hand = anim.GetBoneTransform(bow ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                CharacterModelSetup.RiggedModel rigged = ModelOfEnemy(e);
                kinds.Add(e.Data.name);
                string clan = e.Data.kind == EnemyKind.Boss && e.Data.bossStyle == BossStyle.ClanLeader ? null : e.Data.kind == EnemyKind.Heavy ? "Pesado" : "Comandante";
                bool model = anim.avatar == (rigged != null ? AvatarOf(rigged.Path) : samurai);
                bool weapon = e.HeldWeapon != null && e.HeldWeapon.activeInHierarchy && e.HeldWeapon.transform.IsChildOf(hand) &&
                              e.HeldWeapon.GetComponentsInChildren<Collider>().Length == 0;
                // Every part of the body drawn, with its own textured material (nothing hidden, nothing pink)
                // (the attack warning's outline copies, P46, are not the body: off and with the outline's material)
                var warning = e.GetComponent<AttackWarning>();
                var outlines = new HashSet<Renderer>(warning != null ? warning.Outlines : new List<SkinnedMeshRenderer>());
                SkinnedMeshRenderer[] skins = anim.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => !outlines.Contains(r)).ToArray();
                bool whole = rigged == null || (skins.Length > 0 && skins.All(r => r.gameObject.activeInHierarchy && r.enabled && r.sharedMesh != null));
                bool materials = anim.GetComponentsInChildren<Renderer>().Where(r => !outlines.Contains(r)).All(r => r.sharedMaterials.All(m =>
                {
                    if (m == null || m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline")) return false;
                    string path = AssetDatabase.GetAssetPath(m);
                    // The body (its skinned mesh) wears the model's own materials; its weapons and quiver, theirs
                    if (rigged != null)
                        return !(r is SkinnedMeshRenderer) || (m == CharacterModelSetup.RiggedMaterial(rigged, m.name) && m.GetTexture("_BaseMap") != null);
                    if (!path.StartsWith("Assets/ThirdParty/Sketchfab/Samurai_Xiaoyuyao/Materials")) return true; // the weapons' own
                    Material wanted = CharacterModelSetup.SamuraiMaterial(m.name, clan);
                    return wanted == null || wanted == m;
                }));
                bool body = e.GetComponent<CapsuleCollider>() != null && e.gameObject.layer == LayerMask.NameToLayer("Enemy");
                bool dagger = !bow || (e.Dagger != null && !e.Dagger.activeSelf && e.Dagger.transform.IsChildOf(anim.GetBoneTransform(HumanBodyBones.RightHand)));
                if (model && weapon && whole && materials && body && dagger) ok++;
                else problems.Add($"{e.name}: modelo {model}, arma {weapon}, cuerpo entero {whole}, materiales {materials}, cápsula {body}, daga {dagger}");
            }
            Check(placed.Length >= 7 && ok == placed.Length && kinds.SetEquals(new[] { "Ligero", "Pesado", "Arquero", "ArqueroPesado", "LiderClan", "Comandante" }),
                  $"Los {placed.Length} enemigos de S13 y S14 llevan su modelo (ligero: Ninja Raw Scan; arqueros: Cult Member y Night Hunter; pesado y jefes: el samurái " +
                  $"con su clan) entero y con sus materiales, su arma en la mano (sin collider) y su cápsula de golpe ({string.Join(", ", kinds.OrderBy(k => k))}) {string.Join("; ", problems)}");

            // The player wears the Samurai Character on Ch45's skeleton (P43)
            SkinnedMeshRenderer[] playerSkins = _movement.transform.Find("Model").GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Mesh samuraiCharacter = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelSetup.SamuraiCharacterPath).GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
            Check(playerSkins.Length == 1 && playerSkins[0].sharedMesh == samuraiCharacter && playerSkins[0].enabled && playerSkins[0].gameObject.activeInHierarchy &&
                  playerSkins[0].sharedMaterials.All(m => m != null && m.GetTexture("_BaseMap") != null) && _movement.GetComponentInChildren<Animator>().avatar == AvatarOf(CharacterModelSetup.Ch45Path),
                  $"El jugador viste el Samurai Character ({(playerSkins.Length > 0 && playerSkins[0].sharedMesh != null ? playerSkins[0].sharedMesh.name : "sin malla")}) y conserva el Avatar de Ch45");

            // A sheet of the archetypes in the real scene: front and side
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            if (_padZone == null) yield break;
            yield return Teleport(Corridor(-30f));
            string[] prefabs = { EnemySetup.LightPrefab, EnemySetup.HeavyPrefab, EnemySetup.ArcherPrefab, EnemySetup.HeavyArcherPrefab, EnemySetup.LeaderPrefab, EnemySetup.CommanderPrefab };
            var sheet = new PoseSheetRenderer(260, 340, 1.25f, studio: false);
            sheet.SetDepthRange(8f - 2f, 8f + 2f);
            sheet.Begin(prefabs.Length, 2);
            for (int i = 0; i < prefabs.Length; i++)
            {
                Enemy e = SpawnEnemy(prefabs[i], Pad(-15f + 6f * i, 10f), 0f, _padZone);
                yield return 0.8f;
                Vector3 focus = e.transform.position + Vector3.up * 1.0f;
                sheet.Capture(0, i, focus, e.transform.forward, Floor);
                sheet.Capture(1, i, focus, e.transform.right, Floor);
                e.gameObject.SetActive(false);
            }
            string path = $"{WeaponSheetFolder}/enemigos.png";
            Directory.CreateDirectory(WeaponSheetFolder);
            sheet.Save(path);
            sheet.Dispose();
            File.WriteAllText(Path.ChangeExtension(path, ".txt"), "Columnas: ligero (Ninja Raw Scan) · pesado (samurái) · arquero ligero (Cult Member) · arquero pesado (Night Hunter) · líder del clan · Comandante. Fila 1: de frente; fila 2: de lado.\n");
            Debug.Log($"{Tag} INFO  Hoja de los enemigos en la escena: {path}");
            yield return ClearEnemies();
        }
    }
}
