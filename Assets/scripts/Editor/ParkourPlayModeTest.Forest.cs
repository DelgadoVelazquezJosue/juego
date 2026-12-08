using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The forest level (decision P45), run with -wwScene Assets/Scenes/Viaje.unity (since P51 the forest is a scenery
    /// scene Viaje loads; its entrance is chapter 2's start): the player appears on the
    /// ground; walks the path to the clearing without getting stuck; no decoration stands where an obstacle is
    /// approached or landed after; the lake's shore stops a body walking into the water; the clearing's enemies
    /// stand on the NavMesh and one reaches the player; falling out of the level kills and the player reappears at
    /// the start; and the render cost of a look over the clearing and the lake. Review
    /// images from four cameras in Logs/Forest.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Forest()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            Transform root = GameObject.Find(ForestLevelBuilder.RootName)?.transform;
            if (!Check(root != null, "El bosque está construido (raíz Bosque)")) yield break;
            Vector3 spawn = _movement.RespawnPoint;
            Check(_movement.IsGrounded && Current == _movement.IdleState && Vector3.Distance(_movement.transform.position, spawn) < 1f,
                  $"El jugador aparece en el suelo en la entrada del bosque ({_movement.transform.position})");

            var enemies = new List<GameObject>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>()) if (e.gameObject.activeSelf) { enemies.Add(e.gameObject); e.gameObject.SetActive(false); }

            // The path to the clearing, segment by segment
            Transform route = root.Find(ForestLevelBuilder.RouteName);
            int segments = 0, walked = 0;
            string stuck = "";
            for (int i = 0; route != null && i < route.childCount - 1; i++)
            {
                Vector3 a = route.GetChild(i).position, b = route.GetChild(i + 1).position;
                // P54: through the obstacles with their keys (they can no longer be walked around)
                string action = RouteAction(route.GetChild(i).name);
                if (action != null)
                {
                    var failed = new List<string>();
                    OpenGates(true);
                    StretchPrompts = false;
                    yield return Stretch(a, b, action, failed);
                    StretchPrompts = true;
                    segments++;
                    if (failed.Count == 0) walked++;
                    else stuck += $"{route.GetChild(i).name}: {string.Join("; ", failed)} ";
                    continue;
                }
                Vector3 dir = b - a;
                dir.y = 0f;
                yield return Teleport(new Vector3(a.x, _movement.transform.position.y, a.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                yield return Teleport(new Vector3(a.x, GroundY(a) + OriginAboveFeet, a.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                Keys(Key.W);
                float length = dir.magnitude;
                for (float t = 0f; t < length / 3f + 2f && Flat(_movement.transform.position - a).magnitude < length - 0.8f; t += 0.05f) yield return 0.05f;
                Keys();
                segments++;
                float done = Vector3.Dot(Flat(_movement.transform.position - a), dir.normalized) / length;
                if (done >= 0.7f) walked++;
                else stuck += $"{route.GetChild(i).name} ({done:P0}) ";
                yield return 0.3f;
            }
            Check(segments >= 2 && walked == segments, $"Se recorre el sendero hasta el claro sin atascarse ({walked}/{segments} tramos) {stuck}");

            // Nothing but the floor where an obstacle is approached and landed after
            int blocked = 0;
            string blockers = "";
            foreach (ParkourObstacle o in root.GetComponentsInChildren<ParkourObstacle>())
            {
                if (o.Type == ParkourObstacleType.Combined) continue;
                Vector3 f = Flat(o.transform.forward).normalized, r = Vector3.Cross(Vector3.up, f);
                ParkourObstacleSpec spec = ParkourStandard.Spec(o.Type);
                float depth = 0f;
                foreach (Collider c in o.GetComponentsInChildren<Collider>()) depth = Mathf.Max(depth, Vector3.Dot(c.bounds.max - o.transform.position, f));
                Quaternion rot = Quaternion.LookRotation(f);
                Vector3 half = new Vector3(spec.Width * 0.5f, 0.85f, 0.75f);
                Vector3 before = o.transform.position - f * 0.85f + Vector3.up * 1.15f;
                Vector3 after = o.transform.position + f * (depth + 1.1f) + Vector3.up * 1.15f;
                foreach (Vector3 zone in new[] { before, after })
                    foreach (Collider c in Physics.OverlapBox(zone, half, rot, ~LayerMask.GetMask("Player", "Enemy", "Ignore Raycast"), QueryTriggerInteraction.Ignore))
                    {
                        if (c.GetComponentInParent<ParkourObstacle>() == o || c.transform.IsChildOf(root.Find(ForestLevelBuilder.GroundName))) continue;
                        blocked++;
                        blockers += $"{c.name} junto a {o.name}; ";
                    }
            }
            Check(blocked == 0, $"Ninguna decoración invade la llegada ni el aterrizaje de un obstáculo ({blocked}) {blockers}");

            // The shore: walking into the lake stops at the edge, on dry ground
            Transform lake = root.Find(ForestLevelBuilder.LakeName);
            if (Check(lake != null, "El bosque tiene su lago"))
            {
                Vector3 c = lake.position;
                Vector3 from = new Vector3(c.x - ForestLevelBuilder.LakeRadiusX - 5f, 0f, c.z);
                yield return Teleport(new Vector3(from.x, GroundY(from) + OriginAboveFeet, from.z), 90f);
                Keys(Key.W);
                yield return 4f;
                Keys();
                yield return 0.5f;
                float inside = _movement.transform.position.x - (c.x - ForestLevelBuilder.LakeRadiusX);
                Check(inside < 0.5f && _movement.FeetY > ForestLevelBuilder.WaterLevel + 0.1f && _movement.IsGrounded,
                      $"La orilla detiene al jugador antes del agua (a {inside:F2} m del borde, pies a {_movement.FeetY:F2} m)");
            }

            foreach (GameObject e in enemies) if (e != null) e.SetActive(true);
            yield return 0.5f;

            // The clearing's enemies stand on the NavMesh, and one comes to the player
            var placed = new List<Enemy>(Object.FindObjectsByType<Enemy>());
            int onMesh = 0;
            foreach (Enemy e in placed) if (NavMesh.SamplePosition(e.transform.position, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)) onMesh++;
            Check(placed.Count >= 3 && onMesh == placed.Count, $"Los enemigos del claro están sobre el NavMesh ({onMesh}/{placed.Count})");
            Transform clearing = root.Find(ForestLevelBuilder.ClearingName);
            if (clearing != null)
            {
                Vector3 at = clearing.position + new Vector3(0f, 0f, -9f);
                _playerHealth.ActivateIFrames(20f);
                yield return Teleport(new Vector3(at.x, GroundY(at) + OriginAboveFeet, at.z), 0f);
                float nearest = float.MaxValue;
                for (float t = 0f; t < 10f && nearest > 2.2f; t += 0.1f)
                {
                    foreach (Enemy e in placed) if (e != null && !e.Health.IsDead) nearest = Mathf.Min(nearest, Flat(e.transform.position - _movement.transform.position).magnitude);
                    if (_playerHealth.CurrentHealth < 50) _playerHealth.Revive();
                    yield return 0.1f;
                }
                Check(nearest <= 2.2f, $"Un enemigo del claro llega hasta el jugador por el NavMesh (a {nearest:F2} m)");
            }

            // Out of the level: the fall kills and the player reappears at the start
            foreach (Enemy e in placed) if (e != null) e.gameObject.SetActive(false);
            yield return FreshPlayer();
            // P52: the player respawns at the last checkpoint reached (the torii's N1_CP2 in level 1), or at the entrance
            Vector3 respawn = _movement.RespawnPoint;
            yield return Teleport(new Vector3(ForestLevelBuilder.HalfWidth + 20f, 2f, 0f), 0f);
            for (float t = 0f; t < 6f && !Visited.Contains(_movement.DeadState); t += 0.1f) yield return 0.1f;
            // P53: in the journey the death screen waits for REINTENTAR (the test area still respawns by itself)
            yield return RetryAfterDeath();
            for (float t = 0f; t < 2f && Current != _movement.IdleState; t += 0.1f) yield return 0.1f;
            Check(Flat(_movement.transform.position - respawn).magnitude < 1f && _playerHealth.CurrentHealth == _playerHealth.MaxHealth,
                  $"Caer fuera del bosque mata y el jugador reaparece en su punto de reaparición ({_movement.transform.position}, esperado {respawn}, vida {_playerHealth.CurrentHealth}/{_playerHealth.MaxHealth})");
            foreach (Enemy e in placed) if (e != null) e.gameObject.SetActive(true);

            // Cost: a look over the clearing and the lake
            if (clearing != null)
            {
                Vector3 at = clearing.position + new Vector3(-6f, 0f, -8f);
                yield return Teleport(new Vector3(at.x, GroundY(at) + OriginAboveFeet, at.z), 60f);
                foreach (Enemy e in placed) if (e != null) e.gameObject.SetActive(false);
                yield return 1f;
                Camera cam = Camera.main;
                // The integrated GPU's speed changes from run to run: ViewCost takes it out
                FrameCost frame = ViewCost(cam);
                Debug.Log($"{Tag} INFO  Bosque: render del claro y el lago a 1920×1080, {frame} por cuadro con postproceso (Editor en batch, orientativo)");
                // What each part costs, paired (PartCost): the sun's shadows, the vegetation and the water
                Transform vegetation = root.Find("Vegetacion"), water = lake != null ? lake.Find("Agua") : null;
                Debug.Log($"{Tag} INFO  Bosque, costo por parte: sombras del sol {ShadowCost(cam):F2} ms, vegetación {PartCost(cam, vegetation?.gameObject):F2} ms, agua {PartCost(cam, water?.gameObject):F2} ms");
                Check(frame.Under(16.7f), $"El bosque cabe en un cuadro de 60 fps en esta máquina ({frame} de render a 1920×1080)");
                ForestShots();
                foreach (Enemy e in placed) if (e != null) e.gameObject.SetActive(true);
            }
        }

        /// <summary>Four review images of the level (entrance, path, clearing, lake) from the game camera, with its post-processing.</summary>
        private static void ForestShots()
        {
            Vector3 lake = ForestLevelBuilder.LakeCenter, clearing = ForestLevelBuilder.ClearingCenter;
            ReviewShots("Forest", new (string, Vector3, Vector3)[]
            {
                ("1_entrada", new Vector3(0f, 1.8f, -58f), new Vector3(0f, 1.2f, -30f)),
                ("2_sendero", new Vector3(4.5f, 2.2f, -40f), new Vector3(0f, 1f, -14f)),
                ("3_claro", new Vector3(-9f, 2.4f, 4f), clearing + new Vector3(3f, 1.5f, 10f)),
                ("4_lago", clearing + new Vector3(12f, 1.8f, -10f), lake + new Vector3(0f, 0f, 6f)),
            });
        }

        /// <summary>Renders the main camera from each (name, from, to) to Logs/<paramref name="folder"/>/name.png (1600 × 900) for review.</summary>
        private static void ReviewShots(string folder, (string name, Vector3 from, Vector3 to)[] shots)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Directory.CreateDirectory($"Logs/{folder}");
            Vector3 p0 = cam.transform.position;
            Quaternion r0 = cam.transform.rotation;
            const int w = 1600, h = 900;
            foreach ((string name, Vector3 from, Vector3 to) in shots)
            {
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = null;
                cam.targetTexture = null;
                File.WriteAllBytes($"Logs/{folder}/{name}.png", shot.EncodeToPNG());
                Object.DestroyImmediate(shot);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            cam.transform.SetPositionAndRotation(p0, r0);
            Debug.Log($"{Tag} INFO  Imágenes de revisión: Logs/{folder}");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Height of the floor (the level's ground or what stands on it) under <paramref name="p"/>.</summary>
        private static float GroundY(Vector3 p)
        {
            return Physics.Raycast(new Vector3(p.x, 50f, p.z), Vector3.down, out RaycastHit hit, 100f, LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore)
                ? hit.point.y : 0f;
        }
    }
}
