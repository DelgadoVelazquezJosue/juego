using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// A far level of detail for the forest's trees (2026-12-01): an impostor, three upright cards crossed at 60° that
    /// show a picture of the tree's near model. Past ~170 m (PC) a tree is a few dozen pixels tall but still draws its
    /// LOD1, 198 triangles in two submeshes (bark and foliage): two draw calls each. Level 1 loads the mountain with the
    /// forest, and its ~600 far cedars, hidden only partly by the fog, make the hills' outline against the sky, so they
    /// cannot be culled sooner. The impostor keeps that outline with 6 triangles and one material shared by all six trees.
    ///
    /// <see cref="Apply"/> renders each tree's LOD0 from the side with unlit copies of its materials (its colour without
    /// light, fog or post-processing) into one atlas (Art/Forest/Textures/ArbolesLejanos.png, 3 × 2 cells), darker
    /// towards the foot of the crown, as the near model's own shade is. The impostor material (ArbolLejano) is lit like
    /// the foliage, with the cards' normals pointing up so every side of the tree gets the same light. The tree prefabs are
    /// edited in place (a child LOD2 and a third LOD), so the scenes keep their trees and the IDs of LOD0 and LOD1.
    /// </summary>
    internal static class TreeImpostors
    {
        private const string Tag = "[Vegetación]";
        private const string PrefabFolder = "Assets/Prefabs/Forest";
        private const string MeshFolder = "Assets/Art/Forest/Meshes";
        private const string TextureFolder = "Assets/Art/Forest/Textures";
        private const string AtlasPath = TextureFolder + "/ArbolesLejanos.png";
        private const string MaterialPath = "Assets/Art/Forest/Materials/ArbolLejano.mat";

        /// <summary>The trees with an impostor, in atlas order (left to right, top row first).</summary>
        public static readonly string[] Trees = { "Cedro_0", "Cedro_1", "Cedro_2", "Arce_0", "Arce_1", "Arce_2" };

        private const int Columns = 3, Rows = 2, Cell = 512;
        private const int Cards = 3;
        private const float Cutoff = 0.45f;

        /// <summary>Screen heights where each level of detail ends: LOD0, LOD1 and the impostor (as the trees had, plus LOD1's end).</summary>
        public const float Lod0End = 0.2f, Lod1End = 0.1f, ImpostorEnd = 0.015f;

        /// <summary>Brightness at the foot of the crown's picture (1 at its top).</summary>
        private const float FootShade = 0.7f;

        /// <summary>A layer no scenery uses, for the offscreen render.</summary>
        private const int BakeLayer = 31;

        /// <summary>Bakes the atlas, saves the material and the impostor meshes, and adds LOD2 to each tree. False if a tree is missing.</summary>
        public static bool Apply()
        {
            var frames = new Rect[Trees.Length];
            var atlas = new Texture2D(Columns * Cell, Rows * Cell, TextureFormat.RGBA32, false);
            atlas.SetPixels32(new Color32[atlas.width * atlas.height]);
            for (int i = 0; i < Trees.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{Trees[i]}.prefab");
                Transform lod0 = prefab != null ? prefab.transform.Find("LOD0") : null;
                if (lod0 == null) { Debug.LogError($"{Tag} Falta {Trees[i]} con LOD0: construye el bosque primero."); return false; }
                frames[i] = Bake(lod0.GetComponent<MeshFilter>().sharedMesh, lod0.GetComponent<MeshRenderer>().sharedMaterials,
                                 atlas, i % Columns * Cell, (Rows - 1 - i / Columns) * Cell);
            }
            Texture2D texture = SaveAtlas(atlas);
            Material material = SaveMaterial(texture);
            for (int i = 0; i < Trees.Length; i++)
            {
                int x = i % Columns, y = Rows - 1 - i / Columns;
                var uv = new Rect((float)x / Columns, (float)y / Rows, 1f / Columns, 1f / Rows);
                Mesh mesh = ForestLevelBuilder.SaveMesh(Card(Trees[i] + "_Lejos", frames[i], uv));
                AddLevel($"{PrefabFolder}/{Trees[i]}.prefab", mesh, material);
            }
            return true;
        }

        /// <summary>Every tree has three levels of detail, the last one the impostor with its material.</summary>
        public static bool Validate()
        {
            bool ok = true;
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (string tree in Trees)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{tree}.prefab");
                LOD[] lods = prefab != null && prefab.TryGetComponent(out LODGroup group) ? group.GetLODs() : null;
                bool good = lods != null && lods.Length == 3 && lods[2].renderers.Length == 1 && lods[2].renderers[0] != null &&
                            lods[2].renderers[0].sharedMaterial == material && material != null && material.GetTexture("_BaseMap") != null;
                if (!good) { Debug.LogError($"{Tag} {tree}: sin impostor lejano"); ok = false; }
            }
            return ok;
        }

        /// <summary>
        /// Renders <paramref name="mesh"/> from the side (looking north, as placed) into the cell at (x, y) of the atlas and
        /// returns the frame it fills: its centre (x, z) and foot (y) in the mesh's space, and its side length.
        /// </summary>
        private static Rect Bake(Mesh mesh, Material[] materials, Texture2D atlas, int x, int y)
        {
            Bounds b = mesh.bounds;
            float side = Mathf.Max(b.size.y, b.size.x, b.size.z) * 1.04f;
            var unlit = new List<Material>();
            var go = new GameObject("Impostor_Bake") { hideFlags = HideFlags.HideAndDontSave, layer = BakeLayer };
            var camGo = new GameObject("Impostor_Camera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            bool fog = RenderSettings.fog;
            try
            {
                RenderSettings.fog = false;
                go.transform.position = new Vector3(0f, -5000f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                foreach (Material m in materials) unlit.Add(Unlit(m));
                go.AddComponent<MeshRenderer>().sharedMaterials = unlit.ToArray();

                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = side * 0.5f;
                cam.aspect = 1f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = 1 << BakeLayer;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = side * 4f;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.SetRenderer(0);
                Vector3 center = go.transform.position + new Vector3(b.center.x, b.min.y + side * 0.5f, b.center.z);
                cam.transform.SetPositionAndRotation(center - Vector3.forward * side * 2f, Quaternion.identity);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var shot = new Texture2D(Cell, Cell, TextureFormat.RGBA32, false);
                shot.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0);
                RenderTexture.active = null;
                Color32[] px = shot.GetPixels32();
                Object.DestroyImmediate(shot);
                // The near model's crown is darker below (its own cards shade it); the unlit picture is not
                float crownFoot = b.size.y * 0.2f / side, top = b.size.y / side;
                for (int row = 0; row < Cell; row++)
                {
                    float v = (row + 0.5f) / Cell;
                    float k = Mathf.Lerp(FootShade, 1f, Mathf.InverseLerp(crownFoot, top, v));
                    for (int col = 0; col < Cell; col++)
                    {
                        int i = row * Cell + col;
                        Color32 c = px[i];
                        px[i] = new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);
                    }
                }
                atlas.SetPixels32(x, y, Cell, Cell, px);
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderTexture.active = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(go);
                foreach (Material m in unlit) Object.DestroyImmediate(m);
            }
            return new Rect(b.center.x, b.min.y, b.center.z, side);
        }

        /// <summary>An unlit, cut-out copy of a tree material: its texture and tint, or (bark) its mean colour.</summary>
        private static Material Unlit(Material source)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            Color tint = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
            var map = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") as Texture2D : null;
            bool cutOut = source.IsKeywordEnabled("_ALPHATEST_ON");
            if (cutOut)
            {
                m.SetTexture("_BaseMap", map);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : Cutoff);
                m.EnableKeyword("_ALPHATEST_ON");
            }
            else
            {
                // Bark is triplanar (its own shader): its picture is its texture's mean colour, tinted
                Color mean = map != null ? WorldMaterials.MeanLinear(map).gamma : Color.white;
                m.SetColor("_BaseColor", new Color(mean.r * tint.r, mean.g * tint.g, mean.b * tint.b, 1f));
            }
            m.SetFloat("_Cull", 0f);
            return m;
        }

        /// <summary>Saves the atlas as a PNG imported for cut-out: colour bled into the clear pixels, mips that keep the coverage.</summary>
        private static Texture2D SaveAtlas(Texture2D atlas)
        {
            if (!AssetDatabase.IsValidFolder(TextureFolder)) AssetDatabase.CreateFolder("Assets/Art/Forest", "Textures");
            System.IO.File.WriteAllBytes(AtlasPath, atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = Cutoff;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        }

        /// <summary>The impostors' material: lit and cut out like the foliage, two-sided, one for every tree.</summary>
        private static Material SaveMaterial(Texture2D atlas)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, MaterialPath); }
            m.shader = lit;
            m.SetTexture("_BaseMap", atlas);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", Cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_AlphaToMask", 1f);
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Three upright square cards crossed at 60° through the frame's centre, its foot on the frame's foot, each showing
        /// the cell <paramref name="uv"/>. <paramref name="frame"/> is (centre x, foot y, centre z, side) from Bake.
        /// </summary>
        private static Mesh Card(string name, Rect frame, Rect uv)
        {
            var center = new Vector3(frame.x, frame.y, frame.width);
            float half = frame.height * 0.5f;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int c = 0; c < Cards; c++)
            {
                Vector3 right = Quaternion.Euler(0f, c * 180f / Cards, 0f) * Vector3.right * half;
                int start = vertices.Count;
                vertices.Add(center - right);
                vertices.Add(center + right);
                vertices.Add(center + right + Vector3.up * frame.height);
                vertices.Add(center - right + Vector3.up * frame.height);
                uvs.Add(new Vector2(uv.xMin, uv.yMin));
                uvs.Add(new Vector2(uv.xMax, uv.yMin));
                uvs.Add(new Vector2(uv.xMax, uv.yMax));
                uvs.Add(new Vector2(uv.xMin, uv.yMax));
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            var up = new Vector3[vertices.Count];
            for (int i = 0; i < up.Length; i++) up[i] = Vector3.up; // the same light on every side of the tree
            mesh.normals = up;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Adds (or refreshes) the child LOD2 with the impostor and makes it the tree's third level of detail.</summary>
        private static void AddLevel(string prefabPath, Mesh mesh, Material material)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var group = root.GetComponent<LODGroup>();
                LOD[] old = group.GetLODs();
                float size = group.size;
                Vector3 reference = group.localReferencePoint;
                Transform child = root.transform.Find("LOD2") ?? new GameObject("LOD2").transform;
                child.SetParent(root.transform, false);
                child.gameObject.layer = root.layer;
                Need<MeshFilter>(child.gameObject).sharedMesh = mesh;
                var r = Need<MeshRenderer>(child.gameObject);
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                group.SetLODs(new[]
                {
                    new LOD(Lod0End, old[0].renderers),
                    new LOD(Lod1End, old[1].renderers),
                    new LOD(ImpostorEnd, new Renderer[] { r }),
                });
                // SetLODs measures the cards too (a square a little larger than the tree): the switch distances stay the tree's
                group.size = size;
                group.localReferencePoint = reference;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static T Need<T>(GameObject go) where T : Component => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();
    }
}
