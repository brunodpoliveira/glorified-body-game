#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// T84 (2026-12-13, Bruno: "Yes, start them"): the old test failures of the level, fixed on the saved scenes with no rebuild.
    /// 1. The memo sleeve of L49 is unlit (round 618, item 1: documents are unlit; Act1Round673.SleeveMaterial).
    /// 2. The exits of G13b (the slides to G1, round 610) and G4 (the doorway SC3 to G16) show in the camera of the floor in front of
    ///    them (Act1Round610.ExitCameras: the exit pass of the build on those rooms).
    /// 3. The cull lists of the G4 cameras: the sight scan (RoomSight) of the G4 cameras only, and of a camera that the exit pass
    ///    moved or added. Not the whole level: Act1World.Resight would put hospital rooms in the R1 and R1b lists (the forecourt land of
    ///    R1b stands inside the hospital plan with no collider, OPEN for Bruno).
    /// 4. The lectern of L45 stands clear of every lens (Act1ChapelDocs.LensFault, in its place search): Act1ChapelDocs.Build again.
    /// 5. R1b has a ceiling for the sight scan (Act1Forecourt.Ceiling).
    /// 6. The flight of H7: Spot_4 farther from the fire door (Act1GalleryFlight.Spots), then Act1GalleryFlight.Apply again.
    /// 7. The gurney way from H3 to H5 and over the gap (GurneyWay).
    /// Then the NavMesh of each scene again (RoomKit.BakeNavMesh, NavMovers.Fix first).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1OldFailures.Diagnose (no save), then .Patch (saves Act1 and the ward slice),
    /// then .Stills (renders/tests/T84_old_failures/stills/, -gbTag before|after).
    /// </summary>
    public static class Act1OldFailures
    {
        public static string StillsFolder => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T84_old_failures/stills");

        private static readonly StringBuilder Out = new StringBuilder();
        private static void Say(string line) { Out.AppendLine(line); }

        private static void Flush(string tag)
        {
            string dir = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRunDir", Path.GetFullPath("runs"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"t84_{tag}.txt"), Out.ToString());
            Debug.Log($"[Act1OldFailures] {tag}:\n" + Out);
            Out.Clear();
        }

        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        private static Room[] Rooms() => Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        private static Room RoomOf(string id) => Rooms().FirstOrDefault(r => r.id == id);

        // ── The diagnosis (no save) ─────────────────────────────────

        /// <summary>Round 738: the objects of some rooms (-gbRooms G1,G18), one line each (path, active, position, rotation, components), sorted,
        /// to t84_dump_&lt;-gbTag&gt;.txt in the run folder, for a diff before and after a patch. No save.</summary>
        public static void Dump()
        {
            Out.Clear();
            string[] ids = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRooms", "G1,G18").Split(',');
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var rows = new List<string>();
            foreach (string id in ids)
            {
                Room r = RoomOf(id.Trim());
                if (r == null) { rows.Add($"{id}: no room"); continue; }
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                {
                    string comps = string.Join(",", t.GetComponents<Component>().Where(k => k != null && !(k is Transform)).Select(k => k.GetType().Name));
                    rows.Add($"{PathOf(t)}\t{t.gameObject.activeSelf}\t{t.position.x:0.000} {t.position.y:0.000} {t.position.z:0.000}\t{t.eulerAngles.x:0.0} {t.eulerAngles.y:0.0} {t.eulerAngles.z:0.0}\t{comps}");
                }
            }
            rows.Sort(System.StringComparer.Ordinal);
            foreach (string row in rows) Say(row);
            Flush("dump_" + GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbTag", "now"));
        }

        /// <summary>Round 738 (no save): the round 610 rooms built again on the open scene (Act1Round610.World and WorldCameras, as the build
        /// does), then the coverage of G22 and the poses and fills of its cameras. No NavMesh bake, no save.</summary>
        public static void Diag738()
        {
            Out.Clear();
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            GameObject world = GameObject.Find("[World]");
            Act1Round610.World(world);
            Physics.SyncTransforms();
            Act1Round610.WorldCameras(world);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            foreach (FixedCamera c in RoomOf("G22").GetComponentsInChildren<FixedCamera>(true))
                Say($"{c.name} at {c.transform.position:F2} yaw {c.transform.eulerAngles.y:0.0} pitch {c.transform.eulerAngles.x:0.0} fov {c.fieldOfView:0} fill {GlorifiedBody.Editor.Demo.DemoRoom.Fill("G22", c.transform.position, c.transform.rotation, c.fieldOfView, solid):P1}");
            FixedCameraDirector director = Object.FindFirstObjectByType<FixedCameraDirector>(FindObjectsInactive.Include);
            var rep = GlorifiedBody.Automation.CameraCoverage.Check(director, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, false);
            Say($"coverage: {rep.Uncovered.Count} of {rep.Total}: " + string.Join(" | ", rep.Uncovered));
            Flush("diag738");
        }

        /// <summary>Round 736 (no save): what stands at the centre of G13b (PaceRoomsTests samples the NavMesh 2 m round it), and the G22 search, dry.</summary>
        public static void Diag736b()
        {
            Out.Clear();
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room g13b = RoomOf("G13b");
            Vector3 c = new Vector3(g13b.Centre.x, g13b.BaseY, g13b.Centre.z);
            Say($"G13b centre {c:F2}");
            foreach (float r in new[] { 2f, 3f, 4f, 6f })
                Say($"  NavMesh within {r} m: " + (NavMesh.SamplePosition(c, out NavMeshHit h, r, NavMesh.AllAreas) ? $"{h.position:F2}, {Vector3.Distance(h.position, c):0.00} m" : "none"));
            foreach (Collider col in Physics.OverlapBox(c + Vector3.up, new Vector3(2.5f, 1f, 2.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).OrderBy(k => PathOf(k.transform)))
                Say($"  {PathOf(col.transform)} {col.GetType().Name} {col.bounds.min:F2}..{col.bounds.max:F2} layer {LayerMask.LayerToName(col.gameObject.layer)}");
            // The NavMesh strip between the seat rows: a line north to south through the centre.
            for (float dz = -3.5f; dz <= 3.5f; dz += 0.25f)
            {
                Vector3 p = c + new Vector3(0f, 0f, dz);
                bool on = NavMesh.SamplePosition(p, out NavMeshHit h, 0.1f, NavMesh.AllAreas);
                Say($"  z {p.z:0.00}: {(on ? "NavMesh" : "-")}");
            }
            foreach (string line in Act1Round610.MenCorner(true)) Say("G22 dry: " + line);
            // The act1walk leg 44 (G10 to G18): from the goal of leg 43 (2.5 m in from the G2 door) to 0.7 m before the SC2 mouth, as the bot routes it.
            Room g10 = RoomOf("G10");
            Room.Exit toG2 = g10.exits.First(e => e.to == "G2"), toG18 = g10.exits.First(e => e.to == "G18");
            Vector3 m2 = g10.transform.position + toG2.mouth, m18 = g10.transform.position + toG18.mouth;
            Vector3 start = m2 - toG2.outward * 2.5f, before = m18 - toG18.outward * 0.7f;
            if (NavMesh.SamplePosition(start, out NavMeshHit hs, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(before, out NavMeshHit hb, 1.5f, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                NavMesh.CalculatePath(hs.position, hb.position, NavMesh.AllAreas, path);
                Say($"leg 44 route {path.status}: " + string.Join(" ", path.corners.Select(k => k.ToString("F2"))));
                foreach (Transform chair in g10.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("Chair_")))
                {
                    if (!NavMovers.SolidBounds(chair.gameObject, out Bounds cb)) continue;
                    float best = float.MaxValue;
                    for (int i = 1; i < path.corners.Length; i++)
                    {
                        Vector3 a0 = path.corners[i - 1], a1 = path.corners[i];
                        for (int k = 0; k <= 20; k++)
                        {
                            Vector3 q = Vector3.Lerp(a0, a1, k / 20f);
                            Vector3 nearest = cb.ClosestPoint(new Vector3(q.x, cb.center.y, q.z));
                            best = Mathf.Min(best, Vector2.Distance(new Vector2(q.x, q.z), new Vector2(nearest.x, nearest.z)));
                        }
                    }
                    Say($"  {chair.name}: {best:0.00} m from the route{(best < 0.3f ? " (her body, 0.3 m, hits it)" : "")}");
                }
            }
            Flush("diag736b");
        }

        /// <summary>Round 736 (no save): the G22 corner points and its cameras, the NavMesh way G20 to G13b, the G10 chairs and SC2.</summary>
        public static void Diag736()
        {
            Out.Clear();
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            // 1. G22.
            Room g22 = RoomOf("G22");
            Say($"G22 at {g22.transform.position:F2} rect {g22.rect} height {g22.height}");
            FixedCamera[] cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Bounds gb = new Bounds(g22.Centre, new Vector3(g22.rect.z - g22.rect.x + 2f, 20f, g22.rect.w - g22.rect.y + 2f));
            foreach (FixedCamera c in cams.Where(c => gb.Contains(c.transform.position) || c.name.Contains("G22")))
                Say($"  cam {PathOf(c.transform)} at {c.transform.position:F2} yaw {c.transform.eulerAngles.y:0.0} pitch {c.transform.eulerAngles.x:0.0} fov {c.fieldOfView:0} follow {c.followPlayerYaw} sees [{string.Join(",", c.sees ?? new string[0])}]");
            foreach (CameraZone z in zones.Where(z => z.GetComponent<BoxCollider>() is BoxCollider bc && gb.Intersects(bc.bounds)))
            {
                BoxCollider bc = z.GetComponent<BoxCollider>();
                Say($"  zone {PathOf(z.transform)} -> {(z.fixedCamera != null ? z.fixedCamera.name : "-")} prio {z.priority} {bc.bounds.min:F2}..{bc.bounds.max:F2}");
            }
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            Physics.SyncTransforms();
            try
            {
                FixedCameraDirector director = Object.FindFirstObjectByType<FixedCameraDirector>();
                var rep = GlorifiedBody.Automation.CameraCoverage.Check(director, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, false);
                Say($"  coverage: {rep.Uncovered.Count} of {rep.Total}: " + string.Join(" | ", rep.Uncovered));
                float y = g22.BaseY;
                for (float x = 50.6f; x <= 52.1f; x += 0.5f)
                    for (float z = -14.9f; z <= -12.4f; z += 0.5f)
                    {
                        Vector3 p = new Vector3(x, y, z);
                        CameraZone own = zones.Where(zn => zn.fixedCamera != null && zn.Contains(p + Vector3.up)).OrderByDescending(zn => zn.priority).FirstOrDefault();
                        string seen = string.Join(" ", cams.Where(c => c.name.StartsWith("Cam_G22") || gb.Contains(c.transform.position))
                            .Select(c => c.name + (GlorifiedBody.Automation.CameraCoverage.Sees(c.transform.position, c.transform.rotation, c.fieldOfView, p, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, solid) ? ":yes" : ":no")));
                        Say($"  point {x:0.0},{z:0.0} owner {(own != null ? own.fixedCamera.name : "-")}; {seen}");
                    }
            }
            finally { GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); }
            // 2. G20 to G13b.
            foreach ((string a, string b) in new[] { ("G20", "G13b"), ("G1", "G20"), ("G20", "G2") })
            {
                Room ra = RoomOf(a), rb = RoomOf(b);
                Vector3 fa = new Vector3(ra.Centre.x, ra.BaseY, ra.Centre.z), fb = new Vector3(rb.Centre.x, rb.BaseY, rb.Centre.z);
                bool sa = NavMesh.SamplePosition(fa, out NavMeshHit ha, 2f, NavMesh.AllAreas), sb = NavMesh.SamplePosition(fb, out NavMeshHit hb, 2f, NavMesh.AllAreas);
                Say($"path {a} {fa:F2} sample {sa} {(sa ? ha.position.ToString("F2") : "")} -> {b} {fb:F2} sample {sb} {(sb ? hb.position.ToString("F2") : "")}");
                if (!sa || !sb) continue;
                var path = new NavMeshPath();
                NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
                Say($"  status {path.status}, corners: " + string.Join(" ", path.corners.Select(c => c.ToString("F1"))));
                if (path.status != NavMeshPathStatus.PathComplete)
                {
                    var back = new NavMeshPath();
                    NavMesh.CalculatePath(hb.position, ha.position, NavMesh.AllAreas, back);
                    Say($"  back {back.status}, corners: " + string.Join(" ", back.corners.Select(c => c.ToString("F1"))));
                }
            }
            Room g20 = RoomOf("G20"), g13b = RoomOf("G13b");
            foreach (Room r in new[] { g20, g13b })
            {
                Say($"{r.id} at {r.transform.position:F2} rect {r.rect}; exits: " + string.Join("; ", (r.exits ?? new Room.Exit[0]).Select(e => $"{e.to} mouth {e.mouth:F2} w {e.width}")));
                // NavMesh cover of the room: a 0.5 m grid, how many points sample within 0.3 m.
                int n = 0, on = 0;
                for (float x = r.rect.x + 0.25f; x < r.rect.z; x += 0.5f)
                    for (float z = r.rect.y + 0.25f; z < r.rect.w; z += 0.5f)
                    {
                        n++;
                        if (NavMesh.SamplePosition(r.transform.position + new Vector3(x, 0f, z), out NavMeshHit h, 0.3f, NavMesh.AllAreas)) on++;
                    }
                Say($"  NavMesh on {on} of {n} points");
            }
            foreach (NavMeshObstacle ob in Object.FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 c = ob.transform.position;
                bool nearG = new[] { g20, g13b }.Any(r => { Bounds rb = new Bounds(r.Centre, new Vector3(r.rect.z - r.rect.x + 2f, 20f, r.rect.w - r.rect.y + 2f)); return rb.Contains(c); });
                if (nearG) Say($"  obstacle {PathOf(ob.transform)} at {c:F2} carve {ob.carving} enabled {ob.enabled} active {ob.gameObject.activeInHierarchy} size {ob.size:F2}");
            }
            // 3. G10 and SC2.
            Room g10 = RoomOf("G10"), g18 = RoomOf("G18");
            Say($"G10 at {g10.transform.position:F2} rect {g10.rect}; exits: " + string.Join("; ", (g10.exits ?? new Room.Exit[0]).Select(e => $"{e.to} mouth {e.mouth:F2} w {e.width}")));
            FireDoor sc2 = Object.FindObjectsByType<FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.name == Act1Shortcuts.DoorName("G18", "G10"));
            if (sc2 != null) Say($"SC2 {PathOf(sc2.transform)} at {sc2.transform.position:F2} rot {sc2.transform.eulerAngles.y:0}");
            foreach (Transform t in g10.GetComponentsInChildren<Transform>(true).Where(t => NavMovers.Moves(t.gameObject)))
            {
                Rigidbody rb = t.GetComponent<Rigidbody>();
                NavMovers.SolidBounds(t.gameObject, out Bounds b);
                Say($"  mover {PathOf(t)} at {t.position:F2} yaw {t.eulerAngles.y:0} mass {(rb != null ? rb.mass.ToString("0.0") : "-")} kin {(rb != null && rb.isKinematic)} box {b.min:F2}..{b.max:F2}");
            }
            Vector3 c18 = new Vector3(g18.Centre.x, g18.BaseY, g18.Centre.z), c10 = new Vector3(g10.Centre.x, g10.BaseY, g10.Centre.z);
            if (NavMesh.SamplePosition(c18, out NavMeshHit h18, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(c10, out NavMeshHit h10, 2f, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                NavMesh.CalculatePath(h18.position, h10.position, NavMesh.AllAreas, path);
                Say($"G18 to G10: {path.status}, corners: " + string.Join(" ", path.corners.Select(c => c.ToString("F1"))));
            }
            Flush("diag736");
        }

        public static void Diagnose()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Physics.SyncTransforms();
                Say($"=== {scene.name}");
                Report();
            }
            Flush("diagnose");
            if (GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbTag", null) != null) Stills();
        }

        private static void Report()
        {
            Room[] all = Rooms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            // 1. The sleeve.
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name == "Sleeve"))
                Say($"sleeve {PathOf(r.transform)}: {string.Join(", ", r.sharedMaterials.Select(m => m != null ? m.name + " (" + m.shader.name + ")" : "null"))}");
            // 2. The exits out of view (the editor's view of the zones).
            GameObject world = GameObject.Find("[World]");
            if (world != null)
                foreach (Room room in all.OrderBy(r => r.id))
                    foreach (Room.Exit e in room.exits ?? new Room.Exit[0])
                    {
                        if (e.noShot) continue;
                        if (Act1Cameras.ExitShows(world, room, e, solid)) continue;
                        Vector3 mouth = room.transform.position + e.mouth;
                        Say($"exit {room.id} to {e.to} out of view: mouth {mouth:F2}, cameras {string.Join(",", Act1Cameras.TopCameras(world, mouth - e.outward * 0.7f).Select(c => c.name))}");
                    }
            // 3. The cull lists of G4, G13b and R1b against the scan.
            foreach (string id in new[] { "G4", "G13b", "G1", "R1", "R1b" })
            {
                Room own = all.FirstOrDefault(r => r.id == id);
                if (own == null) continue;
                foreach (FixedCamera cam in own.GetComponentsInChildren<FixedCamera>(true))
                {
                    string[] scan = RoomSight.Scan(cam, own, all).Seen.Select(r => r.id).Distinct().OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
                    string[] stored = cam.sees ?? new string[0];
                    Say($"sees {cam.name} ({id}): stored [{string.Join(",", stored)}], scan [{string.Join(",", scan)}]{(scan.SequenceEqual(stored) ? "" : " DIFFERS")}");
                }
                Say($"ceiling {id}: {(own.transform.Find("[Room]/Ceiling") != null ? "yes" : "NO")}");
            }
            // 4. The lectern and the lenses.
            Room g4 = all.FirstOrDefault(r => r.id == "G4");
            Transform lectern = g4 != null ? g4.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Act1ChapelDocs.Lectern) : null;
            if (lectern != null)
            {
                Say($"lectern {PathOf(lectern)} at {lectern.position:F2}, {Act1ChapelDocs.FromWayIn(g4, lectern.position):0}° from the way in; fault: {Act1ChapelDocs.LensFault(lectern.gameObject) ?? "none"}");
                foreach (FixedCamera cam in g4.GetComponentsInChildren<FixedCamera>(true))
                    Say($"  {cam.name} at {cam.transform.position:F2} yaw {cam.transform.eulerAngles.y:0} pitch {cam.transform.eulerAngles.x:0} fov {cam.fieldOfView:0}");
            }
            // 6. The flight: the room H8, the door, the spots, the paths.
            Room h8 = all.FirstOrDefault(r => r.id == "H8");
            if (h8 != null)
            {
                Say($"H8 rect {h8.rect} at {h8.transform.position:F2}, exits {string.Join("; ", h8.exits.Select(e => e.to + " " + (h8.transform.position + e.mouth).ToString("F2") + " w " + e.width))}");
                FireDoor door = Object.FindObjectsByType<FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.name == Act1GalleryFlight.DoorName);
                if (door != null) Say($"door {PathOf(door.transform)} at {door.transform.position:F2}, width {door.width}, outward {door.outward}");
                Vector3 o = h8.transform.position;
                var box = new Bounds();
                box.SetMinMax(new Vector3(o.x + h8.rect.x, o.y + 0.05f, o.z + h8.rect.y), new Vector3(o.x + h8.rect.z, o.y + 2f, o.z + h8.rect.w));
                foreach (Collider c in Physics.OverlapBox(box.center, box.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    Say($"  H8 solid {PathOf(c.transform)} {c.GetType().Name} layer {LayerMask.LayerToName(c.gameObject.layer)} {c.bounds.min:F2}..{c.bounds.max:F2}");
                RoomFlight flight = Object.FindObjectsByType<RoomFlight>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(f => f.roomId == "H7");
                if (flight != null && flight.group != null)
                    foreach (GlorifiedBody.Enemy.EnemySpawn s in flight.group.GetComponentsInChildren<GlorifiedBody.Enemy.EnemySpawn>(true))
                    {
                        Vector3 to = s.escapeTo != null ? s.escapeTo.position : Vector3.zero;
                        var p = new NavMeshPath();
                        bool okA = NavMesh.SamplePosition(s.transform.position, out NavMeshHit a, 1f, NavMesh.AllAreas), okB = NavMesh.SamplePosition(to, out NavMeshHit b, 1f, NavMesh.AllAreas);
                        bool got = okA && okB && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, p);
                        float len = 0f;
                        for (int i = 1; got && i < p.corners.Length; i++) len += Vector3.Distance(p.corners[i - 1], p.corners[i]);
                        Say($"  runner {s.name} at {s.transform.position:F2} to {to:F2} (on the mesh {okB}, {(okB ? Vector3.Distance(b.position, to) : -1f):0.00} m off): path {(got ? p.status + " " + len.ToString("0.0") + " m, corners " + string.Join(" ", p.corners.Select(c => c.ToString("F1"))) : "none")}");
                        if (okB && NavMesh.FindClosestEdge(b.position, out NavMeshHit edge, NavMesh.AllAreas)) Say($"    the spot is {edge.distance:0.00} m from the mesh edge");
                    }
            }
            // 7. The gurney and the things at its way.
            Transform gurney = GameObject.Find("Steel_Gurney")?.transform;
            if (gurney != null)
            {
                Rigidbody rb = gurney.GetComponent<Rigidbody>();
                Say($"gurney {PathOf(gurney)} at {gurney.position:F2} layer {LayerMask.LayerToName(gurney.gameObject.layer)}, body {(rb != null ? (rb.isKinematic ? "kinematic" : "dynamic") : "none")}");
                foreach (Collider c in gurney.GetComponentsInChildren<Collider>(true))
                    Say($"  its collider {PathOf(c.transform)} {c.GetType().Name} {(c.enabled ? "" : "(off) ")}{(c.isTrigger ? "trigger " : "")}layer {LayerMask.LayerToName(c.gameObject.layer)} {c.bounds.min:F2}..{c.bounds.max:F2}");
                int layer = gurney.gameObject.layer;
                HoldSoftlock soft = Object.FindObjectsByType<HoldSoftlock>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
                if (soft != null) Say($"  softlock: her spot {(soft.herSpot != null ? soft.herSpot.position.ToString("F2") : "-")}, the gurney spot {(soft.gurneySpot != null ? soft.gurneySpot.position.ToString("F2") + " yaw " + soft.gurneySpot.eulerAngles.y.ToString("0") : "-")}");
                LockedDoor ht = Object.FindObjectsByType<LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.name == "Door_HT");
                if (ht != null) Say($"  Door_HT: leaf {(ht.leaf != null ? PathOf(ht.leaf) : "-")}, open offset {ht.openOffset:F2}");
                foreach ((string label, Vector3 min, Vector3 max) in new[] { ("x=4 doorway", new Vector3(3.4f, 0.05f, 32.5f), new Vector3(4.6f, 2.5f, 38.5f)), ("x=9 doorway", new Vector3(8.4f, 0.05f, 32.5f), new Vector3(9.6f, 2.5f, 38.5f)) })
                {
                    var b = new Bounds();
                    b.SetMinMax(min, max);
                    foreach (Collider c in Physics.OverlapBox(b.center, b.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).OrderBy(c => c.bounds.min.z))
                        if (!Physics.GetIgnoreLayerCollision(layer, c.gameObject.layer))
                            Say($"  {label}: {PathOf(c.transform)} {c.GetType().Name} layer {LayerMask.LayerToName(c.gameObject.layer)} {c.bounds.min:F2}..{c.bounds.max:F2}");
                }
                foreach ((string label, Vector3 min, Vector3 max) in new[] { ("H5 edge", new Vector3(3.5f, -0.5f, 34.8f), new Vector3(5.6f, 2.6f, 36.8f)), ("H3 to H5", new Vector3(8.6f, -0.5f, 34.0f), new Vector3(12f, 2.6f, 36.2f)) })
                {
                    var b = new Bounds();
                    b.SetMinMax(min, max);
                    foreach (Collider c in Physics.OverlapBox(b.center, b.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Collide).OrderBy(c => PathOf(c.transform)))
                    {
                        if (c.transform.IsChildOf(gurney)) continue;
                        bool hits = !c.isTrigger && !Physics.GetIgnoreLayerCollision(layer, c.gameObject.layer);
                        Say($"  {label}: {PathOf(c.transform)} {c.GetType().Name} {(c.isTrigger ? "trigger " : "")}layer {LayerMask.LayerToName(c.gameObject.layer)}{(hits ? " BLOCKS" : "")} {c.bounds.min:F2}..{c.bounds.max:F2}" +
                            (c.attachedRigidbody != null ? $" body {(c.attachedRigidbody.isKinematic ? "kinematic" : "dynamic")}" : ""));
                    }
                }
            }
        }

        // ── The patch ───────────────────────────────────────────────

        public static void Patch()
        {
            // -gbSteps 3,4,6: only these steps (the default: all). A run of a part again keeps the rest as it is.
            string stepsArg = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbSteps", "1,2,3,4,5,6,7");
            var steps = new HashSet<string>(stepsArg.Split(',').Select(x => x.Trim()));
            bool Do(string k) => steps.Contains(k);
            Say("steps " + stepsArg);
            // 1. The material asset: both scenes link it.
            Material sleeve = Act1Round673.SleeveMaterial();
            AssetDatabase.SaveAssets();
            if (Do("1")) Say($"1. {sleeve.name}: {sleeve.shader.name}, alpha {sleeve.GetColor("_BaseColor").a:0.00}, queue {sleeve.renderQueue}");
            foreach ((string path, string nav) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Physics.SyncTransforms();
                Say($"=== {scene.name}");
                bool nav0 = false;
                // 4 first (the lectern moves the lens and the frame of the G4 cameras), then 2, then 3.
                Room g4 = RoomOf("G4");
                if (g4 != null && Do("4"))
                {
                    Say("4. " + Act1ChapelDocs.Build(g4));
                    Say($"4. unlit pickups again (Act1HoldFixes.UnlitPickups): {Act1HoldFixes.UnlitPickups()} materials");
                    Transform lectern = g4.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Act1ChapelDocs.Lectern);
                    if (lectern != null) Say($"4. the lectern at {lectern.position:F2}, {Act1ChapelDocs.FromWayIn(g4, lectern.position):0}° from the way in, lens fault: {Act1ChapelDocs.LensFault(lectern.gameObject) ?? "none"}");
                }
                // 2. The exit pass. The poses before, to find the cameras it moves or adds.
                var before = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToDictionary(c => c, c => (c.transform.position, c.transform.rotation, c.fieldOfView));
                // F: the frame pass on G11 alone (Cam_G11_03 at 15 %, the limit: Act1FrameRuleTests, 2026-12-14).
                var exitRooms = (Do("2") ? new[] { "G13b", "G1", "G4" } : new string[0]).Concat(Do("F") ? new[] { "G11" } : new string[0]).Where(id => RoomOf(id) != null).ToArray();
                if (exitRooms.Length > 0 && (Do("2") || Do("F")))
                    foreach (string line in Act1Round610.ExitCameras(exitRooms)) Say("2. " + line);
                Physics.SyncTransforms();
                var changed = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(c => !before.TryGetValue(c, out var p) || Vector3.Distance(p.position, c.transform.position) > 0.001f || Quaternion.Angle(p.rotation, c.transform.rotation) > 0.01f || Mathf.Abs(p.fieldOfView - c.fieldOfView) > 0.01f).ToList();
                foreach (FixedCamera c in changed) Say($"2. camera {(before.ContainsKey(c) ? "moved" : "added")}: {c.name} ({c.GetComponentInParent<Room>(true)?.id}) {DemoRoomPose(c)}");
                // 3. The cull lists: the G4 cameras and the cameras of the exit pass.
                Room[] all = Rooms();
                var resight = new List<FixedCamera>();
                if (g4 != null && Do("3")) resight.AddRange(g4.GetComponentsInChildren<FixedCamera>(true));
                if (Do("3") || Do("F")) resight.AddRange(changed.Where(c => !resight.Contains(c)));
                foreach (FixedCamera cam in resight)
                {
                    Room own = cam.GetComponentInParent<Room>(true);
                    if (own == null) continue;
                    string[] scan = RoomSight.Scan(cam, own, all).Seen.Select(r => r.id).Distinct().OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
                    string was = string.Join(",", cam.sees ?? new string[0]);
                    cam.sees = scan;
                    EditorUtility.SetDirty(cam);
                    Say($"3. {cam.name} ({own.id}) sees [{was}] -> [{string.Join(",", scan)}]");
                }
                // 5. The R1b ceiling.
                Room r1b = RoomOf(Act1Forecourt.Id);
                if (r1b != null && Do("5"))
                {
                    GameObject ceiling = Act1Forecourt.Ceiling(r1b);
                    Say($"5. {Act1Forecourt.Id}: {(ceiling != null ? $"[Room]/Ceiling {ceiling.GetComponent<Renderer>().bounds.min:F2}..{ceiling.GetComponent<Renderer>().bounds.max:F2}, renderer off, no collider" : "no [Room]")}");
                }
                // 6. The flight (its markers are not in the NavMesh).
                if (Do("6")) Say("6. " + Act1GalleryFlight.Apply(Rooms()));
                // 7. The gurney way.
                if (Do("7")) foreach (string line in GurneyWay()) Say("7. " + line);
                // B. SC2 in the dining hall lock (round 729): the lock holds G22 and G23 too, and the SC2 lever waits for the breaker.
                if (Do("B"))
                {
                    foreach (HallLock hl in Object.FindObjectsByType<HallLock>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(h => h.roomId == "G18"))
                    {
                        hl.lockedRooms = Act1DiningShutters.LockedRooms.ToArray();
                        EditorUtility.SetDirty(hl);
                        Say($"B. {PathOf(hl.transform)}: locked rooms {string.Join(",", hl.lockedRooms)}");
                    }
                    foreach (FireDoor door in Object.FindObjectsByType<FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d.name == Act1Shortcuts.DoorName("G18", "G10")))
                    {
                        Act1Shortcuts.Hold(door, "SC2");
                        Say($"B. {PathOf(door.transform)}: the lever holds while {door.leverHoldFlag} is up and {door.leverClearFlag} is not");
                    }
                }
                // C. The R1 shop front and the G13b slides: destructible panes (round 729).
                if (Do("C")) Say($"C. {GlorifiedBody.Editor.Destruction.GlassPanes.CodaAndSlides()} panes made destructible");
                // G. Cam_G22_00 frames all the floor of its zones (Act1Tests.TheSlice: 4 points out of frame, 2026-12-14).
                if (Do("G")) foreach (string line in CamFix("Cam_G22_00", "G22", 8f, false)) Say("G. " + line);
                // W. Cam_W3_00 under the frame rule (16.7 %: the W3 door face, Curtain_W3, the drug cabinet), its floor kept (2026-12-14).
                if (Do("W")) foreach (string line in CamFix("Cam_W3_00", "W3", 4f, false)) Say("W. " + line);
                // V. Cam_W3_00 again from its old pose, with the 5 m surface rule (2026-12-14: the W turn showed a dark face over a third of the frame).
                if (Do("V")) foreach (string line in W3Pose()) Say("V. " + line);
                // H. Round 736: the G22 corner points that Cam_G22_00 does not see go to another camera of G22 (Act1Round610.MenCorner).
                if (Do("H")) foreach (string line in Act1Round610.MenCorner(!Act1Round610.CornerCamera || GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbDry", "") == "1")) Say("H. " + line);
                // K. Round 736: the north chairs of the G10 tables out (DemoV2.G10: the north aisle is the way from the G2 door to SC2).
                if (Do("K"))
                {
                    Room g10 = RoomOf("G10");
                    var gone = new List<string>();
                    if (g10 != null)
                        foreach (Transform chair in g10.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Chair_A_NW" || x.name == "Chair_A_NE" || x.name == "Chair_B_NW" || x.name == "Chair_B_NE").ToList())
                        {
                            gone.Add($"{PathOf(chair)} at {chair.position:F2}");
                            Object.DestroyImmediate(chair.gameObject);
                        }
                    Say($"K. {gone.Count} chairs out: {string.Join("; ", gone)}");
                }
                // A. The coda out of the hospital plan (round 729).
                if (Do("A")) foreach (string line in CodaMove(GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbDry", "") == "1", ref nav0)) Say("A. " + line);
                // The NavMesh again (NavMovers.Fix runs in it).
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
                if (navRoot != null && (nav0 || (g4 != null && Do("4")) || (r1b != null && Do("5"))))
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, nav);
                    Say("the NavMesh again: " + nav);
                }
                Physics.SyncTransforms();
                Report();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Say("saved " + path);
            }
            AssetDatabase.SaveAssets();
            if (steps.Contains("A") && GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbDry", "") != "1")
            {
                // The sight lists of the whole level (round 729: safe now that no coda room stands in the hospital), then the map.
                foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
                    if (File.Exists(path)) { Act1World.Resight(path); Say("A. resight " + path); }
                MapAtlasSetup.BuildAtlas();
                Say("A. the map atlas again");
            }
            Flush("patch");
        }

        private static string DemoRoomPose(FixedCamera c) => $"at {c.transform.position:F2} yaw {c.transform.eulerAngles.y:0} pitch {c.transform.eulerAngles.x:0} fov {c.fieldOfView:0}";

        /// <summary>7. The gurney way (filled in after the diagnosis). Returns one line for each change.</summary>
        private static List<string> GurneyWay()
        {
            var lines = new List<string>();
            foreach (HoldSoftlock soft in Object.FindObjectsByType<HoldSoftlock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (soft.herSpot == null || soft.gurneySpot == null) continue;
                soft.herSpot.SetPositionAndRotation(GlorifiedBody.Editor.Demo.DemoHold.SoftlockHerAt, Quaternion.Euler(0f, 270f, 0f));
                soft.gurneySpot.SetPositionAndRotation(GlorifiedBody.Editor.Demo.DemoHold.SoftlockGurneyAt, Quaternion.Euler(0f, 90f, 0f));
                EditorUtility.SetDirty(soft.herSpot);
                EditorUtility.SetDirty(soft.gurneySpot);
                lines.Add($"the softlock spots: she at {soft.herSpot.position:F2}, the gurney at {soft.gurneySpot.position:F2}");
                GameObject check = GameObject.Find(GlorifiedBody.Editor.Demo.DemoHold.SoftlockCheckpoint);
                if (check != null)
                {
                    check.transform.position = soft.herSpot.position;
                    EditorUtility.SetDirty(check.transform);
                    lines.Add($"the checkpoint {check.name} at {check.transform.position:F2}");
                }
            }
            return lines;
        }

        /// <summary>
        /// G. Cam_G22_00: the smallest turn (yaw, pitch) and widening that puts every floor point of its zones in its frame, as the coverage
        /// check sees it (CameraCoverage.InFrame: the head with a 5 % margin, the hip), under the frame rule with the pass's margin.
        /// </summary>
        private static List<string> CamFix(string camName, string roomId, float maxFov, bool frameAll)
        {
            var lines = new List<string>();
            Room g22 = RoomOf(roomId);
            FixedCamera cam = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == camName);
            if (g22 == null || cam == null) { lines.Add($"no {roomId} or no {camName}"); return lines; }
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var points = new List<Vector3>();
            Vector4 rc = g22.rect;
            Vector3 o = g22.transform.position;
            for (float x = rc.x + 0.3f; x <= rc.z - 0.3f; x += 0.25f)
                for (float z = rc.y + 0.3f; z <= rc.w - 0.3f; z += 0.25f)
                {
                    Vector3 p = o + new Vector3(x, 0f, z);
                    CameraZone best = zones.Where(zn => zn.fixedCamera != null && zn.Contains(p + Vector3.up * 0.9f)).OrderByDescending(zn => zn.priority).FirstOrDefault();
                    if (best != null && best.fixedCamera == cam) points.Add(p);
                }
            bool Framed(Vector3 pos, Quaternion rot, float fov, Vector3 p) => GlorifiedBody.Automation.CameraCoverage.InFrame(pos, rot, fov, p + Vector3.up * 1.6f, 0.05f)
                && GlorifiedBody.Automation.CameraCoverage.InFrame(pos, rot, fov, p + Vector3.up * 0.9f, 0f);
            // The points the coverage check itself finds out of this camera's frame (the test's own grid; "x,z camera ...", the decimals
            // may be commas).
            var must = new List<Vector3>();
            GlorifiedBody.Cameras.FixedCameraDirector director = Object.FindFirstObjectByType<GlorifiedBody.Cameras.FixedCameraDirector>(FindObjectsInactive.Include);
            if (director != null)
                foreach (string u in GlorifiedBody.Automation.CameraCoverage.Check(director, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, false).Uncovered)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(u, @"^(-?\d+)[.,](\d),(-?\d+)[.,](\d) (\S+)");
                    if (!m.Success || m.Groups[5].Value != cam.cameraName && m.Groups[5].Value != cam.name) continue;
                    float px = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), pz = float.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                    px += (m.Groups[1].Value.StartsWith("-") ? -1f : 1f) * int.Parse(m.Groups[2].Value) / 10f;
                    pz += (m.Groups[3].Value.StartsWith("-") ? -1f : 1f) * int.Parse(m.Groups[4].Value) / 10f;
                    Vector3 q = new Vector3(px, g22.BaseY, pz);
                    if (Physics.Raycast(q + Vector3.up * 3f, Vector3.down, out RaycastHit fl, 6f, 1 << LayerMask.NameToLayer("Default"), QueryTriggerInteraction.Ignore)) q.y = fl.point.y;
                    points.Add(q);
                    must.Add(q);
                    lines.Add($"the coverage check: {u} -> point {q:F2}");
                }
            int Misses(Vector3 pos, Quaternion rot, float fov) => points.Count(p => !Framed(pos, rot, fov, p));
            int solid = 1 << LayerMask.NameToLayer("Default");
            Vector3 pos0 = cam.transform.position;
            Vector3 e0 = cam.transform.eulerAngles;
            float fov0 = cam.fieldOfView;
            float rule = GlorifiedBody.Editor.Demo.DemoRoom.LimitOf(g22, cam.name), limit = rule - Act1Cameras.FrameMargin;
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            Physics.SyncTransforms();
            try
            {
                Quaternion rot0 = cam.transform.rotation;
                float fill0 = GlorifiedBody.Editor.Demo.DemoRoom.Fill(roomId, pos0, rot0, fov0, solid);
                var framed0 = points.Where(p => Framed(pos0, rot0, fov0, p)).ToList();
                lines.Add($"{cam.name} at {pos0:F2} yaw {e0.y:0.0} pitch {e0.x:0.0} fov {fov0:0}: {points.Count} points, {points.Count - framed0.Count} out of frame, fill {fill0:P1} (the rule {rule:P0}, with the margin {limit:P0})");
                (float score, float dy, float dp, float df, float fill) best = (float.MaxValue, 0, 0, 0, 0);
                // With the pass's margin first; else under the rule itself.
                foreach (float cap in new[] { limit, rule })
                {
                    if (best.score < float.MaxValue) break;
                    for (float df = 0f; df <= maxFov; df += 1f)
                        for (float dy = -8f; dy <= 8f; dy += 0.5f)
                            for (float dp = -6f; dp <= 6f; dp += 0.5f)
                            {
                                float score = Mathf.Abs(dy) + Mathf.Abs(dp) + df * 0.5f;
                                if (score >= best.score) continue;
                                Quaternion rot = Quaternion.Euler(e0.x + dp, e0.y + dy, 0f);
                                if (frameAll ? Misses(pos0, rot, fov0 + df) > 0 : framed0.Any(p => !Framed(pos0, rot, fov0 + df, p)) || must.Any(p => !Framed(pos0, rot, fov0 + df, p))) continue;
                                float fill = GlorifiedBody.Editor.Demo.DemoRoom.Fill(roomId, pos0, rot, fov0 + df, solid);
                                if (fill >= cap) continue;
                                best = (score, dy, dp, df, fill);
                            }
                    if (best.score < float.MaxValue) lines.Add($"found under {(cap == limit ? "the rule with the margin" : "the rule only (not under the margin)")}");
                }
                if (best.score == float.MaxValue) { lines.Add($"NOT moved: no turn of 8 degrees yaw, 6 pitch and fov +{maxFov:0} {(frameAll ? "frames every point" : "keeps every framed point")} under the frame rule"); return lines; }
                cam.transform.rotation = Quaternion.Euler(e0.x + best.dp, e0.y + best.dy, 0f);
                cam.fieldOfView = fov0 + best.df;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(cam.transform);
                lines.Add($"turned yaw {best.dy:+0.0;-0.0;0}, pitch {best.dp:+0.0;-0.0;0}, fov {best.df:+0;-0;0}: 0 out of frame, fill {best.fill:P0}");
            }
            finally { GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); }
            Physics.SyncTransforms();
            Physics.SyncTransforms();
            string[] scan = RoomSight.Scan(cam, g22, Rooms()).Seen.Select(r => r.id).Distinct().OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
            lines.Add($"{cam.name} sees [{string.Join(",", cam.sees ?? new string[0])}] -> [{string.Join(",", scan)}]");
            cam.sees = scan;
            return lines;
        }

        /// <summary>
        /// The ways out of the dining hall lock on the baked NavMesh (2026-12-14, DiningShutterTests: "no way out to G2" fails since before
        /// T84): the paths of the test with their corners and rooms, each shutter's carve box against the NavMesh across its doorway, and
        /// every exit of G18, G19, G21, G22 and G23 with its NavMesh across it. Batch: exec ...Act1OldFailures.Shutters
        /// </summary>
        public static void Shutters()
        {
            Out.Clear();
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room g18 = RoomOf("G18");
            Vector3 G18(float x, float y, float z) => g18.transform.position + new Vector3(x, y, z);
            float radius = NavMesh.GetSettingsByIndex(0).agentRadius;
            Say($"agent radius {radius:0.00}");
            string RoomAt(Vector3 p) { Room r = Rooms().Where(x => x.Contains(p + Vector3.up * 0.5f)).OrderBy(x => x.IsHall ? 1 : 0).FirstOrDefault(); return r != null ? r.id : "-"; }
            void PathOf2(string label, Vector3 a, Vector3 b)
            {
                var path = new NavMeshPath();
                NavMesh.SamplePosition(a, out NavMeshHit ha, 2f, NavMesh.AllAreas);
                NavMesh.SamplePosition(b, out NavMeshHit hb, 2f, NavMesh.AllAreas);
                NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
                Say($"{label}: {path.status}, {path.corners.Length} corners: " + string.Join(" > ", path.corners.Select(c => $"({c.x:0.0},{c.z:0.0}) {RoomAt(c)}")));
            }
            PathOf2("to G2 (the test)", G18(37f, 0f, 3f), G18(35f, 0f, 3f) + Vector3.left * 2.5f);
            PathOf2("to G19 (the test)", G18(41f, 0f, 1.5f), G18(41f, 0f, -1.5f));
            foreach (RollerShutter rs in Object.FindObjectsByType<RollerShutter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                NavMeshObstacle ob = rs.carve;
                string box = ob != null ? $"carve {(ob.enabled ? "on" : "off")} carving {ob.carving} stationary-only {ob.carveOnlyStationary}, centre {ob.transform.TransformPoint(ob.center):F2} size {Vector3.Scale(ob.size, ob.transform.lossyScale):F2}, right {ob.transform.right:F2}" : "no carve";
                Say($"{PathOf(rs.transform)}: {box}");
                if (ob == null) continue;
                Vector3 c = ob.transform.TransformPoint(ob.center);
                Vector3 along = ob.transform.right;
                float half = Mathf.Abs(ob.size.x * ob.transform.lossyScale.x) * 0.5f;
                foreach (float depth in new[] { -0.4f, 0f, 0.4f })
                {
                    float lo = 99f, hi = -99f;
                    for (float t = -4f; t <= 4f; t += 0.05f)
                    {
                        Vector3 q = new Vector3(c.x, rs.transform.position.y, c.z) + along * t + ob.transform.forward * depth;
                        if (NavMesh.SamplePosition(q, out NavMeshHit h, 0.08f, NavMesh.AllAreas)) { lo = Mathf.Min(lo, t); hi = Mathf.Max(hi, t); }
                    }
                    Say($"  across at depth {depth:+0.0;-0.0;0}: NavMesh from {lo:0.00} to {hi:0.00} along the shutter; the carve from {-half:0.00} to {half:0.00} (+ radius {radius:0.00})");
                }
            }
            foreach (string id in new[] { "G18", "G19", "G21", "G22", "G23" })
            {
                Room r = RoomOf(id);
                if (r == null) continue;
                foreach (Room.Exit e in r.exits ?? new Room.Exit[0])
                {
                    Vector3 a = e.mouth - e.outward.normalized * 1.2f, b = e.mouth + e.outward.normalized * 1.2f;
                    bool hit = !NavMesh.SamplePosition(a, out NavMeshHit ha, 0.6f, NavMesh.AllAreas) || NavMesh.Raycast(ha.position, b, out NavMeshHit hb, NavMesh.AllAreas);
                    var doors = Physics.OverlapSphere(e.mouth + Vector3.up, 1f).Select(col => col.GetComponentInParent<FireDoor>()).Where(d => d != null).Distinct().Select(d => $"{d.name} ({(d.startsJammed ? "starts jammed" : "starts open")}, carve {(d.GetComponentInChildren<NavMeshObstacle>(true) != null ? "yes" : "no")})");
                    Say($"{id} exit to {e.to} at {e.mouth:F2} w {e.width:0.0}: NavMesh {(hit ? "BROKEN" : "through")}; {string.Join(", ", doors)}");
                }
            }
            Flush("shutters");
        }

        /// <summary>
        /// What fills a camera's frame within 2 m (the frame rule's near fill, DemoRoom.Fill, with the sight proxies): a 64 x 36 ray grid,
        /// the hits by object. -gbCam name (default Cam_W3_00), both scenes. Batch: exec ...Act1OldFailures.FrameFill
        /// </summary>
        public static void FrameFill()
        {
            Out.Clear();
            string name = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbCam", "Cam_W3_00");
            foreach (string path in new[] { Act1World.ScenePath })
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Physics.SyncTransforms();
                FixedCamera cam = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == name);
                if (cam == null) { Say($"{path}: no {name}"); continue; }
                Room own = cam.GetComponentInParent<Room>(true);
                int solid = 1 << LayerMask.NameToLayer("Default");
                GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
                Physics.SyncTransforms();
                try
                {
                    float fill = GlorifiedBody.Editor.Demo.DemoRoom.Fill(own.id, cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid);
                    Say($"{path}: {name} ({own.id}) at {cam.transform.position:F2} yaw {cam.transform.eulerAngles.y:0.0} pitch {cam.transform.eulerAngles.x:0.0} fov {cam.fieldOfView:0}: fill {fill:P1}");
                    Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                    var count = new Dictionary<string, int>();
                    var near = new Dictionary<string, float>();
                    int total = 0;
                    float vt = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), ht = vt * GlorifiedBody.Automation.CameraCoverage.Aspect;
                    for (int i = 0; i < 64; i++)
                        for (int j = 0; j < 36; j++)
                        {
                            total++;
                            Vector3 d = cam.transform.rotation * new Vector3(((i + 0.5f) / 64f * 2f - 1f) * ht, ((j + 0.5f) / 36f * 2f - 1f) * vt, 1f);
                            if (!Physics.Raycast(cam.transform.position, d.normalized, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            string key = PathOf(hit.collider.transform) + $" [{LayerMask.LayerToName(hit.collider.gameObject.layer)}]";
                            if (key.Contains("SightProxies"))
                            {
                                // A proxy stands for a drawn mesh or a prop: the smallest renderer whose box holds the hit.
                                Renderer src = renderers.Where(rd => rd != null && !PathOf(rd.transform).Contains("SightProxies") && rd.bounds.SqrDistance(hit.point) < 0.0025f)
                                    .OrderBy(rd => rd.bounds.size.x * rd.bounds.size.y * rd.bounds.size.z).FirstOrDefault();
                                key += " for " + (src != null ? PathOf(src.transform) : "?");
                            }
                            count[key] = count.TryGetValue(key, out int k) ? k + 1 : 1;
                            near[key] = Mathf.Min(near.TryGetValue(key, out float n) ? n : 9f, hit.distance);
                        }
                    foreach (var kv in count.OrderByDescending(kv => kv.Value).Take(12))
                        Say($"  {kv.Value * 100f / total:0.0}% {kv.Key}, nearest {near[kv.Key]:0.00} m");
                }
                finally { GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); }
            }
            Flush("framefill");
        }

        /// <summary>
        /// V. Cam_W3_00 from its old pose (yaw 239.5, pitch 25.8, fov 62): a pose under the frame rule (with the margin, else the rule) that keeps
        /// every floor point it framed, where no one surface within 5 m takes more of the frame than before and all of them together not more
        /// either (a 32 x 18 ray grid, one ray of slack each). The turn alone first (yaw 8, pitch 6, fov +4); then moves of up to 0.3 m, the
        /// lens 0.15 m clear of solids and inside W3. No pose: the old pose back, NOT fixed.
        /// </summary>
        private static List<string> W3Pose()
        {
            var lines = new List<string>();
            Room w3 = RoomOf("W3");
            FixedCamera cam = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Cam_W3_00");
            if (w3 == null || cam == null) { lines.Add("no W3 or no Cam_W3_00"); return lines; }
            Vector3 pos0 = new Vector3(16.47f, 2.75f, 18.22f);
            Quaternion rot0 = new Quaternion(-0.11088075f, 0.84624577f, -0.19400048f, -0.48367074f);
            float fov0 = 62f;
            Vector3 e0 = rot0.eulerAngles;
            pos0 = cam.transform.parent != null ? cam.transform.parent.TransformPoint(pos0) : pos0; // the scene stores the local pose
            if (cam.transform.parent != null) rot0 = cam.transform.parent.rotation * rot0;
            e0 = rot0.eulerAngles;
            CameraZone[] zones = Object.FindObjectsByType<CameraZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var points = new List<Vector3>();
            Vector4 rc = w3.rect;
            Vector3 o = w3.transform.position;
            for (float x = rc.x + 0.3f; x <= rc.z - 0.3f; x += 0.25f)
                for (float z = rc.y + 0.3f; z <= rc.w - 0.3f; z += 0.25f)
                {
                    Vector3 p = o + new Vector3(x, 0f, z);
                    CameraZone best = zones.Where(zn => zn.fixedCamera != null && zn.Contains(p + Vector3.up)).OrderByDescending(zn => zn.priority).FirstOrDefault();
                    if (best != null && best.fixedCamera == cam) points.Add(p);
                }
            bool Framed(Vector3 pos, Quaternion rot, float fov, Vector3 p) => GlorifiedBody.Automation.CameraCoverage.InFrame(pos, rot, fov, p + Vector3.up * 1.6f, 0.05f)
                && GlorifiedBody.Automation.CameraCoverage.InFrame(pos, rot, fov, p + Vector3.up * 0.9f, 0f);
            int solid = 1 << LayerMask.NameToLayer("Default");
            float rule = GlorifiedBody.Editor.Demo.DemoRoom.LimitOf(w3, cam.name), limit = rule - Act1Cameras.FrameMargin;
            Dictionary<Collider, int> Shares(Vector3 pos, Quaternion rot, float fov, out int total)
            {
                var d = new Dictionary<Collider, int>();
                total = 0;
                float vt = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), ht = vt * GlorifiedBody.Automation.CameraCoverage.Aspect;
                for (int i = 0; i < 32; i++)
                    for (int j = 0; j < 18; j++)
                    {
                        Vector3 dir = rot * new Vector3(((i + 0.5f) / 32f * 2f - 1f) * ht, ((j + 0.5f) / 18f * 2f - 1f) * vt, 1f);
                        if (!Physics.Raycast(pos, dir.normalized, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        d[hit.collider] = d.TryGetValue(hit.collider, out int k) ? k + 1 : 1;
                        total++;
                    }
                return d;
            }
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            Physics.SyncTransforms();
            try
            {
                var framed0 = points.Where(p => Framed(pos0, rot0, fov0, p)).ToList();
                float fill0 = GlorifiedBody.Editor.Demo.DemoRoom.Fill("W3", pos0, rot0, fov0, solid);
                Dictionary<Collider, int> s0 = Shares(pos0, rot0, fov0, out int t0);
                lines.Add($"the old pose {pos0:F2} yaw {e0.y:0.0} pitch {e0.x:0.0} fov {fov0:0}: fill {fill0:P1}, {framed0.Count} of {points.Count} points framed, within 5 m {t0} of 576 rays; the most: " +
                          string.Join(", ", s0.OrderByDescending(kv => kv.Value).Take(4).Select(kv => $"{kv.Key.name} {kv.Value}")));
                bool Passes(Vector3 pos, Quaternion rot, float fov, float cap, out float fill)
                {
                    fill = 1f;
                    if (framed0.Any(p => !Framed(pos, rot, fov, p))) return false;
                    fill = GlorifiedBody.Editor.Demo.DemoRoom.Fill("W3", pos, rot, fov, solid);
                    if (fill >= cap) return false;
                    Dictionary<Collider, int> s1 = Shares(pos, rot, fov, out int t1);
                    if (t1 > t0) return false;
                    foreach (var kv in s1) if (kv.Value > (s0.TryGetValue(kv.Key, out int was) ? was : 0) + 1) return false;
                    return true;
                }
                (float score, Vector3 dp, float dy, float dx, float df, float fill) best = (float.MaxValue, Vector3.zero, 0, 0, 0, 0);
                var moves = new List<Vector3> { Vector3.zero };
                foreach (float mx in new[] { -0.3f, -0.15f, 0f, 0.15f, 0.3f })
                    foreach (float my in new[] { -0.3f, -0.15f, 0f, 0.15f })
                        foreach (float mz in new[] { -0.3f, -0.15f, 0f, 0.15f, 0.3f })
                        {
                            Vector3 m = new Vector3(mx, my, mz);
                            if (m == Vector3.zero || m.magnitude > 0.301f) continue;
                            Vector3 at = pos0 + m;
                            if (!w3.Contains(at) || Physics.CheckSphere(at, 0.15f, solid, QueryTriggerInteraction.Ignore)) continue;
                            moves.Add(m);
                        }
                var clock = System.Diagnostics.Stopwatch.StartNew();
                bool cut = false;
                foreach (float cap in new[] { limit, rule })
                {
                    if (best.score < float.MaxValue) break;
                    foreach (Vector3 m in moves)
                    {
                        if (clock.Elapsed.TotalSeconds > 900) { cut = true; break; }
                        float step = m == Vector3.zero ? 0.5f : 1f;
                        for (float df = 0f; df <= 4f; df += 1f)
                            for (float dy = -8f; dy <= 8f; dy += step)
                                for (float dx = -6f; dx <= 6f; dx += step)
                                {
                                    float score = Mathf.Abs(dy) + Mathf.Abs(dx) + df * 0.5f + m.magnitude * 20f;
                                    if (score >= best.score) continue;
                                    Quaternion rot = Quaternion.Euler(e0.x + dx, e0.y + dy, 0f);
                                    if (!Passes(pos0 + m, rot, fov0 + df, cap, out float fill)) continue;
                                    best = (score, m, dy, dx, df, fill);
                                }
                    }
                    if (best.score < float.MaxValue) lines.Add($"found under {(cap == limit ? "the rule with the margin" : "the rule only (not under the margin)")}");
                }
                if (best.score == float.MaxValue)
                {
                    cam.transform.SetPositionAndRotation(pos0, rot0);
                    cam.fieldOfView = fov0;
                    EditorUtility.SetDirty(cam);
                    EditorUtility.SetDirty(cam.transform);
                    lines.Add($"NOT fixed: no pose passes ({moves.Count} places{(cut ? ", the search CUT at 900 s" : "")}, yaw 8, pitch 6, fov +4); the old pose is back");
                }
                else
                {
                    cam.transform.SetPositionAndRotation(pos0 + best.dp, Quaternion.Euler(e0.x + best.dx, e0.y + best.dy, 0f));
                    cam.fieldOfView = fov0 + best.df;
                    EditorUtility.SetDirty(cam);
                    EditorUtility.SetDirty(cam.transform);
                    Dictionary<Collider, int> s2 = Shares(cam.transform.position, cam.transform.rotation, cam.fieldOfView, out int t2);
                    lines.Add($"moved {best.dp:F2}, yaw {best.dy:+0.0;-0.0;0}, pitch {best.dx:+0.0;-0.0;0}, fov {best.df:+0;-0;0}: fill {best.fill:P1}, within 5 m {t2} of 576 rays (was {t0}); the most: " +
                              string.Join(", ", s2.OrderByDescending(kv => kv.Value).Take(4).Select(kv => $"{kv.Key.name} {kv.Value}")));
                }
            }
            finally { GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); }
            Physics.SyncTransforms();
            string[] scan = RoomSight.Scan(cam, w3, Rooms()).Seen.Select(r => r.id).Distinct().OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
            lines.Add($"{cam.name} sees [{string.Join(",", cam.sees ?? new string[0])}] -> [{string.Join(",", scan)}]");
            cam.sees = scan;
            EditorUtility.SetDirty(cam);
            return lines;
        }

        /// <summary>One camera's frame to the T84 stills: -gbCam name, -gbTag before|after (Act1.unity).</summary>
        /// <summary>
        /// T84 (round 742): what the pixels of a still show. -gbCam one camera, -gbPx "x:y,..." (pixels of the 1280x720 still, y from
        /// the top). Each mesh within 12 m of the lens gets a mesh collider in memory, then each pixel ray names its first hits. It also
        /// lists the room faces of the camera's room with their mesh. Nothing is saved.
        /// </summary>
        public static void PixelProbe()
        {
            string camName = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbCam", "Cam_G22_00");
            string pxs = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbPx", "30:100,60:300,150:400,250:450,300:520,100:650,500:100");
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            FixedCamera fc = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == camName);
            if (fc == null) { Debug.LogError("[PixelProbe] no " + camName); return; }
            var go = new GameObject("[Probe]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
            cam.fieldOfView = fc.fieldOfView; cam.nearClipPlane = FixedCamera.NearClip; cam.farClipPlane = 200f; cam.aspect = 1280f / 720f;
            Vector3 eye = cam.transform.position;
            var owner = new Dictionary<Collider, MeshRenderer>();
            int noMesh = 0;
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || Vector3.Distance(mr.bounds.ClosestPoint(eye), eye) > 12f) continue;
                if (mf.sharedMesh == null) { noMesh++; Debug.Log($"[PixelProbe] no mesh: {PathOf(mf.transform)}"); continue; }
                var hit = new GameObject("[ProbeHit]");
                hit.transform.SetParent(mf.transform, false);
                var mc = hit.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                owner[mc] = mr;
            }
            Physics.SyncTransforms();
            Debug.Log($"[PixelProbe] {camName} at {eye:F2} fov {cam.fieldOfView:0}: {owner.Count} meshes within 12 m, {noMesh} with no mesh");
            Room room = fc.GetComponentInParent<Room>(true);
            if (room != null)
                foreach (GlorifiedBody.Rendering.RoomFace f in room.GetComponentsInChildren<GlorifiedBody.Rendering.RoomFace>(true))
                {
                    MeshFilter mf = f.GetComponent<MeshFilter>(); MeshRenderer mr = f.GetComponent<MeshRenderer>();
                    Mesh m = mf != null ? mf.sharedMesh : null;
                    Debug.Log($"[PixelProbe] face {f.name}: active {f.gameObject.activeInHierarchy}, renderer {(mr != null && mr.enabled)}, mesh {(m == null ? "none" : m.name + " " + m.vertexCount + " verts")}, bounds {(mr != null ? mr.bounds.min.ToString("F2") + ".." + mr.bounds.max.ToString("F2") : "-")}, material {(mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.name + " / " + mr.sharedMaterial.shader.name : "none")}");
                }
            foreach (string px in pxs.Split(','))
            {
                string[] xy = px.Split(':');
                float x = float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), y = float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture);
                Ray ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / 1280f, 1f - (y + 0.5f) / 720f, 0f));
                RaycastHit[] hits = Physics.RaycastAll(ray, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(4).ToArray();
                var sb = new StringBuilder($"[PixelProbe] pixel {px}:");
                if (hits.Length == 0) sb.Append(" nothing within 60 m");
                foreach (RaycastHit h in hits)
                {
                    if (owner.TryGetValue(h.collider, out MeshRenderer mr))
                        sb.Append($" | mesh {PathOf(mr.transform)} at {h.distance:F2} m {h.point:F2} (renderer {mr.enabled}, material {(mr.sharedMaterial != null ? mr.sharedMaterial.name : "none")}, front {Vector3.Dot(h.normal, ray.direction) < 0f})");
                    else
                        sb.Append($" | collider {PathOf(h.collider.transform)} {h.collider.GetType().Name} at {h.distance:F2} m");
                }
                Debug.Log(sb.ToString());
            }
        }

        public static void CamStill()
        {
            string name = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbCam", "Cam_W3_00"), tag = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbTag", "after");
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            // A name that ends in * takes every camera with that start (round 736: Cam_G10_*); a comma between names takes each.
            string[] names = name.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            FixedCamera[] cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => names.Any(nm => nm.EndsWith("*") ? c.name.StartsWith(nm.TrimEnd('*')) : c.name == nm)).OrderBy(c => c.name).ToArray();
            if (cams.Length == 0) { Debug.LogError("[Act1OldFailures] no " + name); return; }
            Directory.CreateDirectory(StillsFolder);
            foreach (FixedCamera cam in cams)
            {
                string file = Path.Combine(StillsFolder, $"{cam.name}_{tag}.png");
                Act1ArtPuzzleLock.Shot(file, cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                Debug.Log($"[Act1OldFailures] still {file}: {cam.transform.position:F2} yaw {cam.transform.eulerAngles.y:0.0} pitch {cam.transform.eulerAngles.x:0.0} fov {cam.fieldOfView:0}");
            }
        }

        /// <summary>The coda rooms (round 729): they stand on their own map floor and she comes to them by a cut.</summary>
        private static string[] Coda => Act1World.CodaRooms;

        private static bool Inside(Bounds b, Vector3 p) => p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y && p.z >= b.min.z && p.z <= b.max.z;

        private static Bounds RectBox(Room r) => new Bounds(r.transform.position + new Vector3((r.rect.x + r.rect.z) * 0.5f, (r.height - r.below) * 0.5f, (r.rect.y + r.rect.w) * 0.5f),
            new Vector3(r.rect.z - r.rect.x, r.height + r.below, r.rect.w - r.rect.y));

        /// <summary>
        /// A. The coda rooms out of the hospital plan (round 729, Bruno: "move the rooms away"): the room roots move along +x by
        /// Act1World.CodaOffset (their children follow), and the world points the components of the coda keep (the exits of the rooms,
        /// the choice point of R1) move with them. It stops before any move when a coda room has a neighbour or an exit outside the coda.
        /// </summary>
        private static List<string> CodaMove(bool dry, ref bool nav)
        {
            var lines = new List<string>();
            Room[] all = Rooms();
            Room[] coda = all.Where(r => Coda.Contains(r.id)).ToArray();
            if (coda.Length == 0) { lines.Add("no coda room in this scene"); return lines; }
            Room[] hospital = all.Where(r => !Coda.Contains(r.id)).ToArray();
            // The joins: a doorway to a hospital room would need a design choice.
            var joins = new List<string>();
            foreach (Room r in coda)
            {
                foreach (string n in r.neighbours ?? new string[0]) if (!Coda.Contains(n)) joins.Add($"{r.id} neighbour {n}");
                foreach (Room.Exit e in r.exits ?? new Room.Exit[0]) if (!Coda.Contains(e.to)) joins.Add($"{r.id} exit to {e.to} at {e.mouth:F2}");
            }
            foreach (Room r in hospital)
            {
                foreach (string n in r.neighbours ?? new string[0]) if (Coda.Contains(n)) joins.Add($"{r.id} neighbour {n}");
                foreach (Room.Exit e in r.exits ?? new Room.Exit[0]) if (Coda.Contains(e.to)) joins.Add($"{r.id} exit to {e.to} at {e.mouth:F2}");
            }
            lines.Add("joins to the hospital: " + (joins.Count == 0 ? "none" : string.Join("; ", joins)));
            // Where it stands now.
            Bounds codaBox = RectBox(coda[0]);
            foreach (Room r in coda)
            {
                codaBox.Encapsulate(RectBox(r));
                foreach (Renderer rd in r.GetComponentsInChildren<Renderer>(true)) codaBox.Encapsulate(rd.bounds);
                foreach (Collider c in r.GetComponentsInChildren<Collider>(true)) codaBox.Encapsulate(c.bounds);
            }
            Bounds hosp = RectBox(hospital[0]);
            foreach (Room r in hospital) hosp.Encapsulate(RectBox(r));
            lines.Add($"the coda {codaBox.min:F1}..{codaBox.max:F1}; the hospital rooms {hosp.min:F1}..{hosp.max:F1}");
            foreach (Room r in coda)
            {
                Bounds own = RectBox(r);
                string[] over = hospital.Where(h => RectBox(h).Intersects(own)).Select(h => h.id).ToArray();
                lines.Add($"{r.id} at {r.transform.position:F2} rect {r.rect}: in {(over.Length == 0 ? "no hospital room" : string.Join(",", over))}");
            }
            string[] underAll = hospital.Where(h => RectBox(h).Intersects(codaBox)).Select(h => h.id).ToArray();
            lines.Add("hospital rooms inside the coda box (the land too): " + (underAll.Length == 0 ? "none" : string.Join(",", underAll)));
            Vector3 shift = Act1World.CodaOffset;
            Bounds after = codaBox;
            after.center += shift;
            lines.Add($"the least shift along +x {hosp.max.x - codaBox.min.x:F1} m, along -z {codaBox.max.z - hosp.min.z:F1} m; Act1World.CodaOffset {shift}: the coda box then {after.min:F1}..{after.max:F1}");
            if (joins.Count > 0) { lines.Add("STOP: a join to the hospital; nothing moved"); return lines; }
            // A built scene (Act1World.Build moves the coda since round 729) or a patched one: the coda is out already, and a second move goes 100 m more.
            if (underAll.Length == 0 && !codaBox.Intersects(hosp)) { lines.Add("STOP: the coda is out of the hospital already (a built or patched scene); nothing moved"); return lines; }
            if (after.Intersects(hosp)) { lines.Add("STOP: Act1World.CodaOffset leaves the coda box in the hospital box; nothing moved"); return lines; }
            // A world point of the coda lies in one of its rooms (a local offset lies near zero, and the land box holds zero).
            Bounds[] roomBoxes = coda.Select(r => { Bounds b = RectBox(r); b.Expand(2f); return b; }).ToArray();
            bool InCoda(Vector3 p) => roomBoxes.Any(b => b.Contains(p));
            // The points of the coda's scripts in plan metres (the R1 choice: the back door at 67.6, 0, 21 since the move down of round
            // 295): to world metres first, then they move with the rest.
            int planPoints = 0;
            foreach (Room r in coda)
                foreach (ScriptedSequence sq in r.GetComponentsInChildren<ScriptedSequence>(true))
                    foreach (ScriptStep st in sq.steps)
                        if (st.point != Vector3.zero && !InCoda(st.point) && InCoda(st.point + GlorifiedBody.Editor.Demo.DemoWorld.Floor1Offset))
                        {
                            lines.Add($"{PathOf(sq.transform)} step {st.kind}: the point {st.point:F2} in plan metres, now {st.point + GlorifiedBody.Editor.Demo.DemoWorld.Floor1Offset:F2}");
                            if (!dry) { st.point += GlorifiedBody.Editor.Demo.DemoWorld.Floor1Offset; EditorUtility.SetDirty(sq); }
                            planPoints++;
                        }
            lines.Add($"plan points in the coda scripts: {planPoints}");
            // The world points of the components of the coda (not the transforms: the roots carry them).
            int points = 0;
            var kinds = new Dictionary<string, int>();
            foreach (Room r in coda)
                foreach (Component c in r.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || !(c is MonoBehaviour) || c.GetType().Namespace == null || !c.GetType().Namespace.StartsWith("GlorifiedBody")) continue;
                    var so = new SerializedObject(c);
                    SerializedProperty it = so.GetIterator();
                    bool changed = false;
                    while (it.Next(true))
                    {
                        if (it.propertyType == SerializedPropertyType.Vector3 && InCoda(it.vector3Value))
                        {
                            string key = c.GetType().Name + "." + it.propertyPath.Split('.')[0];
                            kinds[key] = kinds.TryGetValue(key, out int k) ? k + 1 : 1;
                            if (!dry) { it.vector3Value += shift; changed = true; }
                            points++;
                        }
                    }
                    if (changed) so.ApplyModifiedPropertiesWithoutUndo();
                }
            lines.Add($"world points in the coda components: {points}");
            foreach (var k in kinds.OrderBy(k => k.Key)) lines.Add($"  {k.Key} {k.Value}");
            // The points of the other components that fall in the coda box (told, not moved).
            var outside = new List<string>();
            foreach (Component c in Object.FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c == null || !(c is MonoBehaviour) || c is Room) continue;
                if (coda.Any(r => c.transform.IsChildOf(r.transform))) continue;
                var so = new SerializedObject(c);
                SerializedProperty it = so.GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.Vector3 && InCoda(it.vector3Value) && !hospital.Any(h => RectBox(h).Contains(it.vector3Value)))
                        outside.Add($"{PathOf(c.transform)} {c.GetType().Name}.{it.propertyPath} {it.vector3Value:F2}");
            }
            lines.Add($"points of other components in the coda box and in no hospital room: {outside.Count}");
            foreach (string o in outside.Take(30)) lines.Add("  " + o);
            // The things outside the coda roots that stand in the coda box and in no hospital room (told, not moved).
            var strays = new List<string>();
            foreach (Renderer rd in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (coda.Any(r => rd.transform.IsChildOf(r.transform))) continue;
                if (InCoda(rd.bounds.center) && !hospital.Any(h => RectBox(h).Contains(rd.bounds.center))) strays.Add(PathOf(rd.transform));
            }
            lines.Add($"renderers outside the coda roots in the coda box and in no hospital room: {strays.Count}");
            foreach (string o in strays.Take(30)) lines.Add("  " + o);
            if (dry) { lines.Add("dry: nothing moved"); return lines; }
            foreach (Room r in coda)
            {
                r.transform.position += shift;
                EditorUtility.SetDirty(r.transform);
            }
            Physics.SyncTransforms();
            foreach (Room r in coda)
            {
                Bounds own = RectBox(r);
                string[] over = hospital.Where(h => RectBox(h).Intersects(own)).Select(h => h.id).ToArray();
                lines.Add($"moved {r.id} to {r.transform.position:F2}: in {(over.Length == 0 ? "no hospital room" : string.Join(",", over))}");
            }
            nav = true;
            return lines;
        }

        // ── The stills ──────────────────────────────────────────────

        /// <summary>The sleeve of L49 close (and from the U1 cameras that show it), and the lectern from every G4 camera. -gbTag before|after.</summary>
        public static void Stills()
        {
            string tag = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbTag", "after");
            Directory.CreateDirectory(StillsFolder);
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            int n = 0;
            Transform memo = Rooms().FirstOrDefault(r => r.id == "U1")?.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Act1Round673.Minutes);
            if (memo != null)
            {
                Renderer[] rs = memo.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                Room u1 = memo.GetComponentInParent<Room>(true);
                Vector3 face = new Vector3(u1.Centre.x - b.center.x, 0f, u1.Centre.z - b.center.z).normalized;
                Vector3 eye = b.center + face * 0.45f + Vector3.up * 0.45f;
                Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"l49_sleeve_close_{tag}.png"), eye, Quaternion.LookRotation(b.center - eye), 45f);
                n++;
                foreach (FixedCamera cam in u1.GetComponentsInChildren<FixedCamera>(true))
                {
                    Vector3 to = b.center - cam.transform.position;
                    if (Vector3.Angle(cam.transform.forward, to) > cam.fieldOfView * 0.6f || to.magnitude > 9f) continue;
                    if (Physics.Raycast(cam.transform.position, to.normalized, to.magnitude - 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"l49_sleeve_{cam.name}_{tag}.png"), cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    n++;
                }
            }
            Room g4 = Rooms().FirstOrDefault(r => r.id == "G4");
            if (g4 != null)
                foreach (FixedCamera cam in g4.GetComponentsInChildren<FixedCamera>(true))
                {
                    Act1ArtPuzzleLock.Shot(Path.Combine(StillsFolder, $"g4_lectern_{cam.name}_{tag}.png"), cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    n++;
                }
            Debug.Log($"[Act1OldFailures] {n} stills ({tag}) in {StillsFolder}");
        }
    }
}
#endif
