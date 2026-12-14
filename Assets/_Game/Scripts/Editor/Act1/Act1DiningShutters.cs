#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The lock of the Dining Hall G18 (rounds 569 and 570, CANON; DEMO_PLAN §10.5d, the details PROPOSED): when she crosses into the hall,
    /// steel roller shutters drop over the doorway from G2 (the glass doors) and the kitchen door G19 (HallLock, RollerShutter). The lodge
    /// door stays locked. The dock G21 stays open: it is a dead end inside the lock. The shutter panel on the east wall by the end of the bar
    /// is dead (a dark lamp, a printed label that sends her up). The breaker DB-G18 is a grey board with a red handle on the west wall of
    /// the mezzanine, over a new stair at the north-west corner of the hall: she throws it, the panel lamp goes green, the shutters go up
    /// for good, and the soldiers left alive keep fighting.
    /// The mezzanine (round 399) is a ledge on the south and west walls with no floor. The stair: 16 black steps with brass nosings, 1.2 m
    /// wide, beside the west ledge (plan x 36.0 to 37.2), up north from plan z 6.3 to the landing at z 11.1 to 12.85, 3.72 m up (the ledge
    /// top). The walk is a ramp collider over the nosings (38 degrees, under her 45 degree slope limit). The west balustrade stops at the
    /// landing and turns to the wall (Act1Rooms399.G18Upper, LandingZ0). The room under the stair and the strip under the ledge beside it
    /// are closed, and a NavMesh obstacle cuts them: no figure paths under or up the stair. The candelabrum by the host stand moves 1.4 m
    /// east, out of the stair's foot. A camera of its own (Cam_G18_stair, high in the middle of the hall, looking west) shows the stair, the
    /// landing and the breaker.
    /// Every piece is a named placeholder (no grunge: a working hospital): the slats are clean painted steel, the board is grey steel.
    /// In the build (Act1World, before the signs are dressed) and on the saved Act1 scene with no rebuild (the ward slice has no G18):
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DiningShutters.Patch
    /// </summary>
    public static class Act1DiningShutters
    {
        public const string DownFlag = "g18_shutters_down", UpFlag = "g18_breaker_on";
        /// <summary>The rooms the hall lock holds: the hall, the dock, and the two rooms off the hall (G22, G23: round 729).</summary>
        public static readonly string[] LockedRooms = { "G18", "G21", "G22", "G23" };
        public const string PropsGroup = "G18_Lock", LockName = "Hall_Lock_G18", CameraName = "Cam_G18_stair", ZoneName = "Zone_G18_stair";
        public const string ShutterG2 = "Shutter_G2", ShutterG19 = "Shutter_G19", BreakerName = "Breaker_DB_G18", PanelName = "Shutter_Panel_G18";
        public const string PanelSign = "Sign_Shutter_Panel", BreakerSign = "Sign_Breaker_DB_G18";

        /// <summary>The stair in the plan frame of G18 (the room root at the origin): x across, the foot and the landing in z, the rise.</summary>
        public const float StairX0 = 36.0f, StairX1 = 37.2f, FootZ = 6.3f, LandingZ0 = 11.1f, Rise = 3.72f;
        private const int Steps = 16;
        private const float Tread = 0.3f;
        /// <summary>The inner faces of the west and north walls (plan).</summary>
        private const float WestFace = 35.15f, NorthFace = 12.85f, LedgeEdge = 36.0f, LedgeBottom = 3.2f;
        /// <summary>The candelabrum's move out of the stair's foot (m, +x).</summary>
        public const float CandelabrumShift = 1.4f;

        /// <summary>The sign words (PROPOSED, functional: the writer confirms them for DEMO_PLAN §7).</summary>
        public const string PanelWords = "FIRE SHUTTERS G18\nIF NO POWER: RESET BREAKER DB-G18\nON THE MEZZANINE";
        public const string BreakerWords = "DB-G18\nFIRE SHUTTERS";

        public static string Apply(Room g18)
        {
            if (g18 == null) return "no room G18 here";
            Transform root = g18.transform;
            Vector3 o = root.position;
            Vector3 W(float x, float y, float z) => o + new Vector3(x, y, z);
            GameObject props = MenuLoopSetup.EnsureChild(g18.gameObject, "[Props]");
            GameObject story = MenuLoopSetup.EnsureChild(g18.gameObject, "[Story]");
            GameObject cams = MenuLoopSetup.EnsureChild(g18.gameObject, "[Cameras]");
            foreach ((GameObject parent, string n) in new[] { (props, PropsGroup), (story, LockName), (cams, CameraName), (cams, ZoneName) })
                for (Transform t = parent.transform.Find(n); t != null; t = parent.transform.Find(n)) Object.DestroyImmediate(t.gameObject);
            var group = new GameObject(PropsGroup);
            group.transform.SetParent(props.transform, false);
            group.transform.position = o;
            var changes = new List<string>();

            // 1. The mezzanine balustrade with its gap at the landing (the shared R399 meshes, rebuilt in the plan frame).
            Transform shell = root.Find("[Room]/[R399]");
            foreach (string n in new[] { "R399_G18_band_Model", "R399_G18_mezzanine_Model", "R399_G18_rail_Model", "R399_G18_balls_Model" })
            {
                Transform t = shell != null ? shell.Find(n) : null;
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            root.position = Vector3.zero;
            Physics.SyncTransforms();
            try { Act1Rooms399.G18Upper(g18.gameObject); }
            finally { root.position = o; Physics.SyncTransforms(); }
            changes.Add("the west balustrade stops at the landing and turns to the wall");

            // 2. The shutters.
            Material slat = Act1Art.Surface("painted_steel", "G18", new Color(0.72f, 0.74f, 0.76f), null, "shutter");
            Material frame = Act1Art.Surface("painted_steel", "G18", new Color(0.26f, 0.27f, 0.29f), null, "shutter_frame");
            RollerShutter g2 = Shutter(group, ShutterG2, W(35.25f, 0f, 3f), 90f, 2.4f, 2.3f, slat, frame);
            RollerShutter g19 = Shutter(group, ShutterG19, W(41f, 0f, 0.25f), 0f, 1.6f, 2.3f, slat, frame);
            changes.Add("two roller shutters: G2 (2.4 m) and G19 (1.6 m)");

            // 3. The stair, the landing, the rails, the closed strip under the ledge.
            changes.Add(Stair(group, W));

            // 4. The candelabrum out of the stair's foot.
            int moved = 0;
            var movedRenderers = new List<Renderer>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("Candelabrum") && t.parent != null &&
                     (t.parent.name == "[Props]" || t.parent.name == "[Lights]")).ToList())
            {
                if (t.position.x - o.x > 37.4f) continue; // moved already
                t.position += Vector3.right * CandelabrumShift;
                movedRenderers.AddRange(t.GetComponentsInChildren<Renderer>(true));
                moved++;
            }
            Transform foot = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Hall_Candelabrum_Foot");
            if (foot != null)
            {
                NavMeshObstacle ob = MenuLoopSetup.EnsureComponent<NavMeshObstacle>(foot.gameObject);
                ob.shape = NavMeshObstacleShape.Box;
                ob.size = Vector3.one;
                ob.carving = true;
            }
            Act1PlayFixes.Unhide(movedRenderers);
            changes.Add($"the candelabrum {CandelabrumShift} m east ({moved} pieces)");

            // 5. The breaker on the west wall of the mezzanine, over the landing.
            Material grey = Act1Art.LitColour("g18_breaker_grey", new Color(0.56f, 0.58f, 0.6f), 0.35f, 0.2f);
            Material red = Act1Art.LitColour("g18_breaker_red", new Color(0.72f, 0.06f, 0.05f), 0.4f);
            Vector3 boardAt = W(WestFace + 0.07f, Rise + 1.3f, 12.05f);
            GameObject board = RoomKit.Box(group, BreakerName, group.transform.InverseTransformPoint(boardAt), new Vector3(0.14f, 0.66f, 0.5f));
            board.isStatic = false;
            board.GetComponent<Renderer>().sharedMaterial = grey;
            Prim(board.transform, "Handle_Base", new Vector3(0.6f, 0.05f, 0f), new Vector3(0.6f, 0.12f, 0.16f), grey, local: true);
            Prim(board.transform, "Handle", new Vector3(1.1f, 0.05f, 0f), new Vector3(1.4f, 0.05f, 0.05f), red, local: true);
            var point = new GameObject("Point");
            point.transform.SetParent(board.transform, false);
            point.transform.position = boardAt + Vector3.right * 0.1f;
            FlagSwitch sw = board.AddComponent<FlagSwitch>();
            sw.flag = UpFlag;
            sw.requiredFlag = DownFlag;
            sw.question = "Throw the breaker of the fire shutters?";
            sw.hint = "throw the breaker";
            sw.waitingText = "The breaker is on.";
            sw.doneText = "";
            sw.sound = GlorifiedBody.Audio.Sfx.BreakerThrow;
            sw.range = 1.6f;
            sw.needsSight = true;
            sw.point = point.transform;
            EditorUtility.SetDirty(sw);
            RoomKit.Sign(g18.gameObject, BreakerSign, BreakerWords, boardAt + new Vector3(0.08f, 0.24f, 0f), Vector3.right, new Vector2(0.36f, 0.12f), 24)
                .transform.SetParent(group.transform, true);

            // 6. The shutter panel on the east wall by the end of the bar: a dark lamp, green when the breaker is on.
            Vector3 panelAt = W(58.79f, 1.45f, 10.45f);
            GameObject panel = RoomKit.Box(group, PanelName, group.transform.InverseTransformPoint(panelAt), new Vector3(0.12f, 0.6f, 0.45f));
            panel.isStatic = false;
            panel.GetComponent<Renderer>().sharedMaterial = grey;
            Prim(panel.transform, "Lamp_Dark", new Vector3(-0.6f, -0.33f, -0.28f), new Vector3(0.4f, 0.08f, 0.1f), Act1Art.LitColour("g18_lamp_dark", new Color(0.08f, 0.1f, 0.08f), 0.6f), local: true, sphere: true);
            var gate = new GameObject("Gate_Power");
            gate.transform.SetParent(panel.transform, false);
            FlagGate fg = gate.AddComponent<FlagGate>();
            fg.flag = UpFlag;
            fg.showWhenRaised = true;
            Prim(gate.transform, "Lamp_Green", new Vector3(-0.65f, -0.33f, -0.28f), new Vector3(0.4f, 0.08f, 0.1f), Act1Art.Emissive("g18_lamp_green", new Color(0.2f, 1f, 0.35f), 3f), local: true, sphere: true);
            fg.Apply();
            GameObject label = RoomKit.Sign(g18.gameObject, PanelSign, PanelWords, panelAt + new Vector3(-0.07f, 0.1f, 0f), Vector3.left, new Vector2(0.4f, 0.22f), 24);
            label.transform.SetParent(group.transform, true);
            ReadableSign read = label.AddComponent<ReadableSign>();
            read.title = "the shutter panel";
            read.words = PanelWords.Replace("\n", " ");
            read.range = 1.4f;
            EditorUtility.SetDirty(read);

            // 7. The lock.
            var lockObj = new GameObject(LockName);
            lockObj.transform.SetParent(story.transform, false);
            lockObj.transform.position = W(47.5f, 0f, 6.5f);
            HallLock hl = lockObj.AddComponent<HallLock>();
            hl.roomId = "G18";
            hl.lockedRooms = LockedRooms;
            hl.shutters = new[] { g2, g19 };
            hl.downFlag = DownFlag;
            hl.upFlag = UpFlag;
            EditorUtility.SetDirty(hl);

            // 8. The stair's camera: high in the middle of the hall, looking west at the stair, the landing and the breaker.
            FixedCamera like = cams.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault(c => c.name == "Cam_G18_nave");
            FixedCamera cam = MenuLoopSetup.EnsureFixedCamera(cams, CameraName, W(45f, 5.0f, 9.5f), W(36.6f, 2.2f, 9.3f), 60f); // 8.9 m back: the frame rule (a pose from 39.7 m had 50 % near rails and steps)
            if (like != null) { cam.sees = like.sees.ToArray(); cam.shadowDistance = like.shadowDistance; }
            EditorUtility.SetDirty(cam);
            MenuLoopSetup.EnsureCameraZone(cams, ZoneName, W((WestFace + StairX1 + 0.1f) * 0.5f, 3f, (FootZ - 1.1f + NorthFace) * 0.5f),
                new Vector3(StairX1 + 0.1f - WestFace, 6f, NorthFace - FootZ + 1.1f), cam, 20);
            changes.Add("the breaker DB-G18, the shutter panel, the lock, the stair camera");
            return "G18: " + string.Join("; ", changes);
        }

        /// <summary>One roller shutter: the transform on the floor at the middle of the doorway, +z into the hall.</summary>
        private static RollerShutter Shutter(GameObject parent, string name, Vector3 at, float yaw, float width, float height, Material slat, Material frame)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Prim(root.transform, "Head_Box", new Vector3(0f, height + 0.19f, 0.1f), new Vector3(width + 0.4f, 0.38f, 0.3f), frame, local: true);
            foreach (float s in new[] { -1f, 1f })
                Prim(root.transform, s < 0 ? "Guide_L" : "Guide_R", new Vector3(s * (width * 0.5f + 0.07f), height * 0.5f, 0.05f), new Vector3(0.1f, height, 0.14f), frame, local: true);
            var curtain = new GameObject("Curtain");
            curtain.transform.SetParent(root.transform, false);
            curtain.transform.localPosition = new Vector3(0f, height, 0.05f);
            int n = Mathf.CeilToInt(height / 0.1f);
            float pitch = height / n;
            for (int i = 0; i < n; i++)
                Prim(curtain.transform, "Slat_" + i, new Vector3(0f, -(i + 0.5f) * pitch, 0f), new Vector3(width + 0.1f, pitch * 0.9f, 0.04f), slat, local: true);
            Prim(curtain.transform, "Bottom_Bar", new Vector3(0f, -height + 0.035f, 0f), new Vector3(width + 0.1f, 0.07f, 0.07f), frame, local: true);
            BoxCollider block = root.AddComponent<BoxCollider>();
            block.center = new Vector3(0f, height * 0.5f, 0.05f);
            block.size = new Vector3(width + 0.1f, height, 0.3f);
            NavMeshObstacle carve = root.AddComponent<NavMeshObstacle>();
            carve.shape = NavMeshObstacleShape.Box;
            carve.center = new Vector3(0f, height * 0.5f, 0.05f);
            carve.size = new Vector3(width + 0.3f, height, 0.8f);
            carve.carving = true;
            carve.carveOnlyStationary = false;
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(root).ignoreFromBuild = true;
            RollerShutter rs = root.AddComponent<RollerShutter>();
            rs.downFlag = DownFlag;
            rs.upFlag = UpFlag;
            rs.curtain = curtain.transform;
            rs.block = block;
            rs.carve = carve;
            // Up in the scene (the flags are down at the start): the slats in the head box, hidden, the doorway open.
            curtain.transform.localScale = new Vector3(1f, RollerShutter.UpScale, 1f);
            foreach (Renderer r in curtain.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            block.enabled = false;
            carve.enabled = false;
            EditorUtility.SetDirty(rs);
            return rs;
        }

        /// <summary>The stair at the north-west corner (plan frame through W).</summary>
        private static string Stair(GameObject group, System.Func<float, float, float, Vector3> W)
        {
            var stair = new GameObject("Stair_G18");
            stair.transform.SetParent(group.transform, false);
            stair.transform.position = W(0f, 0f, 0f);
            Material lacquer = Act1Art.LitColour("g18_stair_lacquer", new Color(0.03f, 0.03f, 0.035f), 0.72f);
            Material brass = Act1Art.LitColour("g18_stair_brass", new Color(0.78f, 0.6f, 0.32f), 0.7f, 1f);
            Material chrome = Act1Art.Surface("chrome");
            float cx = (StairX0 + StairX1) * 0.5f, wide = StairX1 - StairX0;
            for (int i = 0; i < Steps; i++)
            {
                float top = Rise * (i + 1) / Steps, z0 = FootZ + Tread * i;
                // Each step is solid to the floor: nobody walks under the stair, and its side is a wall.
                Prim(stair.transform, "Step_" + i, W(cx, top * 0.5f, z0 + Tread * 0.5f), new Vector3(wide, top, Tread), lacquer, collider: true);
                Prim(stair.transform, "Nosing_" + i, W(cx, top - 0.012f, z0 + 0.025f), new Vector3(wide, 0.03f, 0.05f), brass);
            }
            // The landing: solid to the floor beside the ledge; over the strip under the ledge, a slab at the ledge (its look is the ledge).
            Prim(stair.transform, "Landing", W(cx, Rise * 0.5f, (LandingZ0 + NorthFace) * 0.5f), new Vector3(wide, Rise, NorthFace - LandingZ0), lacquer, collider: true);
            Box(stair.transform, "Landing_Ledge", W((WestFace + LedgeEdge) * 0.5f, (LedgeBottom + Rise) * 0.5f, (LandingZ0 + NorthFace) * 0.5f), new Vector3(LedgeEdge - WestFace, Rise - LedgeBottom, NorthFace - LandingZ0));

            // The walk: a ramp over the nosings, from the floor before the first step to the landing.
            Vector3 a = W(cx, 0f, FootZ - 0.3f), b = W(cx, Rise, LandingZ0 - Tread);
            Vector3 d = (b - a).normalized, nrm = Vector3.Cross(d, Vector3.right).normalized;
            if (nrm.y < 0f) nrm = -nrm;
            float len = (b - a).magnitude;
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(stair.transform, false);
            ramp.transform.SetPositionAndRotation((a + b) * 0.5f - nrm * 0.1f, Quaternion.LookRotation(d, nrm));
            ramp.AddComponent<BoxCollider>().size = new Vector3(wide, 0.2f, len + 0.02f);
            ramp.layer = LayerMask.NameToLayer("Default");

            // The rails: the east side of the stair and of the landing (seen: chrome rods and black balls, as the balustrade), the west side
            // of the stair (under the ledge's own balustrade: a collider only), and the ledge's end at the landing (G18Upper draws it).
            Material balls = Act1Art.LitColour("g18_stair_balls", new Color(0.03f, 0.03f, 0.035f), 0.72f);
            Rail(stair.transform, "Rail_E", W(StairX1 + 0.04f, 0f, FootZ), W(StairX1 + 0.04f, Rise, LandingZ0 - Tread), chrome, balls, true);
            Rail(stair.transform, "Rail_E_Landing", W(StairX1 + 0.04f, Rise, LandingZ0 - Tread), W(StairX1 + 0.04f, Rise, NorthFace - 0.05f), chrome, balls, true);
            Rail(stair.transform, "Rail_W", W(StairX0 - 0.04f, 0f, FootZ), W(StairX0 - 0.04f, Rise, LandingZ0 - Tread), chrome, balls, false);
            Box(stair.transform, "Rail_Ledge_End", W((WestFace + LedgeEdge) * 0.5f, Rise + 0.5f, LandingZ0 - 0.05f), new Vector3(LedgeEdge - WestFace, 1f, 0.1f));

            // The strip under the ledge beside the stair: closed at its south end by a low black panel (no dead end to stand in).
            Prim(stair.transform, "Strip_Panel", W((WestFace + StairX0) * 0.5f, 0.5f, FootZ + 0.05f), new Vector3(StairX0 - WestFace, 1f, 0.1f), lacquer, collider: true);
            Prim(stair.transform, "Strip_Panel_Cap", W((WestFace + StairX0) * 0.5f, 1.015f, FootZ + 0.05f), new Vector3(StairX0 - WestFace + 0.02f, 0.03f, 0.12f), brass);
            // Behind the panel the strip is solid to 1 m (a collider only): no floor to stand on that no camera sees (the coverage rule).
            Box(stair.transform, "Strip_Fill", W((WestFace + StairX0) * 0.5f, 0.5f, (FootZ + 0.1f + NorthFace) * 0.5f), new Vector3(StairX0 - WestFace, 1f, NorthFace - FootZ - 0.1f));

            // No figure paths under or up the stair: the floor under it is cut (the NavMesh has no stair).
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(stair).ignoreFromBuild = true;
            var cut = new GameObject("NavCut");
            cut.transform.SetParent(stair.transform, false);
            cut.transform.position = W((WestFace + StairX1) * 0.5f, 1f, (FootZ - 0.3f + NorthFace) * 0.5f);
            NavMeshObstacle ob = cut.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.size = new Vector3(StairX1 - WestFace + 0.1f, 2f, NorthFace - FootZ + 0.3f);
            ob.carving = true;
            float deg = Mathf.Atan2(Rise, LandingZ0 - Tread - FootZ + 0.3f) * Mathf.Rad2Deg;
            return $"the stair: {Steps} steps, the ramp at {deg:0.0} degrees, {len:0.00} m";
        }

        /// <summary>A rail along a run: colliders from the run to 1.2 m over it (one per tread length on a slope), and when seen, a chrome
        /// top rod, posts and black balls.</summary>
        private static void Rail(Transform parent, string name, Vector3 from, Vector3 to, Material rod, Material balls, bool seen)
        {
            var rail = new GameObject(name);
            rail.transform.SetParent(parent, false);
            Vector3 d = to - from, flat = new Vector3(d.x, 0f, d.z);
            float len = d.magnitude;
            rail.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(flat.normalized, Vector3.up));
            int n = Mathf.Max(1, Mathf.CeilToInt(flat.magnitude / 0.3f));
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = from + d * i / n, p1 = from + d * (i + 1) / n;
                float rise = Mathf.Abs(p1.y - p0.y);
                var seg = new GameObject("Seg_" + i);
                seg.transform.SetParent(rail.transform, false);
                seg.transform.SetPositionAndRotation((p0 + p1) * 0.5f + Vector3.up * 0.6f, rail.transform.rotation);
                seg.AddComponent<BoxCollider>().size = new Vector3(0.08f, 1.2f + rise, (p1 - p0).magnitude + 0.02f);
            }
            if (!seen) return;
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 0.8f));
            for (int k = 0; k <= posts; k++)
            {
                Vector3 p = from + d * k / posts;
                Prim(rail.transform, "Post_" + k, p + Vector3.up * 0.46f, new Vector3(0.024f, 0.46f, 0.024f), rod, cylinder: true);
                Prim(rail.transform, "Ball_" + k, p + Vector3.up * (k % 2 == 0 ? 0.28f : 0.55f), Vector3.one * 0.25f, balls, sphere: true);
            }
            GameObject top = Prim(rail.transform, "Top", (from + to) * 0.5f + Vector3.up * 0.92f, new Vector3(0.056f, len * 0.5f, 0.056f), rod, cylinder: true);
            top.transform.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }

        /// <summary>A collider box with no look.</summary>
        private static void Box(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = at;
            obj.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>A primitive: no collider unless asked, not static (the patch has no light bake: the probes light it).</summary>
        private static GameObject Prim(Transform parent, string name, Vector3 at, Vector3 scale, Material m, bool collider = false, bool local = false, bool sphere = false, bool cylinder = false)
        {
            GameObject obj = GameObject.CreatePrimitive(sphere ? PrimitiveType.Sphere : cylinder ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            if (local) obj.transform.localPosition = at; else obj.transform.position = at;
            obj.transform.localScale = scale;
            if (!collider) Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = m;
            obj.layer = LayerMask.NameToLayer("Default");
            return obj;
        }

        /// <summary>The build (Act1World.Build, before Act1Signs.Finish dresses the signs).</summary>
        public static void World(GameObject world)
        {
            Room g18 = world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == "G18");
            Debug.Log("[Act1DiningShutters] " + Apply(g18));
        }

        /// <summary>The saved Act1 scene, no rebuild: the NavMesh stays (the shutters and the stair cut it at play).</summary>
        public static void Patch()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room g18 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G18");
            string done = Apply(g18);
            if (g18 != null)
            {
                SignWords[] signs = g18.GetComponentsInChildren<SignWords>(true).Where(s => s.name == PanelSign || s.name == BreakerSign).ToArray();
                Act1Signs.DressNew(signs, Act1Details.MeshFolder + "/Signs570");
                done += $"; {signs.Length} signs dressed";
            }
            Debug.Log($"[Act1DiningShutters] {scene.name}: {done}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
