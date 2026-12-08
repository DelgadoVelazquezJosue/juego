using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The weapons the player picks up with E (GDD §5.10, §18; decision P42), idempotent:
    ///  1. The weapons' states and the pickup's in PlayerAnimator.controller (PlayerAnimationSetup adds them
    ///     too when it rebuilds the controller): each move of each weapon at its rate.
    ///  2. Measures every move on Ch45 with the weapon in its right hand, held as WeaponHolder holds it in
    ///     play (HandGrip): the strike window is where the blade's tip moves at a third of its peak speed or
    ///     more around the peak (relative to the hips, so the body's travel does not count); the impact is
    ///     where a point at three quarters of the blade is farthest in front of the body, at a body's height,
    ///     and the reach that distance; the step is the clip's own travel up to the impact.
    ///  3. Writes the WeaponData assets (Assets/Data/Weapons) with the GDD's damage (§18) and the measured
    ///     moves, and the pickups (Assets/Prefabs/Weapons/Recoger_*.prefab: the weapon lying on its flat, with
    ///     WeaponPickup).
    ///  4. Measures the pickup clips (where the right hand is lowest and how far in front) and checks the
    ///     CombatTimings.PickUp… values the state uses.
    ///  5. Contact sheets of every move with its window and of the pickup (Logs/WeaponClips).
    ///  6. The bokken of chapter 1 (decision P51): the katana in light wood (Bokken.prefab, a variant of Katana.prefab
    ///     with Bokken.mat on every piece) with the katana's measured moves and low damage. It is given by the story,
    ///     never lies on the ground: no pickup (WeaponPickup.Spawn would lay its held model down).
    ///  7. The yari of the GDD (decision P52): a model built here from primitives (no free one with a usable licence
    ///     was found): a 2 m shaft of dark wood, a collar and a 0.3 m willow-leaf blade (Yari.prefab, Yari_Asta.mat,
    ///     Yari_Hoja.mat), with the katana's moves measured with the yari in the hand, so its reach comes from its
    ///     length; 18/30 of damage (§18) and its pickup (Recoger_Yari.prefab). No enemy carries it.
    /// Menu: Tools → Warrior Woke → Configurar Armas del Jugador. Batch: -executeMethod
    /// WarriorWoke.EditorTools.WeaponSetup.SetupBatch. Run after CharacterModelSetup (the weapon prefabs) and
    /// before EnemySetup (the enemies drop these weapons).
    /// </summary>
    internal static class WeaponSetup
    {
        public const string DataFolder   = "Assets/Data/Weapons";
        public const string KatanaData   = DataFolder + "/Katana.asset";
        public const string KanaboData   = DataFolder + "/Kanabo.asset";
        public const string KatanaPickup = CharacterModelSetup.WeaponsFolder + "/Recoger_Katana.prefab";
        public const string KanaboPickup = CharacterModelSetup.WeaponsFolder + "/Recoger_Kanabo.prefab";
        public const string YariData     = DataFolder + "/Yari.asset";
        public const string YariPrefab   = CharacterModelSetup.WeaponsFolder + "/Yari.prefab";
        public const string YariPickup   = CharacterModelSetup.WeaponsFolder + "/Recoger_Yari.prefab";
        private const string YariShaftMaterial = "Assets/Art/Weapons/Yari_Asta.mat";
        private const string YariBladeMaterial = "Assets/Art/Weapons/Yari_Hoja.mat";
        /// <summary>The yari's shape (m): the shaft's length and thickness, where the fist holds it (from the butt), the blade's length and width.</summary>
        private const float YariShaft = 2.0f, YariShaftWidth = 0.035f, YariGrip = 0.6f, YariBlade = 0.3f, YariBladeWidth = 0.045f;
        /// <summary>Where the yari starts to strike, in front of the fist (m): the shaft in front of the hand hits too, so a close rival is not inside the sweep.</summary>
        private const float YariStrikeFrom = 0.25f;
        public const string BokkenData   = DataFolder + "/Bokken.asset";
        public const string BokkenPrefab = CharacterModelSetup.WeaponsFolder + "/Bokken.prefab";
        private const string BokkenMaterial = "Assets/Art/Weapons/Bokken.mat";
        /// <summary>The bokken's damage (P51): a practice sword on the dummy of chapter 1.</summary>
        public const int BokkenLight = 5, BokkenHeavy = 10;
        private const string ReviewFolder = "Logs/WeaponClips";
        private const string Tag = "[WeaponSetup]";

        private const string ModelPath      = "Assets/Characters/Player/character.fbx";
        private const string ControllerPath = "Assets/Characters/Player/PlayerAnimator.controller";
        private const string Ual1           = "Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx";
        private const string Ual2           = "Assets/ThirdParty/Quaternius/Animations/UAL2_Standard.fbx";
        private const string LowPolyCombat  = "Assets/LowPoly/Animations/Combat/";
        private const string Cmu            = "Assets/ThirdParty/CMU/Animations/";
        private const string CmuSword       = Cmu + "CMU_02_07_Swordplay.fbx";

        /// <summary>The clips that could pick a weapon up from the ground (Quaternius), measured side by side.</summary>
        private static readonly (string File, string Clip)[] PickUpCandidates =
        {
            (Ual1, "PickUp_Table"), (Ual2, "Farm_Harvest"), (Ual1, "Fixing_Kneeling"), ("Assets/LowPoly/Animations/Gathering/Gathering.fbx", "Gathering"),
        };

        /// <summary>The take of the chosen pickup clip (CombatTimings.PickUpClip).</summary>
        internal static string PickUpFile => PickUpCandidates.FirstOrDefault(c => c.Clip == CombatTimings.PickUpClip).File ?? Ual1;

        // ─── Weapons ────────────────────────────────────────────────────────────────

        /// <summary>
        /// One move of a weapon: the player's Animator state that plays it, its clip and its rate, and whether the
        /// clip is mocap played with the Humanoid Foot IK (CMU, P44).
        /// </summary>
        private readonly struct Move
        {
            public readonly string Name, State, File, Clip;
            public readonly float Rate;
            public readonly bool FootIK;
            /// <summary>The weapon's weight (P50): <see cref="Pace"/> for the wind-up, strike and recovery, the committed step and the longest free step.</summary>
            public readonly Pace Weight;
            /// <summary>Two-handed (the CMU cuts and blows): the weapon follows the line of both hands (HandGrip.AimTwoHanded).</summary>
            public bool TwoHanded => FootIK;
            public Move(string name, string state, string file, string clip, float rate, Pace weight = default)
            {
                Name = name; State = state; File = file; Clip = clip; Rate = rate; FootIK = file.StartsWith(Cmu);
                Weight = weight.WindUp > 0f ? weight : Pace.Even;
            }
        }

        /// <summary>
        /// How a weapon carries its weight through a blow (P50): the pace of each phase on top of the rate, the least
        /// the body steps into it by the impact (m) and the longest the clip's own step carries it with no target (m).
        /// </summary>
        private readonly struct Pace
        {
            public readonly float WindUp, Strike, Recovery, Commit, MaxFreeStep;
            public Pace(float windUp, float strike, float recovery, float commit = 0f, float maxFreeStep = 0f)
            {
                WindUp = windUp; Strike = strike; Recovery = recovery; Commit = commit; MaxFreeStep = maxFreeStep;
            }
            public static readonly Pace Even = new Pace(1f, 1f, 1f);
        }

        // The katana: a quick, light blade — a crisp strike, the wind-up and the recovery near the clip's own pace
        private static readonly Pace KatanaCut = new Pace(1.1f, 1.25f, 1f);
        // Its lunging thrust: a slower crouch that loads it, then the burst (its 3 m step is cut to 1.5 m with no target)
        private static readonly Pace KatanaThrust = new Pace(0.85f, 1.3f, 1f, 0f, 1.5f);
        // The kanabo: a long, slow load, a fast swing, a recovery dragged by the club's inertia; the body steps into it
        // (2026-11-30, Axel: "el kanabo pega muy lento", +30 %) every phase 1.3 times its old pace: still the heaviest blow
        private static readonly Pace KanaboBlow = new Pace(0.91f, 1.75f, 1.04f, 0.35f);
        private static readonly Pace KanaboSlam = new Pace(0.78f, 1.82f, 0.98f, 0.45f);

        // P50 (2026-11-03): the hand-keyed series of Quaternius, each cut starting where the last one ends and carrying
        // the whole body (deep lunges, the hips turning through, the root stepping in): a rising cut from the hip, a
        // descending diagonal into a lunge, a spinning cut. The CMU cuts stopped the blade on the target like kendo and
        // read as the same thrust from the camera, the body still. The yari (P52) swings the same moves.
        private static readonly Move[] KatanaLights =
        {
            new Move("Corte ascendente", "Katana_1", Ual2, CombatTimings.KatanaRisingClip, 1.25f, KatanaCut),
            new Move("Corte diagonal descendente", "Katana_2", Ual2, CombatTimings.KatanaDiagonalClip, 1.2f, KatanaCut),
            new Move("Corte con giro", "Katana_3", Ual2, CombatTimings.KatanaSpinClip, 1.3f, KatanaCut),
        };
        private static readonly Move KatanaHeavy = new Move("Estocada", "Katana_Fuerte", Ual2, CombatTimings.KatanaLungeClip, 1.1f, KatanaThrust);

        private sealed class Spec
        {
            public string Name, Asset, Held, Pickup;
            /// <summary>Swings another weapon's moves (their states and clips), measured with this one in the hand (the yari, P52).</summary>
            public bool BorrowsMoves;
            public WeaponKind Kind;
            public int Light, Heavy;
            public float Knockback, Radius;
            public Move[] Lights;
            public Move HeavyMove;
            public IEnumerable<Move> Moves => Lights.Append(HeavyMove);
        }

        private static readonly Spec[] Specs =
        {
            // GDD §18: katana 20 / 35. P44: its own two-handed cuts (CMU swordplay, one continuous practice, so each cut
            // starts where the last one ended): the diagonal from the upper right (kesa), the diagonal back from the
            // upper left (gyaku-kesa), the horizontal cut, and the overhead vertical cut as the heavy blow. (Until P44
            // it borrowed the light warrior's one-handed cuts of Quaternius, and its heavy blow the kanabo's.)
            new Spec
            {
                Name = "Katana", Asset = KatanaData, Held = CharacterModelSetup.KatanaPrefab, Pickup = KatanaPickup, Kind = WeaponKind.Katana,
                Light = 20, Heavy = 35, Knockback = 5f, Radius = 0.06f,
                Lights = KatanaLights, HeavyMove = KatanaHeavy,
            },
            // GDD §18: kanabo 30 / 50, slower. P44: the whole body behind each blow — an overhead two-handed chop (CMU),
            // a full horizontal swing turning the hips through (CMU, a baseball swing), and the two-handed overhead slam
            // as the heavy blow. (Until P44 its second blow was the katana's heavy cut.)
            new Spec
            {
                Name = "Kanabo", Asset = KanaboData, Held = CharacterModelSetup.KanaboPrefab, Pickup = KanaboPickup, Kind = WeaponKind.Kanabo,
                Light = 30, Heavy = 50, Knockback = 8f, Radius = 0.1f,
                Lights = new[]
                {
                    new Move("Golpe descendente", "Kanabo_1", Cmu + "CMU_79_01_ChopWood.fbx", CombatTimings.KanaboChopClip, 1.4f, KanaboBlow),
                    new Move("Barrido", "Kanabo_2", Cmu + "CMU_124_07_BaseballSwing.fbx", CombatTimings.KanaboSwingClip, 1.3f, KanaboBlow),
                },
                HeavyMove = new Move("Golpe alto", "Kanabo_Fuerte", LowPolyCombat + "MeleeAttack_TwoHanded.fbx", "MeleeAttack_TwoHanded", 1.15f, KanaboSlam),
            },
            // GDD §18: yari 18 / 30, longer reach (P52): the katana's moves, measured with the yari in the hand
            new Spec
            {
                Name = "Yari", Asset = YariData, Held = YariPrefab, Pickup = YariPickup, Kind = WeaponKind.Yari, BorrowsMoves = true,
                Light = 18, Heavy = 30, Knockback = 6f, Radius = 0.06f,
                Lights = KatanaLights, HeavyMove = KatanaHeavy,
            },
        };

        /// <summary>
        /// Shortest reach (m) a weapon's blow may have: past the fists' 0.5–0.6 m. (0.9 until P44: the CMU two-handed
        /// cuts end with the hands close to the body, a real swordsman's cut, and reach 0.8–1.0 m.)
        /// </summary>
        private const float MinReach = 0.8f;

        // ─── Entry points ───────────────────────────────────────────────────────────

        [MenuItem("Tools/Warrior Woke/Configurar Armas del Jugador")]
        private static void SetupMenu() => Setup();

        public static void SetupBatch()
        {
            bool ok = false;
            try { ok = Setup(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Setup()
        {
            PlayerAnimationSetup.ConfigureQuaternius();
            EnsureFolder(DataFolder);
            Directory.CreateDirectory(ReviewFolder);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"{Tag} Falta {ControllerPath}: corre 'Configurar Animaciones del Jugador'.");
                return false;
            }
            AddStates(controller.layers[0].stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null) { Debug.LogError($"{Tag} Falta {ModelPath}."); return false; }

            bool ok = BuildYari();
            var ci = CultureInfo.InvariantCulture;
            var csv = new StringBuilder("arma,movimiento,estado,duracion,ritmo,inicio,golpe_desde,impacto,golpe_hasta,cadena,cancelar,ventana_s,cadencia_s,alcance,avance,altura\n");
            foreach (Spec w in Specs)
            {
                var data = AssetDatabase.LoadAssetAtPath<WeaponData>(w.Asset);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<WeaponData>();
                    AssetDatabase.CreateAsset(data, w.Asset);
                }
                GameObject held = AssetDatabase.LoadAssetAtPath<GameObject>(w.Held);
                if (held == null)
                {
                    Debug.LogError($"{Tag} Falta {w.Held}: corre 'Configurar Modelos de Personajes y Armas'.");
                    ok = false;
                    continue;
                }
                GameObject pickup = BuildPickup(w, held, data);
                var lights = new WeaponAttack[w.Lights.Length];
                WeaponAttack heavy = null;
                foreach (Move m in w.Moves)
                {
                    WeaponAttack attack = MeasureMove(modelAsset, held, m, m.State == w.HeavyMove.State, csv, ci, w.Name, ref ok);
                    if (attack == null) { ok = false; continue; }
                    if (m.State == w.HeavyMove.State) heavy = attack;
                    else lights[System.Array.FindIndex(w.Lights, l => l.State == m.State)] = attack;
                }
                data.Configure(w.Name, w.Kind, w.Light, w.Heavy, w.Knockback, w.Radius, held, pickup, lights, heavy);
                EditorUtility.SetDirty(data);
                Debug.Log($"{Tag} {w.Asset}: {w.Name}, {w.Light}/{w.Heavy} de daño, {lights.Length} golpes ligeros y uno fuerte medidos.");
            }
            File.WriteAllText(Path.Combine(ReviewFolder, "ataques.csv"), csv.ToString());
            ok &= BuildBokken();
            ok &= MeasurePickUp(modelAsset);
            AssetDatabase.SaveAssets();
            ok &= Validate();
            Debug.Log(ok ? $"{Tag} Armas listas: {Specs.Length} WeaponData (con la yari) y el bokken en {DataFolder}, recogibles en {CharacterModelSetup.WeaponsFolder}, hojas en {ReviewFolder}."
                         : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Yari ───────────────────────────────────────────────────────────────────

        /// <summary>
        /// The yari (P52), as CharacterModelSetup lays the other weapons: along +Y with the fist at the origin, the edge
        /// toward +Z; a cylinder of dark wood as the shaft, a short steel collar and a flattened ellipsoid as the
        /// willow-leaf blade; "Base" where it starts to strike and "Punta" at the blade's end. Keeps the GUIDs.
        /// </summary>
        private static bool BuildYari()
        {
            EnsureFolder(Path.GetDirectoryName(YariShaftMaterial).Replace('\\', '/'));
            Material wood = LitMaterial(YariShaftMaterial, new Color(0.24f, 0.15f, 0.09f), 0.3f, 0f);  // dark lacquered wood
            Material steel = LitMaterial(YariBladeMaterial, new Color(0.74f, 0.76f, 0.79f), 0.75f, 0.9f);

            var root = new GameObject("Yari");
            try
            {
                float butt = -YariGrip, head = YariShaft - YariGrip;
                // A primitive cylinder is 2 m tall and 1 m across; a sphere 1 m across
                Piece(root.transform, "Asta", PrimitiveType.Cylinder, wood, new Vector3(0f, (butt + head) * 0.5f, 0f),
                      new Vector3(YariShaftWidth, YariShaft * 0.5f, YariShaftWidth));
                Piece(root.transform, "Collar", PrimitiveType.Cylinder, steel, new Vector3(0f, head - 0.02f, 0f),
                      new Vector3(YariShaftWidth * 1.4f, 0.03f, YariShaftWidth * 1.4f));
                Piece(root.transform, "Hoja", PrimitiveType.Sphere, steel, new Vector3(0f, head + YariBlade * 0.5f, 0f),
                      new Vector3(0.012f, YariBlade, YariBladeWidth)); // thin across, wide toward the edge (+Z)
                Point(root.transform, "Base", YariStrikeFrom);
                Point(root.transform, "Punta", head + YariBlade);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, YariPrefab);
                Debug.Log($"{Tag} {YariPrefab}: asta de {YariShaft:F1} m, hoja de {YariBlade:F1} m, mano a {YariGrip:F1} m del regatón.");
                return saved != null;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Piece(Transform parent, string name, PrimitiveType shape, Material material, Vector3 position, Vector3 scale)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            piece.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Point(Transform parent, string name, float alongBlade)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(0f, alongBlade, 0f);
        }

        private static Material LitMaterial(string path, Color color, float smoothness, float metallic)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ─── Bokken ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// The bokken (P51): Bokken.mat (light wood), Bokken.prefab (Katana.prefab with it on every piece, so it keeps
        /// the katana's Base, Punta and grip) and Bokken.asset with the katana's moves just measured. Keeps the GUIDs.
        /// </summary>
        private static bool BuildBokken()
        {
            var katana = AssetDatabase.LoadAssetAtPath<WeaponData>(KatanaData);
            GameObject katanaHeld = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelSetup.KatanaPrefab);
            if (katana == null || katanaHeld == null)
            {
                Debug.LogError($"{Tag} El bokken necesita {KatanaData} y {CharacterModelSetup.KatanaPrefab}.");
                return false;
            }

            EnsureFolder(Path.GetDirectoryName(BokkenMaterial).Replace('\\', '/'));
            var wood = AssetDatabase.LoadAssetAtPath<Material>(BokkenMaterial);
            if (wood == null)
            {
                wood = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(wood, BokkenMaterial);
            }
            wood.SetColor("_BaseColor", new Color(0.80f, 0.66f, 0.46f)); // light oak
            wood.SetFloat("_Smoothness", 0.25f);
            wood.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(wood);

            GameObject held;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(katanaHeld);
            try
            {
                foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(wood, r.sharedMaterials.Length).ToArray();
                held = PrefabUtility.SaveAsPrefabAsset(instance, BokkenPrefab);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(BokkenData);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(data, BokkenData);
            }
            data.Configure("Bokken", WeaponKind.Katana, BokkenLight, BokkenHeavy, katana.KnockbackForce, katana.SweepRadius,
                           held, null, katana.LightAttacks, katana.HeavyAttack);
            EditorUtility.SetDirty(data);
            Debug.Log($"{Tag} {BokkenData}: Bokken, {BokkenLight}/{BokkenHeavy} de daño, los golpes de la katana.");
            return held != null;
        }

        // ─── Controller ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The weapons' moves and the pickup as states of the player's controller (replaced if they exist): each
        /// at its rate; the attack states follow the clip's progress like the unarmed ones.
        /// </summary>
        internal static void AddStates(AnimatorStateMachine sm)
        {
            int row = 0;
            foreach (Spec w in Specs.Where(s => !s.BorrowsMoves))
                foreach (Move m in w.Moves)
                {
                    AnimationClip clip = LoadClip(m.File, m.Clip);
                    if (clip != null) ReplaceState(sm, m.State, clip, m.Rate, new Vector2(-800f, -120f + 60f * row)).iKOnFeet = m.FootIK;
                    row++;
                }
            AnimationClip pick = LoadClip(PickUpFile, CombatTimings.PickUpClip);
            if (pick != null)
            {
                ReplaceState(sm, PlayerAnimatorIds.PickUpName, pick, CombatTimings.PickUpRate, new Vector2(-550f, 300f));
                foreach (ChildAnimatorState s in sm.states)
                    if (s.state.name == PlayerAnimatorIds.PickUpName) s.state.mirror = CombatTimings.PickUpMirror; // the right hand reaches down
            }
        }

        private static AnimatorState ReplaceState(AnimatorStateMachine sm, string name, Motion motion, float speed, Vector2 position)
        {
            foreach (ChildAnimatorState s in sm.states)
                if (s.state.name == name) sm.RemoveState(s.state);
            AnimatorState state = sm.AddState(name, new Vector3(position.x, position.y, 0f));
            state.motion = motion;
            state.speed = speed;
            return state;
        }

        // ─── Pickups ────────────────────────────────────────────────────────────────

        /// <summary>The weapon lying on its flat, its lowest point at the root (on the ground), with WeaponPickup.</summary>
        private static GameObject BuildPickup(Spec w, GameObject held, WeaponData data)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(w.Pickup));
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(held, root.transform);
                model.transform.localRotation = WeaponPickup.LyingDown;
                Bounds b = WorldBounds(model);
                model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                root.AddComponent<WeaponPickup>().Configure(data);
                return PrefabUtility.SaveAsPrefabAsset(root, w.Pickup);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ─── Measurement ────────────────────────────────────────────────────────────

        private const int Samples = 80;
        /// <summary>Shortest strike window (s of play), and how fast (share of the first peak) a second strike must be (2026-11-29).</summary>
        private const float MinWindow = 0.12f, SecondStrikeShare = 0.6f;

        /// <summary>A fresh Ch45 at the origin with the weapon in its right hand (as WeaponHolder holds it).</summary>
        private static GameObject ArmedModel(GameObject modelAsset, GameObject held, out Animator animator, out Transform bladeBase, out Transform tip)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = model.GetComponent<Animator>();
            bladeBase = tip = null;
            if (held == null) return model;
            var weapon = (GameObject)PrefabUtility.InstantiatePrefab(held);
            HandGrip.Hold(weapon.transform, animator, true);
            bladeBase = weapon.transform.Find("Base");
            tip = weapon.transform.Find("Punta");
            return model;
        }

        private static WeaponAttack MeasureMove(GameObject modelAsset, GameObject held, Move m, bool heavy, StringBuilder csv, CultureInfo ci, string weapon, ref bool ok)
        {
            AnimationClip clip = LoadClip(m.File, m.Clip);
            if (clip == null) return null;
            GameObject model = ArmedModel(modelAsset, held, out Animator animator, out Transform bladeBase, out Transform tip);
            var attack = new WeaponAttack
            {
                name = m.Name, state = m.State, length = clip.length, rate = m.Rate, footIK = m.FootIK, twoHanded = m.TwoHanded,
                windUpPace = m.Weight.WindUp, strikePace = m.Weight.Strike, recoveryPace = m.Weight.Recovery,
                commitStep = m.Weight.Commit, maxFreeStep = m.Weight.MaxFreeStep,
            };
            AnimationMode.StartAnimationMode();
            try { attack.leftLeads = m.TwoHanded && ChooseLead(model, animator, clip, bladeBase) < 0f; }
            finally { AnimationMode.StopAnimationMode(); }
            AnimationMode.StartAnimationMode();
            try
            {
                Transform root = model.transform;
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var rel = new Vector3[Samples + 1];
                var point = new Vector3[Samples + 1];
                var rootPos = new Vector3[Samples + 1];
                var hands = new TwoHands(animator, bladeBase, m.TwoHanded, attack.leftLeads ? -1f : 1f);
                Sample(model, clip, 0f);
                hands.Aim();
                Vector3 root0 = root.position;
                Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
                for (int i = 0; i <= Samples; i++)
                {
                    Sample(model, clip, clip.length * i / Samples);
                    hands.Aim();
                    rel[i] = Quaternion.Inverse(root.rotation) * (tip.position - hips.position);
                    point[i] = Vector3.Lerp(bladeBase.position, tip.position, 0.75f);
                    rootPos[i] = root.position;
                }
                float dt = clip.length / Samples;
                var speed = new float[Samples + 1];
                int peak = 1;
                for (int i = 1; i <= Samples; i++)
                {
                    speed[i] = (rel[i] - rel[i - 1]).magnitude / dt;
                    if (speed[i] > speed[peak]) peak = i;
                }
                // (2026-11-29, Axel: "a veces solo pega una") a third of the peak speed, not 0.35, and never shorter than
                // MinWindow seconds of play: the turning cut struck for 0.08 s and a target a little off its arc was missed
                float threshold = speed[peak] * 0.3f;
                int a = peak, b = peak;
                while (a > 1 && speed[a - 1] >= threshold) a--;
                while (b < Samples && speed[b + 1] >= threshold) b++;
                int minSamples = Mathf.CeilToInt(MinWindow * m.Rate / dt);
                while (b - a + 1 < minSamples && (a > 1 || b < Samples))
                {
                    if (b < Samples) b++;
                    if (b - a + 1 < minSamples && a > 1) a--;
                }
                // A second strike: another peak of at least SecondStrikeShare of the first, apart from it by a dip under
                // the threshold (a turning cut, a combination that cuts twice)
                int a2 = -1, b2 = -1, peak2 = -1;
                for (int i = 1; i <= Samples; i++)
                {
                    if (i >= a - 2 && i <= b + 2) continue;
                    if (speed[i] >= speed[peak] * SecondStrikeShare && (peak2 < 0 || speed[i] > speed[peak2])) peak2 = i;
                }
                if (peak2 > 0)
                {
                    bool dip = false;
                    int lo = Mathf.Min(peak, peak2), hi = Mathf.Max(peak, peak2);
                    for (int i = lo; i <= hi; i++) if (speed[i] < threshold) { dip = true; break; }
                    if (dip)
                    {
                        a2 = peak2; b2 = peak2;
                        float threshold2 = speed[peak2] * 0.3f;
                        while (a2 > 1 && speed[a2 - 1] >= threshold2 && (a2 - 1 > b || a2 - 1 < a)) a2--;
                        while (b2 < Samples && speed[b2 + 1] >= threshold2 && (b2 + 1 < a || b2 + 1 > b)) b2++;
                        while (b2 - a2 + 1 < minSamples && b2 < Samples && b2 + 1 < (peak2 < a ? a : Samples + 1)) b2++;
                    }
                }
                // The impact: the blade's three-quarter point farthest in front of the body, at a body's height
                int impact = peak;
                float reach = float.MinValue;
                for (int i = a - 1; i <= b; i++)
                {
                    float y = point[i].y - root0.y;
                    if (y < 0.4f || y > 1.8f) continue;
                    float f = Vector3.Dot(point[i] - rootPos[i], forward);
                    if (f > reach) { reach = f; impact = i; }
                }
                if (reach == float.MinValue) reach = Vector3.Dot(point[peak] - rootPos[peak], forward);
                // The wind-up's still lead-in is skipped: the clip is entered where the blade starts moving
                int moving = 1;
                while (moving < a && speed[moving] < speed[peak] * 0.15f) moving++;
                attack.hitStart = (a - 1) / (float)Samples;
                attack.hitEnd = b / (float)Samples;
                attack.impact = Mathf.Clamp(impact / (float)Samples, attack.hitStart, attack.hitEnd);
                attack.startAt = Mathf.Clamp((moving - 3) / (float)Samples, 0f, Mathf.Max(0f, attack.hitStart - 0.08f));
                attack.hitStart2 = attack.hitEnd2 = 0f;
                if (a2 > 0 && b2 > a2)
                {
                    float s2 = (a2 - 1) / (float)Samples, e2 = b2 / (float)Samples;
                    // Only a strike after the first one counts as the second (one before it is the wind-up)
                    if (s2 > attack.hitEnd) { attack.hitStart2 = s2; attack.hitEnd2 = e2; }
                }
                float lastHit = Mathf.Max(attack.hitEnd, attack.hitEnd2);
                attack.moveCancel = Mathf.Lerp(lastHit, 1f, heavy ? 0.5f : 0.45f);
                attack.chainOpen = heavy ? attack.moveCancel : lastHit;
                attack.reach = reach;
                int start = Mathf.RoundToInt(attack.startAt * Samples);
                attack.stepToImpact = Mathf.Max(0f, Vector3.Dot(rootPos[impact] - rootPos[start], forward));
                attack.hitStop = heavy ? 0.09f : 0.06f;
                float tipHeight = tip != null ? point[impact].y - root0.y : 0f;

                float window = (attack.hitEnd - attack.hitStart) * clip.length / m.Rate;
                float cadence = (attack.chainOpen - attack.startAt) * clip.length / m.Rate;
                csv.Append(weapon).Append(',').Append(m.Name).Append(',').Append(m.State).Append(',')
                   .Append(clip.length.ToString("F3", ci)).Append(',').Append(m.Rate.ToString("F2", ci)).Append(',')
                   .Append(attack.startAt.ToString("F3", ci)).Append(',').Append(attack.hitStart.ToString("F3", ci)).Append(',')
                   .Append(attack.impact.ToString("F3", ci)).Append(',').Append(attack.hitEnd.ToString("F3", ci)).Append(',')
                   .Append(attack.chainOpen.ToString("F3", ci)).Append(',').Append(attack.moveCancel.ToString("F3", ci)).Append(',')
                   .Append(window.ToString("F3", ci)).Append(',').Append(cadence.ToString("F3", ci)).Append(',')
                   .Append(attack.reach.ToString("F2", ci)).Append(',').Append(attack.stepToImpact.ToString("F2", ci)).Append(',')
                   .Append(tipHeight.ToString("F2", ci)).Append('\n');
                Debug.Log(string.Format(ci, "{0} {1} · {2} ({3}): {4:F2} s a ×{5:F2}, entra en n = {6:F2}, golpea de {7:F2} a {8:F2} ({9:F2} s, impacto {10:F2}), siguiente desde {11:F2} ({12:F2} s), alcance {13:F2} m, avance {14:F2} m",
                    Tag, weapon, m.Name, m.State, clip.length, m.Rate, attack.startAt, attack.hitStart, attack.hitEnd, window, attack.impact,
                    attack.chainOpen, cadence, attack.reach, attack.stepToImpact));
                if (attack.hitEnd2 > attack.hitStart2)
                    Debug.Log(string.Format(ci, "{0} {1} · {2}: segundo golpe de {3:F2} a {4:F2}", Tag, weapon, m.Name, attack.hitStart2, attack.hitEnd2));
                ok &= PlayerAnimationSetup.Check(window >= 0.04f && window <= 0.6f, $"{weapon} {m.Name}: ventana de golpe de {window:F2} s");
                ok &= PlayerAnimationSetup.Check(attack.reach >= MinReach && attack.reach <= 3f, $"{weapon} {m.Name}: alcance de {attack.reach:F2} m");
                ok &= PlayerAnimationSetup.Check(tipHeight >= 0.4f && tipHeight <= 1.9f, $"{weapon} {m.Name}: el arma golpea a {tipHeight:F2} m (a la altura de un cuerpo)");
                // A light blow chains on (GDD §5.6: ~0.25 s apart, slower with the kanabo); a heavy one leaves the player open a while
                float maxCadence = (heavy ? 1.3f : 1.0f) + (attack.hitEnd2 > attack.hitStart2 ? 0.6f : 0f); // a second strike takes its time
                ok &= PlayerAnimationSetup.Check(cadence <= maxCadence, $"{weapon} {m.Name}: {(heavy ? "se recupera" : "el siguiente golpe puede salir")} a los {cadence:F2} s");
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(model);
            }
            Sheet(modelAsset, held, clip, attack, $"{weapon}_{m.State}");
            return attack;
        }

        /// <summary>
        /// Contact sheet of one move on a fresh armed model: the entry, the wind-up, the strike (start, impact,
        /// end) and the recovery, side and three-quarter views. The red marker is the blade's tip in the window.
        /// </summary>
        private static void Sheet(GameObject modelAsset, GameObject held, AnimationClip clip, WeaponAttack attack, string name)
        {
            const int columns = 8;
            GameObject model = ArmedModel(modelAsset, held, out Animator animator, out Transform bladeBase, out Transform tip);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var hands = new TwoHands(animator, bladeBase, attack.twoHanded, attack.leftLeads ? -1f : 1f);
            var sheets = new PoseSheetRenderer(200, 280, 1.4f);
            AnimationMode.StartAnimationMode();
            var baked = new EnemySetup.BakedBody(model);
            try
            {
                sheets.Begin(columns, 2);
                float[] frames = { attack.startAt, Mathf.Lerp(attack.startAt, attack.hitStart, 0.5f), attack.hitStart, attack.impact, attack.hitEnd,
                                   attack.chainOpen, attack.moveCancel, 1f };
                for (int c = 0; c < columns; c++)
                {
                    float n = frames[c];
                    Sample(model, clip, clip.length * n);
                    hands.Aim();
                    baked.Bake();
                    bool active = n >= attack.hitStart - 0.001f && n <= attack.hitEnd + 0.001f;
                    sheets.SetMarker(active && tip != null ? tip.position : (Vector3?)null);
                    Vector3 focus = new Vector3(hips.position.x, 0.95f, hips.position.z);
                    sheets.Capture(0, c, focus, model.transform.right, 0f);
                    sheets.Capture(1, c, focus, (model.transform.right - model.transform.forward).normalized, 0f);
                }
                sheets.SetMarker(null);
                sheets.Save(Path.Combine(ReviewFolder, name + ".png"));
            }
            finally
            {
                baked.Dispose();
                sheets.Dispose();
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(model);
            }
        }

        /// <summary>
        /// The pickup clips on Ch45: when the right hand is lowest, how low and how far in front of the body.
        /// Writes Logs/WeaponClips/recoger.png (one row per clip: start, halfway down, the grab, halfway up, end)
        /// and checks CombatTimings.PickUp… against the chosen clip.
        /// </summary>
        private static bool MeasurePickUp(GameObject modelAsset)
        {
            bool ok = true;
            var ci = CultureInfo.InvariantCulture;
            var found = new List<(string Clip, AnimationClip Asset, float Grab, bool Left)>();
            foreach ((string file, string name) in PickUpCandidates)
            {
                AnimationClip clip = LoadClip(file, name, quiet: true);
                if (clip == null) continue;
                GameObject model = ArmedModel(modelAsset, null, out Animator animator, out _, out _);
                AnimationMode.StartAnimationMode();
                try
                {
                    Transform root = model.transform;
                    // Both hands: a clip that reaches down with the left one is played mirrored (the state's Mirror)
                    Transform[] hands = { animator.GetBoneTransform(HumanBodyBones.RightHand), animator.GetBoneTransform(HumanBodyBones.LeftHand) };
                    Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    var hipsY = new float[Samples + 1];
                    Sample(model, clip, 0f);
                    Vector3 root0 = root.position;
                    Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, forward);
                    var low = new int[2];
                    float[] lowest = { float.MaxValue, float.MaxValue }, reach = new float[2], side = new float[2];
                    for (int i = 0; i <= Samples; i++)
                    {
                        Sample(model, clip, clip.length * i / Samples);
                        hipsY[i] = hips.position.y - root0.y;
                        for (int h = 0; h < 2; h++)
                        {
                            float y = hands[h].position.y - root0.y;
                            if (y >= lowest[h]) continue;
                            lowest[h] = y;
                            low[h] = i;
                            reach[h] = Vector3.Dot(hands[h].position - root.position, forward);
                            side[h] = Vector3.Dot(hands[h].position - root.position, right) * (h == 1 ? -1f : 1f); // toward its own side
                        }
                    }
                    int k = lowest[1] < lowest[0] ? 1 : 0;
                    found.Add((name, clip, low[k] / (float)Samples, k == 1));
                    // Back up: the first moment after the grab with the hips at 95 % of their standing height
                    int up = low[k];
                    while (up < Samples && hipsY[up] < hipsY[0] * 0.95f) up++;
                    float standUp = up / (float)Samples;
                    Debug.Log(string.Format(ci, "{0} Recoger con '{1}': de pie otra vez en n = {2:F2} ({3:F2} s)", Tag, name, standUp, standUp * clip.length));
                    for (int h = 0; h < 2; h++)
                        Debug.Log(string.Format(ci, "{0} Recoger con '{1}': {2:F2} s, la mano {3} más baja en n = {4:F2} ({5:F2} s) a {6:F2} m del suelo, {7:F2} m delante y {8:F2} m hacia su lado",
                            Tag, name, clip.length, h == 0 ? "derecha" : "izquierda", low[h] / (float)Samples, low[h] / (float)Samples * clip.length, lowest[h], reach[h], side[h]));
                    if (name == CombatTimings.PickUpClip)
                    {
                        // Mirrored, the left hand's motion is the right hand's
                        int m = CombatTimings.PickUpMirror ? 1 : 0;
                        float grab = low[m] / (float)Samples;
                        ok &= PlayerAnimationSetup.Check(k == m, $"Recoger ({name}): baja la mano {(m == 1 ? "izquierda (en espejo, la derecha)" : "derecha")}");
                        ok &= PlayerAnimationSetup.Check(lowest[m] <= 0.35f, $"Recoger ({name}): la mano baja a {lowest[m]:F2} m del suelo");
                        ok &= PlayerAnimationSetup.Check(Mathf.Abs(grab - CombatTimings.PickUpGrab) <= 0.05f, $"Recoger ({name}): CombatTimings.PickUpGrab {CombatTimings.PickUpGrab:F2} ≈ medido {grab:F2}");
                        ok &= PlayerAnimationSetup.Check(Mathf.Abs(reach[m] - CombatTimings.PickUpReach) <= 0.1f, $"Recoger ({name}): CombatTimings.PickUpReach {CombatTimings.PickUpReach:F2} ≈ medido {reach[m]:F2}");
                        ok &= PlayerAnimationSetup.Check(CombatTimings.PickUpMoveCancel >= standUp - 0.08f && CombatTimings.PickUpEnd >= standUp,
                                                         $"Recoger ({name}): se puede mover desde n = {CombatTimings.PickUpMoveCancel:F2} y termina en {CombatTimings.PickUpEnd:F2}, de pie en {standUp:F2}");
                    }
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                    Object.DestroyImmediate(model);
                }
            }
            ok &= PlayerAnimationSetup.Check(found.Any(f => f.Clip == CombatTimings.PickUpClip), $"Existe el clip de recoger '{CombatTimings.PickUpClip}'");

            // The sheet: one row per clip
            if (found.Count == 0) return false;
            const int columns = 5;
            var sheets = new PoseSheetRenderer(200, 280, 1.2f);
            try
            {
                sheets.Begin(columns, found.Count);
                for (int r = 0; r < found.Count; r++)
                {
                    GameObject model = ArmedModel(modelAsset, null, out Animator animator, out _, out _);
                    Transform hand = animator.GetBoneTransform(found[r].Left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    AnimationMode.StartAnimationMode();
                    var baked = new EnemySetup.BakedBody(model);
                    try
                    {
                        float g = found[r].Grab;
                        float[] frames = { 0f, g * 0.5f, g, Mathf.Lerp(g, 1f, 0.5f), 1f };
                        for (int c = 0; c < columns; c++)
                        {
                            Sample(model, found[r].Asset, found[r].Asset.length * frames[c]);
                            baked.Bake();
                            sheets.SetMarker(c == 2 ? hand.position : (Vector3?)null);
                            sheets.Capture(r, c, new Vector3(0f, 0.8f, 0f), model.transform.right, 0f);
                        }
                    }
                    finally
                    {
                        baked.Dispose();
                        AnimationMode.StopAnimationMode();
                        Object.DestroyImmediate(model);
                    }
                }
                sheets.SetMarker(null);
                sheets.Save(Path.Combine(ReviewFolder, "recoger.png"));
                File.WriteAllText(Path.Combine(ReviewFolder, "recoger.txt"), "filas: " + string.Join(", ", found.Select(f => f.Clip)));
            }
            finally
            {
                sheets.Dispose();
            }
            return ok;
        }

        // ─── Validation ─────────────────────────────────────────────────────────────

        public static bool Validate()
        {
            bool ok = true;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var states = controller != null ? new HashSet<string>(controller.layers[0].stateMachine.states.Select(s => s.state.name)) : new HashSet<string>();
            foreach (Spec w in Specs)
            {
                var data = AssetDatabase.LoadAssetAtPath<WeaponData>(w.Asset);
                ok &= PlayerAnimationSetup.Check(data != null, $"Existe {w.Asset}");
                if (data == null) continue;
                ok &= PlayerAnimationSetup.Check(data.HeldPrefab != null && data.HeldPrefab.transform.Find("Base") != null && data.HeldPrefab.transform.Find("Punta") != null,
                                                 $"{w.Name}: modelo en la mano con Base y Punta");
                ok &= PlayerAnimationSetup.Check(data.PickupPrefab != null && data.PickupPrefab.GetComponent<WeaponPickup>() != null && data.PickupPrefab.GetComponent<WeaponPickup>().Weapon == data,
                                                 $"{w.Name}: recogible con WeaponPickup que da {w.Name}");
                ok &= PlayerAnimationSetup.Check(data.LightAttacks.Length == w.Lights.Length && data.LightAttacks.All(a => a != null && a.hitEnd > a.hitStart && states.Contains(a.state)),
                                                 $"{w.Name}: {w.Lights.Length} golpes ligeros medidos, con su estado en el controller");
                ok &= PlayerAnimationSetup.Check(data.HeavyAttack != null && data.HeavyAttack.hitEnd > data.HeavyAttack.hitStart && states.Contains(data.HeavyAttack.state),
                                                 $"{w.Name}: golpe fuerte medido, con su estado en el controller");
                ok &= PlayerAnimationSetup.Check(data.LightAttackDamage == w.Light && data.HeavyAttackDamage == w.Heavy, $"{w.Name}: daño {w.Light}/{w.Heavy} (GDD §18)");
            }
            ok &= PlayerAnimationSetup.Check(states.Contains(PlayerAnimatorIds.PickUpName), $"El controller del jugador tiene el estado {PlayerAnimatorIds.PickUpName}");

            var bokken = AssetDatabase.LoadAssetAtPath<WeaponData>(BokkenData);
            var katanaData = AssetDatabase.LoadAssetAtPath<WeaponData>(KatanaData);
            ok &= PlayerAnimationSetup.Check(bokken != null && katanaData != null && bokken.HeldPrefab != null &&
                                             bokken.HeldPrefab.transform.Find("Base") != null && bokken.HeldPrefab.transform.Find("Punta") != null &&
                                             bokken.LightAttackDamage == BokkenLight && bokken.HeavyAttackDamage == BokkenHeavy &&
                                             bokken.LightAttacks.Length == katanaData.LightAttacks.Length && bokken.HeavyAttack != null &&
                                             bokken.HeavyAttack.state == katanaData.HeavyAttack.state,
                                             $"Bokken: el modelo de madera con Base y Punta, los golpes de la katana y {BokkenLight}/{BokkenHeavy} de daño");

            // P44: every weapon moves its own way: no clip is shared by two weapons, nor with the fists and the kick
            var owner = new Dictionary<string, string>
            {
                [CombatTimings.OiZukiRClip] = "desarmado", [CombatTimings.OiZukiLClip] = "desarmado",
                [CombatTimings.MawashiClip] = "desarmado", [CombatTimings.KickClip] = "desarmado",
                [CombatTimings.YokoClip] = "desarmado",
            };
            foreach (Spec w in Specs.Where(s => !s.BorrowsMoves))
                foreach (Move m in w.Moves)
                {
                    bool shared = owner.TryGetValue(m.Clip, out string other) && other != w.Name;
                    ok &= PlayerAnimationSetup.Check(!shared, $"{w.Name} {m.Name}: su clip '{m.Clip}' es solo suyo{(shared ? $" (también lo usa {other})" : "")}");
                    owner[m.Clip] = w.Name;
                }
            return ok;
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────

        private static void Sample(GameObject model, AnimationClip clip, float time)
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(model, clip, time);
            AnimationMode.EndSampling();
        }

        /// <summary>
        /// The side a two-handed clip holds its weapon on (P44): past the right hand (positive) or past the left one
        /// (negative), whichever takes the blade farther in front of the body at a body's height while the hands move
        /// fastest (the blow, not the slow wind-up) — a blow strikes in front of the one who swings it. Samples <paramref name="model"/> with the weapon whose part
        /// is <paramref name="part"/> (AnimationMode must be on) and leaves the weapon in its one-handed grip.
        /// </summary>
        internal static float ChooseLead(GameObject model, Animator animator, AnimationClip clip, Transform part)
        {
            if (part == null) return 1f;
            Transform weapon = part.parent, tip = weapon.Find("Punta"), bladeBase = weapon.Find("Base");
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightHand), left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (tip == null || bladeBase == null || right == null || left == null) return 1f;
            const int samples = 60;
            // The blow is where the hands move fastest (relative to the body): the wind-up, slow, does not decide
            var fast = new bool[samples + 1];
            var speed = new float[samples + 1];
            Vector3 last = Vector3.zero;
            float peak = 0f;
            for (int i = 0; i <= samples; i++)
            {
                Sample(model, clip, clip.length * i / samples);
                Vector3 mid = model.transform.InverseTransformPoint((right.position + left.position) * 0.5f);
                if (i > 0) peak = Mathf.Max(peak, speed[i] = (mid - last).magnitude);
                last = mid;
            }
            for (int i = 1; i <= samples; i++) fast[i] = speed[i] >= peak * 0.5f;
            float best = float.MinValue, chosen = 1f;
            foreach (float lead in new[] { 1f, -1f })
            {
                var hands = new TwoHands(animator, part, true, lead);
                Sample(model, clip, 0f);
                Vector3 root0 = model.transform.position, forward = Vector3.ProjectOnPlane(model.transform.forward, Vector3.up).normalized;
                float scale = Mathf.Max(0.01f, model.transform.lossyScale.y);
                float reach = float.MinValue;
                for (int i = 0; i <= samples; i++)
                {
                    Sample(model, clip, clip.length * i / samples);
                    hands.Aim();
                    if (!fast[i]) continue;
                    Vector3 p = Vector3.Lerp(bladeBase.position, tip.position, 0.75f);
                    float h = (p.y - root0.y) / scale;
                    if (h < 0.3f || h > 1.9f) continue;
                    reach = Mathf.Max(reach, Vector3.Dot(p - model.transform.position, forward));
                }
                hands.Restore();
                if (reach > best) { best = reach; chosen = lead; }
            }
            return chosen;
        }

        /// <summary>
        /// A weapon held as the game holds it (P44): after every sample of a two-handed move, turned to the line of
        /// both hands (HandGrip.AimTwoHanded, like WeaponHolder and EnemyWeapon in play); a one-handed move keeps the
        /// right hand's grip. Shared by the tools that measure or draw the weapons' moves.
        /// </summary>
        internal sealed class TwoHands
        {
            private readonly Transform _weapon, _right, _left, _chest;
            private readonly Quaternion _grip;
            private readonly bool _on, _keep;
            private float _lead;

            /// <param name="part">A part of the held weapon (its Base or Punta, a child of its root), in its one-handed grip.</param>
            /// <param name="lead">The blow's side (+1 past the right hand, −1 past the left; 0: chosen away from the chest, a guard).</param>
            public TwoHands(Animator animator, Transform part, bool twoHanded, float lead)
            {
                _lead = lead;
                _keep = lead != 0f;
                _weapon = part != null ? part.parent : null;
                _grip = _weapon != null ? _weapon.localRotation : Quaternion.identity;
                _right = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
                _left = animator != null ? animator.GetBoneTransform(HumanBodyBones.LeftHand) : null;
                _chest = animator != null ? HandGrip.ChestOf(animator) : null;
                _on = twoHanded && _weapon != null;
            }

            /// <summary>After a sample: the weapon along both hands (the samples go in time order, as the frames in play).</summary>
            public void Aim()
            {
                if (_on) HandGrip.AimTwoHanded(_weapon, _right, _left, _chest, _grip, 1f, ref _lead, _keep);
            }

            /// <summary>Back to the one-handed grip (a model measured again with another move).</summary>
            public void Restore()
            {
                if (_weapon != null) _weapon.localRotation = _grip;
            }
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Bounds b = default;
            bool first = true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static AnimationClip LoadClip(string path, string clipName, bool quiet = false)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is AnimationClip clip && clip.name == clipName && !clip.name.StartsWith("__preview__"))
                    return clip;
            if (!quiet) Debug.LogError($"{Tag} No se encontró el clip '{clipName}' en {path}.");
            return null;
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
