#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 673 (Bruno, 2026-12-09, CANON) and round 675 (CANON: the frosted port), in the build (Act1World, after Act1Round647.World)
    /// and on the saved scenes with no rebuild:
    /// - W16, the cold room (DEMO_PLAN §10.5c, item 9). Bay 2, the hatch bay of the centre machine, is a closed tank: a steel front with a
    ///   frosted port (round 675), and the hybrid stands on a slab of ice behind it. The front is her asleepLook: her wake hides it.
    ///   A close-up camera looks up through the port at her (Cam_W16_closeup, its zone on the apron in front of the tank). It is off in
    ///   combat (notInCombat, as the low cameras of G5, round 399) and off for good from her wake (offAfterFlag = ColdTrap.HybridAwakeFlag,
    ///   raised by Sleeper.wakeFlag): notInCombat alone gives it back when the fight ends.
    ///   Low cameras (Cam_W16_low_k) near the floor look up along the ring at the monster, in the sectors next to the hatch and the sector
    ///   of the vent valve. They stay on in the fight. All of them look the same way round as the eight ring cameras (round 294, the 180
    ///   rule). The poses come from a search: the lens clear, the frame rule, the floor of their zones in frame (CameraCoverage.Sees), and
    ///   no cut that flips her screen direction (ScreenDirection). Their zones: 0.5 m cells over the ring cells (priority 5 and 4).
    /// - U1, sector C (DEMO_PLAN §8, "The disappointments room"): a site desk (the stock plain_desk) beside the empty rack, and on it L48
    ///   (the register of transfers of the cold room, a binder) and L49 (S.A.'s memo to the executive office, a page in a plastic sleeve).
    ///   Their words come from the rows L48 and L49 of §8 only (DemoPlan.Log; the final words, round 678): a change of the words needs an
    ///   edit of §8 and this patch again.
    /// The number and the places of the low cameras are PROPOSED (§10.5c, item 9).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round673.Patch (safe to run again).
    /// Stills: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round673.Stills (renders/game/act1_slice/r673_cold_room/).
    /// </summary>
    public static class Act1Round673
    {
        public const string RoomId = "W16", SiteRoom = "U1";
        public const string CloseUp = "Cam_W16_closeup", LowPrefix = "Cam_W16_low_", CloseUpZone = "Zone_W16_closeup_", LowZone = "Zone_W16_low";
        public const string Front = "Bay2_Tank_Front", Ice = "Bay2_Ice";
        public const string Register = "L48_Cold_Register", Minutes = "L49_Unit_One_Review", Desk = "Look_U1_Site_Desk";
        public const int CloseUpPriority = 5, LowPriority = 4;
        /// <summary>The frosted port (m), the opening of the bay between the posts of its frame (half, m), and the cell of the zones (m).</summary>
        public const float PortW = 0.52f, PortH = 0.76f, OpeningHalf = 0.75f, Cell = 0.5f;
        public static readonly List<string> Log = new List<string>();

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Apply();
                Debug.Log($"[Act1Round673] {scene.name}:\n  " + string.Join("\n  ", Log));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build (Act1World.Build, after Act1Round647.World).</summary>
        public static void World(GameObject world)
        {
            Apply();
            foreach (string line in Log) Debug.Log("[Act1Round673] " + line);
        }

        public static void Apply()
        {
            Log.Clear();
            Room w16 = RoomOf(RoomId);
            if (w16 != null) ColdRoom(w16); else Log.Add("no " + RoomId);
            Room u1 = RoomOf(SiteRoom);
            Log.Add(u1 != null ? SiteDesk(u1) : "no " + SiteRoom + " (the ward slice)");
        }

        private static IEnumerable<T> All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        public static Room RoomOf(string id) => All<Room>().FirstOrDefault(r => r.id == id);
        private static Transform Find(Component root, string name) => root == null ? null : root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        private static Vector3 Level(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;
        private static int Solid => 1 << LayerMask.NameToLayer("Default");

        // ── W16: the tank front, the ice, the cameras ─────────────────

        /// <summary>The geometry of bay 2 in the open scene.</summary>
        private sealed class Bay
        {
            public Room Room;
            public Transform Machine, Hybrid, Hatch;
            public Vector3 Centre;      // the machine's axis on the room's floor
            public Vector3 N, Side;     // out of the bay, and across it
            public Vector3 Plane;       // the hatch plane, the middle of the opening
            public float FloorY, BayFloor, BayTop, HatchAngle;
            public Vector3 Face, Chest; // her face and her chest
        }

        private static Bay BayOf(Room w16)
        {
            Transform machine = Find(w16, "Cryo_Machine"), hybrid = Find(w16, "Cryo_Hybrid");
            Transform hatch = machine != null ? machine.Find("Hatch") : null;
            if (machine == null || hybrid == null || hatch == null) return null;
            var b = new Bay { Room = w16, Machine = machine, Hybrid = hybrid, Hatch = hatch, FloorY = w16.BaseY };
            b.Centre = new Vector3(machine.position.x, w16.BaseY, machine.position.z);
            b.N = Level(hatch.forward);
            b.Side = Vector3.Cross(Vector3.up, b.N);
            b.Plane = hatch.position;
            b.BayFloor = machine.position.y + Act1Details.BayY0;
            b.BayTop = machine.position.y + Act1Details.BayY1;
            b.HatchAngle = AngleOf(b.Centre, b.Plane);
            Bounds hb = Act1Audit.Bounds(hybrid.gameObject);
            float h = hb.size.y;
            Animator an = hybrid.GetComponentInChildren<Animator>();
            Transform head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 mid = new Vector3(hb.center.x, 0f, hb.center.z);
            b.Face = head != null ? head.position : mid + Vector3.up * (hb.min.y + 0.9f * h);
            b.Face = new Vector3(mid.x, Mathf.Clamp(b.Face.y, hb.min.y + 0.75f * h, hb.max.y - 0.05f), mid.z) + b.N * 0.08f;
            b.Chest = mid + Vector3.up * (hb.min.y + 0.66f * h) + b.N * 0.08f;
            return b;
        }

        private static float AngleOf(Vector3 centre, Vector3 p) => Mathf.Repeat(Mathf.Atan2(p.z - centre.z, p.x - centre.x) * Mathf.Rad2Deg, 360f);
        private static Vector3 Ring(Bay b, float angle, float radius, float y) { float a = angle * Mathf.Deg2Rad; return new Vector3(b.Centre.x + radius * Mathf.Cos(a), b.FloorY + y, b.Centre.z + radius * Mathf.Sin(a)); }

        private static void ColdRoom(Room w16)
        {
            Bay b = BayOf(w16);
            if (b == null) { Log.Add("W16: no Cryo_Machine, Cryo_Hybrid or Hatch"); return; }
            // Safe to run again: the pieces of an earlier run go.
            foreach (Transform t in w16.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == Front || t.name == Ice || t.name.StartsWith(CloseUp) || t.name.StartsWith(LowPrefix) || t.name.StartsWith(CloseUpZone) || t.name.StartsWith(LowZone)
                    || t.name == "ShotPoint_" + CloseUp || t.name.StartsWith("ShotPoint_" + LowPrefix)).ToList())
                if (t != null) Object.DestroyImmediate(t.gameObject);
            Physics.SyncTransforms();
            Log.Add($"W16: the machine at {b.Centre:F2}, the hatch at {b.HatchAngle:0.0}°, the bay floor {b.BayFloor - b.FloorY:0.00} m up, her face {b.Face:F2}");

            int proxies = CameraCoverage.MakeSightProxies();
            try
            {
                Transform camRoot = w16.transform.Find("[Cameras]") ?? w16.transform;
                List<CameraZone> zones = w16.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera != null).ToList();
                CameraZone entry = zones.FirstOrDefault(z => z.name == "Zone_W16_entry");
                List<Vector3> floor = Floor(b, entry, zones);
                Log.Add($"W16: {proxies} sight proxies, {floor.Count} floor cells of the ring under a ring camera");

                // The close-up through the port.
                var used = new HashSet<Vector2Int>();
                Pose close = CloseUpPose(b, floor, zones, out List<Vector3> closeCells, out Vector3 port, out bool closeExempt, out string closeWhy);
                Log.Add("W16 close-up: " + closeWhy);
                FixedCamera closeCam = MenuLoopSetup.EnsureFixedCamera(camRoot.gameObject, CloseUp, close.position, close.position + close.rotation * Vector3.forward, close.fov);
                closeCam.transform.rotation = close.rotation;
                closeCam.notInCombat = true;
                closeCam.offAfterFlag = ColdTrap.HybridAwakeFlag;
                EditorUtility.SetDirty(closeCam);
                Act1Cameras.ShotPointFor(closeCam, w16.gameObject);
                int i = 0;
                foreach (Vector3 c in closeCells) { CellZone(camRoot.gameObject, $"{CloseUpZone}{i++}", c, closeCam, CloseUpPriority); used.Add(Key(c)); }
                zones = w16.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera != null).ToList();

                // The low cameras: the sectors on both sides of the hatch, and the sector of the vent valve.
                const float span = 45f;
                int hatchSector = Sector(b.HatchAngle);
                Transform valve = Find(w16, "Vent_Valve");
                int valveSector = Sector(valve != null ? AngleOf(b.Centre, valve.position) : Act1Details.ValveAngle);
                var lows = new List<FixedCamera>();
                foreach (int k in new[] { (hatchSector + 7) % 8, (hatchSector + 1) % 8, valveSector }.Distinct())
                {
                    Pose low = LowPose(b, k, span, floor.Where(c => !used.Contains(Key(c))).ToList(), zones, out List<Vector3> cells, out string why);
                    Log.Add($"W16 low camera of sector {k}: {why}");
                    if (cells.Count == 0) continue;
                    string name = LowPrefix + k;
                    FixedCamera cam = MenuLoopSetup.EnsureFixedCamera(camRoot.gameObject, name, low.position, low.position + low.rotation * Vector3.forward, low.fov);
                    cam.transform.rotation = low.rotation;
                    EditorUtility.SetDirty(cam);
                    Act1Cameras.ShotPointFor(cam, w16.gameObject);
                    int j = 0;
                    foreach (Vector3 c in cells) { CellZone(camRoot.gameObject, $"{LowZone}{k}_{j++}", c, cam, LowPriority); used.Add(Key(c)); }
                    lows.Add(cam);
                    zones = w16.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera != null).ToList();
                }

                // The 180 rule on the whole room: a new cell whose cut flips her screen direction goes, until none does.
                Physics.SyncTransforms();
                for (int pass = 0; pass < 10; pass++)
                {
                    zones = w16.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera != null).ToList();
                    var drop = new HashSet<CameraZone>();
                    int flips = 0;
                    foreach (ScreenDirection.Cut cut in ScreenDirection.Cuts(new[] { w16 }, zones, Solid))
                    {
                        if (!ScreenDirection.Flips(cut)) continue;
                        bool fromNew = Ours(cut.from) && !(closeExempt && cut.from.fixedCamera == closeCam), toNew = Ours(cut.to) && !(closeExempt && cut.to.fixedCamera == closeCam);
                        if (!fromNew && !toNew) continue;
                        flips++;
                        CameraZone gone = fromNew && toNew ? (cut.from.priority < cut.to.priority ? cut.from : cut.to) : fromNew ? cut.from : cut.to;
                        drop.Add(gone);
                    }
                    Log.Add($"W16 the 180 rule, pass {pass}: {flips} flips at a new cell, {drop.Count} cells go");
                    if (drop.Count == 0) break;
                    foreach (CameraZone z in drop) Object.DestroyImmediate(z.gameObject);
                    Physics.SyncTransforms();
                }
                zones = w16.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera != null).ToList();
                int closeLeft = zones.Count(z => z.fixedCamera == closeCam);
                Log.Add($"W16 cells kept: the close-up {closeLeft}, " + string.Join(", ", lows.Select(x => $"{x.cameraName} {zones.Count(z => z.fixedCamera == x)}")));
                foreach (FixedCamera c in lows.Where(x => zones.All(z => z.fixedCamera != x)).ToList())
                {
                    Log.Add($"W16: {c.cameraName} lost every cell to the 180 rule: it goes");
                    Transform shot = w16.transform.Find("ShotPoint_" + c.cameraName);
                    if (shot != null) Object.DestroyImmediate(shot.gameObject);
                    Object.DestroyImmediate(c.gameObject);
                }

                // The tank front with the frosted port, and the ice under her (round 675).
                TankFront(b, port);
            }
            finally { CameraCoverage.DropSightProxies(); }
        }

        private static bool Ours(CameraZone z) => z != null && (z.name.StartsWith(CloseUpZone) || z.name.StartsWith(LowZone));
        private static int Sector(float angle) => Mathf.FloorToInt(Mathf.Repeat(angle - Act1Cameras.RoundOffset, 360f) / 45f) % 8;
        private static Vector2Int Key(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x * 4f), Mathf.RoundToInt(p.z * 4f));

        private static void CellZone(GameObject root, string name, Vector3 p, FixedCamera cam, int priority) =>
            MenuLoopSetup.EnsureCameraZone(root, name, new Vector3(p.x, p.y + 1.5f, p.z), new Vector3(Cell, 3f, Cell), cam, priority);

        /// <summary>The floor cells of the ring (0.5 m, on the lattice of the ring cameras' cells): she can stand there, a ring camera has it, the entry does not.</summary>
        private static List<Vector3> Floor(Bay b, CameraZone entry, List<CameraZone> zones)
        {
            var cells = new List<Vector3>();
            Vector4 r = b.Room.rect;
            Vector3 o = b.Room.transform.position;
            for (float x = r.x + Cell * 0.5f; x < r.z; x += Cell)
                for (float z = r.y + Cell * 0.5f; z < r.w; z += Cell)
                {
                    var p = new Vector3(o.x + x, b.FloorY, o.z + z);
                    float rad = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(b.Centre.x, b.Centre.z));
                    if (rad < 1.95f || rad > Act1Details.ColdRadius - 0.3f) continue;
                    if (entry != null && entry.Contains(p + Vector3.up)) continue;
                    CameraZone at = ScreenDirection.ZoneAt(zones, p + Vector3.up);
                    if (at == null || at.priority >= LowPriority) continue;
                    if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(CameraCoverage.PlayerRadius, 0.8f, CameraCoverage.PlayerRadius), Quaternion.identity, Solid, QueryTriggerInteraction.Ignore)) continue;
                    if (!ScreenDirection.Ground(p, Solid)) continue;
                    cells.Add(p);
                }
            return cells;
        }

        private struct Pose { public Vector3 position; public Quaternion rotation; public float fov; }

        /// <summary>The cuts from these cells to the cells round them (another camera's zone) that flip her screen direction.</summary>
        private static int Flips(Vector3 pos, Quaternion rot, List<Vector3> cells, List<CameraZone> zones)
        {
            var mine = new HashSet<Vector2Int>(cells.Select(Key));
            int n = 0;
            foreach (Vector3 p in cells)
                foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    Vector3 q = p + d * Cell;
                    if (mine.Contains(Key(q)) || !ScreenDirection.Ground(q, Solid)) continue;
                    if (Physics.Linecast(p + Vector3.up * 0.5f, q + Vector3.up * 0.5f, Solid, QueryTriggerInteraction.Ignore)) continue;
                    CameraZone z = ScreenDirection.ZoneAt(zones, q + Vector3.up);
                    if (z == null) continue;
                    if (ScreenDirection.Flips(pos, rot, z.fixedCamera.transform.position, z.fixedCamera.transform.rotation, (p + q) * 0.5f, d)) n++;
                }
            return n;
        }

        /// <summary>The frame rule (round 300): the lens clear, and no near thing over the limit of the camera (the shots of round 673 are
        /// foreground shots, DemoRoom.ForegroundShots: the machine and the monster are the point of them).</summary>
        /// <summary>
        /// The cells of a pose that keep the 180 rule with the cameras round them: a cell whose cut to a cell of another zone flips her
        /// screen direction goes, then the cells that this bares, until none flips (ScreenDirection.Flips, the rule of the whole level).
        /// </summary>
        private static List<Vector3> Erode(Vector3 pos, Quaternion rot, List<Vector3> cells, List<CameraZone> zones)
        {
            var kept = new List<Vector3>(cells);
            for (int pass = 0; pass < 12 && kept.Count > 0; pass++)
            {
                var mine = new HashSet<Vector2Int>(kept.Select(Key));
                var gone = new HashSet<Vector2Int>();
                foreach (Vector3 p in kept)
                    foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    {
                        Vector3 q = p + d * Cell;
                        if (mine.Contains(Key(q)) || !ScreenDirection.Ground(q, Solid)) continue;
                        if (Physics.Linecast(p + Vector3.up * 0.5f, q + Vector3.up * 0.5f, Solid, QueryTriggerInteraction.Ignore)) continue;
                        CameraZone z = ScreenDirection.ZoneAt(zones, q + Vector3.up);
                        if (z == null) continue;
                        if (ScreenDirection.Flips(pos, rot, z.fixedCamera.transform.position, z.fixedCamera.transform.rotation, (p + q) * 0.5f, d)) gone.Add(Key(p));
                    }
                if (gone.Count == 0) break;
                kept.RemoveAll(p => gone.Contains(Key(p)));
            }
            return kept;
        }

        /// <summary>The flipping cuts of a pose's cells, by the camera on the other side, the walk and the cell's angle round the ring (the log).</summary>
        private static string Breakdown(Bay b, Vector3 pos, Quaternion rot, List<Vector3> cells, List<CameraZone> zones)
        {
            var mine = new HashSet<Vector2Int>(cells.Select(Key));
            var by = new Dictionary<string, int>();
            int edges = 0;
            foreach (Vector3 p in cells)
                foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    Vector3 q = p + d * Cell;
                    if (mine.Contains(Key(q)) || !ScreenDirection.Ground(q, Solid)) continue;
                    if (Physics.Linecast(p + Vector3.up * 0.5f, q + Vector3.up * 0.5f, Solid, QueryTriggerInteraction.Ignore)) continue;
                    CameraZone z = ScreenDirection.ZoneAt(zones, q + Vector3.up);
                    if (z == null) continue;
                    edges++;
                    if (!ScreenDirection.Flips(pos, rot, z.fixedCamera.transform.position, z.fixedCamera.transform.rotation, (p + q) * 0.5f, d)) continue;
                    Vector2 sa = ScreenDirection.OnScreen(pos, rot, (p + q) * 0.5f, d), sb = ScreenDirection.OnScreen(z.fixedCamera.transform.position, z.fixedCamera.transform.rotation, (p + q) * 0.5f, d);
                    string key = $"{z.fixedCamera.cameraName} walk {d} at {AngleOf(b.Centre, p):0}° ({sa.x:0.00}/{sb.x:0.00})";
                    by[key] = by.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            return $"{cells.Count} cells, {edges} edges, flips: " + string.Join("; ", by.OrderByDescending(kv => kv.Value).Take(12).Select(kv => $"{kv.Key} x{kv.Value}"));
        }

        private static bool Clean(string name, Vector3 pos, Quaternion rot, float fov, out float fill)
        {
            fill = 1f;
            if (!CameraCoverage.LensClear(pos, rot, fov, RoomSight.SolidMask(), DemoRoom.DoorLeaf)) return false;
            fill = DemoRoom.Fill(RoomId, pos, rot, fov, Solid);
            return fill < DemoRoom.LimitOf(RoomId, name);
        }

        /// <summary>
        /// The close-up (Bruno, 2026-12-09: "Yes, move them"): a real close-up of the frosted port. The lens stands 0.8 to 1.6 m in front of
        /// the port, over her head (1.9 to 2.5 m up), and looks straight at the port: the port and its rim fill 55 to 85 % of the frame
        /// height. The port sits where the line from the lens to her face crosses the hatch plane (round 675). Its cells: the floor under and
        /// near the lens (under CameraCoverage.GameRoomNear, 1.2 m: Lucy beside the lens is out of frame, the coverage rule's own case), but
        /// not where Lucy would stand between the lens and the port. The 180 rule: the cells of a flipping cut go (Erode); a pose needs 2
        /// cells after that. With no such pose, the best pose keeps its cells and the log says EXEMPT (the 180 rule of this camera only).
        /// </summary>
        private static Pose CloseUpPose(Bay b, List<Vector3> floor, List<CameraZone> zones, out List<Vector3> cells, out Vector3 port, out bool exempt, out string why)
        {
            Pose best = default; cells = new List<Vector3>(); port = b.Plane; why = "no pose"; exempt = false;
            Pose loose = default; List<Vector3> looseCells = null; Vector3 loosePort = b.Plane; string looseWhy = "";
            float bestScore = float.MinValue, looseScore = float.MinValue;
            int tried = 0, clean = 0, nRing = 0, nCross = 0, nPort = 0, nShare = 0, nBlock = 0, nLens = 0, nCells = 0, nErode = 0;
            Vector3 face0 = new Vector3(b.Face.x, 0f, b.Face.z);
            float depth = Vector3.Dot(face0 - new Vector3(b.Plane.x, 0f, b.Plane.z), b.N); // her face behind the plane (negative)
            Vector3 onPlane = face0 - b.N * depth;                                              // the plane in front of her face
            const float rimH = PortH + 0.12f;                                                    // the port and its rim
            foreach (float theta in new[] { 0f, 10f, -10f, 20f, -20f, 30f, -30f })
                foreach (float d in new[] { 1.2f, 1.0f, 1.4f, 0.8f, 1.6f })    // from the hatch plane
                    foreach (float h in new[] { 2.1f, 2.3f, 1.9f, 2.5f })      // over the room's floor
                        foreach (float fov in new[] { 44f, 50f, 38f, 56f })
                        {
                            tried++;
                            Vector3 dir = Quaternion.AngleAxis(theta, Vector3.up) * b.N;
                            Vector3 pos = onPlane + dir * (d / Mathf.Max(0.3f, Vector3.Dot(dir, b.N)));
                            pos.y = b.FloorY + h;
                            float rad = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(b.Centre.x, b.Centre.z));
                            if (rad > Act1Details.ColdRadius - 0.5f) { nRing++; continue; }
                            if (!Cross(b, pos, b.Face, out Vector3 xf) || !Cross(b, pos, b.Chest, out Vector3 xc)) { nCross++; continue; }
                            Vector3 pc = xf * 0.6f + xc * 0.4f;
                            float lat = Vector3.Dot(pc - b.Plane, b.Side);
                            if (Mathf.Abs(lat) > OpeningHalf - PortW * 0.5f - 0.02f) { nPort++; continue; }
                            if (pc.y - PortH * 0.5f < b.BayFloor + 0.2f || pc.y + PortH * 0.5f > b.BayTop - 0.15f) { nPort++; continue; }
                            if (!InPort(b, pc, xf, 0.08f) || !InPort(b, pc, xc, 0.08f)) { nPort++; continue; }
                            Vector3 toPort = pc - pos;
                            float share = rimH / (2f * toPort.magnitude * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
                            if (share < 0.55f || share > 0.85f) { nShare++; continue; }
                            Quaternion rot = Quaternion.LookRotation(toPort);
                            if (Blocked(b, pos, pc)) { nBlock++; continue; }
                            if (!Clean(CloseUp, pos, rot, fov, out float fill)) { nLens++; continue; }
                            clean++;
                            // Her cells: near the lens (out of frame), never between the lens and the port (she would hide it).
                            List<Vector3> near = floor.Where(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(pos.x, pos.z)) < CameraCoverage.GameRoomNear - 0.05f
                                && !Hides(p, pos, pc)).ToList();
                            if (near.Count < 2) { nCells++; continue; }
                            List<Vector3> kept = Erode(pos, rot, near, zones);
                            float shape = 20f * (1f - Mathf.Abs(share - 0.7f)) - 0.1f * Mathf.Abs(theta);
                            string line = $"theta {theta:0}°, {d:0.0} m from the plane, lens {h:0.00} m up, fov {fov:0}, the port and its rim {share:P0} of the frame height, fill {fill:P0}";
                            float ls = near.Count + shape;
                            if (ls > looseScore) { looseScore = ls; loose = new Pose { position = pos, rotation = rot, fov = fov }; looseCells = near; loosePort = pc; looseWhy = line + $", {near.Count} cells by the lens, {Flips(pos, rot, near, zones)} flips (EXEMPT from the 180 rule)"; }
                            if (kept.Count < 2) { nErode++; continue; }
                            int flips = Flips(pos, rot, kept, zones);
                            float score = kept.Count - 10f * flips + shape;
                            if (score <= bestScore) continue;
                            bestScore = score;
                            best = new Pose { position = pos, rotation = rot, fov = fov };
                            cells = kept; port = pc;
                            why = line + $", {kept.Count} cells kept of {near.Count} by the lens (the 180 rule), {flips} flips";
                        }
            string count = $"{tried} poses, {clean} clean (out: ring {nRing}, cross {nCross}, port {nPort}, share {nShare}, blocked {nBlock}, lens {nLens}, cells {nCells}, the 180 rule {nErode}); ";
            if (bestScore > float.MinValue) { why = count + why; return best; }
            if (looseCells != null)
            {
                exempt = true; cells = looseCells; port = loosePort;
                why = count + looseWhy;
                return loose;
            }
            Vector3 fp = b.Plane + b.N * 1.2f; fp.y = b.FloorY + 2.1f;
            port = new Vector3(b.Plane.x, (b.Face.y + b.Chest.y) * 0.5f, b.Plane.z);
            why = count + "NO POSE MET THE RULES";
            return new Pose { position = fp, rotation = Quaternion.LookRotation(port - fp), fov = 44f };
        }

        /// <summary>Lucy (0.3 m wide each side, 1.85 m tall) on this cell stands in the line from the lens to the port.</summary>
        private static bool Hides(Vector3 cell, Vector3 lens, Vector3 port)
        {
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                Vector3 q = Vector3.Lerp(lens, port, t);
                if (q.y - cell.y > 1.85f) continue;
                if (Vector2.Distance(new Vector2(q.x, q.z), new Vector2(cell.x, cell.z)) < 0.35f) return true;
            }
            return false;
        }

        /// <summary>Where the line from the lens to a point crosses the hatch plane.</summary>
        private static bool Cross(Bay b, Vector3 from, Vector3 to, out Vector3 x)
        {
            Vector3 d = to - from;
            float den = Vector3.Dot(d, b.N);
            x = Vector3.zero;
            if (den > -1e-3f) return false;
            float t = Vector3.Dot(b.Plane - from, b.N) / den;
            if (t <= 0f || t >= 1f) return false;
            x = from + d * t;
            return true;
        }

        private static bool InPort(Bay b, Vector3 portCentre, Vector3 x, float margin)
        {
            Vector3 o = x - portCentre;
            return Mathf.Abs(Vector3.Dot(o, b.Side)) <= PortW * 0.5f - margin && Mathf.Abs(o.y) <= PortH * 0.5f - margin;
        }

        /// <summary>A solid between the lens and the port, outside the machine (the machine's own solids hold the bay and its apron).</summary>
        private static bool Blocked(Bay b, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            foreach (RaycastHit hit in Physics.RaycastAll(from, d.normalized, d.magnitude - 0.05f, RoomSight.SolidMask(), QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(b.Machine)) continue;
                if (hit.collider.GetComponentInParent<Sleeper>() != null) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// A low camera of a ring sector (Act1Cameras.Round: sector k from RoundOffset + 45 k): near the floor, behind the start of its sector,
        /// looking along the ring the same way round as the ring cameras, and up (the monster over her). Its cells: the sector's free cells in frame.
        /// </summary>
        private static Pose LowPose(Bay b, int k, float span, List<Vector3> free, List<CameraZone> zones, out List<Vector3> cells, out string why)
        {
            Pose best = default; cells = new List<Vector3>(); why = "no pose";
            float a0 = Act1Cameras.RoundOffset + span * k, bestScore = float.MinValue;
            List<Vector3> sector = free.Where(p => Sector(AngleOf(b.Centre, p)) == k).ToList();
            int tried = 0, clean = 0, nPitch = 0, nLens = 0, nFill = 0, nCells = 0;
            float minFill = 9f;
            // Bruno, 2026-12-09: closer to where she fights, tilted less, the monster big in the frame. The lens on the ring (2.6 to 4.4 m
            // out), low (0.35 to 0.6 m), behind the start of its sector; the aim 1.2 to 1.6 m up, half way along the ring; pitch 9 to 16°.
            foreach (float back in new[] { 4f, 8f, 12f, 0f, 16f })
                foreach (float rad in new[] { 3.4f, 3.0f, 3.8f, 4.4f, 2.6f })
                    foreach (float h in new[] { 0.45f, 0.6f, 0.35f })
                        foreach (float ahead in new[] { 0.6f, 0.8f, 1.0f })
                            foreach (float lookY in new[] { 1.4f, 1.2f, 1.6f })
                            {
                                tried++;
                                Vector3 pos = Ring(b, a0 - back, rad, h), at = Ring(b, a0 + span * ahead, 3.7f, lookY);
                                Quaternion rot = Quaternion.LookRotation(at - pos);
                                float pitch = -Mathf.DeltaAngle(0f, rot.eulerAngles.x);
                                if (pitch < 9f || pitch > 16f) { nPitch++; continue; } // it looks up, a little
                                const float fov = 62f;
                                if (!Clean(LowPrefix + k, pos, rot, fov, out float fill)) { if (fill >= 1f) nLens++; else { nFill++; minFill = Mathf.Min(minFill, fill); } continue; }
                                clean++;
                                List<Vector3> seen = sector.Where(p => CameraCoverage.Sees(pos, rot, fov, p, CameraCoverage.GameRoomNear, Solid)
                                    && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(pos.x, pos.z)) >= CameraCoverage.GameRoomNear).ToList();
                                int found = seen.Count;
                                seen = Erode(pos, rot, seen, zones);
                                if (seen.Count == 0) { nCells++; continue; }
                                int flips = Flips(pos, rot, seen, zones);
                                // She fights 2 to 4 m from the lens: there the monster fills most of the frame.
                                float mid = seen.Select(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(pos.x, pos.z))).OrderBy(x => x).ElementAt(seen.Count / 2);
                                float score = seen.Count - 10f * flips - 4f * Mathf.Max(0f, mid - 3.2f);
                                if (score <= bestScore) continue;
                                bestScore = score;
                                best = new Pose { position = pos, rotation = rot, fov = fov };
                                cells = seen;
                                why = $"{back:0}° behind the sector, {rad:0.0} m out, lens {h:0.00} m up, pitch up {pitch:0}°, fill {fill:P0}, {seen.Count} kept of {found} in frame of {sector.Count} cells (the 180 rule), the middle cell {mid:0.0} m away, {flips} flips";
                            }
            why = $"{tried} poses, {clean} clean (out: pitch {nPitch}, lens {nLens}, fill {nFill} min {minFill:P0}, cells {nCells}, sector {sector.Count} cells); " + why;
            return best;
        }

        /// <summary>
        /// Bay 2 as a closed tank (round 675, CANON): a steel front in the opening of the hatch with the frosted port where the close-up
        /// looks through, and a slab of ice under her feet. The front is her asleepLook: her wake hides it (Sleeper.Wake), and she leaps out.
        /// No collider: the machine's solid already keeps Lucy out of the bay.
        /// </summary>
        private static void TankFront(Bay b, Vector3 port)
        {
            Quaternion face = Quaternion.LookRotation(b.N);
            Renderer door = b.Machine.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Hatch_Door");
            Renderer strap = b.Machine.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Hatch_Strap"));
            Material steel = door != null ? door.sharedMaterial : Act1Art.LitColour("w16_tank_steel", new Color(0.56f, 0.59f, 0.62f), 0.6f, 0.8f);
            Material dark = strap != null ? strap.sharedMaterial : Act1Art.LitColour("w16_tank_dark", new Color(0.2f, 0.22f, 0.25f), 0.45f, 0.7f);

            var front = new GameObject(Front);
            front.transform.SetParent(b.Machine, false);
            front.transform.SetPositionAndRotation(b.Plane, face);
            float y0 = b.BayFloor + 0.02f, y1 = b.BayTop - 0.08f, t = 0.06f;
            Vector3 P(float lat, float y, float outward) => b.Plane + b.Side * lat + b.N * outward + Vector3.up * (y - b.Plane.y);
            float pl = Vector3.Dot(port - b.Plane, b.Side), pb = port.y - PortH * 0.5f, pt = port.y + PortH * 0.5f;
            float l0 = pl - PortW * 0.5f, l1 = pl + PortW * 0.5f;
            const float out0 = 0.03f;
            // The plate round the port: left, right, under and over it.
            Box(front, "Front_Left", P((-OpeningHalf + l0) * 0.5f, (y0 + y1) * 0.5f, out0), face, new Vector3(l0 + OpeningHalf, y1 - y0, t), steel);
            Box(front, "Front_Right", P((l1 + OpeningHalf) * 0.5f, (y0 + y1) * 0.5f, out0), face, new Vector3(OpeningHalf - l1, y1 - y0, t), steel);
            Box(front, "Front_Under", P(pl, (y0 + pb) * 0.5f, out0), face, new Vector3(PortW, pb - y0, t), steel);
            Box(front, "Front_Over", P(pl, (pt + y1) * 0.5f, out0), face, new Vector3(PortW, y1 - pt, t), steel);
            // The rim of the port, and two bands across the plate.
            const float rim = 0.06f;
            Box(front, "Port_Rim_L", P(l0 - rim * 0.5f, port.y, out0 + 0.04f), face, new Vector3(rim, PortH + rim * 2f, 0.05f), dark);
            Box(front, "Port_Rim_R", P(l1 + rim * 0.5f, port.y, out0 + 0.04f), face, new Vector3(rim, PortH + rim * 2f, 0.05f), dark);
            Box(front, "Port_Rim_B", P(pl, pb - rim * 0.5f, out0 + 0.04f), face, new Vector3(PortW, rim, 0.05f), dark);
            Box(front, "Port_Rim_T", P(pl, pt + rim * 0.5f, out0 + 0.04f), face, new Vector3(PortW, rim, 0.05f), dark);
            Box(front, "Front_Band_Low", P(0f, y0 + 0.25f, out0 + 0.035f), face, new Vector3(OpeningHalf * 2f, 0.08f, 0.03f), dark);
            Box(front, "Front_Band_High", P(0f, y1 - 0.18f, out0 + 0.035f), face, new Vector3(OpeningHalf * 2f, 0.08f, 0.03f), dark);
            // The frosted pane: she shows through it as a cold shape (round 675).
            GameObject pane = Box(front, "Port_Frost", P(pl, port.y, out0), face, new Vector3(PortW, PortH, 0.012f), FrostMaterial());
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (Transform x in front.GetComponentsInChildren<Transform>(true)) x.gameObject.isStatic = false;

            // The ice under her: a slab on the bay floor, her feet in it. It stays after the wake.
            Vector3 iceAt = b.Plane - b.N * 0.645f;
            iceAt.y = b.BayFloor + 0.04f;
            GameObject ice = Box(b.Machine.gameObject, Ice, iceAt, face, new Vector3(OpeningHalf * 2f - 0.1f, 0.14f, 1.18f), IceMaterial());
            ice.isStatic = false;

            // Her wake hides the front (the asleep look) and raises the flag that turns the close-up off for good.
            Sleeper hybrid = b.Hybrid.GetComponent<Sleeper>();
            if (hybrid != null)
            {
                hybrid.asleepLook = front;
                hybrid.wakeFlag = ColdTrap.HybridAwakeFlag;
                EditorUtility.SetDirty(hybrid);
                Log.Add($"W16: bay 2 closed, the frosted port at {port:F2} ({Vector3.Dot(port - b.Plane, b.Side):0.00} m across, {port.y - b.FloorY:0.00} m up); the hybrid's wake hides the front and raises {ColdTrap.HybridAwakeFlag}");
            }
            else Log.Add($"W16: bay 2 closed, the frosted port at {port:F2}; NO SLEEPER on the hybrid (no trap in this scene): the front stays");
        }

        private static GameObject Box(GameObject parent, string name, Vector3 at, Quaternion rot, Vector3 size, Material m)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent.transform, true);
            p.transform.SetPositionAndRotation(at, rot);
            Vector3 ls = parent.transform.lossyScale;
            p.transform.localScale = new Vector3(size.x / ls.x, size.y / ls.y, size.z / ls.z);
            p.GetComponent<Renderer>().sharedMaterial = m;
            return p;
        }

        /// <summary>The frosted glass of the port: pale, rough and half clear (round 675).</summary>
        /// <summary>The clear plastic sleeve round the memo L49 (round 678): a thin clear box over the page's look, no collider.</summary>
        private static void Sleeve(GameObject page)
        {
            Transform old = page.transform.Find("Sleeve");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform look = page.transform.Find("Look");
            Renderer[] rs = (look != null ? look : page.transform).GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            // The page's size in its own axes (the pickup turns with the desk).
            Bounds local = new Bounds(page.transform.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
            foreach (Renderer r in rs)
            {
                Bounds b = r.bounds;
                for (int i = 0; i < 8; i++)
                    local.Encapsulate(page.transform.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
            }
            Vector3 ls = page.transform.lossyScale;
            Vector3 size = Vector3.Scale(local.size, ls) + new Vector3(0.012f, 0.003f, 0.012f);
            GameObject sleeve = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sleeve.name = "Sleeve";
            Object.DestroyImmediate(sleeve.GetComponent<Collider>());
            sleeve.transform.SetParent(page.transform, false);
            sleeve.transform.localPosition = local.center;
            sleeve.transform.localRotation = Quaternion.identity;
            sleeve.transform.localScale = new Vector3(size.x / ls.x, size.y / ls.y, size.z / ls.z);
            var mr = sleeve.GetComponent<MeshRenderer>();
            mr.sharedMaterial = SleeveMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// Clear plastic: the page shows through it. Unlit, as every document (round 618, item 1: the things she takes or uses get no room
        /// light), and transparent (Act1Logs.PickupMaterial is not used here: it sets the alpha to 1). The asset keeps its path, so both
        /// scenes take the change with no new link (T84, 2026-12-13: it was Lit since round 678).
        /// </summary>
        internal static Material SleeveMaterial()
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_u1_memo_sleeve.mat";
            Shader unlit = Shader.Find(ItemAssets.UnlitShaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != unlit) m.shader = unlit;
            m.SetColor("_BaseColor", new Color(0.92f, 0.95f, 1f, 0.14f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material FrostMaterial()
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_w16_port_frost.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.84f, 0.92f, 1f, 0.22f));
            m.SetFloat("_Smoothness", 0.35f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The ice: pale blue, glossy, a faint cold glow so it reads in the bay.</summary>
        private static Material IceMaterial()
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_w16_bay_ice.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.72f, 0.86f, 0.95f));
            m.SetFloat("_Smoothness", 0.9f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", new Color(0.05f, 0.11f, 0.16f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── U1: the site desk, L48 and L49 ─────────────────────────────

        /// <summary>The words: the rows L48 and L49 of DEMO_PLAN §8 only (round 678: the final words, word for word).</summary>
        public static ItemDefinition L48() => DemoItems.Log("l48_cold_register", "THE REGISTER OF TRANSFERS",
            DemoPlan.Log("L48", "COLD STORAGE, ROOM W16. REGISTER OF TRANSFERS.")); // the fallback, with a warning, when §8 has no row L48
        public static ItemDefinition L49() => DemoItems.Log("l49_unit_one_review", "S.A.'S MEMO",
            DemoPlan.Log("L49", "MEMORANDUM\nFROM: S.A., Growth Study\nTO: The Executive Office\nRE: Unit One, after evaluation")); // the fallback, with a warning, when §8 has no row L49

        private static string SiteDesk(Room u1)
        {
            Transform props = u1.transform.Find("[Props]");
            if (props == null) return "U1: no [Props]";
            foreach (Transform t in props.Cast<Transform>().Where(t => t.name == Desk || t.name == Register || t.name == Minutes).ToList())
                Object.DestroyImmediate(t.gameObject);
            Physics.SyncTransforms();
            Transform rack = Find(props, "Look_Empty_Rack");
            if (rack == null) return "U1: no Look_Empty_Rack";
            Bounds rb = Act1Audit.Bounds(rack.gameObject);
            Vector3 toRoom = u1.Centre - rb.center;
            Vector3 face = Mathf.Abs(toRoom.x) > Mathf.Abs(toRoom.z) ? new Vector3(Mathf.Sign(toRoom.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toRoom.z));
            Vector3 along = Vector3.Cross(Vector3.up, face);
            float rackHalf = Mathf.Abs(Vector3.Dot(rb.extents, new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z))));
            float rackBack = Vector3.Dot(rb.center, face) - Mathf.Abs(Vector3.Dot(rb.extents, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z))));
            FixedCamera[] lenses = u1.GetComponentsInChildren<FixedCamera>(true);

            var tried = new List<string>();
            foreach (float s in new[] { 1f, -1f })
                foreach (float gap in new[] { 0.2f, 0.45f, 0.8f, 1.2f })
                {
                    GameObject m = Act1Details.Stock(props.gameObject, "plain_desk", Desk, new Vector3(rb.center.x, u1.BaseY, rb.center.z), Quaternion.LookRotation(face), 0f);
                    if (m == null) return "U1: no stock plain_desk";
                    Bounds db = Act1Audit.Bounds(m);
                    float len = Mathf.Abs(Vector3.Dot(db.size, new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z))));
                    float dep = Mathf.Abs(Vector3.Dot(db.size, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z))));
                    if (dep > len)
                    {
                        m.transform.RotateAround(db.center, Vector3.up, 90f);
                        db = Act1Audit.Bounds(m);
                        (len, dep) = (dep, len);
                    }
                    // Its back to the wall where the rack's back is, beside the rack.
                    Vector3 want = along * (Vector3.Dot(rb.center, along) + s * (rackHalf + gap + len * 0.5f)) + face * (rackBack + 0.04f + dep * 0.5f);
                    Vector3 have = along * Vector3.Dot(db.center, along) + face * Vector3.Dot(db.center, face);
                    m.transform.position += want - have;
                    Physics.SyncTransforms();
                    db = Act1Audit.Bounds(m);
                    string why = Blocked(u1, db, face, lenses);
                    if (why != null) { tried.Add($"{(s > 0 ? "+" : "-")}{gap:0.00}: {why}"); Object.DestroyImmediate(m); continue; }
                    // A solid desk that carves its hole in the NavMesh (no bake: PropAssets.OutOfTheBake).
                    foreach (Transform x in m.GetComponentsInChildren<Transform>(true)) x.gameObject.isStatic = false;
                    Vector3 ls = m.transform.lossyScale;
                    Vector3 localSize = Quaternion.Inverse(m.transform.rotation) * db.size;
                    Vector3 size = new Vector3(Mathf.Abs(localSize.x) / ls.x, Mathf.Abs(localSize.y) / ls.y, Mathf.Abs(localSize.z) / ls.z);
                    Vector3 centre = m.transform.InverseTransformPoint(db.center);
                    BoxCollider box = m.GetComponent<BoxCollider>() ?? m.AddComponent<BoxCollider>();
                    box.enabled = true; box.isTrigger = false; box.center = centre; box.size = size;
                    PropAssets.OutOfTheBake(m, centre, size);
                    // The binder and the page on its top, side by side; the page by the rack (beside L23).
                    Vector3 top = new Vector3(db.center.x, db.max.y, db.center.z);
                    Vector3 toRack = -s * along;
                    var fresh = new List<ItemPickup>();
                    GameObject a = ItemAssets.Pickup(props.gameObject, Register, L48(), PrimitiveType.Cube,
                        props.InverseTransformPoint(top - toRack * 0.18f + Vector3.up * 0.05f), new Vector3(0.24f, 0.04f, 0.31f), props.rotation);
                    fresh.Add(a.GetComponent<ItemPickup>());
                    GameObject c = ItemAssets.Pickup(props.gameObject, Minutes, L49(), PrimitiveType.Cube,
                        props.InverseTransformPoint(top + toRack * 0.3f + Vector3.up * 0.05f), new Vector3(0.21f, 0.01f, 0.297f), props.rotation);
                    fresh.Add(c.GetComponent<ItemPickup>());
                    int dressed = Act1Logs.Build(new[] { u1 }, fresh);
                    Sleeve(c); // round 678: the memo lies in a plastic sleeve
                    Transform l23 = Find(props, "L23_Growth_Study");
                    return $"U1: the site desk at {db.center:F2} ({len:0.00} x {dep:0.00} m, top {db.max.y - u1.BaseY:0.00} m), {(s > 0 ? "+" : "-")}{gap:0.00} m beside the rack; L48 at {a.transform.position:F2}, L49 at {c.transform.position:F2}, {dressed} dressed; L23 {(l23 != null ? $"{Vector3.Distance(l23.position, c.transform.position):0.00} m away" : "MISSING")}"
                        + (tried.Count > 0 ? "; tried first: " + string.Join(", ", tried) : "");
                }
            return "U1: NO PLACE FOR THE SITE DESK: " + string.Join(", ", tried);
        }

        /// <summary>Why the desk cannot stand here (null: it can): a solid in its place, a solid in the reader's space, a lens or a doorway near.</summary>
        private static string Blocked(Room u1, Bounds db, Vector3 face, FixedCamera[] lenses)
        {
            float y = u1.BaseY;
            Vector3 half = new Vector3(db.extents.x + 0.03f, 0.35f, db.extents.z + 0.03f);
            foreach (Collider c in Physics.OverlapBox(new Vector3(db.center.x, y + 0.45f, db.center.z), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (c.enabled && c.GetComponentInParent<FixedCamera>() == null && c.GetComponentInParent<CameraZone>() == null && !c.name.EndsWith("Floor"))
                    return "in its place: " + c.name;
            Vector3 reader = db.center + face * (Mathf.Abs(Vector3.Dot(db.extents, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z)))) + 0.45f);
            foreach (Collider c in Physics.OverlapBox(new Vector3(reader.x, y + 0.9f, reader.z), new Vector3(0.35f, 0.75f, 0.35f), Quaternion.identity, Solid, QueryTriggerInteraction.Ignore))
                if (c.enabled && !c.name.EndsWith("Floor")) return "the reader's space: " + c.name;
            foreach (FixedCamera f in lenses)
                if (Vector2.Distance(new Vector2(f.transform.position.x, f.transform.position.z), new Vector2(db.center.x, db.center.z)) < 1.3f) return "near the lens of " + f.cameraName;
            foreach (Room.Exit e in u1.exits ?? new Room.Exit[0])
            {
                Vector3 mouth = u1.transform.TransformPoint(e.mouth);
                if (Vector2.Distance(new Vector2(mouth.x, mouth.z), new Vector2(db.center.x, db.center.z)) < 1.8f + db.extents.magnitude * 0.5f) return "the doorway to " + e.to;
            }
            return null;
        }

        // ── The stills ─────────────────────────────────────────────────

        /// <summary>
        /// Edit renders from the new cameras of W16 (the saved scene, never saved again): the close-up through the frosted port, and each
        /// low camera with the hybrid out of the bay on the floor of its frame (where she lands after the leap, or in its sector), the
        /// idle sampled. Lucy is not in them. The other rooms' renderers and lights off, as the room cull of the play mode.
        /// Batch: GB_R673_DIR=... tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round673.Stills
        /// </summary>
        public static void Stills()
        {
            string suffix = System.Environment.GetEnvironmentVariable("GB_R673_SUFFIX") ?? "_v2"; // the second poses (Bruno, 2026-12-09); the first stills stay
            string dir = System.Environment.GetEnvironmentVariable("GB_R673_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/r673_cold_room");
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Room w16 = RoomOf(RoomId);
            Bay b = w16 != null ? BayOf(w16) : null;
            if (b == null) { Debug.LogError("[Act1Round673] no W16 bay"); return; }
            var near = new HashSet<string> { RoomId };
            if (w16.neighbours != null) near.UnionWith(w16.neighbours);
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                Room lr = l.GetComponentInParent<Room>(true);
                if (lr != null && !near.Contains(lr.id)) l.enabled = false;
            }
            foreach (Renderer x in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Room xr = x.GetComponentInParent<Room>(true);
                if (x.enabled && (xr == null || !near.Contains(xr.id))) x.enabled = false;
            }
            // Her idle, sampled (the edit scene does not play the Animator), and her skin drawn in that pose.
            GameObject hyb = b.Hybrid.gameObject;
            Animator an = hyb.GetComponentInChildren<Animator>();
            AnimationClip idle = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Characters/Models/cryo_hybrid.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "idle");
            void PoseHer() { if (idle != null) idle.SampleAnimation(an != null ? an.gameObject : hyb, 2f); foreach (SkinnedMeshRenderer s in hyb.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { s.forceMatrixRecalculationPerRender = true; s.updateWhenOffscreen = true; } }
            PoseHer();
            int n = 0;
            FixedCamera[] cams = w16.GetComponentsInChildren<FixedCamera>(true);
            FixedCamera close = cams.FirstOrDefault(c => c.cameraName == CloseUp);
            if (close != null) { Shot(Path.Combine(dir, $"W16_closeup_frozen{suffix}.png"), close.transform.position, close.transform.rotation, close.fieldOfView); n++; }
            // The low cameras: she stands out of the bay, on a floor cell of the camera's zones about 3 m from the lens, facing it.
            Transform front = Find(b.Machine, Front);
            if (front != null) front.gameObject.SetActive(false);
            CameraZone[] zones = w16.GetComponentsInChildren<CameraZone>(true);
            foreach (FixedCamera c in cams.Where(c => c.cameraName.StartsWith(LowPrefix)).OrderBy(c => c.cameraName))
            {
                Vector3 lens = c.transform.position;
                // The cell about 3 m out, near the middle of the frame: where she fights.
                Vector3 fwd = Level(c.transform.forward);
                CameraZone z = zones.Where(x => x.fixedCamera == c).OrderBy(x =>
                {
                    Vector3 to = new Vector3(x.transform.position.x - lens.x, 0f, x.transform.position.z - lens.z);
                    return Mathf.Abs(to.magnitude - 3f) + 0.04f * Vector3.Angle(fwd, to);
                }).FirstOrDefault();
                if (z == null) continue;
                Vector3 foot = new Vector3(z.transform.position.x, b.FloorY, z.transform.position.z);
                hyb.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Level(lens - foot)));
                PoseHer();
                Shot(Path.Combine(dir, $"{c.cameraName.Substring(4)}_hybrid{suffix}.png"), lens, c.transform.rotation, c.fieldOfView); n++;
            }
            Debug.Log($"[Act1Round673] {n} edit renders in {dir}");
        }

        private static void Shot(string file, Vector3 eye, Quaternion rot, float fov, int w = 1600, int h = 900)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = FixedCamera.NearClip; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); // the first render warms the shaders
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
