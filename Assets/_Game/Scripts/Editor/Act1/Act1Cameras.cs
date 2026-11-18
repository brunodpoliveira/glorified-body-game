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
                    DemoRoom r = rooms.Values.FirstOrDefault(x => x.Spec.Id != "HT" && m.p.x >= x.Spec.X0 && m.p.x <= x.Spec.X1 && m.p.z >= x.Spec.Z0 && m.p.z <= x.Spec.Z1);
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
                        counts[r.Spec.Id] = n + 1;
                        string name = $"Cam_{r.Spec.Id}_add{n}";
                        GameObject camRoot = MenuLoopSetup.EnsureChild(r.Root, "[Cameras]");
                        FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, name, pos, pos + rot * Vector3.forward, fov);
                        fc.transform.rotation = rot;
                        r.Cameras.Add(fc);
                        MenuLoopSetup.EnsureCameraZone(camRoot, "Zone_" + name.Replace("Cam_", ""), new Vector3(box.center.x, 1.5f, box.center.z), new Vector3(box.size.x, 3f, box.size.z), fc, 3);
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
                        Vector3 p = new Vector3(c.x + dx, fb != null ? c.y : 0f, c.z + dz);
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
        private static bool BestPose(DemoRoom r, List<Vector3> pts, Vector3 centre, FixedCamera owner, int solid, out Vector3 pos, out Quaternion rot, out float fov)
        {
            RoomSpec s = r.Spec;
            pos = Vector3.zero; rot = Quaternion.identity; fov = 62f;
            if (pts.Count == 0) return false;
            float y = Mathf.Min(s.Height - 0.25f, 3.4f), inset = 0.7f;
            var places = new List<Vector3>();
            for (float x = s.X0 + inset; x <= s.X1 - inset + 0.01f; x += 1.5f) { places.Add(new Vector3(x, y, s.Z0 + inset)); places.Add(new Vector3(x, y, s.Z1 - inset)); }
            for (float z = s.Z0 + inset; z <= s.Z1 - inset + 0.01f; z += 1.5f) { places.Add(new Vector3(s.X0 + inset, y, z)); places.Add(new Vector3(s.X1 - inset, y, z)); }
            Vector3 want = owner != null ? Vector3.ProjectOnPlane(owner.transform.forward, Vector3.up).normalized : Vector3.zero;
            float bestTurn = float.MaxValue;
            bool found = false;
            foreach (Vector3 cam in places)
            {
                if (Physics.CheckSphere(cam, 0.2f, solid, QueryTriggerInteraction.Ignore) || DemoRoom.OverATallThing(cam, solid)) continue;
                Quaternion q = Quaternion.LookRotation(new Vector3(centre.x, 0.7f, centre.z) - cam);
                foreach (float f in new[] { 62f, 72f, 84f })
                {
                    if (!pts.All(p => CameraCoverage.Sees(cam, q, f, p, CameraCoverage.GameRoomNear, solid))) continue;
                    Vector3 flat = Vector3.ProjectOnPlane(q * Vector3.forward, Vector3.up).normalized;
                    float turn = want == Vector3.zero ? 0f : Vector3.Angle(flat, want);
                    if (turn < bestTurn - 0.01f) { bestTurn = turn; pos = cam; rot = q; fov = f; found = true; }
                    break; // the narrowest lens that frames it all
                }
            }
            return found;
        }
    }
}
#endif
