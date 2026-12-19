#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 778: the two tower lifts and the tops of the towers (DEMO_PLAN §5.2b), in greybox.
    /// - The lift cars T1 and T2 stand in the east corners of the main entrance G13b. A ride is a fade (LiftRide): the tops are far
    ///   from the floor plan, at (150.., TopY, -72..-20) in the world, the frame of game/act1_wing_towers_plan.py turned a quarter
    ///   (its +x is south). What stands in the car rides with her (LiftRide.cargo: a statue copy).
    /// - Tower 1: the executive reception E1, the C-suite offices E5, the conference room G12. The things of the old conference room
    ///   on floor 1 move here as they are (the table, the cards with the flashback, the lamps, the Puritas copy, the art); its old
    ///   room is the open offices now, with the id G25 (PROPOSED: the writer gave no id).
    /// - The sky bridge E2. Tower 2: the chief's suite E3 (the desk safe, the mirror, the lift T2, the fire stair), the executive
    ///   rooms E4, and one floor of records T2b under them (RecordsY), down the fire stair (a fade too).
    /// </summary>
    public static partial class Act1Wing
    {
        public const float TopY = 52f, RecordsY = 26f;
        public const string Reception = "E1", Offices = "E5", Conference = "G12", Bridge = "E2", Suite = "E3", ExecRooms = "E4", Records = "T2b";
        public const string OpenOffices = "G25", Entrance = "G13b";
        public const string FloorTops = "act1_towers", FloorRecords = "act1_records";
        public static readonly string[] TopIds = { Reception, Offices, Conference, Bridge, Suite, ExecRooms };

        /// <summary>The palm of the executive opened the lift of tower 1 (PalmReader).</summary>
        public const string T1Open = "act1_t1_palm";
        /// <summary>The lift of tower 2 wakes with the key (DEMO_PLAN §5.2b, T2).</summary>
        public static string T2Open => DemoDining.DutyKeyTaken;
        public const string T1CarPoint = "T1_Car_Point", T1TopPoint = "T1_Top_Point", T2CarPoint = "T2_Car_Point", T2TopPoint = "T2_Top_Point";
        public const string StairTopPoint = "Stair_E3_Point", StairRecordsPoint = "Stair_T2b_Point";
        /// <summary>The cars in G13b (world): the north-east and the south-east corner, the doors to the west.</summary>
        public static readonly Vector3 T1Car = new Vector3(23.25f, Floor1Y, -32.25f), T2Car = new Vector3(23.25f, Floor1Y, -38.75f);
        /// <summary>The cars at the tops (world x and z; the floor at TopY): T1 on the north wall of E1, T2 on the west wall of E3.</summary>
        public static readonly Vector3 T1Top = new Vector3(152f, 0f, -21.25f), T2Top = new Vector3(151.25f, 0f, -61f);
        public const float CarHalf = 1.25f, CarWall = 2.3f, CarDoor = 1.4f;

        private static GameObject buildWorld;

        private static void ApplyTowers(Scene scene, GameObject world, bool whole, List<string> done, bool rebuild)
        {
            if (!whole) return;
            string retop = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRetop", "");
            if (retop.Length > 0 && Find(world, Reception) != null) done.Add(Retop(scene, world, retop.Split(',')));
            if (Find(world, Reception) == null)
            {
                // The old conference room keeps its place and its shell as the open offices: its id goes to the room on the tower.
                Room old = Find(world, Conference);
                if (old != null) RenameRoom(world, old, OpenOffices, "OPEN OFFICES");
                buildWorld = world;
                try
                {
                    BuildRooms(scene, world, TopSpecs(), null, _ => new Vector3(0f, TopY, -BuildShift), "the tops");
                    BuildRooms(scene, world, new List<RoomSpec> { RecordsSpec() }, null, _ => new Vector3(0f, RecordsY, -BuildShift), "the records floor");
                }
                finally { buildWorld = null; }
                TopLights(world);
                BridgeGlass(world);
                done.Add("the tops E1, E5, G12, E2, E3, E4 and the records floor T2b");
                if (old != null) done.Add(DressOpenOffices(world, old));
            }
            // The name sign of the old room came up with its things: the second sign of the first build goes.
            Room conference = Find(world, Conference);
            Transform second = conference != null ? conference.transform.Find("[Props]/G12_Sign_Name") : null;
            if (second != null && conference.transform.Find("[Props]/Sign_Name") != null) Object.DestroyImmediate(second.gameObject);
            Refill(world);
            // On a scene of the first build: the desk in front of the shortcut door of the open offices goes (DressOpenOffices).
            Room offices = Find(world, OpenOffices);
            if (offices != null)
                foreach (string name in new[] { "G25_Desk_7", "G25_Monitor_7", "G25_Chair_7" })
                {
                    Transform t = offices.transform.Find("[Props]/" + name);
                    if (t != null) { Object.DestroyImmediate(t.gameObject); Log.Add($"G25: {name} goes (it stood in front of the shortcut door)"); }
                }
            done.Add(EntranceLifts(world));
            TopLinks(world);
        }

        /// <summary>
        /// -gbRetop E1,E3: the reception or the suite again, alone, on a scene where the tops stand (their dress changed, so the camera
        /// search must run again). Only these two: each builds its own walls, and the one wall another room built (the suite's wall
        /// to the bridge) is claimed. The conference room never: its things came from the old room and a new build has none.
        /// The DUTY KEY goes back to the kitchen first; the story part (ApplyStory) then puts everything in the rooms again.
        /// </summary>
        private static string Retop(Scene scene, GameObject world, string[] ids)
        {
            ids = ids.Select(i => i.Trim()).Where(i => i == Reception || i == Suite).Distinct().ToArray();
            List<RoomSpec> specs = TopSpecs().Where(s => ids.Contains(s.Id)).ToList();
            if (specs.Count == 0) return "-gbRetop: only E1 and E3 build again alone";
            Room kitchen = Find(world, "G19");
            foreach (string id in ids)
            {
                Room room = Find(world, id);
                if (room == null) continue;
                if (kitchen != null)
                    foreach (ItemPickup p in room.GetComponentsInChildren<ItemPickup>(true))
                        if (p.name == "Duty_Key") p.transform.SetParent(MenuLoopSetup.EnsureChild(kitchen.gameObject, "[Props]").transform, true);
                Remove(world, id);
            }
            buildWorld = world;
            try
            {
                BuildRooms(scene, world, specs, ledger =>
                {
                    if (!ids.Contains(Suite)) return;
                    // The bridge built the wall between itself and the suite, with its doorway.
                    ledger.Claim(FloorTops, true, -56f + BuildShift, 151.85f, 156.15f);
                    ledger.Once($"lintel|{FloorTops}|z|{-56f + BuildShift:0.00}|{154f - 0.8f:0.00}");
                }, _ => new Vector3(0f, TopY, -BuildShift), "the tops again (" + string.Join(", ", ids) + ")");
            }
            finally { buildWorld = null; }
            TopLights(world);
            return "built again alone: " + string.Join(", ", ids);
        }

        // ── The specs ────────────────────────────────────────────────

        public static List<RoomSpec> TopSpecs() => new List<RoomSpec>
        {
            Spec(Reception, "THE EXECUTIVE RECEPTION", FloorTops, 150f, -36f, 156f, -20f, 4f, DressReception, D('S', 154f, Bridge), D('E', -23f, Offices), D('E', -31f, Conference)),
            Spec(Offices, "THE C-SUITE OFFICES", FloorTops, 156f, -26f, 166f, -20f, 3.5f, DressOffices, D('W', -23f, Reception)),
            Spec(Conference, "THE CONFERENCE ROOM", FloorTops, 156f, -36f, 166f, -26f, 3.5f, DressConference, D('W', -31f, Reception)),
            Spec(Bridge, "THE SKY BRIDGE", FloorTops, 152f, -56f, 156f, -36f, 3.2f, DressBridge, D('N', 154f, Reception), D('S', 154f, Suite)),
            Spec(Suite, "THE CHIEF'S SUITE", FloorTops, 150f, -72f, 159f, -56f, 4f, DressSuite, D('N', 154f, Bridge), D('E', -64f, ExecRooms)),
            Spec(ExecRooms, "THE EXECUTIVE ROOMS", FloorTops, 159f, -72f, 166f, -56f, 4f, DressExecRooms, D('W', -64f, Suite)),
        };

        public static RoomSpec RecordsSpec()
        {
            RoomSpec spec = Spec(Records, "THE RECORDS FLOOR", FloorRecords, 150f, -72f, 164f, -58f, 3.2f, DressRecords);
            spec.AuthoredCameras = true; // one camera down each aisle (DressRecords): the cells gave 44 cameras between the shelf rows
            return spec;
        }

        // ── Tower 1 ──────────────────────────────────────────────────

        private static void DressReception(DemoRoom r)
        {
            // The car of the lift T1 on the north wall, its door to the south. It is open: the palm let her in below.
            Car(r, r.Room.transform, r.Props.transform, r.Story.transform, "T1_Top", Reception, P(T1Top.x, 0f, T1Top.z), Vector3.back, T1TopPoint, T1CarPoint, "", "the lift down", "TOWER 1", "", 3.6f);
            // The car stands in the north wall: the slit west of it and the corner east of it are solid (the review of the first stills:
            // a camera for each of those dead floors showed mostly a wall). The east block stops at the jamb of the door to the offices.
            Material shaft = DemoRoom.Colour("wing_lift_shaft", new Color(0.21f, 0.21f, 0.23f));
            Fill(r.Room.transform, "E1_Lift_Fill_W", P(150.345f, 2f, -21.28f), new Vector3(0.69f, 4f, 2.56f), shaft);
            Fill(r.Room.transform, "E1_Lift_Fill_E", P(154.655f, 2f, -21.1f), new Vector3(2.69f, 4f, 2.2f), shaft);
            r.Prop("E1_Desk", P(151.4f, 0f, -29f), new Vector3(1.0f, 1.05f, 3.0f), 0.2f);
            r.Prop("E1_Desk_Chair", P(150.6f, 0f, -29f), new Vector3(0.55f, 0.9f, 0.55f), 0.12f);
            r.Prop("E1_Sofa", P(155.4f, 0f, -27f), new Vector3(0.9f, 0.7f, 2.4f), 0.16f);
            r.Prop("E1_Low_Table", P(154.3f, 0f, -27f), new Vector3(0.7f, 0.4f, 1.2f), 0.25f);
            r.Prop("E1_Plant", P(150.5f, 0f, -35.4f), new Vector3(0.5f, 1.4f, 0.5f), 0.3f);
            // The glass blocks glow on every wall (DEMO_PLAN §5.2b, E1): pale panels with no collider. The brass gear behind the desk.
            Material glow = DemoRoom.Colour("wing_glass_block", new Color(0.72f, 0.84f, 0.8f));
            Panel(r, "E1_Glow_W", P(150.18f, 2f, -30f), new Vector3(0.04f, 3.2f, 10f), glow);
            Panel(r, "E1_Glow_S", P(151.6f, 2f, -35.82f), new Vector3(2.6f, 3.2f, 0.04f), glow);
            Panel(r, "E1_Glow_E", P(155.82f, 2f, -27f), new Vector3(0.04f, 3.2f, 5.6f), glow);
            Panel(r, "E1_Gear", P(150.22f, 2.3f, -29f), new Vector3(0.05f, 0.9f, 0.9f), DemoRoom.Colour("wing_brass", new Color(0.72f, 0.6f, 0.32f)));
            r.Sign("E1_Sign_Reception", "EXECUTIVE FLOOR", P(154f, 3.2f, -36f + 0.17f), Vector3.forward, new Vector2(1.8f, 0.3f), 40);
            r.Sign("E1_Sign_Offices", "C-SUITE", P(156f - 0.17f, 2.6f, -23f), Vector3.left, new Vector2(0.9f, 0.24f), 34);
            r.Sign("E1_Sign_Conference", "CONFERENCE ROOM", P(156f - 0.17f, 2.6f, -31f), Vector3.left, new Vector2(1.5f, 0.24f), 34);
        }

        private static void DressOffices(DemoRoom r)
        {
            // Two offices side by side: a partition with a gap on the north side (the passage from the door).
            r.Box(r.Room, "E5_Partition", P(160.9f, 1.4f, -24.4f), new Vector3(0.12f, 2.8f, 3.2f), DemoRoom.Grey(0.3f));
            foreach ((string tag, float x) in new[] { ("A", 158.4f), ("B", 163.6f) })
            {
                r.Prop("E5_Desk_" + tag, P(x, 0f, -24.6f), new Vector3(1.8f, 0.76f, 0.8f), 0.18f);
                r.Prop("E5_Chair_" + tag, P(x, 0f, -25.4f), new Vector3(0.55f, 0.9f, 0.55f), 0.12f);
                r.Prop("E5_Monitor_" + tag, P(x + 0.4f, 0.76f, -24.7f), new Vector3(0.45f, 0.35f, 0.08f), 0.1f);
                r.Prop("E5_Shelf_" + tag, P(x + 1.6f, 0f, -25.7f), new Vector3(1.0f, 1.9f, 0.4f), 0.22f);
            }
            r.Prop("E5_Side_Table", P(163.2f, 0f, -20.5f), new Vector3(1.2f, 0.7f, 0.5f), 0.25f);
            r.Prop("E5_Plant", P(165.5f, 0f, -20.5f), new Vector3(0.45f, 1.3f, 0.45f), 0.3f);
        }

        // ── The conference room: the things of the old room move in ──

        /// <summary>
        /// The old room (12 x 6 m, its screen on the west wall, its door in the north wall) into the new one (10 x 10 m, its door in the
        /// west wall, opposite the middle of the table): a quarter turn, the screen wall on the south wall. A free thing moves 1.5 m
        /// to the screen (the table is in the middle of the 10 m now); a thing on a wall stays on that wall.
        /// </summary>
        private static void DressConference(DemoRoom r)
        {
            Room old = buildWorld != null ? Find(buildWorld, OpenOffices) : null;
            Transform props = old != null ? old.transform.Find("[Props]") : null;
            if (props == null) { Log.Add("G12: NO OLD CONFERENCE ROOM, the new room is empty"); return; }
            Vector3 o = old.transform.position;
            float x0 = o.x + old.rect.x, z0 = o.z + old.rect.y, x1 = o.x + old.rect.z, z1 = o.z + old.rect.w;
            var from = new Vector3(x0 + 5f, o.y, (z0 + z1) * 0.5f);
            Vector3 to = P(161f, 0f, -31f);
            Quaternion turn = Quaternion.Euler(0f, -90f, 0f);
            const float near = 0.75f;
            Vector3 Map(Vector3 p)
            {
                bool w = p.x - x0 < near, e = x1 - p.x < near, n = z1 - p.z < near, s = p.z - z0 < near;
                float x = p.x, z = p.z;
                if (e) x -= 2f;
                else if (!w) x = Mathf.Clamp(x - 1.5f, x0 + 0.9f, x0 + 9.6f);
                if (n) z += 2f;
                if (s) z -= 2f;
                return to + turn * (new Vector3(x, p.y, z) - from);
            }
            int moved = 0;
            foreach (Transform t in Kids(props))
            {
                if (t.name.StartsWith("FireDoor") || t.name.StartsWith("[")) continue; // the shortcut door to the server room and the sprinklers stay
                Vector3 p = Map(t.position);
                t.SetParent(r.Props.transform, true);
                t.SetPositionAndRotation(p, turn * t.rotation);
                moved++;
            }
            // The Puritas copy at the plan's place, by the east wall. It travels (the art puzzle): the cull never hides it.
            Transform copy = r.Props.transform.Find("Copy_Puritas");
            if (copy != null)
            {
                copy.position = P(164.3f, copy.position.y, -28f);
                MenuLoopSetup.EnsureComponent<Rideable>(copy.gameObject);
            }
            // The homage to Network again (Bruno, 2026-11-14): the low camera at the head of the table, down its length to the slide.
            // The table runs north to south now, its head at the north end.
            Vector3 head = Map(new Vector3(x0 + 10.2f, o.y + 0.95f, from.z - 0.25f)), slide = Map(new Vector3(x0 + 0.5f, o.y + 1.25f, from.z));
            Vector3 zone = Map(new Vector3(x0 + 4.25f, o.y + 1.5f, from.z));
            r.ExtraCamera("table", head, slide, 52f, zone, new Vector3(5.6f, 3f, 3.5f));
            Log.Add($"G12: {moved} things of the old conference room moved to tower 1");
        }

        /// <summary>The old conference room on floor 1 is the open offices (CANON, round 778: filler, minor documents later): desks in two rows.</summary>
        private static string DressOpenOffices(GameObject world, Room room)
        {
            Transform props = room.transform.Find("[Props]"), cams = room.transform.Find("[Cameras]");
            Vector3 o = room.transform.position;
            float x0 = o.x + room.rect.x, z0 = o.z + room.rect.y, x1 = o.x + room.rect.z, z1 = o.z + room.rect.w, zc = (z0 + z1) * 0.5f;
            // The two cameras at the table go with the table (their zones took the room from the cell cameras).
            foreach (string tag in new[] { "table", "side" })
                foreach (string n in new[] { $"Cam_{OpenOffices}_{tag}", $"Zone_{OpenOffices}_{tag}", $"ShotPoint_Cam_{OpenOffices}_{tag}" })
                {
                    Transform t = cams != null ? cams.Find(n) : null;
                    if (t == null) t = room.transform.Find(n);
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                }
            Material desk = DemoRoom.Grey(0.25f), dark = DemoRoom.Grey(0.1f), chair = DemoRoom.Grey(0.15f);
            int n2 = 0;
            foreach (float z in new[] { zc + 1.55f, zc - 1.55f })
                for (float x = x0 + 2.4f; x < x1 - 1.6f; x += 2.6f, n2++)
                {
                    float y = o.y;
                    float back = z > zc ? 1f : -1f; // the chair on the wall side, the aisle in the middle
                    // No desk in front of the shortcut door to the server room (the east wall, south of the middle): the desk left
                    // 0.95 m to the wall, and the NavMesh did not reach the door (the NavMesh proof of 2026-12-18).
                    if (z < zc && x > x1 - 2.2f) continue;
                    Block(props, $"G25_Desk_{n2}", new Vector3(x, y + 0.38f, z), new Vector3(1.4f, 0.76f, 0.7f), desk);
                    Block(props, $"G25_Monitor_{n2}", new Vector3(x, y + 0.95f, z - back * 0.15f), new Vector3(0.45f, 0.34f, 0.08f), dark, false);
                    Block(props, $"G25_Chair_{n2}", new Vector3(x, y + 0.45f, z + back * 0.75f), new Vector3(0.5f, 0.9f, 0.5f), chair);
                }
            RoomKit.Sign(props.gameObject, "G25_Sign_Name", "OPEN OFFICES", new Vector3(x0 + 3.2f, o.y + 2.3f, z1 - 0.17f), Vector3.back, new Vector2(1.5f, 0.3f), 40);
            return $"the open offices G25 in the old conference room ({n2} desks)";
        }

        /// <summary>A room takes a new id: its root, its title, and every room and camera that names it.</summary>
        internal static void RenameRoom(GameObject world, Room room, string id, string title)
        {
            string was = room.id;
            room.id = id;
            room.title = title;
            room.gameObject.name = $"[{id}]";
            EditorUtility.SetDirty(room);
            foreach (Room r in world.GetComponentsInChildren<Room>(true))
            {
                bool changed = false;
                for (int i = 0; i < r.neighbours.Length; i++) if (r.neighbours[i] == was) { r.neighbours[i] = id; changed = true; }
                for (int i = 0; i < r.exits.Length; i++) if (r.exits[i].to == was) { r.exits[i].to = id; changed = true; }
                if (changed) EditorUtility.SetDirty(r);
            }
            foreach (FixedCamera c in world.GetComponentsInChildren<FixedCamera>(true))
            {
                if (c.sees == null || !c.sees.Contains(was)) continue;
                c.sees = c.sees.Select(s => s == was ? id : s).ToArray();
                EditorUtility.SetDirty(c);
            }
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            {
                bool camera = t.parent != null && (t.parent.name == "[Cameras]" || t.parent.parent != null && t.parent.parent.name == "[Cameras]");
                if (!camera && !(t.parent == room.transform && t.name.StartsWith("ShotPoint_"))) continue;
                if (!t.name.Contains($"_{was}_")) continue;
                t.name = t.name.Replace($"_{was}_", $"_{id}_");
                if (t.TryGetComponent(out FixedCamera fc)) { fc.cameraName = t.name; EditorUtility.SetDirty(fc); }
            }
            Log.Add($"the room {was} is {id} now ({title})");
        }

        // ── The sky bridge and tower 2 ───────────────────────────────

        private static void DressBridge(DemoRoom r)
        {
            // A walkway of glass and steel: the side walls and the roof are glass, with steel posts and a rail. Nobody (the two guards of
            // the key: Act1Wing.Story.cs). The rain on the glass: for the art pass.
            Material steel = DemoRoom.Colour("wing_lift_steel", new Color(0.62f, 0.64f, 0.68f));
            for (float z = -55f; z <= -37f; z += 3f)
                foreach (float x in new[] { 152.2f, 155.8f })
                    Panel(r, $"E2_Post_{x:0}_{-z:0}", P(x, 1.6f, z), new Vector3(0.1f, 3.2f, 0.1f), steel);
            foreach (float x in new[] { 152.22f, 155.78f })
                Panel(r, $"E2_Rail_{x:0}", P(x, 1.0f, -46f), new Vector3(0.05f, 0.05f, 19.6f), steel);
            for (float z = -55f; z <= -37f; z += 3f) Panel(r, $"E2_Beam_{-z:0}", P(154f, 3.12f, z), new Vector3(3.7f, 0.1f, 0.1f), steel);
        }

        /// <summary>The side walls and the roof of the bridge are glass (after the build: the kit makes the shell after the dressing).</summary>
        private static void BridgeGlass(GameObject world)
        {
            Room bridge = Find(world, Bridge);
            Transform shell = bridge != null ? bridge.transform.Find("[Room]") : null;
            if (shell == null) return;
            Material glass = DemoRoom.Glass("wing_bridge_glass", new Color(0.5f, 0.66f, 0.82f), 0.2f);
            foreach (Renderer wall in shell.GetComponentsInChildren<Renderer>(true))
                if (wall.name.StartsWith("Wall_E") || wall.name.StartsWith("Wall_W") || wall.name == "Ceiling")
                {
                    wall.sharedMaterial = glass;
                    wall.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
        }

        private static void DressSuite(DemoRoom r)
        {
            // From the bridge door: the private dining room, the office (the desk with the safe), the bedroom in the south-east corner.
            Car(r, r.Room.transform, r.Props.transform, r.Story.transform, "T2_Top", Suite, P(T2Top.x, 0f, T2Top.z), Vector3.right, T2TopPoint, T2CarPoint, T2Open, "the lift down", "TOWER 2", "OUT OF\nSERVICE", 3.6f);
            // The corner between the car and the north wall is solid: the car hid that floor from every camera of the room.
            Fill(r.Room.transform, "E3_Lift_Fill_N", P(151.28f, 2f, -57.845f), new Vector3(2.56f, 4f, 3.69f), DemoRoom.Colour("wing_lift_shaft", new Color(0.21f, 0.21f, 0.23f)));
            // The tall mirror hangs on the north wall, across the room from the desk (the scan C14: Act1Wing.Story.cs).
            r.Prop("E3_Dining_Table", P(157f, 0f, -61f), new Vector3(1.1f, 0.75f, 2.4f), 0.14f);
            foreach (float z in new[] { -60.2f, -61.8f })
            {
                r.Prop($"E3_Dining_Chair_E{-z:0}", P(158f, 0f, z), new Vector3(0.5f, 0.9f, 0.5f), 0.12f);
                r.Prop($"E3_Dining_Chair_W{-z:0}", P(156f, 0f, z), new Vector3(0.5f, 0.9f, 0.5f), 0.12f);
            }
            r.Prop("E3_Desk", P(154f, 0f, -68f), new Vector3(2.2f, 0.78f, 1.0f), 0.12f);
            r.Prop("E3_Desk_Chair", P(154f, 0f, -69f), new Vector3(0.6f, 1.0f, 0.6f), 0.1f);
            r.Prop("E3_Bookcase", P(150.4f, 0f, -66.5f), new Vector3(0.5f, 2.2f, 3.0f), 0.2f);
            r.Prop("E3_Bed", P(157.6f, 0f, -70.6f), new Vector3(2.0f, 0.55f, 1.7f), 0.6f);
            r.Prop("E3_Night_Table", P(156.2f, 0f, -71.4f), new Vector3(0.5f, 0.55f, 0.5f), 0.25f);
            r.Box(r.Room, "E3_Bed_Screen", P(155.75f, 0.65f, -70.3f), new Vector3(0.08f, 1.3f, 2.6f), DemoRoom.Grey(0.28f));
            // The fire stair in the south-west corner: a door in the south wall, down to the records floor (a fade).
            Stair(r, "E3_Stair", P(151.5f, 0f, -72f), Vector3.forward, StairTopPoint, StairRecordsPoint, "the fire stair down", "FIRE STAIR\nRECORDS");
            r.Sign("E3_Sign_Suite", "OFFICE OF THE CHIEF EXECUTIVE", P(154f, 3.2f, -56f - 0.17f), Vector3.back, new Vector2(2.6f, 0.3f), 36);
            r.Sign("E3_Sign_Rooms", "EXECUTIVE ROOMS", P(159f - 0.17f, 2.6f, -64f), Vector3.left, new Vector2(1.5f, 0.24f), 34);
        }

        private static void DressExecRooms(DemoRoom r)
        {
            // Three guest rooms behind low partitions (1.3 m: the cameras see over them), beds: the cover of the fight with the three
            // power armours (optional).
            r.Box(r.Room, "E4_Partition_A", P(163.2f, 0.65f, -61.3f), new Vector3(5.4f, 1.3f, 0.14f), DemoRoom.Grey(0.3f));
            r.Box(r.Room, "E4_Partition_B", P(163.2f, 0.65f, -66.7f), new Vector3(5.4f, 1.3f, 0.14f), DemoRoom.Grey(0.3f));
            r.Prop("E4_Bed_A", P(164.6f, 0f, -58.6f), new Vector3(2.0f, 0.55f, 1.6f), 0.6f);
            r.Prop("E4_Bed_B", P(164.6f, 0f, -69.8f), new Vector3(2.0f, 0.55f, 1.6f), 0.6f);
            r.Prop("E4_Trolley", P(161f, 0f, -57.2f), new Vector3(1.0f, 0.9f, 0.5f), 0.45f);
            r.Prop("E4_Bed_C", P(164.6f, 0f, -64f), new Vector3(2.0f, 0.55f, 1.6f), 0.6f);
        }

        private static void DressRecords(DemoRoom r)
        {
            // Four rows of records shelves (the plan: x 4 + 2.5 i, z 3 to 11 in its frame), a reading table, the stair door in the north wall.
            for (int i = 0; i < 4; i++)
                r.Prop($"T2b_Shelves_{i}", P(157f, 0f, -62.4f - i * 2.5f), new Vector3(8f, 2.2f, 0.8f), 0.22f);
            r.Prop("T2b_Reading_Table", P(163.1f, 0f, -64.9f), new Vector3(1.0f, 0.75f, 1.8f), 0.3f);
            r.Prop("T2b_Reading_Chair", P(163.1f, 0f, -66.25f), new Vector3(0.5f, 0.9f, 0.5f), 0.15f);
            r.Prop("T2b_Card_Cabinet", P(163.3f, 0f, -59.2f), new Vector3(1.0f, 1.3f, 1.8f), 0.25f);
            // One camera for each aisle, on the west wall, all looking east (the 180 rule): the rows are 2.2 m high, so only a camera
            // that looks down an aisle shows its floor. The zones are the bands between the middles of the rows.
            float[] edges = { -58f, -62.4f, -64.9f, -67.4f, -69.9f, -72f };
            for (int i = 0; i < edges.Length - 1; i++)
            {
                float a = edges[i + 1], b = edges[i], zc = i == 0 ? -60.2f : i == edges.Length - 2 ? -71.05f : (a + b) * 0.5f;
                r.ExtraCamera("aisle" + i, P(150.4f, 2.85f, zc), P(154.47f, 0f, zc), 70f, P(157f, 1.5f, (a + b) * 0.5f), new Vector3(14f, 3f, b - a));
            }
            Stair(r, "T2b_Stair", P(152.5f, 0f, -58f), Vector3.back, StairRecordsPoint, StairTopPoint, "the fire stair up", "FIRE STAIR\nTO THE SUITE");
            r.Sign("T2b_Sign_Name", "RECORDS. AUTHORISED STAFF ONLY.", P(157f, 2.7f, -58f - 0.17f), Vector3.back, new Vector2(2.6f, 0.3f), 36);
        }

        /// <summary>The lamps of the tops (the greybox: point lights for the figures and the moved art).</summary>
        private static void TopLights(GameObject world)
        {
            Color warm = new Color(1f, 0.87f, 0.68f), cold = new Color(0.62f, 0.74f, 1f), white = new Color(1f, 0.96f, 0.9f);
            foreach ((string id, Color c, float power, Vector3[] at) in new[]
            {
                (Reception, warm, 2.6f, new[] { new Vector3(153f, 3.4f, -24f), new Vector3(153f, 3.4f, -30f), new Vector3(153f, 3.4f, -34f) }),
                (Offices, white, 2.4f, new[] { new Vector3(158.5f, 3f, -23f), new Vector3(163.5f, 3f, -23f) }),
                (Conference, warm, 3.2f, new[] { new Vector3(161f, 3f, -28.5f), new Vector3(161f, 3f, -31f), new Vector3(161f, 3f, -33.5f) }),
                (Bridge, cold, 1.6f, new[] { new Vector3(154f, 2.8f, -40f), new Vector3(154f, 2.8f, -46f), new Vector3(154f, 2.8f, -52f) }),
                (Suite, warm, 2.6f, new[] { new Vector3(154.5f, 3.4f, -59.5f), new Vector3(154.5f, 3.4f, -64.5f), new Vector3(154.5f, 3.4f, -69.5f) }),
                (ExecRooms, white, 2.4f, new[] { new Vector3(162.5f, 3.4f, -58.8f), new Vector3(162.5f, 3.4f, -64f), new Vector3(162.5f, 3.4f, -69.4f) }),
                (Records, cold, 2.2f, new[] { new Vector3(153f, 2.8f, -62f), new Vector3(159f, 2.8f, -61f), new Vector3(159f, 2.8f, -68.5f), new Vector3(153f, 2.8f, -69f) }),
            })
                for (int i = 0; i < at.Length; i++) Lamp(Find(world, id), "Lamp_" + i, at[i], c, power, 9f);
        }

        // ── The lifts ────────────────────────────────────────────────

        /// <summary>
        /// A lift car: four walls of 2.3 m with no roof (the camera over it looks in, as the car of the foyer), a doorway in the side
        /// of out, a leaf that a flag takes away (none: the car is open), the arrival point, the button on the back wall, the box of
        /// the cargo, a sign over the door, a camera with its zone. centre: the floor point in the middle of the car, in the frame of
        /// the scene now. A ride goes to the point named to.
        /// </summary>
        internal static void Car(DemoRoom r, Transform shell, Transform props, Transform story, string name, string roomId, Vector3 centre, Vector3 outDir, string point, string to, string flag, string thing, string words, string shutWords, float camHeight)
        {
            Vector3 d = outDir.normalized, side = Vector3.Cross(Vector3.up, d);
            Quaternion turn = Quaternion.LookRotation(d, Vector3.up);
            Material steel = DemoRoom.Colour("wing_lift_steel", new Color(0.62f, 0.64f, 0.68f)), dark = DemoRoom.Colour("wing_lift_door", new Color(0.3f, 0.32f, 0.36f));
            Vector3 up = Vector3.up * CarWall * 0.5f;
            float jamb = CarHalf - CarDoor * 0.5f;
            Block(shell, name + "_Wall_Back", centre - d * CarHalf + up, new Vector3(CarHalf * 2f + 0.12f, CarWall, 0.12f), steel).transform.rotation = turn;
            foreach (float s in new[] { -1f, 1f })
            {
                Block(shell, name + (s < 0f ? "_Wall_L" : "_Wall_R"), centre + side * s * CarHalf + up, new Vector3(0.12f, CarWall, CarHalf * 2f + 0.12f), steel).transform.rotation = turn;
                Block(shell, name + (s < 0f ? "_Jamb_L" : "_Jamb_R"), centre + d * CarHalf + side * s * (CarDoor * 0.5f + jamb * 0.5f) + up, new Vector3(jamb, CarWall, 0.12f), steel).transform.rotation = turn;
            }
            if (!string.IsNullOrEmpty(flag))
            {
                GameObject gateObj = MenuLoopSetup.EnsureChild(story.gameObject, name + "_Gate");
                FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(gateObj);
                gate.flag = flag;
                gate.showWhenRaised = false;
                gate.waitUnseen = false;
                GameObject leaf = Block(gateObj.transform, name + "_Door", centre + d * CarHalf + up, new Vector3(CarDoor, CarWall, 0.08f), dark);
                leaf.transform.rotation = turn;
                DemoRoom.Carve(leaf);
                if (!string.IsNullOrEmpty(shutWords))
                    RoomKit.Sign(gateObj, name + "_Sign_Shut", shutWords, centre + d * (CarHalf + 0.06f) + Vector3.up * 1.45f, d, new Vector2(0.9f, 0.5f), 40);
            }
            RoomKit.Sign(props.gameObject, name + "_Sign", words, centre + d * (CarHalf + 0.08f) + side * (CarDoor * 0.5f + jamb * 0.5f) + Vector3.up * 1.75f, d, new Vector2(jamb - 0.06f, 0.2f), 26);
            GameObject arrive = MenuLoopSetup.EnsureChild(story.gameObject, point);
            arrive.transform.SetPositionAndRotation(centre + Vector3.up * 0.05f, turn);
            GameObject button = MenuLoopSetup.EnsureChild(props.gameObject, name + "_Button");
            button.transform.SetPositionAndRotation(centre - d * (CarHalf - 0.2f) + side * 0.6f + Vector3.up * 1.2f, turn);
            Block(button.transform, "Plate", button.transform.position - d * 0.1f, new Vector3(0.18f, 0.3f, 0.04f), DemoRoom.Colour("wing_brass", new Color(0.72f, 0.6f, 0.32f)), false).transform.rotation = turn;
            LiftRide ride = MenuLoopSetup.EnsureComponent<LiftRide>(button);
            ride.destination = to;
            ride.requiredFlag = flag ?? "";
            ride.thing = thing;
            ride.range = 1.6f;
            ride.needsSight = true;
            ride.car = arrive.transform;
            GameObject cargo = MenuLoopSetup.EnsureChild(button, "Cargo");
            cargo.layer = 2; // Ignore Raycast
            cargo.transform.SetPositionAndRotation(centre + Vector3.up * 1.2f, turn);
            BoxCollider box = MenuLoopSetup.EnsureComponent<BoxCollider>(cargo);
            box.isTrigger = true;
            box.size = new Vector3(CarHalf * 2f - 0.2f, 2.4f, CarHalf * 2f - 0.2f);
            ride.cargo = box;
            EditorUtility.SetDirty(ride);
            // The camera over the door side of the car, down into it over the walls. Its zone is the car.
            // In the main entrance the frame pass of the level moves this camera off the hall wall beside the car (Act1Wing.FrameOnlyRooms).
            Vector3 cam = centre + d * 1.0f + Vector3.up * camHeight, look = centre - d * 0.55f + Vector3.up * 0.2f;
            Vector3 zoneAt = centre + Vector3.up * 1.5f, zoneSize = new Vector3(CarHalf * 2f - 0.1f, 3f, CarHalf * 2f - 0.1f);
            if (r != null) { r.ExtraCamera(name, cam, look, 64f, zoneAt, zoneSize); return; }
            GameObject camRoot = MenuLoopSetup.EnsureChild(shell.parent.gameObject, "[Cameras]");
            FixedCamera fc = MenuLoopSetup.EnsureFixedCamera(camRoot, $"Cam_{roomId}_{name}", cam, look, 64f);
            MenuLoopSetup.EnsureCameraZone(camRoot, $"Zone_{roomId}_{name}", zoneAt, zoneSize, fc, 3);
            MenuLoopSetup.EnsureComponent<CameraSight>(fc.gameObject);
            MenuLoopSetup.EnsureShotPoints(new[] { fc });
        }

        /// <summary>A fire stair as a door in a wall: the key at it goes to the other floor (a fade). at: the floor point in the doorway, on the wall line.</summary>
        private static void Stair(DemoRoom r, string name, Vector3 at, Vector3 inward, string point, string to, string thing, string words)
        {
            Vector3 d = inward.normalized;
            Quaternion turn = Quaternion.LookRotation(d, Vector3.up);
            GameObject door = r.Box(r.Props, name + "_Door", at + d * 0.19f + Vector3.up * 1.05f, new Vector3(1.0f, 2.1f, 0.06f), DemoRoom.Colour("wing_stair_door", new Color(0.5f, 0.16f, 0.12f)));
            door.transform.rotation = turn;
            r.Sign(name + "_Sign", words, at + d * 0.18f + Vector3.up * 2.4f, d, new Vector2(1.1f, 0.4f), 30);
            GameObject arrive = MenuLoopSetup.EnsureChild(r.Story, point);
            arrive.transform.SetPositionAndRotation(at + d * 1.1f + Vector3.up * 0.05f, turn);
            LiftRide ride = MenuLoopSetup.EnsureComponent<LiftRide>(door);
            ride.destination = to;
            ride.requiredFlag = "";
            ride.thing = thing;
            ride.range = 1.5f;
            EditorUtility.SetDirty(ride);
        }

        /// <summary>The two cars in the east corners of the main entrance G13b, their doors to the west.</summary>
        private static string EntranceLifts(GameObject world)
        {
            Room g13b = Find(world, Entrance);
            if (g13b == null) return "";
            Transform shell = g13b.transform.Find("[Room]"), props = g13b.transform.Find("[Props]"), story = MenuLoopSetup.EnsureChild(g13b.gameObject, "[Story]").transform;
            if (shell.Find("T1_Wall_Back") != null) return "";
            // The things of the hall that stand in the cars leave (a bench and a bag in each corner, a wheelchair, the water cooler).
            int off = 0;
            foreach (Transform t in Kids(props))
            {
                Vector3 p = t.position;
                if (t.name.StartsWith("Frame") || p.y > Floor1Y + CarWall) continue;
                foreach (Vector3 c in new[] { T1Car, T2Car })
                    if (Mathf.Abs(p.x - c.x) < CarHalf + 0.35f && Mathf.Abs(p.z - c.z) < CarHalf + 0.35f)
                    {
                        t.gameObject.SetActive(false);
                        Log.Add($"G13b: {t.name} stood in a lift car: off");
                        off++;
                    }
            }
            Car(null, shell, props, story, "T1", Entrance, T1Car, Vector3.left, T1CarPoint, T1TopPoint, T1Open, "the lift up", "TOWER 1", "", 3.8f);
            Car(null, shell, props, story, "T2", Entrance, T2Car, Vector3.left, T2CarPoint, T2TopPoint, T2Open, "the lift up", "TOWER 2", "OUT OF\nSERVICE", 3.8f);
            return $"the lift cars T1 and T2 in the main entrance G13b ({off} things of the hall off)";
        }

        /// <summary>What the cameras of the tops see until the sight bake says more, and the travel marker of the small Modesty.</summary>
        private static void TopLinks(GameObject world)
        {
            foreach (string id in TopIds.Append(Records))
            {
                Room r = Find(world, id);
                if (r == null) continue;
                foreach (FixedCamera c in r.GetComponentsInChildren<FixedCamera>(true))
                {
                    if (c.sees != null && c.sees.Length > 0) continue;
                    c.sees = new[] { id }.Concat(r.neighbours).Distinct().ToArray();
                    MenuLoopSetup.EnsureComponent<CameraSight>(c.gameObject);
                    EditorUtility.SetDirty(c);
                }
            }
            // A statue copy travels through rooms that do not see its own room: the cull never hides it (the marker of a thing that travels).
            Room cold = Find(world, Cold);
            if (cold != null)
                foreach (HandTruckLoad load in cold.GetComponentsInChildren<HandTruckLoad>(true)) MenuLoopSetup.EnsureComponent<Rideable>(load.gameObject);
        }

        // ── Plain boxes outside the room kit ─────────────────────────

        /// <summary>A plain box at a place of the scene (the frame of the scene now), under a parent of scale one.</summary>
        internal static GameObject Block(Transform parent, string name, Vector3 centre, Vector3 size, Material material, bool collider = true)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, true);
            box.transform.SetPositionAndRotation(centre, Quaternion.identity);
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        /// <summary>
        /// A solid part of a room, as slabs of 0.9 m at most along x. The NavMesh bake sees the faces of a box, not its volume: the
        /// floor inside one big box kept a patch of mesh that no path reaches (the NavMesh proof of 2026-12-18, the corner beside the
        /// T2 car). Inside a slab this thin the agent radius (0.5 m) leaves no mesh. The solid cells of the foyer use the same rule.
        /// </summary>
        internal static void Fill(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(size.x / 0.9f));
            float w = size.x / n;
            for (int i = 0; i < n; i++)
                Block(parent, n == 1 ? name : name + "_" + i, centre + new Vector3(-size.x * 0.5f + w * (i + 0.5f), 0f, 0f), new Vector3(w, size.y, size.z), material);
        }

        /// <summary>On a scene of the first build: a filler that is one big box becomes slabs (Fill).</summary>
        private static void Refill(GameObject world)
        {
            foreach ((string id, string name) in new[] { (Reception, "E1_Lift_Fill_E"), (Suite, "E3_Lift_Fill_N") })
            {
                Room room = Find(world, id);
                Transform old = room != null ? room.transform.Find("[Room]/" + name) : null;
                if (old == null || old.localScale.x <= 0.9f) continue;
                Vector3 centre = old.position, size = old.lossyScale;
                Material material = old.GetComponent<Renderer>().sharedMaterial;
                Transform parent = old.parent;
                Object.DestroyImmediate(old.gameObject);
                Fill(parent, name, centre, size, material);
                Log.Add($"{id}: {name} is slabs now (no NavMesh patch inside a solid)");
            }
        }

        /// <summary>A plain box of a room of the kit with no collider and no shadow (a panel on a wall, a post).</summary>
        internal static GameObject Panel(DemoRoom r, string name, Vector3 centre, Vector3 size, Material material)
        {
            GameObject box = r.Box(r.Props, name, centre, size, material);
            Collider c = box.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            box.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return box;
        }
    }
}
#endif
