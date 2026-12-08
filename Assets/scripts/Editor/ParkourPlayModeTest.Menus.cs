using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The menus (decision P45), driven with the virtual keyboard like a player would: Escape opens the pause over
    /// the game, the arrows move the golden selection, Enter chooses; Continuar resumes without reloading, Opciones
    /// changes the volume (applied and saved) and Escape goes back, Reiniciar nivel reloads the scene with the time
    /// running and no duplicated registries, Menú principal loads the main menu, whose options and Salir answer and
    /// whose Iniciar fades out and loads the level. Since P49 the main menu is the only start screen: first in Build
    /// Settings, with the protagonist's portrait behind it and no title scene left. Each screen is rendered at 1280×720, 1920×1080, 1024×768 and 2560×1080 into
    /// Logs/Menus and checked for text that does not fit, entries off screen and text too small. Runs last: it
    /// leaves the test area. Waits on the pause are in real seconds (Realtime).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private const string MenusFolder = "Logs/Menus";
        private static readonly Vector2Int[] MenuResolutions =
            { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(1024, 768), new Vector2Int(2560, 1080) };

        private static IEnumerator Menus()
        {
            Directory.CreateDirectory(MenusFolder);
            _playerHealth = _movement.GetComponent<HealthSystem>();
            yield return FreshPlayer();
            PauseMenu pause = Object.FindAnyObjectByType<PauseMenu>();
            if (!Check(pause != null && EventSystem.current != null, "La escena de juego tiene el menú de pausa y su EventSystem")) yield break;
            Player before = Player.Instance;
            float volume0 = GameSettings.Volume;

            // Escape opens it over the game, with Continuar selected; the arrows move the selection
            yield return TapReal(Key.Escape);
            Check(pause.IsOpen && GamePause.IsPaused && Selected() == "Continuar",
                  $"ESC abre la pausa con Continuar seleccionado (abierta {pause.IsOpen}, en pausa {GamePause.IsPaused}, selección {Selected()})");
            yield return TapReal(Key.DownArrow);
            string down = Selected();
            yield return TapReal(Key.UpArrow);
            Check(down == "Reiniciar nivel" && Selected() == "Continuar", $"Las flechas recorren las opciones ({down}, {Selected()})");

            // Enter on Continuar: resumes, same scene, and Enter does not reach the player
            Visited.Clear();
            yield return TapReal(Key.Enter);
            yield return 0.5f;
            Check(!pause.IsOpen && !GamePause.IsPaused && Time.timeScale == 1f && Player.Instance == before && !Visited.Contains(_movement.JumpState),
                  $"Continuar reanuda sin recargar ni saltar (abierta {pause.IsOpen}, escala {Time.timeScale}, estados {VisitedNames()})");
            yield return TapReal(Key.Escape);
            yield return TapReal(Key.Escape);
            Check(!pause.IsOpen && !GamePause.IsPaused, "ESC de nuevo cierra la pausa");

            // Opciones: the volume changes, is applied and saved; Escape goes back to the entries
            GameSettings.SetVolume(1f);
            yield return TapReal(Key.Escape);
            yield return TapReal(Key.DownArrow);
            yield return TapReal(Key.DownArrow);
            yield return TapReal(Key.Enter);
            bool optionsOpen = pause.Options.IsOpen && Selected() == pause.Options.Volume.gameObject.name;
            yield return TapReal(Key.LeftArrow);
            Check(optionsOpen && GameSettings.Volume < 1f && Mathf.Approximately(AudioListener.volume, GameSettings.Volume) &&
                  Mathf.Approximately(PlayerPrefs.GetFloat(GameSettings.VolumeKey, -1f), GameSettings.Volume),
                  $"Opciones: el volumen baja con la flecha, se aplica y se guarda (abiertas {optionsOpen}, volumen {GameSettings.Volume:F2}, AudioListener {AudioListener.volume:F2})");
            Check(ValueText(pause.Options, "Valor_Volumen") == $"{Mathf.RoundToInt(GameSettings.Volume * 100f)} %",
                  $"Opciones: el volumen muestra su valor ({ValueText(pause.Options, "Valor_Volumen")})");
            yield return Legibility(pause.GetComponent<Canvas>(), "pausa_opciones");
            yield return PointerReaches(pause.GetComponent<Canvas>(), "pausa_opciones");
            yield return TapReal(Key.Escape);
            Check(!pause.Options.IsOpen && pause.IsOpen && Selected() == "Opciones", $"ESC en Opciones vuelve a la pausa ({Selected()})");
            yield return Legibility(pause.GetComponent<Canvas>(), "pausa");
            yield return PointerReaches(pause.GetComponent<Canvas>(), "pausa");
            GameSettings.SetVolume(volume0);

            // P48: the dojo fills the screen (cropped, never stretched) under the logo
            RawImage art = null;
            foreach (RawImage r in pause.GetComponentsInChildren<RawImage>(true)) if (r.name == "Arte") art = r;
            Rect box = art != null ? art.rectTransform.rect : default;
            Rect canvasBox = ((RectTransform)pause.transform).rect;
            float shape = art != null && art.texture != null ? (float)art.texture.width / art.texture.height : 0f;
            float shown = art != null ? box.width * art.uvRect.height / (box.height * art.uvRect.width) : 0f;
            Check(art != null && art.texture != null && art.texture.name == "PauseDojo" && art.GetComponent<CoverImage>() != null &&
                  Mathf.Abs(box.width - canvasBox.width) < 1f && Mathf.Abs(box.height - canvasBox.height) < 1f && Mathf.Abs(shown - shape) < 0.02f,
                  $"La pausa muestra el dojo a pantalla completa sin deformarlo ({box.width:F0}×{box.height:F0}, imagen {shape:F2}, visible {shown:F2})");
            Check(HasLogo(pause.transform), "La pausa lleva el logotipo arriba");

            // Reiniciar nivel: the scene reloads with the time running and no duplicated registries. In the journey
            // (P51) it is Reiniciar capítulo: the same player back at the chapter's start, nothing reloaded
            bool journey = OnJourney;
            yield return TapReal(Key.UpArrow);
            yield return TapReal(Key.Enter);
            for (double end = EditorTime() + 10d; !journey && EditorTime() < end && (Player.Instance == null || Player.Instance == before); ) yield return Realtime(0.1f);
            yield return 2f;
            RefreshPlayer();
            int enemies = 0;
            foreach (Enemy e in Object.FindObjectsByType<Enemy>()) if (e.isActiveAndEnabled && !e.Health.IsDead) enemies++;
            int pickups = Object.FindObjectsByType<WeaponPickup>().Length;
            bool restarted = journey
                ? Player.Instance == before && Flat(_movement.transform.position - _movement.RespawnPoint).magnitude < 0.5f
                : Player.Instance != null && Player.Instance != before;
            Check(restarted && Time.timeScale == 1f && !AudioListener.pause && !GamePause.IsPaused,
                  $"Reiniciar {(journey ? "capítulo vuelve al inicio del capítulo" : "nivel recarga la escena")} con el tiempo y el audio en marcha (escala {Time.timeScale}, audio en pausa {AudioListener.pause})");
            Check(EnemyCoordinator.All.Count == enemies && WeaponPickup.All.Count == pickups,
                  $"Tras reiniciar no quedan registros duplicados (enemigos {EnemyCoordinator.All.Count}/{enemies}, armas {WeaponPickup.All.Count}/{pickups})");
            // The camera only turns with the cursor locked, and the click that chose the entry was in the menu. In
            // batch mode Unity ignores the lock (no focused game view, as in Pause): checked in the Editor
            Check(CursorTaken(),
                  $"Tras reiniciar el cursor queda capturado sin otro clic ({Cursor.lockState}, visible {Cursor.visible})");

            // Menú principal
            pause = Object.FindAnyObjectByType<PauseMenu>();
            SaveGame.Delete(); // P52: no game, so Continuar is off and the arrows skip it
            yield return TapReal(Key.Escape);
            for (int i = 0; i < 3; i++) yield return TapReal(Key.DownArrow);
            string last = Selected();
            yield return TapReal(Key.Enter);
            for (double end = EditorTime() + 10d; EditorTime() < end && SceneManager.GetActiveScene().name != SceneFlow.MainMenu; ) yield return Realtime(0.1f);
            yield return Realtime(0.5f);
            RefreshPlayer();
            Check(last == "Menú principal" && SceneManager.GetActiveScene().name == SceneFlow.MainMenu && Time.timeScale == 1f && Cursor.visible,
                  $"Menú principal carga el menú con el tiempo en marcha y el cursor visible ({last}, {SceneManager.GetActiveScene().name}, escala {Time.timeScale})");

            MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
            if (!Check(menu != null, "El menú principal existe")) yield break;
            // P52 (GDD §17): the splash first, skipped with a key
            bool splashed = SplashScreen.Visible;
            yield return TapReal(Key.Space);
            yield return Realtime(0.3f);
            Check(splashed && !SplashScreen.Visible, $"Menú principal: la splash aparece primero y una tecla la salta (vista {splashed})");
            string[] labels = { "Nueva partida", "Continuar", "Capítulos", "Opciones", "Salir" };
            int entries = 0;
            string order = "";
            foreach (Button b in menu.GetComponentsInChildren<Button>())
            {
                order += (entries > 0 ? ", " : "") + b.GetComponentInChildren<Text>(true)?.text;
                entries++;
            }
            Button continueEntry = MenuEntry("Continuar"), chaptersEntry = MenuEntry("Capítulos");
            Check(HasLogo(menu.transform) && entries == 5 && order == string.Join(", ", labels) && Selected() == "Nueva partida" &&
                  continueEntry != null && !continueEntry.interactable && chaptersEntry != null && !chaptersEntry.interactable,
                  $"Menú principal: logotipo arriba, Nueva partida, Continuar (apagada sin partida), Capítulos (apagada sin la campaña terminada), Opciones y Salir, con Nueva partida seleccionada ({order}; {Selected()})");
            // P49: one start screen, the menu itself, over the portrait of the protagonist sitting on the shore
            RawImage portrait = null;
            foreach (RawImage r in menu.GetComponentsInChildren<RawImage>()) if (r.name == "Retrato") portrait = r;
            var scenes = UnityEditor.EditorBuildSettings.scenes;
            Check(portrait != null && portrait.texture != null && portrait.texture.name == "TitlePortrait" && portrait.GetComponent<CoverImage>() != null,
                  "Menú principal: el retrato del protagonista a pantalla completa");
            Check(scenes.Length > 0 && scenes[0].path == MenuSetup.MenuScenePath && !System.IO.File.Exists("Assets/Scenes/Title.unity"),
                  $"El menú principal es la única pantalla de inicio y lo primero que abre el juego ({(scenes.Length > 0 ? scenes[0].path : "-")})");
            yield return Legibility(menu.GetComponent<Canvas>(), "menu");
            yield return PointerReaches(menu.GetComponent<Canvas>(), "menu");

            // Its options open and close; Salir answers (in the Editor it does not close)
            yield return TapReal(Key.DownArrow);
            yield return TapReal(Key.Enter);
            bool menuOptions = Selected() != "Opciones" && Selected() != "";
            yield return Legibility(menu.GetComponent<Canvas>(), "menu_opciones");
            yield return PointerReaches(menu.GetComponent<Canvas>(), "menu_opciones");
            yield return TapReal(Key.Escape);
            Check(menuOptions && Selected() == "Opciones", $"Menú principal: Opciones abre y ESC vuelve ({Selected()})");
            bool quit = false;
            void OnQuit() => quit = true;
            MainMenu.QuitRequested += OnQuit;
            yield return TapReal(Key.DownArrow);
            yield return TapReal(Key.Enter);
            MainMenu.QuitRequested -= OnQuit;
            Check(quit && SceneManager.GetActiveScene().name == SceneFlow.MainMenu, "Menú principal: Salir responde (en el Editor no cierra)");

            // Iniciar fades the menu out while the level loads, and the player appears in it
            yield return TapReal(Key.UpArrow);
            yield return TapReal(Key.UpArrow);
            // Watched every frame from the press: a long loading frame can finish the fade and destroy the menu at once
            bool leaving = false;
            Keys(Key.Enter);
            for (double end = EditorTime() + 10d; EditorTime() < end && menu != null; )
            {
                leaving |= menu.Leaving;
                yield return null;
            }
            Keys();
            for (double end = EditorTime() + 15d; EditorTime() < end && Player.Instance == null; ) yield return Realtime(0.1f);
            yield return 2f;
            RefreshPlayer();
            Check(leaving && SceneManager.GetActiveScene().buildIndex == SceneFlow.FirstLevelIndex && Player.Instance != null && Time.timeScale == 1f,
                  $"Iniciar funde el menú, carga el nivel y aparece el jugador (fundido {leaving}, {SceneManager.GetActiveScene().name})");
            Check(CursorTaken(),
                  $"Al entrar al nivel el cursor queda capturado sin otro clic ({Cursor.lockState}, visible {Cursor.visible})");
        }

        /// <summary>
        /// P48: the pointer reaches every control of <paramref name="canvas"/>: a raycast through the EventSystem at the
        /// control's centre and near its left end (where an entry's text starts) hits that control and nothing over it.
        /// </summary>
        private static IEnumerator PointerReaches(Canvas canvas, string label)
        {
            // Legibility has just put the canvas back in overlay: its layout is the camera's until it updates
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            var hits = new System.Collections.Generic.List<RaycastResult>();
            int controls = 0, missed = 0;
            string worst = "";
            foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>())
            {
                if (!s.IsInteractable()) continue;
                controls++;
                ((RectTransform)s.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                foreach (float k in new[] { 0.5f, 0.1f })
                {
                    var data = new PointerEventData(EventSystem.current) { position = new Vector2(Mathf.Lerp(low.x, high.x, k), (low.y + high.y) * 0.5f) };
                    hits.Clear();
                    EventSystem.current.RaycastAll(data, hits);
                    Selectable hit = hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Selectable>() : null;
                    if (hit != s) { missed++; worst = $"{s.name} ({(hits.Count > 0 ? hits[0].gameObject.name : "nada")})"; break; }
                }
            }
            Check(controls > 0 && missed == 0, $"El puntero llega a cada control de {label}: {controls - missed}/{controls} {worst}");
        }

        private static bool HasLogo(Transform root)
        {
            foreach (RawImage r in root.GetComponentsInChildren<RawImage>())
                if (r.name == "Logotipo" && r.texture != null && r.texture.name == "TitleLogo") return true;
            return false;
        }

        private static string ValueText(OptionsPanel options, string name)
        {
            foreach (Text t in options.GetComponentsInChildren<Text>()) if (t.name == name) return t.text;
            return "";
        }

        private static double EditorTime() => UnityEditor.EditorApplication.timeSinceStartup;

        private static bool CursorTaken() =>
            Application.isBatchMode || (Cursor.lockState == CursorLockMode.Locked && !Cursor.visible);

        /// <summary>Taps a key in real time (the game's clock may be stopped by the pause).</summary>
        private static IEnumerator TapReal(Key key)
        {
            Keys(key);
            yield return Realtime(0.08f);
            Keys();
            yield return Realtime(0.12f);
        }

        private static string Selected()
        {
            GameObject s = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return s != null ? s.name : "";
        }

        /// <summary>After a scene change: the new player (or none, in the main menu).</summary>
        private static void RefreshPlayer()
        {
            _movement = Player.Instance != null ? Player.Instance.GetComponent<PlayerMovement>() : null;
            if (_movement == null) return;
            _animator = _movement.GetComponentInChildren<Animator>();
            // The bones Diag reads, or a failing check after the reload throws on the destroyed ones
            _footL = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _footR = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _playerAnimator = _movement.GetComponent<PlayerAnimator>();
            _playerHealth = _movement.GetComponent<HealthSystem>();
            _movement.StateChanged += s => Visited.Add(s);
        }

        /// <summary>
        /// Renders <paramref name="canvas"/> at each resolution into Logs/Menus and checks that every text fits its
        /// box, every entry is on screen and the smallest text is at least 18 px tall at 720p.
        /// </summary>
        private static IEnumerator Legibility(Canvas canvas, string label)
        {
            RenderMode mode = canvas.renderMode;
            var go = new GameObject("CamaraDeRevision");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.3f, 0.3f, 0.3f);
            cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
            int overflow = 0, offscreen = 0;
            float smallest = float.MaxValue;
            string worst = "";
            foreach (Vector2Int res in MenuResolutions)
            {
                var rt = new RenderTexture(res.x, res.y, 24);
                cam.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes($"{MenusFolder}/{label}_{res.x}x{res.y}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);

                var corners = new Vector3[4];
                foreach (Text t in canvas.GetComponentsInChildren<Text>())
                {
                    if (t.preferredWidth > t.rectTransform.rect.width + 1f) { overflow++; worst = $"'{t.text}' no cabe"; }
                    if (res.y == 720) smallest = Mathf.Min(smallest, t.fontSize * canvas.scaleFactor);
                }
                foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>())
                {
                    ((RectTransform)s.transform).GetWorldCorners(corners);
                    foreach (Vector3 c in corners)
                    {
                        Vector3 p = cam.WorldToScreenPoint(c);
                        if (p.x < -1f || p.y < -1f || p.x > res.x + 1f || p.y > res.y + 1f) { offscreen++; worst = $"{s.name} fuera a {res.x}x{res.y}"; break; }
                    }
                }
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            canvas.renderMode = mode;
            canvas.worldCamera = null;
            Object.DestroyImmediate(go);
            Check(overflow == 0 && offscreen == 0 && smallest >= 18f,
                  $"Legibilidad de {label} en 4 resoluciones: textos que no caben {overflow}, controles fuera {offscreen}, texto más pequeño a 720p {smallest:F0} px {worst} (Logs/Menus)");
        }
    }
}
