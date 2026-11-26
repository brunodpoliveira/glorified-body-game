using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// Small meshes made in code for the debris (unit size: the transform or the particle size scales them): a rough
    /// chunk (a box with moved corners, flat faces), a splinter (a long thin plank with a sharp end), a bent plate (two
    /// thin plates at an angle, for metal). Made once and kept.
    /// </summary>
    public static class ChunkMeshes
    {
        private static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => made.Clear();

        /// <summary>A rough chunk, about 1 m across: variant 0 to 3.</summary>
        public static Mesh Rock(int variant)
        {
            string key = "rock" + variant;
            if (made.TryGetValue(key, out Mesh m) && m != null) return m;
            var rng = new System.Random(640 + variant);
            float J() => (float)(rng.NextDouble() - 0.5) * 0.45f;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f) + new Vector3(J(), J(), J());
            m = Box(corners, key);
            made[key] = m;
            return m;
        }

        /// <summary>A splinter: 1 m long on z, thin, the far end cut to a point.</summary>
        public static Mesh Splinter()
        {
            const string key = "splinter";
            if (made.TryGetValue(key, out Mesh m) && m != null) return m;
            var c = new Vector3[8];
            float w = 0.5f, h = 0.5f;
            c[0] = new Vector3(-w, -h, -0.5f); c[1] = new Vector3(w, -h, -0.5f); c[2] = new Vector3(-w, h, -0.5f); c[3] = new Vector3(w, h, -0.5f);
            c[4] = new Vector3(-w * 0.15f, -h * 0.3f, 0.5f); c[5] = new Vector3(w * 0.2f, -h * 0.2f, 0.42f); c[6] = new Vector3(-w * 0.1f, h * 0.1f, 0.47f); c[7] = new Vector3(w * 0.1f, h * 0.2f, 0.5f);
            m = Box(c, key);
            made[key] = m;
            return m;
        }

        /// <summary>A bent plate: two thin plates that meet at an angle (a torn steel panel), about 1 m across.</summary>
        public static Mesh BentPlate(float bendDeg = 35f)
        {
            string key = "bent" + Mathf.RoundToInt(bendDeg);
            if (made.TryGetValue(key, out Mesh m) && m != null) return m;
            Quaternion bend = Quaternion.Euler(bendDeg, 0f, 0f);
            float t = 0.04f;
            var a = new Vector3[8];
            var b = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? -0.5f : 0.5f, y = (i & 2) == 0 ? -t : t, z = (i & 4) == 0 ? -0.5f : 0f;
                a[i] = new Vector3(x, y, z);
                Vector3 local = new Vector3(x * 0.9f, y, (i & 4) == 0 ? 0f : 0.5f);
                b[i] = bend * local;
            }
            Mesh first = Box(a, "tmp"), second = Box(b, "tmp");
            m = new Mesh { name = key };
            var combine = new[] { new CombineInstance { mesh = first, transform = Matrix4x4.identity }, new CombineInstance { mesh = second, transform = Matrix4x4.identity } };
            m.CombineMeshes(combine, true, true);
            m.RecalculateBounds();
            Object.Destroy(first);
            Object.Destroy(second);
            made[key] = m;
            return m;
        }

        // A closed box from 8 corners (bit 0: x, bit 1: y, bit 2: z), each face its own 4 vertices (flat normals).
        private static Mesh Box(Vector3[] c, string name)
        {
            int[][] faces =
            {
                new[] { 0, 2, 3, 1 }, // -z
                new[] { 4, 5, 7, 6 }, // +z
                new[] { 0, 1, 5, 4 }, // -y
                new[] { 2, 6, 7, 3 }, // +y
                new[] { 0, 4, 6, 2 }, // -x
                new[] { 1, 3, 7, 5 }, // +x
            };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3 centroid = Vector3.zero;
            foreach (Vector3 v in c) centroid += v / c.Length;
            foreach (int[] f in faces)
            {
                int start = verts.Count;
                foreach (int k in f) verts.Add(c[k]);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
                // The face looks out of the shape: Unity's front face is the one whose Vector3.Cross(b - a, c - a) points out.
                Vector3 centre = (c[f[0]] + c[f[1]] + c[f[2]] + c[f[3]]) * 0.25f;
                bool outward = Vector3.Dot(Vector3.Cross(c[f[1]] - c[f[0]], c[f[2]] - c[f[0]]), centre - centroid) >= 0f;
                if (outward)
                {
                    tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                }
                else
                {
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                    tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
