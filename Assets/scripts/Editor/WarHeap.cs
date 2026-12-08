using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    internal static partial class WarProps
    {
        /// <summary>
        /// (2026-11-28, Axel: "las barricadas de guerra parecen troncos, figuras perfectas con llamas flotantes encima: pon en
        /// su lugar cajas, ropa, piedras y armas o indicadores de batalla") a barricade heaped up by the defenders from what
        /// they had: stones and rubble at its foot, big crates and chests stacked over them, barrels and rice bales in the
        /// gaps, an overturned cart, cloth and banners thrown over it, spears and swords stuck in it, helmets and armour
        /// fallen at its foot. It covers <paramref name="block"/>, the hidden solid that stops the player, from end to end and
        /// up to its top, so nothing invisible blocks the way. Seen only (no colliders); call <see cref="UseSettlementMaterials"/> first.
        /// </summary>
        public static void Heap(Transform block, int seed, float front)
        {
            if (block == null || _m == null) return;
            block.GetComponent<MeshRenderer>().enabled = false;
            // Hidden, the bake (render meshes) no longer sees it: a volume keeps it out of the NavMesh, as the block was
            var keepOut = block.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>();
            keepOut.center = Vector3.zero;
            keepOut.size = Vector3.one;
            keepOut.area = UnityEngine.AI.NavMesh.GetAreaFromName("Not Walkable");

            Vector3 size = block.lossyScale, c = block.position;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z, thick = alongX ? size.z : size.x, height = size.y;
            Vector3 along = alongX ? Vector3.right : Vector3.forward, across = alongX ? Vector3.forward : Vector3.right;
            Vector3 foot = c - Vector3.up * height * 0.5f;
            Quaternion frame = Quaternion.LookRotation(across, Vector3.up);
            var rng = new System.Random(seed * 7919 + 13);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float Q(float v, float step) => Mathf.Max(step, Mathf.Round(v / step) * step);   // one mesh per size (MetricBox)
            var g = new GameObject(block.name + "_Aspecto").transform;
            g.SetParent(block.parent, false);
            int n = 0;
            GameObject Box(string name, Vector3 at, Vector3 s, string mat, Quaternion rot)
            {
                GameObject go = MetricBox.Create(g, $"{name}_{n++}", at, s, rot, _m[mat], "Default", false);
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < 0.9f) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
            Quaternion Yaw(float deg) => frame * Quaternion.Euler(0f, deg, 0f);

            // 1. The foot: stones and rubble, in two rows, a third of the height
            for (int row = -1; row <= 1; row += 2)
                for (float t = -length * 0.5f + 0.5f; t < length * 0.5f; t += R(0.9f, 1.4f))
                {
                    float h = Q(R(0.7f, 1.2f), 0.1f);
                    Box(row < 0 || n % 3 != 0 ? "Piedra" : "Escombro", foot + along * t + across * (row * thick * 0.25f + R(-0.15f, 0.15f)) + Vector3.up * h * 0.45f,
                        new Vector3(Q(R(0.9f, 1.4f), 0.1f), h, Q(thick * 0.5f + R(0f, 0.3f), 0.1f)), n % 4 == 0 ? "Escombros" : "Piedra",
                        Yaw(R(-15f, 15f)) * Quaternion.Euler(R(-8f, 8f), 0f, R(-10f, 10f)));
                }
            float floor = 1.0f;

            // 2. The crates and chests stacked over the stones, layer on layer up to the top, each a little askew
            while (floor < height - 0.3f)
            {
                for (int row = -1; row <= 1; row += 2)
                {
                    float t = -length * 0.5f + R(0f, 0.3f);
                    while (t < length * 0.5f - 0.2f)
                    {
                        float w = Q(R(0.7f, 1.4f), 0.1f), h = Mathf.Min(Q(R(0.6f, 1.1f), 0.1f), height - floor + 0.25f);
                        if (h < 0.3f) break;
                        float mid = t + w * 0.5f;
                        // the top is ragged: some places stop a layer lower (the other row closes the gap behind)
                        if (floor > height * 0.55f && rng.NextDouble() < 0.22) { t += w + R(0f, 0.1f); continue; }
                        Vector3 at = foot + along * mid + across * (row * thick * 0.25f + row * R(-0.05f, 0.3f)) + Vector3.up * (floor + h * 0.5f - 0.05f + R(-0.12f, 0.1f));
                        Quaternion rot = Yaw(R(-20f, 20f)) * Quaternion.Euler(R(-6f, 6f), 0f, R(-9f, 9f));
                        double kind = rng.NextDouble();
                        if (kind < 0.62)
                        {
                            string wood = kind < 0.12 ? "Carbon" : "MaderaVieja";
                            Box("Caja", at, new Vector3(w, h, Q(thick * 0.5f, 0.1f)), wood, rot);
                            Box("Fleje", at + Vector3.up * h * 0.3f, new Vector3(w + 0.03f, 0.07f, Q(thick * 0.5f, 0.1f) + 0.03f), "Vigas", rot);
                            Box("Fleje", at - Vector3.up * h * 0.3f, new Vector3(w + 0.03f, 0.07f, Q(thick * 0.5f, 0.1f) + 0.03f), "Vigas", rot);
                        }
                        else if (kind < 0.8)
                        {
                            // rice bales piled in the gap, and the box that keeps the heap whole behind them
                            Box("Relleno", at, new Vector3(w, h, Q(thick * 0.45f, 0.1f)), "Escombros", rot);
                            for (int k = 0; k < 2; k++)
                                RiceBale(g, $"Fardo_{n++}", at + across * (row * thick * 0.24f) + along * ((k - 0.5f) * w * 0.45f) - Vector3.up * (h * 0.5f - 0.02f) + Vector3.up * k * 0.38f,
                                         Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg + R(-10f, 10f), k == 0 && rng.NextDouble() < 0.4);
                        }
                        else
                        {
                            // a chest of drawers or a door laid across, dark lacquer
                            Box("Arcon", at, new Vector3(w, h, Q(thick * 0.5f, 0.1f)), rng.NextDouble() < 0.5 ? "Laca" : "Interior", rot);
                            Box("Arcon_Herraje", at + across * (row * thick * 0.26f), new Vector3(0.12f, 0.12f, 0.02f), "Hierro", rot);
                        }
                        t += w + R(0f, 0.08f);
                    }
                }
                floor += 0.85f;
            }

            // 3. Barrels stood on the top and against the face it is met from; crates tumbled off it at its foot
            Vector3 face = foot + across * (front * (thick * 0.5f + 0.4f));
            for (int k = 0; k < Mathf.Max(3, (int)(length / 1.8f)); k++)
            {
                float s = Q(R(0.6f, 1.0f), 0.1f);
                Vector3 at = face + along * R(-length * 0.48f, length * 0.48f) + across * front * R(-0.2f, 0.9f) + Vector3.up * (s * 0.4f);
                Quaternion rot = Yaw(R(0f, 360f)) * Quaternion.Euler(R(-25f, 25f), 0f, R(-30f, 30f));
                Box(k % 3 == 0 ? "Caja_Rota" : "Caja_Caida", at, new Vector3(s, s * 0.8f, s * 0.9f), k % 4 == 0 ? "Carbon" : "MaderaVieja", rot);
                if (k % 2 == 0) Box("Piedra_Caida", face + along * R(-length * 0.48f, length * 0.48f) + across * front * R(0f, 0.7f) + Vector3.up * 0.2f,
                                    new Vector3(Q(R(0.4f, 0.8f), 0.1f), 0.4f, Q(R(0.4f, 0.7f), 0.1f)), "Piedra", Yaw(R(0f, 360f)) * Quaternion.Euler(R(-15f, 15f), 0f, R(-15f, 15f)));
            }
            for (int k = 0; k < Mathf.Max(2, (int)(length / 4f)); k++)
                Barrel(g, $"Barril_{n++}", face + along * R(-length * 0.45f, length * 0.45f), R(0f, 360f), rng.NextDouble() < 0.5);
            for (int k = 0; k < Mathf.Max(1, (int)(length / 6f)); k++)
                Barrel(g, $"Barril_Cima_{n++}", foot + along * R(-length * 0.4f, length * 0.4f) + Vector3.up * (height - 0.05f), R(0f, 360f), false);

            // 4. Cloth thrown over it: robes and curtains hanging down both faces, torn
            string[] cloth = { "TelaRoja", "Paja", "Papel", "TelaRoja", "Tatami" };
            for (float t = -length * 0.5f + R(0.5f, 1.5f); t < length * 0.5f - 0.5f; t += R(1.6f, 3f))
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rng.NextDouble() < 0.35) continue;
                    float drop = Q(R(0.8f, Mathf.Min(2.2f, height * 0.6f)), 0.1f);
                    string mat = cloth[rng.Next(cloth.Length)];
                    Vector3 top = foot + along * t + across * (side * (thick * 0.5f + 0.06f)) + Vector3.up * (height + 0.02f);
                    Box("Tela_Cima", top - across * side * 0.3f, new Vector3(Q(R(0.6f, 1.1f), 0.1f), 0.03f, 0.6f), mat, Yaw(R(-12f, 12f)));
                    Box("Tela", top - Vector3.up * drop * 0.5f, new Vector3(Q(R(0.6f, 1.1f), 0.1f), drop, 0.03f), mat, Yaw(R(-8f, 8f)) * Quaternion.Euler(side * R(2f, 8f), 0f, R(-5f, 5f)));
                }

            // 5. Weapons: spears driven into it and leaning out, swords stuck in it, a torn banner of the clan on top
            for (float t = -length * 0.5f + R(0.3f, 1f); t < length * 0.5f; t += R(0.8f, 1.6f))
            {
                int side = rng.NextDouble() < 0.5 ? -1 : 1;
                float len = Q(R(2.2f, 3f), 0.2f), lean = R(28f, 50f) * side;
                Quaternion rot = Quaternion.AngleAxis(lean, along) * Quaternion.AngleAxis(R(-10f, 10f), across);
                Vector3 root = foot + along * t + Vector3.up * R(height * 0.35f, height * 0.85f);
                Vector3 mid = root + rot * Vector3.up * (len * 0.5f);
                Box("Lanza", mid, new Vector3(0.05f, len, 0.05f), "Vigas", rot);
                Box("Lanza_Punta", root + rot * Vector3.up * (len + 0.15f), new Vector3(0.05f, 0.3f, 0.02f), "Hierro", rot);
            }
            for (int k = 0; k < Mathf.Max(2, (int)(length / 3f)); k++)
            {
                Vector3 at = foot + along * R(-length * 0.45f, length * 0.45f) + Vector3.up * (height + 0.35f);
                Quaternion rot = Yaw(R(0f, 180f)) * Quaternion.Euler(R(-20f, 20f), 0f, R(-20f, 20f));
                Box("Katana_Hoja", at, new Vector3(0.03f, 0.85f, 0.008f), "Hierro", rot);
                Box("Katana_Tsuba", at + rot * Vector3.up * 0.44f, new Vector3(0.08f, 0.02f, 0.08f), "Dorado", rot);
                Box("Katana_Tsuka", at + rot * Vector3.up * 0.58f, new Vector3(0.035f, 0.26f, 0.035f), "Laca", rot);
            }
            Banner(g, $"Estandarte_{n++}", foot + along * R(-length * 0.3f, length * 0.3f) + Vector3.up * (height - 0.3f), R(0f, 360f), rng.NextDouble() < 0.5 ? "TelaRoja" : "Tela", true, R(-14f, 14f));

            // 6. The battle at its foot: helmets, armour, arrows in the boxes, a broken cart thrown against it
            for (int k = 0; k < Mathf.Max(2, (int)(length / 4f)); k++)
            {
                Vector3 at = face + along * R(-length * 0.45f, length * 0.45f) + across * front * R(0.3f, 1.4f);
                if (k % 2 == 0) Helmet(g, $"Casco_{n++}", at, R(0f, 360f), R(-30f, 30f));
                else Armor(g, $"Armadura_{n++}", at, R(0f, 360f));
            }
            for (int k = 0; k < Mathf.Max(4, (int)(length * 0.8f)); k++)
            {
                Vector3 surface = foot + along * R(-length * 0.45f, length * 0.45f) + across * (front * thick * 0.5f) + Vector3.up * R(1.2f, height - 0.3f);
                Arrow(g, $"Flecha_{n++}", surface, -across * front + new Vector3(R(-0.3f, 0.3f), R(-0.4f, -0.1f), 0f));
            }
            if (length > 5f)
                CartWreck(g, $"Carro_{n++}", face + across * front * 1.2f + along * R(-length * 0.25f, length * 0.25f), R(0f, 360f));
        }
    }
}
