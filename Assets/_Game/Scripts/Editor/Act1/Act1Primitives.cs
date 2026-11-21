#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The one prop of the slice built from boxes and cylinders (round 287: every other prop keeps its stock model at one even
    /// scale): the W14 child's low table (Bruno kept it), at its true, real-world size, in the T52 textures. The size comes from the
    /// greybox box where the box is already a real size for the thing (the low table), else from the real size of the
    /// thing (a desk top at 0.75 m). Every piece is visual only (no collider): the greybox box keeps the game part and takes the
    /// size of the built thing (Act1Art.Fit). Foot at y = 0 of the given foot point, the front (+z) turned by yaw.
    /// </summary>
    public static class Act1Primitives
    {
        private static Material Wood => Act1Art.Surface("wood_veneer");
        private static Material Plastic(Color c, string name) => Act1Art.LitColour("plastic_" + name, c, 0.35f);

        /// <summary>The root of a built prop: at the foot point, turned by yaw (degrees), its pieces in local metres.</summary>
        private static GameObject Root(Transform parent, string name, Vector3 foot, float yaw)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            root.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, parent.lossyScale.x), 1f / Mathf.Max(0.0001f, parent.lossyScale.y), 1f / Mathf.Max(0.0001f, parent.lossyScale.z));
            return root;
        }

        /// <summary>A box piece: its centre and size in the root's metres.</summary>
        private static GameObject B(GameObject root, string name, Vector3 centre, Vector3 size, Material m, bool shadows = true)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = centre;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = size;
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }

        /// <summary>A table: a top on four legs (a break room table 0.75 m, a child's low table 0.5 m).</summary>
        public static GameObject Table(Transform parent, string name, Vector3 foot, float yaw, float width, float depth, float height, Material top, Material legs)
        {
            GameObject r = Root(parent, name, foot, yaw);
            const float t = 0.03f, leg = 0.045f;
            B(r, "Top", new Vector3(0f, height - t * 0.5f, 0f), new Vector3(width, t, depth), top);
            B(r, "Apron", new Vector3(0f, height - t - 0.04f, 0f), new Vector3(width - 0.12f, 0.07f, depth - 0.12f), legs);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    B(r, $"Leg_{(sx > 0 ? "E" : "W")}{(sz > 0 ? "N" : "S")}", new Vector3(sx * (width * 0.5f - 0.06f), (height - t) * 0.5f, sz * (depth * 0.5f - 0.06f)), new Vector3(leg, height - t, leg), legs);
            return r;
        }

        public static GameObject LowTable(Transform parent, string name, Vector3 foot, float yaw, float width, float depth, float height) =>
            Table(parent, name, foot, yaw, width, depth, height, Plastic(new Color(0.93f, 0.74f, 0.2f), "yellow"), Wood);

        // ── The wall basin (round 303) ───────────────────────────────

        /// <summary>The wall basin's sizes (metres): 0.56 m wide, 0.44 m out from the wall, the rim at 0.85 m.</summary>
        public const float BasinWidth = 0.56f, BasinDepth = 0.44f, BasinRim = 0.85f;
        /// <summary>The middle of the bowl, out from the wall. The tap stands 0.17 m behind it, as the tap of the greybox faucet.</summary>
        public const float BowlOut = 0.265f, TapOut = BowlOut - 0.17f;
        /// <summary>The bottom of the bowl, and the end of the spout over it (heights from the floor, and out from the wall).</summary>
        public const float BowlBottom = 0.72f, SpoutY = 0.925f, SpoutOut = BowlOut - 0.06f;

        /// <summary>
        /// A white wall-hung hand basin with a chrome mixer tap, a drain and a bottle trap into the wall (round 303, Bruno: "adjust the
        /// sinks and/or the room to make it look good"). The stock sink P28a is a 1.82 m scrub counter with a trough: at the size of
        /// a basin it is a toy. The look is the basins of the W4 concept (W04_showers_1.png: white basins on the black tile, under a
        /// long mirror). The bowl is the one mesh the build makes (SM_Act1_wall_basin); the tap and the pipes are cylinders. The
        /// ceramic is the toilet's (P27c), so the basins match the toilets in the same rooms. Foot: the wall face at floor level;
        /// the front (+z) faces into the room (yaw). Visual only: the greybox box keeps the collider and the examine text.
        /// </summary>
        public static GameObject WallBasin(Transform parent, string name, Vector3 foot, float yaw)
        {
            GameObject root = Root(parent, name, foot, yaw);
            Material ceramic = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Shared/Props/toilet/M_Shared_toilet_ceramics.mat");
            Material chrome = Act1Art.LitColour("fixture_chrome", new Color(0.8f, 0.81f, 0.83f), 0.9f, 1f);
            if (ceramic == null) ceramic = Plastic(new Color(0.92f, 0.91f, 0.88f), "ceramic");
            var bowl = new GameObject("Bowl");
            bowl.transform.SetParent(root.transform, false);
            bowl.AddComponent<MeshFilter>().sharedMesh = BasinMesh();
            MeshRenderer mr = bowl.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ceramic;
            mr.shadowCastingMode = ShadowCastingMode.On;
            // The mixer tap on the deck behind the bowl: the round base, the pillar, the spout out over the bowl, the lever on top.
            C(root, "Tap_Base", new Vector3(0f, BasinRim + 0.005f, TapOut), 0.026f, 0.01f, chrome);
            C(root, "Tap_Pillar", new Vector3(0f, BasinRim + 0.05f, TapOut), 0.016f, 0.1f, chrome);
            C(root, "Tap_Spout", new Vector3(0f, SpoutY + 0.012f, (TapOut + SpoutOut) * 0.5f), 0.01f, SpoutOut - TapOut, chrome, alongZ: true);
            C(root, "Tap_Nozzle", new Vector3(0f, SpoutY + 0.006f, SpoutOut), 0.011f, 0.022f, chrome);
            GameObject lever = B(root, "Tap_Lever", new Vector3(0f, BasinRim + 0.108f, TapOut + 0.025f), new Vector3(0.012f, 0.01f, 0.07f), chrome);
            lever.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            // The drain at the bottom of the bowl; under the basin the tail pipe, the bottle trap and the pipe into the wall.
            C(root, "Drain", new Vector3(0f, BowlBottom + 0.004f, BowlOut), 0.022f, 0.004f, chrome, shadows: false);
            C(root, "Tail_Pipe", new Vector3(0f, 0.585f, BowlOut - 0.01f), 0.016f, 0.11f, chrome);
            C(root, "Bottle_Trap", new Vector3(0f, 0.47f, BowlOut - 0.01f), 0.03f, 0.13f, chrome);
            C(root, "Wall_Pipe", new Vector3(0f, 0.45f, (BowlOut - 0.01f) * 0.5f), 0.016f, BowlOut - 0.01f, chrome, alongZ: true);
            C(root, "Wall_Flange", new Vector3(0f, 0.45f, 0.004f), 0.03f, 0.008f, chrome, alongZ: true);
            return root;
        }

        /// <summary>A cylinder piece (no collider): its centre, radius and length in the root's metres, upright or along +z.</summary>
        private static GameObject C(GameObject root, string name, Vector3 centre, float radius, float length, Material m, bool alongZ = false, bool shadows = true)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = centre;
            g.transform.localRotation = alongZ ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            g.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f); // the Unity cylinder: 1 m across, 2 m long
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }

        /// <summary>
        /// The one mesh of the basin (Act1Details.MeshFolder/SM_Act1_wall_basin.asset, made again on each build, so this code is its
        /// source): a loft of rounded rectangles. Up the outside from the round underside to the flat rim, over the rim to the edge
        /// of the bowl, and down the bowl to its bottom: one sheet, every face out of the ceramic. The back is flat on the wall; the
        /// back corners are tight, the front corners round. Thin rings at each edge keep the edges crisp.
        /// </summary>
        private static Mesh BasinMesh()
        {
            string path = $"{Act1Details.MeshFolder}/SM_Act1_wall_basin.asset";
            var mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = mesh == null;
            if (made) mesh = new Mesh { name = "SM_Act1_wall_basin" };
            else mesh.Clear();
            const float hx = BasinWidth * 0.5f, back = 0.002f, front = BasinDepth;
            const float bhx = 0.215f, bBack = 0.125f, bFront = 0.405f; // the edge of the bowl on the rim
            var rings = new System.Collections.Generic.List<(float y, Vector2[] ring)>
            {
                (0.635f, Point(0f, (back + front) * 0.5f)),                // the underside, middle
                (0.64f, Outline(hx, back, front, 0.02f, 0.14f, 0.12f)),
                (0.665f, Outline(hx, back, front, 0.02f, 0.14f, 0.07f)),
                (0.71f, Outline(hx, back, front, 0.02f, 0.14f, 0.03f)),
                (0.77f, Outline(hx, back, front, 0.02f, 0.14f, 0.008f)),
                (0.835f, Outline(hx, back, front, 0.02f, 0.14f, 0f)),
                (0.847f, Outline(hx, back, front, 0.02f, 0.14f, 0.002f)),
                (BasinRim, Outline(hx, back, front, 0.02f, 0.14f, 0.01f)),  // the rim, flat from here
                (BasinRim, Outline(bhx, bBack, bFront, 0.06f, 0.12f, 0f)),  // to the edge of the bowl
                (BasinRim - 0.007f, Outline(bhx, bBack, bFront, 0.06f, 0.12f, 0.005f)),
                (0.81f, Outline(bhx, bBack, bFront, 0.06f, 0.12f, 0.025f)),
                (0.77f, Outline(bhx, bBack, bFront, 0.06f, 0.12f, 0.055f)),
                (0.74f, Outline(bhx, bBack, bFront, 0.06f, 0.12f, 0.09f)),
                (BowlBottom + 0.004f, Outline(bhx, bBack, bFront, 0.06f, 0.12f, 0.12f)),
                (BowlBottom, Point(0f, BowlOut)),                         // the bottom of the bowl, middle
            };
            int n = rings[1].ring.Length;
            var v = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            foreach ((float y, Vector2[] ring) in rings)
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = ring.Length == 1 ? ring[0] : ring[i];
                    v.Add(new Vector3(p.x, y, p.y));
                    uv.Add(new Vector2(p.x + 0.5f, p.y + y));
                }
            var t = new System.Collections.Generic.List<int>();
            for (int k = 0; k + 1 < rings.Count; k++)
                for (int i = 0; i < n; i++)
                {
                    int a = k * n + i, b = k * n + (i + 1) % n, c = (k + 1) * n + i, d = (k + 1) * n + (i + 1) % n;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            // The faces must look out of the ceramic: the first quad of the outside band 0.665 to 0.71 m (at the front) must face forward.
            int f0 = n * 6 * 2;
            Vector3 n0 = Vector3.Cross(v[t[f0 + 1]] - v[t[f0]], v[t[f0 + 2]] - v[t[f0]]);
            Vector3 mid0 = (v[t[f0]] + v[t[f0 + 1]] + v[t[f0 + 2]]) / 3f - new Vector3(0f, 0f, (back + front) * 0.5f);
            bool flipped = Vector3.Dot(new Vector3(n0.x, 0f, n0.z), new Vector3(mid0.x, 0f, mid0.z)) < 0f;
            if (flipped)
                for (int i = 0; i < t.Count; i += 3) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            if (made) UnityEditor.AssetDatabase.CreateAsset(mesh, path);
            else UnityEditor.EditorUtility.SetDirty(mesh);
            Debug.Log($"[Act1Primitives] the wall basin mesh: {v.Count} points, {t.Count / 3} triangles (winding {(flipped ? "flipped" : "kept")}), {mesh.bounds.size.x:0.000} x {mesh.bounds.size.y:0.000} x {mesh.bounds.size.z:0.000} m".Replace(',', '.'));
            return mesh;
        }

        private static Vector2[] Point(float x, float z) => new[] { new Vector2(x, z) };

        /// <summary>
        /// A rounded rectangle in the plane (x across, y = out from the wall), half width hx, from z0 (the back) to z1 (the front),
        /// back corners of radius rBack, front corners of radius rFront, all inset by the given amount. Always 40 points in the same
        /// order (4 corners of 7 points, 3 points on each side between), so any two outlines make a band of quads.
        /// </summary>
        private static Vector2[] Outline(float hx, float z0, float z1, float rBack, float rFront, float inset)
        {
            float x0 = -hx + inset, x1 = hx - inset, za = z0 + inset, zb = z1 - inset;
            float rb = Mathf.Max(rBack - inset, 0.004f), rf = Mathf.Max(rFront - inset, 0.004f);
            var corners = new (Vector2 c, float r, float a0)[]
            {
                (new Vector2(x1 - rf, zb - rf), rf, 90f), (new Vector2(x1 - rb, za + rb), rb, 0f),
                (new Vector2(x0 + rb, za + rb), rb, -90f), (new Vector2(x0 + rf, zb - rf), rf, -180f),
            };
            var pts = new System.Collections.Generic.List<Vector2>(40);
            for (int k = 0; k < 4; k++)
            {
                (Vector2 c, float r, float a0) = corners[k];
                for (int i = 0; i <= 6; i++)
                {
                    float a = (a0 - 90f * i / 6f) * Mathf.Deg2Rad;
                    pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
                Vector2 end = pts[pts.Count - 1];
                (Vector2 nc, float nr, float na) = corners[(k + 1) % 4];
                Vector2 next = nc + new Vector2(Mathf.Cos(na * Mathf.Deg2Rad), Mathf.Sin(na * Mathf.Deg2Rad)) * nr;
                for (int i = 1; i <= 3; i++) pts.Add(Vector2.Lerp(end, next, i / 4f));
            }
            return pts.ToArray();
        }
    }
}
#endif
