using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The end of level 1, the mountain (2026-11-16, Axel's brief, sections 9 and 10), run on Viaje: the scene is part of
    /// level 1 and of the build; walking without the parkour does not get past the rock step, the fallen trunk nor the
    /// rock block; the zigzag climb (2026-11-20) is played with the keys, stretch by stretch (every terrace's turn and
    /// every piece: ledges, vault, climbing walls, slides, the jump over the bridge's gap, mantle), and N1_CP3 is reached
    /// on the second terrace; walking into the bridge's gap is death;
    /// on the lookout the sequence frames the village through the torii, says N1_Cima and N1_Camino and gives the control
    /// back; the haze thins on the summit and nothing hides the village from the lookout; the render over the summit
    /// stays under 16 ms; and the way down to the east ends in level 2. Review images in Logs/Montana.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator MountainSection()
        {
            StoryDirector director = StoryDirector.Instance;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            yield return BeginAt(0);
            Transform mountain = GameObject.Find(MontanaLevelBuilder.RootName)?.transform;
            if (!Check(mountain != null && SceneManager.GetSceneByName("Montana").isLoaded && System.Array.IndexOf(director.Chapters[0].Scenes, "Montana") >= 0,
                       "Montaña: la escena es parte del nivel 1 y está cargada")) yield break;
            Check(System.Array.Exists(EditorBuildSettings.scenes, s => s.enabled && s.path == MontanaLevelBuilder.ScenePath),
                  "Montaña: la escena está en Build Settings");
            Check(Checkpoint.Find(MontanaLevelBuilder.Checkpoint3Id) != null && mountain.Find(MontanaLevelBuilder.ExitName)?.GetComponent<LevelExit>() != null &&
                  GameObject.Find(ForestLevelBuilder.RootName)?.GetComponentInChildren<LevelExit>() == null,
                  "Montaña: tiene N1_CP3 y la salida del nivel 1, y el bosque ya no tiene salida");
            _playerHealth.ActivateIFrames(300f);

            // No way around the parkour: walking (or running) into the step, the trunk and the block stops there
            foreach ((string what, float z, float floor, float until) in new[]
            {
                ("el escalón de roca", MontanaLevelBuilder.LedgeZ - 6f, 0f, MontanaLevelBuilder.LedgeZ),
                ("el tronco caído", MontanaLevelBuilder.SlideZ - 4f, MontanaLevelBuilder.BridgeY, MontanaLevelBuilder.SlideZ),
                ("el bloque de roca", MontanaLevelBuilder.MantleZ - 3f, MontanaLevelBuilder.BridgeY, MontanaLevelBuilder.MantleZ),
            })
                foreach (float x in new[] { -1.7f, 0f, 1.7f })
                {
                    yield return Teleport(new Vector3(x, floor + OriginAboveFeet, z), 0f);
                    Keys(Key.LeftShift, Key.W);
                    yield return 3f;
                    Keys();
                    yield return 0.3f;
                    // It ran up to it (more than 1 m) and stopped there: a player that never moved would not count
                    float reached = _movement.transform.position.z;
                    Check(reached > z + 1f && reached < until + 0.1f,
                          $"Montaña: corriendo sin parkour se llega a {what} y no se pasa (x = {x:F1}: de z {z:F1} a {reached:F2}, límite {until:F1}, pies a {_movement.FeetY:F2} m)");
                }

            // The climb, stretch by stretch, with the keys
            string before = director.LastCheckpoint;
            Transform route = mountain.Find(MontanaLevelBuilder.RouteName);
            var failed = new List<string>();
            int stretches = 0;
            StretchPrompts = false; // the parkour was taught in the settlement: no prompts here
            for (int i = 0; route != null && i < route.childCount - 1; i++)
            {
                string action = route.GetChild(i).name.Substring(route.GetChild(i).name.LastIndexOf('_') + 1);
                stretches++;
                yield return Stretch(route.GetChild(i).position, route.GetChild(i + 1).position, action, failed);
            }
            StretchPrompts = true;
            Check(stretches >= 18 && failed.Count == 0, $"Montaña: la subida se recorre con teclas tramo a tramo ({stretches - failed.Count}/{stretches}) {string.Join("; ", failed)}");
            Check(before != MontanaLevelBuilder.Checkpoint3Id && director.LastCheckpoint == MontanaLevelBuilder.Checkpoint3Id,
                  $"Montaña: antes del barranco se activa {MontanaLevelBuilder.Checkpoint3Id} (antes {before}, después {director.LastCheckpoint})");

            // Walking into the bridge's gap is death (GDD §5.12); REINTENTAR brings the player back to N1_CP3
            yield return Teleport(new Vector3(0f, MontanaLevelBuilder.BridgeY + OriginAboveFeet, MontanaLevelBuilder.GapZ0 - 3f), 0f);
            Keys(Key.W);
            for (float t = 0f; t < 8f && !_playerHealth.IsDead; t += 0.1f) yield return 0.1f;
            Keys();
            bool died = _playerHealth.IsDead;
            Check(died, $"Montaña: caer por el hueco del puente mata (pies a {_movement.FeetY:F2} m)");
            if (died) yield return RetryAfterDeath();
            for (float t = 0f; t < 2f && Current != _movement.IdleState; t += 0.1f) yield return 0.1f;
            Check(!_playerHealth.IsDead && Flat(_movement.transform.position - new Vector3(MontanaLevelBuilder.Checkpoint3X, 0f, MontanaLevelBuilder.Checkpoint3Z)).magnitude < 2.5f,
                  $"Montaña: tras caer, REINTENTAR vuelve a {MontanaLevelBuilder.Checkpoint3Id} ({_movement.transform.position})");
            _playerHealth.ActivateIFrames(300f);

            // (2026-11-23: the exit covers the lookout; set aside while the summit is looked at)
            GameObject lookoutExit = mountain.Find(MontanaLevelBuilder.ExitName)?.gameObject;
            if (lookoutExit != null) lookoutExit.SetActive(false);
            // The village is seen from the lookout: nothing of the mountain stands between them, and it is in front
            Vector3 eye = MontanaLevelBuilder.LookoutPoint + new Vector3(0f, 1.7f, 0f);
            Transform village = mountain.Find(MontanaLevelBuilder.VillageName);
            int seen = 0, pieces = 0;
            if (village != null)
                foreach (Renderer r in village.GetComponentsInChildren<Renderer>())
                {
                    if (!r.name.StartsWith("Casa_") && !r.name.StartsWith("Pagoda")) continue;
                    pieces++;
                    Vector3 to = r.bounds.center + Vector3.up * r.bounds.extents.y;
                    // What could hide it is what is drawn (the edge's invisible wall does not count)
                    bool hidden = false;
                    foreach (RaycastHit hit in Physics.RaycastAll(eye, to - eye, Vector3.Distance(eye, to), LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore))
                    {
                        // (not ??: a missing Unity component is a fake null that ?? lets through, review 2026-11-17)
                        Renderer drawn = hit.collider.GetComponent<Renderer>();
                        if (drawn == null) drawn = hit.collider.GetComponentInParent<Renderer>();
                        if (drawn != null && SceneryMerger.IsDrawn(drawn)) hidden = true;   // (2026-11-30: merged pieces are switched off)
                    }
                    if (!hidden) seen++;
                }
            float distance = Flat(MontanaLevelBuilder.VillageCenter - eye).magnitude;
            Check(pieces >= 20 && seen >= pieces * 0.8f && distance > 200f,
                  $"Montaña: desde el mirador se ve la aldea a {distance:F0} m ({seen}/{pieces} casas y la pagoda a la vista)");

            // The render over the summit, toward the village
            Camera cam = Camera.main;
            yield return Teleport(new Vector3(0f, MontanaLevelBuilder.SummitY + OriginAboveFeet, MontanaLevelBuilder.LookoutPoint.z - 2f), 0f);
            yield return 1f;
            RenderCost(cam, 40);
            FrameCost view = ViewCost(cam);
            Debug.Log($"{Tag} INFO  Montaña, la cima: {view}; aldea {PartCost(cam, village?.gameObject):F2}, vegetación {PartCost(cam, mountain.Find("Vegetacion")?.gameObject):F2}, " +
                      $"valle {PartCost(cam, mountain.Find("Valle")?.gameObject):F2}, sombras {ShadowCost(cam):F2}, postproceso {PostCost(cam):F2} ms");
            Check(view.Under(16f), $"Montaña: el render sobre la cima cuesta {view}, menos de 16 ms");
            Vector3 lookAt = MontanaLevelBuilder.VillageCenter + new Vector3(0f, 14f, 0f);
            ReviewShots("Montana", new (string, Vector3, Vector3)[]
            {
                ("1_canada", new Vector3(1.5f, 1.8f, 66f), new Vector3(0f, 2f, MontanaLevelBuilder.LedgeZ + 2f)),
                ("2_terraza", new Vector3(1f, MontanaLevelBuilder.LedgeTop + 1.8f, MontanaLevelBuilder.Terrace1Z), new Vector3(MontanaLevelBuilder.Wall1X, MontanaLevelBuilder.Terrace2Y, MontanaLevelBuilder.Wall1Z)),
                ("3_losa", new Vector3(MontanaLevelBuilder.Wall1X - 1f, MontanaLevelBuilder.Terrace2Y + 1.8f, MontanaLevelBuilder.Terrace2Z), new Vector3(MontanaLevelBuilder.Ledge2X, MontanaLevelBuilder.Terrace2Y + 2f, MontanaLevelBuilder.Terrace2Z)),
                ("4_puente", new Vector3(1.2f, MontanaLevelBuilder.BridgeY + 1.8f, MontanaLevelBuilder.RavineZ0 - 4f), new Vector3(0f, MontanaLevelBuilder.BridgeY + 1f, MontanaLevelBuilder.SlideZ)),
                ("5_muro", new Vector3(-1f, MontanaLevelBuilder.MantleTop + 1.8f, MontanaLevelBuilder.Terrace4Z), new Vector3(MontanaLevelBuilder.Wall2X, MontanaLevelBuilder.Terrace5Y, MontanaLevelBuilder.Wall2Z)),
                ("6_subida", new Vector3(MontanaLevelBuilder.Ledge3X, MontanaLevelBuilder.Terrace6Y + 1.8f, MontanaLevelBuilder.Ramp2Z0), new Vector3(0f, MontanaLevelBuilder.SummitY + 1f, MontanaLevelBuilder.SummitEdgeZ)),
                ("7_mirador", new Vector3(1.2f, MontanaLevelBuilder.SummitY + 2.3f, MontanaLevelBuilder.LookoutPoint.z - 4.5f), lookAt),
                ("8_atras", new Vector3(0f, MontanaLevelBuilder.SummitY + 2f, MontanaLevelBuilder.SummitEdgeZ - 2f), new Vector3(2f, 4f, 95f)),
            });

            if (lookoutExit != null) lookoutExit.SetActive(true);

            // The lookout: the camera frames the village, the narrator says where to go, then the control comes back
            int next = director.NextPlayable(1);
            var summitState = AssetDatabase.LoadAssetAtPath<EnvironmentState>(CampaignSetup.SummitStatePath);
            var sequence = mountain.Find($"{MontanaLevelBuilder.LookoutName}/{MontanaLevelBuilder.SequenceName}")?.GetComponent<StorySequence>();
            var camera = Object.FindAnyObjectByType<CameraFollow>();
            var subtitles = Object.FindAnyObjectByType<Subtitles>();
            var said = new List<string>();
            bool shot = false, locked = false;
            Vector3 approach = new Vector3(0f, 0f, MontanaLevelBuilder.Ramp2Z1 - 1f);
            yield return Teleport(new Vector3(approach.x, GroundY(approach) + OriginAboveFeet, approach.z), 0f);
            Keys(Key.W);
            float played = -1f, ended = -1f;
            for (float t = 0f; t < 40f; t += 0.1f)
            {
                if (played < 0f && sequence != null && sequence.Playing) { played = t; Keys(); }
                if (sequence != null && sequence.Playing)
                {
                    shot |= camera != null && camera.InShot;
                    locked |= GamePause.CinematicLock;
                    string line = subtitles != null ? subtitles.Shown : "";
                    if (line.Length > 0 && !said.Contains(line)) said.Add(line);
                }
                if (played >= 0f && sequence != null && !sequence.Playing) { ended = t; break; }
                yield return 0.1f;
            }
            Keys();
            Check(played >= 0f && played < 6f, $"Montaña: al llegar al mirador empieza su secuencia ({played:F1} s)");
            Check(shot && locked, $"Montaña: la secuencia encuadra con la cámara y bloquea al jugador (plano {shot}, bloqueo {locked})");
            Check(said.Exists(l => l.Contains("aldea")) && said.Exists(l => l.Contains("camino baja")),
                  $"Montaña: el narrador dice que la aldea está al otro lado del valle y que el camino baja hacia ella ({string.Join(" | ", said)})");
            Check(EnvironmentDirector.Instance != null && EnvironmentDirector.Instance.Current == summitState,
                  $"Montaña: en la cima la luz es la de {summitState?.name} ({EnvironmentDirector.Instance?.Current?.name})");
            // (2026-11-23, Axel: reaching the place of the village passes to the next mission by itself) the lookout is the
            // level's exit: once the moment ends it passes to level 2, and there the player has the control again
            for (float t = 0f; t < 3f && !LevelExit.Running; t += 0.05f) yield return 0.05f;
            bool passing = LevelExit.Running;
            for (float t = 0f; t < 60f && LevelExit.Running; t += 0.1f) yield return 0.1f;
            yield return 0.5f;
            Check(ended > 0f && passing && next > 0 && director.Index == next && !GamePause.CinematicLock && camera != null && !camera.InShot,
                  $"Montaña: al terminar la secuencia del mirador se pasa al nivel siguiente con el control de vuelta ({ended:F1} s, salida {passing}, nivel {director.Index + 1} de {next + 1}, bloqueo {GamePause.CinematicLock}, plano {camera?.InShot})");

            yield return BeginAt(0);
        }
    }
}
