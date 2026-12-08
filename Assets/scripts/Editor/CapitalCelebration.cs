using UnityEditor;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// (2026-11-29, Axel: "al llegar a la capital la ciudad no esté destruida y al contrario estén celebrando alcoholizados
    /// su victoria") the capital the night of the old clan's victory: paper lanterns strung across the street, the block
    /// across it dressed as the festival's stage (its wall of sake barrels, lanterns and banners), and the troops of the
    /// street's encounters drinking: sitting on stools at low tables with their bottles, or standing and swaying drunk
    /// (Enemy.Celebrates; the archers on the roofs, the gate's heavy guard and the castle's guards stay sober).
    /// </summary>
    internal static partial class CapitalLevelBuilder
    {
        /// <summary>The street's troops and how each celebrates (the others keep watch).</summary>
        private static readonly (string name, CelebrationPose pose)[] Celebrants =
        {
            ("Ligero_1A", CelebrationPose.Sitting), ("Ligero_1B", CelebrationPose.Sitting), ("Pesado_1", CelebrationPose.Drunk),
            ("Ligero_2A", CelebrationPose.Drunk), ("Ligero_2B", CelebrationPose.Sitting), ("Ligero_2C", CelebrationPose.Sitting),
            ("Pesado_3", CelebrationPose.Drunk), ("Ligero_3", CelebrationPose.Sitting), ("Ligero_3B", CelebrationPose.Drunk),
            ("Ligero_4A", CelebrationPose.Drunk), ("Ligero_4B", CelebrationPose.Sitting),
        };

        /// <summary>Where lanterns are strung across the street (z), between the houses' fronts.</summary>
        private static readonly float[] LanternRows = { 28f, 42f, 56f, 72f, 84f, 94f, 106f };

        /// <summary>Needs WarProps' settlement materials (BuildDressing calls it after WarProps.UseSettlementMaterials).</summary>
        private static void BuildCelebration(Transform root)
        {
            // The settlement's materials with the props' derived ones (paper, red cloth, rope, ceramic) the dressing lacks
            var mats = new System.Collections.Generic.Dictionary<string, Material>(_town);
            foreach (string m in WarProps.Needed)
                if (!mats.ContainsKey(m)) mats[m] = AssetDatabase.LoadAssetAtPath<Material>($"{SettlementMaterials.MaterialFolder}/{m}.mat");
            var party = new GameObject("Celebracion").transform;
            party.SetParent(root, false);
            var rng = new System.Random(2915);
            float R() => (float)rng.NextDouble();
            float front = HouseX - HouseWidth * 0.5f;

            // The troops: their pose, and their stool, table and bottles
            Transform encounters = root.Find("Encuentros");
            int n = 0;
            foreach ((string name, CelebrationPose pose) in Celebrants)
            {
                Transform t = encounters != null ? encounters.Find(name) : null;
                Enemy enemy = t != null ? t.GetComponent<Enemy>() : null;
                if (enemy == null) { Debug.LogError($"{Tag} Falta {name} para la celebración."); continue; }
                enemy.Celebrates = pose;
                EditorUtility.SetDirty(enemy);
                Vector3 at = t.position, fwd = t.forward, right = t.right;
                float yaw = t.eulerAngles.y;
                if (pose == CelebrationPose.Sitting)
                {
                    WarProps.Stool(party, $"Taburete_{n}", at - fwd * 0.18f, yaw + 90f, false);
                    TownDressing.Part(mats, party, $"Mesa_{n}", at + fwd * 0.85f + Vector3.up * 0.2f, new Vector3(1f, 0.06f, 0.6f), "MaderaVieja", Quaternion.Euler(0f, yaw, 0f));
                    foreach (int s in new[] { -1, 1 })
                        TownDressing.Part(mats, party, $"Mesa_{n}_Pata_{s}", at + fwd * 0.85f + right * (s * 0.4f) + Vector3.up * 0.09f, new Vector3(0.08f, 0.18f, 0.5f), "MaderaVieja", Quaternion.Euler(0f, yaw, 0f));
                    WarProps.Tokkuri(party, $"Botella_{n}", at + fwd * 0.85f + right * 0.2f + Vector3.up * 0.23f, R() * 360f);
                    TownDressing.Part(mats, party, $"Copa_{n}", at + fwd * 0.75f - right * 0.2f + Vector3.up * 0.25f, new Vector3(0.07f, 0.04f, 0.07f), "Ceramica");
                }
                else
                {
                    WarProps.SakeJar(party, $"Tinaja_{n}", at + right * 0.8f + fwd * 0.3f, R() * 360f, false);
                    WarProps.Tokkuri(party, $"Botella_{n}", at - right * 0.6f + fwd * 0.5f, R() * 360f);
                }
                n++;
            }

            // Lanterns strung across the street, a warm light under every other string
            int lights = 0;
            foreach (float z in LanternRows)
            {
                float y = HouseHeight - 0.4f;
                TownDressing.Part(mats, party, $"Cuerda_Farolillos_{z:0}", new Vector3(OriginX, y + 0.35f, z), new Vector3(2f * front, 0.03f, 0.03f), "Cuerda");
                for (float x = -front + 1f; x <= front - 0.9f; x += 1.6f)
                    WarProps.PaperLantern(party, $"Farolillo_{z:0}_{x:0.0}", new Vector3(OriginX + x, y - 0.25f + Mathf.Cos(x * 0.45f) * 0.12f, z), R() * 30f, false);
                if (lights++ % 2 != 0) continue;
                var lamp = new GameObject($"Luz_Farolillos_{z:0}").AddComponent<Light>();
                lamp.transform.SetParent(party, false);
                lamp.transform.position = new Vector3(OriginX, y - 0.6f, z);
                lamp.type = LightType.Point;
                lamp.range = 9f;
                lamp.intensity = 1.6f;
                lamp.color = new Color(1f, 0.62f, 0.38f);
                lamp.shadows = LightShadows.None;
            }

            // The festival's stage across the street (the block the climb goes over): its wood, beams, a row of lanterns,
            // two banners, and the wall of sake barrels (kazaridaru) stacked at its foot
            Transform stage = root.Find("Parkour/Barricada");
            if (stage == null) { Debug.LogError($"{Tag} Falta Parkour/Barricada."); return; }
            TownDressing.Skin(_town, stage, "MaderaVieja");
            float face = BarricadeZ0 - 0.02f;
            foreach (float y in new[] { 2.1f, 4.2f })
                TownDressing.Part(mats, party, $"Escenario_Viga_{y:0.0}", new Vector3(OriginX, y, face - 0.1f), new Vector3(2f * front, 0.25f, 0.2f), "Vigas");
            for (float x = -front + 0.6f; x <= front - 0.5f; x += 1.2f)
                WarProps.PaperLantern(party, $"Escenario_Farolillo_{x:0.0}", new Vector3(OriginX + x, 5.1f, face - 0.35f), 0f, false);
            foreach (int s in new[] { -1, 1 })
                WarProps.Banner(party, $"Escenario_Estandarte_{s}", new Vector3(OriginX + s * (front - 0.8f), 0f, face - 0.6f), 90f, "TelaRoja", false);
            int barrels = 0;
            for (int row = 0; row < 3; row++)
            {
                float width = 2f * front - 1.6f - row * 1.2f;
                for (float x = -width * 0.5f; x <= width * 0.5f + 0.01f; x += 0.6f)
                {
                    WarProps.Barrel(party, $"Barril_Sake_{row}_{x:0.0}", new Vector3(OriginX + x, row * 0.76f, face - 0.32f), 22.5f, false);
                    TownDressing.Part(mats, party, $"Barril_Sake_{row}_{x:0.0}_Etiqueta", new Vector3(OriginX + x, row * 0.76f + 0.38f, face - 0.6f), new Vector3(0.36f, 0.42f, 0.01f),
                                      (barrels++ % 3) == 0 ? "TelaRoja" : "Papel");
                }
            }
            // The barrels are solid (one box behind their fronts, kept off the camera's and the climb's way)
            var solid = new GameObject("Barriles_Sake_Solido");
            solid.transform.SetParent(party, false);
            solid.transform.position = new Vector3(OriginX, 1.15f, face - 0.32f);
            solid.AddComponent<BoxCollider>().size = new Vector3(2f * front - 1.4f, 2.3f, 0.6f);
            Debug.Log($"{Tag} Celebración: {n} soldados festejando, {barrels} barriles de sake, {LanternRows.Length} cuerdas de farolillos.");
        }
    }
}
