using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The aftermath props of a raid (2026-11-20, Axel's list: torn clan banners, military tents and curtains, helmets and
    /// broken armour, straw sandals, war hats, war fans, wrecked supply carts, crates and barrels, rice bales spilled, sake
    /// jars, paper and oil lanterns, cut ropes, a damaged wooden horse, pottery shards, scrolls and military maps, arrows
    /// stuck in walls and trees, campfire remains, masks and ceremonial objects). Built from metric boxes (MetricBox, fixed
    /// sizes) with the settlement's materials, as scenery: no colliders, Default layer, out of the NavMesh. No weapon lies
    /// on the ground: the arrows are only stuck in walls and trees. AsentamientoLevelBuilder and CamposLevelBuilder place
    /// them, each where the story of its place asks.
    /// </summary>
    internal static partial class WarProps
    {
        /// <summary>The materials the props use (the settlement creates the derived ones: Papel, Arroz, Paja...).</summary>
        public static readonly string[] Needed =
        {
            "MaderaVieja", "Carbon", "Vigas", "Tela", "TelaRoja", "Yeso", "Escombros", "Ceniza", "Tejas", "Piedra", "Interior",
            "Papel", "Arroz", "Paja", "Cuerda", "Laca", "LacaRoja", "Hierro", "Ceramica", "Dorado", "Mapa", "Tinta", "Tatami",
        };

        private static Dictionary<string, Material> _m;

        /// <summary>Uses <paramref name="mats"/> (the settlement's, with the derived ones already in it).</summary>
        public static void Use(Dictionary<string, Material> mats) => _m = mats;

        /// <summary>Loads the settlement's material assets (for another level's builder). False if one is missing.</summary>
        public static bool UseSettlementMaterials()
        {
            var mats = new Dictionary<string, Material>();
            foreach (string n in Needed)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{SettlementMaterials.MaterialFolder}/{n}.mat");
                if (m == null) { Debug.LogError($"[Utileria] Falta {n}.mat: construye el asentamiento primero."); return false; }
                mats[n] = m;
            }
            _m = mats;
            return true;
        }

        // ─── Pieces ──────────────────────────────────────────────────────────────────

        private static Transform Group(Transform parent, string name, Vector3 at, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(at, rotation);
            return t;
        }

        /// <summary>A box of the group <paramref name="g"/>, at <paramref name="local"/> in its frame.</summary>
        private static GameObject P(Transform g, string name, Vector3 local, Vector3 size, string mat, Quaternion? rotation = null)
        {
            GameObject go = MetricBox.Create(g, name, g.TransformPoint(local), size, g.rotation * (rotation ?? Quaternion.identity), _m[mat], "Default", false);
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 0.9f) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        /// <summary>An octagonal prism (two boxes, one turned 45°) about the local y of <paramref name="rotation"/>.</summary>
        private static void Oct(Transform g, string name, Vector3 local, float diameter, float height, string mat, Quaternion? rotation = null)
        {
            Quaternion r = rotation ?? Quaternion.identity;
            P(g, name, local, new Vector3(diameter, height, diameter), mat, r);
            P(g, name + "_45", local, new Vector3(diameter, height, diameter), mat, r * E(0f, 45f, 0f));
        }

        // ─── War ─────────────────────────────────────────────────────────────────────

        /// <summary>An arrow stuck where it hit: <paramref name="surface"/> on a wall or a trunk, flying along <paramref name="direction"/>.</summary>
        public static void Arrow(Transform parent, string name, Vector3 surface, Vector3 direction)
        {
            Vector3 d = direction.normalized;
            Transform g = Group(parent, name, surface + d * 0.1f, Quaternion.LookRotation(d, Vector3.up));
            P(g, "Asta", new Vector3(0f, 0f, -0.4f), new Vector3(0.022f, 0.022f, 0.8f), "Vigas");
            P(g, "Pluma_A", new Vector3(0f, 0f, -0.72f), new Vector3(0.004f, 0.06f, 0.13f), "Papel");
            P(g, "Pluma_B", new Vector3(0f, 0f, -0.72f), new Vector3(0.06f, 0.004f, 0.13f), "Papel");
        }

        /// <summary>
        /// An arrow stuck in the trunk of <paramref name="tree"/> (a forest tree: trunk 0.4 m of radius at scale 1), at
        /// <paramref name="height"/> over its foot, on the side it came from, flying along <paramref name="direction"/>.
        /// </summary>
        public static void ArrowInTree(Transform parent, string name, GameObject tree, float height, Vector3 direction)
        {
            Vector3 d = new Vector3(direction.x, 0f, direction.z).normalized;
            if (d == Vector3.zero) d = Vector3.forward;
            float radius = 0.3f * tree.transform.localScale.x;   // a little under the collider: the bark's mesh is narrower
            Arrow(parent, name, tree.transform.position + Vector3.up * height - d * radius, d + Vector3.down * 0.12f);
        }

        /// <summary>A helmet (kabuto) dropped on the ground: its bowl, its neck guard and its golden crest.</summary>
        public static void Helmet(Transform parent, string name, Vector3 at, float yaw, float tilt)
        {
            Transform g = Group(parent, name, at + Vector3.up * 0.04f, E(tilt, yaw, tilt * 0.4f));
            Oct(g, "Cuenco", new Vector3(0f, 0.12f, 0f), 0.3f, 0.18f, "Laca");
            Oct(g, "Cima", new Vector3(0f, 0.23f, 0f), 0.18f, 0.06f, "Laca");
            P(g, "Nuca", new Vector3(0f, 0.06f, -0.17f), new Vector3(0.42f, 0.16f, 0.04f), "Laca", E(-25f, 0f, 0f));
            P(g, "Nuca_I", new Vector3(-0.2f, 0.06f, -0.02f), new Vector3(0.04f, 0.16f, 0.32f), "Laca", E(0f, 0f, -25f));
            P(g, "Nuca_D", new Vector3(0.2f, 0.06f, -0.02f), new Vector3(0.04f, 0.16f, 0.32f), "Laca", E(0f, 0f, 25f));
            P(g, "Visera", new Vector3(0f, 0.12f, 0.17f), new Vector3(0.3f, 0.02f, 0.1f), "Laca", E(-15f, 0f, 0f));
            P(g, "Cresta_I", new Vector3(-0.05f, 0.27f, 0.16f), new Vector3(0.02f, 0.18f, 0.03f), "Dorado", E(0f, 0f, 25f));
            P(g, "Cresta_D", new Vector3(0.05f, 0.27f, 0.16f), new Vector3(0.02f, 0.18f, 0.03f), "Dorado", E(0f, 0f, -25f));
        }

        /// <summary>Broken armour on the ground: a chest plate (do) cut from its lacing, a shoulder guard and loose plates.</summary>
        public static void Armor(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Do", new Vector3(0f, 0.05f, 0f), new Vector3(0.36f, 0.03f, 0.45f), "Laca");
            P(g, "Do_I", new Vector3(-0.25f, 0.1f, 0f), new Vector3(0.18f, 0.03f, 0.45f), "Laca", E(0f, 0f, 35f));
            P(g, "Do_D", new Vector3(0.25f, 0.1f, 0f), new Vector3(0.18f, 0.03f, 0.45f), "Laca", E(0f, 0f, -35f));
            for (int k = 0; k < 3; k++)
                P(g, $"Cordon_{k}", new Vector3(0f, 0.068f, -0.15f + k * 0.15f), new Vector3(0.36f, 0.005f, 0.02f), "TelaRoja");
            for (int k = 0; k < 3; k++)
                P(g, $"Sode_{k}", new Vector3(0.65f, 0.02f + k * 0.02f, 0.05f + k * 0.06f), new Vector3(0.3f, 0.02f, 0.22f), "Laca", E(0f, 8f * k, 0f));
            P(g, "Sode_Cordon", new Vector3(0.65f, 0.075f, 0.1f), new Vector3(0.02f, 0.005f, 0.3f), "TelaRoja");
            for (int k = 0; k < 3; k++)
                P(g, $"Lama_{k}", new Vector3(-0.55f - k * 0.12f, 0.015f, -0.2f + k * 0.22f), new Vector3(0.22f, 0.02f, 0.15f), "Laca", E(0f, 30f * k + 10f, 4f));
        }

        /// <summary>A pair of straw sandals (waraji), one kicked off.</summary>
        public static void Waraji(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Suela_A", new Vector3(-0.08f, 0.01f, 0f), new Vector3(0.1f, 0.02f, 0.25f), "Paja");
            P(g, "Correa_A", new Vector3(-0.08f, 0.025f, 0.06f), new Vector3(0.09f, 0.012f, 0.03f), "Cuerda");
            P(g, "Suela_B", new Vector3(0.15f, 0.01f, 0.12f), new Vector3(0.1f, 0.02f, 0.25f), "Paja", E(0f, 35f, 0f));
            P(g, "Correa_B", new Vector3(0.18f, 0.025f, 0.17f), new Vector3(0.09f, 0.012f, 0.03f), "Cuerda", E(0f, 35f, 0f));
        }

        /// <summary>A war hat (jingasa) dropped, tilted on its brim.</summary>
        public static void Jingasa(Transform parent, string name, Vector3 at, float yaw, float tilt)
        {
            Transform g = Group(parent, name, at + Vector3.up * 0.06f, E(tilt, yaw, 0f));
            Oct(g, "Ala", Vector3.zero, 0.55f, 0.03f, "Laca");
            Oct(g, "Copa", new Vector3(0f, 0.05f, 0f), 0.28f, 0.07f, "Laca");
            Oct(g, "Mon", new Vector3(0f, 0.09f, 0f), 0.09f, 0.01f, "Dorado");
        }

        /// <summary>A war fan (gunsen) dropped open: its ribs, its gilt leaf and its red sun.</summary>
        public static void Gunsen(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            for (int k = 0; k < 7; k++)
            {
                float a = -45f + k * 15f;
                P(g, $"Varilla_{k}", Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.008f, 0.16f), new Vector3(0.015f, 0.006f, 0.32f), "Laca", E(0f, a, 0f));
            }
            for (int k = 0; k < 3; k++)
            {
                float a = -30f + k * 30f;
                P(g, $"Hoja_{k}", Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.013f, 0.22f), new Vector3(0.14f, 0.004f, 0.16f), "Dorado", E(0f, a, 0f));
            }
            Oct(g, "Sol", new Vector3(0f, 0.017f, 0.22f), 0.08f, 0.002f, "TelaRoja");
        }

        /// <summary>A torn clan banner (nobori) on its pole, standing or fallen, its crest on the cloth and a rag on the ground.</summary>
        public static void Banner(Transform parent, string name, Vector3 at, float yaw, string cloth, bool torn, float lean = 0f)
        {
            Transform g = Group(parent, name, at, E(lean, yaw, 0f));
            P(g, "Asta", new Vector3(0f, 1.7f, 0f), new Vector3(0.06f, 3.4f, 0.06f), "Vigas");
            P(g, "Travesano", new Vector3(0f, 3.32f, 0.33f), new Vector3(0.04f, 0.04f, 0.66f), "Vigas");
            float length = torn ? 1.4f : 2.2f;
            P(g, "Tela", new Vector3(0f, 3.3f - length * 0.5f, 0.33f), new Vector3(0.02f, length, 0.6f), cloth);
            Oct(g, "Mon", new Vector3(0.012f, 2.75f, 0.33f), 0.3f, 0.005f, cloth == "TelaRoja" ? "Laca" : "Dorado", E(0f, 0f, 90f));
            if (!torn) return;
            P(g, "Jiron", new Vector3(0f, 3.3f - length - 0.25f, 0.5f), new Vector3(0.02f, 0.6f, 0.22f), cloth, E(14f, 0f, 0f));
            if (lean < 30f)
                Piece(parent, name + "_Trapo", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.6f, 0.01f, 0.5f), new Vector3(0.5f, 0.01f, 0.3f), cloth, E(0f, yaw + 25f, 0f));
        }

        /// <summary>A camp curtain (jinmaku) between two poles, with the clan's crest; torn, its end hangs down.</summary>
        public static void Jinmaku(Transform parent, string name, Vector3 at, float yaw, float length, bool torn)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            for (int s = -1; s <= 1; s += 2)
                P(g, $"Poste_{s}", new Vector3(s * length * 0.5f, 1.1f, 0f), new Vector3(0.06f, 2.2f, 0.06f), "Vigas");
            P(g, "Cuerda", new Vector3(0f, 2.02f, 0f), new Vector3(length, 0.02f, 0.02f), "Cuerda");
            float whole = torn ? length * 0.6f : length;
            P(g, "Tela", new Vector3(-length * 0.5f + whole * 0.5f, 1.3f, 0f), new Vector3(whole, 1.4f, 0.02f), "TelaRoja");
            P(g, "Franja", new Vector3(-length * 0.5f + whole * 0.5f, 1.3f, 0.012f), new Vector3(whole, 0.2f, 0.005f), "Laca");
            Oct(g, "Mon", new Vector3(-length * 0.5f + whole * 0.5f, 1.3f, 0.016f), 0.5f, 0.005f, "Papel", E(90f, 0f, 0f));
            if (!torn) return;
            P(g, "Tela_Rota", new Vector3(length * 0.3f, 1.05f, 0f), new Vector3(length * 0.32f, 1.1f, 0.02f), "TelaRoja", E(0f, 0f, -24f));
            Piece(parent, name + "_Jiron", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(length * 0.35f, 0.01f, 0.5f), new Vector3(0.9f, 0.01f, 0.5f), "TelaRoja", E(0f, yaw - 15f, 0f));
        }

        /// <summary>A military tent: two posts, its ridge and its cloth; collapsed, one side lies on the ground.</summary>
        public static void Tent(Transform parent, string name, Vector3 at, float yaw, bool collapsed)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Poste_A", new Vector3(0f, 0.9f, -1.2f), new Vector3(0.06f, 1.8f, 0.06f), "Vigas");
            if (!collapsed)
            {
                P(g, "Poste_B", new Vector3(0f, 0.9f, 1.2f), new Vector3(0.06f, 1.8f, 0.06f), "Vigas");
                P(g, "Cumbrera", new Vector3(0f, 1.8f, 0f), new Vector3(0.06f, 0.06f, 2.5f), "Vigas");
                for (int s = -1; s <= 1; s += 2)
                    P(g, $"Lona_{s}", new Vector3(s * 0.6f, 1.25f, 0f), new Vector3(1.5f, 0.02f, 2.5f), "Tela", E(0f, 0f, -s * 50f));
                return;
            }
            P(g, "Poste_B_Caido", new Vector3(0.3f, 0.04f, 1.1f), new Vector3(0.06f, 0.06f, 1.8f), "Vigas", E(0f, 70f, 0f));
            P(g, "Cumbrera", new Vector3(0f, 0.95f, -0.05f), new Vector3(0.06f, 0.06f, 2.5f), "Vigas", E(-40f, 0f, 0f));
            P(g, "Lona_Caida", new Vector3(0.9f, 0.03f, 0.2f), new Vector3(1.6f, 0.02f, 2.4f), "Tela", E(0f, 8f, 3f));
            P(g, "Lona_Colgada", new Vector3(-0.45f, 0.7f, -0.4f), new Vector3(1.2f, 0.02f, 1.8f), "Tela", E(-30f, 0f, 55f));
        }

        /// <summary>A camp stool (shogi), fallen or standing.</summary>
        public static void Stool(Transform parent, string name, Vector3 at, float yaw, bool fallen)
        {
            Transform g = Group(parent, name, at + (fallen ? Vector3.up * 0.2f : Vector3.zero), E(fallen ? 0f : 0f, yaw, fallen ? 75f : 0f));
            for (int s = -1; s <= 1; s += 2)
            {
                P(g, $"Pata_{s}_A", new Vector3(0f, 0.25f, s * 0.13f), new Vector3(0.36f, 0.04f, 0.04f), "Laca", E(0f, 0f, 55f));
                P(g, $"Pata_{s}_B", new Vector3(0f, 0.25f, s * 0.13f), new Vector3(0.36f, 0.04f, 0.04f), "Laca", E(0f, 0f, -55f));
            }
            P(g, "Asiento", new Vector3(0f, 0.4f, 0f), new Vector3(0.32f, 0.01f, 0.3f), "Tela");
        }

        /// <summary>The remains of a campfire: its ring of stones, the ash and the charred logs.</summary>
        public static void Campfire(Transform parent, string name, Vector3 at)
        {
            Transform g = Group(parent, name, at, Quaternion.identity);
            Oct(g, "Ceniza", new Vector3(0f, 0.006f, 0f), 0.9f, 0.01f, "Ceniza");
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f;
                P(g, $"Piedra_{k}", Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.06f, 0.5f), new Vector3(0.2f, 0.12f, 0.15f), "Piedra", E(0f, a + 10f, 0f));
            }
            for (int k = 0; k < 3; k++)
                P(g, $"Tronco_{k}", new Vector3(0f, 0.08f, 0f), new Vector3(0.1f, 0.1f, 0.75f), "Carbon", E(12f, k * 60f, 0f));
        }

        // ─── Supplies and loot ───────────────────────────────────────────────────────

        public static void Crate(Transform parent, string name, Vector3 at, float yaw, bool open)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Caja", new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.5f, 0.5f), "MaderaVieja");
            P(g, "Fleje_A", new Vector3(0f, 0.1f, 0f), new Vector3(0.62f, 0.06f, 0.52f), "Vigas");
            P(g, "Fleje_B", new Vector3(0f, 0.4f, 0f), new Vector3(0.62f, 0.06f, 0.52f), "Vigas");
            if (open) P(g, "Tapa", new Vector3(0.42f, 0.22f, 0f), new Vector3(0.6f, 0.04f, 0.5f), "MaderaVieja", E(0f, 0f, 72f));
            else P(g, "Tapa", new Vector3(0f, 0.52f, 0f), new Vector3(0.6f, 0.04f, 0.5f), "MaderaVieja");
        }

        public static void Barrel(Transform parent, string name, Vector3 at, float yaw, bool fallen)
        {
            Transform g = Group(parent, name, at + Vector3.up * (fallen ? 0.28f : 0f), E(0f, yaw, fallen ? 90f : 0f));
            Vector3 c = fallen ? Vector3.zero : new Vector3(0f, 0.375f, 0f);
            Oct(g, "Duelas", c, 0.55f, 0.75f, "MaderaVieja");
            Oct(g, "Aro_A", c + new Vector3(0f, 0.25f, 0f), 0.58f, 0.05f, "Hierro");
            Oct(g, "Aro_B", c - new Vector3(0f, 0.25f, 0f), 0.58f, 0.05f, "Hierro");
        }

        /// <summary>A straw rice bale (tawara); burst, its grain spilled around it.</summary>
        public static void RiceBale(Transform parent, string name, Vector3 at, float yaw, bool burst)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, burst ? 6f : 0f));
            Quaternion lying = E(90f, 0f, 0f);
            Oct(g, "Paja", new Vector3(0f, 0.21f, 0f), 0.42f, 0.7f, "Paja", lying);
            Oct(g, "Cuerda_A", new Vector3(0f, 0.21f, 0.2f), 0.44f, 0.04f, "Cuerda", lying);
            Oct(g, "Cuerda_B", new Vector3(0f, 0.21f, -0.2f), 0.44f, 0.04f, "Cuerda", lying);
            if (!burst) return;
            P(g, "Arroz", new Vector3(0.45f, 0.006f, 0.25f), new Vector3(0.9f, 0.008f, 0.6f), "Arroz", E(0f, 20f, 0f));
            P(g, "Arroz_B", new Vector3(-0.2f, 0.004f, 0.55f), new Vector3(0.5f, 0.006f, 0.4f), "Arroz", E(0f, -35f, 0f));
        }

        /// <summary>A sake jar (kame) with its straw lid; broken, only its foot and the shards are left.</summary>
        public static void SakeJar(Transform parent, string name, Vector3 at, float yaw, bool broken)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            if (broken)
            {
                Oct(g, "Pie", new Vector3(0f, 0.09f, 0f), 0.42f, 0.18f, "Ceramica");
                Shards(parent, name + "_Tiestos", at, yaw, 7);
                return;
            }
            Oct(g, "Cuerpo", new Vector3(0f, 0.25f, 0f), 0.42f, 0.5f, "Ceramica");
            Oct(g, "Hombro", new Vector3(0f, 0.53f, 0f), 0.3f, 0.08f, "Ceramica");
            Oct(g, "Cuello", new Vector3(0f, 0.6f, 0f), 0.16f, 0.1f, "Ceramica");
            Oct(g, "Tapa", new Vector3(0f, 0.66f, 0f), 0.22f, 0.03f, "Paja");
        }

        /// <summary>A small sake bottle (tokkuri), knocked over.</summary>
        public static void Tokkuri(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at + Vector3.up * 0.06f, E(0f, yaw, 90f));
            Oct(g, "Cuerpo", Vector3.zero, 0.12f, 0.16f, "Ceramica");
            Oct(g, "Cuello", new Vector3(0f, 0.11f, 0f), 0.05f, 0.08f, "Ceramica");
        }

        /// <summary>Pottery shards scattered around <paramref name="at"/>.</summary>
        public static void Shards(Transform parent, string name, Vector3 at, float seed, int count)
        {
            var rng = new System.Random(Mathf.RoundToInt(seed * 17f) + count);
            float R() => (float)rng.NextDouble();
            Transform g = Group(parent, name, at, Quaternion.identity);
            for (int k = 0; k < count; k++)
            {
                float a = R() * Mathf.PI * 2f, r = 0.2f + R() * 0.55f;
                P(g, $"Tiesto_{k}", new Vector3(Mathf.Cos(a) * r, 0.012f, Mathf.Sin(a) * r), k % 2 == 0 ? new Vector3(0.14f, 0.02f, 0.1f) : new Vector3(0.09f, 0.02f, 0.07f),
                  "Ceramica", E((R() - 0.5f) * 30f, R() * 360f, (R() - 0.5f) * 30f));
            }
        }

        /// <summary>A paper lantern (chochin), hanging or fallen and crushed.</summary>
        public static void PaperLantern(Transform parent, string name, Vector3 at, float yaw, bool fallen)
        {
            Transform g = Group(parent, name, at + (fallen ? Vector3.up * 0.15f : Vector3.zero), E(0f, yaw, fallen ? 82f : 0f));
            Oct(g, "Papel", Vector3.zero, 0.32f, fallen ? 0.34f : 0.42f, "Papel");
            Oct(g, "Banda", Vector3.zero, 0.33f, 0.08f, "TelaRoja");
            Oct(g, "Aro_A", new Vector3(0f, fallen ? 0.19f : 0.23f, 0f), 0.2f, 0.04f, "Laca");
            Oct(g, "Aro_B", new Vector3(0f, fallen ? -0.19f : -0.23f, 0f), 0.2f, 0.04f, "Laca");
            if (fallen) P(g, "Rasgon", new Vector3(0.165f, 0.02f, 0f), new Vector3(0.005f, 0.14f, 0.12f), "Interior");
            else P(g, "Cuerda", new Vector3(0f, 0.55f, 0f), new Vector3(0.02f, 0.6f, 0.02f), "Cuerda");
        }

        /// <summary>An oil lantern (andon): a lacquered frame with paper panels; fallen, one panel torn out.</summary>
        public static void OilLantern(Transform parent, string name, Vector3 at, float yaw, bool fallen)
        {
            Transform g = Group(parent, name, at + (fallen ? Vector3.up * 0.18f : Vector3.zero), E(0f, yaw, fallen ? 88f : 0f));
            Vector3 c = fallen ? new Vector3(0f, -0.35f, 0f) : Vector3.zero;
            P(g, "Base", c + new Vector3(0f, 0.02f, 0f), new Vector3(0.36f, 0.04f, 0.36f), "Laca");
            for (int k = 0; k < 4; k++)
                P(g, $"Poste_{k}", c + new Vector3(k % 2 == 0 ? -0.15f : 0.15f, 0.38f, k < 2 ? -0.15f : 0.15f), new Vector3(0.03f, 0.75f, 0.03f), "Laca");
            for (int k = 0; k < 4; k++)
            {
                if (fallen && k == 1) continue;
                Quaternion face = E(0f, k * 90f, 0f);
                P(g, $"Panel_{k}", c + face * new Vector3(0f, 0.45f, 0.15f), new Vector3(0.3f, 0.5f, 0.005f), "Papel", face);
            }
        }

        /// <summary>A cut rope lying on the ground in a few bends.</summary>
        public static void Rope(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            Vector3 p = Vector3.zero;
            float a = 0f;
            for (int k = 0; k < 5; k++)
            {
                Quaternion r = E(0f, a, 0f);
                P(g, $"Tramo_{k}", p + r * new Vector3(0f, 0.015f, 0.2f), new Vector3(0.03f, 0.03f, 0.42f), "Cuerda", r);
                p += r * new Vector3(0f, 0f, 0.4f);
                a += k % 2 == 0 ? 35f : -50f;
            }
        }

        /// <summary>A rope hanging cut from <paramref name="top"/>.</summary>
        public static void HangingRope(Transform parent, string name, Vector3 top, float length)
        {
            Transform g = Group(parent, name, top, Quaternion.identity);
            P(g, "Cuerda", new Vector3(0f, -length * 0.5f, 0f), new Vector3(0.03f, length, 0.03f), "Cuerda", E(0f, 0f, 3f));
        }

        /// <summary>A wooden pack horse on its wheeled board (it carried the supplies), knocked over: a leg and its head broken off.</summary>
        public static void WoodenHorse(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at + Vector3.up * 0.32f, E(0f, yaw, 78f));
            P(g, "Tabla", new Vector3(0f, -0.2f, 0f), new Vector3(1.2f, 0.1f, 0.45f), "MaderaVieja");
            for (int k = 0; k < 4; k++)
                Oct(g, $"Rueda_{k}", new Vector3(k % 2 == 0 ? -0.45f : 0.45f, -0.25f, k < 2 ? -0.26f : 0.26f), 0.22f, 0.05f, "Vigas", E(90f, 0f, 0f));
            for (int k = 0; k < 3; k++)
                P(g, $"Pata_{k}", new Vector3(k == 0 ? -0.4f : 0.4f, 0.1f, k == 2 ? 0.13f : -0.13f), new Vector3(0.1f, 0.5f, 0.1f), "MaderaVieja");
            P(g, "Cuerpo", new Vector3(0f, 0.53f, 0f), new Vector3(1f, 0.38f, 0.35f), "MaderaVieja");
            P(g, "Cuello", new Vector3(0.5f, 0.78f, 0f), new Vector3(0.2f, 0.45f, 0.22f), "MaderaVieja", E(0f, 0f, -35f));
            P(g, "Manta", new Vector3(0f, 0.73f, 0f), new Vector3(0.42f, 0.02f, 0.4f), "TelaRoja");
            P(g, "Cola", new Vector3(-0.55f, 0.5f, 0f), new Vector3(0.06f, 0.35f, 0.06f), "Cuerda", E(0f, 0f, 30f));
            Quaternion turn = E(0f, yaw, 0f);
            Piece(parent, name + "_Cabeza", at + turn * new Vector3(0.9f, 0.1f, 0.7f), new Vector3(0.4f, 0.18f, 0.18f), "MaderaVieja", E(0f, yaw + 50f, 10f));
            Piece(parent, name + "_Pata_Rota", at + turn * new Vector3(-0.2f, 0.05f, 0.8f), new Vector3(0.1f, 0.1f, 0.5f), "MaderaVieja", E(0f, yaw - 20f, 0f));
        }

        /// <summary>A wrecked supply cart: its bed fallen on a broken wheel, a wheel lying beside it and a shaft snapped.</summary>
        public static void CartWreck(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            Quaternion bed = E(0f, 0f, -10f);
            P(g, "Plataforma", new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 0.1f, 1.2f), "MaderaVieja", bed);
            for (int s = -1; s <= 1; s += 2)
                P(g, $"Lateral_{s}", new Vector3(0f, 0.75f, s * 0.58f), new Vector3(2.2f, 0.3f, 0.05f), "MaderaVieja", bed);
            Oct(g, "Rueda", new Vector3(0.6f, 0.45f, 0.68f), 0.9f, 0.08f, "Vigas", E(90f, 0f, 0f));
            Oct(g, "Rueda_Rota", new Vector3(-0.4f, 0.04f, 1.5f), 0.9f, 0.08f, "Carbon");
            P(g, "Vara", new Vector3(1.9f, 0.3f, 0.35f), new Vector3(2f, 0.08f, 0.08f), "Vigas", E(0f, 0f, 8f));
            P(g, "Vara_Rota", new Vector3(1.5f, 0.06f, -0.6f), new Vector3(1.1f, 0.08f, 0.08f), "Vigas", E(0f, 25f, 0f));
        }

        // ─── Writing and rites ───────────────────────────────────────────────────────

        /// <summary>A scroll, rolled or open with its written sheet unrolled.</summary>
        public static void Scroll(Transform parent, string name, Vector3 at, float yaw, bool open)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            Quaternion lying = E(90f, 0f, 0f);
            Oct(g, "Rollo", new Vector3(0f, 0.03f, 0f), 0.06f, 0.34f, "Papel", lying);
            Oct(g, "Pomo_A", new Vector3(0f, 0.03f, 0.18f), 0.07f, 0.02f, "Laca", lying);
            Oct(g, "Pomo_B", new Vector3(0f, 0.03f, -0.18f), 0.07f, 0.02f, "Laca", lying);
            if (!open) return;
            P(g, "Hoja", new Vector3(0.28f, 0.003f, 0f), new Vector3(0.5f, 0.004f, 0.3f), "Papel");
            for (int k = 0; k < 4; k++)
                P(g, $"Escritura_{k}", new Vector3(0.12f + k * 0.1f, 0.006f, 0f), new Vector3(0.012f, 0.002f, 0.24f), "Tinta");
        }

        /// <summary>A military map spread out: the land in ink, red marks, stones on its corners.</summary>
        public static void Map(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Hoja", new Vector3(0f, 0.003f, 0f), new Vector3(0.9f, 0.004f, 0.62f), "Mapa");
            (Vector3 p, float a, float l)[] lines =
            {
                (new Vector3(-0.15f, 0.006f, 0.1f), 20f, 0.5f), (new Vector3(0.1f, 0.006f, -0.12f), -35f, 0.45f), (new Vector3(0.25f, 0.006f, 0.15f), 80f, 0.3f),
                (new Vector3(-0.25f, 0.006f, -0.15f), 60f, 0.35f), (new Vector3(0f, 0.006f, 0.02f), 0f, 0.7f),
            };
            for (int k = 0; k < lines.Length; k++)
                P(g, $"Trazo_{k}", lines[k].p, new Vector3(lines[k].l, 0.002f, 0.012f), "Tinta", E(0f, lines[k].a, 0f));
            for (int k = 0; k < 3; k++)
                P(g, $"Marca_{k}", new Vector3(-0.2f + k * 0.2f, 0.007f, -0.05f + k * 0.07f), new Vector3(0.04f, 0.004f, 0.04f), "TelaRoja");
            for (int k = 0; k < 2; k++)
                P(g, $"Peso_{k}", new Vector3(k == 0 ? -0.42f : 0.42f, 0.04f, k == 0 ? 0.28f : -0.28f), new Vector3(0.08f, 0.07f, 0.07f), "Piedra");
        }

        /// <summary>A mask (a Noh woman's or a red demon's), dropped face up; broken, split in two.</summary>
        public static void Mask(Transform parent, string name, Vector3 at, float yaw, bool demon, bool broken)
        {
            Transform g = Group(parent, name, at + Vector3.up * 0.03f, E(-80f, yaw, 0f));
            string face = demon ? "LacaRoja" : "Yeso";
            if (broken)
            {
                P(g, "Mitad_A", new Vector3(-0.045f, 0f, 0f), new Vector3(0.085f, 0.22f, 0.035f), face, E(0f, 0f, 4f));
                P(g, "Mitad_B", new Vector3(0.09f, -0.02f, 0f), new Vector3(0.08f, 0.2f, 0.035f), face, E(0f, 0f, -12f));
            }
            else
            {
                P(g, "Cara", Vector3.zero, new Vector3(0.17f, 0.22f, 0.035f), face);
                P(g, "Nariz", new Vector3(0f, -0.01f, 0.025f), new Vector3(0.03f, 0.06f, 0.03f), face);
            }
            P(g, "Ojo_I", new Vector3(-0.04f, 0.03f, 0.019f), new Vector3(0.04f, 0.015f, 0.005f), "Tinta");
            P(g, "Ojo_D", new Vector3(0.04f, 0.03f, 0.019f), new Vector3(0.04f, 0.015f, 0.005f), "Tinta");
            if (!demon) return;
            P(g, "Cuerno_I", new Vector3(-0.06f, 0.13f, 0f), new Vector3(0.03f, 0.08f, 0.03f), "Dorado", E(0f, 0f, 20f));
            P(g, "Cuerno_D", new Vector3(0.06f, 0.13f, 0f), new Vector3(0.03f, 0.08f, 0.03f), "Dorado", E(0f, 0f, -20f));
        }

        /// <summary>An offering stand (sanbo) knocked over and an incense burner, the ash spilled.</summary>
        public static void Offerings(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Sanbo", new Vector3(0f, 0.12f, 0f), new Vector3(0.35f, 0.25f, 0.35f), "MaderaVieja", E(0f, 0f, 70f));
            P(g, "Bandeja", new Vector3(0.35f, 0.02f, 0.15f), new Vector3(0.38f, 0.03f, 0.38f), "MaderaVieja", E(0f, 25f, 0f));
            Oct(g, "Incensario", new Vector3(-0.4f, 0.1f, 0.1f), 0.3f, 0.2f, "Hierro");
            Oct(g, "Ceniza", new Vector3(-0.55f, 0.004f, 0.35f), 0.4f, 0.006f, "Ceniza");
        }

        /// <summary>An armour stand (yoroi-kake) fallen with the lord's armour: helmet and plates spilled.</summary>
        public static void ArmorStand(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Poste", new Vector3(0f, 0.06f, 0f), new Vector3(0.06f, 0.06f, 1.4f), "Laca");
            P(g, "Brazos", new Vector3(0f, 0.06f, 0.55f), new Vector3(0.8f, 0.05f, 0.05f), "Laca");
            P(g, "Base", new Vector3(0f, 0.06f, -0.7f), new Vector3(0.5f, 0.08f, 0.5f), "Laca", E(0f, 0f, 80f));
            Helmet(parent, name + "_Kabuto", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.7f, 0f, 0.6f), yaw + 40f, 30f);
            Armor(parent, name + "_Yoroi", at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-0.4f, 0f, 0.3f), yaw + 15f);
        }

        // ─── Siege ───────────────────────────────────────────────────────────────────

        /// <summary>A catapult's stone (one of the forest's rocks, small), resting at <paramref name="at"/>.</summary>
        public static void CatapultStone(Transform parent, string name, Vector3 at, float scale, int seed)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Forest/Roca_{Mathf.Abs(seed) % 4}.prefab");
            if (asset == null) { Debug.LogError("[Utileria] Faltan las rocas del bosque (ForestLevelBuilder)."); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(seed * 37f % 360f, seed * 53f % 360f, 0f));
            go.transform.localScale = Vector3.one * scale;
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Transform t in go.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>
        /// Where a catapult stone smashed into a flat roof: the tiles blown open on the dark rafters, scorched around, broken
        /// tiles and splintered rafters standing up round the hole, and the stone sunk in it (scenery: the roof still holds).
        /// </summary>
        public static void RoofImpact(Transform parent, string name, Vector3 at, float yaw, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            Transform g = Group(parent, name, at, E(0f, yaw, 0f));
            P(g, "Quemado", new Vector3(0f, 0.022f, 0f), new Vector3(2.4f, 0.004f, 1.8f), "Ceniza", E(0f, 30f, 0f));
            P(g, "Boquete", new Vector3(0f, 0.034f, 0f), new Vector3(1.2f, 0.006f, 0.9f), "Interior");
            P(g, "Boquete_B", new Vector3(0.2f, 0.046f, 0.15f), new Vector3(0.8f, 0.006f, 0.8f), "Interior", E(0f, 40f, 0f));
            for (int k = 0; k < 7; k++)
            {
                float a = k * 360f / 7f + R() * 20f;
                Quaternion r = E(0f, a, 0f);
                P(g, $"Teja_{k}", r * new Vector3(0f, 0.08f, 0.62f), new Vector3(0.5f, 0.03f, 0.3f), "Tejas", r * E(-25f - R() * 25f, 0f, (R() - 0.5f) * 20f));
            }
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f + 30f;
                Quaternion r = E(0f, a, 0f);
                P(g, $"Cabio_{k}", r * new Vector3(0f, 0.18f, 0.4f), new Vector3(0.12f, 0.12f, 0.8f), "Carbon", r * E(-30f - R() * 20f, 0f, 0f));
            }
            CatapultStone(g, "Proyectil", at + Vector3.up * 0.05f, 0.24f + R() * 0.06f, seed);
        }

        private static GameObject Piece(Transform parent, string name, Vector3 at, Vector3 size, string mat, Quaternion rotation)
        {
            GameObject go = MetricBox.Create(parent, name, at, size, rotation, _m[mat], "Default", false);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
