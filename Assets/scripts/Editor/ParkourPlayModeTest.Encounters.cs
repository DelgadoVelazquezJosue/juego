using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Mandatory encounters (decision P54): an EncounterGate keeps its barriers up while any of its enemies lives, so the
    /// way out of an encounter cannot be jumped or run past; the last one falling (a blow or a fatal fall) opens it for
    /// good. The entrance stays open and a player's death does not reset it. On the test pad, with a wall across it and
    /// two still guards behind it.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator EncountersSection()
        {
            _playerHealth = _movement.GetComponent<HealthSystem>();
            GameObject pad = GameObject.Find("Zona_Pruebas");
            _padZone = pad != null ? pad.GetComponent<EnemyZone>() : null;
            KillZone fall = Object.FindObjectsByType<KillZone>().FirstOrDefault();
            if (!Check(_padZone != null && fall != null, "Encuentros (P54): están la pista de pruebas y una zona de caída mortal")) yield break;

            yield return ClearEnemies();
            yield return FreshPlayer();
            Vector3 start = Body(Pad(0f, -8f));
            yield return Teleport(start, 0f);
            Vector3 ahead = Flat(_movement.transform.forward).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            float wallAt = 6f;

            // A wall across the whole pad, 4 m high, and two guards behind it, still (the gate is what is tested)
            var root = new GameObject("Prueba_Encuentro");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Barrera";
            wall.transform.SetParent(root.transform);
            wall.transform.position = Pad(0f, -8f) + ahead * wallAt + Vector3.up * 2f;
            wall.transform.rotation = Quaternion.LookRotation(ahead);
            wall.transform.localScale = new Vector3(ParkourTestCircuitBuilder.PadWidth + 4f, 4f, 0.6f);
            var noticeObject = new GameObject("Aviso");
            noticeObject.transform.SetParent(root.transform);
            noticeObject.transform.position = wall.transform.position - ahead * 2f;
            noticeObject.AddComponent<BoxCollider>().isTrigger = true;
            var notice = noticeObject.AddComponent<TutorialZone>();
            notice.Text = "Derrota a los guardias";
            Enemy first = SpawnEnemy(EnemySetup.LightPrefab, Pad(0f, -8f) + ahead * (wallAt + 5f) - side * 4f, 180f, _padZone);
            Enemy last = SpawnEnemy(EnemySetup.LightPrefab, Pad(0f, -8f) + ahead * (wallAt + 5f) + side * 4f, 180f, _padZone);
            first.enabled = false;
            last.enabled = false;
            var gate = root.AddComponent<EncounterGate>();
            gate.Configure(new[] { first, last }, new[] { wall }, notice);
            yield return 0.2f;

            int obstacle = LayerMask.NameToLayer("Obstacle");
            var barriers = Object.FindObjectsByType<EncounterGate>()
                .SelectMany(g => g.Barriers).Where(b => b != null).ToList();
            Check(barriers.Count > 0 && barriers.All(b => b.layer != obstacle),
                  $"Encuentros: ninguna barrera está en la capa Obstacle (el parkour no la escala; {barriers.Count} barreras)");

            // With both alive: sprinting and jumping at it does not get through
            yield return SprintAt(ahead, jump: true, 3f);
            float past = Vector3.Dot(_movement.transform.position - start, ahead);
            Check(wall.activeSelf && past < wallAt, $"Encuentros: con los guardias vivos, sprint y salto contra la barrera no la cruzan ({past:F2} m de {wallAt} m)");

            // One falls: still closed
            first.Health.InstantKill();
            yield return 0.3f;
            Check(wall.activeSelf && !gate.Cleared && notice.gameObject.activeSelf, "Encuentros: matar a uno deja la salida cerrada y el aviso puesto");

            // The player dies with the way out closed: it reappears with the gate as it was and nothing closes the way back
            _playerHealth.InstantKill();
            for (float t = 0f; t < PlayerDeadState.RespawnDelay + 3f && (_playerHealth.IsDead || Current == _movement.DeadState); t += 0.1f)
                yield return 0.1f;
            yield return FreshPlayer();
            int closedParts = root.GetComponentsInChildren<Collider>().Count(c => !c.isTrigger);
            Check(wall.activeSelf && !gate.Cleared && !last.IsDead && closedParts == 1,
                  $"Encuentros: tras morir y reaparecer la salida sigue cerrada y solo la barrera bloquea ({closedParts} partes sólidas)");

            // The last one falls into a fatal fall: the gate opens, the notice goes
            Vector3 drop = fall.GetComponent<Collider>().bounds.center;
            // Off the NavMesh, as a body knocked over an edge (the agent would put it back on the mesh)
            var agent = last.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            last.transform.position = drop;
            Physics.SyncTransforms();
            for (float t = 0f; t < 1.5f && !last.IsDead; t += 0.05f) yield return 0.05f;
            yield return 0.2f;
            Check(last.IsDead && gate.Cleared && !wall.activeSelf && !notice.gameObject.activeSelf,
                  $"Encuentros: el último guardia cae a una zona mortal y la salida se abre (muerto {last.IsDead}, abierta {gate.Cleared}, aviso {notice.gameObject.activeSelf})");

            // Open: the same run gets through
            yield return Teleport(start, 0f);
            yield return SprintAt(ahead, jump: false, 2.5f);
            past = Vector3.Dot(_movement.transform.position - start, ahead);
            Check(past > wallAt + 1f, $"Encuentros: abierta, se cruza ({past:F2} m, la barrera estaba a {wallAt} m)");

            Object.Destroy(root);
            yield return ClearEnemies();
            yield return FreshPlayer();
        }

        /// <summary>
        /// Puts every encounter gate aside (sections that set the enemies aside, alive, and walk the routes): its barriers
        /// off and its polling stopped. False puts them back as their enemies say.
        /// </summary>
        private static void OpenGates(bool open)
        {
            foreach (EncounterGate gate in Object.FindObjectsByType<EncounterGate>())
            {
                gate.enabled = !open;
                foreach (GameObject barrier in gate.Barriers)
                    if (barrier != null) barrier.SetActive(!open && !gate.Cleared);
                // (its notice too: open, it would cover the obstacle's own hint behind it)
                foreach (TutorialZone notice in gate.GetComponentsInChildren<TutorialZone>(true))
                    notice.gameObject.SetActive(!open && !gate.Cleared);
            }
            Physics.SyncTransforms();
        }

        /// <summary>Sprints forward (W + Shift) for <paramref name="seconds"/>, jumping every 0.6 s if asked.</summary>
        private static IEnumerator SprintAt(Vector3 direction, bool jump, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f)
            {
                bool tap = jump && t > 0.8f && Mathf.Repeat(t, 0.6f) < 0.05f;
                if (tap) Keys(Key.W, Key.LeftShift, Key.Space);
                else Keys(Key.W, Key.LeftShift);
                yield return 0.05f;
            }
            Keys();
            yield return 0.4f;
        }
    }
}
