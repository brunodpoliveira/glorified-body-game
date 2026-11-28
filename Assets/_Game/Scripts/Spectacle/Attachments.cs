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
        // Round 519 (a Blast of 50 to 140 ms: the tears checked all 4,558 thin things of Act1 up to five times each, 24 ms in one
        // wave): the bounds of each thin thing at the index, and whether it can move (a body, a prop the powers move, a thing on a
        // table, or a thing that fell). A tear tests the kept bounds first; a thing that can move is always tested as before.
        private static readonly List<Bounds> boxes = new List<Bounds>();
        private static readonly List<bool> moves = new List<bool>();
        // The fixed things by a 2 m grid on the floor plan (x, z): a tear tests only the cells under its box. The things that can
        // move are tested every time.
        private const float Cell = 2f;
        private static readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        private static readonly List<int> moving = new List<int>();
        private static int movedFrame = -1;
        private static long CellKey(int x, int z) => ((long)x << 32) ^ (uint)z;
        public static int Indexed => thin.Count;
        /// <summary>The thin things that can move (tested on every check), for the tests.</summary>
        public static int Moving => moving.Count;
        public static int Dropped { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            thin.Clear();
            boxes.Clear();
            moves.Clear();
            grid.Clear();
            moving.Clear();
            movedFrame = -1;
            indexed = default;
            Dropped = 0;
        }

        /// <summary>The tests (round 519): the time of the last index and of all overlap checks so far.</summary>
        public static double IndexMs { get; private set; }
        public static double OverlapMs { get; set; }

        /// <summary>The loading screen builds the index (a walk of every renderer of the level), not the first tear of a fight.</summary>
        public static void Warm() => Index();

        private static void Index()
        {
            Scene active = SceneManager.GetActiveScene();
            if (indexed == active && indexed.IsValid()) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            indexed = active;
            thin.Clear();
            boxes.Clear();
            moves.Clear();
            grid.Clear();
            moving.Clear();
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
            for (int i = 0; i < thin.Count; i++)
            {
                Renderer r = thin[i];
                Bounds b = r.bounds;
                boxes.Add(b);
                bool move = r.GetComponentInParent<Rigidbody>(true) != null || r.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>(true) != null
                    || r.GetComponentInParent<Greeble>(true) != null;
                moves.Add(move);
                if (move) { moving.Add(i); continue; }
                for (int x = Mathf.FloorToInt(b.min.x / Cell); x <= Mathf.FloorToInt(b.max.x / Cell); x++)
                    for (int z = Mathf.FloorToInt(b.min.z / Cell); z <= Mathf.FloorToInt(b.max.z / Cell); z++)
                    {
                        long key = CellKey(x, z);
                        if (!grid.TryGetValue(key, out List<int> list)) grid[key] = list = new List<int>();
                        list.Add(i);
                    }
            }
            IndexMs = watch.Elapsed.TotalMilliseconds;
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
            if (!WaveSides.TimeParts) return OverlapsIndexed(box, struck);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { return OverlapsIndexed(box, struck); } finally { OverlapMs += watch.Elapsed.TotalMilliseconds; }
        }

        private static bool OverlapsIndexed(Bounds box, GameObject struck)
        {
            // The things that can move: their bounds once a frame (nothing moves inside a frame), then the box test first. Then the
            // fixed things in the cells under the box (a thing in two cells is tested twice: the answer is the same).
            if (Time.frameCount != movedFrame)
            {
                movedFrame = Time.frameCount;
                foreach (int i in moving) { Renderer r = thin[i]; if (r != null) boxes[i] = r.bounds; }
            }
            foreach (int i in moving) if (boxes[i].Intersects(box) && Test(i, box, struck)) return true;
            for (int x = Mathf.FloorToInt(box.min.x / Cell); x <= Mathf.FloorToInt(box.max.x / Cell); x++)
                for (int z = Mathf.FloorToInt(box.min.z / Cell); z <= Mathf.FloorToInt(box.max.z / Cell); z++)
                {
                    if (!grid.TryGetValue(CellKey(x, z), out List<int> list)) continue;
                    foreach (int i in list) if (!moves[i] && boxes[i].Intersects(box) && Test(i, box, struck)) return true;
                }
            return false;
        }

        private static bool Test(int i, Bounds box, GameObject struck)
        {
            Renderer r = thin[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return false;
            if (struck != null && (r.transform.IsChildOf(struck.transform) || struck.transform.IsChildOf(r.transform))) return false;
            return r.bounds.Intersects(box);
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
                int at = thin.IndexOf(r);
                if (at >= 0 && !moves[at]) { moves[at] = true; moving.Add(at); movedFrame = -1; } // it falls: a tear tests where it is now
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
