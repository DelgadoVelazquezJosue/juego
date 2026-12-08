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
    /// Level 1 of the GDD, "Los campos" (decision P52), run on Viaje: the level begins at N1_Inicio (since P53 in the
    /// settlement south of the Campos: the Settlement section walks it),
    /// unarmed, with its title on screen; each stretch of the Campos' route and of the forest's escape is walked without
    /// getting stuck; the checkpoints N1_CP1 (past the post) and N1_CP2 (the torii) are reached in order; the enemies of
    /// the post and of the escape stand on the NavMesh; the yari of the storehouse's roof is picked up with E; the render
    /// cost over the post and over the escape stays under 16 ms; and the level's exit, down from the mountain's summit (since
    /// 2026-11-16), takes the player to the next level
    /// (while level 2 does not exist, a copy of level 1). Review images in Logs/Campos.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Level1Section()
        {
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null && director.Chapters.Length > 0 && director.Chapters[0] != null && director.Chapters[0].name == "Nivel1_Campos",
                       "Nivel 1: el director tiene el nivel de los campos")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var weapons = _movement.GetComponent<WeaponHolder>();

            // The start: N1_Inicio (in the settlement since P53), unarmed, the intro's first line in the dialogue box
            yield return BeginAt(0);
            Transform campos = GameObject.Find(CamposLevelBuilder.RootName)?.transform;
            Transform forest = GameObject.Find(ForestLevelBuilder.RootName)?.transform;
            ChapterStart start = ChapterStart.Find(AsentamientoLevelBuilder.StartId);
            if (!Check(campos != null && forest != null && start != null && SceneManager.GetSceneByName("Campos").isLoaded,
                       "Nivel 1: los campos y el bosque están cargados con el inicio N1_Inicio")) yield break;
            string shown = null;
            yield return WaitIntro(0, s => shown = s);
            Check(Flat(_movement.transform.position - start.transform.position).magnitude < 0.6f && weapons.CurrentWeapon == null &&
                  shown == StoryDirector.Instance.Chapters[0].Intro[0].Spanish,
                  $"Nivel 1: el jugador aparece en N1_Inicio, desarmado, con la primera línea de la entrada en pantalla ({_movement.transform.position}, \"{shown}\")");

            // The enemies stand on the NavMesh (then they are put aside while the routes are walked)
            var enemies = new List<Enemy>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>())
                if (e.transform.IsChildOf(campos) || e.transform.IsChildOf(forest.Find(ForestLevelBuilder.EscapeName))) enemies.Add(e);
            int onMesh = 0;
            foreach (Enemy e in enemies) if (NavMesh.SamplePosition(e.transform.position, out NavMeshHit _, 0.3f, NavMesh.AllAreas)) onMesh++;
            Check(enemies.Count >= 7 && onMesh == enemies.Count, $"Nivel 1: los enemigos del puesto y de la huida están sobre el NavMesh ({onMesh}/{enemies.Count})");
            foreach (Enemy e in enemies) e.gameObject.SetActive(false);
            // The forest clearing's guards too, while the routes are walked (as the Forest section does)
            var guards = new List<Enemy>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>()) if (!enemies.Contains(e)) { guards.Add(e); e.gameObject.SetActive(false); }

            // P54: the encounters' ways out and the mandatory obstacles (it leaves the gates open for the walks below)
            yield return Level1Gates(campos, forest);

            // The routes, and the checkpoints in order
            var stuck = new List<string>();
            int walked = 0, segments = 0;
            IEnumerator Walk(Transform route)
            {
                for (int i = 0; route != null && i < route.childCount - 1; i++)
                {
                    Vector3 a = route.GetChild(i).position, b = route.GetChild(i + 1).position;
                    // P54: a point named with its action (Punto_3_Slide) is played with the keys, through the obstacle
                    string action = RouteAction(route.GetChild(i).name);
                    if (action != null)
                    {
                        var failed = new List<string>();
                        StretchPrompts = false;
                        yield return Stretch(a, b, action, failed);
                        StretchPrompts = true;
                        segments++;
                        if (failed.Count == 0 || LevelExit.Running) walked++;
                        else stuck.Add($"{route.name}/{route.GetChild(i).name}: {string.Join("; ", failed)}");
                        continue;
                    }
                    Vector3 dir = Flat(b - a);
                    yield return Teleport(new Vector3(a.x, GroundY(a) + OriginAboveFeet, a.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                    Keys(Key.W);
                    float length = dir.magnitude;
                    for (float t = 0f; t < length / 3f + 2f && Flat(_movement.transform.position - a).magnitude < length - 0.8f && !LevelExit.Running; t += 0.05f)
                        yield return 0.05f;
                    Keys();
                    segments++;
                    float done = Vector3.Dot(Flat(_movement.transform.position - a), dir.normalized) / length;
                    if (done >= 0.7f || LevelExit.Running) walked++;
                    else
                    {
                        // What stops the body: the first solid in front of it
                        Vector3 from = _movement.transform.position + Vector3.up * 0.3f;
                        string what = Physics.SphereCast(from, 0.3f, dir.normalized, out RaycastHit hit, 2f, ~LayerMask.GetMask("Player", "Ignore Raycast"), QueryTriggerInteraction.Ignore)
                            ? $"{hit.collider.name} a {hit.distance:F2} m" : "nada delante";
                        stuck.Add($"{route.name}/{route.GetChild(i).name} ({done:P0}, en {_movement.transform.position}, {Current?.GetType().Name}, {what})");
                    }
                    yield return 0.3f;
                }
            }
            yield return Walk(campos.Find(CamposLevelBuilder.RouteName));
            string afterFields = director.LastCheckpoint;
            yield return Walk(forest.Find(ForestLevelBuilder.RouteName));
            string afterTorii = director.LastCheckpoint;
            Check(afterFields == CamposLevelBuilder.Checkpoint1Id && afterTorii == ForestLevelBuilder.Checkpoint2Id,
                  $"Nivel 1: los checkpoints se activan en orden ({afterFields}, luego {afterTorii})");

            // The yari on the storehouse's roof (the level's secret)
            var yariData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.YariData);
            WeaponPickup yari = null;
            foreach (WeaponPickup p in WeaponPickup.All) if (p != null && p.Available && p.Weapon == yariData && p.transform.IsChildOf(campos)) yari = p;
            if (Check(yari != null, "Nivel 1: la yari está sobre el almacén de la granja"))
            {
                _interaction = _movement.GetComponent<PlayerInteraction>();
                Vector3 c = yari.Center;
                Vector3 at = new Vector3(c.x, 0f, c.z + 1.2f);
                yield return Teleport(new Vector3(at.x, GroundY(at) + OriginAboveFeet, at.z), 180f);
                yield return 0.3f;
                var pick = new PickUpLog();
                _weapons = weapons;
                yield return PickUp(pick);
                Check(weapons.CurrentWeapon == yariData && GroundY(at) > CamposLevelBuilder.StorehouseHeight - 0.2f,
                      $"Nivel 1: en el tejado del almacén ({GroundY(at):F2} m) la yari se recoge con E ({weapons.CurrentWeapon?.name})");
                weapons.Equip(null);
            }

            // The render cost over the post and over the escape, measured as the Forest section does (the enemies apart:
            // their share is logged)
            Camera cam = Camera.main;
            foreach ((string name, Vector3 at, float yaw) in new[]
            {
                ("el puesto militar", CamposLevelBuilder.PostCenter + new Vector3(2f, 0f, -CamposLevelBuilder.PostHalfDepth - 6f), 0f),
                ("la huida", new Vector3(4f, 0f, 38f), 0f),
            })
            {
                _playerHealth.ActivateIFrames(10f);
                yield return Teleport(new Vector3(at.x, GroundY(at) + OriginAboveFeet, at.z), yaw);
                yield return 0.5f;
                // The integrated GPU's speed changes from run to run (the same view measured 13 and 19 ms in two runs): ViewCost takes it out
                FrameCost frame = ViewCost(cam);
                // What each part costs, paired (PartCost): the enemies, the vegetation of each scene, the other scene, the sun's shadows
                float enemiesMs = PairedCost(cam, v => { foreach (Enemy e in enemies) if (e != null) e.gameObject.SetActive(v); }).delta;
                foreach (Enemy e in enemies) if (e != null) e.gameObject.SetActive(false);
                Debug.Log($"{Tag} INFO  Nivel 1, {name}: {frame}; enemigos {enemiesMs:F2}, árboles del bosque {PartCost(cam, forest.Find("Vegetacion")?.gameObject):F2}, " +
                          $"árboles de los campos {PartCost(cam, campos.Find("Vegetacion")?.gameObject):F2}, sombras {ShadowCost(cam):F2}, todo el bosque {PartCost(cam, forest.gameObject):F2}, " +
                          $"suelo de los campos {PartCost(cam, campos.Find("Suelo")?.gameObject):F2}, arrozales {PartCost(cam, campos.Find("Arrozales")?.gameObject):F2}, " +
                          $"puesto {PartCost(cam, campos.Find(CamposLevelBuilder.PostName)?.gameObject):F2}, postproceso {PostCost(cam):F2} ms");
                Check(frame.Under(16f), $"Nivel 1: el render sobre {name} cuesta {frame}, menos de 16 ms");
            }
            ReviewShots("Campos", new (string, Vector3, Vector3)[]
            {
                ("1_inicio", new Vector3(0f, 1.8f, -197f), new Vector3(0f, 1.2f, -170f)),
                ("2_granja", new Vector3(-4f, 2.5f, -186f), CamposLevelBuilder.StorehousePosition + new Vector3(4f, 1.5f, 6f)),
                ("3_puesto", new Vector3(3f, 2.2f, -144f), CamposLevelBuilder.PostCenter + new Vector3(0f, 1.5f, 4f)),
                ("4_huida", new Vector3(3f, 2.2f, 36f), new Vector3(0f, 1.5f, 55f)),
            });

            // The escape, into the exit: on to the next level (a copy of this one while level 2 does not exist)
            yield return FreshPlayer();
            ChapterData[] original = director.Chapters;
            ChapterData copy = null;
            int next = director.NextPlayable(1);
            if (next < 0)
            {
                copy = Object.Instantiate(director.Chapters[0]);
                var extended = (ChapterData[])original.Clone();
                next = 1;
                extended[next] = copy;
                director.Chapters = extended;
            }
            yield return Walk(forest.Find(ForestLevelBuilder.EscapeRouteName));
            // Since 2026-11-16 the level ends on the mountain (the Mountain section climbs it); since 2026-11-23 its exit is the
            // lookout itself: walked into from the summit, the moment plays and then the exit passes
            Vector3 summit = new Vector3(0f, 0f, MontanaLevelBuilder.LookoutPoint.z - 8f);
            yield return Teleport(new Vector3(summit.x, GroundY(summit) + OriginAboveFeet, summit.z), 0f);
            Keys(Key.W);
            for (float t = 0f; t < 40f && !LevelExit.Running; t += 0.05f) yield return 0.05f;
            Keys();
            for (float t = 0f; t < 10f && LevelExit.Running; t += 0.1f) yield return 0.1f;
            Check(segments >= 6 && walked == segments, $"Nivel 1: los tramos de los campos, del bosque y de la huida se recorren sin atascarse ({walked}/{segments}) {string.Join(", ", stuck)}");
            Check(director.Index == next, $"Nivel 1: la salida de la montaña lleva al nivel siguiente ({director.Index + 1})");
            director.Chapters = original;
            if (copy != null) Object.Destroy(copy);
            foreach (Enemy e in enemies) if (e != null) e.gameObject.SetActive(true);
            foreach (Enemy e in guards) if (e != null) e.gameObject.SetActive(true);
            yield return BeginAt(0);
        }
    }
}
