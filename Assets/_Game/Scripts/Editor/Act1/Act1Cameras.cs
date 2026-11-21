#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The cameras of the real level are the cameras of the greybox (Bruno, round 279: "the greybox room has the cameras set
    /// up on the angle i want mostly. use them. the idea here is to setup the lighting and props just right so we can bake the
    /// best lighting for that specific angle setup"). Each camera of Demo.unity on floor 2 keeps its turn (yaw and pitch), its
    /// height and its lens; its place moves with its corner of the stretched room (the warp: a camera near a wall keeps its
    /// distance to it). Its zone: a cell zone grows with the room (its corners through the warp), a zone placed by hand keeps
    /// its size and reaches the walls it reached. Where the stretched floor falls out of every frame, the coverage rule ADDS a
    /// camera (Cam_&lt;Id&gt;_add&lt;n&gt;); it never moves a greybox camera. The 180 pass does not run: it moved cameras.
    /// </summary>
    public static class Act1Cameras
    {
        public sealed class Zone
        {
            public string Name;
            public Vector3 Centre, Size;
            public int Priority;
            public string Flag;
            public bool ShowWhenRaised;
        }

        public sealed class Cam
        {
            public string Room, Name;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Fov;
            public readonly List<Zone> Zones = new List<Zone>();
        }

        /// <summary>The cameras of the greybox rooms of floor 2 and the stair, read from Demo.unity (opened alone; the caller opens its own scene after).</summary>
        public static List<Cam> ReadGreybox(ICollection<string> ids)
        {
            var list = new List<Cam>();
            Scene demo = EditorSceneManager.OpenScene(DemoWorld.ScenePath, OpenSceneMode.Single);
            CameraZone[] zones = demo.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CameraZone>(true)).ToArray();
            foreach (FixedCamera fc in demo.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FixedCamera>(true)))
            {
                Room own = fc.GetComponentInParent<Room>(true);
                if (own == null || !ids.Contains(own.id)) continue;
                var cam = new Cam { Room = own.id, Name = fc.name, Position = fc.transform.position, Rotation = fc.transform.rotation, Fov = fc.fieldOfView };
                foreach (CameraZone z in zones.Where(z => z.fixedCamera == fc))
                {
                    BoxCollider box = z.GetComponent<BoxCollider>();
                    FlagGate gate = z.GetComponentInParent<FlagGate>(true);
                    cam.Zones.Add(new Zone
                    {
                        Name = z.name, Centre = z.transform.TransformPoint(box.center), Size = Vector3.Scale(box.size, z.transform.lossyScale), Priority = z.priority,
                        Flag = gate != null ? gate.flag : "", ShowWhenRaised = gate == null || gate.showWhenRaised,
                    });
                }
                list.Add(cam);
            }
            Debug.Log($"[Act1Cameras] read {list.Count} greybox cameras of {ids.Count} rooms from {DemoWorld.ScenePath}");
            return list;
        }

        /// <summary>
        /// Every camera of the built rooms goes; the greybox cameras come in their place, at their stretched corner, with the
        /// same turn, height and lens. The stair moves as one (its place is the stretched W12 door).
        /// </summary>
        public static void Apply(Dictionary<string, DemoRoom> rooms, Room stair, Act1Warp warp, List<Cam> greybox, Vector3 stairShift)
        {
            var roots = rooms.Values.Select(r => r.Root).ToList();
            if (stair != null) roots.Add(stair.gameObject);
            foreach (GameObject root in roots)
            {
                foreach (FixedCamera fc in root.GetComponentsInChildren<FixedCamera>(true).ToList()) Object.DestroyImmediate(fc.gameObject);
                foreach (CameraZone z in root.GetComponentsInChildren<CameraZone>(true).ToList()) if (z != null) Object.DestroyImmediate(z.gameObject);
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("ShotPoint_")).ToList()) Object.DestroyImmediate(t.gameObject);
                Transform camRoot = root.transform.Find("[Cameras]");
                if (camRoot != null) foreach (Transform t in camRoot.Cast<Transform>().ToList()) Object.DestroyImmediate(t.gameObject); // the gates of the zones
            }
            foreach (DemoRoom r in rooms.Values) r.Cameras.Clear();
            int placed = 0;
            foreach (Cam c in greybox)
            {
                GameObject owner = c.Room == DemoWorld.Stair ? stair?.gameObject : rooms.TryGetValue(c.Room, out DemoRoom dr) ? dr.Root : null;
                if (owner == null) continue;
                bool isStair = c.Room == DemoWorld.Stair;
                Vector3 at = isStair ? c.Position + stairShift : warp.Point(c.Room, c.Position);
                GameObject camRoot = MenuLoopSetup.EnsureChild(owner, "[Cameras]");
                FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, c.Name, at, at + c.Rotation * Vector3.forward, c.Fov);
                fc.transform.rotation = c.Rotation;
                fc.cameraName = c.Name;
                if (!isStair) rooms[c.Room].Cameras.Add(fc);
                foreach (Zone z in c.Zones)
                {
                    Bounds b = isStair ? new Bounds(z.Centre + stairShift, z.Size) : z.Priority <= 1 ? warp.Corners(c.Room, z.Centre, z.Size) : warp.Area(c.Room, z.Centre, z.Size);
                    GameObject zoneRoot = camRoot;
                    if (!string.IsNullOrEmpty(z.Flag))
                    {
                        zoneRoot = MenuLoopSetup.EnsureChild(camRoot, "Gate_" + c.Name.Replace("Cam_", ""));
                        FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(zoneRoot);
                        gate.flag = z.Flag;
                        gate.showWhenRaised = z.ShowWhenRaised;
                    }
                    MenuLoopSetup.EnsureCameraZone(zoneRoot, z.Name, b.center, new Vector3(b.size.x, z.Size.y, b.size.z), fc, z.Priority);
                }
                ShotPointFor(fc, owner);
                placed++;
            }
            Debug.Log($"[Act1Cameras] placed {placed} greybox cameras at their stretched corners (turn, height and lens kept)");
        }

        /// <summary>
        /// One greybox camera again, with its zones, after a grid took the room's cameras (round 294: W14 keeps the low camera that
        /// looks up at the roof, round 279 and the open ruling of rounds 147 and 148). The same pose rules as Apply.
        /// </summary>
        public static void Keep(DemoRoom r, Act1Warp warp, List<Cam> greybox, string name)
        {
            Cam c = greybox.FirstOrDefault(g => g.Name == name && g.Room == r.Spec.Id);
            if (c == null) { Debug.LogWarning($"[Act1Cameras] no greybox camera {name}"); return; }
            Vector3 at = warp.Point(c.Room, c.Position);
            GameObject camRoot = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]");
            FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, c.Name, at, at + c.Rotation * Vector3.forward, c.Fov);
            fc.transform.rotation = c.Rotation;
            fc.cameraName = c.Name;
            r.Cameras.Add(fc);
            foreach (Zone z in c.Zones)
            {
                Bounds b = z.Priority <= 1 ? warp.Corners(c.Room, z.Centre, z.Size) : warp.Area(c.Room, z.Centre, z.Size);
                MenuLoopSetup.EnsureCameraZone(camRoot, z.Name, b.center, new Vector3(b.size.x, z.Size.y, b.size.z), fc, z.Priority);
            }
            ShotPointFor(fc, r.Root);
            Debug.Log($"[Act1Cameras] {r.Spec.Id}: kept the greybox camera {name} at {at}");
        }

        /// <summary>
        /// The cameras of a room that grew into free floor (Act1Layout.Grow, round 290: H9 and W16): the greybox cameras stood at
        /// the corners of a small room and could not frame the large one. The room takes a grid of cells instead, cols x rows, one
        /// camera for each cell at the north edge of its cell under the ceiling, and EVERY camera looks the same way (south, at
        /// the far edge of its cell). A cut between two cameras that look the same way never flips her screen direction (the
        /// 180 rule). A camera never hangs over a tall thing: it moves along its cell's edge to a free place.
        /// </summary>
        /// <summary>The way the grid cameras of a grown room look (Grid): south (-z) or north (+z). BestPose keeps an added camera to it.</summary>
        public static readonly Dictionary<string, Vector3> GridFacing = new Dictionary<string, Vector3>();

        public static void Grid(DemoRoom r, int cols, int rows, bool north = false, float camY = 0f)
        {
            GridFacing[r.Spec.Id] = north ? Vector3.forward : Vector3.back;
            float side = north ? 1f : -1f; // the way the cameras look along z
            GameObject root = r.Root;
            foreach (FixedCamera fc in root.GetComponentsInChildren<FixedCamera>(true).ToList()) Object.DestroyImmediate(fc.gameObject);
            foreach (CameraZone z in root.GetComponentsInChildren<CameraZone>(true).ToList()) if (z != null) Object.DestroyImmediate(z.gameObject);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("ShotPoint_")).ToList()) Object.DestroyImmediate(t.gameObject);
            r.Cameras.Clear();
            RoomSpec s = r.Spec;
            int solid = 1 << LayerMask.NameToLayer("Default");
            GameObject camRoot = MenuLoopSetup.EnsureChild(root, "[Cameras]");
            float y = camY > 0f ? camY : Mathf.Min(s.Height - 0.25f, 2.75f), cw = s.Width / cols, cd = s.Depth / rows; // camY: a tall room (W14) hangs them higher
            int n = 0;
            for (int j = rows - 1; j >= 0; j--)
                for (int i = 0; i < cols; i++)
                {
                    float x0 = s.X0 + cw * i, z0 = s.Z0 + cd * j, z1 = z0 + cd;
                    // Under the ceiling at the north edge of the cell; if a wall, a door frame or a tall thing is there, a little further in,
                    // then along the edge (the nearest free place).
                    float edge = north ? z0 : z1; // the camera stands at the edge of its cell behind its view
                    Vector3 pos = new Vector3(x0 + cw * 0.5f, y, edge + side * 0.45f); // inside the room: in from the edge the way it looks // 0.45 m: a wall shared with the next room is two walls thick
                    // Free: no wall at the lens and no tall thing under it. The leaf of an open fire door does not count: in play it stands in
                    // its pocket in the wall (FireDoor.Awake), as the 180 pass of the greybox treats it (DemoWorld.ScreenDirections).
                    bool Free(Vector3 p)
                    {
                        bool Leaf(Collider c) => c.GetComponentInParent<GlorifiedBody.Interaction.FireDoor>() != null;
                        if (Physics.OverlapSphere(p, 0.1f, solid, QueryTriggerInteraction.Ignore).Any(c => !Leaf(c))) return false;
                        return !Physics.OverlapBox(new Vector3(p.x, (p.y + 1.4f) * 0.5f, p.z), new Vector3(0.15f, (p.y - 1.4f) * 0.5f, 0.15f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore).Any(c => !Leaf(c));
                    }
                    if (!Free(pos))
                    {
                        bool found = false;
                        foreach (float inset in new[] { 0.6f, 0.9f, 1.2f, 1.5f, 0.45f })
                        {
                            for (float dx = 0f; dx < cw * 0.5f && !found; dx += 0.25f)
                                foreach (float sgn in new[] { 1f, -1f })
                                {
                                    Vector3 p = new Vector3(x0 + cw * 0.5f + sgn * dx, y, edge + side * inset);
                                    if (Free(p)) { pos = p; found = true; break; }
                                }
                            if (found) break;
                        }
                    }
                    // 50 degrees down, a wide lens (84): the frame reaches from under the lens to the far edge of a 6.5 m cell.
                    Vector3 look = pos + new Vector3(0f, -Mathf.Sin(50f * Mathf.Deg2Rad), side * Mathf.Cos(50f * Mathf.Deg2Rad));
                    string name = $"Cam_{s.Id}_{n:00}";
                    FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, pos, look, 84f);
                    fc.cameraName = name;
                    r.Cameras.Add(fc);
                    MenuLoopSetup.EnsureCameraZone(camRoot, "Zone_" + name.Replace("Cam_", ""), new Vector3(x0 + cw * 0.5f, 1.5f, (z0 + z1) * 0.5f), new Vector3(cw, 3f, cd), fc, 1);
                    ShotPointFor(fc, root);
                    n++;
                }
            Debug.Log($"[Act1Cameras] {s.Id}: a grid of {n} cameras, all looking {(north ? "north" : "south")} (round 290: the room grew)");
        }

        /// <summary>The angle (degrees about Act1Details.ColdCentre, from +x toward +z) where the first sector of the round room starts.</summary>
        public const float RoundOffset = 27.5f;

        /// <summary>
        /// The cameras of the round cold room W16 (round 294): eight sectors of 45 degrees round the ring, one camera each. A camera
        /// hangs under the ceiling near the wall (5.3 m out, 4.6 m up) 20 degrees before its sector and looks along the ring, down at about 44 degrees,
        /// to the end of its sector. Every camera looks the same way round (counter-clockwise from above), so two cameras that meet
        /// differ by 45 degrees of turn: no cut flips her screen direction (the 180 rule). The pods stand in niches and the machine
        /// is to one side of each frame: no prop fills a frame. The zones: the floor in 0.5 m cells, each cell to the sector of its
        /// centre (one box for a run of cells in a row), so two sectors never overlap. The entry from W11 takes the camera of the
        /// sector it opens into (priority 3); that camera stands nearer the entry so it sees into it.
        /// </summary>
        public static void Round(DemoRoom r)
        {
            GameObject root = r.Root;
            foreach (FixedCamera fc in root.GetComponentsInChildren<FixedCamera>(true).ToList()) Object.DestroyImmediate(fc.gameObject);
            foreach (CameraZone z in root.GetComponentsInChildren<CameraZone>(true).ToList()) if (z != null) Object.DestroyImmediate(z.gameObject);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("ShotPoint_")).ToList()) Object.DestroyImmediate(t.gameObject);
            r.Cameras.Clear();
            GridFacing.Remove(r.Spec.Id);
            RoomSpec s = r.Spec;
            GameObject camRoot = MenuLoopSetup.EnsureChild(root, "[Cameras]");
            Vector2 c = Act1Details.ColdCentre;
            Vector3 At(float angle, float radius, float y) { float a = angle * Mathf.Deg2Rad; return new Vector3(c.x + radius * Mathf.Cos(a), y, c.y + radius * Mathf.Sin(a)); }
            float camY = Mathf.Min(s.Height - 0.4f, 4.6f);
            const int sectors = 8;
            const float span = 360f / sectors;
            int entrySector = Mathf.FloorToInt(Mathf.Repeat(Act1Details.HatchAngle - RoundOffset, 360f) / span);
            var cams = new FixedCamera[sectors];
            for (int k = 0; k < sectors; k++)
            {
                float a0 = RoundOffset + span * k;
                // The camera of the entry stands south of the entry, west of the line from its east corner to the door (5.5 degrees before
                // its sector, 4.2 m out): from 20 degrees back the east corner hid the floor inside it (round 294, Act1Stills.W16Sight).
                bool entry = k == entrySector;
                Vector3 pos = entry ? At(a0 - 5.5f, 4.2f, camY) : At(a0 - 20f, 5.3f, camY), look = At(a0 + span, 5.3f, 0f); // near the wall, looking along it: the machine stays at the side of the frame (about a fifth of it)
                string name = $"Cam_{s.Id}_{k:00}";
                FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, pos, look, 70f);
                fc.cameraName = name;
                r.Cameras.Add(fc);
                cams[k] = fc;
                if (entry)
                {
                    // The entry from the W11 door to the ring.
                    Door door = s.Doors.FirstOrDefault(d => d.To == "W11");
                    float x = door != null ? door.At : 5.25f;
                    MenuLoopSetup.EnsureCameraZone(camRoot, $"Zone_{s.Id}_entry", new Vector3(x + 0.1f, 1.5f, s.Z1 - 1.6f), new Vector3(2.2f, 3f, 3.2f), fc, 3);
                }
                ShotPointFor(fc, root);
            }
            // The zones: the floor in cells of 0.5 m, each cell to the sector of its centre, the cells of a row with the same sector in one
            // box. The sectors meet exactly (no overlap: turned boxes overlapped by 0.4 m and gave a camera floor behind it).
            const float cell = 0.5f;
            int zones = 0;
            for (float z = s.Z0 + cell * 0.5f; z < s.Z1; z += cell)
            {
                int run = -1; float runX0 = 0f, runX1 = 0f;
                void Flush()
                {
                    if (run < 0) return;
                    MenuLoopSetup.EnsureCameraZone(camRoot, $"Zone_{s.Id}_{run:00}_{zones++}", new Vector3((runX0 + runX1) * 0.5f, 1.5f, z), new Vector3(runX1 - runX0, 3f, cell), cams[run], 2);
                    run = -1;
                }
                for (float x = s.X0 + cell * 0.5f; x < s.X1; x += cell)
                {
                    float dx = x - c.x, dz = z - c.y, rad = Mathf.Sqrt(dx * dx + dz * dz);
                    int k = rad < 1.4f || rad > Act1Details.ColdRadius + 0.3f ? -1 : Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(dz, dx) * Mathf.Rad2Deg - RoundOffset, 360f) / span) % sectors;
                    if (k != run) { Flush(); if (k >= 0) { run = k; runX0 = x - cell * 0.5f; } }
                    if (k >= 0) runX1 = x + cell * 0.5f;
                }
                Flush();
            }
            Debug.Log($"[Act1Cameras] {s.Id}: the round room, {sectors} cameras round the ring, all looking the same way round (round 294); the entry in sector {entrySector}, {zones} zone boxes");
        }

        private static void ShotPointFor(FixedCamera fc, GameObject owner)
        {
            var shot = new GameObject("ShotPoint_" + fc.cameraName);
            shot.transform.SetParent(owner.transform, false);
            shot.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
            var point = shot.AddComponent<GlorifiedBody.Level.Build.ShotPoint>();
            point.shotName = fc.cameraName;
            point.fieldOfView = fc.fieldOfView;
        }

        /// <summary>
        /// The coverage rule on the stretched rooms, as the test checks it (CameraCoverage.Check: the floor objects of the scene,
        /// the art's faces too, so it runs after the art): each floor point must be in the frame of the camera its zone picks.
        /// The points that fail, room by room, get an ADDED camera: its zone is the box of those points, its pose frames every
        /// point in that box, and its turn is the nearest to the camera that had those points (no flip of her screen direction
        /// at the zone's edge). A box no pose frames splits in two. Returns the names of the added cameras.
        /// </summary>
        public static List<string> AddForCoverage(Dictionary<string, DemoRoom> rooms)
        {
            var added = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var counts = new Dictionary<string, int>();
            for (int pass = 0; pass < 3; pass++)
            {
                Physics.SyncTransforms();
                List<(Vector3 p, FixedCamera owner)> missed = Missed(solid);
                var byRoom = new Dictionary<DemoRoom, List<(Vector3 p, FixedCamera owner)>>();
                foreach (var m in missed)
                {
                    // The room in its own frame (round 295: the rooms below the stair moved down; their rect stays in plan metres) and at its height.
                    DemoRoom r = rooms.Values.FirstOrDefault(x =>
                    {
                        Vector3 q = m.p - x.Root.transform.position;
                        return x.Spec.Id != "HT" && Mathf.Abs(q.y) < 1.5f && q.x >= x.Spec.X0 && q.x <= x.Spec.X1 && q.z >= x.Spec.Z0 && q.z <= x.Spec.Z1;
                    });
                    if (r == null) continue;
                    if (!byRoom.TryGetValue(r, out var list)) byRoom[r] = list = new List<(Vector3, FixedCamera)>();
                    list.Add(m);
                }
                if (byRoom.Count == 0) break;
                foreach (KeyValuePair<DemoRoom, List<(Vector3 p, FixedCamera owner)>> pair in byRoom)
                {
                    DemoRoom r = pair.Key;
                    var queue = new Queue<List<(Vector3 p, FixedCamera owner)>>();
                    queue.Enqueue(pair.Value);
                    int guard = 0;
                    while (queue.Count > 0 && guard++ < 16)
                    {
                        var pts = queue.Dequeue();
                        if (pts.Count == 0) continue;
                        Bounds box = new Bounds(pts[0].p, Vector3.zero);
                        foreach (var q in pts) box.Encapsulate(q.p);
                        box.Expand(new Vector3(0.5f, 0f, 0.5f));
                        List<Vector3> inBox = Points(solid).Where(q => box.Contains(new Vector3(q.x, box.center.y, q.z))).ToList();
                        FixedCamera owner = pts.GroupBy(q => q.owner).OrderByDescending(g => g.Count()).First().Key;
                        if (!BestPose(r, inBox, box.center, owner, solid, out Vector3 pos, out Quaternion rot, out float fov))
                        {
                            if (pts.Count < 2) { Debug.LogWarning($"[Act1Cameras] {r.Spec.Id}: a point at {pts[0].p} no pose frames"); continue; }
                            bool alongX = box.size.x >= box.size.z;
                            float cut = alongX ? box.center.x : box.center.z;
                            queue.Enqueue(pts.Where(q => (alongX ? q.p.x : q.p.z) < cut).ToList());
                            queue.Enqueue(pts.Where(q => (alongX ? q.p.x : q.p.z) >= cut).ToList());
                            continue;
                        }
                        counts.TryGetValue(r.Spec.Id, out int n);
                        GameObject camRoot = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]");
                        while (camRoot.transform.Find($"Cam_{r.Spec.Id}_add{n}") != null) n++; // a later call of the rule: no second camera of the same name
                        counts[r.Spec.Id] = n + 1;
                        string name = $"Cam_{r.Spec.Id}_add{n}";
                        FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, pos, pos + rot * Vector3.forward, fov);
                        fc.transform.rotation = rot;
                        r.Cameras.Add(fc);
                        // Above every zone it overlaps (round 300): two added zones of the same priority gave the director (and the test) the
                        // camera that comes first in the scene's order, which is not the same in the editor and in play.
                        var zoneBox = new Bounds(new Vector3(box.center.x, 1.5f, box.center.z), new Vector3(box.size.x, 3f, box.size.z));
                        int priority = 3;
                        foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
                        {
                            BoxCollider ob = other.GetComponent<BoxCollider>();
                            if (ob != null && other.priority >= priority && ob.bounds.Intersects(zoneBox)) priority = other.priority + 1;
                        }
                        MenuLoopSetup.EnsureCameraZone(camRoot, "Zone_" + name.Replace("Cam_", ""), zoneBox.center, zoneBox.size, fc, priority);
                        ShotPointFor(fc, r.Root);
                        added.Add($"{name} ({pts.Count} points at {box.center.x:0.0} {box.center.z:0.0}, {box.size.x:0.0} x {box.size.z:0.0} m, for {(owner != null ? owner.name : "no camera")})");
                        Physics.SyncTransforms();
                    }
                }
            }
            foreach (string a in added) Debug.Log("[Act1Cameras] added " + a);
            Debug.Log($"[Act1Cameras] the coverage rule added {added.Count} cameras");
            return added;
        }

        /// <summary>
        /// A camera whose lens a prop of the art blocks (round 295: in G17 a cell camera saw only the top of a server rack at its true size):
        /// five rays from the lens (the middle and four at a third of the lens), three or more hit a solid within 1.3 m. Such a camera and its
        /// zones go; the coverage rule then adds one where the floor needs it. Returns the names.
        /// </summary>
        public static List<string> DropBlocked(Dictionary<string, DemoRoom> rooms)
        {
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var dropped = new List<string>();
            foreach (DemoRoom r in rooms.Values)
                foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true).ToList())
                {
                    if (fc.followPlayerYaw) continue;
                    Transform t = fc.transform;
                    float a = fc.fieldOfView / 3f;
                    int hits = 0;
                    foreach (Vector2 d in new[] { Vector2.zero, new Vector2(a, 0f), new Vector2(-a, 0f), new Vector2(0f, a * 0.6f), new Vector2(0f, -a * 0.6f) })
                    {
                        Vector3 dir = t.rotation * Quaternion.Euler(d.y, d.x, 0f) * Vector3.forward;
                        if (Physics.Raycast(t.position, dir, 1.3f, solid, QueryTriggerInteraction.Ignore)) hits++;
                    }
                    if (hits < 3) continue;
                    foreach (CameraZone z in r.Root.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera == fc).ToList()) Object.DestroyImmediate(z.gameObject);
                    r.Cameras.Remove(fc);
                    r.CellCameras.RemoveAll(c => c.cam == fc);
                    foreach (Transform sp in r.Root.GetComponentsInChildren<Transform>(true).Where(x => x.name == "ShotPoint_" + fc.cameraName).ToList()) Object.DestroyImmediate(sp.gameObject);
                    dropped.Add($"{r.Spec.Id}/{fc.name} ({hits} of 5 rays blocked within 1.3 m)");
                    Object.DestroyImmediate(fc.gameObject);
                }
            foreach (string d in dropped) Debug.Log("[Act1Cameras] dropped a blocked lens: " + d);
            return dropped;
        }

        /// <summary>The floor points each camera frames for its zones (the zone of highest priority at the point picks the camera).</summary>
        private static Dictionary<FixedCamera, List<Vector3>> Owned(int solid)
        {
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None);
            var owner = new Dictionary<FixedCamera, List<Vector3>>();
            foreach (Vector3 p in Points(solid))
            {
                CameraZone best = null;
                foreach (CameraZone z in zones)
                {
                    if (z.fixedCamera == null || !z.Contains(p + Vector3.up)) continue;
                    if (best == null || z.priority >= best.priority) best = z;
                }
                if (best == null) continue;
                if (!owner.TryGetValue(best.fixedCamera, out var list)) owner[best.fixedCamera] = list = new List<Vector3>();
                list.Add(p);
            }
            return owner;
        }

        /// <summary>The cameras the frame passes moved in the last build, with the old and the new pose (round 300: list every one).</summary>
        public static readonly List<string> Moves = new List<string>();

        private static void Set(GameObject root, FixedCamera fc, Vector3 p, Quaternion q, float fov)
        {
            Transform t = fc.transform;
            t.SetPositionAndRotation(p, q);
            fc.fieldOfView = fov;
            EditorUtility.SetDirty(fc);
            EditorUtility.SetDirty(t);
            foreach (GlorifiedBody.Level.Build.ShotPoint shot in root.GetComponentsInChildren<GlorifiedBody.Level.Build.ShotPoint>(true))
                if (shot.shotName == fc.cameraName)
                {
                    shot.transform.SetPositionAndRotation(p, q);
                    shot.fieldOfView = fov;
                    EditorUtility.SetDirty(shot.transform);
                }
        }

        /// <summary>The rooms for the frame passes: each built room's root and id, and a room with no DemoRoom (the stair).</summary>
        public static List<(GameObject Root, string Id)> Owners(IEnumerable<DemoRoom> rooms, params Room[] more)
        {
            var list = rooms.Select(r => (r.Root, r.Spec.Id)).ToList();
            foreach (Room m in more) if (m != null) list.Add((m.gameObject, m.id));
            return list;
        }

        /// <summary>
        /// The lens clearance (round 300, step 1): a camera with a solid within CameraCoverage.LensClearance of its lens, or in front of its
        /// near plane, moves away from that solid, its turn and lens kept: the least move that clears it (at most 1.2 m, and it stays in its
        /// room). A door leaf does not count (DemoRoom.DoorLeaf). Returns the moved ones; a camera with no clear place near it is logged.
        /// </summary>
        public static List<string> ClearLenses(IEnumerable<(GameObject Root, string Id)> rooms, string pass)
        {
            Physics.SyncTransforms();
            int mask = RoomSight.SolidMask();
            var probe = new GameObject("[LensProbe]") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            probe.transform.position = new Vector3(0f, -500f, 0f);
            SphereCollider sphere = probe.AddComponent<SphereCollider>();
            sphere.radius = CameraCoverage.LensClearance + 0.02f;
            Physics.SyncTransforms();
            var moved = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Dictionary<FixedCamera, List<Vector3>> owned = Owned(solid);
            try
            {
                foreach (var r in rooms)
                {
                    Room room = r.Root.GetComponent<Room>();
                    foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true))
                    {
                        if (fc.followPlayerYaw) continue; // the brain's eye turns (CANON)
                        Transform t = fc.transform;
                        Vector3 start = t.position;
                        Quaternion q = t.rotation;
                        if (DemoRoom.ClearLens(start, q, fc.fieldOfView)) continue;
                        Vector3 p = PushClear(start, q, fc.fieldOfView, mask, sphere);
                        bool inside = room == null || !RoomSight.InFootprint(room, start, -0.05f) || RoomSight.InFootprint(room, p, -0.05f);
                        if (!inside || !DemoRoom.ClearLens(p, q, fc.fieldOfView))
                        {
                            Debug.LogWarning($"[LensClear] {pass}: {fc.name}: no clear place near {DemoRoom.PoseText(fc)} (the push ended at {p.x:0.00} {p.y:0.00} {p.z:0.00}, inside {inside}); the frame search takes it");
                            continue;
                        }
                        // The push must keep every floor point the camera framed (in G9b a push of 0.18 m hid a corner behind a rack): else the
                        // frame search takes it (Reframe), which weighs the move against the points.
                        if (owned.TryGetValue(fc, out var mine))
                        {
                            int before0 = mine.Count(x => CameraCoverage.Sees(start, q, fc.fieldOfView, x, CameraCoverage.GameRoomNear, solid));
                            int after0 = mine.Count(x => CameraCoverage.Sees(p, q, fc.fieldOfView, x, CameraCoverage.GameRoomNear, solid));
                            if (after0 < before0)
                            {
                                Debug.Log($"[LensClear] {pass}: {fc.name}: the push loses {before0 - after0} of {before0} points; the frame search takes it");
                                continue;
                            }
                        }
                        string before = DemoRoom.PoseText(fc);
                        Set(r.Root, fc, p, q, fc.fieldOfView);
                        string line = $"{fc.name} ({r.Id}, {pass}, the lens clear by {Vector3.Distance(start, p):0.00} m): {before} to {DemoRoom.PoseText(fc)}";
                        moved.Add(line);
                        Moves.Add(line);
                    }
                }
            }
            finally { Object.DestroyImmediate(probe); }
            foreach (string m in moved) Debug.Log("[LensClear] moved " + m);
            Debug.Log($"[LensClear] {pass}: {moved.Count} cameras moved clear");
            Physics.SyncTransforms();
            return moved;
        }

        /// <summary>Pushes a lens out of every solid within the clearance and in front of its near plane (the turn is kept).</summary>
        private static Vector3 PushClear(Vector3 p, Quaternion q, float fov, int mask, SphereCollider sphere)
        {
            Vector3 start = p, forward = q * Vector3.forward;
            var hits = new List<RaycastHit>();
            for (int it = 0; it < 30; it++)
            {
                var push = new Dictionary<Collider, Vector3>();
                void Keep(Collider c, Vector3 v) { if (!push.TryGetValue(c, out Vector3 o) || v.sqrMagnitude > o.sqrMagnitude) push[c] = v; }
                foreach (Collider c in Physics.OverlapSphere(p, sphere.radius, mask, QueryTriggerInteraction.Ignore))
                {
                    if (c == sphere || DemoRoom.DoorLeaf(c)) continue;
                    if (Physics.ComputePenetration(sphere, p, Quaternion.identity, c, c.transform.position, c.transform.rotation, out Vector3 dir, out float dist))
                        Keep(c, dir * (dist + 0.01f));
                }
                hits.Clear();
                CameraCoverage.NearCut(p, q, fov, mask, hits, DemoRoom.DoorLeaf);
                foreach (RaycastHit h in hits)
                {
                    if (h.distance <= 0f) continue; // the lens inside it: the sphere pushes it out
                    Vector3 dir = (h.point - p).normalized;
                    float need = RoomSight.NearClip / Mathf.Max(0.05f, Vector3.Dot(dir, forward)) + CameraCoverage.NearMargin + 0.01f;
                    Keep(h.collider, h.normal * ((need - h.distance) * Mathf.Max(0.2f, Mathf.Abs(Vector3.Dot(dir, h.normal)))));
                }
                if (push.Count == 0) break;
                Vector3 sum = Vector3.zero;
                foreach (Vector3 v in push.Values) sum += v;
                p += Vector3.ClampMagnitude(sum, 0.2f);
                if ((p - start).magnitude > 1.2f) break;
            }
            return p;
        }

        /// <summary>
        /// The frame rule on every camera of the given rooms that is not a cell camera of its room (the greybox cameras of floor 2, the
        /// added ones, the grids; round 300, step 3): a camera whose frame a near wall, wall top or prop fills (DemoRoom.CleanFrame), or whose
        /// lens is not clear, takes the nearest clean pose: its turn (yaw) within 30 degrees (round 300, step 4), its place within 3 m in its room (the nearest first; 0.4 m lower too), its pitch within 20
        /// degrees, one of the three lenses. Of those, the least change that frames at least 90 % of the floor points it framed (its zones);
        /// else the clean pose that frames the most, at least 75 % (the coverage rule then adds a camera for the rest). Returns the moved ones.
        /// </summary>
        /// <summary>A pose the frame passes pick stays this far under the frame rule's limit.</summary>
        public const float FrameMargin = 0.03f;

        public static List<string> Reframe(IEnumerable<(GameObject Root, string Id)> rooms, string pass)
        {
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Dictionary<FixedCamera, List<Vector3>> owner = Owned(solid);
            var moved = new List<string>();
            var steps = new List<(float dx, float dy, float dz, float dp, float fov, float dyaw, float cost)>();
            float[] pitches = { 0f, 5f, -5f, 10f, -10f, 15f, -15f, 20f, -20f };
            for (float dx = -3f; dx <= 3.01f; dx += 0.25f)
                for (float dz = -3f; dz <= 3.01f; dz += 0.25f)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > 3.01f) continue;
                    foreach (float dy in new[] { 0f, -0.4f })
                        foreach (float dp in pitches)
                            foreach (float f in new[] { 0f, 62f, 72f, 84f })
                                foreach (float dyaw in new[] { 0f, 15f, -15f, 30f, -30f }) // round 300, step 4: a turn too (the far part of the rule)
                                    steps.Add((dx, dy, dz, dp, f, dyaw, d + (dy != 0f ? 0.3f : 0f) + Mathf.Abs(dp) / 20f + (f > 0f ? 0.15f : 0f) + Mathf.Abs(dyaw) / 30f));
                }
            steps.Sort((a, b) => a.cost.CompareTo(b.cost));
            var wide = new List<(float dx, float dy, float dz, float dp, float fov, float dyaw, float cost)>();
            foreach (var st in steps.Where(x => x.dyaw == 0f && x.dy == 0f))
                for (float dyaw = 45f; dyaw < 359f; dyaw += 45f)
                    wide.Add((st.dx, st.dy, st.dz, st.dp, st.fov, dyaw, st.cost + Mathf.Abs(Mathf.DeltaAngle(0f, dyaw)) / 30f));
            wide.Sort((a, b) => a.cost.CompareTo(b.cost));
            foreach (var r in rooms)
            {
                string id = r.Id;
                if (!DemoRoom.FrameRule.Contains(id)) continue;
                Room room = r.Root.GetComponent<Room>();
                foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true))
                {
                    if (fc.followPlayerYaw) continue;
                    Transform t = fc.transform;
                    Vector3 o = t.position;
                    Quaternion q0 = t.rotation;
                    if (DemoRoom.CleanFrame(id, o, q0, fc.fieldOfView, solid) && DemoRoom.ClearLens(o, q0, fc.fieldOfView)) continue;
                    float fill0 = DemoRoom.Fill(id, o, q0, fc.fieldOfView, solid);
                    List<Vector3> mine = owner.TryGetValue(fc, out var l) ? l : new List<Vector3>();
                    int seen0 = mine.Count(p => CameraCoverage.Sees(o, q0, fc.fieldOfView, p, CameraCoverage.GameRoomNear, solid));
                    Vector3 e = q0.eulerAngles;
                    float pitch0 = Mathf.DeltaAngle(0f, e.x);
                    bool inside = room != null && RoomSight.InFootprint(room, o, -0.05f), tall = DemoRoom.OverATallThing(o, solid);
                    // The least change that keeps every point wins at once; else the least of the change plus 4 for all the points lost
                    // (at least 75 % kept). The steps come in the order of their change, so the search stops when the change alone is more.
                    (Vector3 p, Quaternion q, float fov, int seen)? pick = null, fallback = null;
                    float margin = DemoRoom.FrameRuleLimit - FrameMargin;
                    // keep: the least share of its points a fallback keeps. The second search (round 300, step 4) turns the camera any way
                    // and keeps 40 %: the coverage rule then adds a camera for the rest (better a new camera than a bad frame).
                    void Find(List<(float dx, float dy, float dz, float dp, float fov, float dyaw, float cost)> list, float keep)
                    {
                        float bestScore = float.MaxValue;
                        foreach (var st in list)
                        {
                            if (st.cost >= bestScore) break;
                            Vector3 p = o + new Vector3(st.dx, st.dy, st.dz);
                            float pitch = Mathf.Clamp(pitch0 + st.dp, 5f, 80f);
                            Quaternion q = Quaternion.Euler(pitch, e.y + st.dyaw, 0f);
                            float fov = st.fov > 0f ? st.fov : fc.fieldOfView;
                            if (inside && !RoomSight.InFootprint(room, p, -0.3f)) continue;
                            if (!tall && DemoRoom.OverATallThing(p, solid)) continue;
                            if (DemoRoom.Fill(id, p, q, fov, solid, margin) >= margin) continue; // a margin under the limit
                            if (!DemoRoom.ClearLens(p, q, fov)) continue;
                            int seen = mine.Count(x => CameraCoverage.Sees(p, q, fov, x, CameraCoverage.GameRoomNear, solid));
                            if (seen >= seen0) { pick = (p, q, fov, seen); break; }
                            float score = st.cost + 4f * (seen0 - seen) / Mathf.Max(1, seen0);
                            if (seen >= Mathf.CeilToInt(seen0 * keep) && score < bestScore) { bestScore = score; fallback = (p, q, fov, seen); }
                        }
                    }
                    Find(steps, 0.75f);
                    if (pick == null && fallback == null) Find(wide, 0.4f);
                    pick ??= fallback;
                    if (pick == null)
                    {
                        Debug.LogWarning($"[FrameRule] {pass}: {fc.name} ({id}): no clean pose near {DemoRoom.PoseText(fc)} (fill {fill0:P0}, {seen0} points)");
                        continue;
                    }
                    string before = DemoRoom.PoseText(fc);
                    Set(r.Root, fc, pick.Value.p, pick.Value.q, pick.Value.fov);
                    string line = $"{fc.name} ({id}, {pass}, fill {fill0:P0} to {DemoRoom.Fill(id, pick.Value.p, pick.Value.q, pick.Value.fov, solid):P0}, {seen0} to {pick.Value.seen} points): {before} to {DemoRoom.PoseText(fc)}";
                    moved.Add(line);
                    Moves.Add(line);
                    Physics.SyncTransforms();
                }
            }
            foreach (string m in moved) Debug.Log("[FrameRule] reframed " + m);
            Debug.Log($"[FrameRule] {pass}: {moved.Count} cameras reframed");
            return moved;
        }

        /// <summary>
        /// The 180 rule on the cameras the cell search did not place (round 300, step 3: the frame passes and the coverage rule placed them
        /// with no look at her screen direction): for each camera with a cut that flips her screen direction, the added cameras first,
        /// the nearest pose with fewer flips that keeps the frame rule and the lens clearance and frames at least 90 % of its floor points
        /// (else 75 %): its place within 2 m, its turn kept or the turn of the camera across a flipping cut, its pitch within 15 degrees, one
        /// of the three lenses. The leaves of the open fire doors are out, as in the 180 pass (DemoWorld.ScreenDirections). Returns the moved.
        /// </summary>
        public static List<string> FixFlips(GameObject world, IEnumerable<(GameObject Root, string Id)> owners, string pass)
        {
            var moved = new List<string>();
            // Every door leaf out (the leaves of the open fire doors, as the 180 pass does, and every other leaf: in play the door of G16
            // to G2 opens, and a cut there flipped that the editor did not see). The rule holds with the doors open.
            List<Collider> leaves = world.GetComponentsInChildren<GlorifiedBody.Interaction.FireDoor>(true)
                .Where(d => !d.startsJammed && d.leaf != null).SelectMany(d => d.leaf.GetComponentsInChildren<Collider>())
                .Concat(world.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Leaf").SelectMany(t => t.GetComponentsInChildren<Collider>()))
                .Where(c => c.enabled && !c.isTrigger).Distinct().ToList();
            foreach (Collider c in leaves) c.enabled = false;
            try
            {
                int solid = 1 << LayerMask.NameToLayer("Default");
                Room[] all = world.GetComponentsInChildren<Room>(true);
                var ownerOf = new Dictionary<FixedCamera, (GameObject Root, string Id)>();
                foreach (var o in owners)
                    foreach (FixedCamera fc in o.Root.GetComponentsInChildren<FixedCamera>(true)) ownerOf[fc] = o;
                for (int round = 0; round < 3; round++)
                {
                    Physics.SyncTransforms();
                    // The zones live at the start of play (as the test sees them): no gate, or every gate shows them before its flag is up.
                    List<CameraZone> zones = world.GetComponentsInChildren<CameraZone>(true)
                        .Where(z => z.fixedCamera != null && z.GetComponentsInParent<FlagGate>(true).All(g => !g.showWhenRaised) && z.GetComponentInParent<Room>(true) != null).ToList();
                    List<ScreenDirection.Cut> cuts = ScreenDirection.Cuts(all, zones, solid).Where(c => !c.from.fixedCamera.followPlayerYaw && !c.to.fixedCamera.followPlayerYaw).ToList();
                    var byCamera = new Dictionary<FixedCamera, List<(ScreenDirection.Cut cut, FixedCamera other)>>();
                    foreach (ScreenDirection.Cut c in cuts)
                        foreach ((FixedCamera cam, FixedCamera other) in new[] { (c.from.fixedCamera, c.to.fixedCamera), (c.to.fixedCamera, c.from.fixedCamera) })
                        {
                            if (!byCamera.TryGetValue(cam, out var list)) byCamera[cam] = list = new List<(ScreenDirection.Cut, FixedCamera)>();
                            list.Add((c, other));
                        }
                    int FlipsOf(FixedCamera cam, Vector3 pos, Quaternion rot) =>
                        byCamera.TryGetValue(cam, out var l) ? l.Count(e => ScreenDirection.Flips(pos, rot, e.other.transform.position, e.other.transform.rotation, e.cut.at, e.cut.walk)) : 0;
                    var flipping = byCamera.Keys.Where(c => ownerOf.ContainsKey(c) && FlipsOf(c, c.transform.position, c.transform.rotation) > 0)
                        .OrderBy(c => c.name.Contains("_add") ? 0 : 1).ThenBy(c => c.name).ToList();
                    Debug.Log($"[Rule180] {pass}, round {round}: {cuts.Count(ScreenDirection.Flips)} flipping cut steps, {flipping.Count} cameras with a flip");
                    if (flipping.Count == 0) break;
                    List<Vector3> points = Points(solid);
                    bool changed = false;
                    foreach (FixedCamera fc in flipping)
                    {
                        Transform t = fc.transform;
                        int now = FlipsOf(fc, t.position, t.rotation);
                        if (now == 0) continue; // an earlier move this round freed it
                        (GameObject root, string id) = ownerOf[fc];
                        Room room = root.GetComponent<Room>();
                        var mine = points.Where(p => zones.Where(z => z.Contains(p + Vector3.up)).OrderByDescending(z => z.priority).FirstOrDefault()?.fixedCamera == fc).ToList();
                        Vector3 o = t.position;
                        int seen0 = mine.Count(p => CameraCoverage.Sees(o, t.rotation, fc.fieldOfView, p, CameraCoverage.GameRoomNear, solid));
                        float pitch0 = Mathf.DeltaAngle(0f, t.eulerAngles.x);
                        var yaws = new List<float> { t.eulerAngles.y };
                        foreach (float dy in new[] { 15f, -15f, 30f, -30f, 45f, -45f }) yaws.Add(t.eulerAngles.y + dy);
                        foreach (var e in byCamera[fc]) { float y = e.other.transform.eulerAngles.y; if (!yaws.Any(v => Mathf.Abs(Mathf.DeltaAngle(v, y)) < 3f)) yaws.Add(y); }
                        bool inside = room != null && RoomSight.InFootprint(room, o, -0.05f), tall = DemoRoom.OverATallThing(o, solid);
                        var cands = new List<(Vector3 p, Quaternion q, float fov, int flips, float cost)>();
                        for (float dx = -2f; dx <= 2.01f; dx += 0.25f)
                            for (float dz = -2f; dz <= 2.01f; dz += 0.25f)
                            {
                                float d = Mathf.Sqrt(dx * dx + dz * dz);
                                if (d > 2.01f) continue;
                                Vector3 p = o + new Vector3(dx, 0f, dz);
                                if (inside && !RoomSight.InFootprint(room, p, -0.3f)) continue;
                                foreach (float yaw in yaws)
                                    foreach (float dp in new[] { 0f, 5f, -5f, 10f, -10f, 15f, -15f })
                                    {
                                        Quaternion q = Quaternion.Euler(Mathf.Clamp(pitch0 + dp, 5f, 80f), yaw, 0f);
                                        int flips = FlipsOf(fc, p, q);
                                        if (flips >= now) continue;
                                        float turn = Mathf.Abs(Mathf.DeltaAngle(yaw, t.eulerAngles.y)) / 30f;
                                        foreach (float f in new[] { fc.fieldOfView, 62f, 72f, 84f }.Distinct())
                                            cands.Add((p, q, f, flips, d + turn + Mathf.Abs(dp) / 20f + (f != fc.fieldOfView ? 0.15f : 0f)));
                                    }
                            }
                        (Vector3 p, Quaternion q, float fov, int flips, int seen)? pick = null, fallback = null;
                        foreach (var c in cands.OrderBy(c => c.flips).ThenBy(c => c.cost))
                        {
                            if (pick != null && c.flips > pick.Value.flips) break;
                            if (!tall && DemoRoom.OverATallThing(c.p, solid)) continue;
                            if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, DemoRoom.FrameRuleLimit - FrameMargin) >= DemoRoom.FrameRuleLimit - FrameMargin) continue;
                            if (!DemoRoom.ClearLens(c.p, c.q, c.fov)) continue;
                            int seen = mine.Count(x => CameraCoverage.Sees(c.p, c.q, c.fov, x, CameraCoverage.GameRoomNear, solid));
                            if (seen >= Mathf.CeilToInt(seen0 * 0.9f)) { pick = (c.p, c.q, c.fov, c.flips, seen); break; }
                            if (seen >= Mathf.CeilToInt(seen0 * 0.75f) && (fallback == null || c.flips < fallback.Value.flips || (c.flips == fallback.Value.flips && seen > fallback.Value.seen))) fallback = (c.p, c.q, c.fov, c.flips, seen);
                        }
                        pick ??= fallback;
                        if (pick == null) { Debug.LogWarning($"[Rule180] {pass}: {fc.name}: {now} flips, no clean pose with fewer near it"); continue; }
                        string before = DemoRoom.PoseText(fc);
                        Set(root, fc, pick.Value.p, pick.Value.q, pick.Value.fov);
                        Physics.SyncTransforms();
                        string line = $"{fc.name} ({id}, {pass}, the 180 rule: {now} to {pick.Value.flips} flips, {seen0} to {pick.Value.seen} points): {before} to {DemoRoom.PoseText(fc)}";
                        moved.Add(line);
                        Moves.Add(line);
                        changed = true;
                    }
                    if (!changed) break;
                }
            }
            finally { foreach (Collider c in leaves) c.enabled = true; }
            foreach (string m in moved) Debug.Log("[Rule180] moved " + m);
            return moved;
        }

        /// <summary>Every camera of the given rooms that still fails the frame rule or the lens clearance, logged (the build's own check).</summary>
        public static int Check(IEnumerable<(GameObject Root, string Id)> rooms, string pass)
        {
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default"), bad = 0;
            foreach (var r in rooms)
                foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true))
                {
                    if (fc.followPlayerYaw || !DemoRoom.FrameRule.Contains(r.Id)) continue;
                    Transform t = fc.transform;
                    float fill = DemoRoom.Fill(r.Id, t.position, t.rotation, fc.fieldOfView, solid);
                    bool clear = DemoRoom.ClearLens(t.position, t.rotation, fc.fieldOfView);
                    if (fill < DemoRoom.FrameRuleLimit && clear) continue;
                    bad++;
                    Debug.LogWarning($"[FrameRule] {pass}: {fc.name} ({r.Id}) still fails: fill {fill:P0}, lens clear {clear}, at {DemoRoom.PoseText(fc)}");
                }
            Debug.Log($"[FrameRule] {pass}: {bad} cameras fail the frame rule or the lens clearance");
            return bad;
        }

        /// <summary>The floor points of the coverage test (CameraCoverage.Check): every floor object's grid, where she can stand.</summary>
        private static List<Vector3> Points(int solid)
        {
            var floors = new List<(Vector3 c, float w, float d, BoxCollider box)>();
            foreach (GlorifiedBody.Rendering.RoomFace face in Object.FindObjectsByType<GlorifiedBody.Rendering.RoomFace>(FindObjectsSortMode.None).Where(f => f.name.EndsWith("Floor")))
                floors.Add((face.transform.position, face.width, face.height, null));
            foreach (BoxCollider box in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(b => b.name.EndsWith("Floor") && !b.isTrigger))
                floors.Add((new Vector3(box.bounds.center.x, box.bounds.max.y, box.bounds.center.z), box.bounds.size.x, box.bounds.size.z, box));
            var pts = new List<Vector3>();
            foreach ((Vector3 c, float w, float d, BoxCollider fb) in floors)
                for (float dx = -w * 0.5f + 0.45f; dx <= w * 0.5f - 0.45f; dx += 0.5f)
                    for (float dz = -d * 0.5f + 0.45f; dz <= d * 0.5f - 0.45f; dz += 0.5f)
                    {
                        Vector3 p = new Vector3(c.x + dx, fb != null ? c.y : c.y - 0.002f, c.z + dz); // a face floor at its own height (round 295: two floors)
                        if (fb != null)
                        {
                            if (!fb.Raycast(new Ray(p + Vector3.up * 0.5f, Vector3.down), out RaycastHit top, 20f)) continue;
                            p.y = top.point.y;
                        }
                        if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(CameraCoverage.PlayerRadius, 0.8f, CameraCoverage.PlayerRadius), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                        pts.Add(p);
                    }
            return pts;
        }

        private static List<(Vector3 p, FixedCamera owner)> Missed(int solid)
        {
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None);
            var missed = new List<(Vector3, FixedCamera)>();
            foreach (Vector3 p in Points(solid))
            {
                CameraZone best = null;
                foreach (CameraZone z in zones)
                {
                    if (z.fixedCamera == null || !z.Contains(p + Vector3.up)) continue;
                    if (best == null || z.priority >= best.priority) best = z;
                }
                if (best == null) { missed.Add((p, null)); continue; }
                Transform t = best.fixedCamera.transform;
                if (!CameraCoverage.Sees(t.position, t.rotation, best.fixedCamera.fieldOfView, p, CameraCoverage.GameRoomNear, solid)) missed.Add((p, best.fixedCamera));
            }
            return missed;
        }

        /// <summary>A pose along the room's walls (every 1.5 m, 0.7 m in) that frames every point; of those, the turn nearest the owner's.</summary>
        private static bool BestPose(DemoRoom r, List<Vector3> pts, Vector3 centre, FixedCamera owner, int solid, out Vector3 pos, out Quaternion rot, out float fov) =>
            BestPose(r, pts, centre, owner, solid, false, out pos, out rot, out fov)
            // Round 300: the frame rule leaves fewer poses along the walls (the server racks of G9b): then under the ceiling inside the room too.
            || BestPose(r, pts, centre, owner, solid, true, out pos, out rot, out fov);

        private static bool BestPose(DemoRoom r, List<Vector3> pts, Vector3 centre, FixedCamera owner, int solid, bool inside, out Vector3 pos, out Quaternion rot, out float fov)
        {
            RoomSpec s = r.Spec;
            pos = Vector3.zero; rot = Quaternion.identity; fov = 62f;
            if (pts.Count == 0) return false;
            float y = Mathf.Min(s.Height - 0.25f, 3.4f), inset = 0.7f;
            var places = new List<Vector3>();
            for (float x = s.X0 + inset; x <= s.X1 - inset + 0.01f; x += 1.5f) { places.Add(new Vector3(x, y, s.Z0 + inset)); places.Add(new Vector3(x, y, s.Z1 - inset)); }
            for (float z = s.Z0 + inset; z <= s.Z1 - inset + 0.01f; z += 1.5f) { places.Add(new Vector3(s.X0 + inset, y, z)); places.Add(new Vector3(s.X1 - inset, y, z)); }
            if (inside) places.Clear();
            if (inside) // round 300: every 0.5 m inside the room, under the ceiling and 0.6 m lower
            {
                for (float x = s.X0 + 0.5f; x < s.X1 - 0.4f; x += 0.5f)
                    for (float z = s.Z0 + 0.5f; z < s.Z1 - 0.4f; z += 0.5f)
                        foreach (float h in new[] { y, y - 0.6f }) places.Add(new Vector3(x, h, z));
            }
            else if (Act1Layout.Grow.ContainsKey(s.Id)) // a grown room: also under the ceiling inside it (between the pods of W16), every 1 m
                for (float x = s.X0 + 1f; x < s.X1 - 0.5f; x += 1f)
                    for (float z = s.Z0 + 1f; z < s.Z1 - 0.5f; z += 1f) places.Add(new Vector3(x, Mathf.Min(y, 2.75f), z));
            Vector3 want = owner != null ? Vector3.ProjectOnPlane(owner.transform.forward, Vector3.up).normalized : Vector3.zero;
            float bestTurn = float.MaxValue;
            bool found = false, bestClean = false;
            foreach (Vector3 cam in places)
            {
                if (Physics.OverlapSphere(cam, CameraCoverage.LensClearance, RoomSight.SolidMask(), QueryTriggerInteraction.Ignore).Any(c => !DemoRoom.DoorLeaf(c)) || DemoRoom.OverATallThing(cam, solid)) continue; // round 300: 0.35 m clear
                Quaternion q = Quaternion.LookRotation(new Vector3(centre.x, 0.7f, centre.z) - cam);
                // A room with a one-way grid (Grid, round 290): an added camera looks the same way, within 25 degrees (the 180 rule).
                if (GridFacing.TryGetValue(s.Id, out Vector3 facing) && Vector3.Angle(Vector3.ProjectOnPlane(q * Vector3.forward, Vector3.up), facing) > 25f) continue;
                foreach (float f in new[] { 62f, 72f, 84f })
                {
                    if (!pts.All(p => CameraCoverage.Sees(cam, q, f, p, CameraCoverage.GameRoomNear, solid))) continue;
                    Vector3 flat = Vector3.ProjectOnPlane(q * Vector3.forward, Vector3.up).normalized;
                    float turn = want == Vector3.zero ? 0f : Vector3.Angle(flat, want);
                    bool clean = DemoRoom.CleanFrame(s.Id, cam, q, f, solid); // the frame rule: a clean frame first (DemoRoom.FrameRule)
                    // Round 300, step 2: with the frame rule an added camera skips a pose that fails it, or whose near plane cuts a solid.
                    if (DemoRoom.FrameRule.Contains(s.Id) && (!clean || !DemoRoom.ClearLens(cam, q, f))) continue;
                    if ((clean && !bestClean) || (clean == bestClean && turn < bestTurn - 0.01f)) { bestTurn = turn; pos = cam; rot = q; fov = f; found = true; bestClean = clean; }
                    break; // the narrowest lens that frames it all
                }
            }
            return found;
        }
    }
}
#endif
