using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The campaign's progress and the main menu's Capítulos (P58), with the test's own file: what is recorded is read
    /// back and only ever grows, a damaged file is no progress, deleting the saved game (the credits) keeps it; Capítulos is
    /// off before the campaign was finished and on after; it shows each level completed or locked, a locked one cannot be
    /// chosen, Escape goes back; and a completed level starts from its beginning with the progress untouched. It leaves the
    /// scene (in the chosen level).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator ProgressSection()
        {
            string[] files = CampaignSetup.LevelFiles;
            CampaignProgress.Delete();
            CampaignProgress.MarkCompleted(files[0], false);
            CampaignProgress.MarkCompleted(files[0], false);
            CampaignProgress.Data read = CampaignProgress.Load();
            Check(read.Completed.Count == 1 && read.Completed[0] == files[0] && !read.CampaignDone && CampaignProgress.IsCompleted(files[0]) && !CampaignProgress.IsCompleted(files[1]),
                  $"Progreso: un nivel pasado queda completado una sola vez y la campaña sigue sin terminar ({string.Join(", ", read.Completed)}; {read.CampaignDone})");
            File.WriteAllText(CampaignProgress.FilePath, "{basura");
            bool threw = false;
            try { read = CampaignProgress.Load(); } catch (System.Exception) { threw = true; }
            Check(!threw && read.Completed.Count == 0 && !read.CampaignDone, "Progreso: un archivo dañado cuenta como sin progreso, sin excepciones");

            // Before the campaign is finished, Capítulos is off
            CampaignProgress.Delete();
            CampaignProgress.MarkCompleted(files[0], false);
            yield return OpenMainMenu();
            Button chapters = MenuEntry("Capítulos");
            Check(chapters != null && !chapters.interactable, "Capítulos: apagada mientras la campaña no está terminada");

            // Finished (here with the last level still missing, to see a locked row); the saved game deleted by the credits
            // leaves it as it was
            CampaignProgress.MarkCompleted(files[1], true);
            SaveGame.Write(new SaveGame.Data { Level = 1 });
            SaveGame.Delete();
            Check(CampaignProgress.CampaignDone && CampaignProgress.IsCompleted(files[1]), "Progreso: borrar la partida guardada (los créditos) no borra el progreso");
            yield return OpenMainMenu();
            chapters = MenuEntry("Capítulos");
            if (!Check(chapters != null && chapters.interactable, "Capítulos: encendida con la campaña terminada")) yield break;
            chapters.onClick.Invoke();
            yield return Realtime(0.3f);
            ChapterSelectPanel panel = Object.FindAnyObjectByType<ChapterSelectPanel>();
            if (!Check(panel != null && panel.IsOpen, "Capítulos: abre su lista")) yield break;
            Button[] rows = RowButtons(panel, files.Length);
            string states = "";
            bool shown = rows != null;
            for (int i = 0; rows != null && i < files.Length; i++)
            {
                bool done = i < 2;
                Text state = panel.transform.Find("Valor_Estado_" + files[i])?.GetComponent<Text>();
                states += $"{rows[i].GetComponentInChildren<Text>().text}: {state?.text} ({(rows[i].interactable ? "se elige" : "no se elige")}); ";
                shown &= rows[i].interactable == done && state != null && state.text == (done ? ChapterSelectPanel.CompletedText : ChapterSelectPanel.LockedText) &&
                         rows[i].GetComponentInChildren<Text>().text.StartsWith($"Nivel {i + 1}: ");
            }
            Check(shown && Selected().StartsWith("Nivel 1"), $"Capítulos: cada nivel con su estado, los bloqueados no se eligen y el primero queda seleccionado ({states}{Selected()})");
            yield return Legibility(panel.GetComponentInParent<Canvas>(), "menu_capitulos");
            yield return PointerReaches(panel.GetComponentInParent<Canvas>(), "menu_capitulos");
            yield return TapReal(Key.Escape);
            Check(!panel.IsOpen && Selected() == "Capítulos", $"Capítulos: ESC vuelve al menú ({Selected()})");

            // A completed level starts from its beginning; the progress stays
            chapters.onClick.Invoke();
            yield return Realtime(0.3f);
            if (rows == null) yield break;
            rows[1].onClick.Invoke();
            for (double end = EditorTime() + 20d; EditorTime() < end && (Player.Instance == null || StoryDirector.Instance == null || StoryDirector.Instance.Busy || StoryDirector.Instance.Current == null); ) yield return Realtime(0.1f);
            yield return 1.5f;
            RefreshPlayer();
            StoryDirector director = StoryDirector.Instance;
            ChapterStart start = director != null && director.Current != null ? ChapterStart.Find(director.Current.StartPoint) : null;
            read = CampaignProgress.Load();
            Check(director != null && director.Index == 1 && director.Current != null && director.Current.name == files[1] && start != null &&
                  Flat(_movement.transform.position - start.transform.position).magnitude < 0.6f,
                  $"Capítulos: el nivel elegido empieza desde su inicio (nivel {director?.Index}, {director?.Current?.name}, {_movement.transform.position})");
            Check(read.CampaignDone && read.Completed.Count == 2, $"Capítulos: rejugar un nivel no cambia el progreso ({string.Join(", ", read.Completed)}; {read.CampaignDone})");
            SaveGame.Delete();
            CampaignProgress.Delete();
        }

        private static IEnumerator OpenMainMenu()
        {
            SceneManager.LoadScene(SceneFlow.MainMenu);
            for (double end = EditorTime() + 10d; EditorTime() < end && (SceneManager.GetActiveScene().name != SceneFlow.MainMenu || Object.FindAnyObjectByType<MainMenu>() == null); ) yield return Realtime(0.1f);
            yield return SkipSplash();
        }

        /// <summary>The level rows of Capítulos, in order (null if they are not all there).</summary>
        private static Button[] RowButtons(ChapterSelectPanel panel, int count)
        {
            var rows = new Button[count];
            int n = 0;
            foreach (Button b in panel.GetComponentsInChildren<Button>(true))
                if (b.name.StartsWith("Nivel ") && n < count) rows[n++] = b;
            return n == count ? rows : null;
        }
    }
}
