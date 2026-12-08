using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The characters' and weapons' 3D models from Sketchfab (decisions P42, P43), idempotent:
    ///  1. The samurai (Xiaoyuyao, CC BY) as Humanoid with an explicit bone map (its own names: HIP, spine,
    ///     L_arm…), scaled to a human height, with URP materials and the clans' colour variants (the textures
    ///     come from process_textures.py: the red lacquer rotated per clan, the gold kept): the heavy warrior and
    ///     the two bosses.
    ///  1b. The four static models rigged to Ch45's skeleton by Rigging/rig_to_ch45.py (P43): Samurai Character
    ///     (Marfa4, the player), Night Hunter (s8819296, the heavy archer), Ninja Raw Scan (Colin.Greenall, the
    ///     light warrior) and the Cult Member's body (DivyeSh.PanchAl, the light archer), as Humanoid with their URP
    ///     materials, checked bone by bone against Ch45; the Player's skinned mesh takes the Samurai Character's.
    ///  2. The weapons as prefabs (Assets/Prefabs/Weapons) in a common frame: the origin is where the fist
    ///     holds them, +Y runs along the blade to the tip, +Z is where the edge faces; children "Base" (where
    ///     the striking part starts) and "Punta" (its end) are what the sweeps use. Katana (joanlahots),
    ///     kanabo (Valefor-Kirestal), tantō (apariciosilva3D), and the bow and the quiver taken from the Cult
    ///     Member (DivyeSh.PanchAl: its body has no skeleton, only these props are used). The bow is held at
    ///     its riser (the origin), limbs along +Y, its back toward +Z; the file's string is drawn back in a V
    ///     (the actor was aiming), so it is replaced by a straight one between the limb tips. The quiver keeps
    ///     only its tube and its arrows (the file also had a nocked arrow and arrows lying on the ground).
    ///  3. The probe (what each file contains: bones, meshes, materials, size) and review sheets in
    ///     Logs/ModelProbe.
    /// Menu: Tools → Warrior Woke → Configurar Modelos de Personajes y Armas. Batch:
    /// -executeMethod WarriorWoke.EditorTools.CharacterModelSetup.SetupBatch. EnemySetup builds the enemies on
    /// top of this (run it after).
    /// </summary>
    internal static class CharacterModelSetup
    {
        private const string Tag = "[CharacterModels]";
        public const string Folder = "Assets/ThirdParty/Sketchfab";
        private const string ProbeFolder = "Logs/ModelProbe";
        public const string SamuraiPath = Folder + "/Samurai_Xiaoyuyao/Samurai.fbx";
        private const string SamuraiFolder = Folder + "/Samurai_Xiaoyuyao";
        public const string WeaponsFolder = "Assets/Prefabs/Weapons";
        public const string KatanaPrefab = WeaponsFolder + "/Katana.prefab";
        public const string KanaboPrefab = WeaponsFolder + "/Kanabo.prefab";
        public const string TantoPrefab = WeaponsFolder + "/Tanto.prefab";
        public const string BowPrefab = WeaponsFolder + "/Arco.prefab";
        public const string QuiverPrefab = WeaponsFolder + "/Aljaba.prefab";

        /// <summary>Height (m) of the samurai's head top (its "headtop" bone) standing in its bind pose.</summary>
        public const float SamuraiHeight = 1.78f;

        /// <summary>
        /// Clans with their own colour (folders of process_textures.py); the leader keeps the original red. (The
        /// light warrior's and the archer's went with P43: they wear their own models.)
        /// </summary>
        public static readonly string[] Clans = { "Pesado", "Comandante" };

        /// <summary>The samurai's materials (as named in its FBX) and whether the clans recolour them.</summary>
        private static readonly (string Name, bool Clan)[] SamuraiMaterials =
        {
            ("armo", true), ("Protective_L", true), ("helmet", true), ("mask", true), ("glovesL", true), ("neiyi", false), ("head", false),
        };

        /// <summary>Parts of the samurai file that are not the warrior: its ground plane and its own katana and scabbard (static, left hand).</summary>
        public static readonly string[] SamuraiProps = { "plane", "pCylinder21", "pCylinder21_2" };

        // ─── Models rigged to Ch45's skeleton (P43) ─────────────────────────────────

        /// <summary>The player's model, whose skeleton the rigged models share.</summary>
        public const string Ch45Path = "Assets/Characters/Player/character.fbx";
        public const string SamuraiCharacterPath = Folder + "/SamuraiCharacter/SamuraiCharacter.fbx";
        public const string NightHunterPath = Folder + "/NightHunter/NightHunter.fbx";
        public const string NinjaPath = Folder + "/NinjaRawScan/NinjaRawScan.fbx";
        public const string CultMemberBodyPath = Folder + "/CultMember/CultMemberBody.fbx";

        public enum Surface { Opaque, Transparent, Cutout }

        /// <summary>
        /// A static Sketchfab model rigged to Ch45's skeleton by Rigging/rig_to_ch45.py: Ch45's bones
        /// (mixamorig1:*), rest pose and proportions, so Ch45's animations, measurements and IK fit it as they are.
        /// </summary>
        public sealed class RiggedModel
        {
            public string Name, Path;
            /// <summary>
            /// Its materials: as named in its FBX, as named here (the material and its textures) and how they draw
            /// (the textures' alpha is their opacity).
            /// </summary>
            public (string Source, string Name, Surface Surface)[] Materials;
            /// <summary>Both faces drawn: a scan whose surface is open where the body hid it (the Ninja's arms).</summary>
            public bool DoubleSided;
            public string Folder => System.IO.Path.GetDirectoryName(Path).Replace('\\', '/');
        }

        public static readonly RiggedModel SamuraiCharacter = new RiggedModel
        {
            Name = "Samurai Character", Path = SamuraiCharacterPath,
            Materials = new[]
            {
                ("Capa_mat", "Capa_mat", Surface.Opaque), ("Masc_mat", "Masc_mat", Surface.Opaque), ("Frasco_Mat1", "Frasco_Mat1", Surface.Transparent),
                ("Cuerpo_low_mat", "Cuerpo_low_mat", Surface.Opaque), ("Sombrero_Mat", "Sombrero_Mat", Surface.Opaque), ("Cristalino_Mat", "Cristalino_Mat", Surface.Transparent),
                ("Ojo_Mat", "Ojo_Mat", Surface.Opaque), ("Parte_Arriba_mat", "Parte_Arriba_mat", Surface.Opaque), ("Lompa_low_mat", "Lompa_low_mat", Surface.Opaque),
                ("Medias_mat1", "Medias_mat1", Surface.Opaque), ("Zapas_Mat1", "Zapas_Mat1", Surface.Opaque),
            },
        };

        public static readonly RiggedModel NightHunter = new RiggedModel
        {
            Name = "Night Hunter", Path = NightHunterPath, Materials = new[] { ("tripo_mat_5a77bb42", "NightHunter", Surface.Opaque) },
        };

        public static readonly RiggedModel Ninja = new RiggedModel
        {
            Name = "Ninja Raw Scan", Path = NinjaPath, Materials = new[] { ("Material_0", "Ninja", Surface.Opaque) }, DoubleSided = true,
        };

        public static readonly RiggedModel CultMemberBody = new RiggedModel
        {
            Name = "Cult Member", Path = CultMemberBodyPath,
            Materials = new[]
            {
                ("CM_Base_Body", "CM_Base_Body", Surface.Opaque), ("CM_Base_Mat1", "CM_Base_Mat1", Surface.Opaque), ("CM_Base_Mat2", "CM_Base_Mat2", Surface.Opaque), ("CM_eyes", "CM_eyes", Surface.Cutout),
            },
        };

        public static readonly RiggedModel[] RiggedModels = { SamuraiCharacter, NightHunter, Ninja, CultMemberBody };

        /// <summary>The material of a rigged model's FBX material <paramref name="name"/>.</summary>
        public static Material RiggedMaterial(RiggedModel m, string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{m.Folder}/Materials/{name}.mat");

        public static readonly string[] Models =
        {
            SamuraiPath,
            Folder + "/CultMember/CultMember.fbx",
            Folder + "/Katana/Katana.dae",
            Folder + "/Kanabo/Kanabo.fbx",
            Folder + "/Tanto/Tanto.dae",
            SamuraiCharacterPath,
            NightHunterPath,
            NinjaPath,
            CultMemberBodyPath,
        };

        // ─── Entry points ───────────────────────────────────────────────────────────

        [MenuItem("Tools/Warrior Woke/Configurar Modelos de Personajes y Armas")]
        private static void SetupMenu() => Setup();

        public static void SetupBatch()
        {
            bool ok = false;
            try { ok = Setup(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        [MenuItem("Tools/Warrior Woke/Revisar Modelos de Personajes")]
        private static void ProbeMenu() => Probe();

        public static void ProbeBatch()
        {
            bool ok = false;
            try { ok = Probe(); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Only the models rigged to Ch45 (P43): imports, materials and the comparison with Ch45's skeleton.</summary>
        public static void ConfigureRiggedBatch()
        {
            bool ok = false;
            try
            {
                ConfigureTextures();
                ok = true;
                foreach (RiggedModel m in RiggedModels) ok &= ConfigureRigged(m);
                AssetDatabase.SaveAssets();
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>The Cult Member's body (its props left out) as OBJ, for the rigging script (P43).</summary>
        public static void ExportCultMemberObjBatch()
        {
            bool ok = false;
            try { ok = ExportObj(Folder + "/CultMember/CultMember.fbx", "Logs/Rigging/CultMember.obj", new[] { "Bow_low", "Q_low", "pPlane1" }); }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Writes the static meshes of <paramref name="modelPath"/> (except the objects named in <paramref name="skip"/> and
        /// their children) to an OBJ in Unity's world space, X mirrored for OBJ's right-handed axes, one group per object
        /// and one material per submesh: how a model saved as ASCII FBX, which Blender does not import, reaches the rigging
        /// script (Assets/ThirdParty/Sketchfab/rig_to_ch45.py).
        /// </summary>
        public static bool ExportObj(string modelPath, string objPath, string[] skip)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (asset == null) { Debug.LogError($"{Tag} Falta {modelPath}."); return false; }
            GameObject go = Object.Instantiate(asset);
            try
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var sb = new StringBuilder();
                int offset = 1, objects = 0;
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    bool skipped = false;
                    for (Transform t = mf.transform; t != null && !skipped; t = t.parent) skipped = skip.Contains(t.name);
                    if (skipped || mf.sharedMesh == null) continue;
                    Mesh m = mf.sharedMesh;
                    Material[] mats = mf.GetComponent<Renderer>().sharedMaterials;
                    Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                    Vector3[] verts = m.vertices, normals = m.normals;
                    Vector2[] uvs = m.uv;
                    sb.Append("o ").Append(mf.name).Append('\n');
                    foreach (Vector3 v in verts)
                    {
                        Vector3 w = l2w.MultiplyPoint3x4(v);
                        sb.Append(string.Format(ci, "v {0:F6} {1:F6} {2:F6}\n", -w.x, w.y, w.z));
                    }
                    foreach (Vector3 n in normals)
                    {
                        Vector3 w = l2w.MultiplyVector(n).normalized;
                        sb.Append(string.Format(ci, "vn {0:F5} {1:F5} {2:F5}\n", -w.x, w.y, w.z));
                    }
                    foreach (Vector2 uv in uvs) sb.Append(string.Format(ci, "vt {0:F6} {1:F6}\n", uv.x, uv.y));
                    bool hasUv = uvs.Length == verts.Length;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        sb.Append("usemtl ").Append(mats.Length > 0 && mats[Mathf.Min(s, mats.Length - 1)] != null ? mats[Mathf.Min(s, mats.Length - 1)].name : "default").Append('\n');
                        int[] tris = m.GetTriangles(s);
                        // Mirroring X flips the winding: write each triangle reversed
                        for (int i = 0; i < tris.Length; i += 3)
                        {
                            int a = tris[i] + offset, b = tris[i + 2] + offset, c = tris[i + 1] + offset;
                            sb.Append(hasUv ? $"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}\n" : $"f {a}//{a} {b}//{b} {c}//{c}\n");
                        }
                    }
                    offset += verts.Length;
                    objects++;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(objPath));
                File.WriteAllText(objPath, sb.ToString());
                Debug.Log($"{Tag} {modelPath} → {objPath}: {objects} objetos, {offset - 1} vértices.");
                return objects > 0;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        public static bool Setup()
        {
            Directory.CreateDirectory(ProbeFolder);
            ConfigureTextures();
            bool ok = ConfigureSamurai();
            foreach (RiggedModel m in RiggedModels) ok &= ConfigureRigged(m);
            ok &= ApplyPlayerSkin();
            ok &= ConfigureWeaponImports();
            ok &= BuildWeaponPrefabs();
            AssetDatabase.SaveAssets();
            RenderSamuraiParts();
            ok &= Validate();
            Debug.Log(ok ? $"{Tag} Modelos listos: samurái Humanoid con {Clans.Length + 1} colores de clan, {RiggedModels.Length} modelos sobre el esqueleto de Ch45 (el jugador viste el Samurai Character) y 5 armas en {WeaponsFolder}." : $"{Tag} Hubo errores (ver arriba).");
            return ok;
        }

        // ─── Textures and materials ─────────────────────────────────────────────────

        private static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool normal = path.EndsWith("_Normal.png");
                bool mask = path.EndsWith("_MetalSmooth.png");
                bool changed = false;
                if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
                if (mask && importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Compressed) { importer.textureCompression = TextureImporterCompression.Compressed; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// A URP Lit material from <paramref name="textures"/>/&lt;name&gt;_{Base,Normal,MetalSmooth,Emission}
        /// (the base a JPG, or a PNG whose alpha is the opacity), drawn as <paramref name="surface"/>.
        /// </summary>
        private static Material LitMaterial(string path, string textures, string name, string baseFolder = null,
                                            Surface surface = Surface.Opaque, bool doubleSided = false)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseFolder ?? textures}/{name}_Base.jpg");
            if (baseMap == null) baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseFolder ?? textures}/{name}_Base.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{textures}/{name}_Normal.png");
            var metal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{textures}/{name}_MetalSmooth.png");
            var emission = AssetDatabase.LoadAssetAtPath<Texture2D>($"{textures}/{name}_Emission.jpg");
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", Color.white);
            SetSurface(mat, surface);
            mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            if (emission != null)
            {
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", Color.white);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (mat.GetTexture("_EmissionMap") != null)
            {
                // The emission map is gone: so is the glow
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metal != null)
            {
                mat.SetTexture("_MetallicGlossMap", metal);
                mat.SetFloat("_Smoothness", 0.85f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            EditorUtility.SetDirty(mat);
            if (baseMap == null) Debug.LogError($"{Tag} Falta {textures}/{name}_Base.jpg");
            return mat;
        }

        /// <summary>URP Lit's surface options as its material inspector sets them (properties, keywords, queue, passes).</summary>
        private static void SetSurface(Material mat, Surface surface)
        {
            bool transparent = surface == Surface.Transparent, cutout = surface == Surface.Cutout;
            mat.SetFloat("_Surface", transparent ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.SetFloat("_SrcBlend", (float)(transparent ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One));
            mat.SetFloat("_DstBlend", (float)(transparent ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)(transparent ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            mat.SetFloat("_ZWrite", transparent ? 0f : 1f);
            if (transparent) mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (cutout) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
            // Opaque: the shader's own queue (-1), as an untouched material has
            mat.renderQueue = transparent ? (int)UnityEngine.Rendering.RenderQueue.Transparent
                            : cutout ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            mat.SetShaderPassEnabled("DepthOnly", !transparent);
            mat.SetShaderPassEnabled("ShadowCaster", !transparent);
        }

        /// <summary>The samurai's material <paramref name="name"/> in the colour of <paramref name="clan"/> (null: the original red).</summary>
        public static Material SamuraiMaterial(string name, string clan)
        {
            bool recolored = clan != null && SamuraiMaterials.Any(m => m.Name == name && m.Clan);
            string folder = recolored ? $"{SamuraiFolder}/Materials/{clan}" : $"{SamuraiFolder}/Materials";
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{folder}/{name}.mat");
            return mat;
        }

        // ─── Samurai ────────────────────────────────────────────────────────────────

        private static readonly (HumanBodyBones Human, string Bone)[] SamuraiMap =
        {
            (HumanBodyBones.Hips, "HIP"), (HumanBodyBones.Spine, "spine"), (HumanBodyBones.Chest, "chest"),
            (HumanBodyBones.Neck, "neck"), (HumanBodyBones.Head, "head"),
            (HumanBodyBones.LeftShoulder, "L_shoulder"), (HumanBodyBones.LeftUpperArm, "L_arm"), (HumanBodyBones.LeftLowerArm, "L_forarm"), (HumanBodyBones.LeftHand, "L_hand"),
            (HumanBodyBones.RightShoulder, "R_shoulder"), (HumanBodyBones.RightUpperArm, "R_arm"), (HumanBodyBones.RightLowerArm, "R_forarm"), (HumanBodyBones.RightHand, "R_hand"),
            (HumanBodyBones.LeftUpperLeg, "L_leg"), (HumanBodyBones.LeftLowerLeg, "L_knee"), (HumanBodyBones.LeftFoot, "L_ankle"), (HumanBodyBones.LeftToes, "L_foot"),
            (HumanBodyBones.RightUpperLeg, "R_leg"), (HumanBodyBones.RightLowerLeg, "R_knee"), (HumanBodyBones.RightFoot, "R_ankle"), (HumanBodyBones.RightToes, "R_foot"),
            (HumanBodyBones.LeftThumbProximal, "L_t"), (HumanBodyBones.LeftThumbIntermediate, "L_t1"), (HumanBodyBones.LeftThumbDistal, "L_t2"),
            (HumanBodyBones.LeftIndexProximal, "L_f1"), (HumanBodyBones.LeftIndexIntermediate, "L_f2"), (HumanBodyBones.LeftIndexDistal, "L_f3"),
            (HumanBodyBones.LeftMiddleProximal, "L_m1"), (HumanBodyBones.LeftMiddleIntermediate, "L_m2"), (HumanBodyBones.LeftMiddleDistal, "L_m3"),
            (HumanBodyBones.LeftRingProximal, "L_r1"), (HumanBodyBones.LeftRingIntermediate, "L_r2"), (HumanBodyBones.LeftRingDistal, "L_r3"),
            (HumanBodyBones.LeftLittleProximal, "L_l1"), (HumanBodyBones.LeftLittleIntermediate, "L_l2"), (HumanBodyBones.LeftLittleDistal, "L_l3"),
            (HumanBodyBones.RightThumbProximal, "R_t"), (HumanBodyBones.RightThumbIntermediate, "R_t1"), (HumanBodyBones.RightThumbDistal, "R_t2"),
            (HumanBodyBones.RightIndexProximal, "R_f1"), (HumanBodyBones.RightIndexIntermediate, "R_f2"), (HumanBodyBones.RightIndexDistal, "R_f3"),
            (HumanBodyBones.RightMiddleProximal, "R_m1"), (HumanBodyBones.RightMiddleIntermediate, "R_m2"), (HumanBodyBones.RightMiddleDistal, "R_m3"),
            (HumanBodyBones.RightRingProximal, "R_r1"), (HumanBodyBones.RightRingIntermediate, "R_r2"), (HumanBodyBones.RightRingDistal, "R_r3"),
            (HumanBodyBones.RightLittleProximal, "R_l1"), (HumanBodyBones.RightLittleIntermediate, "R_l2"), (HumanBodyBones.RightLittleDistal, "R_l3"),
        };

        /// <summary>
        /// The samurai as Humanoid: its own bone names mapped explicitly (the automatic mapper does not know
        /// them), scaled so its head top stands at SamuraiHeight, its materials remapped to the URP ones (the
        /// original red; EnemySetup puts each clan's colours on its prefab).
        /// </summary>
        private static bool ConfigureSamurai()
        {
            string textures = $"{SamuraiFolder}/Textures";
            foreach ((string name, bool clan) in SamuraiMaterials)
            {
                LitMaterial($"{SamuraiFolder}/Materials/{name}.mat", textures, name);
                if (clan)
                    foreach (string c in Clans) LitMaterial($"{SamuraiFolder}/Materials/{c}/{name}.mat", textures, name, $"{textures}/{c}");
            }

            var importer = (ModelImporter)AssetImporter.GetAtPath(SamuraiPath);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach ((string name, bool _) in SamuraiMaterials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), SamuraiMaterial(name, null));
            importer.globalScale = 1f;
            importer.SaveAndReimport();

            // The scale: the head top at SamuraiHeight (the file is in centimetres, and the actor is ~2 m)
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(SamuraiPath);
            var probe = Object.Instantiate(asset);
            float top, bottom;
            try
            {
                Transform headTop = probe.GetComponentsInChildren<Transform>().First(t => t.name == "headtop");
                bottom = float.MaxValue;
                var mesh = new Mesh();
                foreach (SkinnedMeshRenderer smr in probe.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.BakeMesh(mesh, true);
                    foreach (Vector3 v in mesh.vertices) bottom = Mathf.Min(bottom, smr.transform.TransformPoint(v).y);
                }
                Object.DestroyImmediate(mesh);
                top = headTop.position.y;
            }
            finally { Object.DestroyImmediate(probe); }
            float scale = SamuraiHeight / Mathf.Max(0.1f, top - bottom);

            importer.globalScale = scale;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            HumanDescription description = importer.humanDescription;
            description.human = SamuraiMap.Select(m => new HumanBone
            {
                humanName = HumanTrait.BoneName[(int)m.Human], boneName = m.Bone, limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();
            importer.humanDescription = description;
            importer.SaveAndReimport();

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(SamuraiPath).OfType<Avatar>().FirstOrDefault();
            bool ok = avatar != null && avatar.isValid && avatar.isHuman;
            Debug.Log($"{Tag} Samurái: escala {scale:F4} (cabeza a {SamuraiHeight} m), Avatar Humanoid {(ok ? "válido" : "INVÁLIDO")} con {SamuraiMap.Length} huesos mapeados.");
            return ok;
        }

        // ─── Models rigged to Ch45 (P43) ────────────────────────────────────────────

        /// <summary>
        /// A rigged model as Humanoid with its own Avatar (Ch45's bone mapping on its own skeleton, the fingers kept),
        /// its materials remapped to URP ones built from its processed textures, and its skeleton checked against Ch45's.
        /// </summary>
        private static bool ConfigureRigged(RiggedModel m)
        {
            foreach ((string _, string name, Surface surface) in m.Materials)
                LitMaterial($"{m.Folder}/Materials/{name}.mat", $"{m.Folder}/Textures", name, null, surface, m.DoubleSided);

            var importer = (ModelImporter)AssetImporter.GetAtPath(m.Path);
            if (importer == null) { Debug.LogError($"{Tag} Falta {m.Path}."); return false; }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            // The finger bones carry no weight (rigid hands), but the Avatar must map them: the grips (HandGrip)
            // are measured from the knuckles. Optimized away, the Avatar had 22 bones and no hand could hold
            importer.optimizeBones = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach ((string source, string name, Surface _) in m.Materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source), RiggedMaterial(m, name));
            importer.SaveAndReimport();
            // Ch45's own mapping (the same bone names): the importer keeps the mapping of its first import, and the
            // automatic one depends on what that import saw
            Avatar ch45 = AssetDatabase.LoadAllAssetsAtPath(Ch45Path).OfType<Avatar>().FirstOrDefault();
            if (ch45 != null)
            {
                HumanDescription description = importer.humanDescription;
                description.human = ch45.humanDescription.human;
                importer.humanDescription = description;
                importer.SaveAndReimport();
            }

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(m.Path).OfType<Avatar>().FirstOrDefault();
            int mapped = avatar != null ? avatar.humanDescription.human.Length : 0;
            bool ok = avatar != null && avatar.isValid && avatar.isHuman && mapped >= 52;
            SkeletonDelta delta = CompareWithCh45(m.Path);
            Debug.Log($"{Tag} {m.Name}: Avatar Humanoid {(ok ? "válido" : "INVÁLIDO")} ({mapped} huesos mapeados, dedos incluidos), {m.Materials.Length} materiales; contra Ch45: " +
                      $"{delta.Bones} huesos, posición hasta {delta.Position * 100f:F2} cm, giro hasta {delta.Angle:F2}°, escala hasta ×{delta.Scale:F3}, " +
                      $"piel sobre los huesos de Ch45 hasta {delta.Skin * 100f:F2} cm.");
            return ok;
        }

        public const string PlayerPrefab = "Assets/Prefabs/Player.prefab";

        /// <summary>
        /// The player wears the Samurai Character (P43) on Ch45's own skeleton: the Player's skinned mesh (Ch45's)
        /// takes the Samurai Character's mesh, materials and bind poses, its bones mapped by name onto the Player's
        /// Ch45 bones (the same bones in the same rest pose, CompareWithCh45). The Animator, its Avatar, the motion
        /// matching, the rig, the IK, the grips and the collider stay as they are: the player moves, climbs and fights
        /// exactly as before.
        /// </summary>
        private static bool ApplyPlayerSkin()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(SamuraiCharacterPath);
            SkinnedMeshRenderer source = asset != null ? asset.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (source == null) { Debug.LogError($"{Tag} {SamuraiCharacterPath} no tiene malla con piel."); return false; }
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                Transform model = root.transform.Find("Model");
                SkinnedMeshRenderer[] skins = model != null ? model.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
                if (skins.Length != 1) { Debug.LogError($"{Tag} El Player debería tener una sola malla con piel bajo Model (tiene {skins.Length})."); return false; }
                Dictionary<string, Transform> bones = model.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                var mapped = new Transform[source.bones.Length];
                for (int i = 0; i < mapped.Length; i++)
                    if (!bones.TryGetValue(source.bones[i].name, out mapped[i]))
                    {
                        Debug.LogError($"{Tag} El esqueleto del Player no tiene el hueso {source.bones[i].name}.");
                        return false;
                    }
                SkinnedMeshRenderer skin = skins[0];
                skin.sharedMesh = source.sharedMesh;
                skin.sharedMaterials = source.sharedMaterials;
                skin.bones = mapped;
                skin.rootBone = bones[source.rootBone.name];
                skin.localBounds = source.localBounds;
                skin.gameObject.name = "SamuraiCharacter";
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
                Debug.Log($"{Tag} Player: viste el Samurai Character ({source.sharedMesh.vertexCount} vértices, {source.sharedMaterials.Length} materiales) sobre los {mapped.Length} huesos de Ch45.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        public struct SkeletonDelta
        {
            public int Bones;
            /// <summary>Largest gap (m), turn (°) and scale ratio between a bone and Ch45's bone of the same name, in the rest pose.</summary>
            public float Position, Angle, Scale;
            /// <summary>Largest gap (m) of the model's mesh drawn on Ch45's own bones (its bind poses as they are) from where it should be.</summary>
            public float Skin;
        }

        /// <summary>The rigged model and Ch45 side by side at the origin, in their rest poses.</summary>
        public static SkeletonDelta CompareWithCh45(string path)
        {
            var delta = new SkeletonDelta { Scale = 1f };
            GameObject a = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            GameObject ch45 = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Ch45Path));
            try
            {
                Dictionary<string, Transform> mine = a.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Dictionary<string, Transform> theirs = ch45.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                foreach (var pair in mine)
                {
                    if (!pair.Key.StartsWith("mixamorig1:") || !theirs.TryGetValue(pair.Key, out Transform other)) continue;
                    delta.Bones++;
                    delta.Position = Mathf.Max(delta.Position, Vector3.Distance(pair.Value.position, other.position));
                    delta.Angle = Mathf.Max(delta.Angle, Quaternion.Angle(pair.Value.rotation, other.rotation));
                    float s = pair.Value.lossyScale.x / Mathf.Max(1e-6f, other.lossyScale.x);
                    if (Mathf.Abs(s - 1f) > Mathf.Abs(delta.Scale - 1f)) delta.Scale = s;
                }
                SkinnedMeshRenderer smr = a.GetComponentInChildren<SkinnedMeshRenderer>();
                Mesh mesh = smr.sharedMesh;
                Matrix4x4[] bind = mesh.bindposes;
                Vector3[] v = mesh.vertices;
                BoneWeight[] w = mesh.boneWeights;
                for (int i = 0; i < v.Length; i += 37)
                {
                    Vector3 want = smr.transform.TransformPoint(v[i]);
                    int b = w[i].boneIndex0;
                    Transform other = theirs.TryGetValue(smr.bones[b].name, out Transform o) ? o : null;
                    if (other == null) continue;
                    Vector3 got = (other.localToWorldMatrix * bind[b]).MultiplyPoint3x4(v[i]);
                    delta.Skin = Mathf.Max(delta.Skin, Vector3.Distance(want, got));
                }
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(ch45);
            }
            return delta;
        }

        // ─── Weapons ────────────────────────────────────────────────────────────────

        private static bool ConfigureWeaponImports()
        {
            Weapon("Katana/Katana.dae", "Katana", Enumerable.Range(2, 10).Where(i => i != 8).Select(i => ($"{i:00}___Default", $"{i:00}")).ToArray());
            Weapon("Kanabo/Kanabo.fbx", "Kanabo", new[] { ("StingrayPBS1", "Kanabo") });
            Weapon("Tanto/Tanto.dae", "Tanto", new[] { ("DefaultMaterial", "Tanto") });
            Weapon("CultMember/CultMember.fbx", "CultMember", new[] { ("CM_Bow_Mat", "Bow"), ("CF_Q_Arrows_Mat", "Quiver") });
            return true;
        }

        private static void Weapon(string file, string folder, (string Source, string Texture)[] materials)
        {
            string path = $"{Folder}/{file}";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach ((string source, string texture) in materials)
            {
                Material mat = LitMaterial($"{Folder}/{folder}/Materials/{texture}.mat", $"{Folder}/{folder}/Textures", texture);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source), mat);
            }
            importer.SaveAndReimport();
        }

        /// <summary>A weapon prefab: <paramref name="model"/> laid along +Y (handle at the origin side), the fist at the origin.</summary>
        private sealed class WeaponSpec
        {
            public string Name, Prefab, Model;
            /// <summary>Total length (m) once scaled.</summary>
            public float Length;
            /// <summary>Where the fist holds it, where the striking part starts (from the handle end, m).</summary>
            public float Grip, Base;
            /// <summary>Turn of the model about its long axis so its edge faces +Z (°).</summary>
            public float Roll;
            /// <summary>Only this child of the file (the Cult Member's bow and quiver).</summary>
            public string Part;
            /// <summary>Keep the part's pose as it is in the file (bow, quiver) instead of laying it along +Y.</summary>
            public bool KeepPose;
        }

        private static readonly WeaponSpec[] Weapons =
        {
            new WeaponSpec { Name = "Katana", Prefab = KatanaPrefab, Model = Folder + "/Katana/Katana.dae", Length = 1.0f, Grip = 0.17f, Base = 0.28f, Roll = -90f },
            new WeaponSpec { Name = "Kanabo", Prefab = KanaboPrefab, Model = Folder + "/Kanabo/Kanabo.fbx", Length = 1.2f, Grip = 0.12f, Base = 0.4f },
            new WeaponSpec { Name = "Tanto", Prefab = TantoPrefab, Model = Folder + "/Tanto/Tanto.dae", Length = 0.32f, Grip = 0.05f, Base = 0.11f, Roll = -90f },
            new WeaponSpec { Name = "Arco", Prefab = BowPrefab, Model = Folder + "/CultMember/CultMember.fbx", Part = "Bow_low", KeepPose = true },
            new WeaponSpec { Name = "Aljaba", Prefab = QuiverPrefab, Model = Folder + "/CultMember/CultMember.fbx", Part = "Q_low", KeepPose = true },
        };

        private static bool BuildWeaponPrefabs()
        {
            EnsureFolder(WeaponsFolder);
            bool ok = true;
            foreach (WeaponSpec w in Weapons)
            {
                var root = new GameObject(w.Name);
                try
                {
                    var file = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(w.Model));
                    PrefabUtility.UnpackPrefabInstance(file, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    Transform model = file.transform;
                    if (w.Part != null)
                    {
                        model = file.GetComponentsInChildren<Transform>(true).First(t => t.name == w.Part);
                        model.SetParent(null, true);
                        Object.DestroyImmediate(file);
                    }
                    model.name = "Model";
                    Bounds b = WorldBounds(model.gameObject);
                    if (w.KeepPose)
                    {
                        // The prop as posed on its actor (who faces +Z)
                        model.SetParent(root.transform, true);
                        if (w.Name == "Arco") ShapeBow(root.transform, model);
                        else
                        {
                            foreach (string stray in QuiverStrays)
                            {
                                Transform t = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == stray);
                                if (t != null) Object.DestroyImmediate(t.gameObject);
                            }
                            model.position -= WorldBounds(model.gameObject).center;
                        }
                    }
                    else
                    {
                        // Laid along +Y: scaled to Length, the handle end at −Grip, the edge toward +Z
                        float s = w.Length / Mathf.Max(0.0001f, b.size.y);
                        model.SetParent(root.transform, true);
                        model.localScale *= s;
                        Bounds sb = WorldBounds(model.gameObject);
                        model.position += new Vector3(-sb.center.x, -sb.min.y - w.Grip, -sb.center.z);
                        var pivot = new GameObject("Rollo").transform;
                        pivot.SetParent(root.transform, false);
                        model.SetParent(pivot, true);
                        pivot.localRotation = Quaternion.Euler(0f, w.Roll, 0f);
                        Point(root.transform, "Base", new Vector3(0f, w.Base - w.Grip, 0f));
                        Point(root.transform, "Punta", new Vector3(0f, w.Length - w.Grip, 0f));
                    }
                    foreach (Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    PrefabUtility.SaveAsPrefabAsset(root, w.Prefab);
                    Debug.Log($"{Tag} {w.Prefab}: {(w.KeepPose ? "pose del archivo" : $"{w.Length:F2} m, mano a {w.Grip:F2} m del pomo")}.");
                }
                catch (System.Exception e) { Debug.LogException(e); ok = false; }
                finally { Object.DestroyImmediate(root); }
            }
            return ok;
        }

        /// <summary>What the quiver of the file has that is not the quiver: the nocked arrow and the arrows lying on the ground.</summary>
        private static readonly string[] QuiverStrays = { "CF_Q_Arrows6", "group1" };

        /// <summary>Radius (m) of the bow's straight string.</summary>
        private const float StringRadius = 0.003f;

        /// <summary>
        /// The bow at rest, held at its riser: the drawn string of the file goes, the limbs are straightened
        /// tip to tip along +Y, the riser (the frontmost point at mid height) goes to the origin with the back
        /// toward +Z, a straight string joins the limb tips, and "Salida" marks where the arrow leaves.
        /// </summary>
        private static void ShapeBow(Transform root, Transform model)
        {
            Transform drawn = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "String");
            if (drawn != null) Object.DestroyImmediate(drawn.gameObject);
            MeshFilter limbs = model.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Bow");
            Vector3[] v = limbs.sharedMesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = limbs.transform.TransformPoint(v[i]);
            Vector3 top = v[0], bottom = v[0];
            foreach (Vector3 p in v)
            {
                if (p.y > top.y) top = p;
                if (p.y < bottom.y) bottom = p;
            }
            // Straighten: tip to tip along +Y
            Vector3 mid = (top + bottom) * 0.5f;
            Quaternion straighten = Quaternion.FromToRotation((top - bottom).normalized, Vector3.up);
            model.SetPositionAndRotation(mid + straighten * (model.position - mid), straighten * model.rotation);
            for (int i = 0; i < v.Length; i++) v[i] = mid + straighten * (v[i] - mid);
            top = mid + straighten * (top - mid);
            bottom = mid + straighten * (bottom - mid);
            // The riser: the frontmost point near mid height, gripped just behind its face
            float riser = float.MinValue;
            foreach (Vector3 p in v)
                if (Mathf.Abs(p.y - mid.y) < 0.06f) riser = Mathf.Max(riser, p.z);
            Vector3 grip = new Vector3(mid.x, mid.y, riser - 0.025f);
            model.position -= grip;
            top -= grip;
            bottom -= grip;

            var bowString = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(bowString.GetComponent<Collider>());
            bowString.name = "Cuerda";
            bowString.transform.SetParent(root, false);
            bowString.transform.localPosition = (top + bottom) * 0.5f;
            bowString.transform.localRotation = Quaternion.FromToRotation(Vector3.up, top - bottom);
            bowString.transform.localScale = new Vector3(StringRadius * 2f, (top - bottom).magnitude * 0.5f, StringRadius * 2f);
            bowString.GetComponent<MeshRenderer>().sharedMaterial = StringMaterial();
            Point(root, "Salida", new Vector3(0f, 0.04f, 0.02f));
        }

        /// <summary>The bow string's material (a plain URP Lit: the file has none for a straight string).</summary>
        private static Material StringMaterial()
        {
            string path = $"{Folder}/CultMember/Materials/Cuerda.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.78f, 0.74f, 0.62f));
            mat.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(mat);
            return mat;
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

        private static Transform Point(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        // ─── Review ─────────────────────────────────────────────────────────────────

        /// <summary>The samurai whole, then each of its parts alone, front and side; and the weapons.</summary>
        private static void RenderSamuraiParts()
        {
            var sheet = new PoseSheetRenderer(220, 320, 1.15f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SamuraiPath));
            try
            {
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true).Where(r => !SamuraiProps.Contains(r.name)).ToArray();
                foreach (string p in SamuraiProps) foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) if (r.name == p) r.enabled = false;
                sheet.Begin(renderers.Length + 1, 2);
                for (int c = 0; c <= renderers.Length; c++)
                {
                    for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = c == 0 || i == c - 1;
                    sheet.Capture(0, c, Vector3.up * 0.95f, -Vector3.forward, 0f);
                    sheet.Capture(1, c, Vector3.up * 0.95f, Vector3.right, 0f);
                }
                sheet.Save(Path.Combine(ProbeFolder, "samurai_partes.png"));
                File.WriteAllText(Path.Combine(ProbeFolder, "samurai_partes.txt"), "columnas: todo, " + string.Join(", ", renderers.Select(r => r.name)));
            }
            finally
            {
                sheet.Dispose();
                Object.DestroyImmediate(go);
            }

            var weapons = new PoseSheetRenderer(200, 360, 0.75f);
            var shown = new List<GameObject>();
            try
            {
                weapons.Begin(Weapons.Length, 2);
                for (int i = 0; i < Weapons.Length; i++)
                {
                    var w = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Weapons[i].Prefab));
                    shown.Add(w);
                    w.transform.position = new Vector3(i * 4f, 0.5f, 0f);
                    Transform tip = w.transform.Find("Punta");
                    weapons.SetMarker(tip != null ? tip.position : (Vector3?)null);
                    weapons.Capture(0, i, w.transform.position + Vector3.up * 0.3f, Vector3.right, -5f);
                    weapons.Capture(1, i, w.transform.position + Vector3.up * 0.3f, -Vector3.forward, -5f);
                    w.SetActive(false);
                }
                weapons.SetMarker(null);
                weapons.Save(Path.Combine(ProbeFolder, "armas_prefabs.png"));
            }
            finally
            {
                weapons.Dispose();
                foreach (GameObject w in shown) Object.DestroyImmediate(w);
            }
        }

        // ─── Validation ─────────────────────────────────────────────────────────────

        public static bool Validate()
        {
            bool ok = true;
            foreach (RiggedModel m in RiggedModels)
            {
                Avatar a = AssetDatabase.LoadAllAssetsAtPath(m.Path).OfType<Avatar>().FirstOrDefault();
                ok &= PlayerAnimationSetup.Check(a != null && a.isValid && a.isHuman && a.humanDescription.human.Length >= 52,
                                                 $"{m.Name}: Avatar Humanoid válido con los dedos ({(a != null ? a.humanDescription.human.Length : 0)} huesos)");
                foreach ((string _, string name, Surface _) in m.Materials)
                {
                    Material mat = RiggedMaterial(m, name);
                    ok &= PlayerAnimationSetup.Check(mat != null && mat.GetTexture("_BaseMap") != null && mat.shader.name.StartsWith("Universal Render Pipeline"),
                                                     $"{m.Name}: material URP {name} con textura");
                }
                SkeletonDelta d = CompareWithCh45(m.Path);
                ok &= PlayerAnimationSetup.Check(d.Bones == 65 && d.Position < 0.001f && d.Angle < 0.1f && Mathf.Abs(d.Scale - 1f) < 0.001f && d.Skin < 0.001f,
                                                 $"{m.Name}: esqueleto igual al de Ch45 ({d.Bones} huesos, {d.Position * 100f:F2} cm, {d.Angle:F2}°, piel a {d.Skin * 100f:F2} cm)");
            }
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            Transform playerModel = player != null ? player.transform.Find("Model") : null;
            var skins = playerModel != null ? playerModel.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
            var samuraiAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SamuraiCharacterPath);
            var samuraiCharacter = samuraiAsset != null ? samuraiAsset.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            ok &= PlayerAnimationSetup.Check(samuraiCharacter != null && skins.Length == 1 && skins[0].sharedMesh == samuraiCharacter.sharedMesh && skins[0].enabled && skins[0].gameObject.activeSelf &&
                                             skins[0].sharedMaterials.SequenceEqual(samuraiCharacter.sharedMaterials) &&
                                             skins[0].bones.All(b => b != null && b.IsChildOf(playerModel)),
                                             "Player: viste el Samurai Character sobre los huesos de Ch45 (malla, materiales y huesos)");
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(SamuraiPath).OfType<Avatar>().FirstOrDefault();
            ok &= PlayerAnimationSetup.Check(avatar != null && avatar.isValid && avatar.isHuman, "Samurái: Avatar Humanoid válido");
            foreach ((string name, bool clan) in SamuraiMaterials)
            {
                Material m = SamuraiMaterial(name, null);
                ok &= PlayerAnimationSetup.Check(m != null && m.GetTexture("_BaseMap") != null, $"Samurái: material {name} con textura");
                if (clan)
                    foreach (string c in Clans)
                    {
                        Material v = SamuraiMaterial(name, c);
                        ok &= PlayerAnimationSetup.Check(v != null && v.GetTexture("_BaseMap") != null, $"Samurái: material {name} del clan {c}");
                    }
            }
            foreach (WeaponSpec w in Weapons)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(w.Prefab);
                ok &= PlayerAnimationSetup.Check(prefab != null && prefab.GetComponentsInChildren<Renderer>().Length > 0, $"Arma {w.Name}: prefab con malla");
                if (prefab != null && !w.KeepPose)
                    ok &= PlayerAnimationSetup.Check(prefab.transform.Find("Base") != null && prefab.transform.Find("Punta") != null, $"Arma {w.Name}: puntos Base y Punta");
                if (prefab != null)
                    foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>())
                        foreach (Material m in r.sharedMaterials)
                            ok &= PlayerAnimationSetup.Check(m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline"), $"Arma {w.Name}: material URP en {r.name}");
            }
            return ok;
        }

        // ─── Probe ──────────────────────────────────────────────────────────────────

        /// <summary>What each model file contains: hierarchy, skinned meshes and their bones, materials, triangles, bounds.</summary>
        public static bool Probe()
        {
            Directory.CreateDirectory(ProbeFolder);
            foreach (string path in Models)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { Debug.LogError($"{Tag} No se pudo cargar {path}"); continue; }
                var sb = new StringBuilder();
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                sb.AppendLine($"# {path}");
                sb.AppendLine($"importer: scale {importer.globalScale}, useFileScale {importer.useFileScale}, fileScale {importer.fileScale}, animationType {importer.animationType}");
                GameObject go = Object.Instantiate(asset);
                try
                {
                    Bounds b = new Bounds(go.transform.position, Vector3.zero);
                    bool first = true;
                    int tris = 0;
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                        Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        int t = m != null ? m.triangles.Length / 3 : 0;
                        tris += t;
                        string mats = string.Join(", ", System.Array.ConvertAll(r.sharedMaterials, x => x != null ? x.name : "null"));
                        if (r is SkinnedMeshRenderer smr)
                            sb.AppendLine($"skinned {PathOf(go.transform, r.transform)}: {t} tris, {smr.bones.Length} bones (root {(smr.rootBone != null ? smr.rootBone.name : "-")}), materials [{mats}], bounds {r.bounds.size} center {r.bounds.center}");
                        else
                            sb.AppendLine($"mesh {PathOf(go.transform, r.transform)}: {t} tris, materials [{mats}], bounds {r.bounds.size} center {r.bounds.center}");
                    }
                    sb.AppendLine($"total {tris} tris, bounds size {b.size}, center {b.center}, min {b.min}");
                    sb.AppendLine("hierarchy:");
                    Dump(go.transform, 0, sb);
                    Animator anim = go.GetComponent<Animator>();
                    sb.AppendLine($"animator avatar: {(anim != null && anim.avatar != null ? anim.avatar.name + " human=" + anim.avatar.isHuman + " valid=" + anim.avatar.isValid : "none")}");
                }
                finally { Object.DestroyImmediate(go); }
                string file = Path.Combine(ProbeFolder, Path.GetFileNameWithoutExtension(path) + ".txt");
                File.WriteAllText(file, sb.ToString());
                Debug.Log($"{Tag} {path} → {file}");
            }
            return true;
        }

        private static string PathOf(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        private static void Dump(Transform t, int depth, StringBuilder sb)
        {
            sb.Append(' ', depth * 2).Append(t.name)
              .Append($"  pos {t.localPosition.ToString("F3")} rot {t.localEulerAngles.ToString("F0")} scale {t.localScale.ToString("F3")}");
            sb.AppendLine();
            foreach (Transform c in t) Dump(c, depth + 1, sb);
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
