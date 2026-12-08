using System.Collections.Generic;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// The forest's meshes, made from code (decision P45: the project had no trees, rocks, water or Japanese
    /// architecture). A small builder of boxes, tapered cylinders, cones, noisy icospheres and gable roofs, with
    /// one submesh per material, flat-shaded where a faceted look reads better at a distance (foliage, rocks).
    /// Low polygon counts. Since P57 the trees, the bushes and the look of the rocks come from RealisticVegetation.
    /// ForestLevelBuilder saves them as assets.
    /// </summary>
    internal static class ForestMeshes
    {
        /// <summary>Accumulates geometry in submeshes; Build() makes the mesh.</summary>
        public sealed class Builder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<List<int>> _sub = new List<List<int>>();

            public Builder(int submeshes) { for (int i = 0; i < submeshes; i++) _sub.Add(new List<int>()); }

            /// <summary>A flat triangle (its own vertices and normal).</summary>
            public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _n.Add(n); _n.Add(n); _n.Add(n);
                _uv.Add(new Vector2(a.x + a.z, a.y)); _uv.Add(new Vector2(b.x + b.z, b.y)); _uv.Add(new Vector2(c.x + c.z, c.y));
                _sub[sub].Add(i); _sub[sub].Add(i + 1); _sub[sub].Add(i + 2);
            }

            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(sub, a, b, c); Tri(sub, a, c, d); }

            /// <summary>A box of <paramref name="size"/> centred at <paramref name="center"/>, turned by <paramref name="rot"/>.</summary>
            public void Box(int sub, Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
                Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, 1, -1), d = P(-1, 1, -1);
                Vector3 e = P(-1, -1, 1), f = P(1, -1, 1), g = P(1, 1, 1), k = P(-1, 1, 1);
                Quad(sub, a, d, c, b); // -Z
                Quad(sub, f, g, k, e); // +Z
                Quad(sub, e, k, d, a); // -X
                Quad(sub, b, c, g, f); // +X
                Quad(sub, d, k, g, c); // +Y
                Quad(sub, e, a, b, f); // -Y
            }

            public void Box(int sub, Vector3 center, Vector3 size) => Box(sub, center, size, Quaternion.identity);

            /// <summary>
            /// A tapered cylinder (a cone when <paramref name="rTop"/> is 0) standing on <paramref name="basePoint"/>;
            /// smooth sides unless <paramref name="flat"/>.
            /// </summary>
            public void Cylinder(int sub, Vector3 basePoint, float rBottom, float rTop, float height, int segments, bool flat = false, bool cap = true, float twist = 0f)
            {
                Vector3 top = basePoint + Vector3.up * height;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = twist + i * Mathf.PI * 2f / segments, a1 = twist + (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 b0 = basePoint + d0 * rBottom, b1 = basePoint + d1 * rBottom;
                    if (rTop <= 0.001f)
                    {
                        if (flat) Tri(sub, b0, top, b1);
                        else SmoothTri(sub, b0, top, b1, d0, Vector3.Lerp(d0, d1, 0.5f) * 0.6f + Vector3.up * 0.4f, d1);
                    }
                    else
                    {
                        Vector3 t0 = top + d0 * rTop, t1 = top + d1 * rTop;
                        if (flat) Quad(sub, b0, t0, t1, b1);
                        else { SmoothTri(sub, b0, t0, t1, d0, d0, d1); SmoothTri(sub, b0, t1, b1, d0, d1, d1); }
                        if (cap) Tri(sub, top, t1, t0);
                    }
                    if (cap) Tri(sub, basePoint, b0, b1);
                }
            }

            private void SmoothTri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
            {
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _n.Add(na.normalized); _n.Add(nb.normalized); _n.Add(nc.normalized);
                _uv.Add(new Vector2(Mathf.Atan2(na.z, na.x), a.y)); _uv.Add(new Vector2(Mathf.Atan2(nb.z, nb.x), b.y)); _uv.Add(new Vector2(Mathf.Atan2(nc.z, nc.x), c.y));
                _sub[sub].Add(i); _sub[sub].Add(i + 1); _sub[sub].Add(i + 2);
            }

            /// <summary>A faceted lump: an icosphere (one subdivision) scaled by <paramref name="scale"/>, its vertices pushed by noise.</summary>
            public void Lump(int sub, Vector3 center, Vector3 scale, float noise, System.Random rng)
            {
                (List<Vector3> verts, List<int> tris) = Icosphere();
                var pushed = new Vector3[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    float k = 1f + noise * ((float)rng.NextDouble() * 2f - 1f);
                    pushed[i] = center + Vector3.Scale(verts[i] * k, scale);
                }
                for (int i = 0; i < tris.Count; i += 3) Tri(sub, pushed[tris[i]], pushed[tris[i + 1]], pushed[tris[i + 2]]);
            }

            /// <summary>A gable roof: ridge along X at <paramref name="ridgeY"/>, eaves at <paramref name="eaveY"/>, <paramref name="thickness"/> thick.</summary>
            public void Gable(int sub, Vector3 center, float length, float width, float eaveY, float ridgeY, float thickness)
            {
                float hl = length * 0.5f, hw = width * 0.5f;
                Vector3 c = center;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 r0 = c + new Vector3(-hl, ridgeY, 0f), r1 = c + new Vector3(hl, ridgeY, 0f);
                    Vector3 e0 = c + new Vector3(-hl, eaveY, side * hw), e1 = c + new Vector3(hl, eaveY, side * hw);
                    Vector3 down = Vector3.down * thickness;
                    if (side < 0) { Quad(sub, r0, r1, e1, e0); Quad(sub, e0 + down, e1 + down, r1 + down, r0 + down); }
                    else { Quad(sub, r1, r0, e0, e1); Quad(sub, e1 + down, e0 + down, r0 + down, r1 + down); }
                    if (side < 0) Quad(sub, e0, e1, e1 + down, e0 + down);
                    else Quad(sub, e1, e0, e0 + down, e1 + down);
                }
                // The gable ends (triangles under the roof)
                for (int end = -1; end <= 1; end += 2)
                {
                    float x = end * (hl - 0.4f);
                    Vector3 top = c + new Vector3(x, ridgeY - thickness, 0f);
                    Vector3 l = c + new Vector3(x, eaveY - thickness, -hw + 0.6f), r = c + new Vector3(x, eaveY - thickness, hw - 0.6f);
                    if (end < 0) Tri(sub, l, top, r); else Tri(sub, r, top, l);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _uv);
                mesh.subMeshCount = _sub.Count;
                for (int i = 0; i < _sub.Count; i++) mesh.SetTriangles(_sub[i], i);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        private static (List<Vector3>, List<int>) Icosphere()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            // One subdivision: 80 faces
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int m)) return m;
                v.Add(((v[a] + v[b]) * 0.5f).normalized);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            var g = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                g.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            return (v, g);
        }

        // ─── The pieces ──────────────────────────────────────────────────────────────

        /// <summary>A rock's lump: since P57 it is only the convex collider; RealisticVegetation puts a scanned rock over it.</summary>
        public static Mesh Rock(int variant)
        {
            var rng = new System.Random(300 + variant);
            var b = new Builder(1);
            b.Lump(0, Vector3.up * 0.25f, new Vector3(1.2f, 0.75f, 1.0f), 0.18f, rng);
            return b.Build($"Roca_{variant}");
        }

        /// <summary>A torii: two pillars, the tie beam (nuki) and the curved top beam (kasagi). Opening along X, 4.7 m clear.</summary>
        public static Mesh Torii()
        {
            var b = new Builder(1);
            const float x = 2.6f, h = 4.3f;
            for (int s = -1; s <= 1; s += 2)
            {
                b.Cylinder(0, new Vector3(s * x, 0f, 0f), 0.24f, 0.2f, h, 10);
                b.Cylinder(0, new Vector3(s * x, 0f, 0f), 0.34f, 0.3f, 0.35f, 10); // foot
            }
            b.Box(0, new Vector3(0f, 3.45f, 0f), new Vector3(6.2f, 0.22f, 0.2f));                  // nuki
            b.Box(0, new Vector3(0f, h + 0.05f, 0f), new Vector3(6.4f, 0.24f, 0.32f));              // shimaki
            b.Box(0, new Vector3(0f, h + 0.38f, 0f), new Vector3(4.6f, 0.34f, 0.5f));               // kasagi, middle
            for (int s = -1; s <= 1; s += 2)                                                        // its ends, rising
                b.Box(0, new Vector3(s * 3.05f, h + 0.47f, 0f), new Vector3(1.6f, 0.34f, 0.5f), Quaternion.Euler(0f, 0f, s * 7f));
            b.Box(0, new Vector3(0f, 3.9f, 0f), new Vector3(0.3f, 0.65f, 0.16f));                   // gakuzuka
            return b.Build("Torii");
        }

        /// <summary>A small shrine on a stone platform: submesh 0 stone, 1 wood, 2 roof. Front toward −Z; steps in front.</summary>
        public static Mesh Shrine(float platformHeight)
        {
            var b = new Builder(3);
            b.Box(0, new Vector3(0f, platformHeight * 0.5f, 0f), new Vector3(8f, platformHeight, 6f));
            float step = platformHeight / 2f;
            b.Box(0, new Vector3(0f, step * 0.5f, -3.0f - 0.4f), new Vector3(2.6f, step, 0.8f));
            b.Box(0, new Vector3(0f, step * 1.5f, -3.0f - 0.0f), new Vector3(2.6f, step, 0.4f) + Vector3.zero);
            float top = platformHeight;
            b.Box(1, new Vector3(0f, top + 1.4f, 0.8f), new Vector3(5.2f, 2.8f, 3.4f));             // walls
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box(1, new Vector3(sx * 2.7f, top + 1.5f, 0.8f + sz * 1.8f), new Vector3(0.24f, 3f, 0.24f));
            b.Box(1, new Vector3(0f, top + 0.25f, -1.6f), new Vector3(5.6f, 0.2f, 1.4f));          // veranda
            b.Gable(2, new Vector3(0f, top, 0.6f), 7.2f, 5.6f, 2.8f, 4.6f, 0.18f);
            b.Box(2, new Vector3(0f, top + 4.62f, 0.6f), new Vector3(7.4f, 0.22f, 0.3f));          // ridge
            return b.Build("Santuario");
        }

        /// <summary>A stone lantern (tōrō): base, post, firebox, roof and finial, ~1.9 m.</summary>
        public static Mesh Lantern()
        {
            var b = new Builder(1);
            b.Box(0, new Vector3(0f, 0.12f, 0f), new Vector3(0.7f, 0.24f, 0.7f));
            b.Cylinder(0, new Vector3(0f, 0.24f, 0f), 0.16f, 0.14f, 0.85f, 8);
            b.Box(0, new Vector3(0f, 1.15f, 0f), new Vector3(0.62f, 0.14f, 0.62f));
            b.Box(0, new Vector3(0f, 1.38f, 0f), new Vector3(0.46f, 0.32f, 0.46f));
            b.Cylinder(0, new Vector3(0f, 1.54f, 0f), 0.62f, 0f, 0.32f, 4, flat: true, twist: Mathf.PI * 0.25f);
            b.Cylinder(0, new Vector3(0f, 1.82f, 0f), 0.09f, 0f, 0.16f, 6, flat: true);
            return b.Build("Linterna");
        }

        /// <summary>The lake's surface: an ellipse of <paramref name="rx"/> × <paramref name="rz"/> m.</summary>
        public static Mesh WaterDisk(float rx, float rz)
        {
            var b = new Builder(1);
            const int n = 64;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                b.Tri(0, Vector3.zero, new Vector3(Mathf.Cos(a1) * rx, 0f, Mathf.Sin(a1) * rz), new Vector3(Mathf.Cos(a0) * rx, 0f, Mathf.Sin(a0) * rz));
            }
            return b.Build("Agua");
        }

        /// <summary>
        /// A height field of <paramref name="sizeX"/> × <paramref name="sizeZ"/> m centred on the origin, one vertex
        /// per <paramref name="step"/> m, smooth normals, UVs in metres / 8.
        /// </summary>
        public static Mesh HeightField(float sizeX, float sizeZ, float step, System.Func<float, float, float> height)
        {
            int nx = Mathf.RoundToInt(sizeX / step) + 1, nz = Mathf.RoundToInt(sizeZ / step) + 1;
            var v = new Vector3[nx * nz];
            var uv = new Vector2[nx * nz];
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    float px = -sizeX * 0.5f + x * step, pz = -sizeZ * 0.5f + z * step;
                    v[z * nx + x] = new Vector3(px, height(px, pz), pz);
                    uv[z * nx + x] = new Vector2(px / 8f, pz / 8f);
                }
            var t = new int[(nx - 1) * (nz - 1) * 6];
            int k = 0;
            for (int z = 0; z < nz - 1; z++)
                for (int x = 0; x < nx - 1; x++)
                {
                    int i = z * nx + x;
                    t[k++] = i; t[k++] = i + nx; t[k++] = i + 1;
                    t[k++] = i + 1; t[k++] = i + nx; t[k++] = i + nx + 1;
                }
            var mesh = new Mesh { name = "Suelo", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = t;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>A flat ribbon following <paramref name="points"/> (the path), <paramref name="width"/> wide, laid on <paramref name="height"/>.</summary>
        public static Mesh Ribbon(IList<Vector3> points, float width, System.Func<float, float, float> height, float lift) =>
            Ribbon(points, null, width, height, lift);

        /// <summary>
        /// The ribbon with a width per point (<paramref name="widths"/>, null: <paramref name="width"/> everywhere), changing
        /// linearly along each segment: a path that narrows where it meets a wider road (2026-11-28).
        /// </summary>
        public static Mesh Ribbon(IList<Vector3> points, IList<float> widths, float width, System.Func<float, float, float> height, float lift)
        {
            var b = new Builder(1);
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 a = points[i], c = points[i + 1];
                Vector3 across = Vector3.Cross(Vector3.up, (c - a).normalized) * 0.5f;
                float wa = widths != null ? widths[i] : width, wc = widths != null ? widths[i + 1] : width;
                int steps = Mathf.Max(1, Mathf.CeilToInt((c - a).magnitude / 2f));
                for (int s = 0; s < steps; s++)
                {
                    float t0 = s / (float)steps, t1 = (s + 1) / (float)steps;
                    Vector3 p0 = Vector3.Lerp(a, c, t0), p1 = Vector3.Lerp(a, c, t1);
                    Vector3 s0 = across * Mathf.Lerp(wa, wc, t0), s1 = across * Mathf.Lerp(wa, wc, t1);
                    Vector3 Y(Vector3 p) => new Vector3(p.x, height(p.x, p.z) + lift, p.z);
                    b.Quad(0, Y(p0 - s0), Y(p1 - s1), Y(p1 + s1), Y(p0 + s0));
                }
            }
            return b.Build("Sendero");
        }
    }
}
