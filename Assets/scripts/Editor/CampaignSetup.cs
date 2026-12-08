using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The GDD's campaign (decision P52): the three levels the StoryDirector of Viaje plays, as ChapterData in
    /// Assets/Data/Campaign, with their entry texts (NarrationLine without a voice, only the subtitle; Lineas/), and the
    /// credits' text. Every level starts unarmed (GDD: weapons are picked up). A level whose scenes are not in Build
    /// Settings is skipped:
    ///  - Nivel1_Campos: the settlement, the fields, the forest and the mountain (Asentamiento, Campos, Bosque and, since
    ///    2026-11-16, Montana, whose summit shows the village of level 2 far away), from N1_Inicio in the settlement since
    ///    P53, at night since 2026-11-18 (Nivel1_Noche);
    ///  - Nivel2_Aldea: the destroyed village and the rival clan's leader (Aldea, task 8);
    ///  - Nivel3_Capital: the capital, the Commander and the family (Capital, task 9).
    /// Each level declares its ambience (Assets/Audio/Generated/Music, synth_music.py): wind in the fields, fire in the
    /// village, a distant battle in the capital. StorySetup calls it when it builds Viaje. Regenerating keeps the GUIDs.
    /// </summary>
    internal static class CampaignSetup
    {
        private const string Tag = "[Campaña]";
        public const string DataFolder = "Assets/Data/Campaign";
        /// <summary>The GDD's three levels in order, by file (the main menu's Capítulos lists them, P58).</summary>
        public static readonly string[] LevelFiles = { "Nivel1_Campos", "Nivel2_Aldea", "Nivel3_Capital" };
        /// <summary>The looks of level 1's closed places (2026-11-16, EnvironmentZone): the settlement's street and the forest's path.</summary>
        public const string StreetStatePath = DataFolder + "/Asentamiento_Calle.asset", ForestStatePath = DataFolder + "/Bosque_Sombra.asset";
        /// <summary>The mountain's summit (2026-11-16): the dawn's light with a thin haze, so the village far away is seen.</summary>
        public const string SummitStatePath = DataFolder + "/Montana_Cima.asset";
        /// <summary>The light of the mountain's climb (2026-11-28, EnvironmentZone of MontanaLevelBuilder).</summary>
        public const string ClimbStatePath = DataFolder + "/Montana_Subida.asset";
        /// <summary>(2026-12-02) the haze thinned at the cave's mouth of level 2 (Aldea_Huida), to see the capital.</summary>
        public const string HorizonStatePath = DataFolder + "/Aldea_Horizonte.asset";
        public const string LinesFolder = DataFolder + "/Lineas";
        /// <summary>Level 1's light (2026-11-18: the night; it was Campos_Amanecer, renamed keeping its GUID).</summary>
        public const string Level1StateName = "Nivel1_Noche";
        /// <summary>The music and the ambiences (P52), made by Assets/Audio/Generated/synth_music.py.</summary>
        public const string MusicFolder = "Assets/Audio/Generated/Music";

        /// <summary>The clip <paramref name="name"/>.wav of <see cref="MusicFolder"/> (null and an error if missing).</summary>
        public static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicFolder}/{name}.wav");
            if (clip == null) Debug.LogError($"{Tag} Falta {MusicFolder}/{name}.wav: corre synth_music.py.");
            return clip;
        }

        /// <summary>
        /// The team, as the credits name it (Axel, 2026-11-27: Josue Jafet, Laura Perez and Angel Gustavo's full name were
        /// missing; 2026-12-02: everyone's full name; alphabetical, spelled as given).
        /// </summary>
        public static readonly string[] Team =
        {
            "Alan Yahir Canchola Aguilar", "Angel Gustavo Ortuño Rogel", "Axel Solano Castillo", "Josue Jafet Delgado Velazques", "Laura Lizet Pérez Bosques",
        };

        /// <summary>The credits (CC BY 4.0 asks for the authors, the models and that they were modified).</summary>
        public static readonly string CreditsText =
            "AWAKENED WARRIOR\n\n" +
            "Un juego de\n" + string.Join("\n", Team) + "\n\n" +
            "UTEZ, Desarrollo de videojuegos\n\n\n" +
            "MODELOS (Sketchfab, CC BY 4.0, modificados)\n" +
            "samurai, de Xiaoyuyao\nNINJA - RAW SCAN, de Colin.Greenall\nCult Member (Enemy Character), de DivyeSh.PanchAl\n" +
            "Night Hunter Assassin - Dark Fantasy, de s8819296\nKatana, de joanlahots\nKanabo v1, de Valefor-Kirestal\n" +
            "Tanto Knife Samurai, de apariciosilva3D\n\n" +
            "PROTAGONISTA\nSamurai character, de Marfa4 (Sketchfab, Free Standard)\n\n\n" +
            "ANIMACIÓN\n" +
            "CMU Graphics Lab Motion Capture Database\n100STYLE (CC BY 4.0)\nOpen Motion Project, de ACCAD / The Ohio State University (CC BY 3.0)\n" +
            "Kinematica Demo (Unity Companion License)\nUniversal Animation Library, de Quaternius (CC0)\n" +
            "Dynamic Parkour System (MIT)\nFREE Low Poly Human - RPG Character\n\n" +
            "SONIDO\nKenney y OpenGameArt (CC0)\nEfectos y música sintetizados por el equipo\n\n" +
            "TIPOGRAFÍAS\nShippori Mincho y Yuji Mai (SIL Open Font License)\n\n\n" +
            "Gracias por jugar";

        /// <summary>The levels, created or updated (GUIDs kept), in their order.</summary>
        public static ChapterData[] Build()
        {
            Ensure(DataFolder);
            Ensure(LinesFolder);
            // Level 1 at night (Axel, 2026-11-18: the escape from the burning settlement is a night mission): a cold moon
            // where the dawn's sun was (the forest's shafts keep their direction), dark blue air and a haze lit by the fires
            var dawn = Asset<EnvironmentState>(Level1StateName, DataFolder);
            dawn.SunEuler = new Vector3(24f, 100f, 0f);
            dawn.SunColor = new Color(0.62f, 0.72f, 1f);
            dawn.SunIntensity = 0.6f;   // (2026-11-20) a full moon: the whole level reads at night
            dawn.AmbientSky = new Color(0.32f, 0.37f, 0.5f);
            dawn.AmbientEquator = new Color(0.26f, 0.26f, 0.3f);
            dawn.AmbientGround = new Color(0.07f, 0.07f, 0.09f);
            dawn.FogColor = new Color(0.13f, 0.14f, 0.20f);
            dawn.FogDensity = 0.007f;   // (2026-11-21, Axel: what lies beyond the bounds looked far away) a thinner haze
            dawn.SkyTint = new Color(0.20f, 0.24f, 0.35f);
            dawn.SkyExposure = 0.8f;
            dawn.CloudCover = 0.45f;
            dawn.ActiveGroups = new string[0];
            EditorUtility.SetDirty(dawn);
            BuildZoneStates();
            BuildSummitState();
            BuildClimbState();
            // Level 2 by day: the village is still smoking, grey light (GDD §8)
            var day = Asset<EnvironmentState>("Aldea_Dia", DataFolder);
            day.SunEuler = new Vector3(34f, 150f, 0f);
            day.SunColor = new Color(1f, 0.93f, 0.82f);
            day.SunIntensity = 1f;
            day.AmbientSky = new Color(0.62f, 0.64f, 0.66f);
            day.AmbientEquator = new Color(0.44f, 0.44f, 0.40f);
            day.AmbientGround = new Color(0.08f, 0.07f, 0.06f);
            day.FogColor = new Color(0.66f, 0.66f, 0.64f);
            day.FogDensity = 0.012f;
            day.SkyTint = new Color(0.6f, 0.61f, 0.62f);
            day.SkyExposure = 1.1f;
            day.ActiveGroups = new string[0];   // (2026-11-28: the arena's north gate is a SlidingDoor its BossArena opens)
            EditorUtility.SetDirty(day);
            // After the clan leader falls: the village burns (its StateGroup "Fuego" is shown), dusk red under the smoke
            // (2026-11-28, Axel: "que al vencer al jefe se mantenga el mismo clima y no cambie tan repentinamente el color del
            // cielo") the same day: the same sun and sky, only the smoke a little warmer and thicker over the fires
            var fire = Asset<EnvironmentState>("Aldea_Fuego", DataFolder);
            fire.SunEuler = day.SunEuler;
            fire.SunColor = day.SunColor;
            fire.SunIntensity = day.SunIntensity;
            fire.AmbientSky = day.AmbientSky;
            fire.AmbientEquator = new Color(0.47f, 0.43f, 0.38f);
            fire.AmbientGround = day.AmbientGround;
            fire.FogColor = new Color(0.66f, 0.62f, 0.57f);
            fire.FogDensity = 0.014f;
            fire.SkyTint = day.SkyTint;
            fire.SkyExposure = day.SkyExposure;
            fire.ActiveGroups = new[] { "Fuego" };
            EditorUtility.SetDirty(fire);
            // (2026-12-02, Axel: "una cueva con un horizonte donde se vea la capital") at the cave's mouth past the gorge
            // (Aldea_Huida's zone): the village's burning day with the haze thinned, so the capital is seen across the valley
            var horizon = Asset<EnvironmentState>("Aldea_Horizonte", DataFolder);
            horizon.SunEuler = fire.SunEuler;
            horizon.SunColor = fire.SunColor;
            horizon.SunIntensity = fire.SunIntensity;
            horizon.AmbientSky = fire.AmbientSky;
            horizon.AmbientEquator = fire.AmbientEquator;
            horizon.AmbientGround = fire.AmbientGround;
            horizon.FogColor = new Color(0.68f, 0.66f, 0.63f);
            horizon.FogDensity = 0.0026f;
            horizon.SkyTint = fire.SkyTint;
            horizon.SkyExposure = fire.SkyExposure;
            horizon.ActiveGroups = new[] { "Fuego" };
            EditorUtility.SetDirty(horizon);
            // Level 3 at night: the capital's walls under a cold moon (GDD §8: "al anochecer")
            var night = Asset<EnvironmentState>("Capital_Noche", DataFolder);
            night.SunEuler = new Vector3(20f, 200f, 0f);
            night.SunColor = new Color(0.6f, 0.7f, 1f);
            night.SunIntensity = 0.35f;
            night.AmbientSky = new Color(0.2f, 0.24f, 0.34f);
            night.AmbientEquator = new Color(0.16f, 0.16f, 0.2f);
            night.AmbientGround = new Color(0.03f, 0.03f, 0.05f);
            night.FogColor = new Color(0.12f, 0.14f, 0.2f);
            night.FogDensity = 0.02f;
            night.SkyTint = new Color(0.2f, 0.24f, 0.35f);
            night.SkyExposure = 0.8f;
            night.ActiveGroups = new string[0];   // (2026-11-28: the courtyard's north gate is a SlidingDoor its BossArena opens)
            EditorUtility.SetDirty(night);
            // (2026-11-29) nothing burns after the Commander: the night stays (the state Capital_Fuego is gone)
            if (AssetDatabase.LoadAssetAtPath<EnvironmentState>($"{DataFolder}/Capital_Fuego.asset") != null)
                AssetDatabase.DeleteAsset($"{DataFolder}/Capital_Fuego.asset");
            // (2026-11-30) the levels' names are no longer dialogue lines: the loading screen shows them (LoadingScreen)
            foreach (string old in new[] { "N1_Titulo", "N2_Titulo", "N3_Titulo" })
                if (AssetDatabase.LoadAssetAtPath<NarrationLine>($"{LinesFolder}/{old}.asset") != null)
                    AssetDatabase.DeleteAsset($"{LinesFolder}/{old}.asset");
            var levels = new[]
            {
                // P53: level 1 begins in the destroyed settlement, south of the fields
                Level("Nivel1_Campos", "Los campos", new[] { "Asentamiento", "Campos", "Bosque", "Montana" }, AsentamientoLevelBuilder.StartId, dawn, Clip("Viento"),
                      Line("N1_Entrada", "Sobreviví a la emboscada. Mi propio clan me traicionó, y el Comandante, mi maestro, me dio por muerto.")),
                // (2026-12-02, Josue) the village and its end, the gorge with the exit to chapter 3 (Aldea_Huida)
                Level("Nivel2_Aldea", "La aldea", new[] { "Aldea", "Aldea_Huida" }, AldeaLevelBuilder.StartId, day, Clip("Fuego"),
                      Line("N2_Entrada", "Mi aldea está destruida y vacía. Mi familia no está.")),
                Level("Nivel3_Capital", "La capital", new[] { "Capital" }, "N3_Inicio", night, Clip("Batalla"),
                      Line("N3_Entrada", "Las murallas de la capital al anochecer. El clan celebra su victoria y mi familia está retenida aquí.")),
            };
            // Level 1's ending (2026-11-16): from the mountain's summit, the village far away (MontanaLevelBuilder plays them)
            Line("N1_Cima", "Al otro lado del valle, el humo sube de mi aldea.");
            Line("N1_Camino", "El camino baja hacia ella. Si mi familia vive, allí empezaré a buscarla.");
            // The line the aldea's boss leaves behind (AldeaLevelBuilder plays it through BossAftermath)
            Line("N2_Arena", "Él dirigió la emboscada. Sabe dónde está mi familia.");
            // (2026-12-02, Axel) his last words when his health reaches zero, before the war horn (BossAftermath.DeathLine)
            // (2026-12-02, Axel: "no debe decir que está herido, solo «Solo esto se reducirá a cenizas»")
            Line("N2_Cenizas", "«Solo esto se reducirá a cenizas.»", LeaderVoice);
            Line("N2_Jefe", "Antes de caer lo dijo: mi familia está retenida en la capital, en manos de mi antiguo clan.");
            // Level 3: the Commander's fall, and the closing line at the last exit (CapitalLevelBuilder plays them)
            // (2026-11-29) the Commander waits in the field of white flowers and, beaten, takes his own life
            Line("N3_Arena", "El Comandante me espera entre las flores. Mi familia está cerca.");
            Line("N3_Remordimiento", "El Comandante se arrodilla: «Te traicioné a ti y a los tuyos. Que mi propia espada pague mi deuda.»", CommanderVoice);
            Line("N3_Jefe", "Se quitó la vida con su propia espada. Ya no queda nadie a quien perseguir.");
            Line("N3_Reencuentro", "Padre. Madre. Hermana. Al fin estamos juntos. Ahora puedo descansar en paz.");
            AssetDatabase.SaveAssets();
            Debug.Log($"{Tag} {levels.Length} niveles en {DataFolder}.");
            return levels;
        }

        /// <summary>The loading screen's tip of each level (2026-11-18), by its file name.</summary>
        public static readonly Dictionary<string, string> LoadingTips = new Dictionary<string, string>
        {
            { "Nivel1_Campos", "Noche. El asentamiento arde: escapa por los tejados. SHIFT corre, ESPACIO salta y trepa, C te agacha o te desliza." },
            { "Nivel2_Aldea", "Busca a tu familia entre las ruinas. Los guardias cierran el paso hasta que caen: clic izquierdo golpe, clic derecho golpe fuerte, los dos a la vez guardia." },
            { "Nivel3_Capital", "Trepa las murallas de la capital, cruza sus patios y enfrenta al Comandante." },
        };

        private static ChapterData Level(string file, string title, string[] scenes, string start, EnvironmentState state, AudioClip ambience, params NarrationLine[] intro)
        {
            var c = Asset<ChapterData>(file, DataFolder);
            c.Title = title;
            c.LoadingTip = LoadingTips.TryGetValue(file, out string tip) ? tip : "";
            c.Scenes = scenes;
            c.StartPoint = start;
            c.Age = null;
            c.State = state;
            c.StartWeapon = null;
            c.Intro = intro;
            c.Ambience = ambience;
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>Pitch of the dialogue box's voice blips (Subtitles): the warrior's, the Commander's, older and deeper, and the village's clan leader's.</summary>
        private const float WarriorVoice = 0.9f, CommanderVoice = 0.7f, LeaderVoice = 0.75f;

        /// <summary>A story line with no voice (its subtitle only), created if missing; its text and its speaker's pitch are set again.</summary>
        private static NarrationLine Line(string id, string spanish, float voicePitch = WarriorVoice)
        {
            var line = Asset<NarrationLine>(id, LinesFolder);
            line.Id = id;
            line.Spanish = spanish;
            line.Japanese = "";
            line.Clip = null;
            line.Priority = NarrationPriority.Story;
            line.VoicePitch = voicePitch;
            EditorUtility.SetDirty(line);
            return line;
        }

        /// <summary>
        /// Level 1's closed places (2026-11-16), created or updated (GUIDs kept): the dawn's sun and sky (the shadows keep
        /// their direction) with less light and a denser haze. Asentamiento_Calle: the narrow street between the burnt walls,
        /// grey with smoke. Bosque_Sombra: the path under the cedars, green. The scenery builders call it too.
        /// </summary>
        public static (EnvironmentState street, EnvironmentState forest) BuildZoneStates()
        {
            Ensure(DataFolder);
            EnvironmentState Zone(string path)
            {
                var z = AssetDatabase.LoadAssetAtPath<EnvironmentState>(path);
                if (z == null)
                {
                    z = ScriptableObject.CreateInstance<EnvironmentState>();
                    AssetDatabase.CreateAsset(z, path);
                }
                z.SunEuler = new Vector3(24f, 100f, 0f);
                z.SkyTint = new Color(0.20f, 0.24f, 0.35f);
                z.SkyExposure = 0.8f;
                z.ActiveGroups = new string[0];
                return z;
            }
            EnvironmentState street = Zone(StreetStatePath);
            street.SunColor = new Color(0.62f, 0.70f, 1f);
            street.SunIntensity = 0.45f;
            street.AmbientSky = new Color(0.36f, 0.3f, 0.28f);   // the fires' glow on the smoke
            street.AmbientEquator = new Color(0.31f, 0.23f, 0.18f);
            street.AmbientGround = new Color(0.08f, 0.06f, 0.05f);
            street.FogColor = new Color(0.20f, 0.15f, 0.13f);
            street.FogDensity = 0.013f;
            street.CloudCover = 0.6f;
            EditorUtility.SetDirty(street);
            EnvironmentState forest = Zone(ForestStatePath);
            forest.SunColor = new Color(0.62f, 0.74f, 1f);
            forest.SunIntensity = 0.5f;
            forest.AmbientSky = new Color(0.25f, 0.31f, 0.33f);
            forest.AmbientEquator = new Color(0.2f, 0.25f, 0.2f);
            forest.AmbientGround = new Color(0.05f, 0.06f, 0.05f);
            forest.FogColor = new Color(0.08f, 0.11f, 0.11f);
            forest.FogDensity = 0.012f;
            forest.CloudCover = 0.45f;
            EditorUtility.SetDirty(forest);
            return (street, forest);
        }

        /// <summary>
        /// The summit of level 1's mountain (2026-11-16, EnvironmentZone of MontanaLevelBuilder), created or updated (GUID
        /// kept): the dawn's sun (the shadows keep their direction), a little more light, and a haze thin enough (0.0018
        /// against the level's 0.012) to see the village 260 m away across the valley.
        /// </summary>
        public static EnvironmentState BuildSummitState()
        {
            Ensure(DataFolder);
            var summit = AssetDatabase.LoadAssetAtPath<EnvironmentState>(SummitStatePath);
            if (summit == null)
            {
                summit = ScriptableObject.CreateInstance<EnvironmentState>();
                AssetDatabase.CreateAsset(summit, SummitStatePath);
            }
            summit.SunEuler = new Vector3(24f, 100f, 0f);
            summit.SunColor = new Color(0.64f, 0.74f, 1f);
            summit.SunIntensity = 0.65f;
            summit.AmbientSky = new Color(0.33f, 0.38f, 0.52f);
            summit.AmbientEquator = new Color(0.26f, 0.26f, 0.31f);
            summit.AmbientGround = new Color(0.04f, 0.04f, 0.06f);
            summit.FogColor = new Color(0.14f, 0.16f, 0.23f);
            summit.FogDensity = 0.0018f;
            summit.SkyTint = new Color(0.20f, 0.24f, 0.35f);
            summit.SkyExposure = 0.8f;
            summit.CloudCover = 0.4f;
            summit.ActiveGroups = new string[0];
            EditorUtility.SetDirty(summit);
            return summit;
        }

        /// <summary>
        /// The climb up level 1's mountain (2026-11-28, Axel: "de repente se hace de noche" and "no se distingue dónde
        /// subir"): its terraces lie between rock walls 20 m high, in the low moon's shadow, and went black. The same moon, with
        /// the sky's light filling the shadows and a thin haze, created or updated (GUID kept).
        /// </summary>
        public static EnvironmentState BuildClimbState()
        {
            Ensure(DataFolder);
            var climb = AssetDatabase.LoadAssetAtPath<EnvironmentState>(ClimbStatePath);
            if (climb == null)
            {
                climb = ScriptableObject.CreateInstance<EnvironmentState>();
                AssetDatabase.CreateAsset(climb, ClimbStatePath);
            }
            climb.SunEuler = new Vector3(24f, 100f, 0f);
            climb.SunColor = new Color(0.64f, 0.74f, 1f);
            climb.SunIntensity = 0.7f;
            climb.AmbientSky = new Color(0.46f, 0.5f, 0.64f);
            climb.AmbientEquator = new Color(0.38f, 0.38f, 0.43f);
            climb.AmbientGround = new Color(0.1f, 0.1f, 0.12f);
            climb.FogColor = new Color(0.16f, 0.18f, 0.25f);
            climb.FogDensity = 0.004f;
            climb.SkyTint = new Color(0.20f, 0.24f, 0.35f);
            climb.SkyExposure = 0.8f;
            climb.CloudCover = 0.4f;
            climb.ActiveGroups = new string[0];
            EditorUtility.SetDirty(climb);
            return climb;
        }

        private static T Asset<T>(string name, string folder) where T : ScriptableObject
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
