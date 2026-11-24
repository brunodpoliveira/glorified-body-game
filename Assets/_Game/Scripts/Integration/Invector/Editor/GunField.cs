using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Integration.Invector.Build
{
    /// <summary>
    /// The signed distance from a point to a gun's mesh, on a 4 mm grid round the grip, in the frame of the gun's root
    /// (x right, y up, z the aim; metres). Below zero inside the gun. For the finger search of our own grips
    /// (HoldCalibration.FingerPose, T55, 2026-11-18): the fingers touch the real grip and do not go into it. Inside comes
    /// from a fill from the grid's border: the cells it cannot reach past the surface are in the gun.
    /// </summary>
    public sealed class GunField
    {
        // A glove's gun: the grid step and how far from a face the distance is exact (metres), and the box round the root
        // (to the support points: leftHandIK, up to 37 cm along).
        private const float GloveCell = 0.004f, GloveReach = 0.03f;
        private static readonly Vector3 GloveLow = new Vector3(-0.07f, -0.07f, -0.17f), GloveHigh = new Vector3(0.07f, 0.19f, 0.46f);
        // The power armour's gun (T57, a gauntlet three times a glove, HoldCalibration.HandScales): the pistol grip and the fore grip
        // at 74.5 cm, with a coarser grid and a longer reach (its fingers are about 2.7 cm thick).
        private static readonly Vector3 GauntletLow = new Vector3(-0.22f, -0.30f, -0.25f), GauntletHigh = new Vector3(0.22f, 0.32f, 0.90f);
        private readonly float Cell, Reach;
        private readonly Vector3 Low;
        private readonly int nx, ny, nz;
        private readonly float[] distance;

        private GunField(float cell, float reach, Vector3 low, Vector3 high)
        {
            Cell = cell; Reach = reach; Low = low;
            Vector3 size = high - low;
            nx = Mathf.CeilToInt(size.x / cell) + 1; ny = Mathf.CeilToInt(size.y / cell) + 1; nz = Mathf.CeilToInt(size.z / cell) + 1;
            distance = new float[nx * ny * nz];
        }

        /// <summary>
        /// The field of every mesh under the gun's root, in the root's turn (no scale) from its position. handScale over 1:
        /// the box, the grid step and the reach of a gauntlet's gun.
        /// </summary>
        public static GunField Build(Transform gun, float handScale = 1f)
        {
            var triangles = new List<Vector3>();
            Quaternion toGun = Quaternion.Inverse(gun.rotation);
            foreach (MeshFilter mf in gun.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                int[] t = mf.sharedMesh.triangles;
                for (int i = 0; i + 2 < t.Length; i += 3)
                    for (int k = 0; k < 3; k++) triangles.Add(toGun * (mf.transform.TransformPoint(v[t[i + k]]) - gun.position));
            }
            GunField field = handScale > 1f ? new GunField(0.008f, 0.14f, GauntletLow, GauntletHigh) : new GunField(GloveCell, GloveReach, GloveLow, GloveHigh);
            float Cell = field.Cell, Reach = field.Reach;
            Vector3 Low = field.Low;
            for (int i = 0; i < field.distance.Length; i++) field.distance[i] = Reach;
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 min = Vector3.Min(a, Vector3.Min(b, c)) - Vector3.one * Reach, max = Vector3.Max(a, Vector3.Max(b, c)) + Vector3.one * Reach;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - Low.x) / Cell)), x1 = Mathf.Min(field.nx - 1, Mathf.CeilToInt((max.x - Low.x) / Cell));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((min.y - Low.y) / Cell)), y1 = Mathf.Min(field.ny - 1, Mathf.CeilToInt((max.y - Low.y) / Cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((min.z - Low.z) / Cell)), z1 = Mathf.Min(field.nz - 1, Mathf.CeilToInt((max.z - Low.z) / Cell));
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        for (int z = z0; z <= z1; z++)
                        {
                            Vector3 p = Low + new Vector3(x, y, z) * Cell;
                            float d = (Closest(p, a, b, c) - p).magnitude;
                            int index = field.Index(x, y, z);
                            if (d < field.distance[index]) field.distance[index] = d;
                        }
            }
            // The fill from the border through the cells off the surface: those it reaches are outside, the rest inside.
            var outside = new bool[field.distance.Length];
            var queue = new Queue<int>();
            float wall = Cell * 0.9f;
            for (int x = 0; x < field.nx; x++)
                for (int y = 0; y < field.ny; y++)
                    for (int z = 0; z < field.nz; z++)
                    {
                        bool border = x == 0 || y == 0 || z == 0 || x == field.nx - 1 || y == field.ny - 1 || z == field.nz - 1;
                        int index = field.Index(x, y, z);
                        if (border && field.distance[index] > wall) { outside[index] = true; queue.Enqueue(index); }
                    }
            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                int z = index % field.nz, y = (index / field.nz) % field.ny, x = index / (field.nz * field.ny);
                for (int k = 0; k < 6; k++)
                {
                    int ax = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ay = y + (k == 2 ? 1 : k == 3 ? -1 : 0), az = z + (k == 4 ? 1 : k == 5 ? -1 : 0);
                    if (ax < 0 || ay < 0 || az < 0 || ax >= field.nx || ay >= field.ny || az >= field.nz) continue;
                    int next = field.Index(ax, ay, az);
                    if (outside[next] || field.distance[next] <= wall) continue;
                    outside[next] = true;
                    queue.Enqueue(next);
                }
            }
            for (int i = 0; i < field.distance.Length; i++)
                if (!outside[i] && field.distance[i] > wall) field.distance[i] = -field.distance[i];
            return field;
        }

        private int Index(int x, int y, int z) => (x * ny + y) * nz + z;

        /// <summary>The support point (the gun's leftHandIK) in the gun's frame, and its turn there; HasSupport is false without one.</summary>
        public bool HasSupport { get; private set; }
        public Vector3 Support { get; private set; }
        public Quaternion SupportTurn { get; private set; }

        public void SetSupport(Vector3 point, Quaternion turn)
        {
            HasSupport = true;
            Support = point;
            SupportTurn = turn;
        }

        /// <summary>Metres from the point to the gun's surface (below zero inside), blended between the grid's cells. Far away: Reach.</summary>
        public float Distance(Vector3 p)
        {
            Vector3 g = (p - Low) / Cell;
            if (g.x < 0f || g.y < 0f || g.z < 0f || g.x >= nx - 1 || g.y >= ny - 1 || g.z >= nz - 1) return Reach;
            int x = (int)g.x, y = (int)g.y, z = (int)g.z;
            float fx = g.x - x, fy = g.y - y, fz = g.z - z;
            float Lerp2(int ax, int ay) => Mathf.Lerp(distance[Index(ax, ay, z)], distance[Index(ax, ay, z + 1)], fz);
            float c0 = Mathf.Lerp(Lerp2(x, y), Lerp2(x, y + 1), fy), c1 = Mathf.Lerp(Lerp2(x + 1, y), Lerp2(x + 1, y + 1), fy);
            return Mathf.Lerp(c0, c1, fx) - Skin;
        }

        /// <summary>Metres added to the gun's skin (the other hand's fingers lie on it); 0 for the bare gun.</summary>
        public float Skin;

        /// <summary>The point of the triangle a b c nearest to p (Ericson, Real-Time Collision Detection 5.1.5).</summary>
        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }
    }
}
