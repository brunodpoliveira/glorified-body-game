#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The four one-way shortcut doors of round 598 (Bruno: build all four): SC1 G17b to G9b, SC2 G18 to G10, SC3 G16 to G4, SC4 W11 to W12.
    /// Each is a jammed fire door with its lever on the first room's side only: she opens it from there, and the way back is short.
    /// </summary>
    public static class Act1Shortcuts
    {
        /// <summary>The doors: the id, the room with the lever, the room on the far side, the wall of the first room (N, S, E, W).</summary>
        public static readonly (string id, string from, string to, char side)[] Doors =
        {
            ("SC1", "G17b", "G9b", 'W'), ("SC2", "G18", "G10", 'S'), ("SC3", "G16", "G4", 'E'), ("SC4", "W11", "W12", 'E'),
        };

        /// <summary>
        /// Where each door stands on its wall, in the first room's plan metres along the wall (x for N and S, z for E and W), the side the
        /// leaf slides to (+1 or -1, as BreakableAssets.Door), and how deep the way through is past the wall line into the far room (m): the
        /// round chapel G4 stands up to 1 m inside its west wall. PROPOSED places (round 598, Bruno: "build all four"; the probe of
        /// 2026-12-07, runs/sc_probe.txt):
        /// SC1 on G17b's west wall at z -44.6 (world): between the rack of G9b and the desk of G17b, clear of the G9b service exit at -41.8;
        /// SC2 on G18's south wall at x 48.4: in the 3 m it shares with G10, west of the G10 hot counter;
        /// SC3 on G16's east wall at z -20.0: where the chapel ring comes closest (0.8 m), clear of the G16 fuse box (Moves opens the aisle);
        /// SC4 on W11's east wall at z -12.85: south of the W12 stairs down (the W12 rails are cut).
        /// </summary>
        public static readonly Dictionary<string, (float at, int pocket, float depth)> Places = new Dictionary<string, (float, int, float)>
        {
            { "SC1", (-13.6f, -1, 0.2f) }, { "SC2", (35.9f, 1, 0.2f) }, { "SC3", (11.0f, 1, 1.3f) }, { "SC4", (-12.85f, 1, 0.2f) },
        };

        /// <summary>
        /// The props of the far room that a door moves first, each turned round the room's centre by an angle (degrees, + to the north on a
        /// west wall). SC3 (PROPOSED): the verse board, its plate and the gear go 24 degrees along the chapel ring, and pews 4 and 5 turn 7
        /// degrees apart: the door opens on an aisle 1.5 m wide, not on a gap of 0.5 m.
        /// </summary>
        public static readonly Dictionary<string, (string prop, float angle)[]> Moves = new Dictionary<string, (string, float)[]>
        {
            { "SC3", new[] { ("Verse_Board", 24f), ("Sign_Verse", 24f), ("Gear", 24f), ("Gear_Model", 24f), ("Pew_4", -7f), ("Pew_4_Model", -7f), ("Pew_5", 7f), ("Pew_5_Model", 7f) } },
        };

        /// <summary>The middle of the doorway on the floor, in world metres.</summary>
        public static Vector3 Mouth(string id, Room from, Room to, char side)
        {
            (float line, float a, float b) = Shared(from, to, side);
            bool alongX = side == 'N' || side == 'S';
            Vector3 p = from.transform.TransformPoint(alongX ? new Vector3(Places[id].at, 0f, 0f) : new Vector3(0f, 0f, Places[id].at));
            return alongX ? new Vector3(p.x, from.transform.position.y, line) : new Vector3(line, from.transform.position.y, p.z);
        }

        public const float Width = 1.6f;
        public static string DoorName(string from, string to) => $"FireDoor_{from}_{to}";

        /// <summary>
        /// SC2 in the dining hall lock (round 729, Bruno: "SC2 in the Dining Hall lock: shut until breaker"): its lever refuses while the
        /// shutters of G18 are down and the breaker DB-G18 is off (FireDoor.leverHoldFlag). The other shortcuts do not wait.
        /// </summary>
        public static void Hold(FireDoor door, string id)
        {
            door.leverHoldFlag = id == "SC2" ? Act1DiningShutters.DownFlag : "";
            door.leverClearFlag = id == "SC2" ? Act1DiningShutters.UpFlag : "";
            EditorUtility.SetDirty(door);
        }

        /// <summary>The shared part of the wall of two rooms, in world metres: the wall line, the start and the end along it.</summary>
        public static (float line, float a, float b) Shared(Room from, Room to, char side)
        {
            Vector3 f0 = from.transform.TransformPoint(new Vector3(from.rect.x, 0f, from.rect.y)), f1 = from.transform.TransformPoint(new Vector3(from.rect.z, 0f, from.rect.w));
            Vector3 t0 = to.transform.TransformPoint(new Vector3(to.rect.x, 0f, to.rect.y)), t1 = to.transform.TransformPoint(new Vector3(to.rect.z, 0f, to.rect.w));
            bool alongX = side == 'N' || side == 'S';
            float line = side == 'N' ? Mathf.Max(f0.z, f1.z) : side == 'S' ? Mathf.Min(f0.z, f1.z) : side == 'E' ? Mathf.Max(f0.x, f1.x) : Mathf.Min(f0.x, f1.x);
            float a = alongX ? Mathf.Max(Mathf.Min(f0.x, f1.x), Mathf.Min(t0.x, t1.x)) : Mathf.Max(Mathf.Min(f0.z, f1.z), Mathf.Min(t0.z, t1.z));
            float b = alongX ? Mathf.Min(Mathf.Max(f0.x, f1.x), Mathf.Max(t0.x, t1.x)) : Mathf.Min(Mathf.Max(f0.z, f1.z), Mathf.Max(t0.z, t1.z));
            return (line, a, b);
        }

        /// <summary>Writes runs/sc_probe.txt: for each door, everything with bounds within 1.6 m of the shared wall (a read, nothing is saved).</summary>
        public static void Probe()
        {
            var sb = new StringBuilder();
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach ((string id, string fromId, string toId, char side) in Doors)
                {
                    Room from = rooms.FirstOrDefault(r => r.id == fromId), to = rooms.FirstOrDefault(r => r.id == toId);
                    if (from == null || to == null) { sb.AppendLine($"== {path} {id}: no {fromId} or {toId}"); continue; }
                    (float line, float a, float b) = Shared(from, to, side);
                    bool alongX = side == 'N' || side == 'S';
                    float y = from.transform.position.y + 1.4f; // the room's floor (floor 1 stands at y -4)
                    Vector3 centre = alongX ? new Vector3((a + b) * 0.5f, y, line) : new Vector3(line, y, (a + b) * 0.5f);
                    Vector3 size = alongX ? new Vector3(b - a + 1f, 2.6f, 3.2f) : new Vector3(3.2f, 2.6f, b - a + 1f);
                    var box = new Bounds(centre, size);
                    sb.AppendLine($"== {path} {id} {fromId} to {toId} side {side}: line {line:0.00}, shared {a:0.00} to {b:0.00}; {fromId} root {from.transform.position:F2} rect {from.rect}; {toId} root {to.transform.position:F2} rect {to.rect}");
                    sb.AppendLine($"   {fromId} exits {string.Join(", ", from.exits.Select(e => $"{e.to}@{from.transform.TransformPoint(e.mouth):F1} w{e.width:0.0}"))}");
                    sb.AppendLine($"   {toId} exits {string.Join(", ", to.exits.Select(e => $"{e.to}@{to.transform.TransformPoint(e.mouth):F1} w{e.width:0.0}"))}");
                    var seen = new HashSet<Transform>();
                    foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (r.bounds.Intersects(box) && seen.Add(r.transform)) Line(sb, r.transform, r.bounds, r.GetType().Name, r.gameObject.activeInHierarchy);
                    foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (c.bounds.Intersects(box) && seen.Add(c.transform)) Line(sb, c.transform, c.bounds, c.GetType().Name, c.gameObject.activeInHierarchy);
                    foreach (FixedCamera cam in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.GetComponentInParent<Room>(true) == from || c.GetComponentInParent<Room>(true) == to))
                        sb.AppendLine($"   camera {cam.name} at {cam.transform.position:F2} yaw {cam.transform.eulerAngles.y:0} pitch {cam.transform.eulerAngles.x:0} fov {cam.fieldOfView:0}");
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.Environment.GetEnvironmentVariable("HOME"), "MEGA/code/glorified-body-game/runs/sc_probe.txt"), sb.ToString());
            Debug.Log("[Act1Shortcuts] probe written to runs/sc_probe.txt");
        }

        public const string MeshFolder = "Assets/_Game/Art/Rooms/Shortcuts";

        /// <summary>
        /// The saved scenes (Act1, then the ward slice: it holds W11 and W12): each door once (a scene that has the door keeps it), then the
        /// exits and floors of the eight rooms in the cameras (the last camera pass of the build), then the NavMesh of the scene again.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Shortcuts.Patch. The sight of the eight rooms needs a bake after it
        /// (GB_SIGHT_ROOMS=... Act1CameraSight.Bake): a camera now sees through the doorway.
        /// </summary>
        public static void Patch()
        {
            foreach ((string path, string nav) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var touched = new List<Room>();
                foreach ((string id, string fromId, string toId, char side) in Doors)
                {
                    Room from = rooms.FirstOrDefault(r => r.id == fromId), to = rooms.FirstOrDefault(r => r.id == toId);
                    if (from == null || to == null) continue;
                    Debug.Log($"[Act1Shortcuts] {scene.name} {id}: {Build(id, from, to, side)}");
                    touched.Add(from);
                    touched.Add(to);
                }
                if (touched.Count == 0) continue;
                foreach (string line in Cameras(touched)) Debug.Log("[Act1Shortcuts] " + line);
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
                if (navRoot != null)
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, nav);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// In the build (Act1World.World, after the art passes and before the last camera pass and the NavMesh): the four doors, then every
        /// fire door lever unlit (FinalLevers, Unlit).
        /// </summary>
        public static void World(GameObject world)
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach ((string id, string fromId, string toId, char side) in Doors)
            {
                Room from = rooms.FirstOrDefault(r => r.id == fromId), to = rooms.FirstOrDefault(r => r.id == toId);
                Debug.Log($"[Act1Shortcuts] world {id}: " + (from != null && to != null ? Build(id, from, to, side) : $"no {fromId} or {toId}"));
            }
            int unlit = 0;
            foreach (DoorLever lever in Object.FindObjectsByType<DoorLever>(FindObjectsInactive.Include, FindObjectsSortMode.None)) unlit += Unlit(lever);
            Debug.Log($"[Act1Shortcuts] world: {unlit} lever materials unlit");
        }

        /// <summary>One door: the wall, its faces, the rails and the far room's lining open; the casings; the leaf; the exits.</summary>
        public static string Build(string id, Room from, Room to, char side)
        {
            string name = DoorName(from.id, to.id);
            Transform props = from.transform.Find("[Props]");
            if (props == null) return "no [Props]";
            if (props.Find(name) != null) return name + " is there";
            (float at, int pocket, float depth) = Places[id];
            bool alongX = side == 'N' || side == 'S';
            Vector3 outward = side == 'N' ? Vector3.forward : side == 'S' ? Vector3.back : side == 'E' ? Vector3.right : Vector3.left;
            (float line, float a, float b) = Shared(from, to, side);
            float floorY = from.transform.position.y;
            Vector3 alongLocal = alongX ? new Vector3(at, 0f, 0f) : new Vector3(0f, 0f, at);
            float atW = alongX ? from.transform.TransformPoint(alongLocal).x : from.transform.TransformPoint(alongLocal).z;
            if (atW - Width * 0.5f < a + 0.099f || atW + Width * 0.5f > b - 0.099f) return $"{atW:0.00} is not inside the shared wall {a:0.00} to {b:0.00}";
            float d0 = atW - Width * 0.5f, d1 = atW + Width * 0.5f, head = floorY + DemoRoom.DoorHeight;
            Vector3 mouth = alongX ? new Vector3(atW, floorY, line) : new Vector3(line, floorY, atW);
            // The way through: the doorway's width, from the floor to the head, from the first room's face to the far room's lining.
            float n0 = -0.2f, n1 = depth; // along outward, from the wall line
            Bounds way = WayBox(mouth, outward, alongX, d0 + 0.02f, d1 - 0.02f, n0, n1, floorY + 0.05f, head - 0.05f);
            var log = new List<string>();
            int cut = 0, hidden = 0;
            if (Moves.TryGetValue(id, out (string prop, float angle)[] moves)) log.AddRange(Move(to, moves));
            Transform[] candidates = new[] { from, to }.SelectMany(r => r.GetComponentsInChildren<Renderer>(false)).Select(r => r.transform)
                .Where(t => t.GetComponentInParent<FireDoor>() == null && !t.name.StartsWith("Face_Floor") && !t.name.StartsWith("Face_Ceiling") && t.name != "Floor" && t.name != "Ceiling")
                .Distinct().ToArray();
            foreach (Transform t in candidates)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r == null || !r.bounds.Intersects(way)) continue;
                if (t.GetComponentInParent<Room>(true).transform.Find("[Props]") is Transform p && t.IsChildOf(p) && !IsRail(t))
                {
                    log.Add("in the way, left: " + t.name);
                    continue;
                }
                RoomFace face = t.GetComponent<RoomFace>();
                if (face != null) { CutFace(face, id, mouth, alongX, d0, d1, head); cut++; continue; }
                MeshFilter mf = t.GetComponent<MeshFilter>();
                bool box = mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Cube") && AxisAligned(t);
                if (box) { CutBox(t, id, alongX, d0, d1, head); cut++; continue; }
                if (mf != null && mf.sharedMesh != null && AxisAligned(t) == false && r.bounds.size.magnitude < 3f)
                {
                    // A small turned piece of the chapel's lining (a panel of the ring): out of the way.
                    t.gameObject.SetActive(false);
                    hidden++;
                    log.Add("hidden " + t.name);
                    continue;
                }
                if (mf != null && mf.sharedMesh != null) { log.Add(CutMesh(t, id, way, alongX, d0, d1, head)); cut++; continue; }
                log.Add("in the way, no cut: " + t.name);
            }
            // The reveals of a deep way (the chapel): two side walls and a ceiling from the wall to the lining, in the far room's wall material.
            if (depth > 0.5f) Reveals(to, id, mouth, outward, alongX, d0, d1, head, depth);
            Casings(from, id, mouth, outward, alongX, d0, d1, head);
            FireDoor door = GlorifiedBody.Editor.Destruction.BreakableAssets.Door(props.gameObject, name, mouth, outward, Width, DemoRoom.DoorHeight, DemoRoom.Wall, pocket,
                DemoRoom.Grey(0.34f), DemoRoom.Grey(0.5f), DemoRoom.Colour("fire_band", new Color(0.55f, 0.12f, 0.1f)), DemoRoom.Grey(0.12f),
                DemoRoom.Colour("fire_lever", new Color(0.85f, 0.15f, 0.1f)), DemoRoom.Colour("jam_bar", new Color(0.8f, 0.66f, 0.18f)),
                startsJammed: true, leverSide: -1, canBreak: false);
            Hold(door, id);
            string lever = LeverInside(door, from, mouth, alongX);
            if (lever != "") log.Add(lever);
            log.Add(FinalLevers(door));
            int looks = LookOf(door);
            // The exits: each room lists the doorway (the cameras' exit pass, the walk tests, the map).
            AddExit(from, to.id, mouth, outward);
            AddExit(to, from.id, mouth, -outward);
            return $"{name} at {mouth:F2} (along {d0:0.00} to {d1:0.00}), {cut} pieces cut, {hidden} hidden, {looks} renderers in the look of FireDoor_W6_W14" + (log.Count > 0 ? "; " + string.Join("; ", log) : "");
        }

        /// <summary>Turns props of a room round its centre (Moves), and names any other prop of the room that a moved one now touches.</summary>
        private static List<string> Move(Room room, (string prop, float angle)[] moves)
        {
            var log = new List<string>();
            Transform props = room.transform.Find("[Props]");
            if (props == null) return log;
            Vector3 centre = room.transform.TransformPoint(new Vector3((room.rect.x + room.rect.z) * 0.5f, 0f, (room.rect.y + room.rect.w) * 0.5f));
            var moved = new List<Transform>();
            foreach ((string prop, float angle) in moves)
            {
                Transform t = props.Find(prop);
                if (t == null) { log.Add("no " + prop + " to move"); continue; }
                t.RotateAround(centre, Vector3.up, angle);
                EditorUtility.SetDirty(t);
                moved.Add(t);
            }
            Physics.SyncTransforms();
            foreach (Transform t in moved)
            {
                Renderer[] own = t.GetComponentsInChildren<Renderer>();
                if (own.Length == 0) continue;
                Bounds b = own[0].bounds;
                foreach (Renderer r in own) b.Encapsulate(r.bounds);
                b.Expand(-0.05f);
                foreach (Renderer r in props.GetComponentsInChildren<Renderer>())
                    if (!moved.Any(m => r.transform.IsChildOf(m)) && r.bounds.Intersects(b) && r.bounds.max.y > b.min.y + 0.1f)
                        log.Add($"{t.name} now touches {r.name}");
            }
            log.Add($"moved {moved.Count} props round {centre:F1}");
            return log;
        }

        private static bool IsRail(Transform t) => t.name.Contains("Rail") || t.name.Contains("rail");

        private static bool AxisAligned(Transform t)
        {
            Vector3 e = t.rotation.eulerAngles;
            bool Right(float v) => Mathf.Abs(Mathf.DeltaAngle(v, Mathf.Round(v / 90f) * 90f)) < 0.5f;
            return Right(e.x) && Right(e.y) && Right(e.z);
        }

        private static Bounds WayBox(Vector3 mouth, Vector3 outward, bool alongX, float d0, float d1, float n0, float n1, float y0, float y1)
        {
            Vector3 p0 = mouth + outward * n0, p1 = mouth + outward * n1;
            var b = new Bounds();
            b.SetMinMax(alongX ? new Vector3(d0, y0, Mathf.Min(p0.z, p1.z)) : new Vector3(Mathf.Min(p0.x, p1.x), y0, d0),
                        alongX ? new Vector3(d1, y1, Mathf.Max(p0.z, p1.z)) : new Vector3(Mathf.Max(p0.x, p1.x), y1, d1));
            return b;
        }

        /// <summary>A box in two round the doorway, and a lintel over it (along the wall's axis). The old box is hidden.</summary>
        private static void CutBox(Transform t, string id, bool alongX, float d0, float d1, float head)
        {
            Bounds b = t.GetComponent<Renderer>().bounds;
            float lo = alongX ? b.min.x : b.min.z, hi = alongX ? b.max.x : b.max.z;
            foreach ((string suffix, float u0, float u1, float v0, float v1) in new[] { ("a", lo, d0, b.min.y, b.max.y), ("b", d1, hi, b.min.y, b.max.y), ("h", Mathf.Max(lo, d0), Mathf.Min(hi, d1), head, b.max.y) })
            {
                if (u1 - u0 < 0.01f || v1 - v0 < 0.01f) continue;
                GameObject c = Object.Instantiate(t.gameObject, t.parent);
                c.name = $"{t.name}__{id}{suffix}";
                c.transform.rotation = Quaternion.identity;
                Vector3 centre = alongX ? new Vector3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, b.center.z) : new Vector3(b.center.x, (v0 + v1) * 0.5f, (u0 + u1) * 0.5f);
                Vector3 size = alongX ? new Vector3(u1 - u0, v1 - v0, b.size.z) : new Vector3(b.size.x, v1 - v0, u1 - u0);
                c.transform.position = centre;
                Vector3 ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
                c.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            }
            t.gameObject.SetActive(false);
        }

        /// <summary>A face in two round the doorway, and the face over it (in the face's own plane). The old face is hidden.</summary>
        private static void CutFace(RoomFace f, string id, Vector3 mouth, bool alongX, float d0, float d1, float head)
        {
            Transform t = f.transform;
            Vector3 w0 = alongX ? new Vector3(d0, head, t.position.z) : new Vector3(t.position.x, head, d0);
            Vector3 w1 = alongX ? new Vector3(d1, head, t.position.z) : new Vector3(t.position.x, head, d1);
            Vector3 l0 = t.InverseTransformPoint(w0), l1 = t.InverseTransformPoint(w1);
            float x0 = Mathf.Min(l0.x, l1.x), x1 = Mathf.Max(l0.x, l1.x), hw = f.width * 0.5f, hh = f.height * 0.5f;
            float yHead = Mathf.Clamp(l0.y, -hh, hh);
            foreach ((string suffix, float u0, float u1, float v0, float v1) in new[] { ("a", -hw, x0, -hh, hh), ("b", x1, hw, -hh, hh), ("h", Mathf.Max(-hw, x0), Mathf.Min(hw, x1), yHead, hh) })
            {
                if (u1 - u0 < 0.01f || v1 - v0 < 0.01f) continue;
                GameObject c = Object.Instantiate(t.gameObject, t.parent);
                c.name = $"{t.name}__{id}{suffix}";
                c.transform.position = t.TransformPoint(new Vector3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, 0f));
                RoomFace g = c.GetComponent<RoomFace>();
                g.width = u1 - u0;
                g.height = v1 - v0;
                g.uvOffset = f.uvOffset + new Vector2(u0 + hw, v0 + hh);
                g.Build();
                EditorUtility.SetDirty(g);
            }
            t.gameObject.SetActive(false);
        }

        /// <summary>
        /// A model in the way (the chapel's ring): a copy of its mesh (an asset of its own) with the doorway cut out. Each triangle that meets the
        /// way is clipped: the parts beside the doorway (along the wall) and over its head stay, the part in the opening goes. 2026-12-07: the
        /// first cut dropped whole triangles by their centre, and thin strips of the ring stayed across the SC3 opening.
        /// </summary>
        private static string CutMesh(Transform t, string id, Bounds way, bool alongX, float d0, float d1, float head)
        {
            MeshFilter mf = t.GetComponent<MeshFilter>();
            Mesh src = mf.sharedMesh;
            Bounds near = way;
            near.Expand(new Vector3(0.02f, 0f, 0.02f));
            var pos = new List<Vector3>(); src.GetVertices(pos);
            var nrm = new List<Vector3>(); src.GetNormals(nrm);
            var tan = new List<Vector4>(); src.GetTangents(tan);
            var uv0 = new List<Vector2>(); src.GetUVs(0, uv0);
            var uv1 = new List<Vector2>(); src.GetUVs(1, uv1);
            var col = new List<Color>(); src.GetColors(col);
            bool hasN = nrm.Count == pos.Count, hasT = tan.Count == pos.Count, has0 = uv0.Count == pos.Count, has1 = uv1.Count == pos.Count, hasC = col.Count == pos.Count;
            var mesh = new Mesh { name = $"{src.name}_{id}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            int Add(int a, int b, float f)
            {
                pos.Add(Vector3.Lerp(pos[a], pos[b], f));
                if (hasN) nrm.Add(Vector3.Lerp(nrm[a], nrm[b], f).normalized);
                if (hasT) tan.Add(Vector4.Lerp(tan[a], tan[b], f));
                if (has0) uv0.Add(Vector2.Lerp(uv0[a], uv0[b], f));
                if (has1) uv1.Add(Vector2.Lerp(uv1[a], uv1[b], f));
                if (hasC) col.Add(Color.Lerp(col[a], col[b], f));
                return pos.Count - 1;
            }
            Vector3 W(int k) => t.TransformPoint(pos[k]);
            float Along(int k) { Vector3 w = W(k); return alongX ? w.x : w.z; }
            // One convex polygon (vertex indices) clipped to the half-space value(v) >= 0, with new vertices on the cut edges.
            List<int> Clip(List<int> poly, System.Func<int, float> value)
            {
                var o = new List<int>();
                for (int k = 0; k < poly.Count; k++)
                {
                    int a = poly[k], b = poly[(k + 1) % poly.Count];
                    float va = value(a), vb = value(b);
                    if (va >= 0f) o.Add(a);
                    if ((va >= 0f) != (vb >= 0f)) o.Add(Add(a, b, va / (va - vb)));
                }
                return o;
            }
            int removed = 0, clipped = 0;
            var subs = new List<List<int>>();
            int count = src.vertexCount;
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                int[] tris = src.GetTriangles(sub);
                var keep = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    var tb = new Bounds(W(tris[i]), Vector3.zero);
                    tb.Encapsulate(W(tris[i + 1]));
                    tb.Encapsulate(W(tris[i + 2]));
                    if (!tb.Intersects(near) || tb.min.y >= head - 0.001f)
                    {
                        keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                        continue;
                    }
                    var tri = new List<int> { tris[i], tris[i + 1], tris[i + 2] };
                    // The three parts that stay: before the doorway, after it, and over its head between its sides.
                    var parts = new[]
                    {
                        Clip(tri, k => d0 - Along(k)),
                        Clip(tri, k => Along(k) - d1),
                        Clip(Clip(Clip(tri, k => Along(k) - d0), k => d1 - Along(k)), k => W(k).y - head),
                    };
                    int kept = 0;
                    foreach (List<int> poly in parts)
                    {
                        if (poly.Count < 3) continue;
                        for (int k = 1; k + 1 < poly.Count; k++) { keep.Add(poly[0]); keep.Add(poly[k]); keep.Add(poly[k + 1]); }
                        kept++;
                    }
                    if (kept == 0) removed++; else clipped++;
                }
                subs.Add(keep);
            }
            mesh.SetVertices(pos);
            if (hasN) mesh.SetNormals(nrm);
            if (hasT) mesh.SetTangents(tan);
            if (has0) mesh.SetUVs(0, uv0);
            if (has1) mesh.SetUVs(1, uv1);
            if (hasC) mesh.SetColors(col);
            mesh.subMeshCount = subs.Count;
            for (int sub = 0; sub < subs.Count; sub++) mesh.SetTriangles(subs[sub], sub);
            mesh.RecalculateBounds();
            System.IO.Directory.CreateDirectory(MeshFolder);
            string path = $"{MeshFolder}/{t.name}_{id}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            AssetImporter importer = AssetImporter.GetAtPath(path);
            if (importer != null) { importer.userData = "src:" + GlobalObjectId.GetGlobalObjectIdSlow(src); importer.SaveAndReimport(); }
            mf.sharedMesh = mesh;
            MeshCollider mc = t.GetComponent<MeshCollider>();
            if (mc != null) mc.sharedMesh = mesh;
            // A box collider keeps the whole box, so the doorway stays shut (SC3: the chapel panel 26). The cut mesh becomes its collider.
            BoxCollider bc = t.GetComponent<BoxCollider>();
            if (bc != null)
            {
                Object.DestroyImmediate(bc);
                if (mc == null) mc = t.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            EditorUtility.SetDirty(t.gameObject);
            return $"{t.name}: {removed} triangles out, {clipped} clipped, {pos.Count - count} new vertices ({path})";
        }

        /// <summary>
        /// The doorway of a built door cut again with the clipping CutMesh (2026-12-07, SC3): each model of the two rooms that holds a cut
        /// mesh of this door gets its original mesh back (the asset of the same name outside MeshFolder), then the new cut. The rest stays.
        /// Batch: GB_SC_RECUT=SC3 tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Shortcuts.Recut (then the NavMesh of the scene again).
        /// </summary>
        public static void Recut()
        {
            string want = System.Environment.GetEnvironmentVariable("GB_SC_RECUT") ?? "SC3";
            foreach ((string path, string nav) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                bool any = false;
                foreach ((string id, string fromId, string toId, char side) in Doors.Where(d => d.id == want))
                {
                    Room from = rooms.FirstOrDefault(r => r.id == fromId), to = rooms.FirstOrDefault(r => r.id == toId);
                    if (from == null || to == null) continue;
                    (float at, int pocket, float depth) = Places[id];
                    bool alongX = side == 'N' || side == 'S';
                    Vector3 outward = side == 'N' ? Vector3.forward : side == 'S' ? Vector3.back : side == 'E' ? Vector3.right : Vector3.left;
                    Vector3 mouth = Mouth(id, from, to, side);
                    float atW = alongX ? mouth.x : mouth.z, d0 = atW - Width * 0.5f, d1 = atW + Width * 0.5f, head = mouth.y + DemoRoom.DoorHeight;
                    Bounds way = WayBox(mouth, outward, alongX, d0 + 0.02f, d1 - 0.02f, -0.2f, depth, mouth.y + 0.05f, head - 0.05f);
                    foreach (MeshFilter mf in new[] { from, to }.SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true)))
                    {
                        Mesh m = mf.sharedMesh;
                        string mp = m != null ? AssetDatabase.GetAssetPath(m) : "";
                        if (m == null || !mp.StartsWith(MeshFolder) || !m.name.EndsWith("_" + id)) continue;
                        string baseName = m.name.Substring(0, m.name.Length - id.Length - 1);
                        Mesh original = Original(m, baseName);
                        if (original == null) { Debug.LogWarning($"[Act1Shortcuts] recut {id}: no original mesh {baseName} for {mf.name}"); continue; }
                        mf.sharedMesh = original;
                        MeshCollider mc = mf.GetComponent<MeshCollider>();
                        if (mc != null) mc.sharedMesh = original;
                        Debug.Log($"[Act1Shortcuts] recut {scene.name} {id}: {CutMesh(mf.transform, id, way, alongX, d0, d1, head)}");
                        any = true;
                    }
                }
                if (!any) continue;
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
                if (navRoot != null)
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, nav);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The mesh a cut mesh came from: the source CutMesh writes in the importer's userData; else a mesh in the art folder named as the
        /// object (or SM_ and the name with no _Model, the greybox meshes); else Unity's cube when every vertex lies in its half-metre box.
        /// </summary>
        private static Mesh Original(Mesh cut, string baseName)
        {
            string data = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(cut))?.userData ?? "";
            if (data.StartsWith("src:") && GlobalObjectId.TryParse(data.Substring(4), out GlobalObjectId gid) && GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) is Mesh fromData) return fromData;
            string sm = "SM_" + (baseName.EndsWith("_Model") ? baseName.Substring(0, baseName.Length - 6) : baseName);
            Mesh named = AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/_Game/Art" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => !p.StartsWith(MeshFolder)).Distinct()
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>()).FirstOrDefault(x => x.name == baseName || x.name == sm);
            if (named != null) return named;
            Bounds b = cut.bounds;
            if (b.min.x >= -0.501f && b.min.y >= -0.501f && b.min.z >= -0.501f && b.max.x <= 0.501f && b.max.y <= 0.501f && b.max.z <= 0.501f)
                return Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            return null;
        }

        /// <summary>
        /// The one bar of a shortcut stands on the near room's face, beside the doorway away from the pocket. Near a corner of the near room
        /// that place can lie past the room's end (SC3: G16's east wall ends 0.2 m past the doorway): then the bar goes to the other side of
        /// the doorway, over the pocket (the leaf is inside the wall). Returns what it did, or "".
        /// </summary>
        public static string LeverInside(FireDoor door, Room from, Vector3 mouth, bool alongX)
        {
            var levers = door.GetComponentsInChildren<DoorLever>(true);
            string done = "";
            foreach (DoorLever lever in levers)
            {
                Vector3 front = lever.transform.position + lever.transform.forward * 0.3f;
                if (from.Contains(new Vector3(front.x, from.BaseY + 0.1f, front.z))) continue;
                Vector3 p = lever.transform.position;
                p = alongX ? new Vector3(2f * mouth.x - p.x, p.y, p.z) : new Vector3(p.x, p.y, 2f * mouth.z - p.z);
                lever.transform.position = p;
                EditorUtility.SetDirty(lever.transform);
                Vector3 now = p + lever.transform.forward * 0.3f;
                done = $"{door.name}/{lever.name}: past the end of {from.id}, moved to the pocket side ({(from.Contains(new Vector3(now.x, from.BaseY + 0.1f, now.z)) ? "now in" : "STILL NOT in")} {from.id})";
            }
            return done;
        }

        /// <summary>
        /// The bar of a door gets the final pull station P40a (Act1Finish.Alarm: the art pass of the other fire doors runs before this patch),
        /// and the station is unlit, as every interactable (Bruno, 2026-12-04, again 2026-12-07: "ensure it has illumination like all
        /// interactables"). Returns what it did.
        /// </summary>
        public static string FinalLevers(FireDoor door)
        {
            int alarms = 0, unlit = 0;
            foreach (DoorLever lever in door.GetComponentsInChildren<DoorLever>(true))
            {
                if (Act1Finish.Alarm(lever)) alarms++;
                unlit += Unlit(lever);
            }
            return $"{door.name}: {alarms} pull stations put on, {unlit} materials made unlit";
        }

        /// <summary>The materials of a lever's pull station take their unlit copies (Act1Logs.PickupMaterial, as the pickups). The count.</summary>
        public static int Unlit(DoorLever lever)
        {
            Transform model = lever.transform.Find("Alarm_Model");
            if (model == null) return 0;
            int n = 0;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!Act1HoldFixes.Lit(mats[i])) continue;
                    mats[i] = Act1Logs.PickupMaterial(mats[i]);
                    changed = true;
                    n++;
                }
                if (changed) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); }
            }
            return n;
        }

        /// <summary>
        /// On the saved scenes with no rebuild: each shortcut bar inside its room (LeverInside), its final pull station, then every fire
        /// door lever of the scene unlit (the old ones too: the rule is for every interactable), then Recut. Batch:
        /// GB_SC_RECUT=SC3 tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Shortcuts.Mend
        /// </summary>
        public static void Mend()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                bool any = false;
                foreach ((string id, string fromId, string toId, char side) in Doors)
                {
                    Room from = rooms.FirstOrDefault(r => r.id == fromId), to = rooms.FirstOrDefault(r => r.id == toId);
                    FireDoor door = Object.FindObjectsByType<FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.name == DoorName(fromId, toId));
                    if (from == null || to == null || door == null) continue;
                    string r = LeverInside(door, from, Mouth(id, from, to, side), side == 'N' || side == 'S');
                    Debug.Log($"[Act1Shortcuts] mend {scene.name} {id}: {(r == "" ? "the bar is in " + fromId : r)}; {FinalLevers(door)}");
                    any = true;
                }
                int levers = 0, unlit = 0;
                foreach (DoorLever lever in Object.FindObjectsByType<DoorLever>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { levers++; unlit += Unlit(lever); }
                Debug.Log($"[Act1Shortcuts] mend {scene.name}: {unlit} materials unlit on {levers} fire door levers");
                any |= unlit > 0;
                if (!any) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Recut();
        }

        /// <summary>The sides and the top of a deep way, from the wall line to its depth, in the far room's wall material.</summary>
        private static void Reveals(Room to, string id, Vector3 mouth, Vector3 outward, bool alongX, float d0, float d1, float head, float depth)
        {
            Transform shell = to.transform.Find("[Room]");
            Material m = shell.GetComponentsInChildren<RoomFace>(true).Select(f => f.GetComponent<Renderer>().sharedMaterial).FirstOrDefault(x => x != null);
            float n0 = DemoRoom.Wall * 0.5f, n1 = depth, mid = (n0 + n1) * 0.5f, deep = n1 - n0, floorY = mouth.y;
            foreach ((string suffix, float along, float wide, float y0, float y1) in new[] { ("L", d0 - 0.05f, 0.1f, floorY, head + 0.1f), ("R", d1 + 0.05f, 0.1f, floorY, head + 0.1f), ("Top", (d0 + d1) * 0.5f, d1 - d0 + 0.2f, head, head + 0.1f) })
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.name = $"Reveal_{id}_{suffix}";
                c.transform.SetParent(shell, true);
                Vector3 centre = mouth + outward * mid;
                centre = alongX ? new Vector3(along, (y0 + y1) * 0.5f, centre.z) : new Vector3(centre.x, (y0 + y1) * 0.5f, along);
                c.transform.SetPositionAndRotation(centre, Quaternion.identity);
                c.transform.localScale = alongX ? new Vector3(wide, y1 - y0, deep) : new Vector3(deep, y1 - y0, wide);
                if (m != null) c.GetComponent<Renderer>().sharedMaterial = m;
                c.isStatic = true;
            }
        }

        /// <summary>The casings of the doorway on both faces, copied from a casing of the build (its material and its depth).</summary>
        private static void Casings(Room from, string id, Vector3 mouth, Vector3 outward, bool alongX, float d0, float d1, float head)
        {
            Transform src = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(t => t.name.StartsWith("Casing_") && t.name.EndsWith("_L") && t.GetComponent<Renderer>() != null);
            if (src == null) return;
            Bounds sb = src.GetComponent<Renderer>().bounds;
            float thick = Mathf.Min(sb.size.x, sb.size.z), across = Mathf.Max(sb.size.x, sb.size.z);
            Transform parent = from.transform.Find("[Room]/[Surfaces]") ?? from.transform.Find("[Room]");
            foreach ((string suffix, float along, float wide, float y0, float y1) in new[] { ("L", d0 - thick * 0.5f, thick, mouth.y, head), ("R", d1 + thick * 0.5f, thick, mouth.y, head), ("Head", (d0 + d1) * 0.5f, d1 - d0 + 2f * thick, head, head + thick) })
            {
                GameObject c = Object.Instantiate(src.gameObject, parent);
                c.name = $"Casing_{id}_{suffix}";
                c.transform.SetPositionAndRotation(alongX ? new Vector3(along, (y0 + y1) * 0.5f, mouth.z) : new Vector3(mouth.x, (y0 + y1) * 0.5f, along), Quaternion.identity);
                Vector3 size = alongX ? new Vector3(wide, y1 - y0, across) : new Vector3(across, y1 - y0, wide);
                Vector3 ps = parent.lossyScale;
                c.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            }
        }

        /// <summary>The new leaf takes the materials of the S3 door as the scene holds it (the art pass may change the greybox colours).</summary>
        private static int LookOf(FireDoor door)
        {
            FireDoor model = FireDoor.All.FirstOrDefault(d => d != null && d.name == "FireDoor_W6_W14")
                ?? Object.FindObjectsByType<FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.name == "FireDoor_W6_W14" || d.name == "FireDoor_G12_G17");
            if (model == null) return 0;
            int n = 0;
            foreach (Renderer r in door.GetComponentsInChildren<Renderer>(true))
            {
                string rel = Rel(r.transform, door.transform);
                Transform twin = model.transform.Find(rel);
                Renderer tr = twin != null ? twin.GetComponent<Renderer>() : null;
                if (tr == null) continue;
                r.sharedMaterials = tr.sharedMaterials;
                n++;
            }
            return n;
        }

        private static string Rel(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null && x != root; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        private static void AddExit(Room room, string to, Vector3 mouthWorld, Vector3 outwardWorld)
        {
            Vector3 mouth = room.transform.InverseTransformPoint(mouthWorld);
            mouth.y = 0f;
            Vector3 outward = room.transform.InverseTransformDirection(outwardWorld);
            room.exits = room.exits.Where(e => !(e.to == to && Vector3.Distance(e.mouth, mouth) < 0.5f)).Concat(new[] { new Room.Exit { mouth = mouth, outward = outward, width = Width, to = to } }).ToArray();
            if (!room.neighbours.Contains(to)) room.neighbours = room.neighbours.Concat(new[] { to }).ToArray();
            EditorUtility.SetDirty(room);
        }

        /// <summary>The last camera pass of the build on the rooms of the doors: each exit in view, the floor in frame (as Act1InductionRoom).</summary>
        private static List<string> Cameras(List<Room> touched)
        {
            GameObject world = GameObject.Find("[World]");
            var lines = new List<string>();
            if (world == null) return lines;
            Room[] rooms = touched.Distinct().ToArray();
            var added = rooms.Select(r => r.id).Where(idr => DemoRoom.FrameRule.Add(idr)).ToList();
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            try
            {
                lines.AddRange(Act1Cameras.ExitsAndFrames(Wrap(rooms), world).Select(l => "exits " + l));
            }
            finally
            {
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                foreach (string idr in added) DemoRoom.FrameRule.Remove(idr);
            }
            return lines;
        }

        /// <summary>A room builder made from each saved room, for the camera passes of the build (as Act1InductionRoom.Wrap).</summary>
        private static Dictionary<string, DemoRoom> Wrap(IEnumerable<Room> rooms)
        {
            var map = new Dictionary<string, DemoRoom>();
            System.Reflection.ConstructorInfo ctor = typeof(DemoRoom).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null,
                new[] { typeof(RoomSpec), typeof(GameObject), typeof(GlorifiedBody.Characters.CharacterCatalog), typeof(WallLedger) }, null);
            foreach (Room r in rooms)
            {
                var spec = new RoomSpec { Id = r.id, Title = r.title, Floor = r.floor, X0 = r.rect.x, Z0 = r.rect.y, X1 = r.rect.z, Z1 = r.rect.w, Height = r.height };
                var room = (DemoRoom)ctor.Invoke(new object[] { spec, r.gameObject, null, null });
                room.Cameras.AddRange(r.GetComponentsInChildren<FixedCamera>(true));
                map[r.id] = room;
            }
            return map;
        }

        private static void Line(StringBuilder sb, Transform t, Bounds b, string kind, bool on)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null && x.parent != null; x = x.parent) p = x.name + "/" + p;
            sb.AppendLine($"   {(on ? "" : "(off) ")}{p} {kind} {b.min:F2}..{b.max:F2}{(t.GetComponent<RoomFace>() != null ? " RoomFace" : "")}");
        }
    }
}
#endif
