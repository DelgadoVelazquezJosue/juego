using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Level 3 of the GDD, "La capital" (decision P52), run on Viaje from the level's start: the level begins at N3_Inicio
    /// with its title on screen; the street is walked past its encounters to the checkpoint N3_CP1; the encounters stand on
    /// the NavMesh; the courtyard's north door stays shut while its three guards stand and opens when they fall; the
    /// courtyard's render cost stays under 16 ms; the ledge climbs onto the gatehouse roof and the drop leads to N3_CP4 and
    /// the postern. (P61, 2026-11-29) In the field of white flowers the postern shuts behind the player, the Commander gives
    /// up at a fifth of his health, kneels and takes his own life (no blow reaches him meanwhile); the postern opens, his
    /// line shows, the night stays, and the family appears with the last exit beside them. Walking to them plays the
    /// farewell line, and the credits end in the menu with no saved game. It leaves the journey, so it runs last (or
    /// alone). Review images in Logs/Capital.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        /// <summary>
        /// P59 (2026-11-27, Axel): in the second encounter the player on the street, 5.5 m (flat) from the heavy archer up on
        /// its roof and with a light warrior beside him, faces the warrior in guard and turns a blow toward it, never toward
        /// the archer he cannot reach; up on the roof beside the archer, the archer is the one engaged.
        /// </summary>
        private static IEnumerator RoofArcherTargeting(List<Enemy> encounters)
        {
            Enemy archer = encounters.Find(e => e.name == "Arquero_2"), warrior = encounters.Find(e => e.name == "Ligero_2A");
            if (!Check(archer != null && warrior != null, "Objetivo: el arquero del tejado y un ligero del segundo encuentro existen")) yield break;
            var hitbox = _movement.GetComponent<Hitbox>();
            Vector3 a = archer.transform.position;
            Vector3 street = new Vector3(a.x + 5.5f, 0f, a.z);
            if (NavMesh.SamplePosition(street, out NavMeshHit onStreet, 1.5f, NavMesh.AllAreas)) street = onStreet.position;
            yield return FreshPlayer();
            yield return Teleport(street + Vector3.up * OriginAboveFeet, 270f);   // facing the archer's house
            _playerHealth.ActivateIFrames(30f);
            if (warrior.Agent != null && warrior.Agent.isOnNavMesh) warrior.Agent.Warp(street + new Vector3(1.8f, 0f, 0.8f));
            for (float t = 0f; t < 2.5f; t += 0.1f) yield return 0.1f;
            Vector3 toArcher = a - _movement.transform.position;
            bool aimed = hitbox.FindTarget(_movement.transform.position, toArcher, 8f, 180f, out Transform chosen, out _);
            Enemy guard = _movement.GuardTarget;
            Check(guard != archer && (!aimed || chosen != archer.transform) && (guard == null || Mathf.Abs(guard.transform.position.y - _movement.FeetY) < 1f),
                  $"Objetivo: desde la calle no se fija en el arquero del tejado ({Flat(toArcher).magnitude:F1} m en planta, {a.y - _movement.FeetY:F1} m arriba; guardia: {guard?.name ?? "ninguna"}, golpe: {(aimed ? chosen.name : "ninguno")})");
            // (any warrior of the encounter on the street will do: another of them may come closer than the one put there)
            bool StreetFoe(Transform t) => t != null && t != archer.transform && Mathf.Abs(t.position.y - _movement.FeetY) < 1f && t.GetComponentInParent<Enemy>() != null;
            Check(StreetFoe(guard != null ? guard.transform : null) || (aimed && StreetFoe(chosen)),
                  $"Objetivo: en la calle se encara a un guerrero que pelea a su lado (guardia: {guard?.name ?? "ninguna"}, golpe: {(aimed ? chosen.name : "ninguno")})");
            // Up on the roof, beside the archer
            Vector3 roof = a + new Vector3(0f, 0f, 1.6f);
            if (NavMesh.SamplePosition(roof, out NavMeshHit onRoof, 1.5f, NavMesh.AllAreas) && onRoof.position.y > a.y - 0.5f) roof = onRoof.position;
            yield return Teleport(roof + Vector3.up * OriginAboveFeet, 180f);
            _playerHealth.ActivateIFrames(30f);
            for (float t = 0f; t < 1.5f; t += 0.1f) yield return 0.1f;
            bool aimedUp = hitbox.FindTarget(_movement.transform.position, a - _movement.transform.position, 8f, 180f, out Transform up, out _);
            Check(aimedUp && up == archer.transform,
                  $"Objetivo: en el tejado el arquero vuelve a ser un objetivo (golpe: {(aimedUp ? up.name : "ninguno")}, guardia: {_movement.GuardTarget?.name ?? "ninguna"}, {_movement.FeetY:F1} m)");
            _playerHealth.Revive();
            yield return FreshPlayer();
        }

        /// <summary>
        /// Every collider the player's body would meet standing anywhere on the courtyard's floor (1 m inside its walls, every
        /// 0.5 m), other than the Commander's and the player's own, in all the loaded scenes: true if there is none.
        /// </summary>
        private static bool CourtyardClear(Vector3 center, Enemy boss, out string found)
        {
            int layer = _movement.gameObject.layer, mask = 0;
            for (int l = 0; l < 32; l++) if (!Physics.GetIgnoreLayerCollision(l, layer)) mask |= 1 << l;
            var seen = new HashSet<string>();
            float inner = CapitalLevelBuilder.ArenaHalf - 1f;
            for (float x = -inner; x <= inner; x += 0.5f)
                for (float z = -inner; z <= inner; z += 0.5f)
                {
                    Vector3 p = new Vector3(center.x + x, GroundY(center), center.z + z);
                    foreach (Collider c in Physics.OverlapCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.6f, 0.28f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (c.transform.IsChildOf(_movement.transform) || (boss != null && c.transform.IsChildOf(boss.transform))) continue;
                        seen.Add($"{c.name} ({c.gameObject.scene.name}, {LayerMask.LayerToName(c.gameObject.layer)}, {c.bounds.center})");
                    }
                }
            found = seen.Count == 0 ? "nada" : string.Join("; ", seen);
            return seen.Count == 0;
        }

        private static IEnumerator Level3Section()
        {
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null && director.Chapters.Length > 2 && director.Chapters[2] != null && director.Chapters[2].name == "Nivel3_Capital",
                       "Nivel 3: el director tiene el nivel de la capital")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var weapons = _movement.GetComponent<WeaponHolder>();
            SaveGame.PathOverride = "Logs/partida_prueba_nivel3.json";
            SaveGame.Delete();

            // The start: N3_Inicio in front of the walls, unarmed, the intro's first line in the dialogue box (the run may still be reading an intro)
            for (float t = 0f; t < 30f && Narrator.Instance != null && Narrator.Instance.Busy; t += 0.1f) yield return 0.1f;
            yield return BeginAt(2);
            Transform capital = GameObject.Find(CapitalLevelBuilder.RootName)?.transform;
            ChapterStart start = ChapterStart.Find(CapitalLevelBuilder.StartId);
            if (!Check(capital != null && start != null && SceneManager.GetSceneByName("Capital").isLoaded,
                       "Nivel 3: la capital está cargada con el inicio N3_Inicio")) yield break;
            var subtitles = Object.FindAnyObjectByType<Subtitles>();
            string shown = null;
            yield return WaitIntro(2, s => shown = s);
            Check(Flat(_movement.transform.position - start.transform.position).magnitude < 0.6f && weapons.CurrentWeapon == null &&
                  shown == StoryDirector.Instance.Chapters[2].Intro[0].Spanish,
                  $"Nivel 3: el jugador aparece en N3_Inicio, desarmado, con la primera línea de la entrada en pantalla ({_movement.transform.position}, \"{shown}\")");

            // Continuar from N3_CP4, before the postern (P61, 2026-11-29): the attempt from there finds the Commander alive in
            // the flowers, his postern open and the family not there yet (before P61 he fell in the courtyard, behind N3_CP3)
            {
                Checkpoint cp3 = Checkpoint.Find(CapitalLevelBuilder.Checkpoint3Id), cp4 = Checkpoint.Find(CapitalLevelBuilder.Checkpoint4Id);
                Transform sealed3 = capital.Find($"{CapitalLevelBuilder.CourtyardName}/Sello_Norte/Puerta_Norte");
                BossArena first = capital.GetComponentInChildren<BossArena>();
                FamilyReunion family = capital.GetComponentInChildren<FamilyReunion>(true);
                if (Check(cp3 != null && cp4 != null && sealed3 != null && first != null && first.Boss != null && family != null,
                          "Nivel 3: N3_CP3, N3_CP4, el sello norte del patio, el Comandante y la familia existen"))
                {
                    director.ReachCheckpoint(cp4);
                    director.RestartChapter();
                    yield return 0.6f;
                    float off = Flat(_movement.transform.position - cp4.transform.position).magnitude;
                    Check(!first.Boss.IsDead && !first.Closed && !family.Shown && off < 1.5f,
                          $"Nivel 3: desde N3_CP4 el Comandante sigue vivo entre las flores, el portillo abierto y la familia sin aparecer (muerto {first.Boss.IsDead}, cerrado {first.Closed}, familia {family.Shown}, a {off:F2} m de N3_CP4)");
                }
                // The level again, fresh: its scene unloaded and loaded
                director.Unload("Capital");
                for (float t = 0f; t < 10f && SceneManager.GetSceneByName("Capital").IsValid(); t += 0.05f) yield return 0.05f;   // until it is gone (unloading, it is still valid)
                yield return BeginAt(2);
                capital = GameObject.Find(CapitalLevelBuilder.RootName)?.transform;
                if (!Check(capital != null && SceneManager.GetSceneByName("Capital").isLoaded, "Nivel 3: la capital se vuelve a cargar")) yield break;
                SaveGame.Delete();
            }

            // The Commander and the encounters: the encounters are checked on the NavMesh, then put aside while walked
            BossArena arena = null;
            foreach (BossArena b in Object.FindObjectsByType<BossArena>())
                if (b.transform.IsChildOf(capital) && b.Boss != null && b.Boss.Data != null && b.Boss.Data.bossStyle == BossStyle.Commander) arena = b;
            Transform field = capital.Find(CapitalLevelBuilder.FieldName);
            if (!Check(arena != null && field != null && arena.transform.IsChildOf(field), "Nivel 3: la arena del Comandante está en el campo de flores")) yield break;
            Enemy commander = arena.Boss;
            var encounters = new List<Enemy>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>())
                if (e != commander && e.transform.IsChildOf(capital)) encounters.Add(e);
            int onMesh = 0;
            foreach (Enemy e in encounters) if (NavMesh.SamplePosition(e.transform.position, out NavMeshHit _, 0.3f, NavMesh.AllAreas)) onMesh++;
            // (2026-11-17: five encounters and 16 enemies, against the village's 12: the difficulty rises; 2026-11-29, P61: a
            // third warrior in the second and a fourth in the third, and the courtyard's three guards, 19 in all)
            Check(encounters.Count == 19 && onMesh == encounters.Count, $"Nivel 3: los encuentros de la calle y los guardias del patio están sobre el NavMesh ({onMesh}/{encounters.Count}, se esperaban 19)");
            yield return RoofArcherTargeting(encounters);
            foreach (Enemy e in encounters) e.gameObject.SetActive(false);

            // P54: each encounter's way on stays shut while its guards live; then the gates are put aside with them
            yield return Level3Gates(capital);
            OpenGates(true);

            // The night (GDD §22, 2026-11-17): torches light the gate, the street and the courtyard, and the bloom is on here
            int torches = 0;
            foreach (Light l in capital.GetComponentsInChildren<Light>())
                if (l.type == LightType.Point && l.enabled && l.shadows == LightShadows.None && l.transform.parent != null && l.transform.parent.name.StartsWith("Antorcha_")) torches++;
            // The volume stack is updated when the camera renders: in batch nothing renders by itself; in an open editor the
            // Game view does, and a manual Render at another size breaks URP's render pass (2026-11-17)
            if (!Application.isBatchMode) yield return 0.1f;
            else if (Camera.main != null) Camera.main.Render();
            var bloomNow = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.Universal.Bloom>();
            UnityEngine.Rendering.Volume night = capital.GetComponentInChildren<UnityEngine.Rendering.Volume>();
            bool nightBloom = night != null && night.isGlobal && night.sharedProfile != null &&
                              night.sharedProfile.TryGet(out UnityEngine.Rendering.Universal.Bloom own) && own.active && own.intensity.value > 0f;
            Check(torches == CapitalLevelBuilder.TorchCount && nightBloom && bloomNow != null && bloomNow.IsActive(),
                  $"Nivel 3: de noche, antorchas en la puerta, la calle y el patio ({torches} luces sin sombras, se esperaban {CapitalLevelBuilder.TorchCount}) y el bloom encendido ({(bloomNow != null && bloomNow.IsActive() ? "sí" : "no")})");

            // The rain (2026-11-17, GDD §22): its drops fall over the camera wherever it goes, and its sound plays
            Transform rain = capital.Find("Lluvia");
            ParticleSystem drops = rain != null ? rain.GetComponent<ParticleSystem>() : null;
            AudioSource rainSound = rain != null ? rain.GetComponent<AudioSource>() : null;
            yield return 0.3f;
            Vector3 overCamera = Camera.main != null && rain != null ? rain.position - Camera.main.transform.position : Vector3.zero;
            Check(drops != null && drops.isPlaying && drops.particleCount > 200 && rain.GetComponent<RainFollow>() != null && overCamera.y > 10f && Flat(overCamera).magnitude < 8f &&
                  rainSound != null && rainSound.isPlaying && rainSound.clip != null && rainSound.clip.name == "Lluvia",
                  $"Nivel 3: llueve sobre la cámara ({(drops != null ? drops.particleCount : 0)} gotas, a {overCamera} de ella) y suena la lluvia ({rainSound?.clip?.name}, {rainSound != null && rainSound.isPlaying})");

            // Nothing but the parkour goes on (2026-11-17): the barricade, the cart (the beam before it is gone since P61), the town's walls and the escape's
            // pocket stop a player who runs, sprints or jumps at them
            // (2026-11-20, Axel: running at a vault obstacle vaults it by itself) a vault obstacle is passed only by its vault:
            // with vaultOk, crossing it in the VaultState is the parkour, going past it any other way is not
            IEnumerator Blocked(string what, Vector3 from, float yaw, float limit, bool sprint, bool jump, bool vaultOk = false)
            {
                yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), yaw);
                yield return 0.2f;
                Visited.Clear();
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Key[] run = sprint ? new[] { Key.LeftShift, Key.W } : new[] { Key.W };
                Keys(run);
                if (jump)
                {
                    for (float t = 0f; t < 2f && Vector3.Dot(_movement.transform.position - from, dir) < limit - 1.6f; t += 0.02f) yield return 0.02f;
                    yield return Tap(Key.Space, run);
                    Keys(run);
                }
                yield return 3f;
                Keys();
                yield return 0.3f;
                float reached = Vector3.Dot(Flat(_movement.transform.position - from), dir);
                if (Current == _movement.LedgeGrabState)
                {
                    // A jump at the ledge hangs from it (the way up). A restart while hanging gives the body back (until
                    // 2026-11-17 it stayed falling in place, driven by the hang's root motion)
                    _movement.Respawn();
                    yield return 0.3f;
                    Vector3 before = _movement.transform.position;
                    Keys(Key.W);
                    yield return 0.8f;
                    Keys();
                    Check(!_movement.IsRootMotionDriven && Flat(_movement.transform.position - before).magnitude > 1f && _movement.IsGrounded,
                          $"Nivel 3: reaparecer colgado de la cornisa devuelve el cuerpo al jugador ({Current?.GetType().Name}, se movió {Flat(_movement.transform.position - before).magnitude:F2} m)");
                }
                bool vaulted = vaultOk && Visited.Contains(_movement.VaultState);
                Check(((reached > 1f && reached < limit) || vaulted) && !LevelExit.Running,
                      $"Nivel 3: {what} {(jump ? "saltando" : sprint ? "corriendo" : "caminando")} no se pasa{(vaultOk ? " sin su vault" : "")} (desde {from}: {reached:F2} m, límite {limit:F1}; {(vaulted ? "con vault" : "sin vault")}; {Current?.GetType().Name})");
                for (float t = 0f; t < 10f && LevelExit.Running; t += 0.1f) yield return 0.1f;
            }
            float X(float dx) => CapitalLevelBuilder.OriginX + dx;
            foreach (bool jump in new[] { false, true })
            {
                foreach (float dx in new[] { -5f, 0f, 5f })
                    yield return Blocked("la barricada", new Vector3(X(dx), 0f, 53f), 0f, CapitalLevelBuilder.BarricadeZ0 - 53f, true, jump);
                yield return Blocked("el callejón bajo el salto", new Vector3(X(-11f), 0f, 57f), 0f, 60f - 57f, true, jump);
                foreach (float dx in new[] { -6.5f, 0f, 6.5f })
                    yield return Blocked("el carro volcado", new Vector3(X(dx), 0f, 82f), 0f, CapitalLevelBuilder.CartZ - 82f, !jump, jump, vaultOk: true);   // the jump without sprint
                foreach (float dx in new[] { -11f, 11f })
                    yield return Blocked("el muro del patio", new Vector3(X(dx), 0f, 108f), 0f, CapitalLevelBuilder.PatioWallZ0 - 108f, true, jump);
                yield return Blocked("la cerca de la salida", new Vector3(X(28f), 0f, 147f), 180f, 147f - CapitalLevelBuilder.FenceZ1, true, jump);
                yield return Blocked("la repisa sin agarrarse", new Vector3(X(8.65f), 0f, 125f), 90f, CapitalLevelBuilder.EscapeLedgeFace - X(8.65f), true, jump);
            }

            // The street's parkour, stretch by stretch with the keys, and the checkpoints in order
            IEnumerator Play(Transform route, string name, int expected, bool prompts)
            {
                var failed = new List<string>();
                int stretches = 0;
                StretchPrompts = prompts;
                for (int i = 0; route != null && i < route.childCount - 1; i++)
                {
                    string action = route.GetChild(i).name.Substring(route.GetChild(i).name.LastIndexOf('_') + 1);
                    stretches++;
                    yield return Stretch(route.GetChild(i).position, route.GetChild(i + 1).position, action, failed);
                }
                StretchPrompts = true;
                Check(stretches == expected && failed.Count == 0, $"Nivel 3: {name} se recorre con teclas tramo a tramo ({stretches - failed.Count}/{stretches}) {string.Join("; ", failed)}");
            }
            yield return FreshPlayer();
            Checkpoint.ResetReached();   // the blocked tries above crossed N3_CP2
            var reached = new List<string>();
            System.Action note = () => { if (reached.Count == 0 || reached[reached.Count - 1] != director.LastCheckpoint) reached.Add(director.LastCheckpoint); };
            director.CheckpointReached += note;
            yield return Play(capital.Find(CapitalLevelBuilder.RouteName), "la calle", CapitalLevelBuilder.RoutePoints.Length - 1, true);
            director.CheckpointReached -= note;
            Check(string.Join(",", reached) == $"{CapitalLevelBuilder.Checkpoint1Id},{CapitalLevelBuilder.Checkpoint2Id}",
                  $"Nivel 3: los checkpoints de la calle se activan en orden, N3_CP1 en el tejado y N3_CP2 ({string.Join(", ", reached)})");

            // The secret (GDD §10): a sprinting jump from the climbed roof to the next one south, and the yari on it
            yield return FreshPlayer();
            yield return Play(capital.Find(CapitalLevelBuilder.SecretRouteName), "el salto al tejado secreto", CapitalLevelBuilder.SecretPoints.Length - 1, false);
            yield return Tap(Key.E);
            for (float t = 0f; t < 3f && weapons.CurrentWeapon == null; t += 0.1f) yield return 0.1f;
            var yari = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.YariData);
            Check(weapons.CurrentWeapon != null && weapons.CurrentWeapon == yari,
                  $"Nivel 3: en el tejado secreto se recoge la yari con E ({(weapons.CurrentWeapon != null ? weapons.CurrentWeapon.name : "nada")})");
            {
                // With the yari the way on is the same jump (a jump that fell short with a weapon would leave the secret's
                // player going round the barricade for ever)
                var failed = new List<string>();
                StretchPrompts = false;
                yield return Stretch(CapitalLevelBuilder.RoutePoints[3].point, CapitalLevelBuilder.RoutePoints[4].point, "Salto", failed);
                StretchPrompts = true;
                Check(failed.Count == 0, $"Nivel 3: con la yari se salta igual al tejado del arquero {string.Join("; ", failed)}");
            }
            yield return FreshPlayer();

            // The courtyard (P61): its three guards hold the north door, the only way to the escape, and it opens for good once
            // they fall. They were put aside with the encounters (alive): its gate is watched again while they are struck down
            Vector3 courtyard = CapitalLevelBuilder.CourtyardCenter;
            Transform court = capital.Find(CapitalLevelBuilder.CourtyardName);
            EncounterGate courtGate = court != null ? court.GetComponentInChildren<EncounterGate>() : null;
            GameObject north = court != null ? court.Find("Sello_Norte/Puerta_Norte")?.gameObject : null;
            if (!Check(courtGate != null && north != null && courtGate.Enemies.Count == 3,
                       $"Nivel 3: el patio tiene su puerta norte y la guardan tres guardias ({(courtGate != null ? courtGate.Enemies.Count : 0)})")) yield break;
            yield return FreshPlayer();
            courtGate.enabled = true;
            yield return 0.1f;
            var nightState = AssetDatabase.LoadAssetAtPath<EnvironmentState>("Assets/Data/Campaign/Capital_Noche.asset");
            Check(north.activeInHierarchy && EnvironmentDirector.Instance != null && EnvironmentDirector.Instance.Current == nightState,
                  $"Nivel 3: de noche la puerta norte del patio está cerrada mientras viven sus guardias ({EnvironmentDirector.Instance?.Current?.name})");
            foreach (Enemy guard in courtGate.Enemies) if (guard != null) guard.Health.InstantKill();
            for (float t = 0f; t < 1f && north.activeInHierarchy; t += 0.05f) yield return 0.05f;
            Check(courtGate.Cleared && !north.activeInHierarchy, "Nivel 3: al caer los guardias del patio se abre su puerta norte, el camino a la huida");
            // P58 (2026-11-27): with every scene of the journey loaded, nothing stands on the courtyard's floor (Axel saw an
            // invisible wall in the middle of a fight there)
            Check(CourtyardClear(courtyard, null, out string inCourt), $"Nivel 3: nada invisible ocupa el patio ({inCourt})");

            // The render cost over the courtyard, the encounters apart
            Camera cam = Camera.main;
            Vector3 view = new Vector3(courtyard.x, 0f, courtyard.z - 16f);
            yield return Teleport(new Vector3(view.x, GroundY(view) + OriginAboveFeet, view.z), 0f);
            yield return 0.5f;
            FrameCost frame = ViewCost(cam); // the integrated GPU's speed of the moment taken out
            Check(frame.Under(16f), $"Nivel 3: el render sobre el patio cuesta {frame}, menos de 16 ms");
            ReviewShots("Capital", new (string, Vector3, Vector3)[]
            {
                ("1_inicio", new Vector3(CapitalLevelBuilder.StartPosition.x, 2.2f, -8f), new Vector3(CapitalLevelBuilder.StartPosition.x, 1.2f, 30f)),
                ("2_calle", new Vector3(CapitalLevelBuilder.StartPosition.x + 6f, 3f, 60f), new Vector3(CapitalLevelBuilder.StartPosition.x, 1.5f, 96f)),
                ("3_patio", new Vector3(CapitalLevelBuilder.StartPosition.x, 6f, 104f), new Vector3(CapitalLevelBuilder.StartPosition.x, 1.5f, 128f)),
                ("4_huida", new Vector3(CapitalLevelBuilder.StartPosition.x + 18f, 7f, 147f), new Vector3(CapitalLevelBuilder.StartPosition.x + 28f, 2f, 129f)),
                ("5_escalada", new Vector3(CapitalLevelBuilder.StartPosition.x + 4f, 3.5f, 42f), new Vector3(CapitalLevelBuilder.StartPosition.x - 8f, 3f, 54f)),
                ("6_carro", new Vector3(CapitalLevelBuilder.StartPosition.x + 3f, 2.5f, 68f), new Vector3(CapitalLevelBuilder.StartPosition.x, 1f, 86f)),
                ("7_campo", new Vector3(CapitalLevelBuilder.FieldX0 + 4f, 3f, 129f), CapitalLevelBuilder.FieldCenter + Vector3.up * 1.5f),
            });

            // The escape: from the north gate over the ledge, the gatehouse's roof and the jump to the store's, with the keys;
            // a fall into the gap climbs back by its ledge; then on east, the drop to N3_CP4 and the postern
            yield return FreshPlayer();
            reached.Clear();
            Checkpoint.ResetReached();
            director.CheckpointReached += note;
            yield return Play(capital.Find(CapitalLevelBuilder.EscapeRouteName), "la huida", CapitalLevelBuilder.EscapePoints.Length - 1, true);
            director.CheckpointReached -= note;
            Check(reached.Contains(CapitalLevelBuilder.Checkpoint3Id), $"Nivel 3: tras el patio se activa N3_CP3 ({string.Join(", ", reached)})");
            Vector3 stand = _movement.transform.position;
            {
                var failed = new List<string>();
                float z = CapitalLevelBuilder.ReturnLedgeZ;
                yield return Stretch(new Vector3(CapitalLevelBuilder.RoofX1 + 1.2f, 0f, z), new Vector3(CapitalLevelBuilder.RoofX1 - 3f, CapitalLevelBuilder.RoofHeight, z), "Cornisa", failed);
                Check(failed.Count == 0, $"Nivel 3: quien cae entre los tejados vuelve a subir por su repisa {string.Join("; ", failed)}");
            }
            // P61 (2026-11-29): the drop, N3_CP4 before the postern, and the field of white flowers; a dozen metres in, the
            // postern shuts behind the player and the Commander comes
            var remorse = arena.GetComponent<CommanderRemorse>();
            FamilyReunion reunion = field.GetComponentInChildren<FamilyReunion>(true);
            if (!Check(remorse != null && reunion != null, "Nivel 3: el Comandante tiene su arrepentimiento y la familia su reencuentro")) yield break;
            yield return Teleport(new Vector3(stand.x, CapitalLevelBuilder.RoofHeight + OriginAboveFeet, stand.z), 90f);
            yield return 0.3f;
            _playerHealth.ActivateIFrames(90f);
            Keys(Key.LeftShift, Key.W);
            for (float t = 0f; t < 10f && director.LastCheckpoint != CapitalLevelBuilder.Checkpoint4Id; t += 0.1f) yield return 0.1f;
            Check(director.LastCheckpoint == CapitalLevelBuilder.Checkpoint4Id, $"Nivel 3: tras la caída del almacén se activa N3_CP4, ante el portillo ({director.LastCheckpoint})");
            for (float t = 0f; t < 15f && !arena.Closed; t += 0.1f) yield return 0.1f;
            Keys();
            Check(arena.Closed && !commander.IsDead, $"Nivel 3: al adentrarse en el campo de flores el portillo se cierra detrás del jugador (x {_movement.transform.position.x:F1})");
            Check(subtitles != null && subtitles.Shown.Contains("flores"), $"Nivel 3: al cruzar el portillo, la línea nombra al Comandante entre las flores (\"{subtitles?.Shown}\")");
            float engaged = -1f;
            for (float t = 0f; t < 3f && engaged < 0f; t += 0.05f) { if (commander.IsEngaged) engaged = t; yield return 0.05f; }
            Check(engaged >= 0f, $"Nivel 3: el Comandante va por el jugador ({engaged:F2} s)");

            // Brought down to a fifth of his health he gives up: he kneels, says his remorse, no blow reaches him, and he
            // takes his own life. (The narrator queues its lines: the fight lasts while the postern's line is read, as a
            // player's would, or his remorse would wait behind it until after his death)
            for (float t = 0f; t < 15f && Narrator.Instance != null && Narrator.Instance.Busy; t += 0.1f) yield return 0.1f;
            for (float t = 0f; t < 4f && !remorse.Started; t += 0.2f)
            {
                commander.Health.TakeDamage(commander.Health.MaxHealth, _movement.transform.position);
                yield return 0.2f;
            }
            yield return 0.3f;
            int kneeling = commander.Health.CurrentHealth;
            commander.Health.TakeDamage(commander.Health.MaxHealth, _movement.transform.position);
            Check(remorse.Started && !commander.IsDead && kneeling > 0 && commander.Health.CurrentHealth == kneeling,
                  $"Nivel 3: al quinto de su vida el Comandante deja de pelear y ningún golpe lo alcanza (vida {kneeling} → {commander.Health.CurrentHealth} de {commander.Health.MaxHealth})");
            for (float t = 0f; t < 3f && !(subtitles != null && subtitles.Shown.Contains("arrodilla")); t += 0.1f) yield return 0.1f;
            Check(subtitles != null && subtitles.Shown.Contains("arrodilla"), $"Nivel 3: arrodillado, dice su arrepentimiento (\"{subtitles?.Shown}\")");
            for (float t = 0f; t < 10f && !commander.IsDead; t += 0.1f) yield return 0.1f;
            Check(commander.IsDead && remorse.Done && arena.Cleared && !arena.Closed, "Nivel 3: el Comandante se quita la vida y el portillo vuelve a abrirse");
            bool told = false;
            for (float t = 0f; t < 10f && !told; t += 0.1f) { told = subtitles != null && subtitles.Shown.Contains("quitó la vida"); yield return 0.1f; }
            Check(told, $"Nivel 3: tras el Comandante, se muestra su línea (\"{subtitles?.Shown}\")");
            Check(EnvironmentDirector.Instance != null && EnvironmentDirector.Instance.Current == nightState,
                  $"Nivel 3: tras el Comandante sigue la noche, nada arde ({EnvironmentDirector.Instance?.Current?.name})");
            for (float t = 0f; t < 15f && !reunion.Shown; t += 0.1f) yield return 0.1f;
            Check(reunion.Shown && reunion.Exit != null && reunion.Exit.gameObject.activeInHierarchy,
                  "Nivel 3: tras el Comandante se abre la salida en la puerta de la casa de la familia, al fondo del campo");
            director.RestartChapter();
            yield return 0.6f;
            float fromCp4 = Flat(_movement.transform.position - Checkpoint.Find(CapitalLevelBuilder.Checkpoint4Id).transform.position).magnitude;
            Check(commander.IsDead && reunion.Shown && reunion.Exit.gameObject.activeInHierarchy && !arena.Closed && fromCp4 < 1.5f,
                  $"Nivel 3: reiniciar tras el Comandante vuelve a N3_CP4 con él caído y la familia esperando ({fromCp4:F2} m)");

            // To the family: the last exit, its farewell line, the credits
            _playerHealth.ActivateIFrames(60f);
            Vector3 toFamily = CapitalLevelBuilder.FamilyPosition + new Vector3(-12f, 0f, 0f);
            yield return Teleport(new Vector3(toFamily.x, CapitalLevelBuilder.FieldHeight(toFamily.x, toFamily.z) + OriginAboveFeet, toFamily.z), 90f);
            yield return 0.3f;
            Keys(Key.W);
            for (float t = 0f; t < 12f && !LevelExit.Running; t += 0.1f) yield return 0.1f;
            bool farewell = false;
            string trail = "", lastId = "";
            for (float t = 0f; t < 8f; t += 0.1f)
            {
                string id = Narrator.Instance?.Current?.Id ?? "";
                if (id != lastId) { trail += (id == "" ? "-" : id) + " "; lastId = id; }
                if (subtitles != null && subtitles.Shown.Contains("Padre")) farewell = true;
                if (farewell && !LevelExit.Running) break;
                yield return 0.1f;
            }
            Keys();
            Check(farewell, $"Nivel 3: la salida final dice el reencuentro con la familia (líneas del narrador: {trail.Trim()}, salida {LevelExit.Running}, créditos {EndCredits.Showing})");
            bool credits = false;
            for (float t = 0f; t < 12f && !credits; t += 0.1f) { credits = EndCredits.Showing; yield return 0.1f; }
            Check(credits && !_playerHealth.IsDead, $"Nivel 3: tras el último nivel, aparecen los créditos con el jugador vivo ({_playerHealth.CurrentHealth})");
            // The whole team (Axel, 2026-11-27), and the credits in Viaje are the ones CampaignSetup writes
            EndCredits rolling = Object.FindAnyObjectByType<EndCredits>();
            string missing = rolling == null ? "sin créditos" : string.Join(", ", System.Array.FindAll(CampaignSetup.Team, n => !rolling.Text.Contains(n)));
            Check(rolling != null && missing == "" && rolling.Text == CampaignSetup.CreditsText,
                  $"Créditos: nombran a todo el equipo ({string.Join(", ", CampaignSetup.Team)}; faltan: {(missing == "" ? "nadie" : missing)}; al día con CampaignSetup {rolling?.Text == CampaignSetup.CreditsText})");

            // The credits end in the menu, with the time running and no saved game
            for (float t = 0f; t < 40f && SceneManager.GetActiveScene().name != SceneFlow.MainMenu; t += 0.2f) yield return 0.2f;
            Check(SceneManager.GetActiveScene().name == SceneFlow.MainMenu && Mathf.Approximately(Time.timeScale, 1f) && !SaveGame.Exists,
                  $"Nivel 3: los créditos terminan en el menú ({SceneManager.GetActiveScene().name}) con el tiempo en marcha ({Time.timeScale}) y sin partida ({SaveGame.Exists})");
            SaveGame.PathOverride = null;
        }
    }
}
