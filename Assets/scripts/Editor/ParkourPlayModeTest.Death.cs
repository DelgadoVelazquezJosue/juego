using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The death and the retry (decision P53), run on Viaje: at zero health the body stops where it fell and no key moves
    /// it or makes it act; the death screen appears after DeathScreen.ShowDelay with "HAS CAÍDO", "Tu camino aún no
    /// termina." and REINTENTAR selected; the player stays dead until REINTENTAR (no automatic respawn) and Escape does not
    /// open the pause meanwhile; Enter on REINTENTAR brings him back with full health at the respawn point; two requests
    /// are one respawn (Review Focus 2); a body that falls into the void stops (Review Focus 3); a death in the middle of a
    /// LevelExit's fade ends alive in the next level with no death screen (Review Focus 1, run in Levels). It ends alive
    /// at level 1's start.
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator DeathSection()
        {
            StoryDirector director = StoryDirector.Instance;
            DeathScreen screen = DeathScreen.Instance;
            if (!Check(director != null && screen != null, "Muerte: Viaje tiene una pantalla de muerte")) yield break;
            _playerHealth = _movement.GetComponent<HealthSystem>();
            yield return BeginAt(0);
            yield return FreshPlayer();
            Vector3 respawn = _movement.RespawnPoint;

            // Walk a few metres so the body is away from the respawn point, then die
            Keys(Key.W);
            yield return 1.2f;
            Keys();
            yield return 0.5f;
            int respawns = 0;
            System.Action counted = () => respawns++;
            _movement.Respawned += counted;
            _playerHealth.InstantKill();
            yield return 0.3f;
            Vector3 fell = _movement.transform.position;
            var pause = Object.FindAnyObjectByType<PauseMenu>();

            // Every key held, one after another, for the first 1.5 s: the body does not move nor act
            float moved = 0f;
            foreach (Key k in new[] { Key.W, Key.Space, Key.J, Key.K, Key.Q, Key.E, Key.C, Key.LeftShift })
            {
                Keys(k, Key.W);
                yield return 0.18f;
                moved = Mathf.Max(moved, Flat(_movement.transform.position - fell).magnitude);
            }
            Keys();
            Check(moved < 0.05f && Current == _movement.DeadState, $"Muerte: ninguna tecla mueve ni hace actuar al cuerpo ({moved:F3} m, {Current?.GetType().Name})");

            // The screen
            float shownAt = -1f;
            for (float t = 0.3f + 1.5f; t < 4f && shownAt < 0f; t += 0.05f)
            {
                if (screen.Showing) shownAt = t;
                yield return 0.05f;
            }
            Check(shownAt >= DeathScreen.ShowDelay - 0.1f && shownAt <= DeathScreen.ShowDelay + 0.6f, $"Muerte: la pantalla aparece a los {shownAt:F2} s ({DeathScreen.ShowDelay} s)");
            string texts = string.Join(" | ", System.Array.ConvertAll(screen.GetComponentsInChildren<Text>(true), t => t.text));
            Check(texts.Contains(DeathScreen.Title) && texts.Contains(DeathScreen.Line) && texts.Contains(DeathScreen.ButtonLabel) &&
                  DeathScreen.Title == "HAS CAÍDO" && DeathScreen.Line == "Tu camino aún no termina." && DeathScreen.ButtonLabel == "REINTENTAR",
                  $"Muerte: la pantalla dice HAS CAÍDO, la línea y REINTENTAR ({texts})");
            Check(Selected() == DeathScreen.ButtonLabel, $"Muerte: REINTENTAR está seleccionado ({Selected()})");
            yield return Realtime(DeathScreen.FadeTime + 0.2f);
            CaptureUi(screen.GetComponent<Canvas>(), "Logs/Muerte.png"); // to look at

            // No automatic respawn, and no pause over it
            yield return 3f;
            Check(_playerHealth.IsDead && respawns == 0 && screen.Showing, $"Muerte: a los 5 s sigue muerto, sin reaparecer solo ({respawns} reapariciones)");
            yield return TapReal(Key.Escape);
            Check(!GamePause.IsPaused && (pause == null || !pause.IsOpen), "Muerte: Escape no abre la pausa sobre la pantalla");
            if (GamePause.IsPaused) GamePause.Resume();

            // Enter on REINTENTAR: alive, full health, at the respawn point; the screen goes
            yield return TapReal(Key.Enter);
            yield return 0.5f;
            Check(!_playerHealth.IsDead && _playerHealth.CurrentHealth == _playerHealth.MaxHealth && respawns == 1 &&
                  Flat(_movement.transform.position - respawn).magnitude < 0.6f && !screen.Showing,
                  $"Muerte: REINTENTAR lo trae con la vida llena al punto de reaparición ({_movement.transform.position}, vida {_playerHealth.CurrentHealth}, {respawns} reapariciones)");

            // Two requests are one respawn
            _playerHealth.InstantKill();
            for (float t = 0f; t < 4f && !screen.Showing; t += 0.1f) yield return 0.1f;
            bool first = screen.Retry(), second = screen.Retry();
            yield return 0.5f;
            Check(first && !second && respawns == 2 && !_playerHealth.IsDead, $"Muerte: dos REINTENTAR seguidos son una sola reaparición ({first}, {second}, {respawns})");

            // Into the void: the body stops instead of falling for ever behind the screen
            Vector3 hole = _movement.transform.position + Vector3.down * 4f;
            _movement.Teleport(hole, _movement.transform.rotation);
            for (float t = 0f; t < 6f && !_playerHealth.IsDead; t += 0.05f) yield return 0.05f;
            float diedAt = _movement.transform.position.y;
            // Since 35c7a37 (2026-11-29) a body that died falling goes on falling FallDeathDepth (22 m) in the fall's clip,
            // and one that died on its feet MaxFallAfterDeath: it stops there. 2.5 s caught it still falling (12 m)
            bool fellToDeath = _movement.DeadState.FellToDeath;
            float depth = fellToDeath ? PlayerDeadState.FallDeathDepth : PlayerDeadState.MaxFallAfterDeath;
            yield return 5f;
            float before = _movement.transform.position.y;
            yield return 0.5f;
            float dropped = diedAt - _movement.transform.position.y, still = Mathf.Abs(before - _movement.transform.position.y);
            Check(_playerHealth.IsDead && dropped < depth + 1f && still < 0.05f,
                  $"Muerte: un cuerpo que cae al vacío se detiene (bajó {dropped:F1} m de {depth:F0} desde y = {diedAt:F1}, cayendo {fellToDeath}, en el último medio segundo {still * 100f:F0} cm)");
            for (float t = 0f; t < 4f && !screen.Showing; t += 0.1f) yield return 0.1f;
            screen.Retry();
            yield return 0.5f;
            Check(!_playerHealth.IsDead && Flat(_movement.transform.position - respawn).magnitude < 0.6f, "Muerte: tras el vacío, REINTENTAR lo devuelve al punto de reaparición");

            _movement.Respawned -= counted;
            yield return BeginAt(0);
        }

        /// <summary>
        /// Saves what the camera sees with <paramref name="canvas"/> drawn over it (an overlay canvas is not in a camera's
        /// render in batch: for the moment of the picture it is drawn by the camera), 1280×720, for a person to look at.
        /// </summary>
        private static void CaptureUi(Canvas canvas, string file, int width = 1280, int height = 720)
        {
            Camera cam = Camera.main;
            if (canvas == null || cam == null) return;
            RenderMode mode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            var rt = new RenderTexture(width, height, 24);
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            cam.targetTexture = previous;
            canvas.renderMode = mode;
            System.IO.File.WriteAllBytes(file, shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        /// <summary>
        /// After a death in the game: REINTENTAR as soon as the death screen shows (P53); where there is no death screen
        /// (the test area), the automatic respawn's delay.
        /// </summary>
        private static IEnumerator RetryAfterDeath()
        {
            DeathScreen screen = DeathScreen.Instance;
            if (screen == null) { yield return PlayerDeadState.RespawnDelay + 0.5f; yield break; }
            for (float t = 0f; t < DeathScreen.ShowDelay + 3f && !screen.Showing; t += 0.1f) yield return 0.1f;
            screen.Retry();
            yield return 0.5f;
        }
    }
}
