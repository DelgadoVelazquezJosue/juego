using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds Dorian's journey (decision P51):
    ///  - Assets/Data/Story: the chapters (Cap1_Comienzo in the Dojo, Cap2_Tragedia in the Bosque, Cap3_Despertar in
    ///    the Aldea, Cap4_Guerrero in the Fortaleza), the ages (Edad_Nino, Edad_Adulto), the looks of the valley
    ///    (Bosque_Atardecer, the forest's golden evening that also shows the dojo's autumn; Dojo_Primavera, the
    ///    dojo's spring morning), the lines (Lineas/) and the bokken's blow (Golpe_Bokken); a chapter whose scenes
    ///    are not in the build is skipped (today chapters 3 and 4);
    ///  - Assets/Scenes/Viaje.unity, the persistent scene Iniciar loads and the only active one: GameManager, Main
    ///    Camera, the Spawner (at the forest's entrance; the director moves the player to the chapter's start), the
    ///    only sun, the LevelPost volume, the pause, the narrator, the subtitles, the EnvironmentDirector and the
    ///    StoryDirector and the full-screen fade (ScreenFade). Its RenderSettings start as Bosque_Atardecer with the forest's sky (Cielo.mat).
    ///    Since P52 the director plays the GDD's three levels (CampaignSetup), not Dorian's chapters (P51, paused: their
    ///    data stays for the Dojo), knows the yari for the saved games and Viaje carries the credits (EndCredits) and the
    ///    music (MusicDirector, with the WAVs of Assets/Audio/Generated/Music). Since P53 it carries the death screen
    ///    (DeathScreen: HAS CAÍDO and REINTENTAR).
    /// Regenerating keeps the assets' GUIDs. Needs the forest built first (its sky). Then MenuSetup places the pause
    /// and orders Build Settings. Menu: Tools → Warrior Woke → Construir Viaje. Batch: -executeMethod
    /// WarriorWoke.EditorTools.StorySetup.BuildBatch (it exits by itself).
    /// </summary>
    internal static class StorySetup
    {
        private const string Tag = "[Viaje]";
        public const string ScenePath = "Assets/Scenes/Viaje.unity";
        public const string DataFolder = "Assets/Data/Story";
        public const string ForestEveningPath = DataFolder + "/Bosque_Atardecer.asset";
        public const string LinesFolder = DataFolder + "/Lineas";
        private const string KatanaPath = "Assets/Data/Weapons/Katana.asset";
        /// <summary>The bokken's blow on the dummies (chapter 1), heard again at the first blow of the attack on the village (spec §6).</summary>
        public const string BokkenHitCueName = "Golpe_Bokken";
        private const string CuesFolder = "Assets/Data/Audio/Cues";
        private const string WoodCuePath = CuesFolder + "/Block_Heavy.asset";
        /// <summary>The autumn trees of the dojo (T1); the forest's evening shows them too, so chapter 2 keeps them.</summary>
        public const string AutumnGroup = "Otono", SpringGroup = "Primavera";
        private const string SubtitleFontPath = "Assets/ThirdParty/Fonts/ShipporiMincho/ShipporiMincho-Regular.ttf";
        private const string BrushFontPath = "Assets/ThirdParty/Fonts/YujiMai/YujiMai-Regular.ttf";

        [MenuItem("Tools/Warrior Woke/Construir Viaje")]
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
            if (!BuildData(out _)) return false;
            ChapterData[] levels = CampaignSetup.Build(); // P52: the director plays the GDD's levels
            ParchmentArt.Build(); // P53: the narration's parchment (Resources/UI/Pergamino)
            BuildScene(System.Array.ConvertAll(levels, c => AssetDatabase.GetAssetPath(c)));
            bool ok = Validate();
            Debug.Log(ok ? $"{Tag} Viaje construido en {ScenePath} y {DataFolder}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        /// <summary>
        /// The journey's data in Assets/Data/Story (the chapters, the ages, the looks, the lines) and the bokken's blow.
        /// DojoLevelBuilder calls it too: its sequences point at these assets.
        /// </summary>
        public static bool BuildData(out ChapterData[] made)
        {
            made = null;
            var sky = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            if (sky == null) { Debug.LogError($"{Tag} Falta {ForestLevelBuilder.SkyPath}: construye el bosque primero."); return false; }
            Ensure(DataFolder);
            Ensure(LinesFolder);

            var child = Asset<AgeProfile>("Edad_Nino");
            child.DisplayName = "Niño";
            child.Tint = new Color(1.25f, 1.2f, 1.1f); // lighter clothes
            var adult = Asset<AgeProfile>("Edad_Adulto");
            adult.DisplayName = "Adulto";
            adult.Tint = Color.white;

            var evening = Asset<EnvironmentState>("Bosque_Atardecer");
            evening.SunEuler = new Vector3(18f, 62f, 0f); // a low golden sun from the south-west
            evening.SunColor = new Color(1f, 0.84f, 0.56f);
            evening.SunIntensity = 1.15f;
            evening.AmbientSky = new Color(0.66f, 0.61f, 0.42f);
            evening.AmbientEquator = new Color(0.36f, 0.40f, 0.17f);
            evening.AmbientGround = new Color(0.03f, 0.04f, 0.04f);
            evening.FogColor = new Color(0.40f, 0.40f, 0.27f);
            evening.FogDensity = 0.012f;
            evening.SkyTint = new Color(0.62f, 0.56f, 0.40f);
            evening.SkyExposure = 1.1f;
            evening.ActiveGroups = new[] { AutumnGroup };

            // The dojo in spring, in the morning: a higher, whiter sun from the east, a clear sky and a light haze
            var spring = Asset<EnvironmentState>("Dojo_Primavera");
            spring.SunEuler = new Vector3(34f, 115f, 0f);
            spring.SunColor = new Color(1f, 0.95f, 0.86f);
            spring.SunIntensity = 1.25f;
            spring.AmbientSky = new Color(0.62f, 0.66f, 0.70f);
            spring.AmbientEquator = new Color(0.42f, 0.44f, 0.36f);
            spring.AmbientGround = new Color(0.05f, 0.05f, 0.05f);
            spring.FogColor = new Color(0.62f, 0.66f, 0.68f);
            spring.FogDensity = 0.008f;
            spring.SkyTint = new Color(0.50f, 0.56f, 0.62f);
            spring.SkyExposure = 1.2f;
            spring.ActiveGroups = new[] { SpringGroup };

            // Chapter 1's lines (provisional Spanish; the script of task 10 gives the final text and the voice)
            NarrationLine intro = Line("C1_Intro", "Tenía ocho años cuando el maestro Ishida me puso un bokken en las manos.");
            Line("C1_Entrega", "La espada protege, no castiga. Con esas palabras, el maestro me entregó su katana.");
            Line("C1_Camino", "Once años después volvía a casa, a Kiri, por el sendero del bosque.");

            var bokken = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponSetup.BokkenData);
            if (bokken == null) { Debug.LogError($"{Tag} Falta {WeaponSetup.BokkenData}: corre WeaponSetup primero."); return false; }
            if (!BokkenHit(bokken)) return false;

            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(KatanaPath);
            if (katana == null) { Debug.LogError($"{Tag} Falta {KatanaPath}"); return false; }
            made = new[]
            {
                Chapter("Cap1_Comienzo", "El comienzo", new[] { "Dojo" }, DojoLevelBuilder.StartId, child, spring, bokken, intro),
                Chapter("Cap2_Tragedia", "La tragedia", new[] { "Bosque" }, ForestLevelBuilder.StartId, adult, evening, katana, null),
                Chapter("Cap3_Despertar", "El despertar", new[] { "Aldea" }, "Cap3_Inicio", adult, null, null, null),
                Chapter("Cap4_Guerrero", "El despertar del guerrero", new[] { "Fortaleza" }, "Cap4_Inicio", adult, null, katana, null),
            };
            foreach (Object o in new Object[] { child, adult, evening, spring }) EditorUtility.SetDirty(o);
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>A line of narration (story priority), created if missing; its Spanish text is set again.</summary>
        private static NarrationLine Line(string id, string spanish)
        {
            var line = Asset<NarrationLine>(id, LinesFolder);
            line.Id = id;
            line.Spanish = spanish;
            line.Priority = NarrationPriority.Story;
            EditorUtility.SetDirty(line);
            return line;
        }

        /// <summary>The line <paramref name="id"/> made by BuildData.</summary>
        public static NarrationLine LoadLine(string id) => AssetDatabase.LoadAssetAtPath<NarrationLine>($"{LinesFolder}/{id}.asset");

        /// <summary>
        /// Golpe_Bokken: the dry knock of wood on straw, the heavy wood impacts (Kenney, CC0) of Block_Heavy a little
        /// higher, as the bokken's own impact (WeaponData.HitCue).
        /// </summary>
        private static bool BokkenHit(WeaponData bokken)
        {
            var wood = AssetDatabase.LoadAssetAtPath<SoundCue>(WoodCuePath);
            if (wood == null) { Debug.LogError($"{Tag} Falta {WoodCuePath}: corre FeedbackSetup primero."); return false; }
            string path = $"{CuesFolder}/{BokkenHitCueName}.asset";
            var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
            if (cue == null)
            {
                cue = ScriptableObject.CreateInstance<SoundCue>();
                AssetDatabase.CreateAsset(cue, path);
            }
            cue.clips = (AudioClip[])wood.clips.Clone();
            cue.volume = 0.9f;
            cue.pitch = new Vector2(1.08f, 1.2f);
            cue.spatialBlend = 0.8f;
            cue.category = SoundCategory.Combat;
            cue.priority = 30;
            cue.maxVoices = 3;
            cue.minInterval = 0.04f;
            EditorUtility.SetDirty(cue);
            var so = new SerializedObject(bokken);
            so.FindProperty("hitCue").objectReferenceValue = cue;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>
        /// T1 (spec §6): the camera follows the bokken's blade while Dorian grows up and the courtyard turns to autumn,
        /// then Ishida gives him his katana; the gate opens (<paramref name="openGate"/> fills that Event step with the
        /// Dojo's gate) and the forest starts loading while he is already free.
        /// </summary>
        public static StorySequence.Step[] T1Steps(System.Action<StorySequence.Step> openGate)
        {
            var evening = AssetDatabase.LoadAssetAtPath<EnvironmentState>(ForestEveningPath);
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(KatanaPath);
            var open = new StorySequence.Step { Kind = StorySequence.StepKind.Event, OnEvent = new UnityEngine.Events.UnityEvent() };
            openGate(open);
            return new[]
            {
                new StorySequence.Step { Kind = StorySequence.StepKind.Lock },
                new StorySequence.Step { Kind = StorySequence.StepKind.FollowShot, Target = "Bokken", Position = new Vector3(0.9f, 0.35f, 0.9f), Seconds = 1.2f },
                new StorySequence.Step { Kind = StorySequence.StepKind.Wait, Seconds = 0.6f },
                new StorySequence.Step { Kind = StorySequence.StepKind.Age, Age = null },
                new StorySequence.Step { Kind = StorySequence.StepKind.State, State = evening, Seconds = 2f },
                new StorySequence.Step { Kind = StorySequence.StepKind.Wait, Seconds = 2f },
                new StorySequence.Step { Kind = StorySequence.StepKind.EndShot, Seconds = 1f },
                new StorySequence.Step { Kind = StorySequence.StepKind.Say, Line = LoadLine("C1_Entrega") },
                new StorySequence.Step { Kind = StorySequence.StepKind.Equip, Weapon = katana },
                open,
                new StorySequence.Step { Kind = StorySequence.StepKind.Unlock },
                new StorySequence.Step { Kind = StorySequence.StepKind.Preload, Chapter = 1 },
            };
        }

        /// <summary>T1b (spec §6): through the dojo's gate chapter 2 begins where Dorian walks, the voice over the path.</summary>
        public static StorySequence.Step[] T1bSteps() => new[]
        {
            new StorySequence.Step { Kind = StorySequence.StepKind.Preload, Chapter = 1 },
            new StorySequence.Step { Kind = StorySequence.StepKind.BeginChapter, Chapter = 1, Value = 0f },
            new StorySequence.Step { Kind = StorySequence.StepKind.Say, Line = LoadLine("C1_Camino") },
        };

        private static ChapterData Chapter(string file, string title, string[] scenes, string start, AgeProfile age, EnvironmentState state, WeaponData weapon, NarrationLine intro)
        {
            var c = Asset<ChapterData>(file);
            c.Title = title;
            c.Scenes = scenes;
            c.StartPoint = start;
            c.Age = age;
            c.State = state;
            c.StartWeapon = weapon;
            c.Intro = intro != null ? new[] { intro } : new NarrationLine[0];
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>The scene, from the saved assets (a new scene unloads the ones held in memory).</summary>
        private static void BuildScene(string[] chapterPaths)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(ForestLevelBuilder.SkyPath);
            var look = AssetDatabase.LoadAssetAtPath<EnvironmentState>(ForestEveningPath);
            ChapterData[] chapters = System.Array.ConvertAll(chapterPaths, AssetDatabase.LoadAssetAtPath<ChapterData>);
            GameObject Instance(string path) => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            Instance("Assets/Prefabs/GameManager.prefab");
            Instance("Assets/Prefabs/Main Camera.prefab");
            GameObject spawner = Instance("Assets/Prefabs/Spawner.prefab");
            spawner.transform.SetPositionAndRotation(ForestLevelBuilder.SpawnPosition, Quaternion.identity);

            Light sun = Instance("Assets/Prefabs/Directional Light.prefab").GetComponent<Light>();
            sun.name = "Sol";
            RenderSettings.skybox = sky;
            ApplyState(look, sun);

            var post = new GameObject(FeedbackSetup.PostObjectName);
            var volume = post.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(FeedbackSetup.LevelPostPath);

            var pause = AssetDatabase.LoadAssetAtPath<GameObject>(MenuSetup.PausePrefabPath);
            if (pause != null) PrefabUtility.InstantiatePrefab(pause, scene);

            new GameObject("Narrador").AddComponent<Narrator>();
            var subtitles = new GameObject("Subtitulos").AddComponent<Subtitles>();
            var so = new SerializedObject(subtitles);
            so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(SubtitleFontPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("Ambiente").AddComponent<EnvironmentDirector>().Sun = sun;
            var director = new GameObject("Director").AddComponent<StoryDirector>();
            director.Chapters = chapters;
            // The weapons a saved game can name (P52)
            director.Weapons = System.Array.FindAll(new[] { KatanaPath, WeaponSetup.KanaboData, WeaponSetup.YariData, WeaponSetup.BokkenData },
                p => AssetDatabase.LoadAssetAtPath<WeaponData>(p) != null).Select(AssetDatabase.LoadAssetAtPath<WeaponData>).ToArray();
            new GameObject("Fundido").AddComponent<ScreenFade>();
            // The music (P52): exploration, combat and the boss's; each level's ambience comes from its ChapterData
            var music = new GameObject("Musica").AddComponent<MusicDirector>();
            music.Exploration = CampaignSetup.Clip("Exploracion");
            music.Combat = CampaignSetup.Clip("Combate");
            music.Boss = CampaignSetup.Clip("Jefe");
            // The credits after the last level (P52)
            var credits = new GameObject("Creditos").AddComponent<EndCredits>();
            credits.Text = CampaignSetup.CreditsText;
            var cso = new SerializedObject(credits);
            cso.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(SubtitleFontPath);
            cso.ApplyModifiedPropertiesWithoutUndo();
            // The death screen (P53): HAS CAÍDO and REINTENTAR, in the menus' brush font
            var death = new GameObject("Muerte").AddComponent<DeathScreen>();
            var dso = new SerializedObject(death);
            dso.FindProperty("brushFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            dso.FindProperty("textFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(SubtitleFontPath);
            dso.ApplyModifiedPropertiesWithoutUndo();
            // The loading screen (2026-11-18): the logo, the level's title and tip, and the load's bar
            var loading = new GameObject("Carga").AddComponent<LoadingScreen>();
            var lso = new SerializedObject(loading);
            lso.FindProperty("logo").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(MenuSetup.TitleLogoPath);
            lso.FindProperty("brushFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            lso.FindProperty("textFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(SubtitleFontPath);
            lso.ApplyModifiedPropertiesWithoutUndo();
            // The checkpoint's notice (2026-11-28): the logo and "Punto de control" in a corner when one activates
            var notice = new GameObject("Aviso_Checkpoint").AddComponent<CheckpointNotice>();
            var nso = new SerializedObject(notice);
            nso.FindProperty("logo").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(MenuSetup.TitleLogoPath);
            nso.FindProperty("brushFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            nso.ApplyModifiedPropertiesWithoutUndo();
            // The player's HUD (P63, 2026-11-30): the health dragon and the weapon in the hands at the upper left
            var hud = new GameObject("HUD_Jugador").AddComponent<PlayerHud>();
            var hso = new SerializedObject(hud);
            hso.FindProperty("brushFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            hso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Sets a look at once outside Play Mode (the scene's starting light, the menu's pictures).</summary>
        public static void ApplyState(EnvironmentState s, Light sun)
        {
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(s.SunEuler);
                sun.color = s.SunColor;
                sun.intensity = s.SunIntensity;
                RenderSettings.sun = sun;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.AmbientSky;
            RenderSettings.ambientEquatorColor = s.AmbientEquator;
            RenderSettings.ambientGroundColor = s.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s.FogColor;
            RenderSettings.fogDensity = s.FogDensity;
        }

        private static bool Validate()
        {
            bool ok = true;
            void Check(bool condition, string message)
            {
                if (!condition) { Debug.LogError($"{Tag} {message}"); ok = false; }
            }
            Scene scene = SceneManager.GetActiveScene();
            int suns = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Light l in root.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Directional) suns++;
            Check(suns == 1, $"Viaje debe tener un solo sol ({suns})");
            var director = Object.FindAnyObjectByType<StoryDirector>();
            Check(director != null && director.Chapters.Length == 3 && System.Array.TrueForAll(director.Chapters, c => c != null), $"El director sin los tres niveles del GDD ({(director == null ? "sin director" : string.Join(", ", System.Array.ConvertAll(director.Chapters, c => c != null ? c.name : "null")))})");
            Check(Object.FindAnyObjectByType<EnvironmentDirector>()?.Sun != null, "El EnvironmentDirector sin sol");
            Check(Object.FindAnyObjectByType<Narrator>() != null && Object.FindAnyObjectByType<Subtitles>() != null && Object.FindAnyObjectByType<ScreenFade>() != null,
                  "Faltan el narrador, los subtítulos o el fundido");
            var musicDirector = Object.FindAnyObjectByType<MusicDirector>();
            Check(musicDirector != null && musicDirector.Exploration != null && musicDirector.Combat != null && musicDirector.Boss != null,
                  "Falta el director de música o alguna de sus pistas");
            Check(director != null && System.Array.TrueForAll(director.Chapters, c => c == null || c.Ambience != null), "Algún nivel sin ambiente");
            Check(Object.FindAnyObjectByType<DeathScreen>() != null, "Falta la pantalla de muerte");
            Check(Object.FindAnyObjectByType<LoadingScreen>() != null, "Falta la pantalla de carga");
            Check(Object.FindAnyObjectByType<EndCredits>() != null && !string.IsNullOrEmpty(Object.FindAnyObjectByType<EndCredits>().Text), "Faltan los créditos");
            return ok;
        }

        /// <summary>The asset at DataFolder/<paramref name="name"/>.asset, created if missing (an existing one keeps its GUID).</summary>
        private static T Asset<T>(string name, string folder = DataFolder) where T : ScriptableObject
        {
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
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
