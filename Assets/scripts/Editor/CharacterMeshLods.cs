using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Mesh LODs for the characters' scanned models (2026-12-01, arquitectura.md §7.8 phase 4): the importer generates
    /// lighter versions inside the same mesh (Unity's Mesh LOD), and each SkinnedMeshRenderer picks one by its size on
    /// screen, so a distant body draws a few thousand triangles instead of 50–160 k. The prefabs do not change.
    /// Menu: Tools → Warrior Woke → Generar LOD de Personajes. Safe to run again.
    /// </summary>
    internal static class CharacterMeshLods
    {
        private const string Tag = "[CharacterMeshLods]";

        public static readonly string[] Models =
        {
            "Assets/ThirdParty/Sketchfab/SamuraiCharacter/SamuraiCharacter.fbx",   // the player
            "Assets/ThirdParty/Sketchfab/NinjaRawScan/NinjaRawScan.fbx",           // light warrior, raider
            "Assets/ThirdParty/Sketchfab/CultMember/CultMemberBody.fbx",          // archer
            "Assets/ThirdParty/Sketchfab/NightHunter/NightHunter.fbx",            // heavy archer
            "Assets/ThirdParty/Sketchfab/Samurai_Xiaoyuyao/Samurai.fbx",           // heavy warrior, bosses
        };

        [MenuItem("Tools/Warrior Woke/Generar LOD de Personajes")]
        private static void ApplyMenu() => Apply();

        public static bool Apply()
        {
            foreach (string path in Models)
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) { Debug.LogError($"{Tag} No existe {path}"); return false; }
                if (importer.generateMeshLods) continue;
                importer.generateMeshLods = true;
                importer.SaveAndReimport();
            }
            Debug.Log($"{Tag} Mesh LOD en {Models.Length} modelos de personajes.");
            return Validate();
        }

        /// <summary>Meshes this small have nothing to simplify (a 2-triangle plane keeps one LOD).</summary>
        private const int MinTriangles = 500;

        /// <summary>Every model's meshes (but the tiny ones) carry more than one LOD.</summary>
        public static bool Validate()
        {
            bool ok = true;
            foreach (string path in Models)
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is Mesh mesh && mesh.lodCount < 2 && Triangles(mesh) >= MinTriangles)
                    {
                        Debug.LogError($"{Tag} {path}: la malla {mesh.name} no tiene LOD");
                        ok = false;
                    }
            return ok;
        }

        private static long Triangles(Mesh mesh)
        {
            long count = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) count += mesh.GetIndexCount(s) / 3;
            return count;
        }
    }
}
