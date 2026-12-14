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
    /// best lighting for that specific angle setup"). Each greybox camera of floor 2 (Demo.unity's, kept in GreyboxJsonPath since 2026-11-21) keeps its turn (yaw and pitch), its
    /// height and its lens; its place moves with its corner of the stretched room (the warp: a camera near a wall keeps its
    /// distance to it). Its zone: a cell zone grows with the room (its corners through the warp), a zone placed by hand keeps
    /// its size and reaches the walls it reached. Where the stretched floor falls out of every frame, the coverage rule ADDS a
    /// camera (Cam_&lt;Id&gt;_add&lt;n&gt;); it never moves a greybox camera. The 180 pass does not run: it moved cameras.
    /// </summary>
    public static class Act1Cameras
    {
        [System.Serializable]
        public sealed class Zone
        {
            public string Name;
            public Vector3 Centre, Size;
            public int Priority;
            public string Flag;
            public bool ShowWhenRaised;
        }

        [System.Serializable]
        public sealed class Cam
        {
            public string Room, Name;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Fov;
            public List<Zone> Zones = new List<Zone>();
        }

        [System.Serializable]
        private sealed class CamFile
        {
            public string Source;
            public List<Cam> Cameras = new List<Cam>();
        }

        /// <summary>
        /// The greybox cameras of floor 2 and the stair, as Demo.unity held them on 2026-11-21. Bruno retired the Demo scene that
        /// day ("make START load Act1 and retire the Demo scene"), so the builder reads this copy and not the scene.
        /// </summary>
        public const string GreyboxJsonPath = Act1World.Folder + "/act1_greybox_cameras.json";

        /// <summary>
        /// The cameras of the greybox rooms of floor 2 and the stair, read from the copy of the Demo.unity cameras (GreyboxJsonPath).
        /// Act1Cameras.ExportGreybox wrote it from the Demo scene on 2026-11-21 (81 cameras, 81 zones, read back equal); the scene
        /// and the export left git that day.
        /// </summary>
        public static List<Cam> ReadGreybox(ICollection<string> ids)
        {
            if (!System.IO.File.Exists(GreyboxJsonPath)) throw new System.IO.FileNotFoundException("the greybox cameras: " + GreyboxJsonPath);
            CamFile file = JsonUtility.FromJson<CamFile>(System.IO.File.ReadAllText(GreyboxJsonPath));
            List<Cam> list = file.Cameras.Where(c => ids.Contains(c.Room)).ToList();
            Debug.Log($"[Act1Cameras] read {list.Count} greybox cameras of {ids.Count} rooms from {GreyboxJsonPath}");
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

        internal static void ShotPointFor(FixedCamera fc, GameObject owner)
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
        public static List<string> AddForCoverage(Dictionary<string, DemoRoom> rooms, bool patchOnly = false)
        {
            var added = new List<string>();
            patched.Clear();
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
                        // Round 300, step 5: every new camera is a new cut. First a camera of the room whose zone touches the box and that
                        // already frames every point of it takes the box (a zone patch: the edge between two zones moves; no new view).
                        // A zone patch that makes a new flip goes (Patch and PatchAcross guard it: the G5_21 patch of floor 1 at the door
                        // to G12 flipped, and no 180 pass after it could fix that).
                        if (Patch(r, box, inBox, owner, solid, out string patch)) { patched.Add(patch); Physics.SyncTransforms(); continue; }
                        // At the cap (MaxAdded): a camera of the room up to 3 m off takes the box (its patch reaches its zone); else an added camera
                        // of the room moves to frame its own box and this one too; else, for a small box, a camera of the room that frames it;
                        // else the camera that had the points moves a little (Nudge).
                        if (patchOnly || AddedIn(r) >= MaxAdded)
                        {
                            if (Patch(r, box, inBox, owner, solid, out string near3, 3f)) { patched.Add(near3); Physics.SyncTransforms(); continue; }
                            if (Merge(r, box, solid, out string merge)) { patched.Add(merge); Physics.SyncTransforms(); continue; }
                            if (Mathf.Max(box.size.x, box.size.z) <= 2f && Patch(r, box, inBox, owner, solid, out string island, 100f, reach: false)) { patched.Add(island); Physics.SyncTransforms(); continue; }
                            if (Mathf.Max(box.size.x, box.size.z) <= 2f && PatchAcross(r, box, inBox, solid, out string across)) { patched.Add(across); Physics.SyncTransforms(); continue; }
                            if (Nudge(r, pts, solid, out string nudge)) { patched.Add(nudge); Physics.SyncTransforms(); continue; }
                            // patchOnly (the last pass: a new camera there would meet no 180 pass after it): a box of points far apart splits in
                            // two (round 300, step 5, the fifth agent: W14 had two points 9 m apart in one box, and no camera frames both); a
                            // single point stays as it is.
                            if (patchOnly)
                            {
                                if (pts.Count >= 2 && Mathf.Max(box.size.x, box.size.z) > 1.5f) { Split(queue, pts, box); continue; }
                                // A small box only a camera of the next room frames (the lift car of G5: its door is shut at the start, and only
                                // Cam_G13b_03 sees in, through the west spoke): that camera takes the box alone, not reaching its zone.
                                if (Mathf.Max(box.size.x, box.size.z) <= 1.5f && PatchAcross(r, box, inBox, solid, out string island2, reach: false)) { patched.Add(island2); Physics.SyncTransforms(); continue; }
                                Debug.LogWarning($"[Act1Cameras] {r.Spec.Id}: the last pass: {pts.Count} points at {box.center.x:0.0} {box.center.z:0.0} no camera that stands takes");
                                continue;
                            }
                        }
                        if (!BestPose(r, inBox, box.center, owner, solid, out Vector3 pos, out Quaternion rot, out float fov))
                        {
                            // A box no new pose frames: a camera of the room whose zone is up to 3 m off takes it, its patch reaching its zone.
                            if (Patch(r, box, inBox, owner, solid, out string far, 3f)) { patched.Add(far); Physics.SyncTransforms(); continue; }
                            // Else a camera of the next room whose zone is 1.5 m off or less (a doorway: the view of that room comes a step early).
                            if (Mathf.Max(box.size.x, box.size.z) <= 2f && PatchAcross(r, box, inBox, solid, out string across2)) { patched.Add(across2); Physics.SyncTransforms(); continue; }
                            // Else the camera that had the points moves a little to frame them (Nudge: its turn kept, no new flip).
                            if (Nudge(r, pts, solid, out string nudge2)) { patched.Add(nudge2); Physics.SyncTransforms(); continue; }
                            if (pts.Count < 2) { Debug.LogWarning($"[Act1Cameras] {r.Spec.Id}: a point at {pts[0].p} no pose frames ({LeastFill(r, pts[0].p, solid)})"); continue; }
                            Split(queue, pts, box);
                            continue;
                        }
                        if (AddedIn(r) >= MaxAdded) Debug.LogWarning($"[Act1Cameras] {r.Spec.Id}: over the cap of {MaxAdded} added cameras ({pts.Count} points at {box.center.x:0.0} {box.center.z:0.0}: no camera of the room takes them)");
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
                        var zoneBox = new Bounds(new Vector3(box.center.x, r.Root.transform.position.y + 1.5f, box.center.z), new Vector3(box.size.x, 3f, box.size.z)); // a room's own height (floor 1 moves down)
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
            foreach (string a in patched) Debug.Log("[Act1Cameras] patched " + a);
            Debug.Log($"[Act1Cameras] the coverage rule added {added.Count} cameras and gave {patched.Count} boxes to cameras that stand");
            return added;
        }

        /// <summary>The most added cameras (Cam_&lt;Id&gt;_add&lt;n&gt;) a room gets (round 300, step 5: the lead, "every new camera is a new cut").</summary>
        public const int MaxAdded = 2;

        /// <summary>
        /// The exit rule (Bruno, 2026-11-05: "i also need to see the exits"; the Act1 faults of 2026-11-21, item 4), with no camera move (the
        /// frame rule, round 300). For each exit whose camera (the one for the floor 0.7 m in front of it, CameraCoverage.ExitsOutOfView) does
        /// not show it, a camera of the same room that shows it takes a zone over the floor in front of the exit (its width, 0.2 to 1.2 m in).
        /// The zone stays only when that camera frames every floor point in it (the coverage rule), it makes no new flip (the 180 rule), and
        /// every other exit whose floor it takes still shows. Call it last, after every camera pass. Returns one line for each exit it saw.
        /// </summary>
        public static List<string> ExitPatches(GameObject world)
        {
            var lines = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            List<Vector3> all = Points(solid);
            Room[] rooms = world.GetComponentsInChildren<Room>(true);
            int flips0 = FlipsNow(solid);
            FixedCamera CameraAt(Vector3 stand) => TopCameras(world, stand).FirstOrDefault();
            bool Shows(FixedCamera c, Vector3 mouth, Room.Exit e) =>
                c != null && CameraCoverage.SeesExit(c.transform.position, c.transform.rotation, c.fieldOfView, mouth, e.outward, e.width, solid);
            foreach (Room room in rooms.OrderBy(r => r.id, System.StringComparer.Ordinal))
                foreach (Room.Exit exit in room.exits)
                {
                    if (exit.noShot) continue;
                    Vector3 mouth = room.transform.position + exit.mouth;
                    FixedCamera now = CameraAt(mouth - exit.outward * 0.7f);
                    if (ExitShows(world, room, exit, solid)) continue;
                    Vector3 side = new Vector3(exit.outward.z, 0f, -exit.outward.x), centre = mouth - exit.outward * 0.7f;
                    float across = Mathf.Max(1f, exit.width);
                    var box = new Bounds(new Vector3(centre.x, room.transform.position.y + 1.5f, centre.z),
                        new Vector3(Mathf.Abs(side.x) * across + Mathf.Abs(exit.outward.x) * 1f, 3f, Mathf.Abs(side.z) * across + Mathf.Abs(exit.outward.z) * 1f));
                    List<Vector3> inBox = all.Where(q => Mathf.Abs(q.y - room.transform.position.y) < 1.5f && box.Contains(new Vector3(q.x, box.center.y, q.z))).ToList();
                    string made = null;
                    foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).Where(c => !c.followPlayerYaw).OrderBy(c => c == now ? 0 : 1).ThenBy(c => c.name, System.StringComparer.Ordinal))
                    {
                        Transform t = fc.transform;
                        if (!Shows(fc, mouth, exit)) continue;
                        if (!inBox.All(q => CameraCoverage.Sees(t.position, t.rotation, fc.fieldOfView, q, CameraCoverage.GameRoomNear, solid))) continue;
                        int priority = 3;
                        foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
                        {
                            BoxCollider ob = other.GetComponent<BoxCollider>();
                            if (ob != null && other.priority >= priority && ob.bounds.Intersects(box)) priority = other.priority + 1;
                        }
                        GameObject camRoot = MenuLoopSetup.EnsureChild(room.gameObject, "[Cameras]");
                        string name = $"Zone_{room.id}_exit_{exit.to}";
                        MenuLoopSetup.EnsureCameraZone(camRoot, name, box.center, box.size, fc, priority);
                        Physics.SyncTransforms();
                        // Every other exit whose floor the zone takes now: its new camera still shows it.
                        bool others = true;
                        foreach (Room r2 in rooms)
                            foreach (Room.Exit e2 in r2.exits)
                            {
                                if (e2.noShot || (r2 == room && e2.to == exit.to)) continue;
                                Vector3 m2 = r2.transform.position + e2.mouth, s2 = m2 - e2.outward * 0.7f;
                                if (!box.Contains(new Vector3(s2.x, box.center.y, s2.z)) || Mathf.Abs(s2.y - room.transform.position.y) > 1.5f) continue;
                                if (!ExitShows(world, r2, e2, solid)) others = false;
                            }
                        if (!others || FlipsNow(solid) > flips0)
                        {
                            Object.DestroyImmediate(camRoot.transform.Find(name).gameObject);
                            Physics.SyncTransforms();
                            continue;
                        }
                        made = $"{name} to {fc.name} (priority {priority}, {inBox.Count} floor points, was {(now != null ? now.name : "no camera")})";
                        break;
                    }
                    lines.Add(made != null ? $"{room.id} to {exit.to}: {made}"
                        : $"{room.id} to {exit.to}: not fixed: no other camera of the room shows it, frames the floor in front of it and keeps the 180 rule ({(now != null ? now.name : "no camera")}); it needs a camera move");
                }
            return lines;
        }

        /// <summary>
        /// The cameras of the zones of the highest priority at a point (her foot plus 1 m, as CameraCoverage). Two or more: a tie, and the
        /// scene's order picks one, not the same in the editor and in play (2026-11-22: why the count of exits out of view changed by 2).
        /// </summary>
        public static List<FixedCamera> TopCameras(GameObject world, Vector3 stand)
        {
            int top = int.MinValue;
            var cams = new List<FixedCamera>();
            foreach (CameraZone z in LiveZones(world))
            {
                if (!z.Contains(stand + Vector3.up)) continue;
                if (z.priority > top) { top = z.priority; cams.Clear(); }
                if (z.priority == top && !cams.Contains(z.fixedCamera)) cams.Add(z.fixedCamera);
            }
            return cams;
        }

        /// <summary>The exit shows (CameraCoverage.SeesExit) in every camera that the floor 0.7 m in front of it can get.</summary>
        public static bool ExitShows(GameObject world, Room room, Room.Exit exit, int solid)
        {
            Vector3 mouth = room.transform.position + exit.mouth;
            List<FixedCamera> cams = TopCameras(world, mouth - exit.outward * 0.7f);
            return cams.Count > 0 && cams.All(c => CameraCoverage.SeesExit(c.transform.position, c.transform.rotation, c.fieldOfView, mouth, exit.outward, exit.width, solid));
        }

        /// <summary>The rows of devlog-notes/2026-11-21_r300_camera_moves.tsv for the moves of the last ExitsAndFrames (the build log prints them).</summary>
        public static readonly List<string> MoveRows = new List<string>();

        private static string Row(FixedCamera fc, string room, string change, Vector3 p0, Quaternion q0, float fov0, float fill0, float fill1)
        {
            string F(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            string Pose(Vector3 p, Quaternion q, float f) => string.Join("\t", F(p.x), F(p.y), F(p.z), F(q.eulerAngles.y), F(Mathf.DeltaAngle(0f, q.eulerAngles.x)), F(f));
            Transform t = fc.transform;
            return string.Join("\t", fc.name, room, change, change == "added" ? "\t\t\t\t\t" : Pose(p0, q0, fov0), change == "added" ? "" : F(fill0), Pose(t.position, t.rotation, fc.fieldOfView), F(fill1));
        }

        /// <summary>
        /// The last camera pass (2026-11-22, Bruno: "Fix the exits"), after the signs (their faces are in the sight proxies of the frame rule):
        /// 1. every camera whose frame a near wall or thing fills over its limit (Act1FrameRuleTests) takes the nearest pose under it;
        /// 2. the zone patches of ExitPatches (a camera of the room that shows the exit takes the floor in front of it);
        /// 3. for each exit still out of view: its camera moves to show it; else another camera of the room moves to show it and takes the
        ///    floor in front of it; else a new camera does.
        /// Every move keeps the frame rule (limit less FrameMargin), the lens clear, the camera in its room and off a tall thing, every floor
        /// point the camera frames, every exit it shows, and makes no new flip (the 180 rule). Returns the log lines; MoveRows the tsv rows.
        /// </summary>
        public static List<string> ExitsAndFrames(Dictionary<string, DemoRoom> rooms, GameObject world)
        {
            var lines = new List<string>();
            MoveRows.Clear();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            int flips0 = FlipsNow(solid);
            Room[] all = world.GetComponentsInChildren<Room>(true);
            Room RoomOfCam(FixedCamera fc) => fc.GetComponentInParent<Room>(true);
            DemoRoom DemoOf(Room room) => room != null && rooms.TryGetValue(room.id, out DemoRoom d) && d.Root == room.gameObject ? d : null;
            // The exits a camera shows now as the camera of the floor in front of them: a move must keep them.
            List<(Room room, Room.Exit e)> ShownBy(FixedCamera fc)
            {
                var list = new List<(Room, Room.Exit)>();
                foreach (Room r2 in all)
                    foreach (Room.Exit e2 in r2.exits)
                    {
                        if (e2.noShot) continue;
                        Vector3 m2 = r2.transform.position + e2.mouth;
                        if (!TopCameras(world, m2 - e2.outward * 0.7f).Contains(fc)) continue;
                        if (CameraCoverage.SeesExit(fc.transform.position, fc.transform.rotation, fc.fieldOfView, m2, e2.outward, e2.width, solid)) list.Add((r2, e2));
                    }
                return list;
            }

            // 0. A camera whose subject the frame passes left in a corner takes the pose that centres it (the red pass of 2026-11-22:
            //    Cam_G5_car, moved to a steep view with the car in the lower right). The rules of every move hold.
            Dictionary<FixedCamera, List<Vector3>> owned = Owned(solid);
            foreach (FixedCamera fc in world.GetComponentsInChildren<FixedCamera>(true).Where(c => Recentred.Contains(c.name)).ToList())
            {
                Room room = RoomOfCam(fc);
                DemoRoom dr = DemoOf(room);
                if (dr == null) continue;
                List<CameraZone> zs = ZonesOf(fc);
                if (zs.Count == 0) continue;
                Vector3 target = zs[0].GetComponent<BoxCollider>().bounds.center;
                target.y = room.transform.position.y + 1f;
                Vector3 p0 = fc.transform.position; Quaternion q0 = fc.transform.rotation; float f0 = fc.fieldOfView;
                float fill0 = DemoRoom.Fill(room.id, p0, q0, f0, solid);
                string res = Recentre(dr, fc, target, owned, ShownBy(fc), solid, ref flips0, out float off0, out float off1);
                if (res == null) { lines.Add($"centre: {fc.name} ({room.id}): its subject {off0:0.00} off the middle of the frame; {LastBestTry}"); continue; }
                float fill1 = DemoRoom.Fill(room.id, fc.transform.position, fc.transform.rotation, fc.fieldOfView, solid);
                MoveRows.Add(Row(fc, room.id, "moved", p0, q0, f0, fill0, fill1));
                lines.Add($"centre: {fc.name} ({room.id}): its subject {off0:0.00} to {off1:0.00} off the middle of the frame (1 = the edge), fill {fill0:P0} to {fill1:P0}: {res}");
            }
            owned = Owned(solid);

            // 1. The frames over their limit.
            foreach (FixedCamera fc in world.GetComponentsInChildren<FixedCamera>(true).Where(c => !c.followPlayerYaw).OrderBy(c => c.name, System.StringComparer.Ordinal).ToList())
            {
                Room room = RoomOfCam(fc);
                DemoRoom dr = DemoOf(room);
                if (room == null || dr == null) continue;
                Transform t = fc.transform;
                float limit = DemoRoom.LimitOf(room, fc.name);
                float fill = DemoRoom.Fill(room.id, t.position, t.rotation, fc.fieldOfView, solid);
                if (fill < limit) continue;
                Vector3 p0 = t.position; Quaternion q0 = t.rotation; float f0 = fc.fieldOfView;
                bool ok = Search(dr, fc, null, owned, ShownBy(fc), solid, 3f, 45f, ref flips0, out float fill1);
                lines.Add(ok ? $"frame: {fc.name} ({room.id}) fill {fill:P0} to {fill1:P0} (limit {limit:P0}): {PoseText(p0, q0, f0)} to {DemoRoom.PoseText(fc)}"
                             : $"frame: {fc.name} ({room.id}) fill {fill:P0} (limit {limit:P0}): NOT FIXED, {LastBestTry}");
                if (ok) MoveRows.Add(Row(fc, room.id, "moved", p0, q0, f0, fill, fill1));
            }

            // 2. The patches.
            lines.AddRange(ExitPatches(world));
            flips0 = Mathf.Min(flips0, FlipsNow(solid));

            // 3. The moves for the exits still out of view.
            List<Vector3> points = Points(solid);
            foreach (Room room in all.OrderBy(r => r.id, System.StringComparer.Ordinal))
                foreach (Room.Exit exit in room.exits)
                {
                    if (exit.noShot || ExitShows(world, room, exit, solid)) continue;
                    DemoRoom dr = DemoOf(room);
                    Vector3 mouth = room.transform.position + exit.mouth;
                    string label = $"{room.id} to {exit.to}";
                    if (dr == null) { lines.Add($"exit: {label}: no room builder (not moved)"); continue; }
                    owned = Owned(solid);
                    List<FixedCamera> now = TopCameras(world, mouth - exit.outward * 0.7f);
                    string done = null;
                    var tries = new List<string>();
                    // 0. A tie of zones at the exit floor where one of the tied cameras shows the exit: its zone goes over the others (W8 to W7).
                    if (now.Count > 1 && TieBreak(world, room, exit, now, owned, solid, ref flips0, out string tie)) done = tie;
                    // a. Its own camera (a tie: each one in turn, the others then must show it too, so the patch of b follows).
                    foreach (FixedCamera fc in now.Where(c => c != null && !c.followPlayerYaw && RoomOfCam(c) == room && done == null))
                    {
                        Transform t = fc.transform;
                        Vector3 p0 = t.position; Quaternion q0 = t.rotation; float f0 = fc.fieldOfView;
                        float fill0 = DemoRoom.Fill(room.id, p0, q0, f0, solid);
                        if (!Search(dr, fc, (mouth, exit), owned, ShownBy(fc), solid, 3f, 45f, ref flips0, out float fill1)) { tries.Add($"{fc.name}: {LastBestTry}"); continue; }
                        MoveRows.Add(Row(fc, room.id, "moved", p0, q0, f0, fill0, fill1));
                        done = $"{fc.name} moved, fill {fill0:P0} to {fill1:P0}: {PoseText(p0, q0, f0)} to {DemoRoom.PoseText(fc)}";
                        break;
                    }
                    if (done != null && !ExitShows(world, room, exit, solid))
                    {
                        List<FixedCamera> tiedNow = TopCameras(world, mouth - exit.outward * 0.7f);
                        if (tiedNow.Count > 1 && TieBreak(world, room, exit, tiedNow, Owned(solid), solid, ref flips0, out string tie2)) done += "; then " + tie2;
                        else done += "; a tie stays, the patch follows";
                    }
                    if (ExitShows(world, room, exit, solid)) { lines.Add($"exit: {label}: {done}"); continue; }
                    if (done == null || !ExitShows(world, room, exit, solid))
                    {
                        // b. Another camera of the room moves to show it, and takes the floor in front of it.
                        Bounds box = ExitBox(room, exit);
                        List<Vector3> inBox = points.Where(q => Mathf.Abs(q.y - room.transform.position.y) < 1.5f && box.Contains(new Vector3(q.x, box.center.y, q.z))).ToList();
                        foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).Where(c => !c.followPlayerYaw).OrderBy(c => now.Contains(c) ? 0 : 1).ThenBy(c => c.name, System.StringComparer.Ordinal).ToList())
                        {
                            Transform t = fc.transform;
                            Vector3 p0 = t.position; Quaternion q0 = t.rotation; float f0 = fc.fieldOfView;
                            float fill0 = DemoRoom.Fill(room.id, p0, q0, f0, solid);
                            bool moved = !(CameraCoverage.SeesExit(p0, q0, f0, mouth, exit.outward, exit.width, solid) && inBox.All(q => CameraCoverage.Sees(p0, q0, f0, q, CameraCoverage.GameRoomNear, solid)));
                            if (moved && !Search(dr, fc, (mouth, exit), owned, ShownBy(fc), solid, 3f, 45f, ref flips0, out float _, inBox)) { tries.Add($"{fc.name} with the exit floor: {LastBestTry}"); continue; }
                            if (!PatchWith(world, room, exit, box, fc, solid, ref flips0, out string zone)) { if (moved) Set(dr.Root, fc, p0, q0, f0); Physics.SyncTransforms(); continue; }
                            float fill1 = DemoRoom.Fill(room.id, t.position, t.rotation, fc.fieldOfView, solid);
                            if (moved) MoveRows.Add(Row(fc, room.id, "moved", p0, q0, f0, fill0, fill1));
                            done = (done != null ? done + "; then " : "") + $"{fc.name} {(moved ? $"moved (fill {fill0:P0} to {fill1:P0}, {PoseText(p0, q0, f0)} to {DemoRoom.PoseText(fc)})" : "as it stands")} takes {zone}";
                            break;
                        }
                    }
                    if (!ExitShows(world, room, exit, solid))
                    {
                        // c. A new camera for the floor in front of the exit.
                        // c. A new camera for the floor in front of the exit; else (round 379) a new camera on the far side that looks at the exit
                        //    and takes the part of the room near it (a split across the way to the exit: her walk over the cut goes into the
                        //    depth of both frames, so the cut makes no flip).
                        foreach (float split in new[] { 0f, 0.5f, 0.4f, 0.6f })
                        {
                            if (!NewExitCamera(dr, room, exit, points, solid, ref flips0, out FixedCamera nc, out string zone, split))
                            {
                                tries.Add((split > 0f ? $"a new camera for {split:P0} of the room: " : "a new camera: ") + LastBestTry);
                                continue;
                            }
                            float fill1 = DemoRoom.Fill(room.id, nc.transform.position, nc.transform.rotation, nc.fieldOfView, solid);
                            MoveRows.Add(Row(nc, room.id, "added", Vector3.zero, Quaternion.identity, 0f, 0f, fill1));
                            done = (done != null ? done + "; then " : "") + $"new {nc.name} {DemoRoom.PoseText(nc)} (fill {fill1:P0}) takes {zone}" + (split > 0f ? $", {split:P0} of the room by the exit" : "");
                            break;
                        }
                    }
                    if (!ExitShows(world, room, exit, solid))
                    {
                        // d. A tie at the floor in front of the exit that no move broke (round 387, W8 to W7): a small zone round her stand
                        //    point for the tied camera that shows the exit, over the others, so the object order no longer picks the camera.
                        Vector3 stand = mouth - exit.outward * 0.7f;
                        var small = new Bounds(new Vector3(stand.x, room.transform.position.y + 1.5f, stand.z), new Vector3(0.6f, 3f, 0.6f));
                        List<Vector3> inSmall = points.Where(q => Mathf.Abs(q.y - room.transform.position.y) < 1.5f && small.Contains(new Vector3(q.x, small.center.y, q.z))).ToList();
                        foreach (FixedCamera fc in TopCameras(world, stand).Where(c => c != null && !c.followPlayerYaw && CameraCoverage.SeesExit(c.transform.position, c.transform.rotation, c.fieldOfView, mouth, exit.outward, exit.width, solid)))
                        {
                            Transform t = fc.transform;
                            if (!inSmall.All(q => CameraCoverage.Sees(t.position, t.rotation, fc.fieldOfView, q, CameraCoverage.GameRoomNear, solid))) { tries.Add($"{fc.name} does not frame the floor at the stand point"); continue; }
                            if (PatchBox(world, room, $"Zone_{room.id}_exit_{exit.to}_tie", small, fc, solid, ref flips0, out string tz)) { done = (done != null ? done + "; then " : "") + $"the tie broken by {tz} for {fc.name}"; break; }
                            tries.Add($"{fc.name}: a small zone at the stand point adds a flip or loses an exit");
                        }
                    }
                    lines.Add($"exit: {label}: " + (ExitShows(world, room, exit, solid) ? done : "NOT FIXED" + (done != null ? $" ({done})" : "") + ": " + string.Join(" | ", tries)));
                }
            // 3b. The ties at an exit floor that a face move of 0.1 m or less breaks (round 387).
            lines.AddRange(NudgeExitTies(world).Select(l => "tie: " + l));

            // 4. The floor points still out of the frame of their camera (the coverage rule, CameraCoverage.Check): a camera of the room
            //    whose zone is near takes the point; else a camera of the next room through the doorway; else its camera moves to frame it.
            foreach (var miss in Missed(solid).Where(m => m.owner == null || !m.owner.followPlayerYaw))
            {
                Vector3 p = miss.p;
                Room room = miss.owner != null ? RoomOfCam(miss.owner) : all.FirstOrDefault(r => RoomSight.InFootprint(r, p, 0f));
                DemoRoom dr = DemoOf(room);
                string label = $"floor point {p.x:0.0} {p.z:0.0} ({room?.id}, {(miss.owner != null ? miss.owner.name : "no camera")})";
                if (dr == null) { lines.Add($"coverage: {label}: no room builder"); continue; }
                var box = new Bounds(new Vector3(p.x, room.transform.position.y + 1.5f, p.z), new Vector3(0.5f, 3f, 0.5f));
                var inBox = new List<Vector3> { p };
                if (Patch(dr, box, inBox, miss.owner, solid, out string line, 3f)) { lines.Add($"coverage: {label}: {line}"); continue; }
                if (PatchAcross(dr, box, inBox, solid, out line)) { lines.Add($"coverage: {label}: {line}"); continue; }
                if (miss.owner != null && RoomOfCam(miss.owner) == room)
                {
                    FixedCamera fc = miss.owner;
                    Vector3 p0 = fc.transform.position; Quaternion q0 = fc.transform.rotation; float f0 = fc.fieldOfView;
                    float fill0 = DemoRoom.Fill(room.id, p0, q0, f0, solid);
                    flips0 = Mathf.Min(flips0, FlipsNow(solid));
                    if (Search(dr, fc, null, Owned(solid), ShownBy(fc), solid, 3f, 45f, ref flips0, out float fill1, inBox))
                    {
                        MoveRows.Add(Row(fc, room.id, "moved", p0, q0, f0, fill0, fill1));
                        lines.Add($"coverage: {label}: {fc.name} moved to frame it, fill {fill0:P0} to {fill1:P0}: {PoseText(p0, q0, f0)} to {DemoRoom.PoseText(fc)}");
                        continue;
                    }
                }
                if (NewPointCamera(dr, room, p, miss.owner, solid, ref flips0, out FixedCamera pc, out string pz))
                {
                    MoveRows.Add(Row(pc, room.id, "added", Vector3.zero, Quaternion.identity, 0f, 0f, DemoRoom.Fill(room.id, pc.transform.position, pc.transform.rotation, pc.fieldOfView, solid)));
                    lines.Add($"coverage: {label}: new {pc.name} {DemoRoom.PoseText(pc)} takes {pz}");
                    continue;
                }
                lines.Add($"coverage: {label}: NOT FIXED: no camera of the room or the next one frames it; {LastBestTry}");
            }
            return lines;
        }

        /// <summary>The cameras whose subject (the middle of their zone, 1 m over the floor) the last pass centres in the frame.</summary>
        public static readonly HashSet<string> Recentred = new HashSet<string> { "Cam_G5_car" };

        /// <summary>
        /// The pose (up to 1.5 m off, down to 0.6 m lower, turned to the target within 30 degrees, four lenses) that puts the target nearest
        /// the middle of the frame and keeps every rule of Search (its floor, its exits, the frame rule with a margin, a clear lens, the room,
        /// no tall thing under it, no new flip). Applied when it centres the target better by 0.1 of the half frame or more. Returns the new pose.
        /// </summary>
        private static string Recentre(DemoRoom r, FixedCamera fc, Vector3 target, Dictionary<FixedCamera, List<Vector3>> keep, List<(Room room, Room.Exit e)> exits,
            int solid, ref int flips0, out float off0, out float off1)
        {
            LastBestTry = "";
            string id = r.Spec.Id;
            Room room = r.Root.GetComponent<Room>();
            Transform t = fc.transform;
            Vector3 o = t.position;
            Quaternion q0 = t.rotation;
            float fov0 = fc.fieldOfView;
            float Off(Vector3 p, Quaternion q, float f)
            {
                Vector3 l = Quaternion.Inverse(q) * (target - p);
                if (l.z <= 0.1f) return 9f;
                float tan = Mathf.Tan(f * 0.5f * Mathf.Deg2Rad);
                return Mathf.Max(Mathf.Abs(l.x / (l.z * tan * CameraCoverage.Aspect)), Mathf.Abs(l.y / (l.z * tan)));
            }
            off0 = Off(o, q0, fov0);
            off1 = off0;
            List<Vector3> must = (keep.TryGetValue(fc, out var mine) ? mine : new List<Vector3>()).Where(p => CameraCoverage.Sees(o, q0, fov0, p, CameraCoverage.GameRoomNear, solid)).ToList();
            bool inside = room != null && RoomSight.InFootprint(room, o, -0.05f), tall = DemoRoom.OverATallThing(o, solid);
            float limit = DemoRoom.LimitOf(id, fc.name) - FrameMargin;
            var cands = new List<(Vector3 p, Quaternion q, float fov, float cost)>();
            for (float dx = -1.5f; dx <= 1.51f; dx += 0.25f)
                for (float dz = -1.5f; dz <= 1.51f; dz += 0.25f)
                    foreach (float dy in new[] { 0f, -0.3f, -0.6f })
                    {
                        if (dx * dx + dz * dz > 1.5f * 1.5f + 0.01f) continue;
                        Vector3 p = o + new Vector3(dx, dy, dz);
                        Quaternion look = Quaternion.LookRotation((target - p).normalized, Vector3.up);
                        float lp = Mathf.DeltaAngle(0f, look.eulerAngles.x), ly = look.eulerAngles.y;
                        for (float dyaw = -30f; dyaw <= 30.1f; dyaw += 5f)
                            foreach (float dp in new[] { 0f, 5f, -5f, 10f, -10f })
                                foreach (float f in new[] { fov0, 62f, 72f, 84f }.Distinct())
                                {
                                    Quaternion q = Quaternion.Euler(Mathf.Clamp(lp + dp, 5f, 85f), ly + dyaw, 0f);
                                    float off = Off(p, q, f);
                                    if (off > off0 - 0.1f) continue;
                                    cands.Add((p, q, f, off + Mathf.Sqrt(dx * dx + dz * dz) * 0.05f + Mathf.Abs(dy) * 0.05f));
                                }
                    }
            int tries = 0;
            string why = "no pose centres it better";
            var stops = new int[7];
            foreach (var c in cands.OrderBy(c => c.cost))
            {
                if (inside && !RoomSight.InFootprint(room, c.p, -0.3f)) { stops[0]++; continue; }
                if (!tall && DemoRoom.OverATallThing(c.p, solid)) { stops[1]++; continue; }
                if (!exits.All(x => CameraCoverage.SeesExit(c.p, c.q, c.fov, x.room.transform.position + x.e.mouth, x.e.outward, x.e.width, solid))) { stops[2]++; why = "its exits"; continue; }
                if (!DemoRoom.ClearLens(c.p, c.q, c.fov)) { stops[3]++; why = "a clear lens"; continue; }
                if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, limit) >= limit) { stops[4]++; why = "the frame rule"; continue; }
                if (!must.All(p => CameraCoverage.Sees(c.p, c.q, c.fov, p, CameraCoverage.GameRoomNear, solid))) { stops[5]++; why = "its floor"; continue; }
                Set(r.Root, fc, c.p, c.q, c.fov);
                Physics.SyncTransforms();
                int flips = FlipsNow(solid);
                if (flips > flips0)
                {
                    why = "the 180 rule";
                    stops[6]++;
                    Set(r.Root, fc, o, q0, fov0);
                    Physics.SyncTransforms();
                    if (++tries >= FlipTries) break;
                    continue;
                }
                flips0 = flips;
                off1 = Off(c.p, c.q, c.fov);
                Moves.Add($"centre {fc.name} ({id}): {PoseText(o, q0, fov0)} to {DemoRoom.PoseText(fc)}");
                return $"{PoseText(o, q0, fov0)} to {DemoRoom.PoseText(fc)}";
            }
            LastBestTry = $"{cands.Count} better poses, stopped by: the room {stops[0]}, a tall thing {stops[1]}, its exits {stops[2]}, a clear lens {stops[3]}, the frame rule {stops[4]}, its floor {stops[5]}, the 180 rule {stops[6]} (the last: {why})";
            return null;
        }

        private static string PoseText(Vector3 p, Quaternion q, float fov) =>
            $"({p.x:0.00} {p.y:0.00} {p.z:0.00}, yaw {q.eulerAngles.y:0}, pitch {Mathf.DeltaAngle(0f, q.eulerAngles.x):0}, fov {fov:0})";

        /// <summary>The floor in front of an exit: its width (1 m at least), from 0.2 to 1.2 m in, 3 m high.</summary>
        private static Bounds ExitBox(Room room, Room.Exit exit)
        {
            Vector3 mouth = room.transform.position + exit.mouth;
            Vector3 side = new Vector3(exit.outward.z, 0f, -exit.outward.x), centre = mouth - exit.outward * 0.7f;
            float across = Mathf.Max(1f, exit.width);
            return new Bounds(new Vector3(centre.x, room.transform.position.y + 1.5f, centre.z),
                new Vector3(Mathf.Abs(side.x) * across + Mathf.Abs(exit.outward.x) * 1f, 3f, Mathf.Abs(side.z) * across + Mathf.Abs(exit.outward.z) * 1f));
        }

        /// <summary>A zone for the camera over the floor in front of the exit, over every zone it meets; it stays when the exit shows, every other exit whose floor it takes still shows, and no new flip comes.</summary>
        private static bool PatchWith(GameObject world, Room room, Room.Exit exit, Bounds box, FixedCamera fc, int solid, ref int flips0, out string name)
        {
            int priority = 3;
            foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
            {
                BoxCollider ob = other.GetComponent<BoxCollider>();
                if (ob != null && other.priority >= priority && ob.bounds.Intersects(box)) priority = other.priority + 1;
            }
            GameObject camRoot = MenuLoopSetup.EnsureChild(room.gameObject, "[Cameras]");
            name = $"Zone_{room.id}_exit_{exit.to}";
            Transform old = camRoot.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            MenuLoopSetup.EnsureCameraZone(camRoot, name, box.center, box.size, fc, priority);
            Physics.SyncTransforms();
            bool ok = ExitShows(world, room, exit, solid);
            if (ok)
                foreach (Room r2 in world.GetComponentsInChildren<Room>(true))
                    foreach (Room.Exit e2 in r2.exits)
                    {
                        if (e2.noShot) continue;
                        Vector3 s2 = r2.transform.position + e2.mouth - e2.outward * 0.7f;
                        if (box.Contains(new Vector3(s2.x, box.center.y, s2.z)) && Mathf.Abs(s2.y - room.transform.position.y) < 1.5f && !ExitShows(world, r2, e2, solid)) ok = false;
                    }
            int flips = ok ? FlipsNow(solid) : 0;
            if (!ok || flips > flips0)
            {
                Object.DestroyImmediate(camRoot.transform.Find(name).gameObject);
                Physics.SyncTransforms();
                return false;
            }
            name += $" (priority {priority})";
            return true;
        }

        /// <summary>
        /// Round 739 (G22, two cameras, no new camera, no frame rule exception): the poses of the two cameras of a room searched together, with
        /// one split of the room into two zones. A pose pair passes when each camera frames every floor point of its side of the split, each
        /// pose keeps the frame rule (its limit less FrameMargin), a clear lens, its place in the room and off a tall thing, and the pair makes
        /// no new flip (the 180 rule), keeps every exit that the room's cameras show now, and leaves no floor point of the room out of frame.
        /// The search: each camera within 1 m of its place (0.25 m steps, 0.3 m lower too), its turn within 90 degrees (7.5 degree steps), its
        /// pitch from pitchMin to pitchMax (4 degree steps), fov 62, 72 or 84; the split along x or z in 0.25 m steps. The zones of the two
        /// cameras in the room are replaced by the two zones of the split (the same names, Zone_&lt;room&gt;_00 and _01, priority 1). Needs the sight
        /// proxies and the room in DemoRoom.FrameRule, as ExitsAndFrames. Returns the log lines; on no pass, the room is as it was.
        /// </summary>
        public static List<string> TwoCameraRoom(GameObject world, Room room, float pitchMin = 22f, float pitchMax = 46f)
        {
            var lines = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            FixedCamera[] cams = room.GetComponentsInChildren<FixedCamera>(true).Where(c => !c.followPlayerYaw).OrderBy(c => c.name, System.StringComparer.Ordinal).ToArray();
            if (cams.Length != 2) { lines.Add($"{room.id}: {cams.Length} cameras, not 2: no change"); return lines; }
            GameObject camRoot = MenuLoopSetup.EnsureChild(room.gameObject, "[Cameras]");
            List<CameraZone> oldZones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None)
                .Where(z => cams.Contains(z.fixedCamera) && z.GetComponent<BoxCollider>() != null && z.transform.IsChildOf(room.transform)).ToList();
            if (oldZones.Count == 0) { lines.Add($"{room.id}: no zones of its cameras: no change"); return lines; }
            Bounds box = oldZones[0].GetComponent<BoxCollider>().bounds;
            foreach (CameraZone z in oldZones) box.Encapsulate(z.GetComponent<BoxCollider>().bounds);
            float fy = room.transform.position.y;
            List<Vector3> pts = Points(solid).Where(p => Mathf.Abs(p.y - fy) < 1.5f && RoomSight.InFootprint(room, p, 0f) && box.Contains(new Vector3(p.x, box.center.y, p.z))).ToList();
            int n = pts.Count;
            if (n == 0 || n > 128) { lines.Add($"{room.id}: {n} floor points: no change"); return lines; }
            int missed0 = Missed(solid).Count(m => pts.Any(p => (p - m.p).sqrMagnitude < 0.01f));
            if (missed0 == 0) { lines.Add($"{room.id}: every floor point is in frame: no change"); return lines; }
            (ulong a, ulong b) Bit(int i) => i < 64 ? (1UL << i, 0UL) : (0UL, 1UL << (i - 64));
            bool Sub((ulong a, ulong b) x, (ulong a, ulong b) y) => (x.a & ~y.a) == 0 && (x.b & ~y.b) == 0;

            // The candidates of each camera, with the points each one frames.
            var cand = new List<(Vector3 p, Quaternion q, float f, float cost, (ulong a, ulong b) m)>[2];
            for (int k = 0; k < 2; k++)
            {
                Transform t = cams[k].transform;
                Vector3 o = t.position;
                float yaw0 = t.eulerAngles.y, pitch0 = Mathf.DeltaAngle(0f, t.eulerAngles.x), f0 = cams[k].fieldOfView;
                bool inside = RoomSight.InFootprint(room, o, -0.05f);
                var list = new List<(Vector3, Quaternion, float, float, (ulong, ulong))>();
                for (float dx = -1f; dx <= 1.01f; dx += 0.25f)
                    for (float dz = -1f; dz <= 1.01f; dz += 0.25f)
                    {
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > 1.01f) continue;
                        foreach (float dy in new[] { 0f, -0.3f })
                        {
                            Vector3 p = o + new Vector3(dx, dy, dz);
                            if (inside && !RoomSight.InFootprint(room, p, -0.3f)) continue;
                            for (float dyaw = -90f; dyaw <= 90.01f; dyaw += 7.5f)
                                for (float pitch = pitchMin; pitch <= pitchMax + 0.01f; pitch += 4f)
                                    foreach (float f in new[] { 62f, 72f, 84f })
                                    {
                                        Quaternion q = Quaternion.Euler(pitch, yaw0 + dyaw, 0f);
                                        ulong ma = 0, mb = 0;
                                        for (int i = 0; i < n; i++)
                                            if (CameraCoverage.Sees(p, q, f, pts[i], CameraCoverage.GameRoomNear, solid)) { var bt = Bit(i); ma |= bt.a; mb |= bt.b; }
                                        if (ma == 0 && mb == 0) continue;
                                        list.Add((p, q, f, d + Mathf.Abs(dy) + Mathf.Abs(pitch - pitch0) / 10f + Mathf.Abs(dyaw) / 10f + (Mathf.Abs(f - f0) > 0.5f ? 0.15f : 0f), (ma, mb)));
                                    }
                        }
                    }
                cand[k] = list.OrderBy(c => c.Item4).ToList();
                lines.Add($"{room.id}: {cams[k].name}: {cand[k].Count} poses frame a point of the room ({n} points)");
            }

            // The checks of one pose that need no other camera, kept for each pose tried.
            var okCache = new Dictionary<(int, int), bool>();
            bool PoseOk(int k, int i)
            {
                if (okCache.TryGetValue((k, i), out bool ok)) return ok;
                var c = cand[k][i];
                float limit = DemoRoom.LimitOf(room.id, cams[k].name) - FrameMargin;
                bool tall0 = DemoRoom.OverATallThing(cams[k].transform.position, solid);
                ok = (tall0 || !DemoRoom.OverATallThing(c.p, solid)) && DemoRoom.ClearLens(c.p, c.q, c.f) && DemoRoom.Fill(room.id, c.p, c.q, c.f, solid, limit) < limit;
                okCache[(k, i)] = ok;
                return ok;
            }

            // The splits: along x or along z, each side to either camera.
            var splits = new List<(int axis, float at, int west)>();
            for (int axis = 0; axis < 2; axis++)
            {
                float lo = axis == 0 ? box.min.x : box.min.z, hi = axis == 0 ? box.max.x : box.max.z;
                for (float s = lo + 0.5f; s <= hi - 0.49f; s += 0.25f) { splits.Add((axis, s, 0)); splits.Add((axis, s, 1)); }
            }
            var pairs = new List<(float cost, int i0, int i1, (int axis, float at, int west) split)>();
            foreach (var sp in splits)
            {
                // Side "low" (x or z under the split) to camera sp.west, the other side to the other camera.
                ulong la = 0, lb = 0, ha = 0, hb = 0;
                for (int i = 0; i < n; i++)
                {
                    var bt = Bit(i);
                    bool low = (sp.axis == 0 ? pts[i].x : pts[i].z) < sp.at;
                    if (low) { la |= bt.a; lb |= bt.b; } else { ha |= bt.a; hb |= bt.b; }
                }
                if ((la == 0 && lb == 0) || (ha == 0 && hb == 0)) continue;
                var need = new (ulong a, ulong b)[2];
                need[sp.west] = (la, lb); need[1 - sp.west] = (ha, hb);
                var best = new List<int>[2];
                for (int k = 0; k < 2; k++)
                {
                    best[k] = new List<int>();
                    for (int i = 0; i < cand[k].Count && best[k].Count < 3; i++)
                        if (Sub(need[k], cand[k][i].m) && PoseOk(k, i)) best[k].Add(i);
                }
                foreach (int i0 in best[0]) foreach (int i1 in best[1]) pairs.Add((cand[0][i0].cost + cand[1][i1].cost, i0, i1, sp));
            }
            lines.Add($"{room.id}: {splits.Count} splits, {pairs.Count} pose pairs pass the frame, the lens and the frame rule");
            if (pairs.Count == 0) return lines;

            // The joint checks, the cheapest pair first: the zones of the split, no new flip, the exits kept, no point out of frame.
            var keepPose = cams.Select(c => (c.transform.position, c.transform.rotation, c.fieldOfView)).ToArray();
            var keepZones = oldZones.Select(z => (z.name, z.transform.position, z.GetComponent<BoxCollider>().size, z.GetComponent<BoxCollider>().center, z.fixedCamera, z.priority)).ToList();
            int flips0 = FlipsNow(solid);
            var exits = new List<(Room r, Room.Exit e)>();
            foreach (Room r in world.GetComponentsInChildren<Room>(true))
                foreach (Room.Exit e in r.exits)
                    if ((r == room || e.to == room.id) && ExitShows(world, r, e, solid)) exits.Add((r, e));
            foreach (CameraZone z in oldZones) Object.DestroyImmediate(z.gameObject);
            void Zones((int axis, float at, int west) sp)
            {
                foreach (Transform ch in camRoot.transform.Cast<Transform>().ToList())
                    if (ch.name.StartsWith("Zone_" + room.id + "_0") && ch.GetComponent<CameraZone>() != null) Object.DestroyImmediate(ch.gameObject);
                Bounds low = box, high = box;
                if (sp.axis == 0) { low.SetMinMax(box.min, new Vector3(sp.at, box.max.y, box.max.z)); high.SetMinMax(new Vector3(sp.at, box.min.y, box.min.z), box.max); }
                else { low.SetMinMax(box.min, new Vector3(box.max.x, box.max.y, sp.at)); high.SetMinMax(new Vector3(box.min.x, box.min.y, sp.at), box.max); }
                Bounds b0 = sp.west == 0 ? low : high, b1 = sp.west == 0 ? high : low;
                MenuLoopSetup.EnsureCameraZone(camRoot, $"Zone_{room.id}_00", b0.center, b0.size, cams[0], 1);
                MenuLoopSetup.EnsureCameraZone(camRoot, $"Zone_{room.id}_01", b1.center, b1.size, cams[1], 1);
                Physics.SyncTransforms();
            }
            int tried = 0;
            foreach (var pr in pairs.OrderBy(x => x.cost))
            {
                if (++tried > FlipTries) break;
                var c0 = cand[0][pr.i0]; var c1 = cand[1][pr.i1];
                Set(room.gameObject, cams[0], c0.p, c0.q, c0.f);
                Set(room.gameObject, cams[1], c1.p, c1.q, c1.f);
                Zones(pr.split);
                int flips = FlipsNow(solid);
                int lost = exits.Count(x => !ExitShows(world, x.r, x.e, solid));
                int missed = Missed(solid).Count(m => pts.Any(p => (p - m.p).sqrMagnitude < 0.01f));
                string poses = $"{cams[0].name} {DemoRoom.PoseText(cams[0])} fill {DemoRoom.Fill(room.id, c0.p, c0.q, c0.f, solid):P0}, {cams[1].name} {DemoRoom.PoseText(cams[1])} fill {DemoRoom.Fill(room.id, c1.p, c1.q, c1.f, solid):P0}, split {(pr.split.axis == 0 ? "x" : "z")} {pr.split.at:0.00}";
                if (flips > flips0 || lost > 0 || missed > 0)
                {
                    lines.Add($"{room.id}: try {tried}: {poses}: {flips - flips0} more flip steps, {lost} exits lost, {missed} points out of frame");
                    continue;
                }
                Moves.Add($"two camera room {room.id}: {poses}");
                lines.Add($"{room.id}: PASS at try {tried}: {poses}; points out of frame {missed0} to 0, {exits.Count} exits kept, flips {flips0} to {flips}");
                return lines;
            }
            // No pair passes: the room as it was.
            for (int k = 0; k < 2; k++) Set(room.gameObject, cams[k], keepPose[k].Item1, keepPose[k].Item2, keepPose[k].Item3);
            foreach (Transform ch in camRoot.transform.Cast<Transform>().ToList())
                if (ch.name.StartsWith("Zone_" + room.id + "_0") && ch.GetComponent<CameraZone>() != null) Object.DestroyImmediate(ch.gameObject);
            foreach (var z in keepZones)
            {
                MenuLoopSetup.EnsureCameraZone(camRoot, z.name, z.position, z.size, z.fixedCamera, z.priority);
                camRoot.transform.Find(z.name).GetComponent<BoxCollider>().center = z.center;
            }
            Physics.SyncTransforms();
            lines.Add($"{room.id}: NOT FIXED: no pose pair of the {tried - 1} tried passes; the room is as it was ({missed0} points out of frame)");
            return lines;
        }

        /// <summary>
        /// The nearest pose of the camera (up to radius m on the level, yawSpan degrees of turn, -10 to 20 degrees of tilt, four lenses) that
        /// shows the exit (when one is given), frames every floor point it owns in keep, shows every exit in exits, keeps the frame rule with
        /// a margin, the lens clear, the room and no tall thing under it, and makes no new flip. Applied when found.
        /// </summary>
        /// <summary>The best try of the last Search or NewExitCamera that found nothing: how far it came, and its numbers (for Bruno).</summary>
        public static string LastBestTry = "";

        /// <summary>How many poses that pass every other rule a search tries against the 180 rule (round 379: 8 was few).</summary>
        public const int FlipTries = 40;

        private static readonly string[] NewStages = { "in the room, off a tall thing, a clear lens", "frames the exit floor", "the frame rule", "the 180 rule and the other exits" };
        private static readonly string[] Stages = { "shows the exit", "in the room", "off a tall thing", "keeps its exits", "a clear lens", "the frame rule", "keeps its floor", "no new flip" };

        private static bool Search(DemoRoom r, FixedCamera fc, (Vector3 mouth, Room.Exit e)? exit, Dictionary<FixedCamera, List<Vector3>> keep,
            List<(Room room, Room.Exit e)> exits, int solid, float radius, float yawSpan, ref int flips0, out float fillOut, List<Vector3> extra = null)
        {
            fillOut = 0f;
            LastBestTry = "";
            int bestStage = -1;
            float bestFill = 9f;
            string bestText = "";
            void Try(int stage, Vector3 p, Quaternion q, float f, string numbers)
            {
                if (stage < bestStage) return;
                float fl = DemoRoom.Fill(r.Spec.Id, p, q, f, 1 << LayerMask.NameToLayer("Default"));
                if (stage == bestStage && fl >= bestFill) return;
                bestStage = stage; bestFill = fl;
                bestText = $"best try {PoseText(p, q, f)}: passes \"{string.Join(", ", Stages.Take(stage))}\", fails \"{Stages[Mathf.Min(stage, Stages.Length - 1)]}\"{numbers}, fill {fl:P0}";
            }
            string id = r.Spec.Id;
            Room room = r.Root.GetComponent<Room>();
            Transform t = fc.transform;
            Vector3 o = t.position;
            Quaternion q0 = t.rotation;
            float fov0 = fc.fieldOfView;
            List<Vector3> mine = keep.TryGetValue(fc, out var l) ? l : new List<Vector3>();
            // The points it must frame: the ones of its zones it frames now, and for a patch the floor in front of the exit (extra).
            List<Vector3> must = mine.Where(p => CameraCoverage.Sees(o, q0, fov0, p, CameraCoverage.GameRoomNear, solid)).ToList();
            if (extra != null) must.AddRange(extra);
            float pitch0 = Mathf.DeltaAngle(0f, q0.eulerAngles.x), yaw0 = q0.eulerAngles.y;
            bool inside = room != null && RoomSight.InFootprint(room, o, -0.05f), tall = DemoRoom.OverATallThing(o, solid);
            float limit = DemoRoom.LimitOf(id, fc.name) - FrameMargin;
            var cands = new List<(Vector3 p, Quaternion q, float fov, float cost)>();
            // 0.25 m steps up to 1.5 m, 0.5 m steps out to the radius (2026-11-22, the wider search: up to 3 m and 45 degrees); the
            // lens at its height or 0.3 m lower.
            var steps = new List<float>();
            for (float v = 0f; v <= radius + 0.01f; v += v < 1.49f ? 0.25f : 0.5f) { steps.Add(v); if (v > 0f) steps.Add(-v); }
            foreach (float dx in steps)
                foreach (float dz in steps)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > radius + 0.01f) continue;
                    foreach (float dy in new[] { 0f, -0.3f })
                        for (float dyaw = -yawSpan; dyaw <= yawSpan + 0.01f; dyaw += 5f)
                            foreach (float dp in new[] { 0f, 5f, -5f, 10f, -10f, 15f, 20f })
                                foreach (float f in new[] { fov0, 62f, 72f, 84f }.Distinct())
                                    cands.Add((o + new Vector3(dx, dy, dz), Quaternion.Euler(Mathf.Clamp(pitch0 + dp, 5f, 80f), yaw0 + dyaw, 0f), f,
                                        d + Mathf.Abs(dy) + Mathf.Abs(dp) / 10f + Mathf.Abs(dyaw) / 10f + (f != fov0 ? 0.15f : 0f)));
                }
            int tries = 0;
            foreach (var c in cands.OrderBy(c => c.cost))
            {
                if (exit != null && !CameraCoverage.SeesExit(c.p, c.q, c.fov, exit.Value.mouth, exit.Value.e.outward, exit.Value.e.width, solid)) continue;
                if (inside && !RoomSight.InFootprint(room, c.p, -0.3f)) { if (bestStage <= 1) Try(1, c.p, c.q, c.fov, ""); continue; }
                if (!tall && DemoRoom.OverATallThing(c.p, solid)) { if (bestStage <= 2) Try(2, c.p, c.q, c.fov, ""); continue; }
                if (!exits.All(x => CameraCoverage.SeesExit(c.p, c.q, c.fov, x.room.transform.position + x.e.mouth, x.e.outward, x.e.width, solid)))
                {
                    if (bestStage <= 3) Try(3, c.p, c.q, c.fov, $" (keeps {exits.Count(x => CameraCoverage.SeesExit(c.p, c.q, c.fov, x.room.transform.position + x.e.mouth, x.e.outward, x.e.width, solid))} of {exits.Count})");
                    continue;
                }
                if (!DemoRoom.ClearLens(c.p, c.q, c.fov)) { if (bestStage <= 4) Try(4, c.p, c.q, c.fov, ""); continue; }
                if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, limit) >= limit) { if (bestStage <= 5) Try(5, c.p, c.q, c.fov, $" (limit {limit + FrameMargin:P0} less the margin)"); continue; }
                if (!must.All(p => CameraCoverage.Sees(c.p, c.q, c.fov, p, CameraCoverage.GameRoomNear, solid)))
                {
                    if (bestStage <= 6) Try(6, c.p, c.q, c.fov, $" (frames {must.Count(p => CameraCoverage.Sees(c.p, c.q, c.fov, p, CameraCoverage.GameRoomNear, solid))} of {must.Count} points)");
                    continue;
                }
                Set(r.Root, fc, c.p, c.q, c.fov);
                Physics.SyncTransforms();
                int flips = FlipsNow(solid);
                if (flips > flips0)
                {
                    Try(7, c.p, c.q, c.fov, $" ({flips - flips0} more flip steps)");
                    Set(r.Root, fc, o, q0, fov0);
                    Physics.SyncTransforms();
                    if (++tries >= FlipTries) break;
                    continue;
                }
                flips0 = flips;
                fillOut = DemoRoom.Fill(id, c.p, c.q, c.fov, solid);
                Moves.Add($"exit/frame move {fc.name} ({id}): {PoseText(o, q0, fov0)} to {DemoRoom.PoseText(fc)}");
                return true;
            }
            LastBestTry = bestStage < 0 ? "no pose shows the exit" : bestText;
            return false;
        }

        /// <summary>A new camera for the floor in front of an exit: on a 0.5 m grid of the room at the height of its cameras, turned to the exit.</summary>
        private static bool NewExitCamera(DemoRoom r, Room room, Room.Exit exit, List<Vector3> points, int solid, ref int flips0, out FixedCamera fc, out string zone, float split = 0f)
        {
            fc = null; zone = null;
            string id = r.Spec.Id;
            Vector3 o = room.transform.position, mouth = o + exit.mouth;
            Bounds box = ExitBox(room, exit);
            float depth = 0f;
            if (split > 0f)
            {
                // The part of the room by the exit: its full width, split across the way in to the exit.
                Vector3 rmin = o + new Vector3(room.rect.x, 0f, room.rect.y), rmax = o + new Vector3(room.rect.z, 0f, room.rect.w);
                depth = Mathf.Abs(exit.outward.x) > 0.5f ? rmax.x - rmin.x : rmax.z - rmin.z;
                Vector3 far = mouth - exit.outward * depth * split;
                Vector3 bmin = Vector3.Min(rmin, rmax), bmax = Vector3.Max(rmin, rmax);
                if (Mathf.Abs(exit.outward.x) > 0.5f) { bmin.x = Mathf.Min(mouth.x, far.x); bmax.x = Mathf.Max(mouth.x, far.x); }
                else { bmin.z = Mathf.Min(mouth.z, far.z); bmax.z = Mathf.Max(mouth.z, far.z); }
                box = new Bounds(new Vector3((bmin.x + bmax.x) * 0.5f, o.y + 1.5f, (bmin.z + bmax.z) * 0.5f), new Vector3(bmax.x - bmin.x, 3f, bmax.z - bmin.z));
            }
            List<Vector3> inBox = points.Where(q => Mathf.Abs(q.y - o.y) < 1.5f && box.Contains(new Vector3(q.x, box.center.y, q.z))).ToList();
            FixedCamera[] own = room.GetComponentsInChildren<FixedCamera>(true).Where(c => !c.followPlayerYaw).ToArray();
            float camY = own.Length > 0 ? own.Average(c => c.transform.position.y) : o.y + Mathf.Min(r.Spec.Height - 0.4f, 2.6f);
            FixedCamera holder = TopCameras(r.Root.transform.root.gameObject, mouth - exit.outward * 0.7f).FirstOrDefault();
            float holderYaw = holder != null ? holder.transform.eulerAngles.y : float.NaN;
            LastBestTry = "";
            int bestStage = -1;
            float bestFill = 9f;
            void Best(int stage, Vector3 p, Quaternion q, float f, string numbers)
            {
                float fl = DemoRoom.Fill(id, p, q, f, solid);
                if (stage < bestStage || stage == bestStage && fl >= bestFill) return;
                bestStage = stage; bestFill = fl;
                LastBestTry = $"best try {PoseText(p, q, f)}: fails \"{NewStages[stage]}\"{numbers}, fill {fl:P0}";
            }
            float limit = DemoRoom.LimitOf(id, "Cam_" + id + "_exit") - FrameMargin;
            var cands = new List<(Vector3 p, Quaternion q, float fov, float cost)>();
            for (float x = room.rect.x + 0.4f; x <= room.rect.z - 0.4f; x += 0.5f)
                for (float z = room.rect.y + 0.4f; z <= room.rect.w - 0.4f; z += 0.5f)
                {
                    foreach (float dy in new[] { 0f, -0.3f })
                    {
                        var p = new Vector3(o.x + x, camY + dy, o.z + z);
                        Vector3 to = mouth + Vector3.up * 1.1f - p;
                        if (Vector3.Dot(p - mouth, exit.outward) >= -0.5f) continue;
                        if (split > 0f && Vector3.Dot(mouth - p, exit.outward) < depth * split * 0.8f) continue; // on the far side of its part
                        foreach (float dyaw in new[] { 0f, 10f, -10f, 20f, -20f, 30f, -30f })
                            foreach (float dp in new[] { 0f, 5f, 10f, -5f, 15f })
                                foreach (float f in new[] { 62f, 72f, 84f })
                                {
                                    Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
                                    Quaternion q = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, look.eulerAngles.x) + dp, 5f, 80f), look.eulerAngles.y + dyaw, 0f);
                                    cands.Add((p, q, f, Mathf.Abs(Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(mouth.x, 0f, mouth.z)) - 4f) + Mathf.Abs(dyaw) / 20f + Mathf.Abs(dp) / 20f + Mathf.Abs(dy)
                                        + (float.IsNaN(holderYaw) ? 0f : Mathf.Abs(Mathf.DeltaAngle(q.eulerAngles.y, holderYaw)) / 30f)));
                                }
                    }
                }
            GameObject camRoot = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]");
            int k = 0;
            while (camRoot.transform.Find($"Cam_{id}_exit{k}") != null) k++;
            string name = $"Cam_{id}_exit{k}";
            if (split > 0f) inBox = points.Where(q => Mathf.Abs(q.y - o.y) < 1.5f && box.Contains(new Vector3(q.x, box.center.y, q.z))).ToList();
            int tries = 0;
            foreach (var c in cands.OrderBy(c => c.cost))
            {
                if (!CameraCoverage.SeesExit(c.p, c.q, c.fov, mouth, exit.outward, exit.width, solid)) continue;
                if (!RoomSight.InFootprint(room, c.p, -0.3f) || DemoRoom.OverATallThing(c.p, solid) || !DemoRoom.ClearLens(c.p, c.q, c.fov)) { if (bestStage <= 0) Best(0, c.p, c.q, c.fov, ""); continue; }
                if (!inBox.All(q => CameraCoverage.Sees(c.p, c.q, c.fov, q, CameraCoverage.GameRoomNear, solid)))
                {
                    if (bestStage <= 1) Best(1, c.p, c.q, c.fov, $" ({inBox.Count(q => CameraCoverage.Sees(c.p, c.q, c.fov, q, CameraCoverage.GameRoomNear, solid))} of {inBox.Count} points)");
                    continue;
                }
                if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, limit) >= limit) { if (bestStage <= 2) Best(2, c.p, c.q, c.fov, $" (limit {limit + FrameMargin:P0} less the margin)"); continue; }
                fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, c.p, c.p + c.q * Vector3.forward, c.fov);
                fc.transform.rotation = c.q;
                r.Cameras.Add(fc);
                ShotPointFor(fc, r.Root);
                Physics.SyncTransforms();
                if (PatchWith(r.Root.transform.root.gameObject, room, exit, box, fc, solid, ref flips0, out zone)) return true;
                Best(3, c.p, c.q, c.fov, "");
                r.Cameras.Remove(fc);
                string shotName = "ShotPoint_" + fc.cameraName;
                foreach (Transform sp in r.Root.GetComponentsInChildren<Transform>(true).Where(x => x.name == shotName).ToList()) Object.DestroyImmediate(sp.gameObject);
                Object.DestroyImmediate(fc.gameObject);
                fc = null;
                Physics.SyncTransforms();
                if (++tries >= FlipTries) break;
            }
            if (bestStage < 0) LastBestTry = "no pose in the room shows the exit";
            return false;
        }

        /// <summary>
        /// A new camera for one floor point no camera frames (round 379): on a 0.5 m grid of the room at the height of its cameras, turned to the
        /// point, turned near the camera that has the point now (one screen direction: no flip). Its zone: 1 m round the point, over the others.
        /// </summary>
        private static bool NewPointCamera(DemoRoom r, Room room, Vector3 point, FixedCamera holder, int solid, ref int flips0, out FixedCamera fc, out string zone)
        {
            fc = null; zone = null;
            string id = r.Spec.Id;
            Vector3 o = room.transform.position;
            FixedCamera[] own = room.GetComponentsInChildren<FixedCamera>(true).Where(c => !c.followPlayerYaw).ToArray();
            float camY = own.Length > 0 ? own.Average(c => c.transform.position.y) : o.y + Mathf.Min(r.Spec.Height - 0.4f, 2.6f);
            float holderYaw = holder != null ? holder.transform.eulerAngles.y : float.NaN;
            float limit = DemoRoom.LimitOf(id, "Cam_" + id + "_floor") - FrameMargin;
            var box = new Bounds(new Vector3(point.x, o.y + 1.5f, point.z), new Vector3(1f, 3f, 1f));
            List<Vector3> inBox = Points(solid).Where(q => Mathf.Abs(q.y - o.y) < 1.5f && box.Contains(new Vector3(q.x, box.center.y, q.z))).ToList();
            var cands = new List<(Vector3 p, Quaternion q, float fov, float cost)>();
            for (float x = room.rect.x + 0.4f; x <= room.rect.z - 0.4f; x += 0.5f)
                for (float z = room.rect.y + 0.4f; z <= room.rect.w - 0.4f; z += 0.5f)
                    foreach (float dy in new[] { 0f, -0.3f })
                    {
                        var p = new Vector3(o.x + x, camY + dy, o.z + z);
                        Vector3 to = point + Vector3.up * 1f - p;
                        if (new Vector2(to.x, to.z).magnitude < 1.5f) continue;
                        Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
                        foreach (float dyaw in new[] { 0f, 10f, -10f, 20f, -20f })
                            foreach (float dp in new[] { 0f, 5f, 10f, -5f })
                                foreach (float f in new[] { 62f, 72f, 84f })
                                {
                                    Quaternion q = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, look.eulerAngles.x) + dp, 5f, 80f), look.eulerAngles.y + dyaw, 0f);
                                    cands.Add((p, q, f, Mathf.Abs(new Vector2(to.x, to.z).magnitude - 4f) + Mathf.Abs(dyaw) / 20f + Mathf.Abs(dp) / 20f + Mathf.Abs(dy)
                                        + (float.IsNaN(holderYaw) ? 0f : Mathf.Abs(Mathf.DeltaAngle(q.eulerAngles.y, holderYaw)) / 30f)));
                                }
                    }
            GameObject camRoot = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]");
            int k = 0;
            while (camRoot.transform.Find($"Cam_{id}_floor{k}") != null) k++;
            string name = $"Cam_{id}_floor{k}";
            int tries = 0;
            GameObject world = r.Root.transform.root.gameObject;
            foreach (var c in cands.OrderBy(c => c.cost))
            {
                if (!RoomSight.InFootprint(room, c.p, -0.3f) || DemoRoom.OverATallThing(c.p, solid) || !DemoRoom.ClearLens(c.p, c.q, c.fov)) continue;
                if (!inBox.All(q => CameraCoverage.Sees(c.p, c.q, c.fov, q, CameraCoverage.GameRoomNear, solid))) continue;
                if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, limit) >= limit) continue;
                fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, c.p, c.p + c.q * Vector3.forward, c.fov);
                fc.transform.rotation = c.q;
                r.Cameras.Add(fc);
                ShotPointFor(fc, r.Root);
                Physics.SyncTransforms();
                if (PatchBox(world, room, "Zone_" + name.Replace("Cam_", ""), box, fc, solid, ref flips0, out zone)) return true;
                r.Cameras.Remove(fc);
                string shotName = "ShotPoint_" + fc.cameraName;
                foreach (Transform sp in r.Root.GetComponentsInChildren<Transform>(true).Where(x => x.name == shotName).ToList()) Object.DestroyImmediate(sp.gameObject);
                Object.DestroyImmediate(fc.gameObject);
                fc = null;
                Physics.SyncTransforms();
                if (++tries >= FlipTries) break;
            }
            LastBestTry = $"a new camera: {tries} poses frame it and keep the frame rule, each adds a flip or loses an exit";
            return false;
        }

        /// <summary>A zone for the camera over the box, over every zone it meets; it stays when every exit whose floor it takes still shows and no new flip comes.</summary>
        private static bool PatchBox(GameObject world, Room room, string name, Bounds box, FixedCamera fc, int solid, ref int flips0, out string line)
        {
            int priority = 3;
            foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
            {
                BoxCollider ob = other.GetComponent<BoxCollider>();
                if (ob != null && other.priority >= priority && ob.bounds.Intersects(box)) priority = other.priority + 1;
            }
            GameObject camRoot = MenuLoopSetup.EnsureChild(room.gameObject, "[Cameras]");
            Transform old = camRoot.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            MenuLoopSetup.EnsureCameraZone(camRoot, name, box.center, box.size, fc, priority);
            Physics.SyncTransforms();
            bool ok = true;
            foreach (Room r2 in world.GetComponentsInChildren<Room>(true))
                foreach (Room.Exit e2 in r2.exits)
                {
                    if (e2.noShot) continue;
                    Vector3 s2 = r2.transform.position + e2.mouth - e2.outward * 0.7f;
                    if (box.Contains(new Vector3(s2.x, box.center.y, s2.z)) && Mathf.Abs(s2.y - room.transform.position.y) < 1.5f && !ExitShows(world, r2, e2, solid)) ok = false;
                }
            int flips = ok ? FlipsNow(solid) : 0;
            if (!ok || flips > flips0)
            {
                Object.DestroyImmediate(camRoot.transform.Find(name).gameObject);
                Physics.SyncTransforms();
                line = null;
                return false;
            }
            flips0 = flips;
            line = $"{name} (priority {priority})";
            return true;
        }

        /// <summary>
        /// A tie of zones at the floor in front of an exit (2026-11-22): the zone of a tied camera that shows the exit goes one priority over
        /// the other tied zones, when that camera frames every floor point it gets by it, every exit still shows, and no new flip comes.
        /// </summary>
        private static bool TieBreak(GameObject world, Room room, Room.Exit exit, List<FixedCamera> tied, Dictionary<FixedCamera, List<Vector3>> owned, int solid, ref int flips0, out string line)
        {
            line = null;
            Vector3 mouth = room.transform.position + exit.mouth, stand = mouth - exit.outward * 0.7f;
            List<CameraZone> zones = LiveZones(world).Where(z => z.Contains(stand + Vector3.up)).ToList();
            int top = zones.Max(z => z.priority);
            List<Vector3> pts = Points(solid);
            foreach (FixedCamera fc in tied.Where(c => CameraCoverage.SeesExit(c.transform.position, c.transform.rotation, c.fieldOfView, mouth, exit.outward, exit.width, solid)))
            {
                CameraZone mine = zones.FirstOrDefault(z => z.fixedCamera == fc && z.priority == top);
                if (mine == null) continue;
                int old = mine.priority;
                mine.priority = top + 1;
                EditorUtility.SetDirty(mine);
                Physics.SyncTransforms();
                Transform t = fc.transform;
                bool ok = pts.Where(p => mine.Contains(p + Vector3.up) && TopCameras(world, p).Contains(fc)).All(p => CameraCoverage.Sees(t.position, t.rotation, fc.fieldOfView, p, CameraCoverage.GameRoomNear, solid))
                          && ExitShows(world, room, exit, solid)
                          && world.GetComponentsInChildren<Room>(true).All(r2 => r2.exits.All(e2 => e2.noShot || !mine.Contains(r2.transform.position + e2.mouth - e2.outward * 0.7f + Vector3.up) || ExitShows(world, r2, e2, solid)));
                int flips = ok ? FlipsNow(solid) : 0;
                if (ok && flips <= flips0)
                {
                    flips0 = flips;
                    line = $"the tie at the exit floor broken: {mine.name} ({fc.name}) priority {old} to {mine.priority}";
                    Moves.Add("tie " + line);
                    return true;
                }
                mine.priority = old;
                Physics.SyncTransforms();
            }
            return false;
        }

        /// <summary>
        /// A tie of zones at the floor in front of an exit (round 387, W8 to W7: the stand point lay on the shared face of two zones of one
        /// priority, and the object order picked the camera): the face of each tied zone whose camera does not show the exit moves off the
        /// stand point, at most 0.1 m. It stays when the exit shows, no floor point loses its frame and no new flip comes. Returns the lines.
        /// </summary>
        public static List<string> NudgeExitTies(GameObject world)
        {
            var lines = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            int flips0 = FlipsNow(solid), missed0 = Missed(solid).Count;
            foreach (Room room in world.GetComponentsInChildren<Room>(true).OrderBy(r => r.id, System.StringComparer.Ordinal))
                foreach (Room.Exit exit in room.exits)
                {
                    if (exit.noShot || ExitShows(world, room, exit, solid)) continue;
                    Vector3 mouth = room.transform.position + exit.mouth, stand = mouth - exit.outward * 0.7f, probe = stand + Vector3.up;
                    List<CameraZone> top = LiveZones(world).Where(q => q.Contains(probe)).ToList();
                    if (top.Count == 0) continue;
                    int best = top.Max(q => q.priority);
                    top = top.Where(q => q.priority == best).ToList();
                    bool Shows(FixedCamera c) => CameraCoverage.SeesExit(c.transform.position, c.transform.rotation, c.fieldOfView, mouth, exit.outward, exit.width, solid);
                    if (top.Count < 2 || !top.Any(q => Shows(q.fixedCamera))) continue;
                    var moved = new List<(BoxCollider box, Vector3 centre, Vector3 size, Vector3 pos)>();
                    bool ok = true;
                    foreach (CameraZone z in top.Where(q => !Shows(q.fixedCamera)))
                    {
                        BoxCollider box = z.GetComponent<BoxCollider>();
                        if (z.transform.rotation != Quaternion.identity || box == null) { ok = false; break; }
                        Bounds b = box.bounds;
                        // The face nearest the stand point, and how far it must move to leave the point out.
                        float[] gaps = { probe.x - b.min.x, b.max.x - probe.x, probe.z - b.min.z, b.max.z - probe.z };
                        int face = System.Array.IndexOf(gaps, gaps.Min());
                        float shift = gaps[face] + 0.02f;
                        if (shift > 0.1f) { ok = false; break; }
                        moved.Add((box, box.center, box.size, z.transform.position));
                        Vector3 min = b.min, max = b.max;
                        if (face == 0) min.x += shift; else if (face == 1) max.x -= shift; else if (face == 2) min.z += shift; else max.z -= shift;
                        z.transform.position = (min + max) * 0.5f;
                        box.center = Vector3.zero;
                        Vector3 ls = z.transform.lossyScale;
                        box.size = new Vector3((max.x - min.x) / ls.x, (max.y - min.y) / ls.y, (max.z - min.z) / ls.z);
                        EditorUtility.SetDirty(box);
                        EditorUtility.SetDirty(z.transform);
                    }
                    Physics.SyncTransforms();
                    if (ok) ok = ExitShows(world, room, exit, solid) && Missed(solid).Count <= missed0 && FlipsNow(solid) <= flips0;
                    if (!ok)
                    {
                        foreach (var m in moved) { m.box.transform.position = m.pos; m.box.center = m.centre; m.box.size = m.size; }
                        Physics.SyncTransforms();
                        lines.Add($"{room.id} to {exit.to}: the tie stays (a face move of 0.1 m or less loses a frame, a floor point or adds a flip)");
                        continue;
                    }
                    lines.Add($"{room.id} to {exit.to}: the tie broken, {string.Join(", ", moved.Select(m => m.box.name))} off the stand point");
                }
            return lines;
        }

        /// <summary>NudgeExitTies on the saved scenes (round 387: for scenes built before it). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Cameras.BreakExitTies</summary>
        public static void BreakExitTies()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                GameObject world = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[World]");
                if (world == null) continue;
                foreach (string line in NudgeExitTies(world)) Debug.Log($"[Act1Exits] {System.IO.Path.GetFileName(path)}: {line}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static int AddedIn(DemoRoom r) => r.Root.GetComponentsInChildren<FixedCamera>(true).Count(c => c.name.Contains("_add"));

        private static readonly List<string> patched = new List<string>();

        /// <summary>The zones of a camera in the scene.</summary>
        private static List<CameraZone> ZonesOf(FixedCamera fc) =>
            Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).Where(z => z.fixedCamera == fc && z.GetComponent<BoxCollider>() != null).ToList();

        private static float FlatGap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x)), dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>A zone box for a camera, above every zone it overlaps (two zones of the same priority: the scene's order picks, not the same in play).</summary>
        private static void ZoneFor(DemoRoom r, string name, Bounds box, FixedCamera fc)
        {
            var zoneBox = new Bounds(new Vector3(box.center.x, r.Root.transform.position.y + 1.5f, box.center.z), new Vector3(box.size.x, 3f, box.size.z));
            int priority = 3;
            foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
            {
                BoxCollider ob = other.GetComponent<BoxCollider>();
                if (ob != null && other.priority >= priority && ob.bounds.Intersects(zoneBox)) priority = other.priority + 1;
            }
            MenuLoopSetup.EnsureCameraZone(MenuLoopSetup.EnsureChild(r.Root, "[Cameras]"), name, zoneBox.center, zoneBox.size, fc, priority);
        }

        /// <summary>
        /// A zone patch (round 300, step 5): of the cameras of the room (not the brain's eye), one whose zone touches the box (0.6 m or less)
        /// and that frames every floor point of the box and of the gap to its zone takes the box: the nearest zone first, then the turn
        /// nearest the owner's. The patch reaches its zone, so the edge between the two zones moves and no island of a view comes up.
        /// </summary>
        private static bool Patch(DemoRoom r, Bounds box, List<Vector3> inBox, FixedCamera owner, int solid, out string line, float maxGap = 0.6f, bool reach = true, bool guard = true)
        {
            line = null;
            int flips0 = -1;
            Vector3 want = owner != null ? Vector3.ProjectOnPlane(owner.transform.forward, Vector3.up).normalized : Vector3.zero;
            var cands = new List<(FixedCamera fc, Bounds patch, float gap, float turn)>();
            foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true))
            {
                if (fc == owner || fc.followPlayerYaw) continue;
                Transform t = fc.transform;
                foreach (CameraZone z in ZonesOf(fc))
                {
                    Bounds zb = z.GetComponent<BoxCollider>().bounds;
                    float gap = FlatGap(zb, box);
                    if (gap > maxGap) continue;
                    Bounds patch = box;
                    if (gap > 0f && reach) patch.Encapsulate(new Vector3(Mathf.Clamp(box.center.x, zb.min.x, zb.max.x), box.center.y, Mathf.Clamp(box.center.z, zb.min.z, zb.max.z)));
                    float turn = want == Vector3.zero ? 0f : Vector3.Angle(Vector3.ProjectOnPlane(t.forward, Vector3.up), want);
                    cands.Add((fc, patch, gap, turn));
                }
            }
            List<Vector3> all = Points(solid);
            foreach (var c in cands.OrderBy(c => c.gap).ThenBy(c => c.turn))
            {
                Transform t = c.fc.transform;
                Bounds patch = c.patch;
                List<Vector3> inPatch = all.Where(q => patch.Contains(new Vector3(q.x, patch.center.y, q.z))).ToList();
                if (inPatch.Count == 0 || !inPatch.All(q => CameraCoverage.Sees(t.position, t.rotation, c.fc.fieldOfView, q, CameraCoverage.GameRoomNear, solid))) continue;
                Transform root = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]").transform;
                int k = 0;
                string baseName = "Zone_" + c.fc.name.Replace("Cam_", "") + "_patch";
                while (root.Find(baseName + k) != null) k++;
                if (guard && flips0 < 0) flips0 = FlipsNow(solid);
                ZoneFor(r, baseName + k, patch, c.fc);
                if (guard && FlipsNow(solid) > flips0)
                {
                    Object.DestroyImmediate(root.Find(baseName + k).gameObject); // the patch makes a new flip: it goes
                    Physics.SyncTransforms();
                    continue;
                }
                line = $"{baseName + k}: {inPatch.Count} points at {patch.center.x:0.0} {patch.center.z:0.0}, {patch.size.x:0.0} x {patch.size.z:0.0} m, to {c.fc.name} (was {(owner != null ? owner.name : "no camera")})";
                Moves.Add("zone patch " + line);
                return true;
            }
            return false;
        }

        /// <summary>The audit of a point no clean pose frames: the least fill of a pose in its room that frames it (the 180 rule and the lens kept out).</summary>
        private static string LeastFill(DemoRoom r, Vector3 point, int solid)
        {
            RoomSpec s = r.Spec;
            Vector3 o = r.Root.transform.position;
            float y = Mathf.Min(s.Height - 0.25f, 3.4f), best = 2f;
            string pose = "none";
            int seen = 0;
            for (float x = s.X0 + 0.5f; x < s.X1 - 0.4f; x += 0.5f)
                for (float z = s.Z0 + 0.5f; z < s.Z1 - 0.4f; z += 0.5f)
                    foreach (float h in new[] { y, y - 0.6f, Mathf.Max(1.9f, y - 1.2f) })
                    {
                        Vector3 cam = new Vector3(x, h, z) + o;
                        Quaternion q = Quaternion.LookRotation(point - cam);
                        foreach (float f in new[] { 62f, 84f })
                        {
                            if (!CameraCoverage.Sees(cam, q, f, point, CameraCoverage.GameRoomNear, solid)) continue;
                            seen++;
                            float fill = DemoRoom.Fill(s.Id, cam, q, f, solid, best);
                            if (fill < best) { best = fill; pose = $"{cam.x:0.0} {cam.y:0.0} {cam.z:0.0} fov {f}, lens clear {DemoRoom.ClearLens(cam, q, f)}"; }
                        }
                    }
            return $"{seen} poses frame it; the least fill {best:P0} at {pose}";
        }

        /// <summary>
        /// The last resort for a small box no camera of its room frames (round 300, step 5): a camera of another room whose zone is 1.5 m off
        /// or less (across a doorway) and that frames every point of the box and of the gap takes it. The patch is a zone of that camera's room.
        /// </summary>
        private static bool PatchAcross(DemoRoom r, Bounds box, List<Vector3> inBox, int solid, out string line, bool guard = true, bool reach = true)
        {
            line = null;
            int flips0 = -1;
            List<Vector3> all = Points(solid);
            var cands = new List<(FixedCamera fc, Room room, Bounds patch, float gap)>();
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
            {
                Room room = fc.GetComponentInParent<Room>(true);
                if (fc.followPlayerYaw || room == null || room.gameObject == r.Root) continue;
                foreach (CameraZone z in ZonesOf(fc))
                {
                    Bounds zb = z.GetComponent<BoxCollider>().bounds;
                    if (Mathf.Abs(zb.min.y - box.center.y) > 1.5f) continue; // the same floor
                    float gap = FlatGap(zb, box);
                    if (gap > (reach ? 1.5f : 2.5f)) continue; // an island (no reach): a zone of that room up to 2.5 m off
                    Bounds patch = box;
                    if (gap > 0f && reach) patch.Encapsulate(new Vector3(Mathf.Clamp(box.center.x, zb.min.x, zb.max.x), box.center.y, Mathf.Clamp(box.center.z, zb.min.z, zb.max.z)));
                    cands.Add((fc, room, patch, gap));
                }
            }
            foreach (var c in cands.OrderBy(c => c.gap))
            {
                Transform t = c.fc.transform;
                Bounds patch = c.patch;
                List<Vector3> inPatch = all.Where(q => patch.Contains(new Vector3(q.x, patch.center.y, q.z))).ToList();
                if (inPatch.Count == 0 || !inPatch.All(q => CameraCoverage.Sees(t.position, t.rotation, c.fc.fieldOfView, q, CameraCoverage.GameRoomNear, solid))) continue;
                Transform root = MenuLoopSetup.EnsureChild(c.room.gameObject, "[Cameras]").transform;
                int k = 0;
                string baseName = "Zone_" + c.fc.name.Replace("Cam_", "") + "_across";
                while (root.Find(baseName + k) != null) k++;
                var zoneBox = new Bounds(new Vector3(patch.center.x, c.room.transform.position.y + 1.5f, patch.center.z), new Vector3(patch.size.x, 3f, patch.size.z));
                int priority = 3;
                foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
                {
                    BoxCollider ob = other.GetComponent<BoxCollider>();
                    if (ob != null && other.priority >= priority && ob.bounds.Intersects(zoneBox)) priority = other.priority + 1;
                }
                if (guard && flips0 < 0) flips0 = FlipsNow(solid);
                MenuLoopSetup.EnsureCameraZone(root.gameObject, baseName + k, zoneBox.center, zoneBox.size, c.fc, priority);
                if (guard && FlipsNow(solid) > flips0)
                {
                    Object.DestroyImmediate(root.Find(baseName + k).gameObject); // the patch makes a new flip: it goes
                    Physics.SyncTransforms();
                    continue;
                }
                line = $"{baseName + k}: {inPatch.Count} points of {r.Spec.Id} at {patch.center.x:0.0} {patch.center.z:0.0}, {patch.size.x:0.0} x {patch.size.z:0.0} m, to {c.fc.name} of {c.room.id}";
                Moves.Add("zone patch across " + line);
                return true;
            }
            return false;
        }

        /// <summary>
        /// At the cap: an added camera of the room takes the box too. Its new pose (BestPose) frames every floor point of its zone and of the
        /// box; its zone grows to hold both. The nearest added camera first.
        /// </summary>
        private static bool Merge(DemoRoom r, Bounds box, int solid, out string line)
        {
            line = null;
            List<Vector3> all = Points(solid);
            foreach (FixedCamera fc in r.Root.GetComponentsInChildren<FixedCamera>(true).Where(c => c.name.Contains("_add")).OrderBy(c => Vector3.Distance(c.transform.position, box.center)))
            {
                List<CameraZone> zones = ZonesOf(fc);
                if (zones.Count == 0) continue;
                CameraZone z = zones[0];
                BoxCollider bc = z.GetComponent<BoxCollider>();
                Bounds union = bc.bounds;
                union.Encapsulate(new Vector3(box.min.x, union.center.y, box.min.z));
                union.Encapsulate(new Vector3(box.max.x, union.center.y, box.max.z));
                if (Mathf.Max(union.size.x, union.size.z) > 12f) continue; // one view for a whole hall: no
                List<Vector3> inUnion = all.Where(q => union.Contains(new Vector3(q.x, union.center.y, q.z))).ToList();
                if (!BestPose(r, inUnion, union.center, fc, solid, out Vector3 pos, out Quaternion rot, out float fov)) continue;
                string before = DemoRoom.PoseText(fc);
                // Round 300, step 5 (the fifth agent): a merge that makes a new flip goes back (in the last pass Cam_G18_add3 turned from yaw
                // 336 to 66 for a merge, and its cuts with Cam_G18_entry and Cam_G18_north_aisle flipped; no pass after it could fix them).
                int flips0 = FlipsNow(solid);
                Vector3 oldPos = fc.transform.position, oldZone = z.transform.position, oldSize = bc.size, oldCentre = bc.center;
                Quaternion oldRot = fc.transform.rotation;
                float oldFov = fc.fieldOfView;
                int oldPriority = z.priority;
                Set(r.Root, fc, pos, rot, fov);
                z.transform.position = new Vector3(union.center.x, z.transform.position.y, union.center.z);
                bc.size = new Vector3(union.size.x / Mathf.Max(0.01f, z.transform.lossyScale.x), bc.size.y, union.size.z / Mathf.Max(0.01f, z.transform.lossyScale.z));
                bc.center = new Vector3(0f, bc.center.y, 0f);
                Physics.SyncTransforms();
                foreach (CameraZone other in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
                {
                    BoxCollider ob = other.GetComponent<BoxCollider>();
                    if (other != z && ob != null && other.priority >= z.priority && ob.bounds.Intersects(bc.bounds)) z.priority = other.priority + 1;
                }
                if (FlipsNow(solid) > flips0)
                {
                    Set(r.Root, fc, oldPos, oldRot, oldFov);
                    z.transform.position = oldZone;
                    bc.size = oldSize;
                    bc.center = oldCentre;
                    z.priority = oldPriority;
                    Physics.SyncTransforms();
                    continue;
                }
                EditorUtility.SetDirty(z);
                EditorUtility.SetDirty(z.transform);
                EditorUtility.SetDirty(bc);
                line = $"{fc.name} takes {inUnion.Count} points ({union.size.x:0.0} x {union.size.z:0.0} m, the cap of {MaxAdded}): {before} to {DemoRoom.PoseText(fc)}";
                Moves.Add("merge " + line);
                return true;
            }
            return false;
        }

        /// <summary>Splits a box of points in two at its middle, across its long side.</summary>
        private static void Split(Queue<List<(Vector3 p, FixedCamera owner)>> queue, List<(Vector3 p, FixedCamera owner)> pts, Bounds box)
        {
            bool alongX = box.size.x >= box.size.z;
            float cut = alongX ? box.center.x : box.center.z;
            queue.Enqueue(pts.Where(q => (alongX ? q.p.x : q.p.z) < cut).ToList());
            queue.Enqueue(pts.Where(q => (alongX ? q.p.x : q.p.z) >= cut).ToList());
        }

        /// <summary>The leaves of the doors, which the 180 rule keeps out (in play they stand open): the enabled solid colliders of them.</summary>
        private static List<Collider> DoorLeaves(GameObject world) =>
            world.GetComponentsInChildren<GlorifiedBody.Interaction.FireDoor>(true)
                .Where(d => !d.startsJammed && d.leaf != null).SelectMany(d => d.leaf.GetComponentsInChildren<Collider>())
                .Concat(world.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Leaf").SelectMany(t => t.GetComponentsInChildren<Collider>()))
                .Where(c => c.enabled && !c.isTrigger).Distinct().ToList();

        /// <summary>The zones that live at the start of play (as the test sees them): no gate, or every gate shows them before its flag is up.</summary>
        private static List<CameraZone> LiveZones(GameObject world) =>
            world.GetComponentsInChildren<CameraZone>(true)
                .Where(z => z.fixedCamera != null && z.GetComponentsInParent<FlagGate>(true).All(g => !g.showWhenRaised) && z.GetComponentInParent<Room>(true) != null).ToList();

        /// <summary>
        /// The cut steps that flip her screen direction on the whole level now, as FixFlips counts them (the door leaves out, the live zones).
        /// A coverage change that makes this count go up makes a new flip.
        /// </summary>
        private static int FlipsNow(int solid)
        {
            int n = 0;
            foreach (GameObject world in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(x => x.transform.root.gameObject).Distinct())
            {
                List<Collider> leaves = DoorLeaves(world);
                foreach (Collider c in leaves) c.enabled = false;
                try
                {
                    Physics.SyncTransforms();
                    n += ScreenDirection.Cuts(world.GetComponentsInChildren<Room>(true), LiveZones(world), solid)
                        .Count(c => !c.from.fixedCamera.followPlayerYaw && !c.to.fixedCamera.followPlayerYaw && ScreenDirection.Flips(c));
                }
                finally { foreach (Collider c in leaves) c.enabled = true; Physics.SyncTransforms(); }
            }
            return n;
        }

        /// <summary>
        /// A small move of the camera that had the points (round 300, step 5, the fifth agent): it keeps its turn within 10 degrees, moves up to
        /// 0.75 m on the level and tilts up to 15 degrees, so that it frames the points too. It keeps every point it framed, the frame rule (a
        /// margin under the limit), the lens clearance and its room, and it makes no new flip. In W14 the frame passes moved the grid cameras
        /// 0.25 m off the south wall, and the floor at the foot of that wall fell under the frame; no new pose of the one-way grid framed it.
        /// </summary>
        private static bool Nudge(DemoRoom r, List<(Vector3 p, FixedCamera owner)> pts, int solid, out string line)
        {
            line = null;
            string id = r.Spec.Id;
            Room room = r.Root.GetComponent<Room>();
            Dictionary<FixedCamera, List<Vector3>> owned = null;
            int flips0 = -1;
            foreach (FixedCamera fc in pts.Select(q => q.owner).Where(o => o != null && !o.followPlayerYaw).Distinct().ToList())
            {
                if (!fc.transform.IsChildOf(r.Root.transform)) continue;
                owned ??= Owned(solid);
                Transform t = fc.transform;
                Vector3 o = t.position;
                Quaternion q0 = t.rotation;
                float fov0 = fc.fieldOfView;
                List<Vector3> want = pts.Where(q => q.owner == fc).Select(q => q.p).ToList();
                List<Vector3> keep = (owned.TryGetValue(fc, out var l) ? l : new List<Vector3>()).Where(p => CameraCoverage.Sees(o, q0, fov0, p, CameraCoverage.GameRoomNear, solid)).ToList();
                float pitch0 = Mathf.DeltaAngle(0f, q0.eulerAngles.x), yaw0 = q0.eulerAngles.y;
                bool inside = room != null && RoomSight.InFootprint(room, o, -0.05f), tall = DemoRoom.OverATallThing(o, solid);
                float limit = DemoRoom.LimitOf(id, fc.name) - FrameMargin;
                var cands = new List<(Vector3 p, Quaternion q, float fov, float cost)>();
                for (float dx = -0.75f; dx <= 0.76f; dx += 0.25f)
                    for (float dz = -0.75f; dz <= 0.76f; dz += 0.25f)
                        foreach (float dp in new[] { 0f, 2.5f, -2.5f, 5f, -5f, 7.5f, -7.5f, 10f, -10f, 15f, -15f })
                            foreach (float dyaw in new[] { 0f, 5f, -5f, 10f, -10f })
                                foreach (float f in new[] { fov0, 62f, 72f, 84f }.Distinct())
                                {
                                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                                    if (d > 0.76f) continue;
                                    cands.Add((o + new Vector3(dx, 0f, dz), Quaternion.Euler(Mathf.Clamp(pitch0 + dp, 5f, 80f), yaw0 + dyaw, 0f), f,
                                        d + Mathf.Abs(dp) / 10f + Mathf.Abs(dyaw) / 10f + (f != fov0 ? 0.15f : 0f)));
                                }
                int tries = 0;
                foreach (var c in cands.OrderBy(c => c.cost))
                {
                    if (!want.All(p => CameraCoverage.Sees(c.p, c.q, c.fov, p, CameraCoverage.GameRoomNear, solid))) continue;
                    if (inside && !RoomSight.InFootprint(room, c.p, -0.3f)) continue;
                    if (!tall && DemoRoom.OverATallThing(c.p, solid)) continue;
                    if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, limit) >= limit) continue;
                    if (!DemoRoom.ClearLens(c.p, c.q, c.fov)) continue;
                    if (!keep.All(p => CameraCoverage.Sees(c.p, c.q, c.fov, p, CameraCoverage.GameRoomNear, solid))) continue;
                    if (flips0 < 0) flips0 = FlipsNow(solid);
                    string before = DemoRoom.PoseText(fc);
                    Set(r.Root, fc, c.p, c.q, c.fov);
                    Physics.SyncTransforms();
                    if (FlipsNow(solid) > flips0)
                    {
                        Set(r.Root, fc, o, q0, fov0);
                        Physics.SyncTransforms();
                        if (++tries >= 4) break;
                        continue;
                    }
                    line = $"{fc.name} ({id}) frames {want.Count} more points, keeps its {keep.Count}: {before} to {DemoRoom.PoseText(fc)}";
                    Moves.Add("nudge " + line);
                    return true;
                }
            }
            return false;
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
                    if (DemoRoom.CleanFrame(id, o, q0, fc.fieldOfView, solid, fc.name) && DemoRoom.ClearLens(o, q0, fc.fieldOfView)) continue;
                    float fill0 = DemoRoom.Fill(id, o, q0, fc.fieldOfView, solid);
                    List<Vector3> mine = owner.TryGetValue(fc, out var l) ? l : new List<Vector3>();
                    int seen0 = mine.Count(p => CameraCoverage.Sees(o, q0, fc.fieldOfView, p, CameraCoverage.GameRoomNear, solid));
                    Vector3 e = q0.eulerAngles;
                    float pitch0 = Mathf.DeltaAngle(0f, e.x);
                    bool inside = room != null && RoomSight.InFootprint(room, o, -0.05f), tall = DemoRoom.OverATallThing(o, solid);
                    // The least change that keeps every point wins at once; else the least of the change plus 4 for all the points lost
                    // (at least 75 % kept). The steps come in the order of their change, so the search stops when the change alone is more.
                    (Vector3 p, Quaternion q, float fov, int seen)? pick = null, fallback = null;
                    float margin = DemoRoom.LimitOf(id, fc.name) - FrameMargin; // round 300, step 5: a small room or a foreground shot has a higher limit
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
        public static List<string> FixFlips(GameObject world, IEnumerable<(GameObject Root, string Id)> owners, string pass, bool keepAll = false)
        {
            var moved = new List<string>();
            // Every door leaf out (the leaves of the open fire doors, as the 180 pass does, and every other leaf: in play the door of G16
            // to G2 opens, and a cut there flipped that the editor did not see). The rule holds with the doors open.
            List<Collider> leaves = DoorLeaves(world);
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
                    List<CameraZone> zones = LiveZones(world);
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
                            float limit = DemoRoom.LimitOf(id, fc.name) - FrameMargin;
                            if (DemoRoom.Fill(id, c.p, c.q, c.fov, solid, limit) >= limit) continue;
                            if (!DemoRoom.ClearLens(c.p, c.q, c.fov)) continue;
                            int seen = mine.Count(x => CameraCoverage.Sees(c.p, c.q, c.fov, x, CameraCoverage.GameRoomNear, solid));
                            if (seen >= (keepAll ? seen0 : Mathf.CeilToInt(seen0 * 0.9f))) { pick = (c.p, c.q, c.fov, c.flips, seen); break; }
                            // keepAll (the last pass, round 300, step 5: no coverage pass comes after it): a move keeps every point.
                            if (!keepAll && seen >= Mathf.CeilToInt(seen0 * 0.75f) && (fallback == null || c.flips < fallback.Value.flips || (c.flips == fallback.Value.flips && seen > fallback.Value.seen))) fallback = (c.p, c.q, c.fov, c.flips, seen);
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
                    if (fill < DemoRoom.LimitOf(r.Id, fc.name) && clear) continue;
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
                        p = RaisedFloor.Lift(p, solid); // a raised floor over the room's floor (round 303: the growth of B1), as CameraCoverage.Check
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
                // A camera that turns to her (the brain's eye) turns to the point, as CameraCoverage.Check sees it (2026-11-21: without the
                // turn this pass laid an add0 patch over the eye's zone at Entry_B1, and the eye was not her first view of the sector).
                Quaternion look = best.fixedCamera.followPlayerYaw ? CameraCoverage.TurnedTo(best.fixedCamera, p) : t.rotation;
                if (!CameraCoverage.Sees(t.position, look, best.fixedCamera.fieldOfView, p, CameraCoverage.GameRoomNear, solid)) missed.Add((p, best.fixedCamera));
            }
            return missed;
        }

        /// <summary>A pose along the room's walls (every 1.5 m, 0.7 m in) that frames every point; of those, the turn nearest the owner's.</summary>
        private static bool BestPose(DemoRoom r, List<Vector3> pts, Vector3 centre, FixedCamera owner, int solid, out Vector3 pos, out Quaternion rot, out float fov) =>
            BestPose(r, pts, centre, owner, solid, false, out pos, out rot, out fov)
            // Round 300: the frame rule leaves fewer poses along the walls (the server racks of G9b): then under the ceiling inside the room too.
            || BestPose(r, pts, centre, owner, solid, true, out pos, out rot, out fov)
            // Round 300, step 5: the far part of the rule leaves a corner no aim at the box's middle frames cleanly: inside the room at three
            // heights, the aim turned up to 40 degrees and tilted 10.
            || BestPose(r, pts, centre, owner, solid, true, out pos, out rot, out fov, deep: true);

        private static bool BestPose(DemoRoom r, List<Vector3> pts, Vector3 centre, FixedCamera owner, int solid, bool inside, out Vector3 pos, out Quaternion rot, out float fov, bool deep = false)
        {
            RoomSpec s = r.Spec;
            pos = Vector3.zero; rot = Quaternion.identity; fov = 62f;
            if (pts.Count == 0) return false;
            float y = Mathf.Min(s.Height - 0.25f, 3.4f), inset = 0.7f;
            var places = new List<Vector3>();
            for (float x = s.X0 + inset; x <= s.X1 - inset + 0.01f; x += 1.5f) { places.Add(new Vector3(x, y, s.Z0 + inset)); places.Add(new Vector3(x, y, s.Z1 - inset)); }
            for (float z = s.Z0 + inset; z <= s.Z1 - inset + 0.01f; z += 1.5f) { places.Add(new Vector3(s.X0 + inset, y, z)); places.Add(new Vector3(s.X1 - inset, y, z)); }
            if (inside) places.Clear();
            Vector3 o = r.Root.transform.position; // plan metres to the world (round 300, step 5: the last coverage pass runs on floor 1 in its place)
            if (inside) // round 300: every 0.5 m inside the room, under the ceiling and 0.6 m lower
            {
                for (float x = s.X0 + 0.5f; x < s.X1 - 0.4f; x += 0.5f)
                    for (float z = s.Z0 + 0.5f; z < s.Z1 - 0.4f; z += 0.5f)
                        foreach (float h in deep ? new[] { y, y - 0.6f, Mathf.Max(1.9f, y - 1.2f) } : new[] { y, y - 0.6f }) places.Add(new Vector3(x, h, z));
            }
            else if (Act1Layout.Grow.ContainsKey(s.Id)) // a grown room: also under the ceiling inside it (between the pods of W16), every 1 m
                for (float x = s.X0 + 1f; x < s.X1 - 0.5f; x += 1f)
                    for (float z = s.Z0 + 1f; z < s.Z1 - 0.5f; z += 1f) places.Add(new Vector3(x, Mathf.Min(y, 2.75f), z));
            Vector3 want = owner != null ? Vector3.ProjectOnPlane(owner.transform.forward, Vector3.up).normalized : Vector3.zero;
            float bestTurn = float.MaxValue;
            bool found = false, bestClean = false;
            for (int i = 0; i < places.Count; i++) places[i] += o;
            foreach (Vector3 cam in places)
            {
                if (Physics.OverlapSphere(cam, CameraCoverage.LensClearance, RoomSight.SolidMask(), QueryTriggerInteraction.Ignore).Any(c => !DemoRoom.DoorLeaf(c)) || DemoRoom.OverATallThing(cam, solid)) continue; // round 300: 0.35 m clear
                Quaternion look = Quaternion.LookRotation(new Vector3(centre.x, o.y + 0.7f, centre.z) - cam);
                var turns = new List<Quaternion> { look };
                if (deep)
                    foreach (float dyaw in new[] { 0f, 20f, -20f, 40f, -40f })
                        foreach (float dp in new[] { 0f, 10f, -10f })
                            if (dyaw != 0f || dp != 0f) turns.Add(Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, look.eulerAngles.x) + dp, 5f, 80f), look.eulerAngles.y + dyaw, 0f));
                foreach (Quaternion q in turns)
                {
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
            }
            return found;
        }
    }
}
#endif
