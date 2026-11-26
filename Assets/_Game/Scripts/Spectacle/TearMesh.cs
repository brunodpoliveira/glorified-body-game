using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// A plaster tear with depth (Bruno's reference: the facing torn away, a rough lit edge, the core set back). Unit size
    /// across (the transform scales x and y), the depth in metres on local -z (out of the wall: the tear's +z looks into the
    /// wall). Submesh 0: the core, a ragged disc just off the wall. Submesh 1: the broken facing, a ragged rim that stands
    /// Depth out of the wall, with its inner face (the torn edge, it catches the light), its top and an outer bevel down to
    /// the wall. Made once per variant and kept.
    /// </summary>
    public static class TearMesh
    {
        public const float Depth = 0.035f;     // m: the plaster's thickness (BreakableAssets.PlasterThickness)
        public const int Variants = 4;
        private const int Segments = 40;
        private static readonly Dictionary<int, Mesh> made = new Dictionary<int, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => made.Clear();

        public static Mesh Get(int variant)
        {
            variant = Mathf.Abs(variant) % Variants;
            if (made.TryGetValue(variant, out Mesh m) && m != null) return m;
            m = Build(variant);
            made[variant] = m;
            return m;
        }

        private static Mesh Build(int variant)
        {
            var rng = new System.Random(6400 + variant * 13);
            float N() => (float)rng.NextDouble();
            // A ragged outline: a few low waves and a jagged noise on top.
            var phase = new float[4];
            for (int i = 0; i < phase.Length; i++) phase[i] = N() * Mathf.PI * 2f;
            var inner = new float[Segments];
            var outer = new float[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                float wave = 0.10f * Mathf.Sin(a * 2f + phase[0]) + 0.07f * Mathf.Sin(a * 3f + phase[1]) + 0.05f * Mathf.Sin(a * 5f + phase[2]);
                inner[i] = 0.5f * Mathf.Clamp(0.74f + wave + (N() - 0.5f) * 0.12f, 0.45f, 0.9f);
                outer[i] = Mathf.Min(0.5f, inner[i] + 0.05f + N() * 0.06f);
            }
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var core = new List<int>();
            var rim = new List<int>();
            Vector3 P(int i, float r, float z)
            {
                float a = (i % Segments) * Mathf.PI * 2f / Segments;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
            }
            int Add(Vector3 p)
            {
                v.Add(p);
                uv.Add(new Vector2(p.x + 0.5f, p.y + 0.5f));
                return v.Count - 1;
            }
            // Adds a quad (a, b, c, d around it) to the list, its front face toward "facing".
            void Quad(List<int> list, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
            {
                int ia = Add(a), ib = Add(b), ic = Add(c), id = Add(d);
                bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0f;
                if (front) { list.Add(ia); list.Add(ib); list.Add(ic); list.Add(ia); list.Add(ic); list.Add(id); }
                else { list.Add(ia); list.Add(ic); list.Add(ib); list.Add(ia); list.Add(id); list.Add(ic); }
            }
            const float coreZ = -0.003f;
            float top = -Depth, topOut = -Depth * 0.65f, wall = -0.002f;
            // The core: a fan from the centre, set a little back from the rim's top.
            int centre = Add(new Vector3(0f, 0f, coreZ));
            int[] ring = new int[Segments];
            for (int i = 0; i < Segments; i++) ring[i] = Add(P(i, inner[i], coreZ));
            for (int i = 0; i < Segments; i++)
            {
                int a = ring[i], b = ring[(i + 1) % Segments];
                bool front = Vector3.Dot(Vector3.Cross(v[a] - v[centre], v[b] - v[centre]), Vector3.back) >= 0f;
                if (front) { core.Add(centre); core.Add(a); core.Add(b); } else { core.Add(centre); core.Add(b); core.Add(a); }
            }
            for (int i = 0; i < Segments; i++)
            {
                int j = i + 1;
                float ri = inner[i], rj = inner[j % Segments], oi = outer[i], oj = outer[j % Segments];
                Vector3 inward = -new Vector3(Mathf.Cos((i + 0.5f) * Mathf.PI * 2f / Segments), Mathf.Sin((i + 0.5f) * Mathf.PI * 2f / Segments), 0f);
                // The torn edge: from the core up to the top, facing the centre.
                Quad(rim, P(i, ri, coreZ), P(j, rj, coreZ), P(j, rj, top), P(i, ri, top), inward + Vector3.back * 0.2f);
                // The top of the facing, a little lower to the outside.
                Quad(rim, P(i, ri, top), P(j, rj, top), P(j, oj, topOut), P(i, oi, topOut), Vector3.back);
                // The bevel down to the wall.
                Quad(rim, P(i, oi, topOut), P(j, oj, topOut), P(j, Mathf.Min(0.5f, oj + 0.03f), wall), P(i, Mathf.Min(0.5f, oi + 0.03f), wall), -inward + Vector3.back);
            }
            var mesh = new Mesh { name = "Spec_Tear_" + variant };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(core, 0);
            mesh.SetTriangles(rim, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
