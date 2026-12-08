using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Merges a level's still scenery into a few large meshes (2026-11-29). The levels are built from thousands of small
    /// pieces (MetricBox planks, tiles and beams of 12 triangles): Asentamiento had 10 171 renderers, ~17 000 draw calls
    /// with the depth prepass and the four shadow cascades, and the CPU, not the GPU, set the frame time. Each group of
    /// pieces that share a material, a shadow mode and a layer inside one cell of <see cref="CellSize"/> metres becomes one
    /// renderer, so what is off screen is still culled by cell.
    /// The pieces keep their GameObjects and colliders (physics, NavMesh, camera blockers and tests are unchanged); their
    /// MeshRenderer is only switched off and they leave static batching. The merged meshes are saved in one asset per level
    /// (sub-assets of the file the builder names, under <see cref="MeshFolder"/>, kept in Git LFS), not inside the scene:
    /// inside it they added ~26 MB of YAML to Asentamiento.unity on every rebuild.
    /// A builder calls <see cref="Merge"/> last, after its NavMesh and CameraBlockers, before saving the scene.
    /// Left out: anything under a script (obstacles, StateGroup, enemies, pickups, moving pieces), LOD groups, transparent
    /// or multi-material renderers and pieces not marked for static batching.
    /// </summary>
    internal static class SceneryMerger
    {
        public const string GroupName = "Escenario_Combinado";

        /// <summary>Folder of the merged-mesh assets, one per level (Git LFS in .gitattributes).</summary>
        public const string MeshFolder = "Assets/Data/Scenery";

        /// <summary>Side (m) of the square cells the merged meshes are split into, so the camera still culls them.</summary>
        public const float CellSize = 24f;

        /// <summary>Render queues from here on are cut-out foliage, water, glass and smoke: drawn on their own.</summary>
        private const int FirstSortedQueue = 2450;

        /// <summary>16-bit indices (cheaper, and all a mobile GPU always supports) up to this many vertices.</summary>
        private const int MaxShortIndexVertices = 65535;

        /// <summary>What a merge did.</summary>
        public readonly struct Result
        {
            public readonly int Pieces, Meshes, Skipped;
            public Result(int pieces, int meshes, int skipped) { Pieces = pieces; Meshes = meshes; Skipped = skipped; }
            public override string ToString() => $"{Pieces} piezas en {Meshes} mallas ({Skipped} se dibujan solas)";
        }

        private readonly struct GroupKey : System.IEquatable<GroupKey>
        {
            private readonly Material _material;
            private readonly ShadowCastingMode _shadows;
            private readonly bool _receives;
            private readonly int _layer, _cellX, _cellZ;

            public GroupKey(MeshRenderer r)
            {
                _material = r.sharedMaterial;
                _shadows = r.shadowCastingMode;
                _receives = r.receiveShadows;
                _layer = r.gameObject.layer;
                Vector3 c = r.bounds.center;
                _cellX = Mathf.FloorToInt(c.x / CellSize);
                _cellZ = Mathf.FloorToInt(c.z / CellSize);
            }

            public string Name => $"{_material.name}_{_cellX}_{_cellZ}{(_shadows == ShadowCastingMode.Off ? "_SinSombra" : "")}";

            public bool Equals(GroupKey o) => _material == o._material && _shadows == o._shadows && _receives == o._receives &&
                                              _layer == o._layer && _cellX == o._cellX && _cellZ == o._cellZ;
            public override bool Equals(object obj) => obj is GroupKey k && Equals(k);
            public override int GetHashCode() => System.HashCode.Combine(_material, _shadows, _receives, _layer, _cellX, _cellZ);
        }

        /// <summary>
        /// Merges the still scenery under <paramref name="root"/> (see the class) and saves the merged meshes as the
        /// asset <paramref name="meshAssetName"/> (a file name in <see cref="MeshFolder"/>, replaced on every build).
        /// Once per build: a second merge would find the pieces already switched off, so it does nothing.
        /// </summary>
        public static Result Merge(Transform root, string meshAssetName)
        {
            if (root.Find(GroupName) != null)
            {
                Debug.LogError($"[SceneryMerger] {root.name} ya está combinado: reconstruye el nivel para combinarlo de nuevo.");
                return default;
            }

            var groups = new Dictionary<GroupKey, List<MeshRenderer>>();
            int skipped = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                if (!IsMergeable(r, root)) { skipped++; continue; }
                var key = new GroupKey(r);
                if (!groups.TryGetValue(key, out List<MeshRenderer> list)) groups[key] = list = new List<MeshRenderer>();
                list.Add(r);
            }

            var holder = new GameObject(GroupName).transform;
            holder.SetParent(root, false);
            holder.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // the merged vertices are in world space
            int pieces = 0;
            var meshes = new List<Mesh>();
            foreach (KeyValuePair<GroupKey, List<MeshRenderer>> group in groups)
            {
                if (group.Value.Count < 2) { skipped++; continue; }   // (one piece gains nothing)
                meshes.Add(CreateMerged(holder, group.Key.Name, group.Value));
                pieces += group.Value.Count;
            }
            SaveMeshes(meshes, $"{MeshFolder}/{meshAssetName}");
            return new Result(pieces, meshes.Count, skipped);
        }

        /// <summary>
        /// Writes the merged meshes to <paramref name="path"/> (the first as the main asset, the rest as its sub-assets),
        /// replacing the previous build's file. Called before the scene is saved, so its MeshFilters reference the asset.
        /// </summary>
        private static void SaveMeshes(List<Mesh> meshes, string path)
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder))
            {
                int slash = MeshFolder.LastIndexOf('/');
                AssetDatabase.CreateFolder(MeshFolder.Substring(0, slash), MeshFolder.Substring(slash + 1));
            }
            if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
            if (meshes.Count == 0) return;

            AssetDatabase.CreateAsset(meshes[0], path);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Whether <paramref name="r"/> is seen: switched on, or switched off by a merge (drawn by its merged mesh). A merged
        /// piece is the only switched-off renderer that left static batching; an invisible wall keeps the flag.
        /// </summary>
        public static bool IsDrawn(Renderer r) =>
            r.enabled || !GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic) &&
                         r.transform.root.Find(GroupName) != null;

        /// <summary>A renderer that never moves, hides or changes, drawn opaque with one material.</summary>
        private static bool IsMergeable(MeshRenderer r, Transform root)
        {
            if (!GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic)) return false;
            if (r.sharedMaterials.Length != 1 || r.sharedMaterial == null || r.sharedMaterial.renderQueue >= FirstSortedQueue) return false;
            if (!r.TryGetComponent(out MeshFilter filter)) return false;   // (no ?. on a UnityEngine.Object: it skips Unity's null check)
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || mesh.subMeshCount != 1) return false;
            if (r.GetComponentInParent<LODGroup>(true) != null) return false;
            // Under a script (the root's own NavMeshSurface aside): something may move, hide, light or swap it at run time
            for (Transform t = r.transform; t != null && t != root; t = t.parent)
                foreach (MonoBehaviour behaviour in t.GetComponents<MonoBehaviour>())
                    if (behaviour != null) return false;
            return true;
        }

        private static Mesh CreateMerged(Transform holder, string name, List<MeshRenderer> pieces)
        {
            var parts = new CombineInstance[pieces.Count];
            int vertices = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                Mesh mesh = pieces[i].GetComponent<MeshFilter>().sharedMesh;
                parts[i] = new CombineInstance { mesh = mesh, transform = pieces[i].transform.localToWorldMatrix };
                vertices += mesh.vertexCount;
            }
            var merged = new Mesh
            {
                name = name,
                indexFormat = vertices > MaxShortIndexVertices ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            merged.CombineMeshes(parts, true, true);
            merged.RecalculateBounds();

            MeshRenderer first = pieces[0];
            var go = new GameObject(name) { layer = first.gameObject.layer };
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = merged;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = first.sharedMaterial;
            renderer.shadowCastingMode = first.shadowCastingMode;
            renderer.receiveShadows = first.receiveShadows;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            foreach (MeshRenderer piece in pieces)
            {
                piece.enabled = false;   // drawn by the merged mesh; the piece stays for its collider and the tools
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(piece.gameObject);
                GameObjectUtility.SetStaticEditorFlags(piece.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
            }
            return merged;
        }
    }
}
