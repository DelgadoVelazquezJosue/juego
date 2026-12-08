using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The start of a level as a player lives it (P49): in the main menu Enter chooses Iniciar (since P51 it loads Viaje,
    /// which brings the forest in) with W already held,
    /// and every frame is logged (real time, frame time, the player, its state, how far it moved) until the player
    /// walks half a metre or 15 real seconds pass. The player must move less than a second after appearing (the run's
    /// own acceleration takes ~0.4 s). Runs last: it leaves the scene.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Startup()
        {
            SaveGame.Delete();
            SceneManager.LoadScene(SceneFlow.MainMenu);
            for (double end = EditorTime() + 10d; EditorTime() < end && SceneManager.GetActiveScene().name != SceneFlow.MainMenu; ) yield return Realtime(0.1f);
            yield return SkipSplash();
            yield return Realtime(0.2f);

            var log = new StringBuilder();
            double t0 = EditorTime();
            int frame0 = Time.frameCount;
            Keys(Key.W, Key.Enter);
            bool enterReleased = false;
            double appeared = -1d, moved = -1d;
            bool awake = false;
            Vector3 start = default;
            string lastState = "";
            while (EditorTime() < t0 + 15d)
            {
                yield return null;
                double t = EditorTime() - t0;
                if (!enterReleased && t > 0.1d) { Keys(Key.W); enterReleased = true; }
                Player p = Player.Instance;
                if (p == null) { log.AppendLine($"  {t,6:F2}s f{Time.frameCount - frame0,4} dt {Time.unscaledDeltaTime * 1000f,6:F0} ms  sin jugador ({SceneManager.GetActiveScene().name})"); continue; }
                // (a jump of metres in one frame is the chapter placing him at its start, not walking: the wait counts from there)
                if (appeared < 0d || Vector3.ProjectOnPlane(p.transform.position - start, Vector3.up).magnitude > 5f) { appeared = t; start = p.transform.position; RefreshPlayer(); }
                string state = _movement != null && _movement.StateMachine?.CurrentState != null ? _movement.StateMachine.CurrentState.GetType().Name : "-";
                float dist = Vector3.ProjectOnPlane(p.transform.position - start, Vector3.up).magnitude;
                if (state != lastState || Time.unscaledDeltaTime > 0.1f || (Time.frameCount - frame0) % 10 == 0)
                    log.AppendLine($"  {t,6:F2}s f{Time.frameCount - frame0,4} dt {Time.unscaledDeltaTime * 1000f,6:F0} ms  {state,-22} recorrido {dist:F2} m  escala {Time.timeScale}  bloqueado {GamePause.InputBlocked}");
                lastState = state;
                // (since 2026-11-20 a new game wakes under the beam: the first step on screen, holding him, is the answer to the keys)
                bool pinned = GamePause.CinematicLock && TutorialPrompt.Visible && TutorialPrompt.Text.StartsWith("Ratón");
                if (dist >= 0.5f || pinned) { moved = t; awake = pinned; break; }
            }
            Keys();
            Debug.Log("[PlayModeTest] Arranque del nivel, cuadro a cuadro:\n" + log);
            // P51: Iniciar loads the journey, which brings the first chapter's scenery in
            ChapterData first = StoryDirector.Instance != null ? StoryDirector.Instance.Current : null;
            Check(SceneManager.GetActiveScene().name == "Viaje" && first != null && ScenesLoaded(first),
                  $"Arranque: Iniciar lleva al Viaje ({SceneManager.GetActiveScene().name}) con las escenas del primer capítulo cargadas ({(first != null ? string.Join(", ", first.Scenes) : "sin capítulo")})");
            double wait = appeared >= 0d && moved >= 0d ? moved - appeared : -1d;
            Check(moved >= 0d && wait < 1d, $"Arranque: el jugador aparece en el inicio a los {appeared:F2} s de Iniciar y {(awake ? "despierta bajo la viga con el primer paso en pantalla" : "recorre 0.5 m con W")} a los {moved:F2} s (espera desde que aparece: {wait:F2} s)");
        }
    }
}
