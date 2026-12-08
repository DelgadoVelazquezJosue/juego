using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds and wires the game's audiovisual feedback (decision P41), idempotent:
    ///  - the import settings of the effects (Kenney, OpenGameArt and the generated ones) and a SoundCue per
    ///    sound (Data/Audio/Cues), the blows' set (CombatSounds) and one set per character (Characters/);
    ///  - the blood texture of critical health (Art/Feedback/BloodEdge.png, procedural: clear centre, organic
    ///    edge, a few drips) and three Volume profiles (Data/Rendering): the level's grade (LevelPost), the
    ///    critical state (DamageDanger) and a heavy hit's flash (DamageImpact);
    ///  - the prefabs: GameManager (AudioManager, CombatAudio, ImpactEffects with ImpactEffectsSetup's particles, P45), Player (HealthRegen, CharacterAudio), Main
    ///    Camera (DamageFeedback with its overlay and its two volumes, SMAA, skybox) and the five enemies
    ///    (CharacterAudio; EnemySetup also adds it when it rebuilds them);
    ///  - Level-1: a global "PostProcessing" Volume, the fog and the sun (outside ParkourTestArea, so the
    ///    area builder keeps them).
    /// Menu: Tools → Warrior Woke → Configurar Audio y Efectos. Batch: -executeMethod
    /// WarriorWoke.EditorTools.FeedbackSetup.SetupBatch -quit.
    /// </summary>
    internal static class FeedbackSetup
    {
        private const string Tag = "[FeedbackSetup]";
        public const string AudioFolder = "Assets/Data/Audio";
        public const string CuesFolder = AudioFolder + "/Cues";
        public const string CharactersFolder = AudioFolder + "/Characters";
        public const string CombatSoundsPath = AudioFolder + "/CombatSounds.asset";
        public const string RenderingFolder = "Assets/Data/Rendering";
        public const string LevelPostPath = RenderingFolder + "/LevelPost.asset";
        public const string DangerPath = RenderingFolder + "/DamageDanger.asset";
        public const string ImpactPath = RenderingFolder + "/DamageImpact.asset";
        public const string BloodPath = "Assets/Art/Feedback/BloodEdge.png";
        public const string ScenePath = "Assets/Scenes/Level-1.unity";
        public const string PostObjectName = "PostProcessing";
        private const string GameManagerPrefab = "Assets/Prefabs/GameManager.prefab";
        private const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
        public const string CameraPrefab = "Assets/Prefabs/Main Camera.prefab";
        private const string LightPrefab = "Assets/Prefabs/Directional Light.prefab";

        private const string K = "Assets/ThirdParty/Kenney/Audio";
        private const string O = "Assets/ThirdParty/OpenGameArt/Audio";
        private const string G = "Assets/Audio/Generated";
        private static readonly string[] AudioRoots = { K, O, G };

        /// <summary>Enemy archetypes (EnemySetup's asset names) and the player.</summary>
        public static readonly string[] Characters = { "Player", "Ligero", "Pesado", "Arquero", "LiderClan", "Comandante" };

        [MenuItem("Tools/Warrior Woke/Configurar Audio y Efectos")]
        private static void SetupMenu() => Setup();

        public static void SetupBatch()
        {
            bool ok = false;
            try { ok = Setup(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Audio no cue uses any more (P46: the dragged stone of the slide, its whole Kenney Foley pack).</summary>
        private static readonly string[] ObsoleteAudio = { K + "/Foley", K + "/License_FoleySounds.txt" };

        public static bool Setup()
        {
            foreach (string path in ObsoleteAudio)
                if (AssetDatabase.LoadMainAssetAtPath(path) != null && AssetDatabase.DeleteAsset(path))
                    Debug.Log($"[FeedbackSetup] Eliminado {path} (ya no se usa)");
            EnsureFolder(CuesFolder);
            EnsureFolder(CharactersFolder);
            EnsureFolder(RenderingFolder);
            EnsureFolder(Path.GetDirectoryName(BloodPath).Replace('\\', '/'));

            ConfigureAudioImport();
            Dictionary<string, SoundCue> cues = BuildCues();
            CombatSounds combat = BuildCombatSounds(cues);
            Dictionary<string, CharacterSounds> characters = BuildCharacters(cues);
            Texture2D blood = BuildBloodTexture();
            VolumeProfile level = BuildLevelProfile();
            VolumeProfile danger = BuildDangerProfile();
            VolumeProfile impact = BuildImpactProfile();
            AssetDatabase.SaveAssets();

            bool ok = ConfigureGameManager(combat);
            ok &= ConfigurePlayer(characters["Player"]);
            ok &= ConfigureCamera(blood, danger, impact);
            ok &= ConfigureLight();
            foreach (string c in Characters)
                if (c != "Player") ok &= ConfigureEnemyPrefab(c);
            ok &= ConfigureScene(level);
            AssetDatabase.SaveAssets();
            ok &= Validate();
            Debug.Log(ok ? $"{Tag} Audio y efectos configurados: {cues.Count} sonidos, {characters.Count} personajes, postproceso y efectos de daño."
                         : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Audio import ────────────────────────────────────────────────────────────

        /// <summary>
        /// Short effects decompress on load (no decoding when they play); the long ones (deaths, the breathing)
        /// stay compressed in memory. All mono (3D), Vorbis.
        /// </summary>
        private static void ConfigureAudioImport()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", AudioRoots))
                ConfigureClip(AssetDatabase.GUIDToAssetPath(guid));
        }

        /// <summary>
        /// One clip imported as the rest of the game's audio: mono, Vorbis, preloaded. (2026-12-02, Axel: "la música no se
        /// reproduce") level 2's horn and escape music, added after the last audio setup, kept Unity's defaults (no preload).
        /// </summary>
        public static void ConfigureClip(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            AudioClipLoadType load = clip != null && clip.length > 1.2f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            bool changed = !importer.forceToMono || s.loadType != load || s.compressionFormat != AudioCompressionFormat.Vorbis ||
                           Mathf.Abs(s.quality - 0.7f) > 0.01f || !s.preloadAudioData;
            if (!changed) return;
            importer.forceToMono = true;
            s.loadType = load;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
            importer.SaveAndReimport();
        }

        // ─── Cues ────────────────────────────────────────────────────────────────────

        /// <summary>One sound's definition: where its clips are and how it plays.</summary>
        private sealed class CueDef
        {
            public string Name;
            public string[] Clips;
            public float Volume = 1f, Jitter = 0.1f, PitchMin = 0.95f, PitchMax = 1.05f, Spatial = 1f, MinDistance = 3f, MaxDistance = 40f, MinInterval = 0.04f;
            public SoundCategory Category = SoundCategory.Combat;
            public int Priority = 128, MaxVoices = 3;
            public bool Ducks;
            public string Layer;
        }

        private static string[] Files(string folder, params string[] names)
        {
            var list = new string[names.Length];
            for (int i = 0; i < names.Length; i++) list[i] = $"{folder}/{names[i]}.ogg";
            return list;
        }

        private static string[] Range(string folder, string pattern, params int[] numbers)
        {
            var list = new string[numbers.Length];
            for (int i = 0; i < numbers.Length; i++) list[i] = $"{folder}/{string.Format(pattern, numbers[i])}.ogg";
            return list;
        }

        private static string[] Concat(params string[][] parts)
        {
            var list = new List<string>();
            foreach (string[] p in parts) list.AddRange(p);
            return list.ToArray();
        }

        private static List<CueDef> CueDefinitions()
        {
            string hits = O + "/qubodup_hits", swoosh = O + "/qubodup_swooshes", swords = O + "/starninjas_swords";
            string voices = O + "/haeldb_grunts_yells", deaths = O + "/badre_hurt_death", rpg = O + "/artisticdude_rpg";
            string[] kPunchMedium = Range(K + "/Impact", "impactPunch_medium_{0:000}", 0, 1, 2, 3, 4);
            string[] kPunchHeavy = Range(K + "/Impact", "impactPunch_heavy_{0:000}", 0, 1, 2, 3, 4);
            string[] kSoftMedium = Range(K + "/Impact", "impactSoft_medium_{0:000}", 0, 1, 2, 3, 4);
            string[] kSoftHeavy = Range(K + "/Impact", "impactSoft_heavy_{0:000}", 0, 1, 2, 3, 4);
            string[] shortSwoosh = Range(swoosh, "swosh{0:00}", 1, 6, 7, 9, 10, 11, 18, 22);
            string[] longSwoosh = Range(swoosh, "swosh{0:00}", 3, 5, 8, 12, 14, 15, 16, 17, 20, 26, 36, 40, 42, 43);
            string[] cloth = Concat(Files(K + "/RPG", "cloth_1", "cloth_2", "cloth_3", "cloth_4"), Files(rpg, "cloth", "cloth_heavy"));

            var defs = new List<CueDef>
            {
                // Swings: the attack executed (hit or not)
                new CueDef { Name = "Punch_Swing", Clips = shortSwoosh, Volume = 0.5f, PitchMin = 1.05f, PitchMax = 1.25f, Priority = 100, MaxVoices = 2, Spatial = 0.8f },
                new CueDef { Name = "Kick_Swing", Clips = longSwoosh, Volume = 0.7f, PitchMin = 0.85f, PitchMax = 0.95f, Priority = 100, MaxVoices = 2, Spatial = 0.8f },
                new CueDef { Name = "Blade_Swing", Clips = Range(swords, "sword{0:00}", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10), Volume = 0.55f, PitchMin = 0.95f, PitchMax = 1.1f, Priority = 110, MaxVoices = 2 },
                new CueDef { Name = "Club_Swing", Clips = longSwoosh, Volume = 0.9f, PitchMin = 0.6f, PitchMax = 0.7f, Priority = 105, MaxVoices = 2 },
                // P46: the archers shoot from 7–15 m; with the default 3 m of full volume the logarithmic falloff left
                // the bow at ~25 % there (heard only up close): full volume up to 8 m
                // (2026-11-29, Axel: the bow sounded like a gun) a Japanese yumi: the bamboo creaking under the draw and
                // the tsurune, the clear ring of the string striking the bow at the release (synth_sfx.py, no low thump)
                new CueDef { Name = "Bow_Draw", Clips = new[] { G + "/yumi_draw_1.wav", G + "/yumi_draw_2.wav", G + "/yumi_draw_3.wav" }, Volume = 0.55f, PitchMin = 0.95f, PitchMax = 1.05f, Priority = 140, MaxVoices = 2, MinDistance = 8f, MaxDistance = 45f },
                new CueDef { Name = "Bow_Release", Clips = new[] { G + "/yumi_release_1.wav", G + "/yumi_release_2.wav", G + "/yumi_release_3.wav" }, Volume = 0.7f, PitchMin = 0.97f, PitchMax = 1.04f, Priority = 90, MaxVoices = 2, MinDistance = 8f, MaxDistance = 45f },
                new CueDef { Name = "WindUp_Cloth", Clips = Concat(cloth, Files(rpg, "armor_light", "chainmail1", "chainmail2")), Volume = 0.45f, Priority = 150, MaxVoices = 2 },
                // Impacts: only a blow that landed
                new CueDef { Name = "Body_Thud", Clips = kSoftMedium, Volume = 0.35f, PitchMin = 0.9f, PitchMax = 1.05f, Priority = 60, MaxVoices = 3, Spatial = 0.8f, MinInterval = 0f },
                new CueDef { Name = "Body_Thud_Heavy", Clips = kSoftHeavy, Volume = 0.45f, PitchMin = 0.9f, PitchMax = 1f, Priority = 50, MaxVoices = 2, Spatial = 0.8f, MinInterval = 0f },
                new CueDef { Name = "Punch_Body", Clips = Concat(Range(hits, "hit{0:00}", 19, 20, 21, 22, 23, 24, 25, 33, 34, 35, 36, 37), kPunchMedium), Volume = 0.85f, Priority = 40, Ducks = true, Spatial = 0.8f, Layer = "Body_Thud" },
                new CueDef { Name = "Punch_Head", Clips = Range(hits, "hit{0:00}", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18), Volume = 0.85f, PitchMin = 1f, PitchMax = 1.12f, Priority = 40, Ducks = true, Spatial = 0.8f },
                new CueDef { Name = "Kick_Body", Clips = kPunchHeavy, Volume = 1f, PitchMin = 0.88f, PitchMax = 0.98f, Priority = 30, Ducks = true, Spatial = 0.8f, Layer = "Body_Thud_Heavy" },
                new CueDef { Name = "Blade_Body", Clips = Files(K + "/RPG", "knife_slice", "knife_slice_2", "chop"), Volume = 0.85f, Priority = 20, Ducks = true, Spatial = 0.8f, Layer = "Body_Thud" },
                new CueDef { Name = "Club_Body", Clips = kPunchHeavy, Volume = 1f, PitchMin = 0.72f, PitchMax = 0.82f, Priority = 20, Ducks = true, Spatial = 0.8f, Layer = "Block_Heavy" },
                new CueDef { Name = "Charge_Body", Clips = kSoftHeavy, Volume = 1f, PitchMin = 0.75f, PitchMax = 0.85f, Priority = 20, Ducks = true, Spatial = 0.8f, Layer = "Body_Thud_Heavy" },
                new CueDef { Name = "Arrow_Body", Clips = kPunchMedium, Volume = 0.8f, PitchMin = 1.25f, PitchMax = 1.4f, Priority = 25, Ducks = true, Spatial = 0.8f },
                // Blocked, and an arrow into the world
                new CueDef { Name = "Block_Unarmed", Clips = Range(K + "/Impact", "impactWood_medium_{0:000}", 0, 1, 2, 3, 4), Volume = 0.8f, Priority = 40, Spatial = 0.8f },
                new CueDef { Name = "Block_Blade", Clips = Range(swords, "clash{0:00}", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10), Volume = 0.7f, Priority = 25, Spatial = 0.8f },
                new CueDef { Name = "Block_Heavy", Clips = Range(K + "/Impact", "impactWood_heavy_{0:000}", 0, 1, 2, 3, 4), Volume = 1f, PitchMin = 0.8f, PitchMax = 0.9f, Priority = 25, Spatial = 0.8f, MinInterval = 0f },
                new CueDef { Name = "Arrow_World", Clips = Range(K + "/Impact", "impactWood_light_{0:000}", 0, 1, 2, 3, 4), Volume = 0.6f, Priority = 120, MaxDistance = 30f },
                // Body
                new CueDef { Name = "Step_Stone", Clips = Concat(Range(K + "/Impact", "footstep_concrete_{0:000}", 0, 1, 2, 3, 4),
                                                                Files(O + "/qubodup_fantozzi_steps", "stone_l1", "stone_l2", "stone_l3", "stone_r1", "stone_r2", "stone_r3")),
                             Volume = 0.42f, Jitter = 0.2f, PitchMin = 0.92f, PitchMax = 1.08f, Category = SoundCategory.Movement, Priority = 180, MaxVoices = 4, MinDistance = 2.5f, MaxDistance = 30f, MinInterval = 0.03f },
                new CueDef { Name = "Step_Armor", Clips = Files(O + "/haeldb_armor_steps", "step_lth1", "step_lth2", "step_lth33", "step_lth4", "step_metal", "step_metal_2", "step_metal_3", "step_metal_4"),
                             Volume = 0.3f, Jitter = 0.2f, Category = SoundCategory.Movement, Priority = 190, MaxVoices = 4, MinDistance = 2.5f, MaxDistance = 25f, MinInterval = 0.03f },
                new CueDef { Name = "Land", Clips = kSoftHeavy, Volume = 0.65f, Category = SoundCategory.Movement, Priority = 90, MaxVoices = 1, Layer = "Step_Stone" },
                new CueDef { Name = "Land_Hard", Clips = kSoftHeavy, Volume = 1f, PitchMin = 0.75f, PitchMax = 0.85f, Category = SoundCategory.Movement, Priority = 60, MaxVoices = 1, Layer = "Body_Thud_Heavy" },
                new CueDef { Name = "Armor_Rattle", Clips = Files(rpg, "chainmail1", "chainmail2", "armor_light"), Volume = 0.5f, Priority = 90, MaxVoices = 2, MinInterval = 0f },
                new CueDef { Name = "Body_Fall", Clips = kSoftHeavy, Volume = 0.95f, PitchMin = 0.85f, PitchMax = 0.95f, Priority = 70, MaxVoices = 3, Layer = "Armor_Rattle" },
                new CueDef { Name = "Hand_Plant", Clips = kSoftMedium, Volume = 0.55f, PitchMin = 1.1f, PitchMax = 1.3f, Category = SoundCategory.Movement, Priority = 120, MaxVoices = 2 },
                new CueDef { Name = "Cloth", Clips = cloth, Volume = 0.45f, Category = SoundCategory.Movement, Priority = 160, MaxVoices = 3 },
                // P46: a body on dirt and gravel (synthesized: synth_sfx.py) instead of a dragged stone
                new CueDef { Name = "Slide_Scrape", Clips = new[] { G + "/slide_dirt_1.wav", G + "/slide_dirt_2.wav" }, Volume = 0.55f, Category = SoundCategory.Movement, Priority = 100, MaxVoices = 1 },
                new CueDef { Name = "Breath_Labored", Clips = Files(G, "breath_labored"), Volume = 0.5f, Jitter = 0f, PitchMin = 1f, PitchMax = 1f, Spatial = 0f, Category = SoundCategory.Voice, Priority = 30, MaxVoices = 1 },
            };

            // Voices (no words, P41): one vocalist per character, or the same one at another pitch
            void Voice(string who, string[] shout, string[] effort, string[] hurt, string[] heavy, string[] death)
            {
                if (shout != null) defs.Add(VoiceDef($"Voice_{who}_Shout", shout, 0.8f));
                defs.Add(VoiceDef($"Voice_{who}_Effort", effort, 0.75f));
                defs.Add(VoiceDef($"Voice_{who}_Hurt", hurt, 0.8f));
                defs.Add(VoiceDef($"Voice_{who}_HurtHeavy", heavy, 0.9f));
                defs.Add(VoiceDef($"Voice_{who}_Death", death, 0.95f));
            }
            Voice("Player", null, Files(voices, "3grunt01", "3grunt03", "3grunt04", "3grunt05"), Files(voices, "3grunt02", "3grunt06", "3yell03", "3yell04"),
                  Files(voices, "3yell05", "3yell07", "3yell08", "3yell10", "3yell11", "3yell12", "3yell14", "3yell15"),
                  Files(voices, "3yell01", "3yell02", "3yell06", "3yell09"));
            Voice("Ligero", Files(voices, "1yell02", "1yell05", "1yell07", "1yell09", "1yell10"), Files(voices, "1yell08", "1yell13", "1yell14"),
                  Files(voices, "1yell01", "1yell06", "1yell15", "1yell16"), Files(voices, "1yell04", "1yell13"), Files(voices, "1yell03", "1yell11", "1yell12"));
            Voice("Arquero", null, Files(voices, "2yell01", "2yell07"), Files(voices, "2yell01", "2yell07", "2yell10"),
                  Files(voices, "2yell02", "2yell03"), Files(voices, "2yell04", "2yell05", "2yell08", "2yell09"));
            Voice("Pesado", Files(voices, "yell04", "yell06", "yell09", "yell12"), Files(voices, "yell07", "yell13"),
                  Files(voices, "yell07", "yell12", "yell13"), Files(voices, "yell03", "yell08"), Files(voices, "yell02", "yell05", "yell10"));
            Voice("LiderClan", Files(voices, "yell04", "yell06", "yell09", "yell10", "yell11"), Files(voices, "yell07", "yell13"),
                  Files(voices, "yell07", "yell12", "yell13"), Files(voices, "yell03", "yell08"), Files(deaths, "death01", "death02", "death07", "death12", "death13"));
            Voice("Comandante", Files(voices, "2yell03", "2yell04", "2yell08", "2yell11"), Files(voices, "2yell01", "2yell07"),
                  Files(voices, "2yell01", "2yell07", "2yell10"), Files(voices, "2yell02", "2yell09"), Files(deaths, "death03", "death04", "death09", "death10", "death15"));
            return defs;
        }

        private static CueDef VoiceDef(string name, string[] clips, float volume) => new CueDef
        {
            Name = name, Clips = clips, Volume = volume, Jitter = 0.08f, PitchMin = 0.97f, PitchMax = 1.03f,
            Category = SoundCategory.Voice, Priority = 70, MaxVoices = 2, MinDistance = 3f, MaxDistance = 35f, MinInterval = 0.1f
        };

        private static Dictionary<string, SoundCue> BuildCues()
        {
            List<CueDef> defs = CueDefinitions();
            var cues = new Dictionary<string, SoundCue>();
            foreach (CueDef d in defs)
            {
                string path = $"{CuesFolder}/{d.Name}.asset";
                var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
                if (cue == null)
                {
                    cue = ScriptableObject.CreateInstance<SoundCue>();
                    AssetDatabase.CreateAsset(cue, path);
                }
                var clips = new List<AudioClip>();
                foreach (string c in d.Clips)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(c);
                    if (clip == null) Debug.LogError($"{Tag} {d.Name}: falta el clip {c}");
                    else clips.Add(clip);
                }
                cue.clips = clips.ToArray();
                cue.volume = d.Volume;
                cue.volumeJitter = d.Jitter;
                cue.pitch = new Vector2(d.PitchMin, d.PitchMax);
                cue.spatialBlend = d.Spatial;
                cue.minDistance = d.MinDistance;
                cue.maxDistance = d.MaxDistance;
                cue.category = d.Category;
                cue.priority = d.Priority;
                cue.maxVoices = d.MaxVoices;
                cue.minInterval = d.MinInterval;
                cue.ducks = d.Ducks;
                cues[d.Name] = cue;
            }
            foreach (CueDef d in defs)
            {
                cues[d.Name].layer = d.Layer != null && cues.TryGetValue(d.Layer, out SoundCue layer) ? layer : null;
                EditorUtility.SetDirty(cues[d.Name]);
            }
            return cues;
        }

        private static CombatSounds BuildCombatSounds(Dictionary<string, SoundCue> c)
        {
            var s = LoadOrCreate<CombatSounds>(CombatSoundsPath);
            s.punchSwing = c["Punch_Swing"];
            s.kickSwing = c["Kick_Swing"];
            s.bladeSwing = c["Blade_Swing"];
            s.clubSwing = c["Club_Swing"];
            s.bowDraw = c["Bow_Draw"];
            s.bowRelease = c["Bow_Release"];
            s.windUp = c["WindUp_Cloth"];
            s.punchBody = c["Punch_Body"];
            s.punchHead = c["Punch_Head"];
            s.kickBody = c["Kick_Body"];
            s.bladeBody = c["Blade_Body"];
            s.clubBody = c["Club_Body"];
            s.chargeBody = c["Charge_Body"];
            s.arrowBody = c["Arrow_Body"];
            s.blockUnarmed = c["Block_Unarmed"];
            s.blockBlade = c["Block_Blade"];
            s.blockHeavy = c["Block_Heavy"];
            s.arrowWorld = c["Arrow_World"];
            EditorUtility.SetDirty(s);
            return s;
        }

        private static Dictionary<string, CharacterSounds> BuildCharacters(Dictionary<string, SoundCue> c)
        {
            var result = new Dictionary<string, CharacterSounds>();
            foreach (string who in Characters)
            {
                var s = LoadOrCreate<CharacterSounds>($"{CharactersFolder}/{who}.asset");
                bool player = who == "Player";
                s.footstep = c["Step_Stone"];
                s.footstepLayer = player ? null : c["Step_Armor"];
                s.land = c["Land"];
                s.landHard = c["Land_Hard"];
                s.bodyFall = c["Body_Fall"];
                s.handPlant = c["Hand_Plant"];
                s.cloth = c["Cloth"];
                s.slide = player ? c["Slide_Scrape"] : null;
                s.breathing = player ? c["Breath_Labored"] : null;
                s.effort = c[$"Voice_{who}_Effort"];
                s.attackShout = c.TryGetValue($"Voice_{who}_Shout", out SoundCue shout) ? shout : null;
                s.hurt = c[$"Voice_{who}_Hurt"];
                s.hurtHeavy = c[$"Voice_{who}_HurtHeavy"];
                s.death = c[$"Voice_{who}_Death"];
                // The same vocalist sounds like another character at another pitch
                s.voicePitch = who == "Pesado" ? 0.86f : who == "Comandante" ? 0.85f : 1f;
                s.shoutChance = who == "LiderClan" || who == "Comandante" ? 0.55f : who == "Pesado" ? 0.5f : 0.35f;
                EditorUtility.SetDirty(s);
                result[who] = s;
            }
            return result;
        }

        // ─── Blood texture ───────────────────────────────────────────────────────────

        /// <summary>
        /// The blood at the edges of the screen: an organic edge (noise over the distance to the centre) that
        /// leaves the middle 60 % clear, darker where it is thicker, with drops spattered over the edge and a
        /// few drips from the top corners (never over the centre).
        /// Procedural and deterministic (a fixed seed), so it carries no third-party license.
        /// </summary>
        private static Texture2D BuildBloodTexture()
        {
            const int size = 1024;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var rng = new System.Random(41);
            float Next(float a, float b) => a + (b - a) * (float)rng.NextDouble();

            // A few drips from the top edge (wavy, thicker at the tip, ending in a drop)
            const int drips = 6;
            var dripX = new float[drips]; var dripLength = new float[drips]; var dripWidth = new float[drips];
            for (int i = 0; i < drips; i++)
            {
                dripX[i] = i < drips / 2 ? Next(0.04f, 0.3f) : Next(0.7f, 0.96f); // never over the centre
                dripLength[i] = Next(0.08f, 0.2f);
                dripWidth[i] = Next(0.007f, 0.014f);
            }
            // Spatter: irregular drops over the band of the edge (never inside the clear part)
            const int spots = 28;
            var spot = new Vector3[spots];
            for (int i = 0; i < spots; i++)
            {
                float angle = Next(0f, Mathf.PI * 2f), radius = Next(0.86f, 1.1f);
                spot[i] = new Vector3(0.5f + 0.5f * radius * Mathf.Cos(angle), 0.5f + 0.5f * radius * Mathf.Sin(angle), Next(0.005f, 0.016f));
            }

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float low = Fbm(u * 3f, v * 3f, 3);                // the ragged front
                    float detail = Fbm(u * 14f + 7f, v * 14f + 3f, 4); // thickness and texture
                    float edge = r + (low - 0.5f) * 0.45f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1.22f, edge));
                    a *= Mathf.Lerp(0.55f, 1f, detail);
                    for (int i = 0; i < drips; i++)
                    {
                        float down = (1f - v) / dripLength[i];
                        if (down > 1.15f) continue;
                        float wobble = (Fbm(i * 3.7f, v * 6f, 2) - 0.5f) * 0.02f;
                        float width = dripWidth[i] * Mathf.Lerp(1f, 0.6f, down);
                        float across = Mathf.Abs(u - dripX[i] - wobble) / width;
                        if (down <= 1f && across < 1f) a = Mathf.Max(a, (1f - across * across) * Mathf.Lerp(0.9f, 0.65f, down));
                        // The drop at its tip
                        float tx = (u - dripX[i] - wobble) / (dripWidth[i] * 1.3f), ty = (1f - v - dripLength[i]) / (dripWidth[i] * 1.6f);
                        float drop = 1f - (tx * tx + ty * ty);
                        if (drop > 0f) a = Mathf.Max(a, Mathf.Sqrt(drop) * 0.8f);
                    }
                    for (int i = 0; i < spots; i++)
                    {
                        float sx = u - spot[i].x, sy = v - spot[i].y;
                        float reach = spot[i].z * 3f;
                        if (sx > reach || sx < -reach || sy > reach || sy < -reach) continue;
                        // A ragged outline: the radius varies around the drop
                        float around = Mathf.Atan2(sy, sx);
                        float radius = spot[i].z * (0.65f + 0.7f * Mathf.PerlinNoise(around * 1.6f + i * 7.3f, i * 1.9f));
                        float d = Mathf.Sqrt(sx * sx + sy * sy) / radius;
                        if (d < 1f) a = Mathf.Max(a, Mathf.Clamp01((1f - d) * 3f) * 0.85f);
                    }
                    if (r < 0.6f) a *= Mathf.InverseLerp(0.5f, 0.6f, r); // the centre stays clear
                    a = Mathf.Clamp01(a);
                    // Thin blood is a brighter red, thick blood almost black
                    float thick = a * (0.6f + 0.4f * detail);
                    Color c = Color.Lerp(new Color(0.62f, 0.02f, 0.02f), new Color(0.22f, 0f, 0f), thick);
                    c.a = a;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(BloodPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(BloodPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(BloodPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BloodPath);
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x, y);
                norm += amp;
                x *= 2.03f; y *= 2.03f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        // ─── Volume profiles ─────────────────────────────────────────────────────────

        /// <summary>
        /// The level's grade (P41): neutral tonemapping, more contrast and less saturation (the GDD's muted
        /// palette), slightly warm, cool shadows and warm highlights and a soft vignette. A bloom for what is
        /// really bright is tuned but off (nothing in daylight justifies it). No depth of field, motion blur,
        /// grain or aberration: they blur the fight.
        /// </summary>
        private static VolumeProfile BuildLevelProfile()
        {
            VolumeProfile p = ResetProfile(LevelPostPath);
            var tone = Add<Tonemapping>(p);
            tone.mode.Override(TonemappingMode.Neutral); // ACES darkened the mid-tones: the dark armor became a silhouette
            var color = Add<ColorAdjustments>(p);
            color.postExposure.Override(0.1f);
            color.contrast.Override(14f);
            color.saturation.Override(-12f);
            var wb = Add<WhiteBalance>(p);
            wb.temperature.Override(6f);
            wb.tint.Override(2f);
            var smh = Add<ShadowsMidtonesHighlights>(p);
            smh.shadows.Override(new Vector4(0.96f, 0.99f, 1.06f, 0f));
            smh.highlights.Override(new Vector4(1.04f, 1.0f, 0.95f, 0f));
            var bloom = Add<Bloom>(p);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.65f);
            bloom.downscale.Override(BloomDownscaleMode.Quarter); // a soft glow needs no detail: a quarter costs half
            bloom.maxIterations.Override(5);
            // Off: in daylight with no torches nor emissive props nothing justifies it, and it cost 1.2 ms at 1080p on
            // an Intel UHD. Tuned and ready for the night levels (GDD §22: torches, fire): tick it on there.
            bloom.active = false;
            var vignette = Add<Vignette>(p);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(Color.black);
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>Critical health: a dark red vignette over the edges and less colour (its weight is the intensity).</summary>
        private static VolumeProfile BuildDangerProfile()
        {
            VolumeProfile p = ResetProfile(DangerPath);
            var vignette = Add<Vignette>(p);
            vignette.color.Override(new Color(0.35f, 0f, 0f));
            vignette.intensity.Override(0.45f);
            vignette.smoothness.Override(0.6f);
            var color = Add<ColorAdjustments>(p);
            color.saturation.Override(-30f);
            color.contrast.Override(6f); // no darkening: the enemies must stay readable while hurt
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>A heavy hit's flash: chromatic aberration, a reddish tint and a tighter red edge, for an instant.</summary>
        private static VolumeProfile BuildImpactProfile()
        {
            VolumeProfile p = ResetProfile(ImpactPath);
            var aberration = Add<ChromaticAberration>(p);
            aberration.intensity.Override(0.7f);
            var vignette = Add<Vignette>(p);
            vignette.color.Override(new Color(0.45f, 0f, 0f));
            vignette.intensity.Override(0.55f);
            vignette.smoothness.Override(0.6f);
            var color = Add<ColorAdjustments>(p);
            color.colorFilter.Override(new Color(1f, 0.9f, 0.88f));
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>The profile at <paramref name="path"/> emptied (its GUID kept, so the scene and prefabs keep it).</summary>
        private static VolumeProfile ResetProfile(string path)
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, path);
                return p;
            }
            foreach (VolumeComponent c in p.components) Object.DestroyImmediate(c, true);
            p.components.Clear();
            return p;
        }

        private static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            T c = p.Add<T>(false); // only the parameters set below override (a flash keeps the level's grade)
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        // ─── Prefabs ─────────────────────────────────────────────────────────────────

        private static bool EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogError($"{Tag} Falta {path}"); return false; }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            catch (System.Exception e) { Debug.LogException(e); return false; }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>The component, added if missing (never `??`: in the Editor a missing component is a fake null object).</summary>
        private static T Ensure<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void Set(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool ConfigureGameManager(CombatSounds combat)
        {
            // P45: the impact particles, next to the sound of the blows
            (ParticleSystem body, ParticleSystem guard, ParticleSystem parry) = ImpactEffectsSetup.Build();
            return EditPrefab(GameManagerPrefab, root =>
            {
                Ensure<AudioManager>(root);
                Set(Ensure<CombatAudio>(root), "sounds", combat);
                ImpactEffects fx = Ensure<ImpactEffects>(root);
                Set(fx, "body", body);
                Set(fx, "guard", guard);
                Set(fx, "parry", parry);
            });
        }

        private static bool ConfigurePlayer(CharacterSounds sounds) => EditPrefab(PlayerPrefab, root =>
        {
            Ensure<HealthRegen>(root);
            Set(Ensure<CharacterAudio>(root), "sounds", sounds);
        });

        /// <summary>Adds (or rewires) an enemy's CharacterAudio with the sounds of <paramref name="asset"/> (EnemySetup calls it too).</summary>
        public static void AddCharacterAudio(GameObject root, string asset)
        {
            var sounds = AssetDatabase.LoadAssetAtPath<CharacterSounds>($"{CharactersFolder}/{asset}.asset");
            if (sounds == null)
            {
                Debug.LogWarning($"{Tag} Sin sonidos para {asset}: corre Configurar Audio y Efectos.");
                return;
            }
            Set(Ensure<CharacterAudio>(root), "sounds", sounds);
        }

        private static bool ConfigureEnemyPrefab(string asset)
        {
            string[] paths = asset switch
            {
                "Ligero" => new[] { EnemySetup.LightPrefab, EnemySetup.RaiderPrefab }, // the raider shares the light warrior's voice (P53)
                "Pesado" => new[] { EnemySetup.HeavyPrefab },
                // Both archers sound alike (P43): the heavy one shares the archer's voice and steps
                "Arquero" => new[] { EnemySetup.ArcherPrefab, EnemySetup.HeavyArcherPrefab },
                "LiderClan" => new[] { EnemySetup.LeaderPrefab },
                _ => new[] { EnemySetup.CommanderPrefab }
            };
            bool ok = true;
            foreach (string path in paths) ok &= EditPrefab(path, root => AddCharacterAudio(root, asset));
            return ok;
        }

        /// <summary>
        /// The camera: DamageFeedback with the blood overlay (a Screen Space Overlay canvas: drawn after the
        /// post-processing, so the grade never tints it) and its two global volumes; FXAA and the skybox.
        /// </summary>
        private static bool ConfigureCamera(Texture2D blood, VolumeProfile danger, VolumeProfile impact) => EditPrefab(CameraPrefab, root =>
        {
            Camera cam = root.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            var data = root.GetComponent<UniversalAdditionalCameraData>();
            if (data != null)
            {
                data.renderPostProcessing = true;
                // FXAA: SMAA (even Low) cost 1.65 ms at 1080p on an Intel UHD; FXAA smooths the edges for a fraction
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }

            Transform overlay = Child(root.transform, "DamageOverlay");
            var canvas = Ensure<Canvas>(overlay.gameObject);
            overlay = canvas.transform; // adding the Canvas replaced the Transform with a RectTransform
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100; // under any game UI
            Transform image = Child(overlay, "Blood");
            var raw = Ensure<RawImage>(image.gameObject);
            raw.texture = blood;
            raw.color = new Color(1f, 1f, 1f, 0f);
            raw.raycastTarget = false;
            raw.enabled = false;
            var rt = (RectTransform)image;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            Volume dangerVolume = GlobalVolume(Child(root.transform, "DangerVolume"), danger, 10f);
            Volume impactVolume = GlobalVolume(Child(root.transform, "ImpactVolume"), impact, 11f);
            var feedback = Ensure<DamageFeedback>(root);
            var so = new SerializedObject(feedback);
            so.FindProperty("bloodOverlay").objectReferenceValue = raw;
            so.FindProperty("dangerVolume").objectReferenceValue = dangerVolume;
            so.FindProperty("impactVolume").objectReferenceValue = impactVolume;
            so.FindProperty("combatFeel").objectReferenceValue = CombatFeelAsset();
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        /// <summary>Where the combat's impact settings live (P44): hit stops, shakes and flinch, tuned in the Inspector.</summary>
        public const string CombatFeelPath = "Assets/Data/Combat/CombatFeel.asset";

        /// <summary>The CombatFeel asset (created with its defaults the first time; its values are the team's after that).</summary>
        private static CombatFeel CombatFeelAsset()
        {
            var feel = AssetDatabase.LoadAssetAtPath<CombatFeel>(CombatFeelPath);
            if (feel != null) return feel;
            EnsureFolder(Path.GetDirectoryName(CombatFeelPath).Replace('\\', '/'));
            feel = ScriptableObject.CreateInstance<CombatFeel>();
            AssetDatabase.CreateAsset(feel, CombatFeelPath);
            return feel;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            if (name == "Blood") go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Volume GlobalVolume(Transform t, VolumeProfile profile, float priority)
        {
            var v = Ensure<Volume>(t.gameObject);
            v.isGlobal = true;
            v.priority = priority;
            v.weight = 0f;
            v.sharedProfile = profile;
            return v;
        }

        /// <summary>The sun: warmer light and soft shadows (its afternoon angle is set on the scene's instance: ConfigureScene).</summary>
        private static bool ConfigureLight() => EditPrefab(LightPrefab, root =>
        {
            Light sun = root.GetComponent<Light>();
            sun.color = new Color(1f, 0.88f, 0.72f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
        });

        // ─── Scene ───────────────────────────────────────────────────────────────────

        /// <summary>Elevation and heading (°) of the sun in Level-1.</summary>
        public const float SunElevation = 38f, SunHeading = -115f;

        /// <summary>The level's global grade and its atmosphere: a light exponential fog that gives depth past ~40 m.</summary>
        private static bool ConfigureScene(VolumeProfile level)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject post = null;
            foreach (GameObject go in scene.GetRootGameObjects()) if (go.name == PostObjectName) post = go;
            if (post == null) post = new GameObject(PostObjectName);
            GlobalVolume(post.transform, level, 0f).weight = 1f;

            // The sun at an afternoon angle: 38° high instead of 50° (longer shadows that model the volumes), same heading
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.TryGetComponent(out Light sun) && sun.type == LightType.Directional)
                    go.transform.rotation = Quaternion.Euler(SunElevation, SunHeading, 0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.006f;
            RenderSettings.fogColor = new Color(0.64f, 0.67f, 0.7f);
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        // ─── Validation ──────────────────────────────────────────────────────────────

        public static bool Validate()
        {
            bool ok = true;
            void Check(bool condition, string message)
            {
                if (condition) return;
                Debug.LogError($"{Tag} {message}");
                ok = false;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:SoundCue", new[] { CuesFolder }))
            {
                var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(AssetDatabase.GUIDToAssetPath(guid));
                Check(cue.clips.Length > 0 && System.Array.TrueForAll(cue.clips, c => c != null), $"{cue.name}: sin clips o con clips rotos");
            }
            var combat = AssetDatabase.LoadAssetAtPath<CombatSounds>(CombatSoundsPath);
            Check(combat != null && combat.punchSwing != null && combat.punchBody != null && combat.bladeBody != null && combat.blockBlade != null,
                  "CombatSounds incompleto");
            foreach (string who in Characters)
            {
                var s = AssetDatabase.LoadAssetAtPath<CharacterSounds>($"{CharactersFolder}/{who}.asset");
                Check(s != null && s.footstep != null && s.hurt != null && s.death != null && s.bodyFall != null, $"Sonidos de {who} incompletos");
            }

            var gm = AssetDatabase.LoadAssetAtPath<GameObject>(GameManagerPrefab);
            var combatAudio = gm.GetComponent<CombatAudio>();
            Check(gm.GetComponent<AudioManager>() != null && combatAudio != null && combatAudio.Sounds != null, "GameManager sin AudioManager o CombatAudio");
            var fx = gm.GetComponent<ImpactEffects>();
            Check(fx != null, "GameManager sin ImpactEffects");
            if (fx != null)
            {
                var so = new SerializedObject(fx);
                foreach (string slot in new[] { "body", "guard", "parry" })
                    Check(so.FindProperty(slot).objectReferenceValue is ParticleSystem, $"ImpactEffects sin el efecto {slot}");
            }
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var playerAudio = player.GetComponent<CharacterAudio>();
            Check(player.GetComponent<HealthRegen>() != null && playerAudio != null && playerAudio.Sounds != null, "Player sin HealthRegen o CharacterAudio");
            foreach (string p in new[] { EnemySetup.LightPrefab, EnemySetup.HeavyPrefab, EnemySetup.ArcherPrefab, EnemySetup.HeavyArcherPrefab, EnemySetup.LeaderPrefab, EnemySetup.CommanderPrefab, EnemySetup.RaiderPrefab })
            {
                var enemyAudio = AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponent<CharacterAudio>();
                Check(enemyAudio != null && enemyAudio.Sounds != null, $"{p} sin CharacterAudio");
            }

            var camera = AssetDatabase.LoadAssetAtPath<GameObject>(CameraPrefab);
            var feedback = camera.GetComponent<DamageFeedback>();
            Check(feedback != null, "Main Camera sin DamageFeedback");
            if (feedback != null)
            {
                var so = new SerializedObject(feedback);
                Check(so.FindProperty("bloodOverlay").objectReferenceValue is RawImage raw && raw.texture != null, "DamageFeedback sin overlay de sangre");
                Check(so.FindProperty("dangerVolume").objectReferenceValue is Volume d && d.sharedProfile != null, "DamageFeedback sin volumen de peligro");
                Check(so.FindProperty("impactVolume").objectReferenceValue is Volume i && i.sharedProfile != null, "DamageFeedback sin volumen de impacto");
                Check(so.FindProperty("combatFeel").objectReferenceValue is CombatFeel, $"DamageFeedback sin los ajustes de impacto ({CombatFeelPath})");
            }
            var camData = camera.GetComponent<UniversalAdditionalCameraData>();
            Check(camData != null && camData.renderPostProcessing, "La cámara no renderiza el postproceso");

            // The blood leaves the centre of the screen clear
            var blood = AssetDatabase.LoadAssetAtPath<Texture2D>(BloodPath);
            Check(blood != null, "Falta la textura de sangre");

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                Volume post = null;
                foreach (GameObject go in scene.GetRootGameObjects())
                    if (go.name == PostObjectName) post = go.GetComponent<Volume>();
                Check(post != null && post.isGlobal && post.sharedProfile != null && post.sharedProfile.components.Count > 0,
                      $"Level-1 sin el Volume global de postproceso ({(post == null ? "no está" : post.sharedProfile == null ? "sin perfil" : post.sharedProfile.components.Count + " efectos")})");
            }
            if (ok) Debug.Log($"{Tag} Validación correcta.");
            return ok;
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────────

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
