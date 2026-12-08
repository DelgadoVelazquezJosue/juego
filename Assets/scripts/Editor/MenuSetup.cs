using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds the menus (decision P45) from code, like the rest of the project's content:
    ///  - Assets/Scenes/MainMenu.unity, the game's only start screen (P49): the protagonist sitting on the lake's
    ///    shore (TitlePortrait.png), the carved golden logo at the top, and Iniciar / Opciones / Salir at the lower
    ///    left over the water (MainMenu); Iniciar fades to Ink Black while the level loads;
    ///  - Assets/Prefabs/UI/PauseMenu.prefab: the dojo filling the screen (PauseDojoRenderer, P48), a veil that
    ///    darkens its left side, the logo on top with "Pausa" under it and Continuar / Reiniciar nivel / Opciones /
    ///    Menú principal (PauseMenu), with its own EventSystem; placed in every scene with a player (Level-1 and,
    ///    when it exists, Viaje; the scenery scenes of the journey have none, P51);
    ///  - Build Settings: MainMenu, then the journey (P52: Viaje, Campos, Bosque, Aldea, Capital, those that exist; P53: Asentamiento)
    ///    and Level-1. (Until P49 a title screen, Title.unity with PLAY, came before the menu.)
    /// The palette is MenuPalette's four colors; the lettering Yuji Mai, a Japanese brush face (P49), and Shippori
    /// Mincho only for the options' small values (Assets/ThirdParty/Fonts). The
    /// art comes from MenuArtRenderer and PauseDojoRenderer (Assets/Art/UI); until it exists the menu shows an Ink →
    /// Olive gradient and the pause no picture. Only control states: the selected entry turns golden with a mark, with
    /// no fade. Every entry has a transparent hit area over its whole row, so the pointer reaches it (P48).
    /// Menu: Tools → Warrior Woke → Construir Menús. Batch: -executeMethod WarriorWoke.EditorTools.MenuSetup.BuildBatch
    /// (it exits by itself).
    /// </summary>
    internal static class MenuSetup
    {
        private const string Tag = "[MenuSetup]";
        public const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string TestScenePath = "Assets/Scenes/Level-1.unity";
        public const string PausePrefabPath = "Assets/Prefabs/UI/PauseMenu.prefab";
        public const string ArtFolder = "Assets/Art/UI";
        public const string PauseArtPath = ArtFolder + "/PauseDojo.png";
        public const string TitlePortraitPath = ArtFolder + "/TitlePortrait.png";
        public const string TitleLogoPath = ArtFolder + "/TitleLogo.png";
        private const string GradientPath = ArtFolder + "/MenuGradient.png";
        private const string ShadePath = ArtFolder + "/MenuShade.png";
        private const string PauseShadePath = ArtFolder + "/PauseShade.png";
        private const string FontFolder = "Assets/ThirdParty/Fonts";
        private const string BrushFontPath = FontFolder + "/YujiMai/YujiMai-Regular.ttf";
        private const string ValueFontPath = FontFolder + "/ShipporiMincho/ShipporiMincho-Regular.ttf";

        /// <summary>The brush lettering (headings, entries, labels) and the plain face of the small values.</summary>
        private static Font _brush, _plain;
        private static int _uiLayer;

        [MenuItem("Tools/Warrior Woke/Construir Menús")]
        private static void BuildMenu() => Build();

        public static void BuildBatch()
        {
            bool ok = false;
            try { ok = Build(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build()
        {
            _brush = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            _plain = AssetDatabase.LoadAssetAtPath<Font>(ValueFontPath);
            if (_brush == null || _plain == null) { Debug.LogError($"{Tag} Faltan las fuentes {BrushFontPath} o {ValueFontPath}"); return false; }
            _uiLayer = LayerMask.NameToLayer("UI");
            Ensure("Assets/Prefabs/UI");
            Ensure(ArtFolder);
            BuildTextures();
            ImportLogo();

            BuildPausePrefab();
            BuildMenuScene();
            PlacePause(TestScenePath);
            if (File.Exists(StorySetup.ScenePath)) PlacePause(StorySetup.ScenePath);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            bool ok = Validate();
            Debug.Log(ok ? $"{Tag} Menús construidos: {MenuScenePath}, {PausePrefabPath} y Build Settings." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Pause ───────────────────────────────────────────────────────────────────

        private static void BuildPausePrefab()
        {
            GameObject root = CanvasRoot("PauseMenu", 50);
            var pause = root.AddComponent<PauseMenu>();
            EventSystemUnder(root.transform);

            GameObject panel = Node(root.transform, "Panel");
            Stretch(panel);
            // Blocks the game behind it from the pointer; the dojo covers it whole
            Image under = panel.AddComponent<Image>();
            under.color = MenuPalette.Ink;

            // The dojo (P48) filling the screen whatever its shape, cropped by CoverImage (not an AspectRatioFitter: a
            // fitter drives the rect in the Editor and leaves overrides on the scenes' instances), and a veil darkening
            // the left side, where the entries are, and the top, under the logo
            var art = AssetDatabase.LoadAssetAtPath<Texture2D>(PauseArtPath);
            GameObject frame = Node(panel.transform, "Arte");
            Stretch(frame);
            var picture = frame.AddComponent<RawImage>();
            picture.texture = art;
            picture.raycastTarget = false;
            picture.enabled = art != null;
            frame.AddComponent<CoverImage>();
            GameObject shade = Node(panel.transform, "Velo");
            Stretch(shade);
            var veil = shade.AddComponent<RawImage>();
            veil.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PauseShadePath);
            veil.color = MenuPalette.Ink;
            veil.raycastTarget = false;

            LogoBlock(panel.transform, 760f, -40f, "Pausa");
            (GameObject entries, Button[] buttons) = Entries(panel.transform, new[] { "Continuar", "Reiniciar nivel", "Opciones", "Menú principal" });
            OptionsPanel options = Options(panel.transform);

            Set(pause, "panel", panel);
            Set(pause, "resume", buttons[0]);
            Set(pause, "restart", buttons[1]);
            Set(pause, "options", buttons[2]);
            Set(pause, "mainMenu", buttons[3]);
            Set(pause, "entries", entries);
            Set(pause, "optionsPanel", options);
            PrefabUtility.SaveAsPrefabAsset(root, PausePrefabPath);
            Object.DestroyImmediate(root);
        }

        private static void PlacePause(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefabPath);
            bool present = false;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab)
                {
                    present = true;
                    // The scene's copy is the generated prefab as is: stale overrides would hide a rebuild
                    PrefabUtility.RevertPrefabInstance(go, InteractionMode.AutomatedAction);
                }
            if (!present) PrefabUtility.InstantiatePrefab(prefab, scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ─── Main menu ───────────────────────────────────────────────────────────────

        /// <summary>
        /// The main menu, the only start screen (P49): the protagonist sitting on the shore filling the screen (cropped
        /// by CoverImage), a veil (dark top and bottom, a dark patch behind the entries), the logo, the entries, the
        /// shared options and, over all, a full-screen Ink Black image Iniciar fades in while the level loads.
        /// </summary>
        private static void BuildMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = MenuPalette.Ink;
            cam.cullingMask = 0;
            camGo.AddComponent<AudioListener>();
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            GameObject root = CanvasRoot("MenuPrincipal", 0);
            var menu = root.AddComponent<MainMenu>();

            var portrait = AssetDatabase.LoadAssetAtPath<Texture2D>(TitlePortraitPath);
            GameObject bg = Node(root.transform, "Retrato");
            Stretch(bg);
            var raw = bg.AddComponent<RawImage>();
            raw.texture = portrait != null ? portrait : AssetDatabase.LoadAssetAtPath<Texture2D>(GradientPath);
            raw.raycastTarget = false;
            bg.AddComponent<CoverImage>();
            GameObject shade = Node(root.transform, "Velo");
            Stretch(shade);
            var veil = shade.AddComponent<RawImage>();
            veil.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ShadePath);
            veil.color = MenuPalette.Ink;
            veil.raycastTarget = false;

            LogoBlock(root.transform, 1100f, -30f, null);
            (GameObject entries, Button[] buttons) = Entries(root.transform, new[] { "Nueva partida", "Continuar", "Capítulos", "Opciones", "Salir" });
            OptionsPanel options = Options(root.transform);
            ChapterSelectPanel chapterPanel = Chapters(root.transform);

            GameObject fadeGo = Node(root.transform, "Fundido");
            Stretch(fadeGo);
            var fade = fadeGo.AddComponent<Image>();
            fade.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0f);
            fade.raycastTarget = false;

            // P52 (GDD §17): the splash, the logo over Ink Black, before the menu
            GameObject splash = Node(root.transform, "Splash");
            Stretch(splash);
            var splashBack = splash.AddComponent<Image>();
            splashBack.color = MenuPalette.Ink;
            LogoBlock(splash.transform, 1300f, -360f, null);
            splash.AddComponent<SplashScreen>();

            Set(menu, "start", buttons[0]);
            Set(menu, "continueGame", buttons[1]);
            Set(menu, "chapters", buttons[2]);
            Set(menu, "options", buttons[3]);
            Set(menu, "quit", buttons[4]);
            Set(menu, "entries", entries);
            Set(menu, "optionsPanel", options);
            Set(menu, "chapterPanel", chapterPanel);
            Set(menu, "fade", fade);
            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        // ─── Shared pieces ───────────────────────────────────────────────────────────

        private static GameObject CanvasRoot(string name, int order)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.layer = _uiLayer;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            return root;
        }

        private static void EventSystemUnder(Transform parent)
        {
            var go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        /// <summary>
        /// The game's carved golden logo at the top centre (the title screen's, P48: one title on every screen),
        /// <paramref name="width"/> wide, and, in the pause, a quiet subtitle under it between two short golden lines.
        /// </summary>
        private static void LogoBlock(Transform parent, float width, float top, string subtitle)
        {
            var logo = AssetDatabase.LoadAssetAtPath<Texture2D>(TitleLogoPath);
            float height = logo != null ? width * logo.height / logo.width : width * 0.32f;
            GameObject go = Node(parent, "Logotipo");
            Place(go, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, top - height * 0.5f), new Vector2(width, height));
            var img = go.AddComponent<RawImage>();
            img.texture = logo;
            img.raycastTarget = false;
            img.enabled = logo != null; // without it a RawImage draws a white box (Validate reports the missing logo)
            if (subtitle == null) return;
            float y = top - height - 10f;
            Text sub = Label(parent, "Subtitulo", subtitle, _brush, 34, MenuPalette.WithAlpha(MenuPalette.White, 0.85f), TextAnchor.MiddleCenter);
            Place(sub.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(200f, 48f));
            Shadowed(sub);
            foreach (float dx in new[] { -150f, 150f })
            {
                GameObject line = Node(parent, "Linea");
                Place(line, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(dx, y), new Vector2(110f, 2f));
                var l = line.AddComponent<Image>();
                l.color = MenuPalette.WithAlpha(MenuPalette.Gold, 0.7f);
                l.raycastTarget = false;
            }
        }

        /// <summary>The logo keeps its shape and its transparency (by default a 2400×760 picture would be squeezed to 2048×1024).</summary>
        private static void ImportLogo()
        {
            if (!(AssetImporter.GetAtPath(TitleLogoPath) is TextureImporter importer)) return;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        /// <summary>The entries, one under the other at the lower left, navigated up and down.</summary>
        private static (GameObject, Button[]) Entries(Transform parent, string[] labels)
        {
            GameObject group = Node(parent, "Entradas");
            const float row = 78f;
            const float width = 720f; // P52: "Reiniciar desde checkpoint" fits at 720p
            Place(group, Vector2.zero, Vector2.zero, new Vector2(160f, 130f), new Vector2(width, row * labels.Length));
            ((RectTransform)group.transform).pivot = Vector2.zero;
            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
                buttons[i] = Entry(group.transform, labels[i], new Vector2(0f, -i * row), new Vector2(width, 64f));
            Chain(buttons);
            return (group, buttons);
        }

        private static Button Entry(Transform parent, string label, Vector2 position, Vector2 size)
        {
            GameObject go = Node(parent, label);
            Place(go, new Vector2(0f, 1f), new Vector2(0f, 1f), position + new Vector2(size.x * 0.5f, -size.y * 0.5f), size);
            HitArea(go);
            Text text = Label(go.transform, "Texto", label, _brush, 42, MenuPalette.White, TextAnchor.MiddleLeft);
            Stretch(text.gameObject);
            ((RectTransform)text.transform).offsetMin = new Vector2(28f, 0f);
            Shadowed(text);
            GameObject mark = Node(go.transform, "Marca");
            Place(mark, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(5f, 40f));
            var markImg = mark.AddComponent<Image>();
            markImg.color = MenuPalette.Gold;
            markImg.raycastTarget = false;
            mark.SetActive(false);
            var button = go.AddComponent<Button>();
            button.targetGraphic = text;
            button.colors = Tint(MenuPalette.White);
            Set(go.AddComponent<MenuButton>(), "mark", mark);
            return button;
        }

        /// <summary>
        /// The shared options where the entries were (P48): a dark backing with an olive edge, the heading, one row per
        /// setting (label, control and its value), a rule and Volver apart from the settings.
        /// </summary>
        private static OptionsPanel Options(Transform parent)
        {
            GameObject panel = Node(parent, "Opciones");
            Place(panel, Vector2.zero, Vector2.zero, new Vector2(160f, 110f), new Vector2(980f, 450f));
            ((RectTransform)panel.transform).pivot = Vector2.zero;
            var options = panel.AddComponent<OptionsPanel>();
            GameObject backing = Node(panel.transform, "Fondo");
            Stretch(backing);
            ((RectTransform)backing.transform).offsetMin = new Vector2(-28f, -20f);
            ((RectTransform)backing.transform).offsetMax = new Vector2(28f, 20f);
            var backImg = backing.AddComponent<Image>();
            backImg.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0.85f);
            backImg.raycastTarget = false;
            Rule(panel.transform, "Borde", new Vector2(-28f, 20f), 1036f, MenuPalette.Olive);

            Text heading = Label(panel.transform, "Encabezado", "Opciones", _brush, 46, MenuPalette.White, TextAnchor.MiddleLeft);
            Place(heading.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(328f, -36f), new Vector2(600f, 60f));
            Shadowed(heading);

            (Slider volume, Text volumeValue) = SliderRow(panel.transform, "Volumen", "Volumen", -120f);
            (Slider sensitivity, Text sensitivityValue) = SliderRow(panel.transform, "Sensibilidad", "Sensibilidad del ratón", -200f);
            (Toggle fullscreen, Text fullscreenValue) = ToggleRow(panel.transform, "PantallaCompleta", "Pantalla completa", -280f);
            Rule(panel.transform, "Separador", new Vector2(28f, -332f), 924f, MenuPalette.WithAlpha(MenuPalette.Olive, 0.7f));
            Button back = Entry(panel.transform, "Volver", new Vector2(0f, -356f), new Vector2(560f, 64f));
            Chain(new Selectable[] { volume, sensitivity, fullscreen, back });

            Set(options, "volume", volume);
            Set(options, "sensitivity", sensitivity);
            Set(options, "fullscreen", fullscreen);
            Set(options, "back", back);
            Set(options, "volumeValue", volumeValue);
            Set(options, "sensitivityValue", sensitivityValue);
            Set(options, "fullscreenValue", fullscreenValue);
            panel.SetActive(false);
            return options;
        }

        /// <summary>
        /// Capítulos (P58): the options' backing, edge and heading, one row per level of the GDD (its title, and its state
        /// beside it, which ChapterSelectPanel writes), a rule and Volver.
        /// </summary>
        private static ChapterSelectPanel Chapters(Transform parent)
        {
            GameObject panel = Node(parent, "Capitulos");
            Place(panel, Vector2.zero, Vector2.zero, new Vector2(160f, 110f), new Vector2(980f, 450f));
            ((RectTransform)panel.transform).pivot = Vector2.zero;
            var select = panel.AddComponent<ChapterSelectPanel>();
            GameObject backing = Node(panel.transform, "Fondo");
            Stretch(backing);
            ((RectTransform)backing.transform).offsetMin = new Vector2(-28f, -20f);
            ((RectTransform)backing.transform).offsetMax = new Vector2(28f, 20f);
            var backImg = backing.AddComponent<Image>();
            backImg.color = MenuPalette.WithAlpha(MenuPalette.Ink, 0.85f);
            backImg.raycastTarget = false;
            Rule(panel.transform, "Borde", new Vector2(-28f, 20f), 1036f, MenuPalette.Olive);
            Text heading = Label(panel.transform, "Encabezado", "Capítulos", _brush, 46, MenuPalette.White, TextAnchor.MiddleLeft);
            Place(heading.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(328f, -36f), new Vector2(600f, 60f));
            Shadowed(heading);

            string[] files = CampaignSetup.LevelFiles;
            var rows = new Button[files.Length];
            var states = new Text[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                var chapter = AssetDatabase.LoadAssetAtPath<ChapterData>($"{CampaignSetup.DataFolder}/{files[i]}.asset");
                string title = $"Nivel {i + 1}: {(chapter != null ? chapter.Title : files[i])}";
                float top = -92f - 80f * i;
                rows[i] = Entry(panel.transform, title, new Vector2(0f, top), new Vector2(700f, 64f));
                states[i] = ValueLabel(panel.transform, "Estado_" + files[i], 720f, top - 32f, 230f);
            }
            Rule(panel.transform, "Separador", new Vector2(28f, -332f), 924f, MenuPalette.WithAlpha(MenuPalette.Olive, 0.7f));
            Button back = Entry(panel.transform, "Volver", new Vector2(0f, -356f), new Vector2(560f, 64f));

            var so = new SerializedObject(select);
            SerializedProperty chapters = so.FindProperty("chapters"), stateList = so.FindProperty("states"), names = so.FindProperty("chapterNames");
            chapters.arraySize = stateList.arraySize = names.arraySize = files.Length;
            for (int i = 0; i < files.Length; i++)
            {
                chapters.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
                stateList.GetArrayElementAtIndex(i).objectReferenceValue = states[i];
                names.GetArrayElementAtIndex(i).stringValue = files[i];
            }
            so.FindProperty("back").objectReferenceValue = back;
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.SetActive(false);
            return select;
        }

        /// <summary>A thin horizontal line from <paramref name="topLeft"/> (relative to the parent's top left).</summary>
        private static void Rule(Transform parent, string name, Vector2 topLeft, float width, Color color)
        {
            GameObject line = Node(parent, name);
            Place(line, new Vector2(0f, 1f), new Vector2(0f, 1f), topLeft + new Vector2(width * 0.5f, -1f), new Vector2(width, 2f));
            var img = line.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        // Where the controls and their values start in an options row (the labels take 28–408)
        private const float ControlX = 420f, ValueX = 820f;

        private static Text RowLabel(Transform parent, string text, float y)
        {
            Text label = Label(parent, "Etiqueta_" + text, text, _brush, 32, MenuPalette.White, TextAnchor.MiddleLeft);
            Place(label.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f + 190f, y), new Vector2(380f, 52f));
            Shadowed(label);
            return label;
        }

        /// <summary>The value shown beside a control (OptionsPanel writes it).</summary>
        private static Text ValueLabel(Transform parent, string name, float x, float y, float width)
        {
            Text value = Label(parent, "Valor_" + name, "", _plain, 30, MenuPalette.WithAlpha(MenuPalette.White, 0.85f), TextAnchor.MiddleLeft);
            Place(value.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + width * 0.5f, y), new Vector2(width, 52f));
            return value;
        }

        private static (Slider, Text) SliderRow(Transform parent, string name, string text, float y)
        {
            RowLabel(parent, text, y);
            GameObject go = Node(parent, name);
            const float width = 380f;
            // The whole 44 px row takes the pointer (its hit area); the track is a 10 px band in the middle
            Place(go, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ControlX + width * 0.5f, y), new Vector2(width, 44f));
            HitArea(go);
            GameObject track = Node(go.transform, "Pista");
            Stretch(track);
            ((RectTransform)track.transform).anchorMin = new Vector2(0f, 0.386f);
            ((RectTransform)track.transform).anchorMax = new Vector2(1f, 0.614f);
            var trackImg = track.AddComponent<Image>();
            trackImg.color = MenuPalette.Shade(MenuPalette.Olive, 0.45f);
            trackImg.raycastTarget = false;
            GameObject fillArea = Node(go.transform, "Relleno");
            Stretch(fillArea);
            ((RectTransform)fillArea.transform).anchorMin = new Vector2(0f, 0.386f);
            ((RectTransform)fillArea.transform).anchorMax = new Vector2(1f, 0.614f);
            GameObject fill = Node(fillArea.transform, "Barra");
            Stretch(fill);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = MenuPalette.Olive;
            fillImg.raycastTarget = false;
            // The handle travels inside the track's ends, so at 0 and 100 % it does not stick out
            GameObject handleArea = Node(go.transform, "Recorrido");
            Stretch(handleArea);
            ((RectTransform)handleArea.transform).offsetMin = new Vector2(11f, 4f);
            ((RectTransform)handleArea.transform).offsetMax = new Vector2(-11f, -4f);
            GameObject handle = Node(handleArea.transform, "Mando");
            Place(handle, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(22f, 0f));
            var knob = handle.AddComponent<Image>();
            knob.color = MenuPalette.White;
            var slider = go.AddComponent<Slider>();
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = (RectTransform)handle.transform;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.colors = Tint(MenuPalette.White);
            return (slider, ValueLabel(parent, name, ValueX, y, 140f));
        }

        private static (Toggle, Text) ToggleRow(Transform parent, string name, string text, float y)
        {
            RowLabel(parent, text, y);
            GameObject go = Node(parent, name);
            Place(go, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ControlX + 22f, y), new Vector2(44f, 44f));
            var box = go.AddComponent<Image>();
            box.color = MenuPalette.White;
            GameObject inner = Node(go.transform, "Fondo");
            Stretch(inner);
            ((RectTransform)inner.transform).offsetMin = new Vector2(4f, 4f);
            ((RectTransform)inner.transform).offsetMax = new Vector2(-4f, -4f);
            var innerImg = inner.AddComponent<Image>();
            innerImg.color = MenuPalette.Ink;
            innerImg.raycastTarget = false;
            // On: a golden square fills the box (with Activada beside it); off: the box stays empty
            GameObject check = Node(inner.transform, "Marca");
            Stretch(check);
            ((RectTransform)check.transform).offsetMin = new Vector2(5f, 5f);
            ((RectTransform)check.transform).offsetMax = new Vector2(-5f, -5f);
            var checkImg = check.AddComponent<Image>();
            checkImg.color = MenuPalette.Gold;
            checkImg.raycastTarget = false;
            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = checkImg;
            toggle.colors = Tint(MenuPalette.White);
            return (toggle, ValueLabel(parent, name, ControlX + 70f, y, 260f));
        }

        /// <summary>
        /// A transparent graphic over the whole control that takes the pointer (P48): the texts are not raycast
        /// targets, so without it a click on an entry reached nothing.
        /// </summary>
        private static void HitArea(GameObject go)
        {
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
        }

        /// <summary>A soft Ink shadow under a text, so it reads over the bright parts of the pictures.</summary>
        private static void Shadowed(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = MenuPalette.WithAlpha(MenuPalette.Ink, 0.75f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        /// <summary>The control states: white at rest, golden when selected (also under the pointer), with no fade.</summary>
        private static ColorBlock Tint(Color normal)
        {
            ColorBlock c = ColorBlock.defaultColorBlock;
            c.normalColor = normal;
            c.highlightedColor = MenuPalette.Gold;
            c.selectedColor = MenuPalette.Gold;
            c.pressedColor = MenuPalette.Shade(MenuPalette.Gold, 0.8f);
            c.disabledColor = MenuPalette.WithAlpha(normal, 0.4f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0f;
            return c;
        }

        private static void Chain(IList<Selectable> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Navigation nav = items[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i > 0 ? items[i - 1] : null;
                nav.selectOnDown = i < items.Count - 1 ? items[i + 1] : null;
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
                items[i].navigation = nav;
            }
        }

        private static void Chain(Button[] buttons) => Chain(System.Array.ConvertAll(buttons, b => (Selectable)b));

        private static Text Label(Transform parent, string name, string text, Font font, int size, Color color, TextAnchor anchor)
        {
            GameObject go = Node(parent, name);
            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static GameObject Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _uiLayer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Place(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        private static void Stretch(GameObject go)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void Set(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─── Textures, build settings and validation ─────────────────────────────────

        /// <summary>
        /// The fallback background (Ink at the top to a dark Olive below), the menu's veil (dark top and bottom, clear
        /// middle, and a soft dark patch behind the entries, bottom left: the menu's picture has bright water there) and
        /// the pause's veil (P48: dark on the left, where the entries are, fading out before the emblem, and a band at
        /// the top under the logo).
        /// </summary>
        private static void BuildTextures()
        {
            const int w = 64, h = 256;
            var gradient = new Texture2D(2, h, TextureFormat.RGBA32, false);
            var shade = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pauseShade = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float v = y / (h - 1f); // 0 bottom, 1 top
                Color c = Color.Lerp(MenuPalette.Shade(MenuPalette.Olive, 0.55f), MenuPalette.Ink, v);
                float bands = Mathf.Max(Mathf.SmoothStep(0f, 0.6f, (v - 0.55f) / 0.45f), Mathf.SmoothStep(0f, 0.55f, (0.45f - v) / 0.45f));
                for (int x = 0; x < 2; x++) gradient.SetPixel(x, y, c);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f);
                    // Wide enough for the options' values too (P48)
                    float d = new Vector2((u - 0.16f) / 0.42f, (v - 0.26f) / 0.34f).magnitude;
                    // Strong at its core: the UI blends in linear space, where 0.5 darkens the bright water by a quarter
                    float patch = 0.92f * (1f - Smooth(0.35f, 1f, d));
                    shade.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(bands, patch)));
                    float left = 0.85f * (1f - Smooth(0.22f, 0.5f, u));
                    float top = 0.55f * Smooth(0.7f, 1f, v);
                    pauseShade.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(left, top)));
                }
            }
            SavePng(gradient, GradientPath);
            SavePng(shade, ShadePath);
            SavePng(pauseShade, PauseShadePath);
        }

        /// <summary>
        /// The classic smoothstep: 0 at <paramref name="edge0"/>, 1 at <paramref name="edge1"/>, smooth between. (Unity's
        /// Mathf.SmoothStep(from, to, t) eases between two values instead: used as an edge test it never reaches 0.)
        /// </summary>
        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static void SavePng(Texture2D tex, string path)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        private static void SetBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MenuScenePath, true), // P49: the only start screen, first
            };
            // P51: Viaje right after the menu (SceneFlow.FirstLevelIndex), then the scenery it loads additively: since P52
            // the GDD's levels (the Dojo of P51 stays in the project, out of the build)
            foreach (string name in new[] { "Viaje", "Asentamiento", "Campos", "Bosque", "Montana", "Aldea", "Aldea_Huida", "Capital" })
                if (File.Exists($"Assets/Scenes/{name}.unity")) scenes.Add(new EditorBuildSettingsScene($"Assets/Scenes/{name}.unity", true));
            scenes.Add(new EditorBuildSettingsScene(TestScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static bool Validate()
        {
            bool ok = true;
            void Check(bool condition, string message)
            {
                if (!condition) { Debug.LogError($"{Tag} {message}"); ok = false; }
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefabPath);
            PauseMenu pause = prefab != null ? prefab.GetComponent<PauseMenu>() : null;
            Check(pause != null, "Falta el prefab de pausa");
            if (pause != null)
            {
                var so = new SerializedObject(pause);
                foreach (string f in new[] { "panel", "resume", "restart", "options", "mainMenu", "entries", "optionsPanel" })
                    Check(so.FindProperty(f).objectReferenceValue != null, $"PauseMenu sin {f}");
                Check(prefab.GetComponentInChildren<EventSystem>(true) != null, "El prefab de pausa sin EventSystem");
                Check(AssetDatabase.LoadAssetAtPath<Texture2D>(PauseArtPath) != null, "Falta el dojo de la pausa (PauseDojoRenderer)");
            }
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Check(scenes.Length >= 2 && scenes[0].path == MenuScenePath, "Build Settings: el menú principal no es la primera escena");
            Check(scenes.Length >= 2 && scenes[SceneFlow.FirstLevelIndex].path == (File.Exists(StorySetup.ScenePath) ? StorySetup.ScenePath : TestScenePath),
                  "Build Settings: el nivel de Iniciar no está en SceneFlow.FirstLevelIndex");
            Check(AssetDatabase.LoadAssetAtPath<Texture2D>(TitlePortraitPath) != null && AssetDatabase.LoadAssetAtPath<Texture2D>(TitleLogoPath) != null,
                  "Faltan el retrato o el logotipo del menú principal (MenuArtRenderer y make_title_logo.py)");
            Check(!File.Exists("Assets/Scenes/Title.unity"), "Queda la portada antigua (Title.unity): desde P49 el menú principal es la única pantalla de inicio");
            foreach (string file in CampaignSetup.LevelFiles)
                Check(AssetDatabase.LoadAssetAtPath<ChapterData>($"{CampaignSetup.DataFolder}/{file}.asset") != null, $"Capítulos: falta el nivel {file} (CampaignSetup)");
            return ok;
        }

        private static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
