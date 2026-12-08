using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The boss arenas' doors (2026-11-28, Axel: "al eliminar al jefe la puerta desaparece, eso no tiene sentido"): each
    /// door is a SlidingDoor that slides beside its doorway instead of being shown and hidden. Left out of the NavMesh
    /// (the doorway is baked open) and not static (a static batch would not move).
    /// </summary>
    internal static class ArenaDoors
    {
        /// <summary>Makes <paramref name="door"/> slide <paramref name="openOffset"/> (local) to open.</summary>
        public static SlidingDoor Make(GameObject door, Vector3 openOffset, bool startOpen)
        {
            door.SetActive(true);
            var sliding = door.AddComponent<SlidingDoor>();
            sliding.OpenOffset = openOffset;
            sliding.StartOpen = startOpen;
            door.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            return sliding;
        }

        /// <summary>Clears the static flags of every sliding door and its dressing (call after the dressing, before the bake).</summary>
        public static void Unfreeze(Transform root)
        {
            foreach (SlidingDoor door in root.GetComponentsInChildren<SlidingDoor>(true))
                foreach (Transform t in door.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    t.gameObject.isStatic = false;
                }
        }
    }
}
