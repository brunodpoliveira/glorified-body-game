using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Combat;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The things that move (a chair or a crate mk_orzabal lifts, a table, a planter) and the NavMesh (Bruno, 2026-12-12, on the movable
    /// chairs of the Hold's gallery H7: "these holes in the navmesh; verify and fix this through the level and ensure it won't happen again").
    /// 1. No mover is in the bake: a mover in the bake leaves its hole on the floor for good when it moves (the rule of 2026-11-15).
    /// 2. A small mover (a chair, a crate, a small chair: at most SmallFootprint across and SmallHeight high) makes no hole. Its NavMeshObstacle
    ///    does not carve, and the figures steer round it. A carve is the prop plus the agent radius (0.5 m) on every side, so a 0.5 m crate
    ///    cut a hole of 1.5 m, and in H7 the carves of the crates and the consoles closed the lanes. Bruno's pick of 2026-12-12: "Small ones steer".
    /// 3. A big mover (a table, a planter, the gurney, a statue copy) carves where it stands, so no figure walks into it.
    /// RoomKit.BakeNavMesh runs Fix before every bake, and PropAssets.OutOfTheBake gives a small mover no carve, so a new mover follows the
    /// rule at once. The EditMode test NavMoverTests runs Faults and BakeHoles on the saved Act1 scene.
    /// Probe (batch): tools/unity.sh exec GlorifiedBody.Editor.NavMovers.Probe (writes nav_movers.tsv in the run folder).
    /// Fix (batch): tools/unity.sh exec GlorifiedBody.Editor.NavMovers.FixAndRebake.
    /// </summary>
    public static class NavMovers
    {
        /// <summary>The widest plan size of a small mover, in metres (a chair is 0.44 to 0.94 m with its base, a table 1.18 m).</summary>
        public const float SmallFootprint = 1.0f;
        /// <summary>The height of a small mover's colliders, in metres (a chair is 1.01 m at most; a planter and a statue copy are 1.1 m).</summary>
        public const float SmallHeight = 1.05f;

        /// <summary>A thing that moves in play: mk_orzabal lifts it, or physics moves it.</summary>
        public static bool Moves(GameObject g)
        {
            if (g.GetComponent<MovableProp>() != null) return true;
            if (g.TryGetComponent(out Rigidbody body) && !body.isKinematic) return true;
            return g.TryGetComponent(out LockOnTargetable t) && t.IsProp;
        }

        /// <summary>Every mover under the root: the top one of a stack (a mover inside a mover is part of it).</summary>
        public static List<GameObject> Movers(GameObject root) =>
            root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject)
                .Where(g => Moves(g) && !(g.transform.parent != null && g.transform.parent.GetComponentsInParent<Transform>(true).Any(p => p.gameObject != root && Moves(p.gameObject))))
                .ToList();

        /// <summary>The world box of the solid colliders (or of the renderers, when it has no solid collider yet).</summary>
        public static bool SolidBounds(GameObject g, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                Bounds w = ColliderBounds(c);
                if (!any) { b = w; any = true; } else b.Encapsulate(w);
            }
            return any;
        }

        /// <summary>A small mover: the figures steer round it, it makes no hole.</summary>
        public static bool Small(GameObject g) =>
            SolidBounds(g, out Bounds b) && Mathf.Max(b.size.x, b.size.z) <= SmallFootprint + 1e-3f && b.size.y <= SmallHeight + 1e-3f;

        /// <summary>True if the bake leaves this collider out: a NavMeshModifier with ignoreFromBuild on it or above it (RoomKit.BakeNavMesh turns those colliders off).</summary>
        public static bool OutOfBake(Collider c, int bakeMask)
        {
            if (c.isTrigger || ((1 << c.gameObject.layer) & bakeMask) == 0) return true;
            for (Transform t = c.transform; t != null; t = t.parent)
                foreach (NavMeshModifier m in t.GetComponents<NavMeshModifier>())
                    if (m.ignoreFromBuild && (t == c.transform || m.applyToChildren)) return true;
            return false;
        }

        /// <summary>The faults of one mover: a solid collider the bake takes, a small one that carves, a big one that does not, no obstacle.</summary>
        public static List<string> FaultsOf(GameObject g, int bakeMask)
        {
            var faults = new List<string>();
            List<Collider> solid = g.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToList();
            foreach (Collider c in solid)
                if (!OutOfBake(c, bakeMask)) faults.Add("in the bake: " + PathOf(c.transform, g.transform));
            if (solid.Count == 0) return faults;
            NavMeshObstacle ob = g.GetComponent<NavMeshObstacle>();
            bool small = Small(g);
            if (ob == null) faults.Add("no NavMeshObstacle");
            else if (small && ob.carving) faults.Add("small, but it carves (it must steer)");
            else if (!small && !ob.carving) faults.Add("big, but it does not carve");
            return faults;
        }

        /// <summary>Every fault of the movers under the root, one line each (empty: none).</summary>
        public static List<string> Faults(GameObject navRoot)
        {
            int mask = BakeMask(navRoot);
            var lines = new List<string>();
            foreach (GameObject g in Movers(navRoot))
                foreach (string f in FaultsOf(g, mask))
                    lines.Add($"{RoomOf(g)}\t{PathOf(g.transform, navRoot.transform)}\t{f}");
            return lines;
        }

        /// <summary>Every mover by the rule: out of the bake, an obstacle the size of its solid colliders, a carve only on a big one. Returns the number changed.</summary>
        public static int Fix(GameObject navRoot)
        {
            int mask = BakeMask(navRoot);
            int changed = 0;
            foreach (GameObject g in Movers(navRoot))
            {
                if (FaultsOf(g, mask).Count == 0) continue;
                // A child modifier that does not ignore puts its colliders back in the bake (the nearest modifier wins).
                foreach (NavMeshModifier m in g.GetComponentsInChildren<NavMeshModifier>(true))
                    if (m.gameObject != g && !m.ignoreFromBuild) m.ignoreFromBuild = true;
                NavMeshObstacle ob = g.GetComponent<NavMeshObstacle>();
                if (ob == null)
                {
                    Bounds local = LocalSolid(g);
                    PropAssets.OutOfTheBake(g, local.center, local.size);
                    ob = g.GetComponent<NavMeshObstacle>();
                }
                NavMeshModifier own = MenuLoopSetup.EnsureComponent<NavMeshModifier>(g);
                own.ignoreFromBuild = true;
                own.applyToChildren = true;
                ob.carving = !Small(g);
                ob.carveOnlyStationary = true;
                EditorUtility.SetDirty(g);
                changed++;
            }
            return changed;
        }

        /// <summary>
        /// The holes of the saved bake under the movers: no NavMesh in the middle of a mover's footprint, NavMesh on most points of a ring
        /// round it, and nothing in the bake over the footprint or within the agent radius of it (a plinth under a statue copy, a desk
        /// beside a chair: they explain the hole). The editor carves the
        /// NavMesh round every carving obstacle, so the check reads the NavMesh asset alone in an empty scene. It closes the open scene.
        /// </summary>
        public static List<string> BakeHoles(GameObject navRoot, string navPath)
        {
            int mask = BakeMask(navRoot);
            float radius = NavMesh.GetSettingsByIndex(0).agentRadius;
            Physics.SyncTransforms();
            var spots = new List<(string name, Bounds b)>();
            foreach (GameObject g in Movers(navRoot))
            {
                if (!g.activeInHierarchy || !SolidBounds(g, out Bounds b)) continue;
                // A thing in the bake within the agent radius of the footprint cuts the floor under the mover too (a desk beside a chair).
                bool baked = Physics.OverlapBox(new Vector3(b.center.x, b.min.y + 1f, b.center.z), new Vector3(b.extents.x + radius, 0.98f, b.extents.z + radius),
                    Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(g.transform) && !OutOfBake(c, mask));
                if (!baked) spots.Add(($"{RoomOf(g)}\t{PathOf(g.transform, navRoot.transform)}", b));
            }
            Vector3 pos = navRoot.transform.position;
            Quaternion rot = navRoot.transform.rotation;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NavMesh.RemoveAllNavMeshData();
            NavMeshData data = AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath);
            var holes = new List<string>();
            if (data == null) { holes.Add("no NavMesh asset at " + navPath); return holes; }
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data, pos, rot);
            try
            {
                foreach ((string name, Bounds b) in spots)
                {
                    Vector3 mid = new Vector3(b.center.x, b.min.y, b.center.z);
                    if (NavMesh.SamplePosition(mid, out NavMeshHit hit, 0.08f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - b.min.y) < 0.3f) continue;
                    float r = Mathf.Max(b.extents.x, b.extents.z) + radius + 0.3f;
                    int on = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Vector3 p = mid + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                        if (NavMesh.SamplePosition(p, out NavMeshHit h, 0.15f, NavMesh.AllAreas) && Mathf.Abs(h.position.y - b.min.y) < 0.3f) on++;
                    }
                    if (on >= 5) holes.Add($"{name}\ta hole in the bake under it at x {b.center.x:0.00} z {b.center.z:0.00} (floor on {on} of 8 ring points)");
                }
            }
            finally { instance.Remove(); }
            return holes;
        }

        /// <summary>The level: a TSV of the movers, their rule and their faults in the run folder, then the holes of the bare bake.</summary>
        public static void Probe()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            GameObject navRoot = NavRoot(scene);
            if (navRoot == null) return;
            int mask = BakeMask(navRoot);
            var sb = new StringBuilder("room\tmover\tposition\tsize\tsmall\tin_bake\tobstacle\tfaults\n");
            List<GameObject> movers = Movers(navRoot);
            int bad = 0;
            foreach (GameObject g in movers)
            {
                SolidBounds(g, out Bounds b);
                NavMeshObstacle ob = g.GetComponent<NavMeshObstacle>();
                List<string> faults = FaultsOf(g, mask);
                if (faults.Count > 0) bad++;
                Vector3 p = g.transform.position;
                int inBake = g.GetComponentsInChildren<Collider>(true).Count(c => !OutOfBake(c, mask));
                sb.Append($"{RoomOf(g)}\t{PathOf(g.transform, navRoot.transform)}\t{p.x:0.00} {p.y:0.00} {p.z:0.00}\t{b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00}\t{Small(g)}\t{inBake}\t" +
                          $"{(ob == null ? "none" : ob.carving ? "carve" : "steer")}\t{string.Join("; ", faults)}\n");
            }
            int small = movers.Count(Small);
            List<string> holes = BakeHoles(navRoot, Act1World.NavPath); // it closes the scene
            foreach (string h in holes) sb.Append("HOLE\t" + h + "\n");
            string dir = Act1Audit.RunDir();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "nav_movers.tsv"), sb.ToString());
            Debug.Log($"[NavMovers] {movers.Count} movers ({small} small), {bad} with a fault, {holes.Count} holes in the bake (nav_movers.tsv)");
        }

        /// <summary>
        /// The whole level and the ward slice: the H7 chairs made movers, Fix, the NavMesh again, then the faults and the holes
        /// (tools/unity.sh exec GlorifiedBody.Editor.NavMovers.FixAndRebake).
        /// </summary>
        public static void FixAndRebake()
        {
            foreach ((string scenePath, string navPath) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                GameObject navRoot = NavRoot(scene);
                if (navRoot == null) continue;
                List<string> before = Faults(navRoot);
                Act1ControlRoomDressing.ChairsMove(navRoot);
                Physics.SyncTransforms();
                RoomKit.BakeNavMesh(navRoot, navPath); // it runs Fix first
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                List<string> after = Faults(navRoot);
                foreach (string l in after) Debug.LogError("[NavMovers] fault after: " + l);
                List<string> holes = BakeHoles(navRoot, navPath); // it closes the scene
                foreach (string l in holes) Debug.LogError("[NavMovers] " + l);
                Debug.Log($"[NavMovers] {scenePath}: {before.Count} faults before, NavMesh baked again, {after.Count} faults and {holes.Count} holes in the bake after");
            }
        }

        private static GameObject NavRoot(Scene scene)
        {
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
            if (navRoot == null) Debug.LogError("[NavMovers] no NavMeshSurface in " + scene.path);
            return navRoot;
        }

        private static int BakeMask(GameObject navRoot)
        {
            NavMeshSurface surface = navRoot.GetComponent<NavMeshSurface>();
            return surface != null ? surface.layerMask.value : LayerMask.GetMask("Default");
        }

        /// <summary>The world box of a collider from its transform (a box collider's own size, turned), also when it is off or physics did not sync.</summary>
        private static Bounds ColliderBounds(Collider c)
        {
            if (c is BoxCollider box)
            {
                Bounds w = new Bounds(c.transform.TransformPoint(box.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    w.Encapsulate(c.transform.TransformPoint(box.center + Vector3.Scale(box.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                return w;
            }
            return c.enabled && c.gameObject.activeInHierarchy ? c.bounds : new Bounds(c.transform.position, Vector3.zero);
        }

        /// <summary>The solid colliders of a mover in its own space.</summary>
        private static Bounds LocalSolid(GameObject g)
        {
            Bounds local = new Bounds(Vector3.zero, Vector3.one * 0.2f);
            bool any = false;
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                Bounds w = ColliderBounds(c);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3((i & 1) == 0 ? w.min.x : w.max.x, (i & 2) == 0 ? w.min.y : w.max.y, (i & 4) == 0 ? w.min.z : w.max.z);
                    Vector3 p = g.transform.InverseTransformPoint(corner);
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
                }
            }
            return local;
        }

        private static string RoomOf(GameObject g)
        {
            Room r = g.GetComponentInParent<Room>(true);
            return r != null ? r.id : "-";
        }

        private static string PathOf(Transform t, Transform root) => t == root || t.parent == null ? t.name : PathOf(t.parent, root) + "/" + t.name;
    }
}
