using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The save (GDD §26, decision P52), with the test's own file (SaveGame.PathOverride, set for the whole run): what is
    /// written is read back; a damaged or empty file counts as no game and throws nothing; on Viaje a checkpoint writes
    /// the level, the checkpoint and the weapon; and from the main menu Continuar (on only with a game) resumes the saved
    /// level with its weapon, at the level's start when the saved checkpoint no longer exists; the enemies defeated stay
    /// defeated after a death, the menu and Continuar (P59). It leaves the scene.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator SaveSection()
        {
            SaveGame.Write(new SaveGame.Data { Level = 2, Checkpoint = "CP_X", Weapon = "kanabo" });
            SaveGame.Data back = SaveGame.Load();
            Check(SaveGame.Exists && back != null && back.Level == 2 && back.Checkpoint == "CP_X" && back.Weapon == "kanabo",
                  $"Guardado: lo escrito se lee igual ({back?.Level}, {back?.Checkpoint}, {back?.Weapon})");
            foreach (string bad in new[] { "{basura", "" })
            {
                File.WriteAllText(SaveGame.FilePath, bad);
                SaveGame.Data read = null;
                bool threw = false;
                try { read = SaveGame.Load(); } catch (System.Exception) { threw = true; }
                Check(!threw && read == null && !SaveGame.Exists, $"Guardado: un archivo {(bad == "" ? "vacío" : "dañado")} cuenta como sin partida, sin excepciones");
            }
            SaveGame.Delete();

            StoryDirector director = StoryDirector.Instance;
            if (director != null)
            {
                // From the level's start, whatever the previous section left (Checkpoints ends 8 m up the path, where the
                // parkour route stops a walk)
                director.BeginChapter(director.Index, true);
                yield return 1f;
                var weapons = _movement.GetComponent<WeaponHolder>();
                weapons.Equip(AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.KatanaData));
                Checkpoint cp = TestCheckpoint("CP_Guardado", 4f);
                // Reached through the director, as its trigger does (the section Checkpoints walks into one): since the first
                // level starts pinned in the fallen house, 4 m ahead of the start is rubble (2026-11-27)
                director.ReachCheckpoint(cp);
                yield return 0.2f;
                SaveGame.Data saved = SaveGame.Load();
                Check(saved != null && saved.Level == director.Index && saved.Checkpoint == "CP_Guardado" && saved.Weapon == "katana",
                      $"Guardado: un checkpoint guarda el nivel, el checkpoint y el arma ({saved?.Level}, {saved?.Checkpoint}, {saved?.Weapon})");
                Object.Destroy(cp.gameObject);
            }

            // Continuar: off without a game, on with one; it resumes the saved level, at its start if the checkpoint is gone
            SaveGame.Delete();
            SceneManager.LoadScene(SceneFlow.MainMenu);
            for (double end = EditorTime() + 10d; EditorTime() < end && SceneManager.GetActiveScene().name != SceneFlow.MainMenu; ) yield return Realtime(0.1f);
            yield return SkipSplash();
            Button continueButton = MenuEntry("Continuar");
            Check(continueButton != null && !continueButton.interactable, "Guardado: sin partida, Continuar está apagada");
            int level = StoryDirector.Instance != null ? StoryDirector.Instance.Index : 1;
            // P52: the first level (the only playable one until the next levels exist)
            int savedLevel = StoryDirector.Instance != null ? StoryDirector.Instance.NextPlayable(0) : 0;
            SaveGame.Write(new SaveGame.Data { Level = savedLevel, Checkpoint = "NoExiste", Weapon = "katana" });
            SceneManager.LoadScene(SceneFlow.MainMenu);
            for (double end = EditorTime() + 10d; EditorTime() < end && (SceneManager.GetActiveScene().name != SceneFlow.MainMenu || Object.FindAnyObjectByType<MainMenu>() == null); ) yield return Realtime(0.1f);
            yield return Realtime(0.3f);
            continueButton = MenuEntry("Continuar");
            Check(continueButton != null && continueButton.interactable, "Guardado: con partida, Continuar está encendida");
            if (continueButton == null) yield break;
            continueButton.onClick.Invoke();
            for (double end = EditorTime() + 15d; EditorTime() < end && (Player.Instance == null || StoryDirector.Instance == null || StoryDirector.Instance.Busy || StoryDirector.Instance.Current == null); ) yield return Realtime(0.1f);
            yield return 1.5f;
            RefreshPlayer();
            StoryDirector resumed = StoryDirector.Instance;
            ChapterStart start = resumed != null && resumed.Current != null ? ChapterStart.Find(resumed.Current.StartPoint) : null;
            WeaponHolder held = Player.Instance != null ? Player.Instance.GetComponent<WeaponHolder>() : null;
            Check(resumed != null && resumed.Index == savedLevel && start != null && Flat(_movement.transform.position - start.transform.position).magnitude < 0.6f &&
                  held != null && held.CurrentWeapon != null && held.CurrentWeapon.WeaponId == "katana",
                  $"Guardado: Continuar vuelve al nivel guardado con su arma y, sin el checkpoint, a su inicio (nivel {resumed?.Index}, {_movement.transform.position}, arma {held?.CurrentWeapon?.name})");
            yield return DefeatedPersist();
            SaveGame.Delete();
        }

        /// <summary>
        /// P59 (2026-11-27, Axel): the enemies defeated in a level stay defeated after dying, going to the menu and Continuar,
        /// as after a death and retry: they are saved as they fall, they do not come back, their encounter's way out stays
        /// open, the others of the level are all still there, and nothing is duplicated. Leaves the level resumed.
        /// </summary>
        private static IEnumerator DefeatedPersist()
        {
            StoryDirector director = StoryDirector.Instance;
            if (!Check(director != null && director.Current != null, "Enemigos vencidos: hay un nivel en curso")) yield break;
            EncounterGate gate = null;
            foreach (EncounterGate g in Object.FindObjectsByType<EncounterGate>(FindObjectsSortMode.None))
                if (System.Array.IndexOf(director.Current.Scenes, g.gameObject.scene.name) >= 0 && !g.Cleared && g.Enemies.Count > 0) { gate = g; break; }
            if (!Check(gate != null, "Enemigos vencidos: el nivel tiene un encuentro obligatorio")) yield break;
            string gateName = gate.name;
            int before = CountLevelEnemies(director, out _);
            var killed = new System.Collections.Generic.List<string>();
            foreach (Enemy e in gate.Enemies)
                if (e != null && !e.IsDead) { killed.Add(e.PersistentId); e.Health.InstantKill(); }
            yield return 0.5f;
            SaveGame.Data saved = SaveGame.Load();
            Check(saved != null && killed.TrueForAll(id => saved.Defeated.Contains(id)) && gate.Cleared,
                  $"Enemigos vencidos: se guardan al caer ({saved?.Defeated.Count} guardados, {killed.Count} del encuentro {gateName})");
            // Die, then the main menu (instead of retrying), then Continuar
            _playerHealth.InstantKill();
            yield return 1f;
            SceneManager.LoadScene(SceneFlow.MainMenu);
            for (double end = EditorTime() + 10d; EditorTime() < end && (SceneManager.GetActiveScene().name != SceneFlow.MainMenu || Object.FindAnyObjectByType<MainMenu>() == null); ) yield return Realtime(0.1f);
            yield return SkipSplash();
            Button continueButton = MenuEntry("Continuar");
            if (!Check(continueButton != null && continueButton.interactable, "Enemigos vencidos: tras morir e ir al menú, Continuar está encendida")) yield break;
            continueButton.onClick.Invoke();
            for (double end = EditorTime() + 15d; EditorTime() < end && (Player.Instance == null || StoryDirector.Instance == null || StoryDirector.Instance.Busy || StoryDirector.Instance.Current == null); ) yield return Realtime(0.1f);
            yield return 1.5f;
            RefreshPlayer();
            director = StoryDirector.Instance;
            int after = CountLevelEnemies(director, out System.Collections.Generic.List<string> ids);
            bool back = killed.Exists(id => ids.Contains(id));
            bool duplicated = ids.Count != new System.Collections.Generic.HashSet<string>(ids).Count;
            EncounterGate again = null;
            foreach (EncounterGate g in Object.FindObjectsByType<EncounterGate>(FindObjectsSortMode.None))
                if (g.name == gateName) again = g;
            Check(!back && !duplicated && after == before - killed.Count && again != null && again.Cleared && !_playerHealth.IsDead,
                  $"Enemigos vencidos: tras Continuar siguen vencidos, su salida abierta y los demás en su sitio ({after} enemigos, antes {before} con {killed.Count} vencidos; volvieron {back}, duplicados {duplicated}, salida {again?.Cleared})");
            SaveGame.Data resumed = SaveGame.Load();
            Check(resumed != null && killed.TrueForAll(id => resumed.Defeated.Contains(id)), "Enemigos vencidos: la partida reanudada los sigue guardando");
            // A new level forgets them
            director.BeginChapter(director.Index, true);
            yield return 0.5f;
            SaveGame.Data fresh = SaveGame.Load();
            Check(fresh != null && fresh.Defeated.Count == 0, $"Enemigos vencidos: al empezar un nivel la lista se vacía ({fresh?.Defeated.Count})");
        }

        /// <summary>The living enemies in the current level's scenes (alive, not the corpses being retired), and their ids.</summary>
        private static int CountLevelEnemies(StoryDirector director, out System.Collections.Generic.List<string> ids)
        {
            ids = new System.Collections.Generic.List<string>();
            foreach (Enemy e in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
                if (director != null && director.Current != null && System.Array.IndexOf(director.Current.Scenes, e.gameObject.scene.name) >= 0 && !e.IsDead)
                    ids.Add(e.PersistentId);
            return ids.Count;
        }

        /// <summary>Waits for the splash of the main menu to show and skips it with a key (P52).</summary>
        private static IEnumerator SkipSplash()
        {
            for (double end = EditorTime() + 2d; EditorTime() < end && Object.FindAnyObjectByType<MainMenu>() == null; ) yield return Realtime(0.1f);
            yield return Realtime(0.3f);
            if (SplashScreen.Visible) yield return TapReal(Key.Space);
            yield return Realtime(0.3f);
        }

        /// <summary>The main menu's entry with that label, or null.</summary>
        private static Button MenuEntry(string label)
        {
            MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
            if (menu == null) return null;
            foreach (Button b in menu.GetComponentsInChildren<Button>(true))
            {
                Text t = b.GetComponentInChildren<Text>(true);
                if (t != null && t.text == label) return b;
            }
            return null;
        }
    }
}
