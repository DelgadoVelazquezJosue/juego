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
    /// Level 2 of the GDD, "La aldea" (decision P52), run on Viaje from the level's start (-wwChapter 2 or BeginAt): the
    /// level begins at N2_Inicio with its title on screen; the 12 encounter enemies stand on the NavMesh; the barricade, the
    /// gate's walls behind the houses and the square's sides stop a player who runs or jumps at them; the street's parkour is
    /// played with the keys and N2_CP1 and N2_CP2 are reached in order; the secret's jump and its kanabo; the arena's south
    /// door slides shut behind the player, its line names the leader, its north door stays shut until he dies (P60: the
    /// doors slide, they no longer vanish); after he falls the family line shows, the village burns and the north door
    /// slides open, and they stay so after a restart; the escape (over the fallen rocks on the roof, P60) is played with the
    /// keys to N2_CP3 and the roof's end, and the exit is not reached on foot; the square's render cost stays under 16 ms;
    /// and the drop from the roof takes the player to the exit, alive. Review images in Logs/Aldea.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Level2Section()
        {
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null && director.Chapters.Length > 1 && director.Chapters[1] != null && director.Chapters[1].name == "Nivel2_Aldea",
                       "Nivel 2: el director tiene el nivel de la aldea")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var weapons = _movement.GetComponent<WeaponHolder>();

            // The start: N2_Inicio in the village, unarmed, the intro's first line in the dialogue box. The run may have begun this chapter already
            // (-wwChapter 2) and still be reading its intro: the narrator finishes it before this start queues the lines again
            for (float t = 0f; t < 30f && Narrator.Instance != null && Narrator.Instance.Busy; t += 0.1f) yield return 0.1f;
            yield return BeginAt(1);
            Transform village = GameObject.Find(AldeaLevelBuilder.RootName)?.transform;
            ChapterStart start = ChapterStart.Find(AldeaLevelBuilder.StartId);
            if (!Check(village != null && start != null && SceneManager.GetSceneByName("Aldea").isLoaded,
                       "Nivel 2: la aldea está cargada con el inicio N2_Inicio")) yield break;
            var subtitles = Object.FindAnyObjectByType<Subtitles>();
            string shown = null;
            yield return WaitIntro(1, s => shown = s);
            Check(Flat(_movement.transform.position - start.transform.position).magnitude < 0.6f && weapons.CurrentWeapon == null &&
                  shown == StoryDirector.Instance.Chapters[1].Intro[0].Spanish,
                  $"Nivel 2: el jugador aparece en N2_Inicio, desarmado, con la primera línea de la entrada en pantalla ({_movement.transform.position}, \"{shown}\")");

            // The leader and the encounters: the encounters are checked on the NavMesh, then put aside while walked
            BossArena arena = null;
            foreach (BossArena b in Object.FindObjectsByType<BossArena>()) if (b.transform.IsChildOf(village)) arena = b;
            if (!Check(arena != null && arena.Boss != null, "Nivel 2: la arena del líder del clan está en la plaza")) yield break;
            Enemy leader = arena.Boss;
            var encounters = new List<Enemy>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>())
                if (e != leader && e.transform.IsChildOf(village)) encounters.Add(e);
            int onMesh = 0;
            foreach (Enemy e in encounters) if (NavMesh.SamplePosition(e.transform.position, out NavMeshHit _, 0.3f, NavMesh.AllAreas)) onMesh++;
            // (2026-11-17: 12 armed in four encounters, between level 1's 11 and the capital's 14)
            Check(encounters.Count == 12 && onMesh == encounters.Count, $"Nivel 2: los cuatro encuentros están sobre el NavMesh ({onMesh}/{encounters.Count}, se esperaban 12)");
            foreach (Enemy e in encounters) e.gameObject.SetActive(false);

            // P54: each encounter's way on stays shut while its guards live; then the gates are put aside with them
            yield return Level2Gates(village);
            OpenGates(true);

            // Nothing but the parkour goes on (2026-11-17): the barricade across the whole village, the gate's beam with its
            // walls, and the square's sides stop a player who runs, crouches or jumps at them
            IEnumerator Blocked(string what, Vector3 from, float limitZ, bool jump)
            {
                yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), 0f);
                yield return 0.2f;
                Keys(Key.LeftShift, Key.W);
                if (jump)
                {
                    for (float t = 0f; t < 2f && _movement.transform.position.z < limitZ - 1.6f; t += 0.02f) yield return 0.02f;
                    yield return Tap(Key.Space, Key.LeftShift, Key.W);
                    Keys(Key.LeftShift, Key.W);
                }
                yield return 3f;
                Keys();
                yield return 0.3f;
                float reached = _movement.transform.position.z;
                Check(reached > from.z + 1f && reached < limitZ,
                      $"Nivel 2: {what} {(jump ? "saltando" : "corriendo")} no se pasa (x = {from.x:F1}: de z {from.z:F1} a {reached:F2}, límite {limitZ:F1}; {Current?.GetType().Name})");
            }
            foreach (bool jump in new[] { false, true })
            {
                foreach (float x in new[] { -21f, -18f, -4f, 3f, 21f })
                    yield return Blocked("la barricada", new Vector3(x, 0f, AldeaLevelBuilder.BarricadeZ0 - 5f), AldeaLevelBuilder.BarricadeZ0, jump);
                // (2026-11-28, P60: the gate's fallen beam is gone; its way is the street, open once its guards fall, and
                // its walls stand behind the houses)
                foreach (float x in new[] { -18f, 18f })
                    yield return Blocked("el muro del portón", new Vector3(x, 0f, AldeaLevelBuilder.GateBeamZ - 4f), AldeaLevelBuilder.GateBeamZ, jump);
                // (P58: ±15 became the outer face of the compound walls behind the houses, x ±14.5 to ±15: a body put there
                // starts inside the wall and is pushed onto its top; ±17.5 is the middle of the strip behind them)
                foreach (float x in new[] { -21f, -17.5f, -8.5f, 8.5f, 17.5f, 21f })
                    yield return Blocked("el costado de la plaza", new Vector3(x, 0f, AldeaLevelBuilder.TempleWallZ - 6f), AldeaLevelBuilder.TempleWallZ - 1f, jump);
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
                Check(stretches == expected && failed.Count == 0, $"Nivel 2: {name} se recorre con teclas tramo a tramo ({stretches - failed.Count}/{stretches}) {string.Join("; ", failed)}");
            }
            yield return FreshPlayer();
            Checkpoint.ResetReached();   // the blocked tries above may have crossed N2_CP2
            var reached = new List<string>();
            System.Action note = () => { if (reached.Count == 0 || reached[reached.Count - 1] != director.LastCheckpoint) reached.Add(director.LastCheckpoint); };
            director.CheckpointReached += note;
            yield return Play(village.Find(AldeaLevelBuilder.RouteName), "la calle", AldeaLevelBuilder.RoutePoints.Length - 1, true);
            director.CheckpointReached -= note;
            Check(string.Join(",", reached) == $"{AldeaLevelBuilder.Checkpoint1Id},{AldeaLevelBuilder.Checkpoint2Id}",
                  $"Nivel 2: los checkpoints de la calle se activan en orden, N2_CP1 en el tejado y N2_CP2 ({string.Join(", ", reached)})");

            // The secret (GDD §10): a running jump from the climbed roof onto the storehouse, and the kanabo on it
            yield return FreshPlayer();
            yield return Play(village.Find(AldeaLevelBuilder.SecretRouteName), "el salto al almacén secreto", AldeaLevelBuilder.SecretPoints.Length - 1, false);
            // (P54: a sprinting jump lands 1.3 to 1.9 m past the kanabo, at the edge of the 1.8 m reach: walk back to it, as a player does)
            Vector3 kanaboAt = AldeaLevelBuilder.SecretPoints[AldeaLevelBuilder.SecretPoints.Length - 1].point;
            Vector3 toKanabo = Flat(kanaboAt - _movement.transform.position);
            if (toKanabo.magnitude > 1f)
            {
                yield return Teleport(_movement.transform.position, Mathf.Atan2(toKanabo.x, toKanabo.z) * Mathf.Rad2Deg);
                Keys(Key.W);
                for (float t = 0f; t < 3f && Flat(kanaboAt - _movement.transform.position).magnitude > 0.9f; t += 0.02f) yield return 0.02f;
                Keys();
                yield return 0.3f;
            }
            yield return Tap(Key.E);
            for (float t = 0f; t < 3f && weapons.CurrentWeapon == null; t += 0.1f) yield return 0.1f;
            var kanabo = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KanaboData);
            Check(weapons.CurrentWeapon != null && weapons.CurrentWeapon == kanabo,
                  $"Nivel 2: en el almacén secreto se recoge el kanabo con E ({(weapons.CurrentWeapon != null ? weapons.CurrentWeapon.name : "nada")})");
            yield return FreshPlayer();

            // The arena: walking in slides its south door shut behind the player, the leader comes; it opens when he falls
            // (P60, 2026-11-28: the doors slide beside their doorways instead of vanishing)
            yield return FreshPlayer();
            Transform gateRoot = arena.transform.parent;
            SlidingDoor gate = gateRoot.Find("Puerta")?.GetComponent<SlidingDoor>();
            SlidingDoor north = gateRoot.Find("Sello_Norte/Puerta_Norte")?.GetComponent<SlidingDoor>();
            if (!Check(gate != null && north != null, "Nivel 2: las puertas sur y norte de la arena se deslizan")) yield break;
            Vector3 square = AldeaLevelBuilder.SquareCenter;
            yield return Teleport(new Vector3(0f, GroundY(square) + OriginAboveFeet, square.z - 9f), 0f);
            _playerHealth.ActivateIFrames(30f);
            Check(!arena.Closed && gate.IsOpen, "Nivel 2: antes de entrar, la puerta de la arena está abierta");
            var day = AssetDatabase.LoadAssetAtPath<EnvironmentState>("Assets/Data/Campaign/Aldea_Dia.asset");
            Check(!north.IsOpen && EnvironmentDirector.Instance != null && EnvironmentDirector.Instance.Current == day,
                  $"Nivel 2: con Aldea_Dia la puerta norte de la arena está cerrada mientras vive el líder ({EnvironmentDirector.Instance?.Current?.name})");
            Keys(Key.W);
            float closed = -1f, engaged = -1f;
            for (float t = 0f; t < 3f; t += 0.05f)
            {
                if (closed < 0f && arena.Closed) closed = t;
                if (engaged < 0f && leader.IsEngaged) engaged = t;
                if (closed >= 0f && engaged >= 0f) break;
                yield return 0.05f;
            }
            Keys();
            Check(closed >= 0f && closed < 1.5f && !gate.IsOpen, $"Nivel 2: al entrar, la puerta se cierra detrás del jugador ({closed:F2} s)");
            Check(engaged >= 0f && engaged < 2f, $"Nivel 2: el líder del clan va por el jugador ({engaged:F2} s)");
            for (float t = 0f; t < 2f && !(subtitles != null && subtitles.Shown.Contains("emboscada")); t += 0.1f) yield return 0.1f;
            Check(subtitles != null && subtitles.Shown.Contains("emboscada"), $"Nivel 2: al entrar, la línea nombra al líder de la emboscada (\"{subtitles?.Shown}\")");
            for (float t = 0f; t < 1.5f; t += 0.1f) yield return 0.1f;

            // The fall: the gate opens for good, the family line shows, the village burns
            leader.Health.InstantKill();
            bool seen = false;
            float lineAt = -1f;
            for (float t = 0f; t < 10f && !seen; t += 0.1f)   // "capital": the arena's line also names the family (2026-11-17)
            {
                if (subtitles != null && subtitles.Shown.Contains("capital")) { seen = true; if (lineAt < 0f) lineAt = t; }
                yield return 0.1f;
            }
            Check(arena.Cleared && !arena.Closed && gate.IsOpen, "Nivel 2: al morir el líder la puerta se abre y queda abierta");
            Check(seen, $"Nivel 2: tras el líder, se muestra la línea de la familia (a {lineAt:F2} s)");
            var fire = AssetDatabase.LoadAssetAtPath<EnvironmentState>("Assets/Data/Campaign/Aldea_Fuego.asset");
            var fireGroup = GameObject.Find(AldeaLevelBuilder.FireGroupName)?.GetComponent<StateGroup>();
            for (float t = 0f; t < 3f && (EnvironmentDirector.Instance == null || EnvironmentDirector.Instance.Current != fire || EnvironmentDirector.Instance.Blending); t += 0.1f)
                yield return 0.1f;
            Check(fire != null && EnvironmentDirector.Instance != null && EnvironmentDirector.Instance.Current == fire && fireGroup != null && fireGroup.Shown,
                  $"Nivel 2: tras el líder, la aldea arde (estado Aldea_Fuego, fuegos visibles {fireGroup != null && fireGroup.Shown})");
            Check(north.IsOpen, "Nivel 2: tras el líder se abre la puerta norte de la arena, el camino a la huida");
            // (2026-11-17, review: a death before N2_CP3 gave back Aldea_Dia and its north gate, with the leader dead: shut in)
            director.RestartChapter();
            yield return 0.5f;
            Check(EnvironmentDirector.Instance.Current == fire && north.IsOpen && fireGroup.Shown,
                  $"Nivel 2: reiniciar tras el líder deja la aldea ardiendo y la puerta norte abierta ({EnvironmentDirector.Instance.Current?.name}, puerta {north.IsOpen})");

            // The escape: from the north gate over the ledge to the roof's end, and its pocket is not walked into. (P60: the
            // mountain's rocks fall on it once the leader is down; a hit would read as a failed stretch)
            yield return FreshPlayer();
            _playerHealth.ActivateIFrames(60f);
            yield return Play(village.Find(AldeaLevelBuilder.EscapeRouteName), "la huida", AldeaLevelBuilder.EscapePoints.Length - 1, true);
            Check(director.LastCheckpoint == AldeaLevelBuilder.Checkpoint3Id, $"Nivel 2: tras la arena se activa N2_CP3 ({director.LastCheckpoint})");
            foreach ((Vector3 from, float yaw) in new[] { (new Vector3(0f, 0f, 172f), 0f), (new Vector3(-12f, 0f, 175f), 0f), (new Vector3(4f, 0f, 160f), 60f) })
            {
                yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), yaw);
                Keys(Key.LeftShift, Key.W);
                for (float t = 0f; t < 4f && !LevelExit.Running; t += 0.1f) yield return 0.1f;
                Keys();
                Check(!LevelExit.Running && _movement.transform.position.z < AldeaLevelBuilder.FenceZ1,
                      $"Nivel 2: desde {from} a pie no se llega a la salida sin el tejado (z {_movement.transform.position.z:F2})");
                for (float t = 0f; t < 10f && LevelExit.Running; t += 0.1f) yield return 0.1f;
            }

            // The render cost over the square, the encounters apart (their share is not measured here)
            Camera cam = Camera.main;
            Vector3 plaza = new Vector3(0f, 0f, 136f);
            yield return Teleport(new Vector3(plaza.x, GroundY(plaza) + OriginAboveFeet, plaza.z), 0f);
            yield return 0.5f;
            FrameCost frame = ViewCost(cam); // the integrated GPU's speed of the moment taken out
            Check(frame.Under(16f), $"Nivel 2: el render sobre la plaza cuesta {frame}, menos de 16 ms");
            ReviewShots("Aldea", new (string, Vector3, Vector3)[]
            {
                ("1_inicio", new Vector3(0f, 2.2f, 62f), new Vector3(0f, 1.2f, 90f)),
                ("2_calle", new Vector3(6f, 3f, 104f), new Vector3(0f, 1.5f, 128f)),
                ("3_plaza", new Vector3(0f, 6f, 124f), new Vector3(0f, 1.5f, 150f)),
                ("4_tejados", new Vector3(20f, 5f, 156f), new Vector3(12f, 2.5f, 172f)),
            });

            // The escape: the ledge climbs onto the rooftop (the same probe as every obstacle), the roof runs north, and the drop takes him to the exit
            yield return FreshPlayer();
            ParkourObstacle ledge = null;
            // (2026-11-28: the street's cart house has a ledge too, since 2026-11-17; the escape's is the northernmost)
            foreach (ParkourObstacle o in Object.FindObjectsByType<ParkourObstacle>())
                if (o.Type == ParkourObstacleType.Ledge && o.transform.IsChildOf(village) && (ledge == null || o.transform.position.z > ledge.transform.position.z)) ledge = o;
            if (Check(ledge != null, $"Nivel 2: la repisa del tejado está en la huida ({ledge?.name})"))
            {
                bool climbed = false;
                _playerHealth.ActivateIFrames(30f);   // (a guard of the street reached him on the roof and his reaction read as a failed climb)
                yield return ObstacleCase(ledge, r => climbed = r);
                Check(climbed, "Nivel 2: la repisa sube al tejado y el jugador vuelve a moverse arriba");
            }
            yield return Teleport(new Vector3(12f, AldeaLevelBuilder.RoofHeight + OriginAboveFeet, AldeaLevelBuilder.RoofZ0 + 2f), 0f);
            yield return 0.3f;
            ChapterData[] original = director.Chapters;
            ChapterData copy = null;
            int next = director.NextPlayable(2);
            if (next < 0)
            {
                // Level 3 does not exist yet: the exit takes the player to a copy of this one (as Level1 does)
                copy = Object.Instantiate(director.Chapters[1]);
                var extended = (ChapterData[])original.Clone();
                next = 2;
                extended[next] = copy;
                director.Chapters = extended;
            }
            Keys(Key.W);
            for (float t = 0f; t < 10f && !LevelExit.Running; t += 0.1f) yield return 0.1f;
            Keys();
            for (float t = 0f; t < 10f && LevelExit.Running; t += 0.1f) yield return 0.1f;
            Check(director.Index == next && !_playerHealth.IsDead,
                  $"Nivel 2: la huida por el tejado lleva a la salida y al nivel siguiente, vivo ({director.Index + 1}, vida {_playerHealth.CurrentHealth})");
            director.Chapters = original;
            if (copy != null) Object.Destroy(copy);

            foreach (Enemy e in encounters) if (e != null) e.gameObject.SetActive(true);
            OpenGates(false);
            yield return BeginAt(0);
        }
    }
}
