#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The dressing of three main-way rooms (T86, 2026-12-14): the south corridor W5, the north corridor W2 and the stair landing G1
    /// looked like a game level, not a place in use (2, 3 and 2 whole props; the median of the level is 13). The rule of the pass:
    /// 6 props for each 10 square metres, at least 15, at most 50. So W5 (60 m2) about 36, W2 (72 m2) about 43, G1 (25 m2) about 15.
    /// Ward and hospital fixtures of the project only (T51 stock, T54 unique), clean and in use (no grunge, round 399 memory).
    /// Every prop is one root under the room's [Props] (the name ends in "_W5dNN", "_W2dNN" or "_G1dNN": this pass owns those and
    /// only those), its stock model under it as "&lt;root&gt;_Model". A floor prop has a box collider on its root (in the NavMesh bake;
    /// a breakable type of PropBreakables carves instead, Act1NavProps); a chair is a mover (Act1Finish.Dynamic, round 399); a wall
    /// thing or a small thing on a top has no collider.
    /// What stays clear (DEMO_PLAN 5.1, 5.2, round 732): W5 the fire doors to W2, W7 and W9 with their levers, the W6 doorway and the
    /// floor of the CPR fight; W2 the six doorways, the lift door and its arrival strip, 1.2 m round the two post guards of round 732 and
    /// the middle of the corridor (their line of fire west: only low things under 1.1 m stand in z 11.9 to 13.2); G1 the save machine,
    /// the gear panel, the double slides, the stair door and the door to G20. Zones() lists them. Each room has a list of props in the
    /// order of need, a few more than its target; Judge() leaves a prop out when it covers a zone, touches another prop, blocks a lens or
    /// pushes a camera over the frame rule (Act1FrameRuleTests), and the log says why. The ward slice takes the set that Act1 kept.
    /// Batch (each run opens the scene from disk, changes only those three [Props] groups, and saves in the same run):
    ///   tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DressingW5W2G1.Probe   (the room report, the stills before, a dry run: no save)
    ///   tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DressingW5W2G1.Patch   (Act1 and the ward slice: dress, the NavMesh again, save; the stills after)
    /// Stills: ~/MEGA/glorified/renders/tests/T86_dressing_w5_w2_g1/ (before, draft, after).
    /// </summary>
    public static class Act1DressingW5W2G1
    {
        public static readonly string[] RoomIds = { "W5", "W2", "G1" };
        /// <summary>The names this pass owns: a root under [Props] whose name ends in _W5dNN, _W2dNN or _G1dNN.</summary>
        public static readonly Regex Owned = new Regex(@"_(W5|W2|G1)d\d\d$");

        public static string StillsRoot => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T86_dressing_w5_w2_g1");

        /// <summary>
        /// One dressing pass (2026-12-15): its log tag, its rooms, the names it owns, the most props of each room, the list of each room,
        /// its own clear zones and its stills folder. T86 is this class's pass (W5, W2, G1); Act1DressingPass2 (T87) uses the same engine.
        /// </summary>
        internal sealed class Set
        {
            public string Tag;
            public string[] RoomIds;
            public Regex Owned;
            public Dictionary<string, int> Caps;
            public string StillsRoot;
            public Dictionary<string, System.Action<Ctx>> Build;
            /// <summary>The clear zones of a room of this pass (null: the zones of the T86 rooms only).</summary>
            public System.Func<string, List<(string what, float x0, float z0, float x1, float z1, float maxTop)>> Zones;
            /// <summary>The touch test meets each mesh of an old prop, not its whole box (a big group, as the entrance of G13b, holds the room).</summary>
            public bool FineTouch;
        }

        internal static readonly Set T86 = new Set
        {
            Tag = "[T86]", RoomIds = RoomIds, Owned = Owned, Caps = new Dictionary<string, int> { { "W5", 38 }, { "W2", 45 }, { "G1", 15 } },
            StillsRoot = StillsRoot,
            Build = new Dictionary<string, System.Action<Ctx>> { { "W5", W5 }, { "W2", W2 }, { "G1", G1 } },
        };

        /// <summary>The pass that runs now (each entry sets it).</summary>
        private static Set S = T86;

        internal enum Kind { Static, Thin, Mover, Deco }

        /// <summary>A camera that sees the room: its hits of the 84 rays of the frame rule before this pass, the most it may have, its lens.</summary>
        internal sealed class Eye
        {
            public FixedCamera cam;
            public Room room;
            public int before, allowed;
            public bool lensBefore;
        }

        /// <summary>One room being dressed: its [Props], its inner wall faces (world), the log.</summary>
        internal sealed class Ctx
        {
            public Room room;
            public Transform props;
            public float west, east, south, north, floorY;
            public readonly List<GameObject> made = new List<GameObject>();
            public readonly StringBuilder log = new StringBuilder();
            /// <summary>What each prop is (the stock thing and its kind), for the list at the end.</summary>
            public readonly Dictionary<GameObject, (string thing, Kind kind)> what = new Dictionary<GameObject, (string, Kind)>();
            /// <summary>The host of the thing being placed (the cart under a crate, the board under a paper): it may touch it.</summary>
            public GameObject host;
            /// <summary>A second thing the unit may touch (the collider root of an old model, as "Counter" beside "Counter_Model").</summary>
            public GameObject host2;
            /// <summary>The most props this pass puts in the room.</summary>
            public int cap;
            /// <summary>The names to keep with no test (the ward slice takes the set of Act1); null: each prop is judged.</summary>
            public HashSet<string> forced;
            /// <summary>The cameras that can see the room (its own and its neighbours') and what each may show.</summary>
            public List<Eye> eyes = new List<Eye>();
            /// <summary>The sight proxies of the kept props (the frame rule meets their meshes, as the test does).</summary>
            public GameObject proxyRoot;
            public int left;
            /// <summary>A plan point (the frame of [Props], as round 732) in the world.</summary>
            public Vector3 P(float x, float z, float y = 0f) => props.TransformPoint(new Vector3(x, y, z));
            public Vector3 Plan(Vector3 world) => props.InverseTransformPoint(world);
        }

        // ── Batch entries ───────────────────────────────────────────

        /// <summary>The room report, the measures and the stills before, then a dry run of the dressing with its measures and stills. No save.</summary>
        public static void Probe() => ProbeOf(T86);

        internal static void ProbeOf(Set set)
        {
            S = set;
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Debug.Log(S.Tag + " the rooms before:\n" + Report());
            Debug.Log(S.Tag + " measures before:\n" + Measure("before"));
            // The stills before are taken once (a later probe keeps them: they show the rooms before this pass).
            string before = Path.Combine(S.StillsRoot, "before");
            if (!Directory.Exists(before) || Directory.GetFiles(before, "*.png").Length == 0)
            {
                CopyStills("before");
                scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single); // the stills turned lamps off: a fresh copy
            }
            Debug.Log(S.Tag + " the dry run: " + Apply(out string details, out _, null) + "\n" + details);
            Debug.Log(S.Tag + " measures of the dry run:\n" + Measure("draft"));
            if (System.Environment.GetEnvironmentVariable("GB_DRESS_NODRAFT") != "1") Stills("draft");
            Debug.Log(S.Tag + " the probe is done; the scene is not saved");
        }

        /// <summary>Both scenes from disk: dress, the NavMesh again, save. Then the measures and the stills of the saved Act1.</summary>
        public static void Patch() => PatchOf(T86);

        internal static void PatchOf(Set set)
        {
            S = set;
            // Act1 first: each prop is judged there. The ward slice (W5 and W2 at the same place) takes the same set with no test.
            Dictionary<string, HashSet<string>> kept = null;
            foreach ((string path, string nav) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                if (!File.Exists(path)) continue;
                // GB_T86_SNAP: a copy of the scene file before and after this run, to prove that no other room changed.
                string snap = System.Environment.GetEnvironmentVariable("GB_T86_SNAP");
                string stem = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrEmpty(snap)) { Directory.CreateDirectory(snap); File.Copy(path, Path.Combine(snap, stem + "_before.unity"), true); }
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                bool first = kept == null;
                string done = Apply(out string details, out Dictionary<string, HashSet<string>> made, kept);
                if (first) kept = made;
                Debug.Log($"{S.Tag} {scene.name}: {done}\n{details}");
                if (first && details.Contains("FAULT")) { Debug.LogError(S.Tag + " a FAULT in the dressing of Act1: no save"); return; }
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
                if (navRoot == null) { Debug.LogError(S.Tag + " no NavMeshSurface in " + path); continue; }
                // The breakable props of the three rooms carve while they stand (Act1NavProps); the other rooms are not touched.
                int carved = 0;
                foreach (Room r in Rooms()) carved += Act1NavProps.OutOfTheBake(r.gameObject);
                Physics.SyncTransforms();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                RoomKit.BakeNavMesh(navRoot, nav);
                Debug.Log($"{S.Tag} {scene.name}: {carved} breakable props carve, the NavMesh baked again in {watch.Elapsed.TotalSeconds:0} s to {nav}");
                if (path == Act1World.ScenePath) Debug.Log(S.Tag + " the R2 to R3 door after the bake: " + Act1Audit.DoorRow(88.5f, -11f));
                Debug.Log($"{S.Tag} {scene.name} paths:\n" + Paths());
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (!string.IsNullOrEmpty(snap)) File.Copy(path, Path.Combine(snap, stem + "_after.unity"), true);
            }
            // No AssetDatabase.SaveAssets here: SaveScene and CreateAsset wrote the scene and the NavMesh. SaveAssets also wrote the two dynamic
            // sign fonts (SDF_Arimo600, SDF_RobotoCondensed700), which get their atlas when a scene opens (2026-12-15).
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Debug.Log(S.Tag + " measures after (the saved scene):\n" + Measure("after"));
            // GB_DRESS_NOSTILLS=1: the stills in their own runs (StillsOnly), a few rooms at a time. On 2026-12-15 the stills of ten rooms after
            // a patch took all the memory of the PC.
            if (System.Environment.GetEnvironmentVariable("GB_DRESS_NOSTILLS") != "1") CopyStills("after");
            Debug.Log(S.Tag + " the patch is done");
        }

        /// <summary>The set that the whole level kept in this session, for the ward slice that BuildAll builds next.</summary>
        private static readonly Dictionary<string, Dictionary<string, HashSet<string>>> wholeKept = new Dictionary<string, Dictionary<string, HashSet<string>>>();

        /// <summary>
        /// The full build (Act1World.Build, Bruno 2026-12-14): the dressing on the open scene, after the last camera pass, as Patch did on
        /// the saved scene. The whole level judges each prop. The ward slice takes the set of the whole level with no test, as Patch did.
        /// The breakable props carve. The NavMesh takes the props at the next bake (BakeAllProbes bakes it again in a fresh session).
        /// </summary>
        public static void World(GameObject world, bool whole) => WorldOf(T86, world, whole);

        internal static void WorldOf(Set set, GameObject world, bool whole)
        {
            S = set;
            Dictionary<string, HashSet<string>> forced = whole ? null : wholeKept.TryGetValue(set.Tag, out var k) ? k : null;
            string done = Apply(out string details, out Dictionary<string, HashSet<string>> kept, forced);
            if (whole) wholeKept[set.Tag] = kept;
            Debug.Log($"{S.Tag} the build, {(whole ? "the whole level" : "the ward slice")}: {done}\n{details}");
            if (details.Contains("FAULT")) Debug.LogError(S.Tag + " a FAULT in the dressing in the build");
            int carved = 0;
            foreach (Room r in Rooms()) carved += Act1NavProps.OutOfTheBake(r.gameObject);
            Debug.Log($"{S.Tag} the build: {carved} breakable props carve");
        }

        /// <summary>
        /// The frame rule for every camera of W5, W2, G1 and their neighbours on the saved scene: the hits with this pass's props, and with
        /// them hidden (the same scene without them). No save. One line for each camera: S.Tag + " frame".
        /// </summary>
        public static void FrameReport() => FrameReportOf(T86);

        internal static void FrameReportOf(Set set)
        {
            S = set;
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            var ids = new HashSet<string>(S.RoomIds);
            foreach (Room r in Rooms()) if (r.neighbours != null) ids.UnionWith(r.neighbours);
            var cams = new List<(FixedCamera cam, Room room)>();
            foreach (Room r in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => ids.Contains(x.id)).OrderBy(x => x.id))
                foreach (FixedCamera cam in r.GetComponentsInChildren<FixedCamera>(true).OrderBy(x => x.name))
                    if (cam.GetComponentInParent<Room>(true) == r) cams.Add((cam, r));
            int solid = 1 << LayerMask.NameToLayer("Default");
            List<GameObject> owned = Rooms().Select(r => r.transform.Find("[Props]")).Where(t => t != null)
                .SelectMany(t => t.Cast<Transform>()).Where(t => S.Owned.IsMatch(t.name)).Select(t => t.gameObject).ToList();
            var with = new Dictionary<FixedCamera, int>();
            var without = new Dictionary<FixedCamera, int>();
            foreach (bool shown in new[] { true, false })
            {
                foreach (GameObject g in owned) g.SetActive(shown);
                Physics.SyncTransforms();
                CameraCoverage.MakeSightProxies();
                try { foreach ((FixedCamera cam, Room r) in cams) (shown ? with : without)[cam] = Hits(cam, r, solid); }
                finally { CameraCoverage.DropSightProxies(); }
            }
            var sb = new StringBuilder();
            // The floor points out of frame, without and with the props (each point names its camera).
            foreach (bool shown in new[] { false, true })
            {
                foreach (GameObject g in owned) g.SetActive(shown);
                Physics.SyncTransforms();
                CameraCoverage.Report rep = CameraCoverage.Check(null, CameraCoverage.GameRoomNear, false);
                sb.AppendLine($"{S.Tag} coverage {(shown ? "with" : "without")} the props: {rep.Uncovered.Count} of {rep.Total} floor points of the level out of frame");
                foreach (string line in rep.Uncovered.Take(60)) sb.AppendLine($"{S.Tag} uncovered {(shown ? "with" : "without")}: {line}");
            }
            int changed = 0;
            foreach ((FixedCamera cam, Room r) in cams)
            {
                float limit = DemoRoom.LimitOf(r, cam.name);
                int a = without[cam], b = with[cam];
                string pass(int h) => h / 84f >= limit ? "FAIL" : "pass";
                if (a != b) changed++;
                sb.AppendLine($"{S.Tag} frame\t{r.id}\t{cam.name}\twithout {a}/84 {a / 84f:P1} {pass(a)}\twith {b}/84 {b / 84f:P1} {pass(b)}\tlimit {limit:P0}{(a != b ? "\tCHANGED" : "")}");
            }
            Debug.Log($"{S.Tag} the frame rule of {cams.Count} cameras of W5, W2, G1 and their neighbours, without and with the {owned.Count} props of this pass ({changed} change):\n" + sb);
        }

        /// <summary>The stills of the saved scene only (GB_T86_STAGE, default "after").</summary>
        public static void StillsOnly() => StillsOnlyOf(T86);

        internal static void StillsOnlyOf(Set set)
        {
            S = set;
            string stage = System.Environment.GetEnvironmentVariable("GB_T86_STAGE");
            CopyStills(string.IsNullOrEmpty(stage) ? "after" : stage);
        }

        // ── The dressing ─────────────────────────────────────────────

        private static IEnumerable<Room> Rooms() =>
            Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => S.RoomIds.Contains(r.id)).OrderBy(r => System.Array.IndexOf(S.RoomIds, r.id));

        /// <summary>
        /// The dressing on the open scene: each room's own props are removed and made again. Each prop (with the small things on it) is
        /// judged as it is placed, in the order of the room's list, and left out when it covers a clear zone or a post, touches another prop,
        /// pushes a camera that sees the room over the frame rule (the hits of Act1FrameRuleTests, one ray under its limit, or no more than
        /// before when it was already there), blocks a lens, or when the room has its cap. forced: the sets of Act1, kept with no test.
        /// kept: the names kept in each room. A room not in the scene is left out.
        /// </summary>
        public static string Apply(out string details, out Dictionary<string, HashSet<string>> kept, Dictionary<string, HashSet<string>> forced)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            kept = new Dictionary<string, HashSet<string>>();
            foreach (Room room in Rooms().ToList())
            {
                Transform props = room.transform.Find("[Props]");
                if (props == null) { parts.Add(room.id + ": no [Props]"); continue; }
                var c = new Ctx { room = room, props = props, cap = S.Caps[room.id] };
                if (forced != null) c.forced = forced.TryGetValue(room.id, out HashSet<string> f) ? f : new HashSet<string>();
                Vector3 o = room.transform.position;
                float half = DemoRoom.Wall * 0.5f;
                c.west = o.x + room.rect.x + half; c.east = o.x + room.rect.z - half;
                c.south = o.z + room.rect.y + half; c.north = o.z + room.rect.w - half;
                c.floorY = room.BaseY;
                int removed = 0;
                foreach (Transform t in props.Cast<Transform>().Where(t => S.Owned.IsMatch(t.name)).ToList()) { Object.DestroyImmediate(t.gameObject); removed++; }
                Physics.SyncTransforms();
                if (c.forced == null)
                {
                    CameraCoverage.MakeSightProxies();
                    c.proxyRoot = new GameObject("[T86 sight proxies]") { hideFlags = HideFlags.DontSave };
                    c.eyes = Eyes(room);
                    foreach (Eye e in c.eyes) c.log.AppendLine($"{S.Tag} {room.id} sees it: {e.cam.name} ({e.room.id}) {e.before} of 84 hits before, it may have {e.allowed}{(e.lensBefore ? "" : ", its lens was blocked before")}");
                }
                try
                {
                    S.Build[room.id](c);
                }
                finally
                {
                    if (c.proxyRoot != null) Object.DestroyImmediate(c.proxyRoot);
                    if (c.forced == null) CameraCoverage.DropSightProxies();
                }
                int faults = Check(c);
                foreach (GameObject g in c.made)
                {
                    Bounds b = Act1Audit.Bounds(g);
                    Vector3 lo = c.Plan(b.min), hi = c.Plan(b.max);
                    (string thing, Kind kind) = c.what[g];
                    c.log.AppendLine($"{S.Tag} {room.id}\t{g.name}\t{thing}\t{kind}\tx {lo.x:0.00}..{hi.x:0.00}\tz {lo.z:0.00}..{hi.z:0.00}\ty {b.min.y - c.floorY:0.00}..{b.max.y - c.floorY:0.00}");
                }
                kept[room.id] = new HashSet<string>(c.made.Select(g => g.name));
                parts.Add($"{room.id}: {c.made.Count} props kept, {c.left} left out ({removed} old ones removed), {faults} faults");
                sb.Append(c.log);
            }
            details = sb.ToString();
            return parts.Count == 0 ? $"none of {string.Join(", ", S.RoomIds)} in this scene" : string.Join("; ", parts);
        }

        /// <summary>
        /// One unit of the list: a prop and what it places with it. It stays when Judge finds nothing against it; else it is removed and the
        /// reason is written down. Returns its first prop, or null.
        /// </summary>
        internal static GameObject U(Ctx c, System.Func<GameObject> place)
        {
            int start = c.made.Count;
            c.host = null; c.host2 = null;
            GameObject first = place();
            GameObject host = c.host, host2 = c.host2;
            c.host = null; c.host2 = null;
            List<GameObject> unit = c.made.Skip(start).ToList();
            if (unit.Count == 0) return null;
            Act1PlayFixes.Unhide(unit.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)));
            Physics.SyncTransforms();
            string why = Judge(c, unit, host, host2);
            if (why == null) return first;
            string names = string.Join(", ", unit.Select(g => g.name));
            foreach (GameObject g in unit) { c.made.Remove(g); c.what.Remove(g); Object.DestroyImmediate(g); }
            Physics.SyncTransforms();
            c.left++;
            c.log.AppendLine($"{S.Tag} {c.room.id} left out {names}: {why}");
            return null;
        }

        /// <summary>Null when the unit may stay; else the reason.</summary>
        private static string Judge(Ctx c, List<GameObject> unit, GameObject host, GameObject host2 = null)
        {
            if (c.forced != null) return unit.All(g => c.forced.Contains(g.name)) ? null : "not in the set of Act1";
            if (c.made.Count - unit.Count >= c.cap) return $"the room has its {c.cap} props";
            foreach (GameObject g in unit)
            {
                string zone = ZoneFault(c, g);
                if (zone != null) return zone;
            }
            // Another prop of the room (an old one or a kept one) in the same box: the host of the unit is allowed.
            var others = c.props.Cast<Transform>().Select(t => t.gameObject).Where(g => !unit.Contains(g) && g != host && g != host2 && g.name != "[Sprinklers]").ToList();
            foreach (GameObject g in unit)
            {
                Bounds b = Act1Audit.Bounds(g);
                b.Expand(-0.02f);
                if (S.FineTouch)
                {
                    string fine = FineTouch(c, g, b, others, host, host2);
                    if (fine != null) return fine;
                    continue;
                }
                foreach (GameObject o in others)
                {
                    Bounds ob = Act1Audit.Bounds(o);
                    if (ob.size == Vector3.zero) continue;
                    ob.Expand(-0.02f);
                    if (b.Intersects(ob)) return $"{g.name} touches {o.name}";
                }
            }
            // The walkway and the overhang (the T86 fault of 2026-12-14, below).
            if (host == null)
                foreach (GameObject g in unit)
                {
                    string way = Walkway(c, g, others);
                    if (way != null) return way;
                }
            // The frame rule and the lenses of every camera that sees the room, with the meshes of the unit as sight proxies.
            List<GameObject> px = Proxies(c, unit);
            int solid = 1 << LayerMask.NameToLayer("Default");
            foreach (Eye e in c.eyes)
            {
                int hits = Hits(e.cam, e.room, solid);
                bool lens = CameraCoverage.LensClear(e.cam.transform.position, e.cam.transform.rotation, e.cam.fieldOfView, solid);
                string why = hits > e.allowed ? $"{e.cam.name} would show {hits} of 84 hits (it may have {e.allowed}; {e.before} before)"
                    : e.lensBefore && !lens ? $"it blocks the lens of {e.cam.name}" : null;
                if (why == null) continue;
                foreach (GameObject p in px) Object.DestroyImmediate(p);
                return why;
            }
            return null;
        }

        /// <summary>
        /// The touch test mesh by mesh (Set.FineTouch): each renderer and each solid collider of the old props, but not a flat thing on the
        /// floor (a mat, a decal: under 3 cm high and at the floor).
        /// </summary>
        private static string FineTouch(Ctx c, GameObject g, Bounds b, List<GameObject> others, GameObject host, GameObject host2)
        {
            // A host inside a group (a row of seats in the entrance of G13b) may be touched: its meshes are skipped.
            bool Hosted(Transform t) => (host != null && t.IsChildOf(host.transform)) || (host2 != null && t.IsChildOf(host2.transform));
            foreach (GameObject o in others)
            {
                foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || Hosted(r.transform)) continue;
                    Bounds rb = r.bounds;
                    if (rb.size == Vector3.zero || (rb.size.y < 0.03f && rb.min.y - c.floorY < 0.05f)) continue;
                    rb.Expand(-0.02f);
                    // One mesh that holds the whole hall (the steel frames of G13b): its triangles, not its box.
                    if (b.Intersects(rb) && (rb.size.x < 2.5f || rb.size.z < 2.5f || MeshTouches(r, b))) return $"{g.name} touches {o.name} ({r.name})";
                }
                foreach (Collider col in o.GetComponentsInChildren<Collider>(true))
                {
                    if (!col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy || Hosted(col.transform)) continue;
                    Bounds cb = col.bounds;
                    if (cb.size == Vector3.zero || (cb.size.y < 0.03f && cb.min.y - c.floorY < 0.05f)) continue;
                    cb.Expand(-0.02f);
                    if (b.Intersects(cb)) return $"{g.name} touches {o.name} ({col.name}, its collider)";
                }
            }
            return null;
        }

        /// <summary>True when the box of a triangle of the renderer's mesh meets b.</summary>
        private static bool MeshTouches(Renderer r, Bounds b)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return true;
            Vector3[] v = mf.sharedMesh.vertices;
            int[] t = mf.sharedMesh.triangles;
            for (int i = 0; i < v.Length; i++) v[i] = mf.transform.TransformPoint(v[i]);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 lo = Vector3.Min(v[t[i]], Vector3.Min(v[t[i + 1]], v[t[i + 2]])), hi = Vector3.Max(v[t[i]], Vector3.Max(v[t[i + 1]], v[t[i + 2]]));
                if (lo.x <= b.max.x && hi.x >= b.min.x && lo.y <= b.max.y && hi.y >= b.min.y && lo.z <= b.max.z && hi.z >= b.min.z) return true;
            }
            return false;
        }

        /// <summary>An old prop of the room by name (a host for the small things on it), or null.</summary>
        internal static GameObject Old(Ctx c, string name)
        {
            Transform t = c.props.Find(name);
            if (t == null) c.log.AppendLine($"{S.Tag} {c.room.id}: no old prop {name}");
            return t != null ? t.gameObject : null;
        }

        /// <summary>The cameras of the room and of its neighbours, with their hits now (the room has none of this pass's props).</summary>
        private static List<Eye> Eyes(Room room)
        {
            var ids = new HashSet<string> { room.id };
            if (room.neighbours != null) ids.UnionWith(room.neighbours);
            int solid = 1 << LayerMask.NameToLayer("Default");
            var eyes = new List<Eye>();
            foreach (Room r in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => ids.Contains(x.id)).OrderBy(x => x.id))
                foreach (FixedCamera cam in r.GetComponentsInChildren<FixedCamera>(true).OrderBy(x => x.name))
                {
                    if (cam.GetComponentInParent<Room>(true) != r) continue;
                    int hits = Hits(cam, r, solid);
                    float limit = DemoRoom.LimitOf(r, cam.name);
                    int most = Mathf.CeilToInt(limit * 84f - 1e-3f) - 1; // the most hits under the limit (the test fails at fill >= limit)
                    eyes.Add(new Eye
                    {
                        cam = cam, room = r, before = hits, allowed = Mathf.Max(hits, most - 1),
                        lensBefore = CameraCoverage.LensClear(cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid),
                    });
                }
            return eyes;
        }

        /// <summary>The hits of the 84 rays of the frame rule for a camera (as Act1FrameRuleTests: the room's floor, none on the stair).</summary>
        private static int Hits(FixedCamera cam, Room r, int solid)
        {
            Transform t = cam.transform;
            float floorY = r.id == "S1" ? float.NaN : r.BaseY;
            return Mathf.RoundToInt(CameraCoverage.FrameFill(t.position, t.rotation, cam.fieldOfView, solid, CameraCoverage.WallNear, floorY, r) * 84f);
        }

        /// <summary>Sight proxies for the meshes of a unit (as CameraCoverage.MakeSightProxies makes them for the scene).</summary>
        private static List<GameObject> Proxies(Ctx c, IEnumerable<GameObject> unit)
        {
            var list = new List<GameObject>();
            foreach (GameObject g in unit)
                foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || CameraCoverage.SeeThrough(r)) continue;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var go = new GameObject("PropProxy") { layer = CameraCoverage.ProxyLayer, hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(c.proxyRoot.transform, false);
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    list.Add(go);
                }
            Physics.SyncTransforms();
            return list;
        }

        /// <summary>
        /// W5, the south corridor (3 x 20 m; the CPR fight of the two guards at z -3.5 to -1.5; code silver jams the fire door to W9).
        /// The dead end south of the W9 door is the bed park (a bed, its stand, a cart, the drug cabinet over the bed); the floor of the CPR
        /// fight keeps only flat things on its walls; the bank of seats stands across from the W7 door; the north half has the water cooler,
        /// the bins and a wheelchair past the gurney. The cameras stand on the east side at z -2.6, 4.6 to 6.7: nothing tall stands near them.
        /// The list is in the order of need: the big things first, the small things and the extras last.
        /// </summary>
        private static void W5(Ctx c)
        {
            // The bed park (the dead end south of the W9 door).
            U(c, () => AtWall(c, "hospital_bed", "Bed_W5d01", 'W', -7.8f, Kind.Static, turn: 90f));
            U(c, () => AtWall(c, "iv_stand", "IV_Stand_W5d02", 'W', -6.1f, Kind.Thin));
            U(c, () => AtWall(c, "iv_stand", "IV_Stand_W5d21", 'E', -7.75f, Kind.Thin));
            GameObject cart = U(c, () => AtWall(c, "medical_cart", "Supply_Cart_W5d22", 'S', 2.3f, Kind.Static));
            U(c, () => OnTop(c, cart, "plastic_crate", "Plastic_Crate_W5d24", -0.22f, 0f, 0f));
            U(c, () => OnTop(c, cart, "clipboard", "Clipboard_W5d23", 0.3f, 0.02f, 8f));
            // The fight floor: things on the walls, the seats on the west wall.
            // The seats stand north of the CPR pair, across from the W7 door (beside guard A they pushed him off his way: T86 fault).
            GameObject seats = U(c, () => AtWall(c, "waiting_seats", "Waiting_Chairs_W5d09", 'W', 2.25f, Kind.Static));
            U(c, () => OnSeat(c, seats, "folder", "Folder_W5d10", -0.65f, 15f));
            U(c, () => OnSeat(c, seats, "coffee_mug", "Coffee_Mug_W5d11", 0.62f, 0f));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W5d03", 'W', -5.1f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W5d27", 'E', 4.0f, Kind.Static)); // out of the way past the CPR pair
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W5d29", 'E', 5.0f, Kind.Static)); // not across from the seats, not by the CPR pair
            // Between the W7 door and the W6 door; north of the W6 door the wheelchair past the gurney.
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_W5d14", 'E', 4.4f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W5d13", 'W', 0.75f, Kind.Static));
            U(c, () => AtWall(c, "wheelchair", "Wheelchair_W5d31", 'E', 8.75f, Kind.Static, turn: 90f));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W5d19", 'W', 10.0f, Kind.Static)); // past the wheelchair across the way
            // On the walls.
            GameObject board = U(c, () => AtWall(c, "corkboard", "Corkboard_W5d05", 'W', -3.0f, Kind.Deco, bottom: 1.05f, flat: true));
            U(c, () => Pinned(c, board, "W5d06", -0.38f, 0.48f, 2f));
            U(c, () => Pinned(c, board, "W5d07", 0.02f, 0.42f, -3f));
            U(c, () => Pinned(c, board, "W5d08", 0.37f, 0.5f, 4f));
            U(c, () => Pinned(c, board, "W5d34", -0.05f, 0.08f, -2f));
            GameObject board2 = U(c, () => AtWall(c, "corkboard", "Corkboard_W5d15", 'W', 7.2f, Kind.Deco, bottom: 1.05f, flat: true));
            U(c, () => Pinned(c, board2, "W5d16", -0.36f, 0.46f, -3f));
            U(c, () => Pinned(c, board2, "W5d17", 0.05f, 0.5f, 2f));
            U(c, () => Pinned(c, board2, "W5d18", 0.33f, 0.12f, 5f));
            U(c, () => AtWall(c, "junction_box", "Junction_Box_W5d04", 'W', -4.4f, Kind.Deco, bottom: 1.75f, flat: true));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W5d12", 'W', 2.25f, Kind.Deco, bottom: 2.1f, flat: true));
            // The drug cabinet hangs over a floor prop (the overhang rule): over the bed, else over the bank of seats.
            if (U(c, () => AtWall(c, "drug_cabinet", "Drug_Cabinet_W5d28", 'W', -7.3f, Kind.Deco, bottom: 1.25f)) == null)
                U(c, () => AtWall(c, "drug_cabinet", "Drug_Cabinet_W5d42", 'W', 2.9f, Kind.Deco, bottom: 1.25f));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W5d20", 'W', 3.35f, Kind.Deco, bottom: 1.35f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W5d30", 'E', 3.3f, Kind.Deco, bottom: 1.35f, flat: true));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W5d32", 'N', 1.5f, Kind.Deco, bottom: 2.4f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_W5d33", 'N', 2.62f, Kind.Deco, bottom: 2.55f, turn: -20f));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_W5d26", 'S', 0.45f, Kind.Deco, bottom: 2.55f, turn: 20f));
            // The extras: fire alarm call points, a card in the bed park, two more papers.
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_W5d36", 'E', 4.0f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_W5d38", 'E', 10.3f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W5d37", 'E', -7.0f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => Pinned(c, board, "W5d40", 0.38f, 0.1f, -3f));
            U(c, () => Pinned(c, board2, "W5d41", -0.35f, 0.1f, 2f));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W5d43", 'W', -4.0f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W5d44", 'E', 6.0f, Kind.Deco, bottom: 1.45f, flat: true));
        }

        /// <summary>
        /// W2, the north corridor (24 x 3 m): the waiting area of the ward between the H9 door and the W3 door, the carts that give low cover
        /// 4.5 to 8 m west of the post of round 732, the east end by the showers. The posts (x 16.9 z 12.4, x 19.3 z 13.0), the lift strip
        /// and the middle of the corridor stay open; on the line of fire west only things under 1.1 m stand. The two cameras by the lift
        /// (Cam_W2_03, Cam_W2_add0) are at the frame rule's limit before this pass: nothing new may stand in their near view.
        /// </summary>
        private static void W2(Ctx c)
        {
            // The deep things stand on the south wall; the north wall takes floor things only where the south wall is free (the walkway
            // rule: 1.9 m between the faces of facing props).
            GameObject seatsA = U(c, () => AtWall(c, "waiting_seats", "Waiting_Chairs_W2d05", 'S', 7.25f, Kind.Static));
            GameObject cartB = U(c, () => AtWall(c, "medical_cart", "Supply_Cart_W2d31", 'S', 11.95f, Kind.Static));
            GameObject cartA = U(c, () => AtWall(c, "medical_cart", "Supply_Cart_W2d17", 'N', 9.7f, Kind.Static));
            U(c, () => AtWall(c, "wheelchair", "Wheelchair_W2d02", 'S', 4.1f, Kind.Static, turn: 90f));
            U(c, () => AtWall(c, "wheelchair", "Wheelchair_W2d12", 'S', 21.3f, Kind.Static, turn: 90f));
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_W2d01", 'S', 3.1f, Kind.Static));
            // The things on them.
            U(c, () => OnSeat(c, seatsA, "coffee_mug", "Coffee_Mug_W2d06", 0.62f, 0f));
            U(c, () => OnSeat(c, seatsA, "folder", "Folder_W2d19", -0.6f, 10f));
            U(c, () => OnTop(c, cartA, "coffee_mug", "Coffee_Mug_W2d40", -0.42f, -0.13f, 70f));
            U(c, () => OnTop(c, cartA, "clipboard", "Clipboard_W2d18", -0.15f, 0f, 172f));
            U(c, () => OnTop(c, cartA, "plastic_crate", "Plastic_Crate_W2d20", 0.26f, 0f, 180f));
            U(c, () => OnTop(c, cartB, "plastic_crate", "Plastic_Crate_W2d32", -0.2f, 0f, 0f));
            U(c, () => OnTop(c, cartB, "clipboard", "Clipboard_W2d33", 0.3f, 0f, 4f));
            // The small floor things.
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W2d09", 'S', 8.75f, Kind.Static));
            U(c, () => AtWall(c, "mop_bucket", "Bucket_W2d29", 'N', 10.55f, Kind.Static));
            U(c, () => AtWall(c, "wet_floor_sign", "Wet_Floor_Sign_W2d30", 'N', 11.0f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W2d16", 'N', 2.25f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W2d13", 'S', 22.35f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W2d03", 'S', 5.05f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W2d15", 'N', 1.5f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W2d14", 'S', 23.5f, Kind.Static));
            U(c, () => AtWall(c, "restaurant_chair", "Chair_W2d36", 'S', 5.62f, Kind.Mover));
            // On the walls.
            GameObject board = U(c, () => AtWall(c, "corkboard", "Corkboard_W2d21", 'N', 7.6f, Kind.Deco, bottom: 1.05f, flat: true));
            U(c, () => Pinned(c, board, "W2d22", -0.4f, 0.45f, 3f));
            U(c, () => Pinned(c, board, "W2d23", -0.02f, 0.5f, -2f));
            U(c, () => Pinned(c, board, "W2d24", 0.38f, 0.44f, 4f));
            U(c, () => Pinned(c, board, "W2d25", 0.1f, 0.08f, -4f));
            U(c, () => Pinned(c, board, "W2d49", 0.42f, 0.1f, -3f));
            U(c, () => AtWall(c, "drug_cabinet", "Drug_Cabinet_W2d28", 'N', 9.7f, Kind.Deco, bottom: 1.25f)); // over the cart
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W2d26", 'N', 8.6f, Kind.Deco, bottom: 2.15f, flat: true));
            U(c, () => AtWall(c, "junction_box", "Junction_Box_W2d04", 'S', 5.65f, Kind.Deco, bottom: 1.75f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W2d34", 'N', 14.95f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W2d35", 'N', 20.55f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W2d43", 'S', 10.0f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_W2d37", 'W', 11.42f, Kind.Deco, bottom: 2.55f, turn: -20f));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_W2d38", 'E', 13.68f, Kind.Deco, bottom: 2.55f, turn: -20f));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W2d39", 'E', 12.75f, Kind.Deco, bottom: 2.4f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_W2d41", 'N', 1.9f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_W2d42", 'S', 20.3f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "junction_box", "Junction_Box_W2d44", 'N', 19.95f, Kind.Deco, bottom: 1.75f, flat: true));
            // The extras: a second notice board between the cart and the bench, more cards.
            GameObject board2 = U(c, () => AtWall(c, "corkboard", "Corkboard_W2d50", 'S', 13.6f, Kind.Deco, bottom: 1.05f, flat: true));
            U(c, () => Pinned(c, board2, "W2d51", -0.35f, 0.45f, 2f));
            U(c, () => Pinned(c, board2, "W2d52", 0.1f, 0.5f, -3f));
            U(c, () => Pinned(c, board2, "W2d53", 0.38f, 0.12f, 4f));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W2d54", 'N', 6.1f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W2d55", 'N', 15.6f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W2d56", 'S', 12.75f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_W2d57", 'N', 11.55f, Kind.Deco, bottom: 1.4f, flat: true));
        }

        /// <summary>
        /// G1, the stair landing (5 x 5 m, the first granite). Its four cameras stand in the middle and see the whole floor near: what stands
        /// out from the walls counts to the frame rule, and Cam_G1_01 (to the north-west) is at its limit before this pass. So the floor
        /// things go to the south-west, south-east and north-east corners (the water cooler by the planter, the bin and the extinguisher by
        /// the save machine, a chair, the comment box and a wet floor sign by the slides), and the rest is flat on the walls (the clock
        /// over the stair door, the notice board, the cards, the fire alarm, the building's cameras).
        /// </summary>
        private static void G1(Ctx c)
        {
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_G1d09", 'N', 3.67f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_G1d07", 'S', 1.52f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G1d08", 'S', 1.07f, Kind.Static));
            U(c, () => AtWall(c, "restaurant_chair", "Chair_G1d02", 'E', 1.0f, Kind.Mover));
            U(c, () => AtWall(c, "wet_floor_sign", "Wet_Floor_Sign_G1d21", 'S', 4.5f, Kind.Static));
            U(c, () => AtWall(c, "comment_box", "Comment_Box_G1d11", 'E', 0.45f, Kind.Deco, bottom: 1.0f));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_G1d05", 'N', 2.5f, Kind.Deco, bottom: 2.42f, flat: true));
            GameObject board = U(c, () => AtWall(c, "corkboard", "Corkboard_G1d18", 'N', 0.8f, Kind.Deco, bottom: 1.1f, flat: true));
            U(c, () => Pinned(c, board, "G1d19", -0.3f, 0.45f, 3f));
            U(c, () => Pinned(c, board, "G1d20", 0.25f, 0.4f, -2f));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G1d12", 'N', 0.8f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G1d13", 'E', 1.0f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_G1d15", 'N', 3.85f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G1d16", 'W', 4.3f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G1d06", 'S', 0.45f, Kind.Deco, bottom: 2.55f, turn: 25f));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G1d14", 'E', 4.62f, Kind.Deco, bottom: 2.55f, turn: 20f));
            // Two chairs on the west wall between the save machine and the gear panel: only if Cam_G1_00 and Cam_G1_01 allow them.
            U(c, () => AtWall(c, "restaurant_chair", "Chair_G1d03", 'W', 1.7f, Kind.Mover));
            U(c, () => AtWall(c, "restaurant_chair", "Chair_G1d04", 'W', 2.2f, Kind.Mover));
        }

        // ── The placing ─────────────────────────────────────────────

        private static float FaceOf(Ctx c, char side) => side == 'S' ? c.south : side == 'N' ? c.north : side == 'W' ? c.west : c.east;
        private static Vector3 Normal(char side) => side == 'S' ? Vector3.forward : side == 'N' ? Vector3.back : side == 'W' ? Vector3.right : Vector3.left;
        private static float YawOf(char side) => side == 'S' ? 0f : side == 'N' ? 180f : side == 'W' ? 90f : 270f;

        /// <summary>
        /// A stock prop with its back on a wall (its front, +z of the prefab, to the room), at "along" (plan x on the north and south walls,
        /// plan z on the east and west walls), its bottom "bottom" m over the floor. "turn" turns it more (90: a bed or a wheelchair along the
        /// wall). "flat": a thin thing on the wall (a board, a clock, a card): it is stood up if its import lies flat. "also": a second wall
        /// its side goes to (a corner).
        /// </summary>
        internal static GameObject AtWall(Ctx c, string thing, string name, char side, float along, Kind kind, float turn = 0f, float bottom = 0f,
                                         bool flat = false, char also = ' ', float gap = 0.02f, float? face = null, float roll = 0f, bool tight = false)
        {
            Vector3 n = Normal(side);
            Vector3 p = side == 'N' || side == 'S' ? c.P(along, 0f) : c.P(0f, along);
            float wall = face ?? FaceOf(c, side);
            Vector3 foot = new Vector3(p.x, c.floorY + bottom, p.z);
            if (side == 'N' || side == 'S') foot.z = wall + n.z * 0.6f; else foot.x = wall + n.x * 0.6f;
            Quaternion yaw = Quaternion.Euler(0f, YawOf(side) + turn, 0f);
            GameObject m = null;
            if (flat)
            {
                // The thin axis must lie along the wall's normal: try the turns of the import until it does.
                foreach (Vector3 e in new[] { Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(0f, 90f, 0f), new Vector3(0f, 0f, 90f), new Vector3(90f, 0f, 90f) })
                {
                    m = Stock(c.props.gameObject, thing, name + "_Model", foot, yaw * Quaternion.Euler(e), 0f);
                    if (m == null) break;
                    Bounds b = Act1Audit.Bounds(m);
                    float depth = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z))));
                    float across = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(n.z), 0f, Mathf.Abs(n.x))));
                    if (depth <= Mathf.Min(across, b.size.y) + 1e-4f) break;
                    Object.DestroyImmediate(m);
                    m = null;
                }
                if (m == null) m = Stock(c.props.gameObject, thing, name + "_Model", foot, yaw, 0f);
            }
            else m = Stock(c.props.gameObject, thing, name + "_Model", foot, yaw, 0f);
            if (m == null) { c.log.AppendLine($"FAULT {c.room.id} {name}: no stock prop {thing}"); return null; }
            // A lean in the plane of the wall (a paper pinned a little askew).
            if (roll != 0f) m.transform.RotateAround(Act1Audit.Bounds(m).center, n, roll);
            Bounds mb = Act1Audit.Bounds(m);
            // The chrome hand rails of the ward stand 0.05 to 0.1 m off the wall at 0.89 to 0.95 m: a floor thing as tall stands clear of them.
            if (!tight && bottom < 0.05f && mb.size.y > 0.86f && gap < 0.1f) gap = 0.11f; // tight: a room with no rail
            Vector3 d = Vector3.zero;
            if (side == 'S') d.z = wall + gap - mb.min.z;
            else if (side == 'N') d.z = wall - gap - mb.max.z;
            else if (side == 'W') d.x = wall + gap - mb.min.x;
            else d.x = wall - gap - mb.max.x;
            if (also == 'W') d.x = c.west + gap - mb.min.x;
            else if (also == 'E') d.x = c.east - gap - mb.max.x;
            else if (also == 'S') d.z = c.south + gap - mb.min.z;
            else if (also == 'N') d.z = c.north - gap - mb.max.z;
            m.transform.position += d;
            return Finish(c, m, name, thing, kind);
        }

        /// <summary>A stock prop that stands free (a table, a pallet): its middle at plan (x, z), turned by yaw (degrees), its bottom "bottom" m over the floor.</summary>
        internal static GameObject Free(Ctx c, string thing, string name, float x, float z, float yaw, Kind kind, float bottom = 0f)
        {
            Vector3 p = c.P(x, z);
            GameObject m = Stock(c.props.gameObject, thing, name + "_Model", new Vector3(p.x, c.floorY + bottom, p.z), Quaternion.Euler(0f, yaw, 0f), 0f);
            if (m == null) { c.log.AppendLine($"FAULT {c.room.id} {name}: no stock prop {thing}"); return null; }
            return Finish(c, m, name, thing, kind);
        }

        /// <summary>A small thing on the top of a host (a cart): u and v are metres from the host's middle along x and z, on its top surface.</summary>
        internal static GameObject OnTop(Ctx c, GameObject host, string thing, string name, float u, float v, float yaw, GameObject also = null)
        {
            Record(c, host, name, "OnTop");
            if (host == null) return null;
            c.host = host;
            c.host2 = also;
            Bounds hb = Act1Audit.Bounds(host);
            float x = hb.center.x + u, z = hb.center.z + v;
            GameObject m = Stock(c.props.gameObject, thing, name + "_Model", new Vector3(x, hb.max.y + 0.003f, z), Quaternion.Euler(0f, yaw, 0f), 0f);
            if (m == null) { c.log.AppendLine($"FAULT {c.room.id} {name}: no stock prop {thing}"); return null; }
            if (!Rest(c, host, m, hb.max.y + 0.01f, name)) return null;
            return Finish(c, m, name, thing, Kind.Deco);
        }

        /// <summary>A small thing on a seat of a bank of seats: "along" metres from its middle along the bank, on the seat (not the back).</summary>
        internal static GameObject OnSeat(Ctx c, GameObject seats, string thing, string name, float along, float yaw, GameObject also = null)
        {
            Record(c, seats, name, "OnSeat");
            if (seats == null) return null;
            c.host = seats;
            c.host2 = also;
            Bounds sb = Act1Audit.Bounds(seats);
            // The bank's long axis and its front (away from the wall it stands on).
            bool alongX = sb.size.x >= sb.size.z;
            Vector3 mid = sb.center;
            Vector3 room = c.room.Centre - mid;
            float frontOff = 0.12f;
            Vector3 at = alongX ? new Vector3(mid.x + along, 0f, mid.z + Mathf.Sign(room.z) * frontOff) : new Vector3(mid.x + Mathf.Sign(room.x) * frontOff, 0f, mid.z + along);
            GameObject m = Stock(c.props.gameObject, thing, name + "_Model", new Vector3(at.x, c.floorY + SeatUnder, at.z), Quaternion.Euler(0f, yaw + (alongX ? 0f : 90f), 0f), 0f);
            if (m == null) { c.log.AppendLine($"FAULT {c.room.id} {name}: no stock prop {thing}"); return null; }
            if (!Rest(c, seats, m, c.floorY + SeatUnder, name)) return null;
            return Finish(c, m, name, thing, Kind.Deco);
        }

        /// <summary>A stock prop, or a shape of one shared folder ("dressing2/coat_red": Shared/Props/dressing2/PF_Shared_coat_red.prefab).</summary>
        private static GameObject Stock(GameObject parent, string thing, string name, Vector3 foot, Quaternion turn, float height)
        {
            int cut = thing.LastIndexOf('/');
            if (cut < 0) return Act1Details.Stock(parent, thing, name, foot, turn, height);
            string path = $"{Act1Art.PropsFolder}/{thing.Substring(0, cut)}/PF_Shared_{thing.Substring(cut + 1)}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[T87] no shape " + path); return null; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = name;
            model.transform.SetParent(parent.transform, false);
            Vector3 lossy = parent.transform.lossyScale;
            model.transform.localScale = new Vector3(1f / lossy.x, 1f / lossy.y, 1f / lossy.z);
            model.transform.SetPositionAndRotation(Vector3.zero, turn);
            Bounds b = Act1Audit.Bounds(model);
            model.transform.position = new Vector3(foot.x - b.center.x, foot.y - b.min.y, foot.z - b.center.z);
            return model;
        }

        /// <summary>
        /// A shape made in the measures of the seat of waiting_seats (a coat over the back, a bag on the pan): its own origin goes to the middle
        /// of the seat (along: metres from the middle of the bank, seen from behind it to the right), y over the floor, forward to the front.
        /// The front of the bank is the side away from its back (the mesh tells it), so a row that looks away from the room works too.
        /// </summary>
        internal static GameObject InSeat(Ctx c, GameObject seats, string thing, string name, float along, float y = 0f, float forward = 0f, float yaw = 0f, GameObject also = null)
        {
            if (seats == null) return null;
            c.host = seats;
            c.host2 = also;
            Bounds sb = Act1Audit.Bounds(seats);
            bool alongX = sb.size.x >= sb.size.z;
            float sum = 0f; int count = 0;
            foreach (MeshFilter mf in seats.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 lv in mf.sharedMesh.vertices)
                {
                    Vector3 v = mf.transform.TransformPoint(lv);
                    if (v.y < c.floorY + 0.75f) continue;
                    sum += alongX ? v.z - sb.center.z : v.x - sb.center.x;
                    count++;
                }
            }
            if (count == 0) { c.log.AppendLine($"FAULT {c.room.id} {name}: no back on {seats.name}"); return null; }
            float face = alongX ? (sum < 0f ? 0f : 180f) : (sum < 0f ? 90f : 270f);
            Quaternion bank = Quaternion.Euler(0f, face, 0f);
            GameObject m = Stock(c.props.gameObject, thing, name + "_Model", Vector3.zero, bank * Quaternion.Euler(0f, yaw, 0f), 0f);
            if (m == null) { c.log.AppendLine($"FAULT {c.room.id} {name}: no shape {thing}"); return null; }
            m.transform.position = new Vector3(sb.center.x, c.floorY, sb.center.z) + bank * new Vector3(along, y, forward);
            return Finish(c, m, name, thing, Kind.Deco);
        }

        /// <summary>A small thing at a height that the list gives (a board of a shelf, the rail under a counter): plan (x, z), bottom m over the floor.</summary>
        internal static GameObject On(Ctx c, GameObject host, string thing, string name, float x, float z, float bottom, float yaw, GameObject also = null)
        {
            if (host == null) return null;
            c.host = host;
            c.host2 = also;
            return Free(c, thing, name, x, z, yaw, Kind.Deco, bottom);
        }

        /// <summary>A pinned paper on a board: u along the board from its middle, h up from its bottom, a small lean.</summary>
        internal static GameObject Pinned(Ctx c, GameObject board, string tag, float u, float h, float lean)
        {
            if (board == null) return null;
            Bounds b = Act1Audit.Bounds(board);
            // The board's wall: the side of the room its back is on (the thin axis, the side away from the room's middle).
            bool onX = b.size.x < b.size.z;
            char side = onX ? (b.center.x < c.room.Centre.x ? 'W' : 'E') : (b.center.z < c.room.Centre.z ? 'S' : 'N');
            float face = side == 'W' ? b.max.x : side == 'E' ? b.min.x : side == 'S' ? b.max.z : b.min.z;
            Vector3 mid = c.Plan(b.center);
            float along = (side == 'N' || side == 'S' ? mid.x : mid.z) + (side == 'N' || side == 'E' ? -u : u);
            GameObject p = AtWall(c, "paper_pinned", "Paper_Pinned_" + tag, side, along, Kind.Deco, bottom: b.min.y - c.floorY + h, flat: true, gap: 0.004f, face: face, roll: lean);
            c.host = board;
            return p;
        }

        /// <summary>The model under its own root (the root at the middle of what it shows, no turn), the collider or the body of its kind.</summary>
        internal static GameObject Finish(Ctx c, GameObject model, string name, string thing, Kind kind)
        {
            Bounds b = Act1Audit.Bounds(model);
            var root = new GameObject(name);
            root.transform.SetParent(c.props, false);
            root.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            root.layer = LayerMask.NameToLayer("Default");
            model.transform.SetParent(root.transform, true);
            Vector3 lossy = root.transform.lossyScale;
            switch (kind)
            {
                case Kind.Static:
                case Kind.Thin:
                {
                    BoxCollider box = root.AddComponent<BoxCollider>();
                    Vector3 size = new Vector3(Mathf.Max(0.05f, b.size.x), Mathf.Max(0.05f, b.size.y), Mathf.Max(0.05f, b.size.z));
                    // A stand (a drip stand): the collider is the pole and the feet near it, not the whole spread of the feet.
                    if (kind == Kind.Thin) { size.x = Mathf.Min(size.x, 0.32f); size.z = Mathf.Min(size.z, 0.32f); }
                    box.size = new Vector3(size.x / lossy.x, size.y / lossy.y, size.z / lossy.z);
                    box.center = Vector3.zero;
                    break;
                }
                case Kind.Mover:
                    Act1Finish.Dynamic(root, b.size, 6f);
                    break;
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (b.size.y < 0.4f) r.shadowCastingMode = ShadowCastingMode.Off;
            EditorUtility.SetDirty(root);
            c.made.Add(root);
            c.what[root] = (thing, kind);
            return root;
        }

        private const float SeatUnder = 0.7f;   // m over the floor: the part of a bank of seats over this is the back, not a place for a thing
        private const float RestSpace = 0.003f; // m: a thing stands this much over the surface, so the two faces do not flicker

        /// <summary>
        /// Lets the thing down on the real surface of its host. A FAULT and false (and the thing is gone) when the host has no surface under it:
        /// the old code took the mesh points within 7 cm, and with none there it used 0.45 m with no word, so six things floated 11 cm over
        /// the seats (2026-12-15).
        /// </summary>
        private static bool Rest(Ctx c, GameObject host, GameObject m, float under, string name)
        {
            Bounds plan = Act1Audit.Bounds(m);
            List<Vector3> surface = Triangles(host, plan);
            // What this pass put there before counts too: a crate beside a clipboard stands on its edge, it does not cut into it.
            if (surface.Count > 0)
                foreach (GameObject g in c.made)
                    if (g != null && g != host && g.activeInHierarchy) surface.AddRange(Triangles(g, plan));
            float space = SpaceUnder(m, surface, under, out _, out _);
            if (float.IsNaN(space))
            {
                c.log.AppendLine($"FAULT {c.room.id} {name}: {host.name} has no surface under it");
                Object.DestroyImmediate(m);
                return false;
            }
            m.transform.position += Vector3.down * (space - RestSpace);
            return true;
        }

        /// <summary>The triangles (3 points each, world space) of the shown meshes of an object that meet a plan box.</summary>
        private static List<Vector3> Triangles(GameObject g, Bounds plan)
        {
            var list = new List<Vector3>();
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(false))
            {
                Renderer r = mf.GetComponent<Renderer>();
                if (mf.sharedMesh == null || r == null || !r.enabled) continue;
                Bounds rb = r.bounds;
                if (rb.max.x < plan.min.x || rb.min.x > plan.max.x || rb.max.z < plan.min.z || rb.min.z > plan.max.z) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                int[] t = mf.sharedMesh.triangles;
                for (int i = 0; i < v.Length; i++) v[i] = mf.transform.TransformPoint(v[i]);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < plan.min.x || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > plan.max.x) continue;
                    if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < plan.min.z || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > plan.max.z) continue;
                    list.Add(a); list.Add(b); list.Add(c);
                }
            }
            return list;
        }

        /// <summary>The height of the triangles on the vertical line through (x, z): the highest one not over "under", or the lowest one. NaN when none.</summary>
        private static float LineY(List<Vector3> t, float x, float z, float under, bool lowest = false)
        {
            float best = float.NaN;
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = t[i], b = t[i + 1], c = t[i + 2];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-10f) continue; // edge on from above
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                if (u < -1e-5f || v < -1e-5f || u + v > 1.00001f) continue;
                float y = u * a.y + v * b.y + (1f - u - v) * c.y;
                if (y > under) continue;
                if (float.IsNaN(best) || (lowest ? y < best : y > best)) best = y;
            }
            return best;
        }

        /// <summary>
        /// How far the thing is over the real surface of its host (the triangles, on a 1 cm grid under the whole thing): the smallest space
        /// between its underside and the host, so a thing over a gap rests on the edges and a thing on a curve does not cut into it.
        /// Less than 0: it cuts in. NaN: no surface of the host is under it. "under": the host over this height does not count (the back of a seat).
        /// </summary>
        private static float SpaceUnder(GameObject thing, List<Vector3> host, float under, out float low, out float high)
        {
            Bounds b = Act1Audit.Bounds(thing);
            List<Vector3> mine = Triangles(thing, b);
            float space = float.NaN;
            low = float.PositiveInfinity; high = float.NegativeInfinity;
            for (float x = b.min.x + 0.003f; x < b.max.x; x += 0.01f)
                for (float z = b.min.z + 0.003f; z < b.max.z; z += 0.01f)
                {
                    float bottom = LineY(mine, x, z, float.PositiveInfinity, true);
                    if (float.IsNaN(bottom)) continue;
                    float top = LineY(host, x, z, under);
                    if (float.IsNaN(top)) continue;
                    low = Mathf.Min(low, top); high = Mathf.Max(high, top);
                    if (float.IsNaN(space) || bottom - top < space) space = bottom - top;
                }
            return space;
        }

        // ── The heights of the things that stand on a host ───────────

        /// <summary>One call of OnTop or OnSeat: the thing, its host (the path under [Props]) and the things of the pass that stood before it.</summary>
        private sealed class Stand
        {
            public string pass, room, thing, host, by;
            public List<string> before;
        }

        /// <summary>The calls of one run of the lists (null: not recorded).</summary>
        private static List<Stand> stands;

        private static void Record(Ctx c, GameObject host, string name, string by)
        {
            if (stands == null) return;
            string path = null;
            if (host != null)
            {
                path = host.name;
                Transform t = host.transform.parent;
                while (t != null && t != c.props) { path = t.name + "/" + path; t = t.parent; }
                if (t == null) path = "outside [Props]: " + path;
            }
            stands.Add(new Stand { pass = S.Tag, room = c.room.id, thing = name, host = path, by = by, before = c.made.Where(g => g != null).Select(g => g.name).ToList() });
        }

        private const float HeightFault = 0.008f; // m over the surface, or into it

        /// <summary>The table of every thing that OnTop and OnSeat placed, in the two saved scenes and in a rebuild in memory (GB_HEIGHTS_OUT: the file). No save.</summary>
        public static void Heights() => HeightsOf(false);

        /// <summary>
        /// The same, and then each thing more than 8 mm wrong goes up or down to its surface (what stands on it goes with it), in the two saved
        /// scenes. Only heights change. A thing with a collider that is on does not move: the NavMesh takes it. No bake.
        /// </summary>
        public static void HeightsFix() => HeightsOf(true);

        private static void HeightsOf(bool fix)
        {
            string file = System.Environment.GetEnvironmentVariable("GB_HEIGHTS_OUT");
            var table = new StringBuilder("stage\tscene\tpass\troom\tthing\tplaced by\thost\tbottom m\thost surface m\tspace to host mm\tspace to support mm\tsupport\tcollider\tverdict\n");
            // The lists run once on Act1 in memory: they say which thing stands on which host.
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            stands = new List<Stand>();
            foreach (Set set in new[] { T86, Act1DressingPass2.T87 })
            {
                S = set;
                string done = Apply(out string details, out _, null);
                Debug.Log($"{S.Tag} the lists in memory (no save): {done}\n{details}");
            }
            List<Stand> all = stands;
            stands = null;
            MeasureStands(all, "rebuild", "Act1 (memory)", table, false);
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                string name = Path.GetFileNameWithoutExtension(path);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int moved = MeasureStands(all, fix ? "before" : "saved", name, table, fix);
                if (!fix) continue;
                if (moved > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                Debug.Log($"[heights] {name}: {moved} things moved{(moved > 0 ? " and saved" : "")}");
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                MeasureStands(all, "after", name, table, false);
            }
            Debug.Log($"[heights] {all.Count} things\n{table}");
            if (!string.IsNullOrEmpty(file)) File.WriteAllText(file, table.ToString());
        }

        private static int MeasureStands(List<Stand> all, string stage, string scene, StringBuilder table, bool fix)
        {
            int moved = 0;
            Dictionary<string, Room> rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());
            string Mm(float v) => float.IsNaN(v) ? "none" : (v * 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            string M(float v) => v.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
            foreach (Stand s in all)
            {
                string line = $"{stage}\t{scene}\t{s.pass}\t{s.room}\t{s.thing}\t{s.by}\t{s.host ?? "none"}\t";
                const string no = "\t\t\t\t\t\t";
                Transform props = rooms.TryGetValue(s.room, out Room r) ? r.transform.Find("[Props]") : null;
                if (props == null) { table.AppendLine(line + no + "THE ROOM IS NOT IN THIS SCENE"); continue; }
                Transform t = props.Find(s.thing), h = s.host != null ? props.Find(s.host) : null;
                if (t == null || h == null) { table.AppendLine(line + no + (t == null ? "THE THING IS MISSING" : "") + (h == null ? "THE HOST IS MISSING" : "")); continue; }
                Bounds b = Act1Audit.Bounds(t.gameObject);
                float under = s.by == "OnSeat" ? r.BaseY + SeatUnder : Act1Audit.Bounds(h.gameObject).max.y + 0.01f;
                float toHost = SpaceUnder(t.gameObject, Triangles(h.gameObject, b), under, out _, out float high);
                float space = toHost;
                string support = h.name;
                foreach (string n in s.before)
                {
                    Transform o = props.Find(n);
                    if (o == null || o == t || o == h || h.IsChildOf(o)) continue;
                    float k = SpaceUnder(t.gameObject, Triangles(o.gameObject, b), under, out _, out _);
                    if (!float.IsNaN(k) && (float.IsNaN(space) || k < space)) { space = k; support = n; }
                }
                List<Collider> cols = t.GetComponentsInChildren<Collider>(true).ToList();
                bool on = cols.Any(x => x.enabled);
                string verdict = float.IsNaN(toHost) ? "NO HOST SURFACE UNDER IT" : space > HeightFault ? "FLOATS" : space < -HeightFault ? "CUTS IN" : "ok";
                table.AppendLine(line + $"{M(b.min.y - r.BaseY)}\t{(float.IsNaN(toHost) ? "none" : M(high - r.BaseY))}\t{Mm(toHost)}\t{Mm(space)}\t{support}\t{(cols.Count == 0 ? "none" : on ? "ON" : "off")}\t{verdict}");
                if (!fix || verdict == "ok") continue;
                if (float.IsNaN(toHost) || on) { Debug.LogError($"[heights] FAULT {scene} {s.thing}: {(on ? "its collider is on" : "no host surface")}, not moved"); continue; }
                float up = RestSpace - space;
                // What stands on it: by the lists, or any other prop with its underside at this top.
                foreach (Transform o in props.Cast<Transform>().Where(o => o != t && o != h && !h.IsChildOf(o)).ToList())
                {
                    bool listed = all.Any(x => x.room == s.room && x.thing == o.name && x.host != null && x.host.Split('/')[0] == t.name);
                    Bounds ob = Act1Audit.Bounds(o.gameObject);
                    bool rests = ob.size != Vector3.zero && ob.Intersects(new Bounds(new Vector3(b.center.x, b.max.y, b.center.z), new Vector3(b.size.x, 0.02f, b.size.z))) && Mathf.Abs(ob.min.y - b.max.y) < 0.02f;
                    if (!listed && !rests) continue;
                    if (o.GetComponentsInChildren<Collider>(true).Any(x => x.enabled)) { Debug.LogError($"[heights] FAULT {scene} {o.name} on {t.name}: its collider is on, not moved"); continue; }
                    o.position += Vector3.up * up;
                    EditorUtility.SetDirty(o);
                    moved++;
                    Debug.Log($"[heights] {scene} {o.name} goes with {t.name}: {up * 1000f:0.0} mm");
                }
                t.position += Vector3.up * up;
                EditorUtility.SetDirty(t);
                moved++;
            }
            return moved;
        }

        // ── The checks ──────────────────────────────────────────────

        /// <summary>What a prop must not cover: a box in plan (the [Props] frame) and the highest top it allows there (0: nothing).</summary>
        private static List<(string what, float x0, float z0, float x1, float z1, float maxTop)> Zones(string id)
        {
            var z = new List<(string, float, float, float, float, float)>();
            if (S.Zones != null) { var own = S.Zones(id); if (own != null) z.AddRange(own); }
            switch (id)
            {
                case "W5":
                    z.Add(("the fire door to W2", 0.7f, 9.8f, 2.3f, 10.85f, 0f));
                    z.Add(("the lever of the W2 fire door", 0.15f, 10.4f, 0.7f, 10.85f, 0f));
                    z.Add(("the W6 doorway", 0.15f, 3.7f, 1.4f, 6.3f, 0f));
                    z.Add(("the fire door to W7 and its lever", 1.4f, 0.2f, 2.85f, 3.1f, 0f));
                    z.Add(("the code silver fire door to W9", 1.4f, -7.3f, 2.85f, -4.7f, 0f));
                    z.Add(("the guard A of the CPR fight", 0.9f, -2.2f, 2.3f, -0.8f, 0f));
                    z.Add(("the guard B of the CPR fight", 0.5f, -4.2f, 1.9f, -2.8f, 0f));
                    // The way past the CPR pair: the kneeling guard B and the standing guard A take the west half of the corridor, so the
                    // east wall beside them stays free (an extinguisher and a bin there closed the NavMesh south: T86 fault, 2026-12-14).
                    z.Add(("the way past the CPR pair (the east wall)", 1.9f, -5.0f, 2.85f, -0.5f, 0f));
                    z.Add(("the west wall beside the CPR pair", 0.15f, -4.9f, 0.9f, 0.5f, 0f));
                    // The lane runs from the W2 door to the W9 door; south of the W9 door the corridor is a dead end (the bed park).
                    z.Add(("the lane of the corridor", 1.0f, -6.8f, 2.0f, 10.85f, 0f));
                    break;
                case "W2":
                    z.Add(("the W14 doorway", 0.15f, 11.45f, 1.2f, 14.05f, 0f));
                    z.Add(("the fire door to W5 and its lever", 0.15f, 11.15f, 2.8f, 12.2f, 0f));
                    z.Add(("the hidden door to H9", 2.7f, 12.8f, 5.3f, 13.85f, 0f));
                    z.Add(("the W3 door", 11.7f, 12.8f, 14.7f, 13.85f, 0f));
                    z.Add(("the W4 door", 20.7f, 12.8f, 23.3f, 13.85f, 0f));
                    z.Add(("the W15 doorway", 22.8f, 11.45f, 23.85f, 14.05f, 0f));
                    z.Add(("the lift door and its arrival strip", 16.5f, 11.15f, 19.5f, 12.2f, 0f));
                    z.Add(("the line of fire west of the post (low things only)", 0.15f, 11.9f, 16.5f, 13.2f, 1.1f));
                    z.Add(("the middle of the corridor (the NavMesh)", 0.15f, 12.1f, 23.85f, 12.9f, 0f));
                    break;
                case "G1":
                    z.Add(("the front of the save machine", 0.83f, 0.6f, 1.6f, 1.4f, 0f));
                    z.Add(("the front of the gear panel", 0.15f, 2.75f, 1.3f, 3.65f, 0f));
                    z.Add(("the double slides to G13b", 1.8f, 0.15f, 4.2f, 1.2f, 0f));
                    z.Add(("the stair door to S1", 1.45f, 4.1f, 3.55f, 4.85f, 0f));
                    z.Add(("the door to G20", 3.85f, 1.45f, 4.85f, 3.55f, 0f));
                    z.Add(("the middle of the landing", 1.4f, 1.4f, 3.6f, 3.9f, 0f));
                    break;
            }
            return z;
        }

        /// <summary>The post guards of round 732 (plan, the frame of W2's [Props]) and the clear radius round each (the build session's note: 1.2 m).</summary>
        public static readonly (string name, Vector2 at, float radius)[] Posts = { ("W2_Post_A", new Vector2(16.9f, 12.4f), 1.2f), ("W2_Post_B", new Vector2(19.3f, 13.0f), 1.2f) };

        /// <summary>The free width a corridor keeps between the faces of two floor props on facing walls (the NavMesh keeps 0.5 m off each: 0.9 m).</summary>
        public const float WalkwayGap = 1.9f;
        /// <summary>How far along the wall two props on facing walls count as facing (each side).</summary>
        public const float FacingSlack = 0.3f;
        private static readonly Regex NotAFloorProp = new Regex(@"Door|Lever|Lift|Card_Reader|^Sign_|Sprinkler|Save_|Gear_Panel|^\[");

        /// <summary>
        /// The walkway rule and the overhang rule (the fault of 2026-12-14: DemoTests.AFigureThatCowers failed). In W5 the bank of seats
        /// on the west wall and the bin across from it on the east wall left 0.8 m of NavMesh, and the drug cabinet stuck out 0.25 m over
        /// the free floor at head height (a breakable gets its collider at runtime, after the bake). Guard_A stalled there on his retreat and
        /// cowered 4.0 m from her. So:
        /// - in the corridors W5 and W2, two floor props on facing walls keep WalkwayGap between their faces (the dead end of W5 south
        ///   of the W9 door is not a way);
        /// - a wall thing that sticks out more than 0.12 m between 0.5 and 2.0 m over the floor hangs over a floor prop (a cabinet over a
        ///   bed, a box over a sign), never over the free floor.
        /// </summary>
        private static string Walkway(Ctx c, GameObject g, List<GameObject> others)
        {
            Bounds b = Act1Audit.Bounds(g);
            float bottom = b.min.y - c.floorY;
            Vector3 lo = c.Plan(b.min), hi = c.Plan(b.max);
            Vector3 rlo = c.Plan(new Vector3(c.west, 0f, c.south)), rhi = c.Plan(new Vector3(c.east, 0f, c.north));
            bool FloorProp(GameObject o, out Vector3 olo, out Vector3 ohi)
            {
                Bounds ob = Act1Audit.Bounds(o);
                olo = c.Plan(ob.min); ohi = c.Plan(ob.max);
                return ob.size != Vector3.zero && ob.min.y - c.floorY < 0.5f && !NotAFloorProp.IsMatch(o.name);
            }
            if (bottom >= 0.5f && bottom < 2.0f)
            {
                // The wall it is on: the nearest inner face; its depth: its size along that wall's normal.
                float dw = lo.x - rlo.x, de = rhi.x - hi.x, ds = lo.z - rlo.z, dn = rhi.z - hi.z;
                float near = Mathf.Min(dw, de, ds, dn);
                float depth = near == dw || near == de ? hi.x - lo.x : hi.z - lo.z;
                if (depth <= 0.12f) return null;
                foreach (GameObject o in others)
                {
                    if (!FloorProp(o, out Vector3 olo, out Vector3 ohi)) continue;
                    if (olo.x < hi.x + 0.05f && ohi.x > lo.x - 0.05f && olo.z < hi.z + 0.05f && ohi.z > lo.z - 0.05f) return null;
                }
                return $"{g.name} sticks out {depth:0.00} m at {bottom:0.00} m over the free floor (it must hang over a floor prop)";
            }
            if (bottom >= 0.5f || (c.room.id != "W5" && c.room.id != "W2")) return null;
            bool alongZ = c.room.id == "W5"; // W5 runs north-south (walls west and east), W2 east-west (walls south and north)
            if (alongZ && hi.z < -6.8f) return null; // the dead end of W5
            float mid = alongZ ? (rlo.x + rhi.x) * 0.5f : (rlo.z + rhi.z) * 0.5f;
            float a0 = alongZ ? lo.z : lo.x, a1 = alongZ ? hi.z : hi.x;
            bool low = alongZ ? (lo.x + hi.x) * 0.5f < mid : (lo.z + hi.z) * 0.5f < mid; // on the west (W5) or the south (W2) wall
            float face = alongZ ? (low ? hi.x : lo.x) : (low ? hi.z : lo.z);
            foreach (GameObject o in others)
            {
                if (!FloorProp(o, out Vector3 olo, out Vector3 ohi)) continue;
                float b0 = alongZ ? olo.z : olo.x, b1 = alongZ ? ohi.z : ohi.x;
                if (b0 > a1 + FacingSlack || b1 < a0 - FacingSlack) continue;
                bool oLow = alongZ ? (olo.x + ohi.x) * 0.5f < mid : (olo.z + ohi.z) * 0.5f < mid;
                if (oLow == low) continue;
                float oFace = alongZ ? (oLow ? ohi.x : olo.x) : (oLow ? ohi.z : olo.z);
                float gap = Mathf.Abs(oFace - face);
                if (gap < WalkwayGap) return $"{g.name} leaves {gap:0.00} m to {o.name} across the corridor (the walkway needs {WalkwayGap} m)";
            }
            return null;
        }

        /// <summary>The first clear zone or post the prop covers, or null.</summary>
        private static string ZoneFault(Ctx c, GameObject g)
        {
            Bounds b = Act1Audit.Bounds(g);
            Vector3 lo = c.Plan(b.min), hi = c.Plan(b.max);
            float top = b.max.y - c.floorY;
            // A wall thing high over the floor (a clock, a camera, a card over 1.3 m) stands over no floor; so does a flat thing on a wall
            // (a board, a card: 0.12 m deep at most) 0.5 m or more over the floor. The touch test keeps them off the doors and levers.
            if (b.min.y - c.floorY > 1.3f) return null;
            if (b.min.y - c.floorY >= 0.5f && Mathf.Min(hi.x - lo.x, hi.z - lo.z) <= 0.12f) return null;
            foreach ((string what, float x0, float z0, float x1, float z1, float maxTop) in Zones(c.room.id))
            {
                if (lo.x >= x1 || hi.x <= x0 || lo.z >= z1 || hi.z <= z0 || top <= maxTop) continue;
                return $"{g.name} is in {what} (x {lo.x:0.00}..{hi.x:0.00}, z {lo.z:0.00}..{hi.z:0.00}, top {top:0.00})";
            }
            if (c.room.id != "W2") return null;
            foreach ((string name, Vector2 at, float radius) in Posts)
            {
                float dx = Mathf.Max(lo.x - at.x, 0f, at.x - hi.x), dz = Mathf.Max(lo.z - at.y, 0f, at.y - hi.z);
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist < radius) return $"{g.name} is {dist:0.00} m from {name} (the clear radius {radius} m)";
            }
            return null;
        }

        /// <summary>A FAULT line for each kept prop that covers a clear zone or a post (Judge leaves those out; the ward slice is not judged).</summary>
        private static int Check(Ctx c)
        {
            int faults = 0;
            foreach (GameObject g in c.made)
            {
                string why = ZoneFault(c, g);
                if (why == null) continue;
                c.log.AppendLine($"FAULT {c.room.id} {why}");
                faults++;
            }
            return faults;
        }

        // ── The report and the measures ────────────────────────────

        private static string F(Vector3 v) => $"{v.x:0.00},{v.y:0.00},{v.z:0.00}";

        /// <summary>The three rooms as they stand: the room box, the exits, the cameras, every thing under [Props], [Figures] and [Story].</summary>
        private static string Report()
        {
            var sb = new StringBuilder();
            foreach (Room r in Rooms())
            {
                Transform props = r.transform.Find("[Props]");
                sb.AppendLine($"ROOM {r.id} origin {F(r.transform.position)} rect {r.rect} floor {r.BaseY:0.00} props origin {(props != null ? F(props.position) : "none")}");
                foreach (Room.Exit e in r.exits) sb.AppendLine($"  exit to {e.to}: mouth {F(r.transform.TransformPoint(e.mouth))} out {F(e.outward)} width {e.width:0.00}");
                foreach (FixedCamera cam in r.GetComponentsInChildren<FixedCamera>(true).OrderBy(x => x.name))
                    sb.AppendLine($"  camera {cam.name}: {F(cam.transform.position)} yaw {cam.transform.eulerAngles.y:0} pitch {cam.transform.eulerAngles.x:0} fov {cam.fieldOfView:0}");
                foreach (string group in new[] { "[Props]", "[Figures]", "[Story]" })
                {
                    Transform g = r.transform.Find(group);
                    if (g == null) continue;
                    foreach (Transform t in g.Cast<Transform>().OrderBy(x => x.name))
                    {
                        Bounds b = Act1Audit.Bounds(t.gameObject);
                        Vector3 lo = props != null ? props.InverseTransformPoint(b.min) : b.min, hi = props != null ? props.InverseTransformPoint(b.max) : b.max;
                        string cols = string.Join(",", t.GetComponentsInChildren<Collider>(true).Where(x => x.enabled && !x.isTrigger).Select(x => x.GetType().Name).Distinct());
                        sb.AppendLine($"  {group} {t.name}: plan x {lo.x:0.00}..{hi.x:0.00} z {lo.z:0.00}..{hi.z:0.00} y {b.min.y - r.BaseY:0.00}..{b.max.y - r.BaseY:0.00} at {F(t.position)} colliders [{cols}]");
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>For each camera of the three rooms: the frame fill (the frame rule) and the lens; the floor points of the rooms out of frame.</summary>
        private static string Measure(string stage)
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            int solid = 1 << LayerMask.NameToLayer("Default");
            List<Room> rooms = Rooms().ToList();
            int proxies = CameraCoverage.MakeSightProxies();
            try
            {
                foreach (Room r in rooms)
                    foreach (FixedCamera cam in r.GetComponentsInChildren<FixedCamera>(true).OrderBy(x => x.name))
                    {
                        Transform t = cam.transform;
                        float fill = CameraCoverage.FrameFill(t.position, t.rotation, cam.fieldOfView, solid, CameraCoverage.WallNear, r.BaseY, r);
                        float limit = DemoRoom.LimitOf(r, cam.name);
                        bool lens = CameraCoverage.LensClear(t.position, t.rotation, cam.fieldOfView, solid);
                        sb.AppendLine($"{S.Tag} {stage}\t{r.id}\t{cam.name}\tfill {fill:P0}\tlimit {limit:P0}\t{(fill >= limit ? "OVER" : "ok")}\tlens {(lens ? "clear" : "BLOCKED")}");
                    }
            }
            finally { CameraCoverage.DropSightProxies(); }
            Physics.SyncTransforms();
            CameraCoverage.Report rep = CameraCoverage.Check(null, CameraCoverage.GameRoomNear, false);
            var ours = new Dictionary<string, List<string>>();
            foreach (Room r in rooms) ours[r.id] = new List<string>();
            int total = 0;
            foreach (string line in rep.Uncovered)
            {
                // "19.1,-36.4 camera", or "19,1,-36,4 camera" on a PC with a decimal comma.
                System.Text.RegularExpressions.Match at = System.Text.RegularExpressions.Regex.Match(line, @"^(-?\d+)[.,](\d),(-?\d+)[.,](\d) ");
                if (!at.Success) { sb.AppendLine($"{S.Tag} {stage} uncovered, the place is not read: {line}"); continue; }
                float Num(int k) => float.Parse(at.Groups[k].Value + "." + at.Groups[k + 1].Value, System.Globalization.CultureInfo.InvariantCulture);
                float x = Num(1), z = Num(3);
                foreach (Room r in rooms)
                {
                    Vector3 o = r.transform.position;
                    if (x >= o.x + r.rect.x && x <= o.x + r.rect.z && z >= o.z + r.rect.y && z <= o.z + r.rect.w) { ours[r.id].Add(line); total++; }
                }
            }
            sb.AppendLine($"{S.Tag} {stage} coverage: {rep.Uncovered.Count} of {rep.Total} floor points of the level out of frame (edit mode); in {string.Join(", ", S.RoomIds)}: {total}");
            foreach (KeyValuePair<string, List<string>> p in ours)
                foreach (string line in p.Value) sb.AppendLine($"{S.Tag} {stage} uncovered {p.Key}: {line}");
            return sb.ToString();
        }

        /// <summary>A NavMesh path between every two exits of each room (0.7 m inside), and from each post of W2 to each W2 exit.</summary>
        private static string Paths()
        {
            var sb = new StringBuilder();
            foreach (Room r in Rooms())
            {
                var points = r.exits.Select(e => (e.to, at: r.transform.TransformPoint(e.mouth - e.outward.normalized * 0.7f))).ToList();
                if (r.id == "W2")
                {
                    Transform props = r.transform.Find("[Props]");
                    foreach ((string name, Vector2 at, float _) in Posts) points.Add((name, props.TransformPoint(new Vector3(at.x, 0f, at.y))));
                }
                for (int i = 0; i < points.Count; i++)
                    for (int j = i + 1; j < points.Count; j++)
                    {
                        string line = $"{r.id} {points[i].Item1} > {points[j].Item1}: ";
                        if (!NavMesh.SamplePosition(points[i].Item2, out NavMeshHit a, 1.2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(points[j].Item2, out NavMeshHit b, 1.2f, NavMesh.AllAreas))
                        { sb.AppendLine(line + "NO NAVMESH at an end"); continue; }
                        var path = new NavMeshPath();
                        NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                        float length = 0f;
                        for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                        sb.AppendLine(line + $"{path.status} {length:0.0} m (straight {Vector3.Distance(a.position, b.position):0.0} m)");
                    }
            }
            return sb.ToString();
        }

        // ── The stills ──────────────────────────────────────────────

        /// <summary>The stills of the saved scene from the stock tool (Act1Stills.Room: every fixed camera of the room, Lucy hidden, the far lamps off), copied to the stage folder.</summary>
        private static void CopyStills(string stage)
        {
            string dest = Path.Combine(S.StillsRoot, stage);
            Directory.CreateDirectory(dest);
            int n = 0;
            string only = System.Environment.GetEnvironmentVariable("GB_DRESS_ROOMS"); // "G7,G10": only these rooms
            foreach (string id in S.RoomIds)
            {
                if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(id)) continue;
                EditorUtility.UnloadUnusedAssetsImmediate(); // Room opens the scene again for each room: free the last one
                Act1Stills.Room(id, new (string, Vector3, Vector3, float)[0]);
                string src = Path.GetFullPath($"runs/stills/{id}");
                if (!Directory.Exists(src)) continue;
                foreach (string f in Directory.GetFiles(src, "*.png"))
                {
                    File.Copy(f, Path.Combine(dest, $"{id}_{Path.GetFileName(f)}"), true);
                    n++;
                }
                Directory.Delete(src, true);
            }
            Debug.Log($"{S.Tag} {n} stills ({stage}) in {dest}");
        }

        /// <summary>The same frames of the open scene (the dry run is not saved, so Act1Stills.Room cannot read it): the far lamps off, Lucy hidden.</summary>
        private static void Stills(string stage)
        {
            string dest = Path.Combine(S.StillsRoot, stage);
            Directory.CreateDirectory(dest);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            int n = 0;
            foreach (Room room in Rooms().ToList())
            {
                var near = new HashSet<string> { room.id };
                if (room.neighbours != null) near.UnionWith(room.neighbours);
                var off = new List<Light>();
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    Room lr = l.GetComponentInParent<Room>(true);
                    if (lr != null && !near.Contains(lr.id) && l.enabled) { l.enabled = false; off.Add(l); }
                }
                foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(x => x.name))
                {
                    Shot(Path.Combine(dest, $"{room.id}_{fc.name}.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView);
                    n++;
                }
                foreach (Light l in off) l.enabled = true;
            }
            Debug.Log($"{S.Tag} {n} stills ({stage}) in {dest}");
        }

        /// <summary>One frame at 1280 x 720 (as Act1Stills.Shot).</summary>
        private static void Shot(string file, Vector3 at, Quaternion rot, float fov)
        {
            const int w = 1280, h = 720;
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = FixedCamera.NearClip; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
    }
}
#endif
