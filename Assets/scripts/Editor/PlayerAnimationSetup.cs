using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Builds and validates the player's animation setup (docs/arquitectura.md §5.10):
    ///  1. Extracts character.fbx's embedded textures (Unity does not use embedded textures until
    ///     they are extracted) so URP's FBX material import links the Base/Normal/Emission maps.
    ///  2. Imports the Ch45 guard transitions as Humanoid clips that reuse character.fbx's Avatar,
    ///     and sets the root motion of every clip the player uses (P22): locomotion, air, landing and
    ///     slide clips play in place (the motor moves the body); ledge grab, climb and mantle keep
    ///     their root motion (PlayerAnimator applies it and warps it with MatchTarget). Clip settings
    ///     are edited through SerializedObject: ModelImporter.clipAnimations fails to marshal in this
    ///     Unity version and drops the clips' curves (T22). The vault clips come from the VaultCatalog
    ///     (VaultCatalogBuilder, P36): one state per clip, with the mocap's Foot IK.
    ///  3. Generates Assets/Characters/Player/PlayerAnimator.controller (IK pass on).
    ///  4. Assigns it to Player.prefab's "Model" Animator (soles on the collider bottom, measured on
    ///     the idle pose), adds PlayerAnimator / PlayerAnimatorIK / PlayerContactIK, and the Animation
    ///     Rigging rig of the feet and the look (PlayerRigSetup, P31) with PlayerRig.
    ///  5. "Validar Personaje" checks Avatars, material, clips, curves, missing scripts, sampled poses
    ///     and the model's foot contact.
    /// Re-running is safe: the controller keeps its GUID and is rebuilt in place.
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod WarriorWoke.EditorTools.PlayerAnimationSetup.SetupAndValidateBatch
    /// </summary>
    internal static class PlayerAnimationSetup
    {
        private const string PrefabPath     = "Assets/Prefabs/Player.prefab";
        private const string ScenePath      = "Assets/Scenes/Level-1.unity";
        private const string ModelPath      = "Assets/Characters/Player/character.fbx";
        private const string ControllerPath = "Assets/Characters/Player/PlayerAnimator.controller";
        private const string TexturesFolder = "Assets/Characters/Player/Textures";
        private const string Ch45Folder     = "Assets/Characters/Player/Animations/";
        private const string GuardEnterPath = Ch45Folder + "Ch45_nonPBR@Standing Idle To Fight Idle.fbx";
        private const string GuardExitPath  = Ch45Folder + "Ch45_nonPBR@Fight Idle To Standing Idle.fbx";
        private const string DpsFolder      = "Assets/ThirdParty/DynamicParkourSystem/Animations/";
        private const string KinematicaFolder = "Assets/ThirdParty/Kinematica/Animations/";
        private const string LowPolyMove    = "Assets/LowPoly/Animations/Movement/";
        private const string LowPolyCombat  = "Assets/LowPoly/Animations/Combat/";
        private const string MixamoTake     = "mixamo.com";
        private const string ModelChildName = "Model";
        // Walking backward uses LowPoly "RunBackward" slowed down: the Ch45 "Walk Backward Arc" clip
        // was measured crouched (head ~1.0 m above the feet in every sample), not a natural walk.
        private const float  WalkBackTimeScale = 0.6f;

        // Durations the FSM gives each action (seconds). Clips are sped up to fit them.
        private const float ParkourClipSpeed      = 1.1f;  // ledge grab and climb: natural pace, slightly brisk
        private const float LandRollTime          = 1.1f;  // landing roll (Quaternius "Roll", 1.47 s natural)
        private const float GuardTransitionTime   = 0.3f;  // Ch45 guard enter/exit, sped up from ~1 s
        private const float LandTime              = 0.45f; // soft landing
        private const float LandRunTime           = 0.4f;  // landing into a run
        private const float LandHardTime          = 0.9f;  // heavy landing: the whole absorb, natural pace
        private const float ArmedGuardTime        = 0.18f; // raising the blade into the armed guard (P44)

        // Quaternius Universal Animation Library (CC0): crouch, slide, mantle and landing roll (P28)
        private const string QuaterniusFolder = "Assets/ThirdParty/Quaternius/Animations/";
        private const string Ual1 = QuaterniusFolder + "UAL1_Standard.fbx";
        private const string Ual2 = QuaterniusFolder + "UAL2_Standard.fbx";

        // CMU mocap (P37): the heavy attack's front kick; since P46 the whole karate chain (subject 135)
        private const string CmuFolder     = "Assets/ThirdParty/CMU/Animations/";
        private const string AccadFolder   = "Assets/ThirdParty/ACCAD/Animations/";
        private const string CmuKickPath   = CmuFolder + "CMU_135_04_FrontKick.fbx";
        private const string CmuOiZukiPath = CmuFolder + "CMU_135_09_Oizuki.fbx";
        private const string CmuMawashiPath = CmuFolder + "CMU_135_07_Mawashigeri.fbx";
        private const string CmuYokoPath   = CmuFolder + "CMU_135_11_Yokogeri.fbx";

        /// <summary>
        /// A clip cut from a CMU take: its name, the 30 fps frames of the original take (−1: the whole
        /// converted take), the turn (°, Root Transform Rotation Offset) that points it forward (the clip's
        /// forward is the body's orientation at its start, and a boxer's guard or a swordsman's stance stands
        /// turned from the opponent) and whether it loops (a stance). Its travel stays root motion: an
        /// attack's step goes to the motor (PlayerAnimator); any other state plays it in place.
        /// </summary>
        internal readonly struct CmuClip
        {
            public readonly string Clip;
            public readonly float FirstFrame, LastFrame;
            public readonly float Turn;
            public readonly bool Loop;
            public CmuClip(string clip, float first, float last, float turn, bool loop = false)
            {
                Clip = clip; FirstFrame = first; LastFrame = last; Turn = turn; Loop = loop;
            }
        }

        /// <summary>A converted CMU take (bvh2fbx.py), the mocap source of its actor (MocapRetargetProbe) and its clips.</summary>
        internal readonly struct CmuTake
        {
            public readonly string Path, Source;
            public readonly CmuClip[] Clips;
            public CmuTake(string path, string source, params CmuClip[] clips) { Path = path; Source = source; Clips = clips; }
        }

        /// <summary>CMU takes no clip uses any more (P46: the hook, with its actor).</summary>
        private static readonly string[] ObsoleteCmu =
        {
            CmuFolder + "CMU_14_01_Hook.fbx",
            "Assets/ThirdParty/CMU/Character/CMU_14_01_Hook_Skeleton.fbx",
        };

        internal static readonly CmuTake[] CmuTakes =
        {
            // Subject 135 trial 4, 6.25–7.35 s: weight shift, chamber, right front kick, step down into the
            // stance. The body drifts left while it steps in: the foot lands 8° left of the clip's forward
            new CmuTake(CmuKickPath, "CMU", new CmuClip(CombatTimings.KickClip, 187f, 221f, -8f)),
            // P46: the karate chain, the same actor as the front kick (subject 135, whole takes). Trial 9 (oi-zuki,
            // walking): a step in with the right lunge punch, held, then a step in with the left one from that
            // same pose, so J1 flows into J2. Trial 7 (mawashi-geri): from a left-foot-forward stance, the J2's,
            // a right roundhouse kick to the head, landing forward and turning back into the stance (cut there: the rest settles slowly).
            // Trial 11 (yoko-geri): from the horse stance, a cross step and a right side kick, back down into it.
            // Measured on Ch45 (CombatClipReview): the roundhouse's foot meets the head 20° left of the clip's
            // forward and the side kick's 60° right (the actor stands side-on), so those clips turn that much
            new CmuTake(CmuOiZukiPath, "CMU",
                new CmuClip(CombatTimings.OiZukiRClip, 62f, 92f, 0f),
                new CmuClip(CombatTimings.OiZukiLClip, 116f, 148f, 0f)),
            new CmuTake(CmuMawashiPath, "CMU",
                new CmuClip(CombatTimings.MawashiClip, 172f, 240f, -20f)),
            new CmuTake(CmuYokoPath, "CMU",
                new CmuClip(CombatTimings.YokoClip, 68f, 112f, 60f)),
            // P44: the katana's own cuts, two-handed (subject 2 "swordplay", trial 7): the diagonal from the upper right
            // (kesa) and the diagonal back from the upper left (gyaku-kesa) follow each other as the swordsman did them;
            // the third is his low horizontal cut lunging forward (the hips drop 11 cm and turn through it), and the
            // overhead vertical cut (men) is the heavy one. The guard is his stance. (His standing horizontal cuts, at
            // 10.3–14.9 s, hold the hands together: their axis is unstable for the two-handed grip.)
            new CmuTake(CmuFolder + "CMU_02_07_Swordplay.fbx", "CMU2",
                new CmuClip(CombatTimings.KatanaKesaClip, 186f, 252f, KatanaKesaTurn),
                new CmuClip(CombatTimings.KatanaGyakuClip, 252f, 309f, KatanaGyakuTurn),
                new CmuClip(CombatTimings.KatanaYokoClip, 444f, 486f, KatanaYokoTurn),
                new CmuClip(CombatTimings.KatanaMenClip, 12f, 72f, KatanaMenTurn),
                new CmuClip(CombatTimings.KatanaGuardClip, 528f, 537f, KatanaGuardTurn, loop: true)),
            // P44: the kanabo's own blows: an overhead two-handed chop (subject 79, chopping wood) ...
            new CmuTake(CmuFolder + "CMU_79_01_ChopWood.fbx", "CMU79",
                new CmuClip(CombatTimings.KanaboChopClip, 54f, 111f, KanaboChopTurn)),
            // ... and a full horizontal swing with the whole body (subject 124, a baseball swing), whose loaded
            // stance, the club on the shoulder, is the kanabo's guard. (2026-11-29) It ends at frame 105, as the swing
            // finishes: after it the batter lets go with his left hand (1.2 m between the hands) and the two-handed grip,
            // aimed along the line of the hands, threw the club out along his arms
            new CmuTake(CmuFolder + "CMU_124_07_BaseballSwing.fbx", "CMU124",
                new CmuClip(CombatTimings.KanaboSwingClip, 66f, 105f, KanaboSwingTurn),
                new CmuClip(CombatTimings.KanaboGuardClip, 54f, 66f, KanaboGuardTurn, loop: true)),
            // P44: the combat slide's poses (in place: the dodge state moves the body). A deep sidestep to the right
            // (subject 83): the step out into the low stance, and the trailing foot closing in ...
            new CmuTake(CmuFolder + "CMU_83_01_Sidestep.fbx", "CMU83",
                new CmuClip(CombatTimings.SlideSideInClip, 69f, 95f, SlideSideInTurn),
                new CmuClip(CombatTimings.SlideSideOutClip, 99f, 123f, SlideSideOutTurn)),
            // ... and a deep lunge forward (subject 144): into the lunge, and back up
            new CmuTake(CmuFolder + "CMU_144_17_Lunge.fbx", "CMU144",
                new CmuClip(CombatTimings.SlideLungeInClip, 108f, 128f, SlideLungeInTurn),
                new CmuClip(CombatTimings.SlideLungeOutClip, 146f, 162f, SlideLungeOutTurn)),
            // P47: the hit reactions' steps (HitDirection), one step of the ACCAD actor's footwork in guard each: back
            // (a blow from the front), forward (from behind), to a side (from the other side), the quick takes for a
            // heavy blow. The actor fights side-on: each step goes 52-68° off its body's forward, and the turn points
            // it straight back, forward or to the side (measured on the take's root, 2026-10-31)
            new CmuTake(AccadFolder + "ACCAD_E5_Retreat.fbx", "ACCAD", new CmuClip(HitDirection.StepBackClip, 43f, 69f, 55f)),
            new CmuTake(AccadFolder + "ACCAD_E6_QuickRetreat.fbx", "ACCAD", new CmuClip(HitDirection.StepBackHeavyClip, 63f, 87f, 61f)),
            new CmuTake(AccadFolder + "ACCAD_E3_Advance.fbx", "ACCAD", new CmuClip(HitDirection.StepForwardClip, 10f, 37f, 53f)),
            new CmuTake(AccadFolder + "ACCAD_E4_QuickAdvance.fbx", "ACCAD", new CmuClip(HitDirection.StepForwardHeavyClip, 16f, 43f, 52f)),
            new CmuTake(AccadFolder + "ACCAD_E9_SideStepLeft.fbx", "ACCAD", new CmuClip(HitDirection.StepLeftClip, 10f, 43f, 66f)),
            new CmuTake(AccadFolder + "ACCAD_E10_SideStepRight.fbx", "ACCAD", new CmuClip(HitDirection.StepRightClip, 7f, 40f, 68f)),
            // P47: the circular hand strike (J3), the right hook from the guard back into it, and the spinning finisher
            // (K after J3), the right reverse spinning crescent kick from the guard back into it. Turned so the fist and
            // the foot meet the target straight ahead (sampled on Ch45: the hook lands 37° right of the start's forward,
            // the crescent's foot crosses the front 55° left of it)
            new CmuTake(AccadFolder + "ACCAD_E6_HookRight.fbx", "ACCAD", new CmuClip(CombatTimings.HookClip, 21f, 57f, HookTurn)),
            new CmuTake(AccadFolder + "ACCAD_G20_ReverseSpinCrescentRight.fbx", "ACCAD", new CmuClip(CombatTimings.SpinKickClip, 5f, 53f, SpinKickTurn)),
        };

        /// <summary>Turns (°) that point the hook and the spinning kick forward (P47).</summary>
        private const float HookTurn = 37f, SpinKickTurn = -55f;

        // Turns (°) that point each P44 clip forward, measured on Ch45 (CombatClipReview: where the hands strike,
        // or where the step goes, relative to the clip's forward)
        private const float KatanaKesaTurn = -28f, KatanaGyakuTurn = -18f, KatanaYokoTurn = -25f, KatanaMenTurn = -9f, KatanaGuardTurn = 0f;
        private const float KanaboChopTurn = 53f, KanaboSwingTurn = 11f, KanaboGuardTurn = 0f;
        private const float SlideSideInTurn = -47f, SlideSideOutTurn = -44f, SlideLungeInTurn = 18f, SlideLungeOutTurn = 29f;

        // Clips generated from other clips (reversed): walking backward from the DPS walk
        private const string GeneratedFolder  = "Assets/Characters/Player/Animations/Generated";
        private const string WalkBackwardPath = GeneratedFolder + "/WalkBackward.anim";
        private const string DropToHangPath   = GeneratedFolder + "/CrouchToBracedHang.anim";

        /// <summary>Measured ground speed of the fastest locomotion clip (Run), written to PlayerAnimator.</summary>
        private static float _fastestClipSpeed = 5.9f;

        // ─── Menu / batch entry points ───────────────────────────────────────────────

        [MenuItem("Tools/Warrior Woke/Configurar Animaciones del Jugador")]
        private static void SetupMenu()
        {
            if (Setup()) Validate();
        }

        [MenuItem("Tools/Warrior Woke/Validar Personaje")]
        private static void ValidateMenu() => Validate();

        public static void SetupAndValidateBatch()
        {
            bool ok = Setup() && ParkourObstaclePrefabs.Generate() && ParkourTestCircuitBuilder.Build() && Validate();
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void ValidateBatch()
        {
            EditorApplication.Exit(Validate() ? 0 : 1);
        }

        // ─── Setup ───────────────────────────────────────────────────────────────────

        private static bool Setup()
        {
            Avatar avatar = LoadAvatar(ModelPath);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError($"[PlayerAnimationSetup] {ModelPath} no tiene un Avatar Humanoid válido. Corre primero 'Configurar Modelo del Jugador'.");
                return false;
            }

            EnsureModelTextures();

            ConfigureCh45Clip(GuardEnterPath, PlayerAnimatorIds.BlockEnterName, false, avatar);
            ConfigureCh45Clip(GuardExitPath, PlayerAnimatorIds.BlockExitName, false, avatar);
            ConfigureClipImports();
            ConfigureQuaternius();
            if (!ConfigureCmuTakes()) return false;
            GenerateReversedClip(LoadClip(DpsFolder + "Walk.fbx", "Walk"), WalkBackwardPath);
            GenerateReversedClip(LoadClip(DpsFolder + "Braced Hang Climb.fbx", "Braced Hang To Crouch"), DropToHangPath);

            var clips = new ClipSet();
            if (!clips.Load()) return false;

            AnimatorController controller = BuildController(clips);
            if (controller == null) return false;

            return AssignToPrefab(controller, avatar);
        }

        /// <summary>
        /// Extracts the 5 textures embedded in character.fbx (Ch45_1001_*) next to the model, marks the
        /// normal map as Normal Map and the gloss map as linear data, then reimports the model so URP's
        /// FBX material import assigns them. The FBX's own material is kept; nothing is replaced.
        /// </summary>
        private static void EnsureModelTextures()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) return;

            if (!AssetDatabase.IsValidFolder(TexturesFolder))
            {
                AssetDatabase.CreateFolder("Assets/Characters/Player", "Textures");
                if (!importer.ExtractTextures(TexturesFolder))
                    Debug.LogWarning("[PlayerAnimationSetup] character.fbx no tenía texturas embebidas que extraer.");
                AssetDatabase.Refresh();
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;

                bool changed = false;
                if (path.Contains("_Normal") && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    changed = true;
                }
                if (path.Contains("_Glossiness") && ti.sRGBTexture)
                {
                    ti.sRGBTexture = false;
                    changed = true;
                }
                if (changed) ti.SaveAndReimport();
            }

            // Re-run the model import so its material links the textures that now exist on disk.
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>Ch45 Mixamo clips share character.fbx's rig, so they reuse its Avatar.</summary>
        private static void ConfigureCh45Clip(string path, string clipName, bool loop, Avatar sourceAvatar)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[PlayerAnimationSetup] No se encontró {path}.");
                return;
            }

            importer.animationType       = ModelImporterAnimationType.Human;
            importer.avatarSetup         = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar        = sourceAvatar;
            importer.materialImportMode  = ModelImporterMaterialImportMode.None; // the model already has its material
            importer.importAnimation     = true;
            importer.importBlendShapes   = false;
            importer.importCameras       = false;
            importer.importLights        = false;

            ModelImporterClipAnimation source = null;
            foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
            {
                if (clip.takeName == MixamoTake) source = clip;
            }

            if (source == null)
            {
                Debug.LogError($"[PlayerAnimationSetup] {path} no tiene la toma '{MixamoTake}'.");
                return;
            }

            source.name = clipName;
            source.loopTime = loop;
            BakeRootIntoPose(source);
            importer.clipAnimations = new[] { source };
            importer.SaveAndReimport();
        }

        /// <summary>Root motion of a clip: what stays in the pose and what moves the GameObject.</summary>
        private enum RootMode
        {
            /// <summary>Everything baked into the pose (a loop that must not move at all).</summary>
            Baked,
            /// <summary>Horizontal travel removed from the pose (plays in place); vertical motion stays in the pose. The motor moves the body.</summary>
            InPlace,
            /// <summary>Horizontal and vertical travel are root motion (horizontal based on the center of mass): in place unless PlayerAnimator applies it (parkour).</summary>
            RootMotion,
        }

        private readonly struct ClipImport
        {
            public readonly string File, Clip;
            public readonly RootMode Mode;
            public readonly bool Loop, FeetBased, Mirror;
            public ClipImport(string file, string clip, RootMode mode, bool loop, bool feetBased, bool mirror = false)
            {
                File = file; Clip = clip; Mode = mode; Loop = loop; FeetBased = feetBased; Mirror = mirror;
            }
        }

        // Every non-Ch45 clip whose import the player depends on, with its root motion (decision P22).
        private static readonly ClipImport[] ClipImports =
        {
            new ClipImport(DpsFolder + "Walk.fbx", "Walk", RootMode.InPlace, true, true),
            new ClipImport(DpsFolder + "Jog Forward.fbx", "Jog Forward", RootMode.InPlace, true, true),
            new ClipImport(DpsFolder + "Run.fbx", "Run", RootMode.InPlace, true, true),
            new ClipImport(DpsFolder + "Fall Idle.fbx", "Fall A Loop", RootMode.InPlace, true, true),
            new ClipImport(DpsFolder + "Falling To Landing.fbx", "Falling To Landing", RootMode.InPlace, false, true),
            new ClipImport(DpsFolder + "Land To Run Forward.fbx", "Fall A Land To Run Forward", RootMode.InPlace, false, true),
            new ClipImport(DpsFolder + "Idle To Braced Hang.fbx", "Idle To Braced Hang", RootMode.RootMotion, false, false),
            new ClipImport(DpsFolder + "Braced Hanging Idle.fbx", "Hanging Idle", RootMode.Baked, true, false),
            new ClipImport(DpsFolder + "Braced Hang Climb.fbx", "Braced Hang To Crouch", RootMode.RootMotion, false, true),
            // P47: moving along the edge while hanging; its sideways root motion carries the body (PlayerLedgeGrabState).
            // The original's "Left Shimmy" is the same take (same range, not mirrored): the left one is the right mirrored
            new ClipImport(DpsFolder + "Braced Hang Right Shimmy.fbx", "Braced Hang Right Shimmy", RootMode.RootMotion, true, false),
            new ClipImport(DpsFolder + "Braced Hang Right Shimmy.fbx", "Braced Hang Left Shimmy", RootMode.RootMotion, true, false, mirror: true),
            // LowPoly jump: the body rises by physics, so the clip's own rise must not stay in the pose
            new ClipImport(LowPolyMove + "Jumps.fbx", "Jump_Up", RootMode.RootMotion, false, true),
        };

        /// <summary>
        /// Applies ClipImports. The Dynamic Parkour System FBX get a Humanoid Avatar from their own
        /// Mixamo rig (the original copies Erika's Avatar, which is not imported). Clip ranges come
        /// from the original .meta files and are kept; only root motion, loop and curves are written.
        /// </summary>
        private static void ConfigureClipImports()
        {
            var files = new HashSet<string>();
            foreach (ClipImport c in ClipImports) files.Add(c.File);

            foreach (string path in files)
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                {
                    Debug.LogError($"[PlayerAnimationSetup] No se encontró {path}.");
                    continue;
                }

                if (path.StartsWith(DpsFolder))
                {
                    importer.animationType      = ModelImporterAnimationType.Human;
                    importer.avatarSetup        = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.importAnimation    = true;
                }

                var so = new SerializedObject(importer);
                SerializedProperty clips = so.FindProperty("m_ClipAnimations");
                if (clips == null || clips.arraySize == 0)
                {
                    Debug.LogError($"[PlayerAnimationSetup] {path} no tiene clips definidos en su .meta.");
                    continue;
                }

                for (int i = 0; i < clips.arraySize; i++)
                {
                    SerializedProperty clip = clips.GetArrayElementAtIndex(i);
                    string clipName = clip.FindPropertyRelative("name").stringValue;
                    foreach (ClipImport c in ClipImports)
                    {
                        if (c.File != path || c.Clip != clipName) continue;
                        clip.FindPropertyRelative("loopTime").boolValue             = c.Loop;
                        clip.FindPropertyRelative("loopBlendOrientation").boolValue = true; // the code turns the body
                        clip.FindPropertyRelative("loopBlendPositionXZ").boolValue  = c.Mode == RootMode.Baked;
                        clip.FindPropertyRelative("loopBlendPositionY").boolValue   = c.Mode != RootMode.RootMotion;
                        clip.FindPropertyRelative("heightFromFeet").boolValue       = c.FeetBased;
                        clip.FindPropertyRelative("mirror").boolValue               = c.Mirror;
                        // Root-motion clips follow the body's center of mass, so the pose stays over the root
                        if (c.Mode == RootMode.RootMotion)
                            clip.FindPropertyRelative("keepOriginalPositionXZ").boolValue = false;
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
            }
        }

        /// <summary>One take of a Quaternius library (or a part of it: From–To, normalized) and how it is imported.</summary>
        private readonly struct QuaterniusClip
        {
            public readonly string File, Take, Name;
            public readonly RootMode Mode;
            public readonly bool Loop;
            public readonly float From, To;
            public QuaterniusClip(string file, string take, string name, RootMode mode, bool loop, float from = 0f, float to = 1f)
            {
                File = file; Take = take; Name = name; Mode = mode; Loop = loop; From = from; To = to;
            }
        }

        private static readonly QuaterniusClip[] QuaterniusClips =
        {
            new QuaterniusClip(Ual1, "Rig|Crouch_Idle_Loop", "Crouch_Idle", RootMode.Baked, true),
            new QuaterniusClip(Ual1, "Rig|Crouch_Fwd_Loop", "Crouch_Fwd", RootMode.InPlace, true),
            new QuaterniusClip(Ual1, "Rig|Roll", "Roll", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Slide_Start", "Slide_Start", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Slide_Loop", "Slide_Loop", RootMode.InPlace, true),
            new QuaterniusClip(Ual2, "Armature|Slide_Exit", "Slide_Exit", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|ClimbUp_1m_RM", PlayerAnimatorIds.MantleClip, RootMode.RootMotion, false),
            // Unarmed light chain and hit reactions (P37): jab and cross (the hook and the kick are CMU
            // mocap: "Melee_Hook" is a diving lunge and "Hit_Knockback" a fall to the floor, reviewed on Ch45)
            new QuaterniusClip(Ual1, "Rig|Punch_Jab", CombatTimings.JabClip, RootMode.InPlace, false),
            new QuaterniusClip(Ual1, "Rig|Punch_Cross", CombatTimings.CrossClip, RootMode.InPlace, false),
            // Death (the player's and the enemies'): the body falls in place
            new QuaterniusClip(Ual1, "Rig|Death01", PlayerAnimatorIds.DeathClip, RootMode.InPlace, false),
            // The enemies' takes (EnemySetup, P40): sword cuts and their combo, the dash and the shield
            // charge (their step stays root motion: EnemyRootMotion applies it), the guard, the knockback
            new QuaterniusClip(Ual2, "Armature|Sword_Regular_A", "Sword_Regular_A", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Sword_Regular_B", "Sword_Regular_B", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Sword_Regular_C", "Sword_Regular_C", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Sword_Regular_Combo", "Sword_Regular_Combo", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Sword_Dash_RM", "Sword_Dash", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Shield_Dash_RM", "Shield_Dash", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Sword_Block", "Sword_Block", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Hit_Knockback", "Hit_Knockback", RootMode.InPlace, false),
            new QuaterniusClip(Ual1, "Rig|Sword_Attack", "Sword_Attack", RootMode.InPlace, false),
            // The archer raises its guard to draw its dagger, and lowers it (played backward) to put it away (P42)
            new QuaterniusClip(Ual1, "Rig|Punch_Enter", "Punch_Enter", RootMode.InPlace, false),
            // Picking a weapon up from the ground (E, P42): the candidates WeaponSetup measures
            new QuaterniusClip(Ual1, "Rig|PickUp_Table", "PickUp_Table", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|Farm_Harvest", "Farm_Harvest", RootMode.InPlace, false),
            new QuaterniusClip(Ual1, "Rig|Fixing_Kneeling", "Fixing_Kneeling", RootMode.InPlace, false),
            // P49: the main menu's portrait, the protagonist sitting on a rock on the lake's shore (MenuArtRenderer)
            new QuaterniusClip(Ual1, "Rig|Sitting_Idle_Loop", "Sitting_Idle", RootMode.InPlace, true),
            // P44: the light warrior's one-handed sword guard, a broken guard (the stagger of a parried attacker) and
            // getting up from the floor after a knockdown
            new QuaterniusClip(Ual1, "Rig|Sword_Idle", "Sword_Idle", RootMode.Baked, true),
            new QuaterniusClip(Ual2, "Armature|Idle_Shield_Break", "Idle_Shield_Break", RootMode.InPlace, false),
            new QuaterniusClip(Ual2, "Armature|LayToIdle", "LayToIdle", RootMode.InPlace, false),
            // P44: the armed guard (katana and kanabo): the sword block's parts, the blade raised in front (measured on
            // its contact sheet: up from n 0.14 to 0.57) — raising it, holding it (a loop of the held part) and lowering it
            new QuaterniusClip(Ual2, "Armature|Sword_Block", BlockArmedInClip, RootMode.InPlace, false, 0f, 0.15f),
            new QuaterniusClip(Ual2, "Armature|Sword_Block", BlockArmedHoldClip, RootMode.Baked, true, 0.15f, 0.45f),
            new QuaterniusClip(Ual2, "Armature|Sword_Block", BlockArmedOutClip, RootMode.InPlace, false, 0.55f, 1f),
        };

        // The armed guard's clips (P44)
        internal const string BlockArmedInClip = "Sword_Block_In", BlockArmedHoldClip = "Sword_Block_Hold", BlockArmedOutClip = "Sword_Block_Out";

        /// <summary>
        /// Imports the Quaternius libraries as Humanoid (their own Avatar) with only the takes the player
        /// uses. Their rig faces −Z in the raw file, so the root keeps its original orientation (like
        /// the LowPoly and DPS clips) turned 180°: the clip faces and moves forward. (With the root based
        /// on the body orientation, the result depended on the pose and came out facing backward.) Only
        /// the clip setter is used (T22).
        /// </summary>
        internal static void ConfigureQuaternius()
        {
            foreach (string path in new[] { Ual1, Ual2 })
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                {
                    Debug.LogError($"[PlayerAnimationSetup] No se encontró {path}.");
                    continue;
                }
                importer.animationType      = ModelImporterAnimationType.Human;
                importer.avatarSetup        = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation    = true;
                importer.importBlendShapes  = false;
                importer.importCameras      = false;
                importer.importLights       = false;

                var clips = new List<ModelImporterClipAnimation>();
                foreach (QuaterniusClip q in QuaterniusClips)
                {
                    if (q.File != path) continue;
                    // A fresh copy of the take for every clip: a take may give several clips (its parts)
                    foreach (ModelImporterClipAnimation take in importer.defaultClipAnimations)
                    {
                        if (q.Take != take.takeName) continue;
                        float first = take.firstFrame, last = take.lastFrame;
                        take.firstFrame             = Mathf.Lerp(first, last, q.From);
                        take.lastFrame              = Mathf.Lerp(first, last, q.To);
                        take.name                   = q.Name;
                        take.loopTime               = q.Loop;
                        take.rotationOffset         = 180f;
                        take.lockRootRotation       = true;                          // the code turns the body
                        take.lockRootHeightY        = q.Mode != RootMode.RootMotion;
                        take.lockRootPositionXZ     = q.Mode == RootMode.Baked;
                        take.keepOriginalOrientation = true;
                        take.keepOriginalPositionY  = false;
                        take.keepOriginalPositionXZ = false;
                        take.heightFromFeet         = true;
                        clips.Add(take);
                    }
                }
                importer.clipAnimations = clips.ToArray();
                importer.SaveAndReimport();
            }
        }

        /// <summary>Configures every CMU take of <see cref="CmuTakes"/> (the strikes, the weapons' moves and the slide's poses).</summary>
        internal static bool ConfigureCmuTakes()
        {
            // P46: the boxing hook of the old light chain is no longer used (P8: what is not used is deleted)
            foreach (string path in ObsoleteCmu)
                if (AssetDatabase.LoadMainAssetAtPath(path) != null && AssetDatabase.DeleteAsset(path))
                    Debug.Log($"[PlayerAnimationSetup] Eliminado {path} (ya no se usa)");
            bool ok = true;
            foreach (CmuTake take in CmuTakes)
                ok &= ConfigureCmuTake(take);
            return ok;
        }

        /// <summary>
        /// A CMU take (P37, P44): imported as Humanoid copying its actor's Avatar (MocapRetargetProbe builds it
        /// with the explicit Daz mapping; each CMU subject has its own skeleton), whole (as the probe does)
        /// plus its clips as sub-clips: the body's heading baked into the pose, the height from the feet in the
        /// pose, and the clip's step as root motion the motor applies (the attack states scale it toward the
        /// target) or removed (in place). Only the clip setter is used (T22): the take has no curves to lose.
        /// </summary>
        private static bool ConfigureCmuTake(CmuTake take)
        {
            Avatar cmu = MocapRetargetProbe.ImportActor(take.Source);
            if (cmu == null || !(AssetImporter.GetAtPath(take.Path) is ModelImporter importer))
            {
                Debug.LogError($"[PlayerAnimationSetup] Falta el Avatar {take.Source} o {take.Path}.");
                return false;
            }
            if (importer.animationType != ModelImporterAnimationType.Human || importer.sourceAvatar != cmu)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup   = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar  = cmu;
                importer.SaveAndReimport();
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation    = true;
            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes.Length == 0) { Debug.LogError($"[PlayerAnimationSetup] {take.Path} no tiene tomas."); return false; }

            ModelImporterClipAnimation whole = takes[0];
            whole.name = System.IO.Path.GetFileNameWithoutExtension(take.Path);
            whole.loopTime = false;
            whole.lockRootRotation = false;
            // An ACCAD take is also motion matching locomotion (P47): its height baked like MocapRetargetProbe imports it,
            // and without its first frame, the T-pose bvh2fbx.py adds
            whole.lockRootHeightY = MxMLocomotionBuilder.IsGroundLocomotion(take.Path);
            if (take.Path.StartsWith(AccadFolder)) whole.firstFrame = Mathf.Max(whole.firstFrame, 1f);
            whole.lockRootPositionXZ = false;
            whole.keepOriginalOrientation = false;
            whole.keepOriginalPositionY = false;
            whole.keepOriginalPositionXZ = false;
            whole.heightFromFeet = true;

            var clips = new List<ModelImporterClipAnimation> { whole };
            foreach (CmuClip c in take.Clips)
            {
                ModelImporterClipAnimation sub = importer.defaultClipAnimations[0];
                sub.name                    = c.Clip;
                if (c.FirstFrame >= 0f)
                {
                    sub.firstFrame = c.FirstFrame;
                    sub.lastFrame  = c.LastFrame;
                }
                sub.loopTime                = c.Loop;
                sub.loopPose                = false;
                sub.rotationOffset          = c.Turn;
                sub.lockRootRotation        = true;    // the code turns the body (toward the target)
                sub.keepOriginalOrientation = false;   // based on the body's orientation at the start
                sub.lockRootHeightY         = true;
                sub.keepOriginalPositionY   = false;
                sub.heightFromFeet          = true;
                sub.lockRootPositionXZ      = false;   // the step stays root motion (in place unless applied)
                sub.keepOriginalPositionXZ  = false;
                clips.Add(sub);
            }
            importer.clipAnimations = clips.ToArray();
            importer.SaveAndReimport();
            bool ok = true;
            foreach (CmuClip c in take.Clips)
                ok &= Check(LoadClip(take.Path, c.Clip) != null, $"CMU: el clip {c.Clip} existe en {take.Path}");
            return ok;
        }

        /// <summary>
        /// Writes <paramref name="path"/> as <paramref name="source"/> played backward (every curve,
        /// muscles and root, mirrored in time), keeping the asset's GUID when it already exists. A
        /// forward walk reversed is a convincing backward walk with the same pace and footfall.
        /// </summary>
        private static void GenerateReversedClip(AnimationClip source, string path)
        {
            if (source == null) return;
            if (!AssetDatabase.IsValidFolder(GeneratedFolder))
                AssetDatabase.CreateFolder("Assets/Characters/Player/Animations", "Generated");

            var reversed = new AnimationClip { frameRate = source.frameRate };
            float length = source.length;
            int curves = 0;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source))
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(source, binding);
                var keys = new Keyframe[curve.length];
                for (int i = 0; i < curve.length; i++)
                {
                    Keyframe k = curve.keys[curve.length - 1 - i];
                    keys[i] = new Keyframe(length - k.time, k.value, -k.outTangent, -k.inTangent, k.outWeight, k.inWeight);
                }
                AnimationUtility.SetEditorCurve(reversed, binding, new AnimationCurve(keys));
                curves++;
            }
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(source);
            AnimationUtility.SetAnimationClipSettings(reversed, settings);

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(reversed, existing);
                existing.name = System.IO.Path.GetFileNameWithoutExtension(path);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(reversed, path);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[PlayerAnimationSetup] {path}: '{source.name}' invertido ({curves} curvas).");
        }

        /// <summary>Ch45 guard transitions are in place: everything stays in the pose.</summary>
        private static void BakeRootIntoPose(ModelImporterClipAnimation clip)
        {
            clip.lockRootRotation        = true;
            clip.lockRootHeightY         = true;
            clip.lockRootPositionXZ      = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY   = true;
            clip.keepOriginalPositionXZ  = true;
        }

        private static AnimatorController BuildController(ClipSet c)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // Rebuild in place so the asset keeps its GUID (Player.prefab references it).
            foreach (AnimatorControllerParameter p in controller.parameters)
                controller.RemoveParameter(p);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states)
                sm.RemoveState(s.state);
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (sub is BlendTree) Object.DestroyImmediate(sub, true);
            }

            // IK pass: OnAnimatorIK drives the vault hand (PlayerAnimatorIK → PlayerAnimator.ApplyIK)
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            sm = controller.layers[0].stateMachine;

            controller.AddParameter(PlayerAnimatorIds.MoveX, AnimatorControllerParameterType.Float);
            controller.AddParameter(PlayerAnimatorIds.MoveZ, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = PlayerAnimatorIds.LocomotionRate,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            controller.AddParameter(PlayerAnimatorIds.DodgeX, AnimatorControllerParameterType.Float);
            controller.AddParameter(PlayerAnimatorIds.DodgeY, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = PlayerAnimatorIds.ParkourSpeed,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            controller.AddParameter(new AnimatorControllerParameter { name = PlayerAnimatorIds.SlideEnterRate, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            // Locomotion: 2D directional blend on the velocity under the body (MoveX right, MoveZ
            // forward, m/s). Every clip sits at its measured ground velocity (ClipMeasurement), so the
            // blend picks the clips whose pace and direction match the real movement: walk, jog, run,
            // walking and running backward, strafes and diagonals. Beyond the run, LocomotionRate
            // plays it faster (sprint) instead of sliding the feet.
            Dictionary<AnimationClip, Vector2> pace = ClipMeasurement.GroundVelocities(c.Locomotion);
            AnimatorState locomotion = controller.CreateBlendTreeInController(PlayerAnimatorIds.LocomotionName, out BlendTree locoTree, 0);
            locoTree.blendType = BlendTreeType.FreeformDirectional2D;
            locoTree.blendParameter = PlayerAnimatorIds.MoveX;
            locoTree.blendParameterY = PlayerAnimatorIds.MoveZ;
            locoTree.AddChild(c.Idle, Vector2.zero);
            foreach (AnimationClip clip in c.Locomotion)
            {
                if (clip == c.Idle) continue;
                locoTree.AddChild(clip, pace[clip]);
                Debug.Log($"[PlayerAnimationSetup] Locomoción: '{clip.name}' en ({pace[clip].x:F2}, {pace[clip].y:F2}) m/s");
            }
            _fastestClipSpeed = pace[c.Run].y;
            locomotion.speedParameter = PlayerAnimatorIds.LocomotionRate;
            locomotion.speedParameterActive = true;
            sm.defaultState = locomotion;

            // Crouch: idle and crouched walk at its measured pace (the body turns toward where it moves)
            Dictionary<AnimationClip, Vector2> crouchPace = ClipMeasurement.GroundVelocities(new[] { c.CrouchFwd });
            AnimatorState crouch = controller.CreateBlendTreeInController(PlayerAnimatorIds.CrouchName, out BlendTree crouchTree, 0);
            crouchTree.blendType = BlendTreeType.FreeformDirectional2D;
            crouchTree.blendParameter = PlayerAnimatorIds.MoveX;
            crouchTree.blendParameterY = PlayerAnimatorIds.MoveZ;
            crouchTree.AddChild(c.CrouchIdle, Vector2.zero);
            crouchTree.AddChild(c.CrouchFwd, new Vector2(0f, Mathf.Max(0.3f, crouchPace[c.CrouchFwd].y)));

            // Air
            AddState(sm, PlayerAnimatorIds.JumpName, c.JumpUp, 1f, new Vector2(500, 0));
            AddState(sm, PlayerAnimatorIds.FallName, c.FallLoop, 1f, new Vector2(500, 60));
            AnimatorState land     = AddState(sm, PlayerAnimatorIds.LandName, c.Land, Fit(c.Land, LandTime), new Vector2(500, 120));
            AnimatorState landRun  = AddState(sm, PlayerAnimatorIds.LandRunName, c.LandRun, Fit(c.LandRun, LandRunTime), new Vector2(500, 180));
            AnimatorState landHard = AddState(sm, PlayerAnimatorIds.LandHardName, c.Land, Fit(c.Land, LandHardTime), new Vector2(500, 240));
            AddExitTimeTransition(land, locomotion);
            AddExitTimeTransition(landRun, locomotion);
            AddExitTimeTransition(landHard, locomotion, 0.8f, 0.3f); // the recovery blends into locomotion
            AnimatorState landRoll = AddState(sm, PlayerAnimatorIds.LandRollName, c.Roll, Fit(c.Roll, LandRollTime), new Vector2(500, 300));
            AddExitTimeTransition(landRoll, locomotion, 0.8f, 0.25f); // the roll comes up running

            // Vaults (P36): one state per clip of the VaultCatalog (Kinematica mocap, and its mirror). The
            // rate follows PlayerVaultState (ParkourSpeed); Foot IK keeps the mocap's own foot contacts
            // on Ch45 (without it the retargeted feet skate and sink, MocapRetargetProbe)
            for (int i = 0; i < c.Vaults.Count; i++)
            {
                AnimatorState vault = AddState(sm, c.Vaults[i].name, c.Vaults[i], 1f, new Vector2(800 + 250 * (i % 2), -60 - 60 * (i / 2)));
                vault.speedParameter = PlayerAnimatorIds.ParkourSpeed;
                vault.speedParameterActive = true;
                vault.iKOnFeet = true;
            }

            // Slide (Quaternius, measured): the drop reaches the ground at 0.42 of "Slide_Start" (0.35 s,
            // faster for a faster entry), "Slide_Loop" is a true loop that lasts as long as the FSM's
            // contextual slide, and "Slide_Exit" gets up into the run
            AnimatorState slide     = AddState(sm, PlayerAnimatorIds.SlideName, c.SlideEnter, 1f, new Vector2(800, 60));
            slide.speedParameter = PlayerAnimatorIds.SlideEnterRate;
            slide.speedParameterActive = true;
            AnimatorState slideLoop = AddState(sm, PlayerAnimatorIds.SlideLoopName, c.SlideLoop, 1f, new Vector2(1050, 60));
            AnimatorState slideExit = AddState(sm, PlayerAnimatorIds.SlideExitName, c.SlideExit, 1f, new Vector2(1050, 120));
            // The last frame of "Slide_Start" is the first of "Slide_Loop" (measured): no blend needed,
            // and a blend there let a hand sink into the floor (the IK did not hold it mid-transition)
            AddExitTimeTransition(slide, slideLoop, 1f, 0f);
            AddExitTimeTransition(slideExit, locomotion, 0.85f, 0.15f);

            // Mantle: Quaternius "ClimbUp_1m" with root motion, warped onto the measured top
            AddState(sm, PlayerAnimatorIds.MantleName, c.Mantle, 1f, new Vector2(800, 120));

            AnimatorState ledgeGrab = AddState(sm, PlayerAnimatorIds.LedgeGrabName, c.LedgeEnter, ParkourClipSpeed, new Vector2(800, 180));
            AnimatorState ledgeHang = AddState(sm, PlayerAnimatorIds.LedgeHangName, c.LedgeHang, 1f, new Vector2(1050, 180));
            AddState(sm, PlayerAnimatorIds.LedgeClimbName, c.LedgeClimb, ParkourClipSpeed, new Vector2(800, 240));
            AddState(sm, PlayerAnimatorIds.LedgeDropName, c.LedgeDrop, 1f, new Vector2(800, 300));
            AddState(sm, PlayerAnimatorIds.ShimmyRightName, c.ShimmyRight, 1f, new Vector2(1300, 150));
            AddState(sm, PlayerAnimatorIds.ShimmyLeftName, c.ShimmyLeft, 1f, new Vector2(1300, 210));
            AddExitTimeTransition(ledgeGrab, ledgeHang, 0.9f, 0.15f);

            // Combat (P37; karate since P46): the unarmed light chain oi-zuki → oi-zuki → mawashi-geri, the front kick
            // of the heavy attack, the side kick that closes the chain and the hit reactions. Each plays at the rate
            // CombatTimings sets (the GDD's pace); the states follow the clip's progress (hit stop pauses the
            // Animator). The CMU mocap needs Foot IK on Ch45
            AddState(sm, PlayerAnimatorIds.LightAttack1Name, c.OiZukiR, CombatTimings.OiZukiR.Rate, new Vector2(-300, -120)).iKOnFeet = true;
            AddState(sm, PlayerAnimatorIds.LightAttack2Name, c.OiZukiL, CombatTimings.OiZukiL.Rate, new Vector2(-300, -60)).iKOnFeet = true;
            AddState(sm, PlayerAnimatorIds.LightAttack3Name, c.Hook, CombatTimings.Hook.Rate, new Vector2(-300, 0)).iKOnFeet = true;
            AddState(sm, CombatTimings.MawashiState, c.Mawashi, CombatTimings.Mawashi.Rate, new Vector2(-300, 240)).iKOnFeet = true;
            AddState(sm, CombatTimings.SpinKickState, c.SpinKick, CombatTimings.SpinKick.Rate, new Vector2(-300, 300)).iKOnFeet = true;
            AddState(sm, PlayerAnimatorIds.HeavyAttackName, c.Kick, CombatTimings.Kick.Rate, new Vector2(-300, 120)).iKOnFeet = true;
            AddState(sm, CombatTimings.YokoState, c.Yoko, CombatTimings.Yoko.Rate, new Vector2(-300, 180)).iKOnFeet = true;
            // The hit reactions by direction (P47): a step of the ACCAD actor away from the blow, with Foot IK
            for (int i = 0; i < HitDirection.States.Length; i++)
                AddState(sm, HitDirection.States[i].State, c.Reactions[i], HitDirection.Rate, new Vector2(-550, 120 + i * 60)).iKOnFeet = true;
            AddState(sm, PlayerAnimatorIds.DeathName, c.Death, 1f, new Vector2(-550, 240));
            AddState(sm, PlayerAnimatorIds.GetUpName, c.GetUp, 1.4f, new Vector2(-550, 300));   // (2026-11-28) after a knockdown

            // The weapons' moves and picking one up (P42): WeaponSetup owns their list and rates
            WeaponSetup.AddStates(sm);

            // Guard: Ch45 enter transition → LowPoly blocking loop; exit transition → Locomotion
            AnimatorState blockEnter = AddState(sm, PlayerAnimatorIds.BlockEnterName, c.GuardEnter, Fit(c.GuardEnter, GuardTransitionTime), new Vector2(-300, 200));
            AnimatorState blockLoop  = AddState(sm, PlayerAnimatorIds.BlockLoopName, c.Blocking, 1f, new Vector2(-300, 260));
            AnimatorState blockExit  = AddState(sm, PlayerAnimatorIds.BlockExitName, c.GuardExit, Fit(c.GuardExit, GuardTransitionTime), new Vector2(-300, 320));
            AddExitTimeTransition(blockEnter, blockLoop);
            AddExitTimeTransition(blockExit, locomotion);

            // Armed guard (P44, katana and kanabo): the blade raised in front, held, and lowered into the locomotion
            AnimatorState armedIn   = AddState(sm, PlayerAnimatorIds.BlockArmedEnterName, c.BlockArmedIn, Fit(c.BlockArmedIn, ArmedGuardTime), new Vector2(-300, 380));
            AnimatorState armedHold = AddState(sm, PlayerAnimatorIds.BlockArmedLoopName, c.BlockArmedHold, 1f, new Vector2(-300, 440));
            AnimatorState armedOut  = AddState(sm, PlayerAnimatorIds.BlockArmedExitName, c.BlockArmedOut, Fit(c.BlockArmedOut, ArmedGuardTime * 1.5f), new Vector2(-300, 500));
            AddExitTimeTransition(armedIn, armedHold, 1f, 0.05f);
            AddExitTimeTransition(armedOut, locomotion, 0.75f, 0.2f);

            // The combat slide (P44): down into the low stance of its direction, held while the body glides (the
            // clips do not loop: the last frame holds), and back up out of it. Side: the CMU deep sidestep to the
            // right, mirrored for the left; forward and back: the CMU lunge, mirrored for back (the other leg
            // leads). Each child is fitted to the same time, so any blend of two drops together
            AnimatorState dodge = BuildSlideTree(controller, PlayerAnimatorIds.DodgeName, c.SlideLungeIn, c.SlideSideIn, CombatTimings.SlideDodgeDrop);
            AnimatorState dodgeOut = BuildSlideTree(controller, PlayerAnimatorIds.DodgeOutName, c.SlideLungeOut, c.SlideSideOut, CombatTimings.SlideDodgeRecover);
            AddExitTimeTransition(dodgeOut, locomotion, 0.8f, 0.15f);

            PlaceState(sm, locomotion, new Vector2(100, 0));
            PlaceState(sm, dodge, new Vector2(100, 200));
            PlaceState(sm, dodgeOut, new Vector2(100, 260));
            PlaceState(sm, crouch, new Vector2(100, 100));

            BuildStanceLayer(controller, c);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PlayerAnimationSetup] Controller generado: {ControllerPath} ({sm.states.Length} estados, {controller.parameters.Length} parámetros).");
            return controller;
        }

        /// <summary>
        /// A 2D directional blend of the slide's stance: <paramref name="lunge"/> forward and mirrored back,
        /// <paramref name="side"/> to the right and mirrored to the left, each child fitted to <paramref name="seconds"/>.
        /// </summary>
        private static AnimatorState BuildSlideTree(AnimatorController controller, string name, AnimationClip lunge, AnimationClip side, float seconds)
        {
            AnimatorState state = controller.CreateBlendTreeInController(name, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.SimpleDirectional2D;
            tree.blendParameter = PlayerAnimatorIds.DodgeX;
            tree.blendParameterY = PlayerAnimatorIds.DodgeY;
            tree.children = new[]
            {
                new ChildMotion { motion = lunge, position = new Vector2(0f, 1f), timeScale = lunge.length / seconds, mirror = false },
                new ChildMotion { motion = lunge, position = new Vector2(0f, -1f), timeScale = lunge.length / seconds, mirror = true },
                new ChildMotion { motion = side, position = new Vector2(1f, 0f), timeScale = side.length / seconds, mirror = false },
                new ChildMotion { motion = side, position = new Vector2(-1f, 0f), timeScale = side.length / seconds, mirror = true },
            };
            state.iKOnFeet = true; // CMU mocap: its feet need the Humanoid Foot IK on Ch45
            return state;
        }

        /// <summary>Path of the stance layer's arms-only mask.</summary>
        internal const string StanceMaskPath = "Assets/Characters/Player/PosturaBrazos.mask";

        /// <summary>
        /// The stance layer (P44): layer 1 of the controller, an override masked to the arms and fingers, with one
        /// looping state per guard (fists, katana, kanabo). PlayerAnimator drives its weight (only in the
        /// locomotion, while fighting) and the same clip on a motion matching layer.
        /// </summary>
        private static void BuildStanceLayer(AnimatorController controller, ClipSet c)
        {
            AvatarMask mask = ArmsMask(StanceMaskPath);
            while (controller.layers.Length > 1) controller.RemoveLayer(controller.layers.Length - 1);
            var stateMachine = new AnimatorStateMachine { name = PlayerAnimatorIds.StanceLayerName, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(stateMachine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = PlayerAnimatorIds.StanceLayerName,
                stateMachine = stateMachine,
                avatarMask = mask,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f,
            });
            AnimatorState unarmed = AddState(stateMachine, PlayerAnimatorIds.StanceUnarmedName, c.StanceUnarmed, 1f, new Vector2(300, 0));
            AddState(stateMachine, PlayerAnimatorIds.StanceKatanaName, c.StanceKatana, 1f, new Vector2(300, 60));
            AddState(stateMachine, PlayerAnimatorIds.StanceKanaboName, c.StanceKanabo, 1f, new Vector2(300, 120));
            stateMachine.defaultState = unarmed;
        }

        /// <summary>An AvatarMask of the arms and fingers only (the legs, the hips and the spine keep the locomotion), at <paramref name="path"/>.</summary>
        internal static AvatarMask ArmsMask(string path)
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, path);
            }
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                                                     part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            mask.transformCount = 0;
            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static bool AssignToPrefab(AnimatorController controller, Avatar avatar)
        {
            float soleBelowRoot = MeasureIdleSole(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError($"[PlayerAnimationSetup] No se pudo abrir {PrefabPath}.");
                return false;
            }

            try
            {
                Transform model = root.transform.Find(ModelChildName);
                Animator animator = model != null ? model.GetComponent<Animator>() : null;
                if (animator == null)
                {
                    Debug.LogError("[PlayerAnimationSetup] Player.prefab no tiene el hijo 'Model' con Animator. Corre 'Configurar Modelo del Jugador'.");
                    return false;
                }

                animator.runtimeAnimatorController = controller;
                animator.avatar = avatar;
                animator.applyRootMotion = true; // the motor reads it (PlayerAnimatorIK handles OnAnimatorMove)
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                CharacterController body = ConfigureMotor(root);

                // Soles on the collider bottom: the model was centered on its renderer bounds, which
                // include padding, and stood ~11 cm above the ground (measured on the idle pose).
                // (a CharacterController rests its skin width above the ground)
                model.localPosition = new Vector3(0f, body.center.y - body.height * 0.5f - body.skinWidth - soleBelowRoot, 0f);

                ConfigureMotionMatching(root, model);

                if (model.GetComponent<PlayerAnimatorIK>() == null)
                    model.gameObject.AddComponent<PlayerAnimatorIK>();
                if (root.GetComponent<PlayerContactIK>() == null)
                    root.AddComponent<PlayerContactIK>();

                // Animation Rigging (P31): feet on the ground and head look on the final pose, driven by
                // PlayerRig. The motor moves the body after the animation (PlayerMovement.LateUpdate)
                float rootAboveFloor = model.localPosition.y - (body.center.y - body.height * 0.5f - body.skinWidth);
                PlayerRigSetup.Build(animator, rootAboveFloor, true);
                if (root.GetComponent<PlayerRig>() == null)
                    root.AddComponent<PlayerRig>();

                var playerAnimator = root.GetComponent<PlayerAnimator>();
                if (playerAnimator == null)
                    playerAnimator = root.AddComponent<PlayerAnimator>();
                var so = new SerializedObject(playerAnimator);
                so.FindProperty("animator").objectReferenceValue = animator;
                so.FindProperty("fastestClipSpeed").floatValue = _fastestClipSpeed;
                // The combat stance (P44): its mask and the guard of each weapon
                so.FindProperty("stanceMask").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AvatarMask>(StanceMaskPath);
                so.FindProperty("unarmedStance").objectReferenceValue = LoadClip(LowPolyCombat + "IdleCombat.fbx", "IdleCombat");
                so.FindProperty("katanaStance").objectReferenceValue = LoadClip(CmuFolder + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaGuardClip);
                so.FindProperty("kanaboStance").objectReferenceValue = LoadClip(CmuFolder + "CMU_124_07_BaseballSwing.fbx", CombatTimings.KanaboGuardClip);
                so.ApplyModifiedPropertiesWithoutUndo();

                // The body's own recoil when it is struck (P44), on the final pose
                var flinch = root.GetComponent<HitReaction>();
                if (flinch == null) flinch = root.AddComponent<HitReaction>();
                var fo = new SerializedObject(flinch);
                fo.FindProperty("animator").objectReferenceValue = animator;
                fo.ApplyModifiedPropertiesWithoutUndo();

                // Movement values of the human-scale tuning (P23) and the auto step layers
                var movement = new SerializedObject(root.GetComponent<PlayerMovement>());
                movement.FindProperty("vaultCatalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VaultCatalog>(VaultCatalogBuilder.CatalogPath);
                // Gaits (P39, 2026-10-10: +25 % over the mocap's P33/P34, which motion matching plays ×1.25,
                // PlayerMxMLocomotion.TimeScale)
                movement.FindProperty("BaseSpeed").floatValue = 4.25f;
                movement.FindProperty("SprintMultiplier").floatValue = 1.41f;
                movement.FindProperty("WalkSpeed").floatValue = 1.6f;
                movement.FindProperty("BackpedalSpeed").floatValue = 1.5f; // (2026-11-23) a backward walk, not a run
                movement.FindProperty("CrouchSpeed").floatValue = 1.25f;
                movement.FindProperty("SlideMinSpeed").floatValue = 1.8f;
                movement.FindProperty("SlideFriction").floatValue = 2.5f;
                movement.FindProperty("RollMinSpeed").floatValue = 2f;
                movement.FindProperty("SlideSpeed").floatValue = 7.5f;
                movement.FindProperty("JumpSpeed").floatValue = 4.5f;
                // Response (P39): quicker starts, stops and turns outside the motion matching, and shorter
                // recoveries after landings and rolls
                movement.FindProperty("Acceleration").floatValue = 14f;
                movement.FindProperty("Deceleration").floatValue = 18f;
                movement.FindProperty("AirAcceleration").floatValue = 5f;
                movement.FindProperty("HardLandingRecovery").floatValue = 0.5f;
                movement.FindProperty("RollRecovery").floatValue = 0.35f;
                movement.FindProperty("turnSmoothTime").floatValue = 0.09f;
                movement.FindProperty("sprintTurnSmoothTime").floatValue = 0.15f;
                movement.FindProperty("maxTurnRateStill").floatValue = 900f;
                movement.FindProperty("maxLateralAcceleration").floatValue = 11f;
                movement.FindProperty("stepLayer").intValue = LayerMask.GetMask("Ground", "Obstacle");
                movement.FindProperty("ceilingLayer").intValue = LayerMask.GetMask("Ground", "Obstacle");
                movement.ApplyModifiedPropertiesWithoutUndo();

                var env = new SerializedObject(root.GetComponent<EnvironmentChecker>());
                env.FindProperty("landingLayer").intValue = LayerMask.GetMask("Ground", "Obstacle");
                env.ApplyModifiedPropertiesWithoutUndo();

                var contact = new SerializedObject(root.GetComponent<PlayerContactIK>());
                contact.FindProperty("groundLayer").intValue = LayerMask.GetMask("Ground", "Obstacle");
                contact.FindProperty("wallLayer").intValue = LayerMask.GetMask("Obstacle");
                contact.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[PlayerAnimationSetup] Player.prefab: controller asignado, Model a y = {model.localPosition.y:F3} (suela {soleBelowRoot:F3} m bajo su raíz), CharacterController, motion matching, PlayerAnimator, PlayerAnimatorIK, PlayerContactIK y el rig de Animation Rigging (PlayerRig) presentes.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// The body is a CharacterController (P30): it takes the size of the former CapsuleCollider
        /// (or keeps its own), and the Rigidbody and the capsule go away.
        /// </summary>
        private static CharacterController ConfigureMotor(GameObject root)
        {
            var capsule = root.GetComponent<CapsuleCollider>();
            var body = root.GetComponent<CharacterController>() ?? root.AddComponent<CharacterController>();
            if (capsule != null)
            {
                body.height = capsule.height;
                body.center = capsule.center;
            }
            // Human width: the former capsule (0.54 m, fitted to the renderer bounds with the arms) was
            // wider than the shoulders, and a CharacterController is never lower than twice its radius,
            // so the slide's body (half height) stayed 1.13 m tall and hit the 1.2 m bar
            body.radius = BodyRadius;
            body.slopeLimit = 45f;
            body.stepOffset = ParkourStandard.StepMaxHeight;
            body.skinWidth = BodySkinWidth;
            body.minMoveDistance = 0f; // every move counts, also the slowest walk
            var rigidbody = root.GetComponent<Rigidbody>();
            if (rigidbody != null) Object.DestroyImmediate(rigidbody, true);
            if (capsule != null) Object.DestroyImmediate(capsule, true);
            return body;
        }

        /// <summary>Radius of the body (m): the shoulders of Ch45, not its arms.</summary>
        private const float BodyRadius = 0.35f;

        /// <summary>Skin of the CharacterController (m): about 10 % of its radius, as the Unity manual recommends.</summary>
        private const float BodySkinWidth = 0.035f;

        /// <summary>
        /// Motion matching locomotion (P29): MxMAnimator and its trajectory generator on the model,
        /// fed with the database of MxMLocomotionBuilder, and PlayerMxMLocomotion on the root. Same
        /// settings MxMLocomotionProbe measured: root motion to the motor (PlayerAnimatorIK is the
        /// applicator), Humanoid Foot IK, favour the current pose and test the next one.
        /// </summary>
        private static void ConfigureMotionMatching(GameObject root, Transform model)
        {
            var animData = AssetDatabase.LoadAssetAtPath<MxM.MxMAnimData>(MxMLocomotionBuilder.AnimDataPath);
            if (animData == null)
            {
                Debug.LogWarning($"[PlayerAnimationSetup] No existe {MxMLocomotionBuilder.AnimDataPath}: corre 'Construir Datos de Motion Matching'. El jugador se mueve sin motion matching.");
                return;
            }

            var trajectory = model.GetComponent<MxM.MxMTrajectoryGenerator>() ?? model.gameObject.AddComponent<MxM.MxMTrajectoryGenerator>();
            var st = new SerializedObject(trajectory);
            st.FindProperty("m_customInput").boolValue = true;
            st.FindProperty("m_maxSpeed").floatValue = 4.25f;
            st.FindProperty("m_camTransform").objectReferenceValue = null; // the intention arrives in world space
            st.ApplyModifiedPropertiesWithoutUndo();

            var mxm = model.GetComponent<MxM.MxMAnimator>() ?? model.gameObject.AddComponent<MxM.MxMAnimator>();
            var sm = new SerializedObject(mxm);
            SerializedProperty data = sm.FindProperty("m_animData");
            data.arraySize = 1;
            data.GetArrayElementAtIndex(0).objectReferenceValue = animData;
            sm.FindProperty("m_animationRoot").objectReferenceValue = root.transform;
            sm.FindProperty("m_rootMotionMode").enumValueIndex = (int)MxM.EMxMRootMotion.RootMotionApplicator;
            sm.FindProperty("m_applyHumanoidFootIK").boolValue = true;
            sm.FindProperty("m_favourCurrentPose").boolValue = true;
            // (2026-11-29, Axel: "la carrera se ve entrecortada y repetitiva") a search every 0.012 s with the current
            // pose barely favoured (0.95) jumped between takes several times a second, each jump a new 0.3 s blend: the
            // run kept restarting its stride. Every 0.05 s, with the current take at 0.75 of its cost, a stride plays out
            // and a turn or a change of speed still wins at once (its trajectory cost is far higher)
            sm.FindProperty("m_updateInterval").floatValue = 0.05f;
            sm.FindProperty("m_currentPoseFavour").floatValue = 0.75f;
            // The past of the goal is the body's real history (PlayerMxMLocomotion scales it to the mocap's
            // units, P39): copied from the current pose, a slow take kept itself (the back diagonal stuck at 1.5 m/s)
            sm.FindProperty("m_pastTrajectoryMode").enumValueIndex = (int)MxM.EPastTrajectoryMode.ActualHistory;
            sm.FindProperty("m_nextPoseToleranceTest").boolValue = true;
            sm.FindProperty("m_longErrorWarpType").enumValueIndex = (int)MxM.ELongitudinalErrorWarp.None;
            sm.FindProperty("m_debugGoal").boolValue = false;
            sm.FindProperty("m_debugChosenTrajectory").boolValue = false;
            sm.FindProperty("m_debugCurrentPose").boolValue = false;
            sm.ApplyModifiedPropertiesWithoutUndo();

            var locomotion = root.GetComponent<PlayerMxMLocomotion>() ?? root.AddComponent<PlayerMxMLocomotion>();
            var sl = new SerializedObject(locomotion);
            sl.FindProperty("mxm").objectReferenceValue = mxm;
            sl.FindProperty("trajectory").objectReferenceValue = trajectory;
            sl.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─── Validation ──────────────────────────────────────────────────────────────

        private static bool Validate()
        {
            bool ok = true;

            Avatar avatar = LoadAvatar(ModelPath);
            ok &= Check(avatar != null && avatar.isValid && avatar.isHuman, $"Avatar Humanoid válido en {ModelPath}");

            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { DpsFolder.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Avatar a = LoadAvatar(path);
                ok &= Check(a != null && a.isValid && a.isHuman, $"Avatar Humanoid válido en {path}");
            }

            foreach (string path in new[] { Ual1, Ual2 })
            {
                Avatar a = LoadAvatar(path);
                ok &= Check(a != null && a.isValid && a.isHuman, $"Avatar Humanoid válido en {path}");
            }
            ok &= Check(AssetDatabase.LoadAssetAtPath<AnimationClip>(WalkBackwardPath) != null, $"Existe el clip generado {WalkBackwardPath}");

            ReportMaterials();

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            ok &= Check(controller != null, $"Existe {ControllerPath}");
            if (controller != null)
            {
                ok &= Check(controller.layers[0].iKPass, "IK Pass activo en la capa base");
                foreach (ChildAnimatorState s in controller.layers[0].stateMachine.states)
                    ok &= Check(HasAllMotions(s.state.motion), $"Estado '{s.state.name}' tiene todos sus clips");
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            ok &= Check(prefab != null && CountMissingScripts(prefab) == 0, "Player.prefab sin Missing Scripts");
            if (prefab != null)
            {
                Transform model = prefab.transform.Find(ModelChildName);
                Animator animator = model != null ? model.GetComponent<Animator>() : null;
                ok &= Check(animator != null && animator.runtimeAnimatorController == controller, "Animator de 'Model' usa PlayerAnimator.controller");
                ok &= Check(animator != null && animator.applyRootMotion, "Apply Root Motion activado (lo maneja PlayerAnimatorIK: el motor lo usa en la locomoción y en el parkour)");
                ok &= Check(prefab.GetComponent<PlayerAnimator>() != null, "Player.prefab tiene PlayerAnimator");
                ok &= Check(prefab.GetComponent<PlayerContactIK>() != null, "Player.prefab tiene PlayerContactIK");
                ok &= Check(model != null && model.GetComponent<PlayerAnimatorIK>() != null, "'Model' tiene PlayerAnimatorIK");
                var rigBuilder = model != null ? model.GetComponent<UnityEngine.Animations.Rigging.RigBuilder>() : null;
                var feet = model != null ? model.GetComponentInChildren<GroundContactConstraint>(true) : null;
                var look = model != null ? model.GetComponentInChildren<HeadLookConstraint>(true) : null;
                ok &= Check(rigBuilder != null && rigBuilder.layers.Count == 1 && rigBuilder.layers[0].rig != null &&
                            feet != null && ((UnityEngine.Animations.Rigging.IRigConstraint)feet).IsValid() &&
                            look != null && ((UnityEngine.Animations.Rigging.IRigConstraint)look).IsValid() &&
                            prefab.GetComponent<PlayerRig>() != null,
                            "Rig de Animation Rigging (P31): RigBuilder con ContactRig, pies (GroundContactConstraint) y mirada (HeadLookConstraint) válidos, y PlayerRig");
                var body = prefab.GetComponent<CharacterController>();
                ok &= Check(body != null && prefab.GetComponent<Rigidbody>() == null && prefab.GetComponent<CapsuleCollider>() == null,
                            "El cuerpo es un CharacterController (sin Rigidbody ni CapsuleCollider, P30)");
                var locomotion = prefab.GetComponent<PlayerMxMLocomotion>();
                var mxm = model != null ? model.GetComponent<MxM.MxMAnimator>() : null;
                ok &= Check(locomotion != null && mxm != null && mxm.AnimData != null && mxm.AnimData.Length == 1 && mxm.AnimData[0] != null,
                            "Motion matching configurado (PlayerMxMLocomotion y MxMAnimator con su base de datos)");

                if (model != null && body != null)
                {
                    float halfHeight = body.height * 0.5f - body.center.y + body.skinWidth;
                    float soleGap = model.localPosition.y + halfHeight + MeasureIdleSole(prefab);

                    ok &= Check(Mathf.Abs(soleGap) < 0.01f, $"De pie, las suelas tocan la base del collider (diferencia {soleGap * 100f:F1} cm)");
                }

                var catalog = AssetDatabase.LoadAssetAtPath<VaultCatalog>(VaultCatalogBuilder.CatalogPath);
                ok &= Check(catalog != null && catalog.Variants != null && catalog.Variants.Length > 0,
                            $"Existe el catálogo de vaults {VaultCatalogBuilder.CatalogPath} con clips (P36)");
                ok &= Check(catalog != null && prefab.GetComponent<PlayerMovement>().VaultCatalog == catalog, "PlayerMovement usa el catálogo de vaults");
                if (catalog != null && controller != null)
                {
                    var states = new HashSet<string>(controller.layers[0].stateMachine.states.Select(st => st.state.name));
                    foreach (VaultVariant v in catalog.Variants)
                        ok &= Check(states.Contains(v.State), $"El controller tiene el estado del vault '{v.State}'");
                }

                if (animator != null && controller != null)
                    ok &= ValidatePoses(prefab, controller);
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int sceneMissing = 0;
            foreach (GameObject go in scene.GetRootGameObjects())
                sceneMissing += CountMissingScripts(go);
            ok &= Check(sceneMissing == 0, $"{ScenePath} sin Missing Scripts");
            ok &= ParkourTestCircuitBuilder.Validate(scene);

            Debug.Log(ok ? "[PlayerAnimationSetup] VALIDACIÓN OK" : "[PlayerAnimationSetup] VALIDACIÓN CON ERRORES");
            return ok;
        }

        private static void ReportMaterials()
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (!(obj is Material mat)) continue;
                Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                Texture bump    = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                string bumpPath = bump != null ? AssetDatabase.GetAssetPath(bump) : "-";
                bool bumpIsNormal = bump != null && AssetImporter.GetAtPath(bumpPath) is TextureImporter ti && ti.textureType == TextureImporterType.NormalMap;
                Debug.Log($"[PlayerAnimationSetup] Material '{mat.name}': shader={mat.shader.name}, " +
                          $"_BaseMap={(baseMap != null ? baseMap.name : "NINGUNA")}, " +
                          $"_BumpMap={(bump != null ? bump.name : "NINGUNA")} ({bumpPath}, formato {(bump is Texture2D t2 ? t2.format.ToString() : "-")}, " +
                          $"importado como NormalMap: {bumpIsNormal}), _NORMALMAP={mat.IsKeywordEnabled("_NORMALMAP")}, " +
                          $"_EMISSION={mat.IsKeywordEnabled("_EMISSION")}, _BaseColor={(mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "-")}");
            }
        }

        // Clips whose mid pose is standing; the others (rolls, falls, vault, slide, hanging, landing) are not.
        private static readonly HashSet<string> UprightClips = new HashSet<string>
        {
            "Idle", "Walk", "Jog Forward", "Run", "RunBackward", "RunBackwardLeft", "RunBackwardRight", "RunLeft", "RunRight",
            "StrafeLeft", "StrafeRight", "WalkBackward", "Jump_Up",
            CombatTimings.JabClip, CombatTimings.CrossClip, CombatTimings.KickClip,
            HitDirection.StepBackClip, HitDirection.StepBackHeavyClip, HitDirection.StepForwardClip,
            HitDirection.StepForwardHeavyClip, HitDirection.StepLeftClip, HitDirection.StepRightClip,
            PlayerAnimatorIds.BlockEnterName, "BlockingLoop", PlayerAnimatorIds.BlockExitName,
        };

        /// <summary>
        /// Samples every clip used by the controller on a temporary instance (AnimationMode, which
        /// evaluates Humanoid retargeting in edit mode) and checks the pose is sane: no NaN, the pose
        /// actually differs from the bind pose (the clip drives the rig), and standing clips keep the
        /// head well above the feet. Catches broken Avatars or clips that do not map onto Ch45.
        /// </summary>
        private static bool ValidatePoses(GameObject prefab, AnimatorController controller)
        {
            bool ok = true;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            AnimationMode.StartAnimationMode();
            try
            {
                GameObject model = instance.transform.Find(ModelChildName).gameObject;
                Animator animator = model.GetComponent<Animator>();
                Transform head  = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Vector3 bindHand = handR.position;

                var seen = new HashSet<AnimationClip>();
                foreach (ChildAnimatorState s in controller.layers[0].stateMachine.states)
                {
                    foreach (AnimationClip clip in ClipsOf(s.state.motion))
                    {
                        if (!seen.Add(clip)) continue;

                        // Sample 5 moments; AnimationMode evaluates Humanoid retargeting in edit mode
                        // (Animator.Update does not).
                        float minHead = float.MaxValue, maxHead = float.MinValue, maxHand = 0f;
                        bool finite = true;
                        for (int i = 1; i <= 5; i++)
                        {
                            AnimationMode.BeginSampling();
                            AnimationMode.SampleAnimationClip(model, clip, clip.length * (i / 6f));
                            AnimationMode.EndSampling();

                            float feetY = Mathf.Min(footL.position.y, footR.position.y);
                            float headAboveFeet = head.position.y - feetY;
                            finite &= !float.IsNaN(headAboveFeet);
                            minHead = Mathf.Min(minHead, headAboveFeet);
                            maxHead = Mathf.Max(maxHead, headAboveFeet);
                            maxHand = Mathf.Max(maxHand, Vector3.Distance(handR.position, bindHand));
                        }

                        bool driven = maxHand > 0.05f; // the clip really moves the Ch45 rig
                        bool poseOk = finite && driven && (!UprightClips.Contains(clip.name) || minHead > 1.1f); // 1.1: sprint leans forward
                        ok &= Check(poseOk, $"Pose del clip '{clip.name}' ({s.state.name}): cabeza entre {minHead:F2} y {maxHead:F2} m sobre los pies, mano desplazada hasta {maxHand:F2} m");
                    }
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(instance);
            }
            return ok;
        }

        /// <summary>
        /// Height of the lowest vertex of the feet relative to the model's root, in the first frame of the
        /// Idle clip (negative = below the root). The soles, not the bones, touch the ground; and only the
        /// soles (the vertices the foot and toe bones move most): a cloak's hem must not lift the body (P43).
        /// </summary>
        private static float MeasureIdleSole(GameObject prefab)
        {
            AnimationClip idle = LoadClip(LowPolyMove + "Idle.fbx", "Idle");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var mesh = new Mesh();
            AnimationMode.StartAnimationMode();
            try
            {
                GameObject model = instance.transform.Find(ModelChildName).gameObject;
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(model, idle, 0f);
                AnimationMode.EndSampling();

                Animator animator = model.GetComponent<Animator>();
                var feet = new HashSet<Transform>(new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }
                                                      .Select(animator.GetBoneTransform).Where(t => t != null));
                float min = float.MaxValue;
                foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.BakeMesh(mesh, true);
                    Vector3[] vertices = mesh.vertices;
                    BoneWeight[] weights = smr.sharedMesh.boneWeights;
                    Transform[] bones = smr.bones;
                    // boneIndex0 is the vertex's heaviest bone
                    for (int i = 0; i < vertices.Length; i++)
                        if (feet.Count == 0 || i >= weights.Length || feet.Contains(bones[weights[i].boneIndex0]))
                            min = Mathf.Min(min, smr.transform.TransformPoint(vertices[i]).y);
                    // No vertex led by the feet (a mesh weighted otherwise): the lowest of all, as before P43
                    if (min == float.MaxValue)
                        foreach (Vector3 v in vertices) min = Mathf.Min(min, smr.transform.TransformPoint(v).y);
                }
                return min - model.transform.position.y;
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(instance);
            }
        }

        private static IEnumerable<AnimationClip> ClipsOf(Motion motion)
        {
            if (motion is AnimationClip clip)
            {
                yield return clip;
            }
            else if (motion is BlendTree tree)
            {
                foreach (ChildMotion child in tree.children)
                {
                    foreach (AnimationClip c in ClipsOf(child.motion))
                        yield return c;
                }
            }
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────────

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, float speed, Vector2 position)
        {
            AnimatorState state = sm.AddState(name, new Vector3(position.x, position.y, 0f));
            state.motion = motion;
            state.speed = speed;
            return state;
        }

        private static void AddExitTimeTransition(AnimatorState from, AnimatorState to, float exitTime = 0.85f, float duration = 0.15f)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = duration;
            t.hasFixedDuration = true;
        }

        private static void PlaceState(AnimatorStateMachine sm, AnimatorState state, Vector2 position)
        {
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].state == state) states[i].position = new Vector3(position.x, position.y, 0f);
            }
            sm.states = states;
        }

        /// <summary>Playback speed that makes the clip last 'seconds'.</summary>
        private static float Fit(AnimationClip clip, float seconds) => clip != null && seconds > 0f ? clip.length / seconds : 1f;

        private static bool HasAllMotions(Motion motion)
        {
            if (motion == null) return false;
            if (motion is BlendTree tree)
            {
                foreach (ChildMotion child in tree.children)
                {
                    if (!HasAllMotions(child.motion)) return false;
                }
            }
            return true;
        }

        private static int CountMissingScripts(GameObject go)
        {
            int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            foreach (Transform child in go.transform)
                count += CountMissingScripts(child.gameObject);
            return count;
        }

        private static Avatar LoadAvatar(string path)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is Avatar avatar) return avatar;
            }
            return null;
        }

        private static AnimationClip LoadClip(string path, string clipName)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is AnimationClip clip && clip.name == clipName && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            Debug.LogError($"[PlayerAnimationSetup] No se encontró el clip '{clipName}' en {path}.");
            return null;
        }

        internal static bool Check(bool condition, string label)
        {
            if (condition) Debug.Log($"[PlayerAnimationSetup] OK    {label}");
            else Debug.LogError($"[PlayerAnimationSetup] FALLA {label}");
            return condition;
        }

        /// <summary>A hit reaction's step (P47): its sub-clip in its ACCAD take (CmuTakes).</summary>
        internal static AnimationClip LoadReactionStep(string clip)
        {
            foreach (CmuTake take in CmuTakes)
                foreach (CmuClip c in take.Clips)
                    if (c.Clip == clip) return LoadClip(take.Path, clip);
            Debug.LogError("[PlayerAnimationSetup] No hay toma con el clip " + clip + ".");
            return null;
        }

        /// <summary>Every clip the controller uses, loaded from the assets already in the project.</summary>
        private sealed class ClipSet
        {
            public AnimationClip Idle, Walk, Jog, Run, WalkBackward, RunBackward, RunBackLeft, RunBackRight, RunDiagA, RunDiagB, StrafeLeft, StrafeRight;
            public AnimationClip CrouchIdle, CrouchFwd, Roll, Mantle, LedgeDrop;
            public AnimationClip JumpUp, FallLoop, Land, LandRun;
            public AnimationClip SlideEnter, SlideLoop, SlideExit, LedgeEnter, LedgeHang, LedgeClimb, ShimmyRight, ShimmyLeft;
            /// <summary>The vault clips of the VaultCatalog (sub-clips of the Kinematica takes), one state each.</summary>
            public readonly List<AnimationClip> Vaults = new List<AnimationClip>();

            /// <summary>Clips of the directional locomotion blend (placed at their measured velocity).</summary>
            public AnimationClip[] Locomotion => new[] { Idle, Walk, Jog, Run, WalkBackward, RunBackward, RunBackLeft, RunBackRight, RunDiagA, RunDiagB, StrafeLeft, StrafeRight };
            public AnimationClip SlideSideIn, SlideSideOut, SlideLungeIn, SlideLungeOut;
            public AnimationClip BlockArmedIn, BlockArmedHold, BlockArmedOut, StanceUnarmed, StanceKatana, StanceKanabo;
            public AnimationClip OiZukiR, OiZukiL, Mawashi, Kick, Yoko, Hook, SpinKick, Death, GetUp, Blocking, GuardEnter, GuardExit;
            /// <summary>The hit reactions' steps, in the order of HitDirection.States (P47).</summary>
            public AnimationClip[] Reactions;

            public bool Load()
            {
                Idle         = LoadClip(LowPolyMove + "Idle.fbx", "Idle");
                Walk         = LoadClip(DpsFolder + "Walk.fbx", "Walk");
                Jog          = LoadClip(DpsFolder + "Jog Forward.fbx", "Jog Forward");
                Run          = LoadClip(DpsFolder + "Run.fbx", "Run");
                WalkBackward = AssetDatabase.LoadAssetAtPath<AnimationClip>(WalkBackwardPath);
                RunBackward  = LoadClip(LowPolyMove + "RunBackward.fbx", "RunBackward");
                RunBackLeft  = LoadClip(LowPolyMove + "RunBackwardLeft.fbx", "RunBackwardLeft");
                RunBackRight = LoadClip(LowPolyMove + "RunBackwardRight.fbx", "RunBackwardRight");
                RunDiagA     = LoadClip(LowPolyMove + "RunLeft.fbx", "RunLeft");   // measured: a forward diagonal
                RunDiagB     = LoadClip(LowPolyMove + "RunRight.fbx", "RunRight"); // measured: the other forward diagonal
                StrafeLeft   = LoadClip(LowPolyMove + "StrafeLeft.fbx", "StrafeLeft");
                StrafeRight  = LoadClip(LowPolyMove + "StrafeRight.fbx", "StrafeRight");
                CrouchIdle   = LoadClip(Ual1, "Crouch_Idle");
                CrouchFwd    = LoadClip(Ual1, "Crouch_Fwd");
                Roll         = LoadClip(Ual1, "Roll");
                Mantle       = LoadClip(Ual2, PlayerAnimatorIds.MantleClip);
                LedgeDrop    = AssetDatabase.LoadAssetAtPath<AnimationClip>(DropToHangPath);
                JumpUp       = LoadClip(LowPolyMove + "Jumps.fbx", "Jump_Up");
                FallLoop     = LoadClip(DpsFolder + "Fall Idle.fbx", "Fall A Loop");
                Land         = LoadClip(DpsFolder + "Falling To Landing.fbx", "Falling To Landing");
                LandRun      = LoadClip(DpsFolder + "Land To Run Forward.fbx", "Fall A Land To Run Forward");
                SlideEnter   = LoadClip(Ual2, "Slide_Start");
                SlideLoop    = LoadClip(Ual2, "Slide_Loop");
                SlideExit    = LoadClip(Ual2, "Slide_Exit");
                LedgeEnter   = LoadClip(DpsFolder + "Idle To Braced Hang.fbx", "Idle To Braced Hang");
                LedgeHang    = LoadClip(DpsFolder + "Braced Hanging Idle.fbx", "Hanging Idle");
                LedgeClimb   = LoadClip(DpsFolder + "Braced Hang Climb.fbx", "Braced Hang To Crouch");
                ShimmyRight  = LoadClip(DpsFolder + "Braced Hang Right Shimmy.fbx", "Braced Hang Right Shimmy");
                ShimmyLeft   = LoadClip(DpsFolder + "Braced Hang Right Shimmy.fbx", "Braced Hang Left Shimmy");
                SlideSideIn  = LoadClip(CmuFolder + "CMU_83_01_Sidestep.fbx", CombatTimings.SlideSideInClip);
                SlideSideOut = LoadClip(CmuFolder + "CMU_83_01_Sidestep.fbx", CombatTimings.SlideSideOutClip);
                SlideLungeIn = LoadClip(CmuFolder + "CMU_144_17_Lunge.fbx", CombatTimings.SlideLungeInClip);
                SlideLungeOut = LoadClip(CmuFolder + "CMU_144_17_Lunge.fbx", CombatTimings.SlideLungeOutClip);
                BlockArmedIn = LoadClip(Ual2, BlockArmedInClip);
                BlockArmedHold = LoadClip(Ual2, BlockArmedHoldClip);
                BlockArmedOut = LoadClip(Ual2, BlockArmedOutClip);
                StanceUnarmed = LoadClip(LowPolyCombat + "IdleCombat.fbx", "IdleCombat");
                StanceKatana = LoadClip(CmuFolder + "CMU_02_07_Swordplay.fbx", CombatTimings.KatanaGuardClip);
                StanceKanabo = LoadClip(CmuFolder + "CMU_124_07_BaseballSwing.fbx", CombatTimings.KanaboGuardClip);
                OiZukiR      = LoadClip(CmuOiZukiPath, CombatTimings.OiZukiRClip);
                OiZukiL      = LoadClip(CmuOiZukiPath, CombatTimings.OiZukiLClip);
                Mawashi      = LoadClip(CmuMawashiPath, CombatTimings.MawashiClip);
                Kick         = LoadClip(CmuKickPath, CombatTimings.KickClip);
                Yoko         = LoadClip(CmuYokoPath, CombatTimings.YokoClip);
                Hook         = LoadClip(AccadFolder + "ACCAD_E6_HookRight.fbx", CombatTimings.HookClip);
                SpinKick     = LoadClip(AccadFolder + "ACCAD_G20_ReverseSpinCrescentRight.fbx", CombatTimings.SpinKickClip);
                Reactions    = HitDirection.States.Select(s => LoadReactionStep(s.Clip)).ToArray();
                if (Reactions.Any(r => r == null)) return false;
                Death        = LoadClip(Ual1, PlayerAnimatorIds.DeathClip);
                GetUp        = LoadClip(Ual2, PlayerAnimatorIds.GetUpClip);
                Blocking     = LoadClip(LowPolyCombat + "BlockingLoop.fbx", "BlockingLoop");
                GuardEnter   = LoadClip(GuardEnterPath, PlayerAnimatorIds.BlockEnterName);
                GuardExit    = LoadClip(GuardExitPath, PlayerAnimatorIds.BlockExitName);

                foreach (AnimationClip clip in new[] { Idle, Walk, Jog, Run, WalkBackward, RunBackward, RunBackLeft, RunBackRight, RunDiagA, RunDiagB,
                                                       StrafeLeft, StrafeRight, CrouchIdle, CrouchFwd, Roll, Mantle, LedgeDrop, JumpUp, FallLoop, Land,
                                                       LandRun, SlideEnter, SlideLoop, SlideExit, LedgeEnter, LedgeHang, LedgeClimb, ShimmyRight, ShimmyLeft,
                                                       SlideSideIn, SlideSideOut, SlideLungeIn, SlideLungeOut, BlockArmedIn, BlockArmedHold, BlockArmedOut,
                                                       StanceUnarmed, StanceKatana, StanceKanabo, OiZukiR, OiZukiL, Mawashi,
                                                       Kick, Yoko, Hook, SpinKick, Death, GetUp, Blocking, GuardEnter, GuardExit })
                {
                    if (clip == null) return false;
                }

                var catalog = AssetDatabase.LoadAssetAtPath<VaultCatalog>(VaultCatalogBuilder.CatalogPath);
                if (catalog == null || catalog.Variants == null)
                {
                    Debug.LogError($"[PlayerAnimationSetup] No existe {VaultCatalogBuilder.CatalogPath}: corre 'Construir Catálogo de Vaults'.");
                    return false;
                }
                var byName = new Dictionary<string, AnimationClip>();
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { KinematicaFolder.TrimEnd('/') }))
                    foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                        if (asset is AnimationClip clip && clip.name.StartsWith("Vault_")) byName[clip.name] = clip;
                foreach (VaultVariant v in catalog.Variants)
                {
                    if (!byName.TryGetValue(v.State, out AnimationClip clip))
                    {
                        Debug.LogError($"[PlayerAnimationSetup] Falta el clip del vault '{v.State}' en {KinematicaFolder}.");
                        return false;
                    }
                    Vaults.Add(clip);
                }
                return true;
            }
        }
    }
}
