using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The GDD's campaign in the journey (decision P52), run on Viaje: the director plays the three levels of the GDD
    /// (each with its scenes and its start; none is Dorian's dojo); a LevelExit at the end of a level saves the next
    /// one, fades and begins it with the player at its start, alive even if he died in the middle of the fade (Review
    /// Focus 1); after the last level the credits roll and Escape takes them back to the main menu with the time
    /// running and no saved game. While only one level is playable, the next level is a copy of the current one.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator LevelsSection()
        {
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null && director.Current != null, "Niveles: hay un director con un nivel en curso")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            ChapterData[] levels = director.Chapters;
            bool shaped = levels.Length == 3 && System.Array.TrueForAll(levels, l => l != null && l.Scenes.Length > 0 && !string.IsNullOrEmpty(l.StartPoint)) &&
                          !System.Array.Exists(levels, l => l != null && System.Array.IndexOf(l.Scenes, "Dojo") >= 0);
            Check(shaped, $"Niveles: el director tiene los 3 niveles del GDD con sus escenas e inicios y sin el dojo " +
                          $"({string.Join(", ", System.Array.ConvertAll(levels, l => l != null ? $"{l.name} [{string.Join("+", l.Scenes)}] {l.StartPoint}" : "null"))})");
            Check(director.Index == director.NextPlayable(0), $"Niveles: el viaje empieza en el primer nivel jugable ({director.Index})");

            // The next level: a copy of this one while the others have no scenes yet (it keeps the same scenery loaded)
            int current = director.Index;
            int next = director.NextPlayable(current + 1);
            ChapterData[] original = director.Chapters;
            ChapterData copy = null;
            if (next < 0)
            {
                copy = Object.Instantiate(director.Current);
                copy.name = director.Current.name + "_Siguiente";
                var extended = (ChapterData[])original.Clone();
                next = current + 1 < extended.Length ? current + 1 : extended.Length - 1;
                extended[next] = copy;
                director.Chapters = extended;
            }
            // The next level's start is looked up once its scenes are loaded (after the exit), not before
            ChapterStart nextStart = null;

            // Into the exit; a death in the middle of the fade (Review Focus 1)
            SaveGame.PathOverride = "Logs/partida_prueba.json";
            SaveGame.Delete();
            LevelExit exit = PlaceExit(current);
            float halfway = -1f;
            for (float t = 0f; t < 3f && halfway < 0f; t += 0.02f)
            {
                if (ScreenFade.Alpha > 0.4f) halfway = t;
                yield return 0.02f;
            }
            if (halfway >= 0f) _playerHealth.InstantKill();
            for (float t = 0f; t < 12f && LevelExit.Running; t += 0.1f) yield return 0.1f;
            yield return 0.5f;
            nextStart = ChapterStart.Find(director.Chapters[next].StartPoint);
            SaveGame.Data saved = SaveGame.Load();
            Check(halfway >= 0f && !LevelExit.Running && director.Index == next && !_playerHealth.IsDead && _playerHealth.CurrentHealth == _playerHealth.MaxHealth &&
                  nextStart != null && Flat(_movement.transform.position - nextStart.transform.position).magnitude < 0.6f,
                  $"Niveles: la salida lleva al nivel {next + 1} vivo en su inicio aunque muera en mitad del fundido (fundido a medias {halfway:F2} s, nivel {director.Index + 1}, " +
                  $"vida {_playerHealth.CurrentHealth}, en {_movement.transform.position})");
            Check(saved != null && saved.Level == next && string.IsNullOrEmpty(saved.Checkpoint), $"Niveles: la partida queda guardada en el nivel {next + 1} ({saved?.Level})");
            Check(ScreenFade.Alpha < 0.01f && !GamePause.CinematicLock, $"Niveles: el fundido termina claro y el jugador libre ({ScreenFade.Alpha:F2})");
            yield return 3.5f; // the death's own respawn must not take him back
            Check(director.Index == next && nextStart != null && Flat(_movement.transform.position - nextStart.transform.position).magnitude < 0.6f && !_playerHealth.IsDead,
                  $"Niveles: 3.5 s después sigue en el nivel {next + 1} ({_movement.transform.position})");
            Check(DeathScreen.Instance == null || (!DeathScreen.Instance.Showing && !DeathScreen.Blocking),
                  "Niveles: tras morir en mitad del fundido no queda la pantalla de muerte (P53)");
            Object.Destroy(exit.gameObject);
            if (copy != null)
            {
                director.Chapters = original;
                director.BeginChapter(current, true);
                Object.Destroy(copy);
                yield return 0.5f;
            }

            // The last playable level: its exit rolls the credits, and Escape goes back to the menu with the time running
            // and no saved game
            int last = current;
            for (int i = director.NextPlayable(current + 1); i >= 0; i = director.NextPlayable(i + 1)) last = i;
            if (last != director.Index) yield return BeginAt(last);
            exit = PlaceExit(last);
            for (float t = 0f; t < 6f && !EndCredits.Showing; t += 0.1f) yield return 0.1f;
            Check(EndCredits.Showing && !GamePause.IsPaused, "Niveles: tras el último nivel aparecen los créditos");
            yield return Realtime(1f);
            yield return TapReal(Key.Escape);
            for (double end = EditorTime() + 10d; EditorTime() < end && SceneManager.GetActiveScene().name != SceneFlow.MainMenu; ) yield return Realtime(0.1f);
            Check(SceneManager.GetActiveScene().name == SceneFlow.MainMenu && Mathf.Approximately(Time.timeScale, 1f) && !GamePause.IsPaused && !SaveGame.Exists,
                  $"Niveles: Escape en los créditos vuelve al menú ({SceneManager.GetActiveScene().name}) con el tiempo en marcha ({Time.timeScale}) y sin partida ({SaveGame.Exists})");
            // P58: the credits delete the saved game, never the progress: the last level and the campaign stay finished
            CampaignProgress.Data progress = CampaignProgress.Load();
            yield return SkipSplash();
            UnityEngine.UI.Button chaptersEntry = MenuEntry("Capítulos");
            Check(progress.CampaignDone && progress.Completed.Contains(CampaignSetup.LevelFiles[CampaignSetup.LevelFiles.Length - 1]) &&
                  chaptersEntry != null && chaptersEntry.interactable,
                  $"Niveles: pasar el último nivel deja la campaña terminada y Capítulos encendida (terminados: {string.Join(", ", progress.Completed)}; campaña {progress.CampaignDone})");
            SaveGame.PathOverride = null;
        }

        /// <summary>A LevelExit for level <paramref name="level"/> around the player (he is inside it at once).</summary>
        private static LevelExit PlaceExit(int level)
        {
            var go = new GameObject("Salida_Prueba");
            go.SetActive(false);
            go.transform.position = _movement.transform.position;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3f, 3f, 3f);
            var exit = go.AddComponent<LevelExit>();
            exit.Level = level;
            go.SetActive(true);
            return exit;
        }
    }
}
