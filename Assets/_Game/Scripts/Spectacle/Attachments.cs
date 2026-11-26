using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// The thin things on a wall or a prop: signs, notes, frames, magnets, posters (T64 round 2 check: a note on a fridge
    /// door hung in mid air after the fridge broke, a plaster tear cut through a notice board). A thin renderer is one whose
    /// smallest side is under Thin and whose largest is under Largest (a wall face is larger). The index is made once per
    /// scene. A tear does not lie over one (WallDamage), and one on a prop falls when the prop breaks (PropBreakables).
    /// </summary>
    public static class Attachments
    {
        public const float Thin = 0.08f, Largest = 1.6f;

        private static Scene indexed;
        private static readonly List<Renderer> thin = new List<Renderer>();
        public static int Indexed => thin.Count;
        public static int Dropped { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            thin.Clear();
            indexed = default;
            Dropped = 0;
        }

        private static void Index()
        {
            Scene active = SceneManager.GetActiveScene();
            if (indexed == active && indexed.IsValid()) return;
            indexed = active;
            thin.Clear();
            foreach (GameObject root in active.GetRootGameObjects())
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.GetComponentInParent<DebrisPiece>() != null) continue;
                    // The spectacle's own marks and the blood are not things on the wall (a tear was blocked by its own pocks).
                    if (r.name.StartsWith("Spec_") || r.name == "FloorStain" || r.name == "BodyBloodPool") continue;
                    Vector3 s = r.bounds.size;
                    float least = Mathf.Min(s.x, Mathf.Min(s.y, s.z)), most = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                    if (least < Thin && most < Largest && most > 0.02f && r.gameObject.layer != Breakables.DebrisLayer) thin.Add(r);
                    // Glass of any size (a partition, a window): a tear on its frame showed through it (round 2 check, G11).
                    else if (Opening(r)) thin.Add(r);
                }
        }

        // Glass, a window, a door or a frame of any size (round 2 check, G11: a tear sat on the glass partition's frame in some
        // runs, when an explosion's ray struck the wall behind it): no tear over one. By the material or the object's name.
        private static readonly string[] OpeningWords = { "glass", "window", "door", "frame", "pane", "booth", "partition" };

        private static bool Opening(Renderer r)
        {
            string m = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
            string n = r.name.ToLowerInvariant();
            foreach (string w in OpeningWords) if (m.Contains(w) || n.Contains(w)) return true;
            return false;
        }

        /// <summary>True when a thin thing (not the struck object) lies in the box.</summary>
        public static bool Overlaps(Bounds box, GameObject struck)
        {
            Index();
            foreach (Renderer r in thin)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (struck != null && (r.transform.IsChildOf(struck.transform) || struck.transform.IsChildOf(r.transform))) continue;
                if (r.bounds.Intersects(box)) return true;
            }
            return false;
        }

        /// <summary>The thin things that touch the prop's bounds and are not a part of it.</summary>
        public static List<Renderer> On(Bounds prop, Transform self)
        {
            Index();
            var found = new List<Renderer>();
            Bounds touch = prop;
            touch.Expand(0.06f);
            foreach (Renderer r in thin)
            {
                if (r == null || r.transform.IsChildOf(self)) continue;
                if (r.GetComponentInParent<Breakable>() != null) continue;
                if (touch.Intersects(r.bounds)) found.Add(r);
            }
            return found;
        }

        /// <summary>
        /// The prop broke: each thin thing on it falls (it takes a body on the Debris layer and settles as a piece), or, when
        /// it is a part of something larger (it has children or other parts), it goes with the prop.
        /// </summary>
        public static void Drop(List<Renderer> things, Vector3 from)
        {
            if (things == null) return;
            int layer = Breakables.DebrisLayer >= 0 ? Breakables.DebrisLayer : 0;
            foreach (Renderer r in things)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                GameObject g = r.gameObject;
                bool simple = g.transform.childCount == 0 && g.GetComponents<Component>().Length <= 4; // Transform, MeshFilter, MeshRenderer (+ a collider)
                Dropped++;
                if (!simple) { r.enabled = false; continue; }
                g.transform.SetParent(null, true);
                g.layer = layer;
                foreach (Collider c in g.GetComponents<Collider>()) Object.Destroy(c);
                g.AddComponent<BoxCollider>();
                var body = g.AddComponent<Rigidbody>();
                body.mass = 0.1f;
                DebrisPiece piece = g.AddComponent<DebrisPiece>();
                Vector3 away = g.transform.position - from;
                away.y = 0f;
                piece.Launch((away.sqrMagnitude > 0.0001f ? away.normalized : Random.onUnitSphere) * Random.Range(0.5f, 2f) + Vector3.up * 0.5f, Random.insideUnitSphere * 6f);
            }
        }
    }
}
