using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The camera never ends behind scenery (2026-11-23, Axel: the character must be seen the whole time). CameraFollow pulls
    /// in against colliders, but most of the levels' scenery (roofs, beams, house shells, props, trunks) has none: the camera
    /// went behind it and hid the player. Each level builder calls <see cref="Add"/> after baking its NavMesh: every opaque,
    /// static piece of scenery without a collider gets a child "Camara" with one on the CameraBlock layer, which collides with
    /// no layer (the physics matrix) and is in no mask of the player, the enemies, their weapons or the NavMesh (Ground and
    /// Obstacle only). Only the camera's mask (Everything) sees it. Boxes of MetricBox and Unity's cube get a box, other
    /// meshes their own mesh. Left out: foliage and other cut-out or transparent materials, pieces under 1.2 m or flat, LODs past the first, moving pieces
    /// (WindSway, WaterWheel), characters, pickups, parkour obstacles, and pieces inside a solid that already stops the camera.
    /// </summary>
    internal static class CameraBlockers
    {
        public const string LayerName = "CameraBlock";
        public const string ChildName = "Camara";

        /// <summary>Smallest size (m, the largest side of its bounds) of a piece that blocks the camera: a smaller one hides no body.</summary>
        private const float MinSize = 1.2f;

        /// <summary>Flatter pieces (m of height: ash, mats, floors, debris on the ground) never stand between the camera and the body.</summary>
        private const float MinHeight = 0.3f;

        private static readonly Collider[] Buffer = new Collider[16];

        /// <summary>Adds the camera's colliders under <paramref name="root"/>; returns how many, or -1 without the layer.</summary>
        public static int Add(Transform root)
        {
            int layer = LayerMask.NameToLayer(LayerName);
            if (layer < 0) { Debug.LogError($"[CameraBlockers] Falta la capa {LayerName} (Tags and Layers)."); return -1; }
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(layer, i, true);
            Physics.SyncTransforms();
            int added = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!Blocks(r)) continue;
                Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                // (On a child of its own: the piece keeps its layer, so the NavMesh and the lights see it as before)
                var go = new GameObject(ChildName) { layer = layer };
                go.transform.SetParent(r.transform, false);
                if (mesh.name.StartsWith("Caja_") || mesh.name == "Cube")
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                }
                else go.AddComponent<MeshCollider>().sharedMesh = mesh;
                added++;
            }
            Debug.Log($"[CameraBlockers] {root.name}: {added} piezas detienen la cámara.");
            return added;
        }

        private static bool Blocks(MeshRenderer r)
        {
            if (!r.enabled || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return false;
            Bounds b = r.bounds;
            if (Mathf.Max(b.size.x, b.size.y, b.size.z) < MinSize || b.size.y < MinHeight) return false;
            LODGroup lod = r.GetComponentInParent<LODGroup>(true);
            if (lod != null && System.Array.IndexOf(lod.GetLODs()[0].renderers, r) < 0) return false;   // (LOD 0 only)
            if (r.GetComponentInParent<Enemy>(true) != null || r.GetComponentInParent<WeaponPickup>(true) != null ||
                r.GetComponentInParent<Player>(true) != null || r.GetComponentInParent<WindSway>(true) != null ||
                r.GetComponentInParent<WaterWheel>(true) != null ||
                r.GetComponentInParent<ParkourObstacle>(true) != null) return false;   // (its own collider already stops the camera)
            foreach (Collider c in r.GetComponentsInParent<Collider>(true))
                if (!c.isTrigger) return false;
            foreach (Material m in r.sharedMaterials)
                if (m == null || m.renderQueue >= 2450) return false;   // cut-out foliage, water, glass, smoke
            // Inside a solid (the skin of a hidden block, a plank on a wall): that solid already stops the camera
            b.Expand(-0.1f);   // (a skin is exactly its block's size)
            int count = Physics.OverlapBoxNonAlloc(b.center, Vector3.one * 0.01f, Buffer, Quaternion.identity, ~LayerMask.GetMask(LayerName), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Bounds s = Buffer[i].bounds;
                if (s.Contains(b.min) && s.Contains(b.max)) return false;
            }
            return true;
        }
    }
}
