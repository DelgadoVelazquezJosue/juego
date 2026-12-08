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
    /// The opening of level 1, the burning settlement (P53, redone on 2026-11-18), run on Viaje: the level begins at
    /// N1_Inicio on the upper floor of his burning house, whose walls hold him but for the hole the tree tore (only the
    /// slide passes under its lintel); the route is played with the keys, stretch by stretch, turning left and right
    /// (slide, down the trunk, mantle, climb, jump, slide, jump to the left, the drop into the house, three medium vaults
    /// and the window), each ending at its point, and N1_CP0 is reached; whoever falls into the gap climbs back to the
    /// roof, whoever falls into the alley walks back to the yard; the blocked doors hold; the river is crossed hanging
    /// from the fallen bridge (A along it, Space up on the north abutment), letting go over it kills at once, and its
    /// fences hold; the five raiders stand on the NavMesh and the square's notice the player; the road north leads into
    /// the Campos; the render over the square stays under 16 ms; and every surface has its texture. Images in Logs/Asentamiento.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator SettlementSection()
        {
            StoryDirector director = StoryDirector.Instance;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            yield return BeginAt(0);
            Transform settlement = GameObject.Find(AsentamientoLevelBuilder.RootName)?.transform;
            ChapterStart start = ChapterStart.Find(AsentamientoLevelBuilder.StartId);
            if (!Check(settlement != null && start != null && start.transform.IsChildOf(settlement) && SceneManager.GetSceneByName("Asentamiento").isLoaded,
                       "Asentamiento: la escena está cargada con el inicio N1_Inicio")) yield break;
            Check(Flat(_movement.transform.position - start.transform.position).magnitude < 0.6f && Mathf.Abs(_movement.FeetY - AsentamientoLevelBuilder.HomeFloor) < 0.15f,
                  $"Asentamiento: el nivel 1 empieza en el piso alto de la casa en llamas ({_movement.transform.position}, pies a {_movement.FeetY:F2} m)");
            // (2026-11-23, Axel: first look around, then the beam, then WASD) he wakes held under the beam with its first step.
            // It happens once per load of the level: a section run before this one (Checkpoints, EveryObstacle) used it up
            PinnedStart pin = Object.FindAnyObjectByType<PinnedStart>();
            for (float t = 0f; t < 4f && !GamePause.CinematicLock; t += 0.1f) yield return 0.1f;
            var phase = typeof(PinnedStart).GetField("_phase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(pin)?.ToString();
            if (pin != null && phase == "Done" && !GamePause.CinematicLock)
                Debug.Log("[PlayModeTest] INFO  Asentamiento: el despertar bajo la viga ya se usó en esta carga (otra sección corrió antes): no se comprueba");
            else Check(GamePause.CinematicLock && TutorialPrompt.Visible && (TutorialPrompt.Text.StartsWith("Ratón") || TutorialPrompt.Text.StartsWith("E ×")),
                  $"Asentamiento: al despertar está bajo la viga, retenido, con el primer paso en pantalla (bloqueo {GamePause.CinematicLock}, aviso {TutorialPrompt.Text})");

            var raiders = new List<Enemy>(settlement.GetComponentsInChildren<Enemy>(true));
            Transform squareRoot = settlement.Find(AsentamientoLevelBuilder.SquareName);
            List<Enemy> squareRaiders = raiders.FindAll(e => e.transform.IsChildOf(squareRoot));
            foreach (Enemy e in raiders) e.gameObject.SetActive(false);
            _playerHealth.ActivateIFrames(120f);

            // The render over the square, measured first (Axel, 2026-11-12; see ViewCost and PairedCost)
            Camera cam = Camera.main;
            yield return Teleport(new Vector3(0f, OriginAboveFeet, AsentamientoLevelBuilder.Checkpoint0Z + 3f), 0f); // out of N1_CP0's trigger: the route must reach it
            yield return 1.5f;
            RenderCost(cam, 40);
            FrameCost square = ViewCost(cam);
            float raidersMs = PairedCost(cam, v => { foreach (Enemy e in raiders) e.gameObject.SetActive(v); }).delta;
            foreach (Enemy e in raiders) e.gameObject.SetActive(false);
            Debug.Log($"{Tag} INFO  Asentamiento, la plaza: {square}; asaltantes {raidersMs:F2}, humo y polvo {PartCost(cam, settlement.Find("Atmosfera")?.gameObject):F2}, " +
                      $"sombras {ShadowCost(cam):F2}, campos {PartCost(cam, GameObject.Find(CamposLevelBuilder.RootName)):F2}, " +
                      $"bosque {PartCost(cam, GameObject.Find(ForestLevelBuilder.RootName)):F2}, tejados {PartCost(cam, settlement.Find("Tejados")?.gameObject):F2}, " +
                      $"manzanas {PartCost(cam, settlement.Find("Manzanas")?.gameObject):F2}, plaza {PartCost(cam, squareRoot?.gameObject):F2}, " +
                      $"antorchas {PartCost(cam, settlement.Find("Antorchas")?.gameObject):F2}, río {PartCost(cam, settlement.Find("Rio")?.gameObject):F2}, postproceso {PostCost(cam):F2} ms");
            Check(square.Under(16f), $"Asentamiento: el render sobre la plaza cuesta {square}, menos de 16 ms");

            // The burning house holds him: running and jumping at its walls he stays on its upper floor, and walking, crouched
            // or jumping at the hole he does not pass under the lintel without the slide
            float floor = AsentamientoLevelBuilder.HomeFloor, wallX = AsentamientoLevelBuilder.HomeX1 - AsentamientoLevelBuilder.HomeWall;
            var leaks = new List<string>();
            foreach ((Vector3 from, float yaw) in new[]
            {
                (new Vector3(-18f, 0f, -325f), 0f), (new Vector3(-18f, 0f, -325f), 180f), (new Vector3(-18f, 0f, -325f), -90f),
                (new Vector3(-16f, 0f, -329.5f), 90f), (new Vector3(-16f, 0f, -321f), 90f),
            })
            {
                yield return Teleport(new Vector3(from.x, floor + OriginAboveFeet, from.z), yaw);
                yield return SprintAt(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, jump: true, 3f);
                for (float t = 0f; t < 1.5f && !_movement.IsGrounded; t += 0.05f) yield return 0.05f;
                Vector3 p = _movement.transform.position;
                if (Mathf.Abs(_movement.FeetY - floor) > 0.7f || p.x > AsentamientoLevelBuilder.HomeX1 || p.x < AsentamientoLevelBuilder.HomeX0 ||
                    p.z < AsentamientoLevelBuilder.HomeZ0 || p.z > AsentamientoLevelBuilder.HomeZ1)
                    leaks.Add($"desde ({from.x:F0}, {from.z:F0}) a {yaw:F0}°: ({p.x:F1}, {_movement.FeetY:F1}, {p.z:F1})");
            }
            Check(leaks.Count == 0, $"Asentamiento: los muros de la casa en llamas no se saltan ({string.Join("; ", leaks)})");
            foreach ((string how, bool crouch, bool run, bool jump) in new[]
            {
                ("caminando", false, false, false), ("agachado", true, false, false), ("corriendo", false, true, false), ("saltando", false, true, true),
            })
                foreach (float dz in new[] { -1f, 0f, 1f })
                {
                    yield return Teleport(new Vector3(wallX - 4f, floor + OriginAboveFeet, AsentamientoLevelBuilder.BreachZ + dz), 90f);
                    yield return 0.2f;
                    if (crouch) { yield return Tap(Key.C); yield return 0.3f; }
                    Key[] keys = run ? new[] { Key.LeftShift, Key.W } : new[] { Key.W };
                    Keys(keys);
                    if (jump)
                    {
                        for (float t = 0f; t < 2f && _movement.transform.position.x < wallX - 1.3f; t += 0.02f) yield return 0.02f;
                        yield return Tap(Key.Space, Key.LeftShift, Key.W);
                        Keys(keys);
                    }
                    yield return 2.5f;
                    Keys();
                    yield return 0.3f;
                    float reached = _movement.transform.position.x;
                    Check(reached < wallX && reached > wallX - 2.5f,
                          $"Asentamiento: {how} no se pasa el dintel en llamas sin el slide (z {AsentamientoLevelBuilder.BreachZ + dz:F1}: llega a x {reached:F2}, el muro en {wallX:F1}; {Current?.GetType().Name})");
                    if (Current == _movement.CrouchState) { yield return Tap(Key.C); yield return 0.3f; }
                }

            // The route, stretch by stretch, with the keys (P54: the guards are set aside alive, so their gates are put aside too)
            OpenGates(true);
            string beforeRoute = director.LastCheckpoint;
            Transform route = settlement.Find(AsentamientoLevelBuilder.RouteName);
            var failed = new List<string>();
            int stretches = 0;
            // (2026-11-21) The hall's vaults follow one another 2 m apart: a vault into another straight ahead is walked on into
            // it, as the player does (the window, 1.05 m, has no clip from a standstill: the catalog's slow vaults stop short of it)
            bool carried = false;
            for (int i = 0; route != null && i < route.childCount - 1; i++)
            {
                string action = route.GetChild(i).name.Substring(route.GetChild(i).name.LastIndexOf('_') + 1);
                stretches++;
                bool onward = false;
                if (i + 2 < route.childCount)
                {
                    string next = route.GetChild(i + 1).name.Substring(route.GetChild(i + 1).name.LastIndexOf('_') + 1);
                    Vector3 here = Flat(route.GetChild(i + 1).position - route.GetChild(i).position), there = Flat(route.GetChild(i + 2).position - route.GetChild(i + 1).position);
                    onward = action.StartsWith("Vault") && next.StartsWith("Vault") && Vector3.Angle(here, there) < 20f;
                }
                yield return Stretch(route.GetChild(i).position, route.GetChild(i + 1).position, action, failed, carried, onward);
                carried = onward;
            }
            Keys();
            Check(stretches == AsentamientoLevelBuilder.RoutePoints.Length - 1 && failed.Count == 0,
                  $"Asentamiento: la ruta se recorre con teclas tramo a tramo ({stretches - failed.Count}/{stretches}) {string.Join("; ", failed)}");
            Check(beforeRoute != AsentamientoLevelBuilder.Checkpoint0Id && director.LastCheckpoint == AsentamientoLevelBuilder.Checkpoint0Id,
                  $"Asentamiento: al salir por la ventana a la plaza se activa {AsentamientoLevelBuilder.Checkpoint0Id} (antes {beforeRoute ?? "ninguno"}, después {director.LastCheckpoint})");

            // REINTENTAR with a prompt on screen: the attempt begins again without it
            yield return Teleport(new Vector3(wallX - 2.5f, floor + OriginAboveFeet, AsentamientoLevelBuilder.BreachZ), 90f);
            yield return 0.5f;
            string before = TutorialPrompt.Text;
            yield return BeginAt(0);
            yield return 0.5f;
            Check(before.StartsWith("[AGACHARSE]") && !TutorialPrompt.Visible,
                  $"Asentamiento: REINTENTAR con un aviso en pantalla lo quita (antes: {before}; después: {TutorialPrompt.Text})");
            foreach (Enemy e in raiders) e.gameObject.SetActive(false);
            OpenGates(true);
            _playerHealth.ActivateIFrames(120f);

            // (2026-11-20) Roofs B and C are joined; the gap left is the alley between roofs A and B, heaped with rubble 2.5 m
            // under roof B: whoever walks off roof A lands on it and does not reach roof B without its ledge, which is the way up
            float rubble = AsentamientoLevelBuilder.AlleyRubble, top = AsentamientoLevelBuilder.RoofTop, alleyX = AsentamientoLevelBuilder.CratesX;
            yield return Teleport(new Vector3(alleyX, top + OriginAboveFeet, AsentamientoLevelBuilder.RoofAZ1 - 1.5f), 0f);
            Keys(Key.W);
            for (float t = 0f; t < 3f && _movement.FeetY > rubble + 0.3f; t += 0.02f) yield return 0.02f;
            yield return 2f;   // walking on against roof B's wall (Space would grab its ledge: that is the way up, checked next)
            Keys();
            yield return 0.5f;
            Visited.Clear();
            float fell = _movement.FeetY;
            // (dropping beside roof B's ledge the body may catch it in the air and hang: still below the roof, the climb is next)
            bool caught = Current == _movement.LedgeGrabState && fell < top - 0.5f;
            Check(caught || (Mathf.Abs(fell - rubble) < 0.3f && _movement.transform.position.z < AsentamientoLevelBuilder.RoofBZ0),
                  $"Asentamiento: quien cae al callejón no sube al tejado B sin agarrarse (pies a {fell:F2} m, z {_movement.transform.position.z:F2}; {Current?.GetType().Name})");
            yield return Teleport(new Vector3(alleyX, rubble + OriginAboveFeet, AsentamientoLevelBuilder.RoofBZ0 - 1f), 0f);
            yield return 0.3f;
            Visited.Clear();
            Keys(Key.W);
            for (float t = 0f; t < 2f && _movement.transform.position.z < AsentamientoLevelBuilder.RoofBZ0 - 0.7f; t += 0.02f) yield return 0.02f;
            Keys();
            yield return 0.3f;
            yield return Tap(Key.Space);
            for (float t = 0f; t < 3f && !(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached); t += 0.02f) yield return 0.02f;
            yield return 0.3f;
            yield return Tap(Key.Space);
            for (float t = 0f; t < 6f && !(Visited.Contains(_movement.LedgeClimbState) && _movement.IsGrounded && Current != _movement.LedgeClimbState); t += 0.02f) yield return 0.02f;
            yield return 0.3f;
            Check(Visited.Contains(_movement.LedgeClimbState) && Mathf.Abs(_movement.FeetY - top) < 0.1f && _movement.transform.position.z > AsentamientoLevelBuilder.RoofBZ0,
                  $"Asentamiento: desde el callejón se vuelve al tejado B agarrándose a su cornisa ({_movement.FeetY:F2} m, z {_movement.transform.position.z:F2}; {VisitedNames()})");

            // The blocked house: its burning doors hold (only the vaults go on), and from the first room nobody climbs back
            foreach ((Vector3 from, float yaw) in new[]
            {
                (new Vector3((AsentamientoLevelBuilder.DoorX0 + AsentamientoLevelBuilder.DoorX1) * 0.5f, 0f, -262f), 0f),   // the north door onto the square (the window east of it is the way out)
                (new Vector3(-12f, 0f, -279f), -90f),     // the west door of the first room
                (new Vector3(-8f, 0f, -277.5f), 180f),    // back up to the roof it caved in from
            })
            {
                yield return Teleport(new Vector3(from.x, OriginAboveFeet, from.z), yaw);
                yield return SprintAt(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, jump: true, 3f);
                for (float t = 0f; t < 1.5f && !_movement.IsGrounded; t += 0.05f) yield return 0.05f;
                Vector3 p = _movement.transform.position;
                Check(_movement.FeetY < 0.5f && p.x > AsentamientoLevelBuilder.HouseX0 && p.x < AsentamientoLevelBuilder.HouseX1 &&
                      p.z > AsentamientoLevelBuilder.HouseZ0 && p.z < AsentamientoLevelBuilder.SquareZ0,
                      $"Asentamiento: en la casa bloqueada no se sale por ({from.x:F0}, {from.z:F0}) a {yaw:F0}° (llega a ({p.x:F2}, {_movement.FeetY:F2}, {p.z:F2}))");
            }

            // The river: its fences hold, and the fallen bridge is crossed hanging from it: Space does not climb the south
            // abutment nor its side, A moves along them to the north abutment, Space climbs it
            float riverZ0 = AsentamientoLevelBuilder.RiverZ0, riverZ1 = AsentamientoLevelBuilder.RiverZ1, bridgeX = AsentamientoLevelBuilder.BridgeX;
            // x 19: east of the bridge stairs (x 12 to 16.6), whose hidden ramp foot would lift the feet off the bank
            foreach (float x in new[] { -6f, 0f, 6f, 19f })
            {
                yield return Teleport(new Vector3(x, OriginAboveFeet, riverZ0 - 2f), 0f);
                yield return SprintAt(Vector3.forward, jump: true, 3f);
                for (float t = 0f; t < 1.5f && !_movement.IsGrounded; t += 0.05f) yield return 0.05f;
                Check(!_playerHealth.IsDead && _movement.transform.position.z < riverZ0 && Mathf.Abs(_movement.FeetY) < 0.2f,
                      $"Asentamiento: la valla del río no se salta en x {x:F0} (llega a z {_movement.transform.position.z:F2}, pies a {_movement.FeetY:F2} m, muerto {_playerHealth.IsDead})");
            }
            yield return Teleport(new Vector3(bridgeX - 0.7f, OriginAboveFeet, AsentamientoLevelBuilder.SouthAbutmentZ0 + 1.2f), 90f);
            yield return 0.3f;
            Visited.Clear();
            var hanging = new List<string>();
            EditorApplication.CallbackFunction sampleHang = () =>
            {
                if (_movement != null && TutorialPrompt.Visible && Current == _movement.LedgeGrabState && !hanging.Contains(TutorialPrompt.Text)) hanging.Add(TutorialPrompt.Text);
            };
            EditorApplication.update += sampleHang;
            yield return Tap(Key.Space);
            for (float t = 0f; t < 3f && !(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached); t += 0.02f) yield return 0.02f;
            int refused = _movement.LedgeGrabState.ClimbRefusedCount;
            yield return Tap(Key.Space);
            yield return 0.8f;
            Check(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.ClimbRefusedCount > refused,
                  $"Asentamiento: colgado del estribo sur, ESPACIO no sube ({Current?.GetType().Name}, {VisitedNames()})");
            float hangY = _movement.FeetY;
            Keys(Key.A);
            for (float t = 0f; t < 40f && Current == _movement.LedgeGrabState && Mathf.Min(_handL.position.z, _handR.position.z) < riverZ1 + 1.2f; t += 0.05f) yield return 0.05f;
            Keys();
            yield return 0.4f;
            float crossedZ = _movement.transform.position.z;
            yield return Tap(Key.Space);
            for (float t = 0f; t < 6f && !(Visited.Contains(_movement.LedgeClimbState) && _movement.IsGrounded && Current != _movement.LedgeClimbState); t += 0.02f) yield return 0.02f;
            for (float t = 0f; t < 2f && !(_movement.IsGrounded && Current == _movement.IdleState); t += 0.05f) yield return 0.05f;   // settled on its top
            yield return 0.3f;
            EditorApplication.update -= sampleHang;
            Check(!_playerHealth.IsDead && Visited.Contains(_movement.LedgeClimbState) && Mathf.Abs(_movement.FeetY - AsentamientoLevelBuilder.AbutmentHeight) < 0.12f &&
                  _movement.transform.position.z > riverZ1,
                  $"Asentamiento: el río se cruza colgado del puente caído y se sube al estribo norte (colgado a {hangY:F2} m, avanza a z {crossedZ:F2}, " +
                  $"termina en ({_movement.transform.position.x:F2}, {_movement.FeetY:F2}, {_movement.transform.position.z:F2}), " +
                  $"cornisa {(_movement.CurrentLedge.Top != null ? _movement.CurrentLedge.Top.transform.parent?.name : "ninguna")}, " +
                  $"choques {_movement.GetComponent<CharacterController>().collisionFlags}; {VisitedNames()})");
            Check(hanging.Exists(p => p.StartsWith("[CORNISA] A/D")), $"Asentamiento: colgado del puente aparece el aviso de A/D ({string.Join(" | ", hanging)})");

            // Letting go over the river kills at once (i-frames do not save from it)
            yield return Teleport(new Vector3(bridgeX - 0.7f, OriginAboveFeet, AsentamientoLevelBuilder.SouthAbutmentZ0 + 1.2f), 90f);
            yield return 0.3f;
            yield return Tap(Key.Space);
            for (float t = 0f; t < 3f && !(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached); t += 0.02f) yield return 0.02f;
            Keys(Key.A);
            for (float t = 0f; t < 20f && Current == _movement.LedgeGrabState && _movement.transform.position.z < (riverZ0 + riverZ1) * 0.5f; t += 0.05f) yield return 0.05f;
            Keys(Key.S);
            float died = -1f;
            for (float t = 0f; t < 3f && died < 0f; t += 0.05f) { if (_playerHealth.IsDead) died = t; yield return 0.05f; }
            Keys();
            Check(died >= 0f, $"Asentamiento: quien se suelta sobre el río muere al instante ({(died >= 0f ? $"{died:F2} s" : "sigue vivo")}, pies a {_movement.FeetY:F2} m, z {_movement.transform.position.z:F2})");
            yield return 2.2f;   // the death screen
            yield return BeginAt(0);
            foreach (Enemy e in raiders) e.gameObject.SetActive(false);
            _playerHealth.ActivateIFrames(120f);

            // The raiders: the square's three on the NavMesh, and the square's notice the player coming into it
            foreach (Enemy e in raiders) e.gameObject.SetActive(true);
            int onMesh = 0;
            foreach (Enemy e in raiders) if (NavMesh.SamplePosition(e.transform.position, out NavMeshHit _, 0.3f, NavMesh.AllAreas)) onMesh++;
            Check(raiders.Count == 3 && onMesh == 3 && squareRaiders.Count == 3, $"Asentamiento: los tres asaltantes de la plaza están sobre el NavMesh (el patio sin enemigos, 2026-11-20) ({onMesh}/{raiders.Count}, plaza {squareRaiders.Count})");
            foreach (Enemy e in raiders) if (!squareRaiders.Contains(e)) e.gameObject.SetActive(false);
            yield return Teleport(new Vector3(-8.5f, OriginAboveFeet, AsentamientoLevelBuilder.Checkpoint0Z + 1f), 15f);
            Keys(Key.W);
            float noticed = -1f, stopped = -1f;
            var history = new Dictionary<Enemy, string>();
            foreach (Enemy e in squareRaiders) history[e] = "";
            for (float t = 0f; t < 14f && noticed < 0f && (stopped < 0f || t < stopped + 8f); t += 0.05f)
            {
                foreach (Enemy e in squareRaiders)
                {
                    string st = e.StateMachine.CurrentState?.Name ?? "-";
                    if (!history[e].EndsWith(st)) history[e] += $" {t:F1}:{st}";
                }
                if (squareRaiders.TrueForAll(e => e.IsEngaged)) noticed = t;
                if (stopped < 0f && _movement.transform.position.z > AsentamientoLevelBuilder.PlazaCenter.z - 6f) { Keys(); stopped = t; }
                if (stopped >= 0f && t - stopped > 0.5f && Mathf.Repeat(t - stopped, 1f) < 0.05f)
                {
                    yield return Tap(Key.J);
                    t += 0.08f;
                }
                yield return 0.05f;
            }
            Keys();
            Check(noticed >= 0f, $"Asentamiento: los asaltantes detectan al jugador que entra en la plaza y pelea ({noticed:F2} s; " +
                                 $"{squareRaiders.FindAll(e => e.IsEngaged).Count}/3: " +
                                 string.Join(", ", squareRaiders.ConvertAll(e => $"{e.name} a {Flat(e.transform.position, _movement.transform.position):F1} m:{history[e]}")) + ")");
            foreach (Enemy e in raiders) e.gameObject.SetActive(false);

            // From under the north abutment the bank turns west to the road, and the road leads into the Campos
            yield return Teleport(new Vector3(bridgeX + 1.2f, OriginAboveFeet, AsentamientoLevelBuilder.NorthAbutmentZ1 + 1.5f), -90f);
            Keys(Key.W);
            for (float t = 0f; t < 8f && _movement.transform.position.x > 0.5f; t += 0.05f) yield return 0.05f;
            Keys();
            Check(_movement.transform.position.x <= 0.5f && Mathf.Abs(_movement.FeetY) < 0.2f,
                  $"Asentamiento: bajo el estribo norte la orilla lleva al camino ({_movement.transform.position.x:F2}, pies a {_movement.FeetY:F2} m)");
            yield return Teleport(new Vector3(0f, OriginAboveFeet, _movement.transform.position.z), 0f);
            Keys(Key.LeftShift, Key.W);
            for (float t = 0f; t < 12f && _movement.transform.position.z < CamposLevelBuilder.SouthZ + 6f; t += 0.05f) yield return 0.05f;
            Keys();
            Check(_movement.transform.position.z >= CamposLevelBuilder.SouthZ + 6f, $"Asentamiento: pasado el río el camino lleva a los campos sin muro (z = {_movement.transform.position.z:F1})");
            OpenGates(false);

            // The fire burns (2026-11-20, Axel: "cuando te acerques al fuego te haga daño"): standing in the fire at the blocked
            // door the player loses health, and a step away from it nothing more
            _playerHealth.Revive();   // (no i-frames left)
            FireHazard doorFire = settlement.Find("Casa_Bloqueada/Fuego_Puerta")?.GetComponentInChildren<FireHazard>()
                               ?? System.Array.Find(settlement.GetComponentsInChildren<FireHazard>(), f => f.transform.parent != null && f.transform.parent.name == "Fuego_Puerta");
            Vector3 inFire = doorFire != null ? doorFire.Area.center : new Vector3(-10.5f, 0f, -260.6f);
            // Read before the teleport: it settles for up to a second, and the burns (and the throw back out of the flames,
            // 2026-11-28) already happen while it does
            int full = _playerHealth.CurrentHealth;
            yield return Teleport(new Vector3(inFire.x, OriginAboveFeet, inFire.z - 0.3f), 0f);
            yield return 1.6f;
            int burnt = _playerHealth.CurrentHealth;
            yield return Teleport(new Vector3(-4f, OriginAboveFeet, -266f), 0f);   // the way between the hall's beam and the desk
            yield return 0.6f;
            int away = _playerHealth.CurrentHealth;
            yield return 1.5f;
            Check(burnt < full && !_playerHealth.IsDead && _playerHealth.CurrentHealth == away,
                  $"Asentamiento: el fuego quema a quien se acerca y deja de quemar al alejarse (vida {full} → {burnt} en el fuego, {away} → {_playerHealth.CurrentHealth} fuera)");
            _playerHealth.Revive();
            _playerHealth.ActivateIFrames(120f);

            // Every surface with its texture (the CC0 materials), but the forest around it and the river's water
            var bare = new List<string>();
            Transform cedars = settlement.Find("Barrio/Cedros"), water = settlement.Find("Rio/Agua");
            foreach (MeshRenderer r in settlement.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || (cedars != null && r.transform.IsChildOf(cedars)) || r.transform == water) continue;
                foreach (Material m in r.sharedMaterials)
                    if (m == null || (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null)) bare.Add($"{r.name} ({(m != null ? m.name : "ninguno")})");
            }
            Check(bare.Count == 0, $"Asentamiento: ningún material sin textura ({bare.Count}: {string.Join(", ", bare.GetRange(0, Mathf.Min(6, bare.Count)))})");

            ReviewShots("Asentamiento", new (string, Vector3, Vector3)[]
            {
                ("1_casa", new Vector3(-21f, 5f, -328f), new Vector3(-12f, 4f, -325f)),
                ("2_arbol", new Vector3(-14f, 5.5f, -329f), new Vector3(-1f, 0.5f, -324f)),
                ("3_patio", new Vector3(-6f, 2f, -330f), new Vector3(5f, 2.5f, -314f)),
                ("4_tejados", new Vector3(5f, 6.5f, -309f), new Vector3(2f, 4.5f, -290f)),
                ("5_salto_izquierda", new Vector3(8f, 6.5f, -291f), new Vector3(-8f, 4.5f, -289f)),
                ("6_casa_bloqueada", new Vector3(-6f, 2.2f, -279f), new Vector3(-12f, 0.8f, -275f)),
                ("7_ventana", new Vector3(-4f, 1.8f, -268f), new Vector3(-8.5f, 1.2f, -259f)),
                ("8_plaza", new Vector3(-8.5f, 4f, -256f), new Vector3(0f, 1.2f, -240f)),
                ("8b_porton", new Vector3(-3f, 2.2f, -238f), new Vector3(0f, 2f, -229f)),
                ("9_rio", new Vector3(2f, 3.5f, -229f), new Vector3(9f, 0.5f, -215f)),
                ("9b_puente", new Vector3(1f, -1.5f, -218f), new Vector3(9f, 1.2f, -218f)),
                ("9c_techo_casa", new Vector3(-4f, 1.6f, -268f), new Vector3(-8f, 7f, -263f)),
                ("9d_techo_casa_ardiendo", new Vector3(-20f, 4.8f, -328f), new Vector3(-17f, 8f, -323f)),
                ("9e_tejados_barrio", new Vector3(0f, 8f, -312f), new Vector3(-10f, 6f, -300f)),
            });
            foreach (Enemy e in raiders) if (e != null) e.gameObject.SetActive(true);
            yield return FreshPlayer();
            yield return BeginAt(0);
        }

        /// <summary>
        /// One stretch of the settlement's route, from <paramref name="a"/> to <paramref name="b"/>, played with the keys of
        /// its <paramref name="action"/>; it ends at b (on its height) or it is listed in <paramref name="failed"/>.
        /// </summary>
        /// <summary>Whether Stretch expects each taught stretch's prompt (the settlement's; the mountain has none).</summary>
        private static bool StretchPrompts = true;

        /// <summary>The vault obstacle (any height) lying across the stretch from <paramref name="a"/> to <paramref name="b"/>, nearest its line.</summary>
        private static ParkourObstacle VaultOnStretch(Vector3 a, Vector3 b)
        {
            Vector3 ab = Flat(b - a);
            ParkourObstacle best = null;
            float bestD = 1.5f;
            foreach (ParkourObstacle o in Object.FindObjectsByType<ParkourObstacle>())
            {
                if (o.Type != ParkourObstacleType.LowVault && o.Type != ParkourObstacleType.MediumVault && o.Type != ParkourObstacleType.HighVault) continue;
                Vector3 ao = Flat(o.transform.position - a);
                float along = Vector3.Dot(ao, ab) / ab.sqrMagnitude;
                if (along < 0.05f || along > 0.95f) continue;
                float d = (ao - ab * along).magnitude;
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        /// <param name="fromMotion">The body comes walking from the previous stretch (no teleport to <paramref name="a"/>).</param>
        /// <param name="keepGoing">Walking on into the next stretch at the end (the keys stay held).</param>
        private static IEnumerator Stretch(Vector3 a, Vector3 b, string action, List<string> failed, bool fromMotion = false, bool keepGoing = false)
        {
            string takeoff = "";
            Vector3 dir = Flat(b - a);
            float length = dir.magnitude;
            dir /= length;
            if (!fromMotion)
            {
                yield return Teleport(new Vector3(a.x, GroundY(a) + OriginAboveFeet, a.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                yield return 0.2f;
            }
            Visited.Clear();
            // The prompts (2026-11-16): each taught stretch shows its own (the ledge's changes while hanging), and leaves it behind
            string label = !StretchPrompts ? null : action switch
            {
                // (2026-11-23) the vaults are taught once ("[OBSTÁCULOS] ... lo saltas solo"), not per obstacle; the burning house's
                // breach is left crouched ([AGACHARSE]) and the other bars sliding ([DESLIZARSE])
                "Slide" => "[DESLIZARSE]", "Salto" => "[SALTO]", _ => null,
            };
            var prompts = new List<string>();
            var hangingPrompts = new List<string>();
            var climbingPrompts = new List<string>();
            EditorApplication.CallbackFunction samplePrompts = () =>
            {
                if (_movement == null || !TutorialPrompt.Visible) return;
                if (!prompts.Contains(TutorialPrompt.Text)) prompts.Add(TutorialPrompt.Text);
                if (Current == _movement.LedgeGrabState && !hangingPrompts.Contains(TutorialPrompt.Text)) hangingPrompts.Add(TutorialPrompt.Text);
                if (Current == _movement.LedgeClimbState && !climbingPrompts.Contains(TutorialPrompt.Text)) climbingPrompts.Add(TutorialPrompt.Text);
            };
            EditorApplication.update += samplePrompts;
            PlayerState expected = null;
            ParkourObstacle Nearest(ParkourObstacleType type)
            {
                ParkourObstacle best = null;
                float bestD = float.MaxValue;
                foreach (ParkourObstacle o in Object.FindObjectsByType<ParkourObstacle>())
                {
                    if (o.Type != type) continue;
                    float d = Vector3.Distance(o.transform.position, (a + b) * 0.5f);
                    if (d < bestD) { bestD = d; best = o; }
                }
                return best;
            }
            switch (action)
            {
                case "Vault":
                case "VaultMedio":
                {
                    expected = _movement.VaultState;
                    // (2026-11-21: the town hall's way has vaults of every kind under one action name) the vault crossed
                    // is the one on the stretch; a high one (the chest) is taken at a sprint, as the capital's cart
                    ParkourObstacle o = VaultOnStretch(a, b) ?? Nearest(action == "Vault" ? ParkourObstacleType.LowVault : ParkourObstacleType.MediumVault);
                    Key[] approach = o != null && o.Type == ParkourObstacleType.HighVault ? new[] { Key.LeftShift, Key.W } : new[] { Key.W };
                    // (2026-11-30) carried on from the stretch before at a run, the body may already be vaulting this
                    // stretch's obstacle (the run vaults by itself: the hall's window, 2.2 m past the desk's landing):
                    // that vault is this stretch's
                    if (o != null && Current == _movement.VaultState && _movement.VaultState.Plan.Front != null &&
                        _movement.VaultState.Plan.Front.transform.IsChildOf(o.transform))
                    {
                        Visited.Add(_movement.VaultState);
                        Keys(approach);
                        for (float t = 0f; t < 3f && Current == _movement.VaultState; t += 0.02f) yield return 0.02f;
                        break;
                    }
                    Keys(approach);
                    for (float t = 0f; t < 6f && o != null && LocalZ(o.transform.position, dir) < -2.2f; t += 0.02f) yield return 0.02f;
                    yield return Tap(Key.Space, approach);
                    // (a stretch that starts close to its obstacle, the hall's window after the desk: from a standstill the
                    // first Space can be a jump; as a player would, Space again once on the ground before it)
                    for (int tries = 0; tries < 3 && !Visited.Contains(expected) && !Visited.Contains(_movement.MantleState); tries++)
                    {
                        for (float t = 0f; t < 1.2f && !Visited.Contains(expected) && !Visited.Contains(_movement.MantleState); t += 0.02f) yield return 0.02f;
                        if (Visited.Contains(expected) || Visited.Contains(_movement.MantleState)) break;
                        for (float t = 0f; t < 1.5f && !_movement.IsGrounded; t += 0.02f) yield return 0.02f;
                        yield return Tap(Key.Space, approach);
                    }
                    if (!Visited.Contains(expected) && !Visited.Contains(_movement.MantleState))
                        takeoff = $", vault {o?.name} ({o?.Type}): {_movement.VaultState.LastReason} (alto {_movement.VaultState.LastEvaluation.MeasuredHeight:F2}, fondo {_movement.VaultState.LastEvaluation.MeasuredDepth:F2}, velocidad {_movement.VaultState.LastEvaluation.MeasuredSpeed:F2}), a {(o != null ? -LocalZ(o.transform.position, dir) : 0f):F2} m";
                    break;
                }
                case "VaultAlto":
                {
                    // The capital's cart (2026-11-17): a high vault, only at a sprint
                    expected = _movement.VaultState;
                    ParkourObstacle o = Nearest(ParkourObstacleType.HighVault);
                    Keys(Key.LeftShift, Key.W);
                    for (float t = 0f; t < 6f && o != null && LocalZ(o.transform.position, dir) < -2.2f; t += 0.02f) yield return 0.02f;
                    yield return Tap(Key.Space, Key.LeftShift, Key.W);
                    for (float t = 0f; t < 4f && !Visited.Contains(expected); t += 0.02f) yield return 0.02f;
                    break;
                }
                case "Slide":
                {
                    expected = _movement.SlideState;
                    ParkourObstacle o = Nearest(ParkourObstacleType.SlideBar);
                    Keys(Key.LeftShift, Key.W);
                    for (float t = 0f; t < 4f && o != null && LocalZ(o.transform.position, dir) < -1.0f; t += 0.02f) yield return 0.02f;
                    yield return Tap(Key.C, Key.LeftShift, Key.W);
                    for (float t = 0f; t < 3f && !(Visited.Contains(expected) && Current != _movement.SlideState); t += 0.02f) yield return 0.02f;
                    break;
                }
                case "Cornisa":
                case "Escalada":
                {
                    // The mountain's rock step (2026-11-16) or the capital's climbing wall (2026-11-17): walk up to it,
                    // Space to hang, Space to climb
                    expected = _movement.LedgeClimbState;
                    ParkourObstacle o = Nearest(action == "Cornisa" ? ParkourObstacleType.Ledge : ParkourObstacleType.ClimbWall);
                    Keys(Key.W);
                    for (float t = 0f; t < 6f && o != null && LocalZ(o.transform.position, dir) < -0.8f; t += 0.02f) yield return 0.02f;
                    Keys();
                    yield return 0.3f;
                    yield return Tap(Key.Space);
                    for (float t = 0f; t < 3f && !(Current == _movement.LedgeGrabState && _movement.LedgeGrabState.IsAttached); t += 0.02f) yield return 0.02f;
                    yield return 0.3f;
                    yield return Tap(Key.Space);
                    for (float t = 0f; t < 6f && !(Visited.Contains(expected) && _movement.IsGrounded && (Current == _movement.IdleState || Current == _movement.RunState)); t += 0.02f)
                        yield return 0.02f;
                    break;
                }
                case "Mantle":
                {
                    // The mountain's rock block (2026-11-16): Space in front of it
                    expected = _movement.MantleState;
                    ParkourObstacle o = Nearest(ParkourObstacleType.Mantle);
                    Keys(Key.W);
                    for (float t = 0f; t < 6f && o != null && LocalZ(o.transform.position, dir) < -1.2f; t += 0.02f) yield return 0.02f;
                    yield return Tap(Key.Space, Key.W);
                    for (float t = 0f; t < 4f && !(Visited.Contains(expected) && _movement.IsGrounded && Current != _movement.MantleState); t += 0.02f) yield return 0.02f;
                    break;
                }
                case "Salto":
                {
                    // Sprint to the edge and jump where the roof ends
                    expected = _movement.JumpState;
                    Keys(Key.LeftShift, Key.W);
                    Vector3 last = _movement.transform.position;
                    for (float t = 0f; t < 4f; t += 0.02f)
                    {
                        Vector3 ahead = _movement.transform.position + dir * 0.6f;
                        if (GroundY(ahead) < _movement.FeetY - 0.5f) break;
                        last = _movement.transform.position;
                        yield return 0.02f;
                    }
                    // (2026-11-17) the speed at the take-off, for a jump that falls short
                    takeoff = $"despegue a {Flat(_movement.transform.position - last).magnitude / 0.02f:F1} m/s, sprint {_movement.CanSprint}";
                    Vector3 from = _movement.transform.position;
                    yield return Tap(Key.Space, Key.LeftShift, Key.W);
                    float peak = _movement.FeetY, stopX = 0f;
                    // Shift held through the whole flight (the air keeps the sprint's speed only with it): until the body
                    // has left the ground and come down again (2026-11-17: IsGrounded still true right after the take-off
                    // ended the wait, and the rest of the jump was flown at the run's speed)
                    bool airborne = false;
                    for (float t = 0f; t < 2.5f && !(airborne && _movement.IsGrounded); t += 0.02f)
                    {
                        airborne |= Visited.Contains(expected) && !_movement.IsGrounded;
                        peak = Mathf.Max(peak, _movement.FeetY);
                        stopX = Vector3.Dot(Flat(_movement.transform.position - from), dir);
                        yield return 0.02f;
                    }
                    takeoff += $", cima {peak:F2}, recorre {stopX:F2} m";
                    foreach (RaycastHit hit in Physics.RaycastAll(from + Vector3.up * 0.2f, dir, 5f, Solid, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.transform.IsChildOf(_movement.transform)) takeoff += $", choca con {hit.collider.name} a {hit.distance:F2}";
                    break;
                }
            }
            // On to the stretch's end
            Keys(Key.W);
            for (float t = 0f; t < length / 2.5f + 4f && Vector3.Dot(Flat(_movement.transform.position - a), dir) < length - 0.6f; t += 0.02f)
                yield return 0.02f;
            if (!keepGoing)
            {
                Keys();
                yield return 0.3f;
            }
            EditorApplication.update -= samplePrompts;
            string own = label != null ? prompts.Find(p => p.StartsWith(label) || (action == "Slide" && p.StartsWith("[AGACHARSE]"))) : null;
            if (label != null && own == null)
                failed.Add($"{action}: no apareció el aviso {label} (se vio: {string.Join(" | ", prompts)})");
            if (own != null && TutorialPrompt.Visible && TutorialPrompt.Text == own)
                failed.Add($"{action}: el aviso sigue en pantalla al terminar el tramo ({own})");
            float done = Vector3.Dot(Flat(_movement.transform.position - a), dir);
            bool reached = done >= length - 0.9f && Mathf.Abs(_movement.FeetY - b.y) < 0.35f;
            bool acted = expected == null || Visited.Contains(expected) || (action == "VaultMedio" && Visited.Contains(_movement.MantleState));
            if (!reached || !acted)
                failed.Add($"{action}: {(acted ? "hecho" : "sin la acción")}, llega a {done:F1}/{length:F1} m a {_movement.FeetY:F2} m (se esperaba {b.y:F2}; {VisitedNames()}) {takeoff}");
            if (!keepGoing) yield return 0.2f;
        }
    }
}
