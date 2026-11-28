using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Gore
{
    /// <summary>
    /// The blood on the floor stays (Bruno, 2026-10-24: "blood pools disappear, and too quickly"). The driver's
    /// floor stains were pooled particles that lived 6 s in a ring of 24. Each one is now a flat quad with a stain
    /// material, laid once, which stays for the room. The body pools follow the same rule (BodyBloodPool). The
    /// oldest goes above MaxStains, a guard for a long fight, PROPOSED.
    /// </summary>
    public static class FloorStains
    {
        public const int MaxStains = 300;
        /// <summary>
        /// T64 (Bruno, 2026-11-25: "disable blood fading"): the oldest stain went past 300, and the level is one scene, so a long
        /// play lost its first blood. The cap is SpectacleMaxStains now (one shared material: the stains batch). PROPOSED.
        /// </summary>
        public const int SpectacleMaxStains = 1500;
        public static int Cap => GlorifiedBody.Spectacle.SpectacleFx.Enabled ? SpectacleMaxStains : MaxStains;
        private const float Lift = 0.008f; // above the floor; each stain a little higher than the last few

        private static readonly List<GameObject> stains = new List<GameObject>();

        public static int Count { get { stains.RemoveAll(s => s == null); return stains.Count; } }
        /// <summary>Every stain in the room (the save keeps them).</summary>
        public static IReadOnlyList<GameObject> All { get { stains.RemoveAll(s => s == null); return stains; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => stains.Clear();

        /// <summary>Lays a stain of the size (metres) on the surface, turned at random.</summary>
        public static GameObject Lay(Material material, Vector3 point, Vector3 normal, float size)
        {
            if (material == null) return null;
            stains.RemoveAll(s => s == null);
            GameObject stain = Make(material, point + normal * (Lift + 0.0015f * (stains.Count % 5)),
                Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)),
                new Vector3(size, size * Random.Range(0.75f, 1f), 1f));
            stains.Add(stain);
            StainMerge.Add(stain); // round 483: still blood draws as one mesh for each room
            while (stains.Count > Cap)
            {
                StainMerge.Gone(stains[0]);
                if (stains[0] != null) Object.Destroy(stains[0]);
                stains.RemoveAt(0);
            }
            RunTelemetry.Event("gore_floor_stain", $"{size:0.00}m");
            return stain;
        }

        /// <summary>A stain that a load puts back, where it lay.</summary>
        public static GameObject Restore(Material material, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (material == null) return null;
            GameObject stain = Make(material, position, rotation, scale);
            stains.Add(stain);
            StainMerge.Add(stain);
            return stain;
        }

        /// <summary>A flat quad with the stain material, no collider, no shadow (the pools use it too).</summary>
        private static Mesh quad;

        public static GameObject Make(Material material, Vector3 position, Quaternion rotation, Vector3 scale, string name = "FloorStain")
        {
            // Round 527: the quad mesh with no collider. CreatePrimitive built a mesh collider for each stain and then destroyed it.
            if (quad == null) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var stain = new GameObject(name);
            stain.AddComponent<MeshFilter>().sharedMesh = quad;
            Renderer renderer = stain.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            stain.transform.SetPositionAndRotation(position, rotation);
            stain.transform.localScale = scale;
            return stain;
        }
    }
}
