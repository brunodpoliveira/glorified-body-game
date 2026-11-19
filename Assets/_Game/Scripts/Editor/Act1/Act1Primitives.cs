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
    }
}
#endif
