using System.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Checkpoints (GDD §5.13 and §6, decision P52), on Viaje: walking into one makes it the respawn point and keeps
    /// the weapon held then; it activates once (walking in again with another weapon changes nothing); after a death
    /// the player reappears there with full health and that weapon, and so does Reiniciar desde checkpoint; one
    /// reached unarmed gives the player back unarmed even if he picked a weapon up afterwards.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator CheckpointsSection()
        {
            StoryDirector director = StoryDirector.Instance;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var weapons = _movement.GetComponent<WeaponHolder>();
            yield return WakeUp();
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData);
            var kanabo = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KanaboData);
            if (!Check(director != null && katana != null && kanabo != null, "Checkpoints: hay director, katana y kanabo")) yield break;
            Check(director.LastCheckpoint == "" && director.RespawnWeapon == director.Current.StartWeapon,
                  $"Checkpoints: al empezar el nivel no hay checkpoint y el arma de reaparición es la de inicio ({director.RespawnWeapon?.name})");

            Checkpoint first = TestCheckpoint("CP_Prueba", 4f);
            weapons.Equip(katana);
            yield return WalkInto(first);
            Check(director.LastCheckpoint == "CP_Prueba" && Flat(_movement.RespawnPoint - first.transform.position).magnitude < 0.1f &&
                  director.RespawnWeapon == katana,
                  $"Checkpoints: al entrar queda como punto de reaparición con la katana ({director.LastCheckpoint}, {director.RespawnWeapon?.name}; jugador en {_movement.transform.position}, checkpoint en {first.transform.position}, {Current?.GetType().Name}, bloqueado {GamePause.CinematicLock})");

            // Once per game: walking in again with the kanabo changes nothing
            yield return Teleport(first.transform.position - first.transform.forward * 3f + Vector3.up * OriginAboveFeet, first.transform.eulerAngles.y);
            weapons.Equip(kanabo);
            yield return WalkInto(first);
            Check(director.RespawnWeapon == katana, $"Checkpoints: se activa una sola vez (arma de reaparición {director.RespawnWeapon?.name})");

            // A death: back at the checkpoint with full health and the katana
            yield return AwayFrom(first, 6f);
            weapons.Equip(null);
            _playerHealth.InstantKill();
            yield return RetryAfterDeath();
            Check(AtCheckpoint(first) && weapons.CurrentWeapon == katana,
                  $"Checkpoints: tras morir reaparece en el checkpoint con la vida llena y la katana ({_movement.transform.position}, vida {_playerHealth.CurrentHealth}, arma {weapons.CurrentWeapon?.name})");

            // Reiniciar desde checkpoint: the same without dying
            yield return AwayFrom(first, 6f);
            _playerHealth.TakeDamage(30, _movement.transform.position);
            director.RestartChapter();
            yield return 0.5f;
            Check(AtCheckpoint(first) && weapons.CurrentWeapon == katana, $"Checkpoints: Reiniciar desde checkpoint vuelve al checkpoint con la katana ({_movement.transform.position})");

            // Reached unarmed, a weapon picked up afterwards is not kept
            // (since 2026-11-18 level 1 starts in the burning house: 4 m past the first checkpoint is beyond its wall, so the
            // second is set inside, back toward the start)
            yield return AwayFrom(first, -2.5f);
            Checkpoint bare = TestCheckpoint("CP_Desarmado", 1.5f);
            weapons.Equip(null);
            yield return WalkInto(bare);
            weapons.Equip(katana);
            _playerHealth.InstantKill();
            yield return RetryAfterDeath();
            Check(AtCheckpoint(bare) && weapons.CurrentWeapon == null && director.LastCheckpoint == "CP_Desarmado",
                  $"Checkpoints: activado desarmado, reaparece desarmado aunque luego tomara un arma (arma {weapons.CurrentWeapon?.name})");

            Object.Destroy(first.gameObject);
            Object.Destroy(bare.gameObject);
            yield return 0.5f;
        }

        /// <summary>A checkpoint <paramref name="ahead"/> m in front of the player, 2 m wide trigger on Ignore Raycast.</summary>
        private static Checkpoint TestCheckpoint(string id, float ahead)
        {
            Transform p = _movement.transform;
            var go = new GameObject(id) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            Vector3 at = p.position + p.forward * ahead;
            go.transform.SetPositionAndRotation(new Vector3(at.x, _movement.FeetY, at.z), Quaternion.Euler(0f, p.eulerAngles.y, 0f)); // at the feet: a roof above would fool a ray from the sky
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1f, 0f);
            box.size = new Vector3(2f, 2f, 1f);
            var checkpoint = go.AddComponent<Checkpoint>();
            checkpoint.Id = id;
            return checkpoint;
        }

        /// <summary>Walks forward (W) until the body is past <paramref name="c"/>.</summary>
        private static IEnumerator WalkInto(Checkpoint c)
        {
            Keys(Key.W);
            for (float t = 0f; t < 4f && Vector3.Dot(_movement.transform.position - c.transform.position, c.transform.forward) < 0.8f; t += 0.05f) yield return 0.05f;
            Keys();
            yield return 0.4f;
        }

        /// <summary>
        /// A new game wakes under the beam (PinnedStart, 2026-11-20), held: a step away from the start ends the hold (as a
        /// respawn does), then the body comes back. Sections that walk from level 1's start, run first, need it.
        /// </summary>
        private static IEnumerator WakeUp()
        {
            PinnedStart pin = Object.FindAnyObjectByType<PinnedStart>();
            Vector3 fromStart = pin != null ? Vector3.ProjectOnPlane(_movement.transform.position - pin.StartPoint, Vector3.up) : Vector3.one * 99f;
            if (fromStart.magnitude > 1.5f) yield break;
            // (it pins him once the chapter has begun: wait for it)
            for (float t = 0f; t < 4f && !GamePause.CinematicLock; t += 0.1f) yield return 0.1f;
            if (!GamePause.CinematicLock) yield break;
            Vector3 at = _movement.transform.position;
            Quaternion facing = _movement.transform.rotation;
            _movement.Teleport(at + _movement.transform.forward * 2f, facing);
            yield return 0.1f;
            // (the helper turns the camera with him: the look step left it elsewhere, and W walks where it looks)
            yield return Teleport(at, facing.eulerAngles.y);
            TutorialPrompt.Hide();
            yield return 0.2f;
        }

        private static IEnumerator AwayFrom(Checkpoint c, float metres)
        {
            Vector3 at = c.transform.position + c.transform.forward * metres;
            yield return Teleport(new Vector3(at.x, GroundY(at) + OriginAboveFeet, at.z), c.transform.eulerAngles.y);
        }

        private static bool AtCheckpoint(Checkpoint c) =>
            Flat(_movement.transform.position - c.transform.position).magnitude < 0.6f && !_playerHealth.IsDead &&
            _playerHealth.CurrentHealth == _playerHealth.MaxHealth;
    }
}
