using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The journey (P51, spec §9), run with -wwScene Assets/Scenes/Viaje.unity: Viaje is the active scene with the
    /// player, and the chapter's scenery comes in additively (the first chapter's, or -wwChapter's); the player starts at
    /// the chapter's ChapterStart; there is one sun across the loaded scenes and the fog is the chapter's state's; a
    /// death brings the player back to the chapter's start with full health and the chapter's weapon, and so does
    /// Reiniciar capítulo from the pause, without the death; the cinematic lock holds the player still.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Journey()
        {
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null && director.Current != null, "Viaje: hay un director con un capítulo en curso")) yield break;
            ChapterData chapter = director.Current;
            ChapterStart start = ChapterStart.Find(chapter.StartPoint);
            if (!Check(start != null, $"Viaje: existe el inicio del capítulo ({chapter.StartPoint})")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            var weapons = _movement.GetComponent<WeaponHolder>();

            Check(Flat(_movement.transform.position - start.transform.position).magnitude < 0.5f,
                  $"Viaje: el jugador aparece en {start.Id} ({_movement.transform.position} frente a {start.transform.position})");
            bool loaded = ScenesLoaded(chapter);
            Check(SceneManager.GetActiveScene().name == "Viaje" && loaded,
                  $"Viaje: la escena activa es {SceneManager.GetActiveScene().name} y las escenas del capítulo están cargadas ({string.Join(", ", chapter.Scenes)}: {loaded})");

            int suns = 0;
            foreach (Light l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional && l.isActiveAndEnabled) suns++;
            Check(suns == 1, $"Viaje: hay un solo sol entre las escenas cargadas ({suns})");
            float fog = chapter.State != null ? chapter.State.FogDensity : -1f;
            Check(Mathf.Abs(RenderSettings.fogDensity - fog) < 0.0001f, $"Viaje: la niebla es la del estado del capítulo ({RenderSettings.fogDensity} = {fog})");

            // A death: back at the chapter's start with full health and its weapon
            yield return AwayFromStart(start, weapons);
            _playerHealth.InstantKill();
            yield return RetryAfterDeath();
            Check(AtChapterStart(start, weapons, chapter), $"Viaje: tras morir y REINTENTAR el jugador está en el inicio del capítulo con vida llena y su arma ({Where(weapons)})");

            // Reiniciar capítulo from the pause: the same, without dying
            yield return AwayFromStart(start, weapons);
            _playerHealth.TakeDamage(30, _movement.transform.position);
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            if (Check(pause != null, "Viaje: hay menú de pausa"))
            {
                pause.Open();
                yield return Realtime(0.2f);
                Text label = pause.GetComponentsInChildren<Button>(true)[1].GetComponentInChildren<Text>(true);
                Check(label != null && label.text == "Reiniciar desde checkpoint", $"Viaje: la pausa ofrece \"{label?.text}\"");
                SceneFlow.RestartLevel();
                yield return Realtime(0.5f);
                Check(!GamePause.IsPaused && AtChapterStart(start, weapons, chapter) && ScenesLoaded(chapter),
                      $"Viaje: Reiniciar capítulo vuelve al inicio sin recargar, con vida llena y su arma ({Where(weapons)})");
            }

            // The cinematic lock holds the player
            yield return 0.5f;
            Vector3 from = _movement.transform.position;
            GamePause.CinematicLock = true;
            Keys(Key.W);
            yield return 1f;
            float locked = Flat(_movement.transform.position - from).magnitude;
            GamePause.CinematicLock = false;
            yield return 1f;
            float free = Flat(_movement.transform.position - from).magnitude - locked;
            Keys();
            Check(locked < 0.1f && free > 0.5f, $"Viaje: con el bloqueo cinemático W no mueve al jugador ({locked:F2} m); sin él, sí ({free:F2} m)");

            director.RestartChapter();
            yield return 0.5f;
        }

        /// <summary>Every scenery scene of <paramref name="chapter"/> is loaded.</summary>
        private static bool ScenesLoaded(ChapterData chapter) =>
            System.Array.TrueForAll(chapter.Scenes, scene => SceneManager.GetSceneByName(scene).isLoaded);

        /// <summary>Walks the player 6 m off the chapter's start and leaves him unarmed.</summary>
        private static IEnumerator AwayFromStart(ChapterStart start, WeaponHolder weapons)
        {
            Vector3 at = start.transform.position + start.transform.forward * 6f;
            yield return Teleport(new Vector3(at.x, GroundY(at) + OriginAboveFeet, at.z), start.transform.eulerAngles.y);
            weapons.Equip(null);
        }

        private static bool AtChapterStart(ChapterStart start, WeaponHolder weapons, ChapterData chapter) =>
            Flat(_movement.transform.position - start.transform.position).magnitude < 0.5f &&
            _playerHealth.CurrentHealth == _playerHealth.MaxHealth && weapons.CurrentWeapon == chapter.StartWeapon;

        private static string Where(WeaponHolder weapons) =>
            $"en {_movement.transform.position}, vida {_playerHealth.CurrentHealth}/{_playerHealth.MaxHealth}, arma {(weapons.CurrentWeapon != null ? weapons.CurrentWeapon.name : "ninguna")}";
    }
}
