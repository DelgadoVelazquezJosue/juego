using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// A box whose UVs are in metres (decision P53): each face maps one UV unit to one metre of its own surface, so a
    /// material tiled for its texture's real size (SettlementMaterials) looks the same on a 0.2 m post and on a 12 m wall,
    /// never stretched. The meshes are cached by size in Art/Asentamiento/Meshes (one asset per size, shared). The box
    /// stands on Ground (walkable) or Obstacle with a BoxCollider, static for batching.
    /// </summary>
    internal static class MetricBox
    {
        public const string MeshFolder = "Assets/Art/Asentamiento/Meshes";
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();
        private static int _scenery;

        /// <summary>A box of <paramref name="size"/> centred at <paramref name="center"/>, turned by <paramref name="rotation"/>.</summary>
        public static GameObject Create(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material,
                                        string layer = "Ground", bool collider = true)
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer(layer) };
            go.transform.SetParent(parent, false);
            // (2026-11-21, Axel: pieces that overlap and flicker between colours) a scenery box (no collider) is moved by up to
            // 1.5 mm on each axis, a different amount for each: two of them whose faces met in one plane no longer fight for it
            if (!collider)
            {
                int n = ++_scenery;
                center += new Vector3((n * 37 % 7 - 3) * 0.0005f, (n * 53 % 7 - 3) * 0.0005f, (n * 71 % 5 - 2) * 0.0007f);
            }
            go.transform.SetPositionAndRotation(center, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFor(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) go.AddComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        /// <summary>Forget the cached meshes (a new build loads them again from their assets).</summary>
        public static void Reset()
        {
            Cache.Clear();
            _scenery = 0;
        }

        [MenuItem("Tools/Warrior Woke/Borrar Cajas sin Uso")]
        private static void PruneMenu() => Prune();

        /// <summary>Batch: -executeMethod WarriorWoke.EditorTools.MetricBox.PruneBatch (it exits by itself).</summary>
        public static void PruneBatch()
        {
            bool ok = false;
            try { Prune(); ok = true; }
            catch (System.Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Deletes the box meshes no scene nor prefab uses any more (2026-11-17): rebuilding a level with other sizes leaves
        /// the old ones behind. Run it after the builders, never in the middle of one (a mesh just created is not yet saved
        /// in its scene). The builders create again any size they need.
        /// </summary>
        public static int Prune()
        {
            var used = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene t:Prefab", new[] { "Assets" }))
                foreach (string dependency in AssetDatabase.GetDependencies(AssetDatabase.GUIDToAssetPath(guid), true))
                    used.Add(dependency);
            var unused = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { MeshFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!used.Contains(path)) unused.Add(path);
            }
            var failed = new List<string>();
            if (unused.Count > 0) AssetDatabase.DeleteAssets(unused.ToArray(), failed);
            Reset();
            Debug.Log($"[MetricBox] {unused.Count - failed.Count} cajas sin uso borradas de {MeshFolder}{(failed.Count > 0 ? $" ({failed.Count} no se pudieron borrar)" : "")}.");
            return unused.Count - failed.Count;
        }

        /// <summary>The box mesh of <paramref name="size"/> (centred, UVs in metres), loaded or created.</summary>
        public static Mesh MeshFor(Vector3 size)
        {
            string key = $"Caja_{size.x:0.00}x{size.y:0.00}x{size.z:0.00}".Replace(',', '.');
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            string path = $"{MeshFolder}/{key}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                if (!AssetDatabase.IsValidFolder(MeshFolder))
                {
                    if (!AssetDatabase.IsValidFolder("Assets/Art/Asentamiento")) AssetDatabase.CreateFolder("Assets/Art", "Asentamiento");
                    AssetDatabase.CreateFolder("Assets/Art/Asentamiento", "Meshes");
                }
                mesh = Build(size);
                mesh.name = key;
                AssetDatabase.CreateAsset(mesh, path);
            }
            Cache[key] = mesh;
            return mesh;
        }

        private static Mesh Build(Vector3 s)
        {
            Vector3 h = s * 0.5f;
            var v = new List<Vector3>(24);
            var n = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var t = new List<int>(36);
            // One face: its centre's normal, two axes in the face (u, w) with their lengths in metres
            void Face(Vector3 normal, Vector3 u, Vector3 w, float uLen, float wLen)
            {
                int i = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 du = u * (uLen * 0.5f), dw = w * (wLen * 0.5f);
                v.Add(c - du - dw); v.Add(c + du - dw); v.Add(c + du + dw); v.Add(c - du + dw);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(uLen, 0f)); uv.Add(new Vector2(uLen, wLen)); uv.Add(new Vector2(0f, wLen));
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
            Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.down, Vector3.left, Vector3.forward, s.x, s.z);
            return Finish(v, n, uv, t);
        }

        /// <summary>
        /// A gable (2026-11-20, Axel: "que los techos estén bien cubiertos"): the triangle that closes a gabled roof's end
        /// between its two slopes, <paramref name="width"/> at its base, <paramref name="height"/> up to its apex and
        /// <paramref name="thickness"/> deep. <paramref name="baseCenter"/> is the middle of its base; the triangle stands in
        /// the local x-y plane of <paramref name="rotation"/>. Scenery: no collider, UVs in metres.
        /// </summary>
        public static GameObject CreateGable(Transform parent, string name, Vector3 baseCenter, float width, float height, float thickness, Quaternion rotation,
                                             Material material, string layer = "Default")
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer(layer) };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(baseCenter, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = GableMesh(width, height, thickness);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        private static Mesh GableMesh(float width, float height, float thickness)
        {
            string key = $"Hastial_{width:0.00}x{height:0.00}x{thickness:0.00}".Replace(',', '.');
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            string path = $"{MeshFolder}/{key}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                float hw = width * 0.5f, hz = thickness * 0.5f;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                Vector3 l = new Vector3(-hw, 0f, 0f), r = new Vector3(hw, 0f, 0f), a = new Vector3(0f, height, 0f);
                // The two triangular faces (front +z, back -z), UVs = x, y in metres
                foreach (float z in new[] { hz, -hz })
                {
                    int i = v.Count;
                    Vector3 dz = new Vector3(0f, 0f, z), normal = z > 0f ? Vector3.forward : Vector3.back;
                    foreach (Vector3 p in new[] { l, r, a }) { v.Add(p + dz); n.Add(normal); uv.Add(new Vector2(p.x, p.y)); }
                    if (z > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); }
                    else { t.Add(i); t.Add(i + 2); t.Add(i + 1); }
                }
                // The two sloping faces and the base: quads from an edge (p0 → p1) extruded along z
                void Quad(Vector3 p0, Vector3 p1, Vector3 normal)
                {
                    int i = v.Count;
                    float len = Vector3.Distance(p0, p1);
                    v.Add(p0 + new Vector3(0f, 0f, -hz)); v.Add(p1 + new Vector3(0f, 0f, -hz)); v.Add(p1 + new Vector3(0f, 0f, hz)); v.Add(p0 + new Vector3(0f, 0f, hz));
                    for (int k = 0; k < 4; k++) n.Add(normal);
                    uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(len, 0f)); uv.Add(new Vector2(len, thickness)); uv.Add(new Vector2(0f, thickness));
                    Vector3 face = Vector3.Cross(v[i + 1] - v[i], v[i + 3] - v[i]);
                    // (Unity: a front face's Cross(b - a, c - a) points along its normal)
                    if (Vector3.Dot(face, normal) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 3); t.Add(i + 1); t.Add(i + 2); t.Add(i + 3); }
                    else { t.Add(i); t.Add(i + 3); t.Add(i + 1); t.Add(i + 1); t.Add(i + 3); t.Add(i + 2); }
                }
                Quad(l, a, new Vector3(-height, hw, 0f).normalized);
                Quad(a, r, new Vector3(height, hw, 0f).normalized);
                Quad(r, l, Vector3.down);
                mesh = Finish(v, n, uv, t);
                mesh.name = key;
                if (!AssetDatabase.IsValidFolder(MeshFolder)) MeshFor(Vector3.one);   // creates the folder
                AssetDatabase.CreateAsset(mesh, path);
            }
            Cache[key] = mesh;
            return mesh;
        }

        private static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
