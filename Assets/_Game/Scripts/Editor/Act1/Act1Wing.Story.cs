#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Boss;
using GlorifiedBody.Combat;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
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
    /// The gameplay of the act 1 expansion (round 778, greybox): the gates, the key, the spawns, the logs and the scans.
    /// Every part works in the world frame on the rooms that stand, and every part can run again (it removes what it made).
    ///
    ///   the wing door     SquadFallen on the squad of the Dining Hall raises act1_g18_fallen. A TriggerSpawn then raises
    ///                     act1_wing_open: the fire door of the wing opens (FireDoor.openFlag), a fireteam of four stands in
    ///                     the wing, and the nurse behind the glass of the door goes.
    ///   the palm          the bed of the executive in P4 (the gurney's parts, BedRider keeps him on it, alive or dead), and
    ///                     the palm reader at the lift T1 in the main entrance (PalmReader raises act1_t1_palm).
    ///   the safe          E3: the mirror on the north wall (the scan C14), the desk safe (DeskSafe, 7349), and in it the
    ///                     DUTY KEY (the pickup of the kitchen G19, moved) and L56. A beat of E3 raises the key's flag.
    ///   the spawns        after the key: four soldiers at the east end of the main entrance, two guards on the sky bridge.
    ///                     After the release: the living men of the first fireteam hold the sector C door (PostReturn).
    ///                     E4: three power armours on a post. T2b: four guards on a post. U0: two grabbers.
    ///   the store         W17: three rolling shelves on a rail (RailShelf) over three pills. PROPOSED.
    ///   the words         the logs L50 to L67 and the scans C14 to C17 at their places (DEMO_PLAN §8 and §9). The audio
    ///                     logs L63 to L66 and the spoken V1 show their brief as placeholder text (round 775).
    ///
    /// Every number and every place here is PROPOSED.
    /// </summary>
    public static partial class Act1Wing
    {
        /// <summary>The second wind pill of E4, by the north edge of the bed B: within 1.2 m of the floor she walks.</summary>
        internal static readonly Vector3 E4PillPlace = new Vector3(164.9f, TopY + 0.72f, -69.35f);

        public const string HallFallen = "act1_g18_fallen", WingOpen = "act1_wing_open";
        public const string SafeOpen = "act1_e3_safe_open", KeyBeat = "act1_e3_key_beat";
        public const string HallTeam = "act1_g13b_team", BridgeGuards = "act1_e2_guards";
        public const string NeverFlag = "act1_post_never"; // a post with no end
        public const string ExecutiveName = "P4_Executive", BedName = "P4_Bed", PalmName = "G13b_T1_Palm", SafeName = "E3_Safe";
        public const string WingTeamName = "P1_Wing_Team", HallTeamName = "G13b_Key_Team", BridgeTeamName = "E2_Key_Guards";
        public const string DoorHoldName = "G5_Sector_C_Hold", GrabbersName = "U0_Grabbers";
        // Round 785: the four spots at the sector C door (world x and z, the yaw), the plain new man of each spot, and the flags.
        public const string DoorMenName = "G5_Door_Men", DoorSpotFlag = "act1_g5_spot_", DoorGrenadierFlag = "act1_g5_grenadier";
        public static readonly (float x, float z, float yaw)[] DoorSpots = { (30.25f, -45.25f, 340f), (31.75f, -44.75f, 0f), (33.25f, -44.75f, 0f), (34.75f, -45.25f, 20f) };
        public static readonly string[] DoorKinds = { "soldier_rifle", "soldier_rifle", "soldier_shield", "soldier_rifle" };
        public const string SafeCode = "7349";
        private const string Made = "R778"; // the name of the group of plain things this file makes in a room

        public static readonly string[] FirstTeam = { "Soldier_Pair1_A", "Soldier_Pair1_B", "Soldier_Pair2_A", "Soldier_Pair2_B" };

        private static void ApplyStory(Scene scene, GameObject world, bool whole, List<string> done)
        {
            Room w17 = Find(world, "W17");
            if (w17 != null) done.Add(StorePuzzle(w17));
            if (!whole || Find(world, Corridor) == null || Find(world, Suite) == null) return;
            done.Add(WingGate(world));
            done.Add(ExecutiveBed(world));
            done.Add(Palm(world));
            done.Add(Safe(world));
            done.Add(KeySpawns(world));
            done.Add(Posts(world));
            done.Add(Tunnel(world));
            done.Add(Words(world));
        }

        // ── Small makers (the world frame) ───────────────────────────

        private static GameObject Part(Room room, string part) => MenuLoopSetup.EnsureChild(room.gameObject, part);

        /// <summary>A new, empty group under the parent, at the world's origin: what stood under that name goes.</summary>
        private static GameObject Fresh(GameObject parent, string name)
        {
            Transform old = parent.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, true);
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return g;
        }

        private static GameObject Gate(GameObject parent, string name, string flag, bool showWhenRaised, bool waitUnseen)
        {
            GameObject g = Fresh(parent, name);
            FlagGate gate = g.AddComponent<FlagGate>();
            gate.flag = flag;
            gate.showWhenRaised = showWhenRaised;
            gate.waitUnseen = waitUnseen;
            return g;
        }

        private static ItemPickup Pick(GameObject parent, string name, ItemDefinition item, Vector3 at, Vector3 size, float yaw = 0f)
        {
            Transform old = parent.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject obj = ItemAssets.Pickup(parent, name, item, PrimitiveType.Cube, Vector3.zero, size, Quaternion.identity);
            obj.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return obj.GetComponent<ItemPickup>();
        }

        private static ItemPickup Pill(GameObject parent, string name, DrugType type, Vector3 at)
        {
            Transform old = parent.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject obj = ItemAssets.Pickup(parent, name, ItemAssets.Drug(type), PrimitiveType.Capsule, Vector3.zero, Vector3.one * 0.3f, Quaternion.identity);
            obj.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, 90f));
            return obj.GetComponent<ItemPickup>();
        }

        private static Scannable ScanAt(GameObject parent, string name, Vector3 at, string id, string caption, string flag)
        {
            GameObject obj = Fresh(parent, name);
            obj.transform.position = at;
            Scannable scan = obj.AddComponent<Scannable>();
            scan.scanId = id;
            scan.caption = caption;
            scan.image = TutorialSetup.EnsureScanImage();
            scan.range = Scannable.DefaultRange;
            scan.raiseFlag = flag;
            return scan;
        }

        private static TriggerSpawn Trigger(GameObject story, string name, string flag, Transform group, params string[] needFlags)
        {
            TriggerSpawn t = Fresh(story, name).AddComponent<TriggerSpawn>();
            t.flag = flag;
            t.needFlags = needFlags;
            t.group = group;
            return t;
        }

        private static Material Mat(string id, float r, float g, float b) => DemoRoom.Colour("wing_" + id, new Color(r, g, b));

        /// <summary>The text of a log of §8. An audio log shows its brief (round 775).</summary>
        private static ItemDefinition PlanLog(string id, string name, bool audio = false)
        {
            string text = DemoPlan.Log(id, $"PLACEHOLDER ({id}): the words are in DEMO_PLAN §8.");
            if (audio) text = $"PLACEHOLDER ({id}, an audio log; round 775): {text}";
            string slug = System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant().Replace("'", ""), "[^a-z0-9]+", "_").Trim('_');
            if (slug.StartsWith("the_")) slug = slug.Substring(4);
            else if (slug.StartsWith("a_")) slug = slug.Substring(2);
            return DemoItems.Log(id.ToLowerInvariant() + "_" + slug, name, text);
        }

        // ── The wing door ────────────────────────────────────────────

        private static string WingGate(GameObject world)
        {
            Room g18 = Find(world, "G18"), p0 = Find(world, Lobby), p1 = Find(world, Corridor), p2 = Find(world, Bay), p5 = Find(world, Station);
            if (g18 == null || p0 == null || p1 == null) return "";
            Transform squad = g18.transform.Find("[Figures]/" + DemoDining.TeamGroup);
            GameObject hallStory = Part(g18, "[Story]");
            SquadFallen fallen = Fresh(hallStory, "G18_Squad_Fallen").AddComponent<SquadFallen>();
            fallen.squad = squad;
            fallen.flag = HallFallen;
            fallen.needFlags = new[] { DemoDining.ArmourFlag }; // the armour steps out at three standing: the hall falls only after it

            // The fireteam that sweeps the wing: four soldiers behind a gate, at the marks of the plan.
            GameObject team = Gate(Part(p1, "[Figures]"), WingTeamName, WingOpen, true, true);
            (string name, string kind, Vector3 at, float yaw)[] four =
            {
                ("P1_Sweep_A", "soldier_rifle", new Vector3(8f, Floor1Y, -19f), 180f),
                ("P1_Sweep_B", "soldier_shield", new Vector3(-4f, Floor1Y, -19f), 90f),
                ("P1_Sweep_C", "soldier_shotgun", new Vector3(-1f, Floor1Y, -26f), 0f),
                ("P1_Sweep_D", "soldier_rifle", new Vector3(-14f, Floor1Y, -19f), 90f),
            };
            foreach ((string name, string kind, Vector3 at, float yaw) in four) RoomKit.Spawn(team, name, kind, at, yaw);
            TriggerSpawn open = Trigger(Part(p0, "[Story]"), "P0_Wing_Opens", WingOpen, team.transform, HallFallen);
            EditorUtility.SetDirty(open);

            // The door: glass, shut until the flag, nothing breaks it. The nurse behind it goes when it opens.
            FireDoor door = world.GetComponentsInChildren<FireDoor>(true).FirstOrDefault(d => d.name == WingDoorName);
            if (door != null)
            {
                door.openFlag = WingOpen;
                Material glass = DemoRoom.Glass("wing_door_glass", new Color(0.55f, 0.75f, 0.8f), 0.3f);
                if (door.leaf != null)
                    foreach (Renderer r in door.leaf.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = glass;
                EditorUtility.SetDirty(door);
            }
            GameObject behind = Gate(Part(p0, "[Figures]"), "P0_Door_Nurse_Gate", WingOpen, false, true);
            EnemySpawn nurse = RoomKit.Spawn(behind, "P0_Door_Nurse", "nurse", new Vector3(WingDoorX, Floor1Y, -23.6f), 180f);
            nurse.hides = true;
            nurse.hideLine = "PLACEHOLDER (beat 23b): (she shakes her head behind the glass)";
            nurse.foundLine = "PLACEHOLDER (beat 23b): (she shakes her head again, and she points at the lockdown sign)";
            EditorUtility.SetDirty(nurse);
            // The same nurse at her station after the door opens (L61: "staff stay with the patients"; she records L63).
            if (p5 != null)
            {
                GameObject after = Gate(Part(p5, "[Figures]"), "P5_Nurse_Gate", WingOpen, true, true);
                EnemySpawn stays = RoomKit.Spawn(after, "P5_Night_Nurse", "nurse", new Vector3(4.2f, Floor1Y, -13.4f), 180f);
                stays.hides = true;
                stays.hideLine = "PLACEHOLDER: Please. They are asleep. Please.";
                stays.foundLine = "PLACEHOLDER: The beds. Do not touch the beds.";
                EditorUtility.SetDirty(stays);
            }
            return $"the wing gate: {HallFallen} from the squad of the Dining Hall ({(squad != null ? squad.childCount : 0)} under it), {WingOpen} opens {(door != null ? door.name : "NO DOOR")} and shows {four.Length} soldiers";
        }

        // ── The executive and his bed ────────────────────────────────

        private static string ExecutiveBed(GameObject world)
        {
            Room p4 = Find(world, Private);
            if (p4 == null) return "";
            GameObject props = Part(p4, "[Props]"), figures = Part(p4, "[Figures]");
            Transform old = props.transform.Find(BedName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var bed = new GameObject(BedName);
            bed.transform.SetParent(props.transform, true);
            bed.transform.SetPositionAndRotation(new Vector3(-18.7f, Floor1Y, -25.5f), Quaternion.Euler(0f, 90f, 0f)); // the head at the west wall
            bed.layer = 2; // Ignore Raycast, as the gurney of the Hold
            BoxCollider body = bed.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.275f, 0f);
            body.size = new Vector3(0.9f, 0.55f, 2.0f);
            Material steel = Mat("bed_steel", 0.78f, 0.8f, 0.84f), sheet = Mat("bed_sheet", 0.86f, 0.88f, 0.9f), dark = Mat("bed_wheel", 0.12f, 0.12f, 0.13f);
            void Piece(string n, Vector3 at, Vector3 size, Material m)
            {
                GameObject box = RoomKit.Box(bed, n, at, size);
                Collider c = box.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
                box.GetComponent<Renderer>().sharedMaterial = m;
            }
            Piece("Deck", new Vector3(0f, 0.4f, 0f), new Vector3(0.9f, 0.08f, 2.0f), steel);
            Piece("Mattress", new Vector3(0f, 0.495f, 0f), new Vector3(0.84f, 0.11f, 1.9f), sheet);
            Piece("Head_Board", new Vector3(0f, 0.75f, -0.98f), new Vector3(0.9f, 0.6f, 0.04f), steel);
            Piece("Foot_Board", new Vector3(0f, 0.6f, 0.98f), new Vector3(0.9f, 0.3f, 0.04f), steel);
            Piece("Rail_L", new Vector3(-0.44f, 0.72f, -0.2f), new Vector3(0.03f, 0.04f, 1.2f), steel);
            Piece("Rail_R", new Vector3(0.44f, 0.72f, -0.2f), new Vector3(0.03f, 0.04f, 1.2f), steel);
            int legs = 0;
            foreach (Vector3 leg in new[] { new Vector3(-0.38f, 0f, -0.9f), new Vector3(0.38f, 0f, -0.9f), new Vector3(-0.38f, 0f, 0.9f), new Vector3(0.38f, 0f, 0.9f) })
            {
                Piece("Leg_" + legs, leg + Vector3.up * 0.23f, new Vector3(0.05f, 0.3f, 0.05f), steel);
                Piece("Wheel_" + legs++, leg + Vector3.up * 0.05f, new Vector3(0.06f, 0.1f, 0.1f), dark);
            }
            foreach (Transform t in bed.GetComponentsInChildren<Transform>()) { t.gameObject.isStatic = false; t.gameObject.layer = 2; }
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(bed).ignoreFromBuild = true;
            UnityEngine.AI.NavMeshObstacle carve = bed.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            carve.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            carve.center = body.center;
            carve.size = body.size;
            carve.carving = true;
            carve.carveOnlyStationary = true;
            Rideable ride = bed.AddComponent<Rideable>(); // the travel marker: the bed is never culled on its way
            ride.cost = 40f;
            ride.emptyText = "The bed does not rise. The mk_orzabal bar is empty.";
            ride.range = 1.7f;
            LockOnTargetable target = bed.AddComponent<LockOnTargetable>();
            var so = new SerializedObject(target);
            so.FindProperty("fallbackHeight").floatValue = 0.5f;
            so.FindProperty("isProp").boolValue = true;
            so.FindProperty("heavy").boolValue = false;
            so.FindProperty("unbreakable").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            BedRider rider = bed.AddComponent<BedRider>();
            rider.personName = ExecutiveName;
            rider.seat = new Vector3(0f, 0.55f, -0.45f); // toward the head, his back to the head board
            rider.seatYaw = 0f;

            EnemySpawn man = RoomKit.Spawn(figures, ExecutiveName, "patient", bed.transform.TransformPoint(rider.seat), 90f);
            man.fate = "executive";
            man.line = "PLACEHOLDER (beat 23d): (sedated) ...is it time? I signed. I signed everything.";
            man.scanImage = TutorialSetup.EnsureScanImage();
            man.scanCaption = DemoPlan.ScanCard("C17", "PLACEHOLDER (C17): his hand signs a consent form. A second hand holds the page flat.");
            man.scanFlag = "act1_c17";
            EditorUtility.SetDirty(man);

            // His chart (L53) lies on the table beside the bed, so it stays when the bed goes.
            GameObject made = Fresh(props, Made);
            Block(made.transform, "P4_Bedside", new Vector3(-19.55f, Floor1Y + 0.3f, -26.6f), new Vector3(0.45f, 0.6f, 0.45f), DemoRoom.Grey(0.4f));
            Pick(props, "L53_Executive_Chart", PlanLog("L53", "THE EXECUTIVE'S CHART"), new Vector3(-19.55f, Floor1Y + 0.62f, -26.6f), new Vector3(0.24f, 0.03f, 0.32f));
            return $"the executive {ExecutiveName} on the bed {BedName} at {bed.transform.position:F1} (BedRider, the scan C17, L53 beside it)";
        }

        // ── The palm reader of the lift T1 ───────────────────────────

        private static string Palm(GameObject world)
        {
            Room g13b = Find(world, Entrance);
            if (g13b == null) return "";
            GameObject props = Part(g13b, "[Props]");
            GameObject made = Fresh(props, Made);
            // On the south jamb of the car door (the name plate is on the north jamb), at the height of a hand.
            float x = T1Car.x - CarHalf - 0.09f, z = T1Car.z - (CarDoor * 0.5f + (CarHalf - CarDoor * 0.5f) * 0.5f);
            Vector3 at = new Vector3(x, Floor1Y + 1.15f, z);
            GameObject reader = Block(made.transform, PalmName, at, new Vector3(0.06f, 0.34f, 0.26f), Mat("palm_plate", 0.1f, 0.1f, 0.12f));
            GameObject red = Block(reader.transform, "Lamp_Red", at + new Vector3(-0.035f, 0.11f, 0f), new Vector3(0.02f, 0.05f, 0.18f), DemoRoom.Colour("wing_palm_red", new Color(0.95f, 0.12f, 0.1f)), false);
            GameObject green = Block(reader.transform, "Lamp_Green", at + new Vector3(-0.035f, 0.11f, 0f), new Vector3(0.02f, 0.05f, 0.18f), DemoRoom.Colour("wing_palm_green", new Color(0.2f, 0.95f, 0.35f)), false);
            Block(reader.transform, "Hand_Glass", at + new Vector3(-0.035f, -0.04f, 0f), new Vector3(0.02f, 0.2f, 0.16f), Mat("palm_glass", 0.22f, 0.3f, 0.34f), false);
            green.SetActive(false);
            PalmReader palm = reader.AddComponent<PalmReader>();
            palm.flag = T1Open;
            palm.personName = ExecutiveName;
            palm.reach = 1.8f;
            palm.redLamp = red;
            palm.greenLamp = green;
            palm.range = 1.5f;
            RoomKit.Sign(made, "G13b_Palm_Sign", "EXECUTIVE FLOOR\nPALM ACCESS ONLY", at + new Vector3(-0.01f, 0.42f, 0f), Vector3.left, new Vector2(0.5f, 0.2f), 22);
            // L62: the message pad on the reception desk of the hall.
            Pick(props, "L62_Message_Pad", PlanLog("L62", "THE MESSAGE PAD"), new Vector3(10.9f, Floor1Y + 0.83f, -38.4f), new Vector3(0.14f, 0.02f, 0.2f));
            return $"the palm reader {PalmName} at {at:F2} ({T1Open}, the hand of {ExecutiveName} within {palm.reach} m)";
        }

        // ── The suite: the mirror, the safe, the key ─────────────────

        private static string Safe(GameObject world)
        {
            Room e3 = Find(world, Suite), g19 = Find(world, "G19");
            if (e3 == null) return "";
            GameObject props = Part(e3, "[Props]"), story = Part(e3, "[Story]");
            // The DUTY KEY first: on a scene where the safe stands, the key is in the group that the next line makes again. It waits
            // under the world (a second run of the patch destroyed it with the old safe).
            Transform key = g19 != null ? g19.transform.Find("[Props]/Duty_Key") : null;
            if (key == null) key = world.GetComponentsInChildren<ItemPickup>(true).Where(p => p.name == "Duty_Key").Select(p => p.transform).FirstOrDefault();
            if (key != null) key.SetParent(world.transform, true);
            GameObject made = Fresh(props, Made);
            float y = TopY;
            // The mirror on the north wall, across the room from the desk, east of the doorway to the bridge.
            Block(made.transform, "E3_Mirror_Frame", new Vector3(156.6f, y + 1.3f, -56.2f), new Vector3(1.3f, 2.3f, 0.05f), Mat("brass", 0.72f, 0.6f, 0.32f), false);
            Block(made.transform, "E3_Mirror", new Vector3(156.6f, y + 1.3f, -56.24f), new Vector3(1.14f, 2.14f, 0.03f), Mat("mirror", 0.62f, 0.7f, 0.74f), false);
            ScanAt(story, "E3_Mirror_Scan", new Vector3(156.6f, y + 1.2f, -56.5f), "C14",
                "PLACEHOLDER (C14, a clip): in the mirror, the chief stands at his desk safe, tonight. The clip is too dim to read the digits on the brass keys. In the mirror his finger presses four of them: bottom right, top left, middle right, bottom left. The monogram on his cufflink is backwards.", "act1_c14");

            // The desk safe: a steel box at the west end of the desk, its front to the north. The body is five plates (it is hollow),
            // the front is the door with the nine round keys, each with its digit (round 783: no digit plate). The door goes when the code is right.
            Vector3 c = new Vector3(152.45f, y + 0.36f, -67.9f);
            Material steel = Mat("safe_steel", 0.2f, 0.21f, 0.23f), brass = Mat("brass", 0.72f, 0.6f, 0.32f);
            GameObject body = Fresh(made, SafeName);
            Block(body.transform, "Back", c + new Vector3(0f, 0f, -0.29f), new Vector3(0.6f, 0.72f, 0.03f), steel);
            Block(body.transform, "Side_W", c + new Vector3(-0.285f, 0f, 0f), new Vector3(0.03f, 0.72f, 0.6f), steel);
            Block(body.transform, "Side_E", c + new Vector3(0.285f, 0f, 0f), new Vector3(0.03f, 0.72f, 0.6f), steel);
            Block(body.transform, "Top", c + new Vector3(0f, 0.345f, 0f), new Vector3(0.6f, 0.03f, 0.6f), steel);
            Block(body.transform, "Shelf", c + new Vector3(0f, -0.345f, 0f), new Vector3(0.6f, 0.03f, 0.6f), steel);
            GameObject shut = Gate(made, "E3_Safe_Shut", SafeOpen, false, false);
            GameObject front = Block(shut.transform, "E3_Safe_Door", c + new Vector3(0f, 0f, 0.29f), new Vector3(0.6f, 0.72f, 0.03f), steel);
            for (int i = 0; i < 9; i++)
            {
                float kx = (i % 3 - 1) * 0.11f, ky = 0.2f - (i / 3) * 0.11f;
                Block(shut.transform, "Key_" + (i + 1), c + new Vector3(-kx, ky, 0.31f), new Vector3(0.08f, 0.08f, 0.02f), brass, false); // seen from the north, x runs to the left
                // Round 783 (Bruno: "yes, digits on the keys, scan too dim to read"): the digit on the face of its key.
                var digit = new GameObject("Key_" + (i + 1) + "_Digit");
                digit.transform.SetParent(shut.transform, true);
                digit.transform.SetPositionAndRotation(c + new Vector3(-kx, ky, 0.3215f), Quaternion.LookRotation(Vector3.back, Vector3.up));
                SignText.Make(digit, "Words", (i + 1).ToString(), new Vector2(0.07f, 0.07f), SignText.Face.RobotoCondensed, new Color(0.12f, 0.09f, 0.04f), false, false, 0.06f);
            }
            DeskSafe safe = front.AddComponent<DeskSafe>();
            safe.code = SafeCode;
            safe.openFlag = SafeOpen;
            safe.range = 1.5f;
            safe.point = front.transform;

            // In the safe: the DUTY KEY (the pickup of the kitchen office, moved: the hook of G19 is empty) and the chief's note L56.
            GameObject inside = Gate(made, "E3_Safe_Inside", SafeOpen, true, false);
            string keyNote = "NO Duty_Key pickup found";
            if (key != null)
            {
                key.SetParent(inside.transform, true);
                key.SetPositionAndRotation(c + new Vector3(-0.08f, -0.26f, 0.12f), Quaternion.Euler(90f, 0f, 0f));
                keyNote = "the DUTY KEY is in it";
            }
            Pick(inside, "L56_Chief_Note", PlanLog("L56", "THE CHIEF'S NOTE"), c + new Vector3(0.1f, -0.31f, 0.1f), new Vector3(0.16f, 0.02f, 0.2f));
            // The key's flag: the beat of the kitchen starts only in the kitchen, so the suite has its own.
            ScriptedSequence beat = RoomKit.Sequence("E3_Duty_Key", KeyBeat, ScriptStep.WaitItem(DemoDining.DutyKeyId), ScriptStep.Raise(DemoDining.DutyKeyTaken));
            beat.transform.SetParent(story.transform, true);
            beat.runOnStart = true;
            EditorUtility.SetDirty(beat);
            // L65: the dictaphone on the night table of the bedroom.
            Pick(props, "L65_Dictaphone", PlanLog("L65", "A DICTAPHONE", true), new Vector3(156.2f, y + 0.6f, -71.4f), new Vector3(0.1f, 0.04f, 0.16f));

            // The kitchen office: the new key log, and the night manager's spoken V1 as its brief.
            string kitchen = "";
            if (g19 != null)
            {
                ItemPickup log = g19.GetComponentsInChildren<ItemPickup>(true).FirstOrDefault(p => p.name == "L34_Key_Log");
                if (log != null) { log.item = DemoDining.L34(); EditorUtility.SetDirty(log); }
                EnemySpawn manager = g19.GetComponentsInChildren<EnemySpawn>(true).FirstOrDefault(s => s.name == "Night_Manager");
                if (manager != null)
                {
                    manager.foundLine = "PLACEHOLDER (V1; round 775): " + DemoPlan.Log("V1", "he says the chief sent for the key himself, after midnight.");
                    EditorUtility.SetDirty(manager);
                }
                kitchen = $"; G19: the hook is empty, L34 read again from the plan, V1 on the night manager ({(manager != null ? "found" : "NOT found")})";
            }
            return $"the desk safe {SafeName} at {c:F2} (code {SafeCode}, {SafeOpen}; {keyNote}; L56), the mirror and the scan C14, the beat E3_Duty_Key{kitchen}";
        }

        // ── The spawns after the key and after the release ───────────

        private static string KeySpawns(GameObject world)
        {
            Room g13b = Find(world, Entrance), e2 = Find(world, Bridge), g5 = Find(world, "G5"), g2 = Find(world, "G2");
            var said = new List<string>();
            string key = DemoDining.DutyKeyTaken;
            if (g13b != null)
            {
                // The second team of the key: four soldiers at the east end of the hall, between the two lift doors.
                GameObject team = Gate(Part(g13b, "[Figures]"), HallTeamName, HallTeam, true, true);
                (string name, string kind, float z, float x)[] four =
                {
                    ("G13b_Key_A", "soldier_rifle", -34.2f, 20.5f), ("G13b_Key_B", "soldier_shield", -35.4f, 20.5f),
                    ("G13b_Key_C", "soldier_shotgun", -36.6f, 20.5f), ("G13b_Key_D", "soldier_rifle", -37.8f, 20.5f),
                };
                foreach ((string name, string kind, float z, float x) in four) RoomKit.Spawn(team, name, kind, new Vector3(x, Floor1Y, z), 270f);
                EditorUtility.SetDirty(Trigger(Part(g13b, "[Story]"), "G13b_Key_Team_Comes", HallTeam, team.transform, key));
                said.Add($"{four.Length} soldiers in G13b after the key ({HallTeam})");
            }
            if (e2 != null)
            {
                GameObject pair = Gate(Part(e2, "[Figures]"), BridgeTeamName, BridgeGuards, true, true);
                (string name, float z)[] two = { ("E2_Key_Guard_A", -44f), ("E2_Key_Guard_B", -48f) };
                foreach ((string name, float z) in two)
                {
                    EnemySpawn s = RoomKit.Spawn(pair, name, "guard_pistol", new Vector3(154f, TopY, z), 180f);
                    s.leashUntilFlag = NeverFlag; // they hold the bridge
                    EditorUtility.SetDirty(s);
                }
                EditorUtility.SetDirty(Trigger(Part(e2, "[Story]"), "E2_Key_Guards_Come", BridgeGuards, pair.transform, key));
                said.Add($"{two.Length} guards on the sky bridge after the key ({BridgeGuards})");
            }
            if (g5 != null && g2 != null)
            {
                // Round 785 (Bruno: "yes, always four at the door"): at the release, four soldiers hold the sector C door. The living
                // men of the first fireteam (§3.4, item 4) take their spots. A new man with no name takes the spot of each dead one.
                GameObject story = Part(g5, "[Story]");
                DoorPost hold = Fresh(story, DoorHoldName).AddComponent<DoorPost>();
                hold.flag = DemoPublic.Released;
                hold.figures = Part(g2, "[Figures]").transform;
                hold.names = FirstTeam;
                hold.post = g5;
                hold.spots = DoorSpots.Select(p => new Vector3(p.x, Floor1Y, p.z)).ToArray();
                hold.yaws = DoorSpots.Select(p => p.yaw).ToArray();
                hold.spotFlag = DoorSpotFlag;
                hold.grenadierFlag = DoorGrenadierFlag;
                // The new men: for each spot its plain man and a man with the grenade launcher (the first new man carries it), each
                // under his own gate. DoorPost raises the flag of one of the two. They hold the foyer (a leash with no end).
                GameObject men = Fresh(Part(g5, "[Figures]"), DoorMenName);
                for (int i = 0; i < hold.spots.Length; i++)
                    foreach (bool launcher in new[] { false, true })
                    {
                        GameObject gate = Gate(men, $"Spot_{i}{(launcher ? "_Grenadier" : "")}", DoorSpotFlag + i + (launcher ? DoorPost.NewGrenadier : DoorPost.New), true, false);
                        EnemySpawn s = RoomKit.Spawn(gate, launcher ? $"G5_Door_Grenadier_{i}" : $"G5_Door_Man_{i}", launcher ? "soldier_grenades" : DoorKinds[i], hold.spots[i], hold.yaws[i]);
                        s.leashUntilFlag = NeverFlag;
                        EditorUtility.SetDirty(s);
                    }
                // The hunt from G2 of 2026-11-06 goes in this level (the watcher and its four men). Demo.unity keeps it.
                int gone = 0;
                foreach (string path in new[] { "[Story]/Team_Reinforcement", "[Figures]/" + DemoPublic.ReinforcementGroup })
                {
                    Transform old = g2.transform.Find(path);
                    if (old != null) { Object.DestroyImmediate(old.gameObject); gone++; }
                }
                // The CONTROL repeat of round 735 played when the reinforcements stood in G2. It plays when a new man stands at the door.
                Transform radioObject = g2.transform.Find("[Story]/" + Act1Round732.G2RadioName);
                TriggerSpawn radio = radioObject != null ? radioObject.GetComponent<TriggerSpawn>() : null;
                if (radio != null)
                {
                    radio.needFlags = new[] { DemoPublic.Released };
                    radio.group = men.transform;
                    radio.groupIn = g5;
                    EditorUtility.SetDirty(radio);
                }
                int found = FirstTeam.Count(n => hold.figures.Find(n) != null);
                said.Add($"always four at the sector C door after {DemoPublic.Released} (round 785): the first fireteam ({found} of {FirstTeam.Length} found in G2) and a new man for each dead one; "
                         + $"the hunt from G2 goes ({gone} of 2 objects removed){(radio != null ? ", the CONTROL repeat plays when a new man stands at the door" : "")}");
            }
            return string.Join("; ", said);
        }

        /// <summary>The enemies of the optional rooms: three power armours in E4, four guards on the records floor. They hold their rooms.</summary>
        private static string Posts(GameObject world)
        {
            Room e4 = Find(world, ExecRooms), t2b = Find(world, Records);
            var said = new List<string>();
            if (e4 != null)
            {
                GameObject figures = Part(e4, "[Figures]"), props = Part(e4, "[Props]");
                (string name, string kind, Vector3 at, float yaw)[] three =
                {
                    ("E4_Armour_A", "power_armour_guns", new Vector3(162f, TopY, -59.6f), 270f),
                    ("E4_Armour_B", "power_armour", new Vector3(162f, TopY, -64f), 270f),
                    ("E4_Armour_C", "power_armour_guns", new Vector3(162f, TopY, -69.2f), 270f),
                };
                foreach ((string name, string kind, Vector3 at, float yaw) in three)
                {
                    EnemySpawn s = RoomKit.Spawn(figures, name, kind, at, yaw);
                    s.leashUntilFlag = NeverFlag;
                    if (name == "E4_Armour_A")
                    {
                        // C16: "a dead power armour" (round 774). The scan is on the suit, and it reads alive or dead.
                        s.scanImage = TutorialSetup.EnsureScanImage();
                        s.scanCaption = DemoPlan.ScanCard("C16", "PLACEHOLDER (C16): a gloved hand signs a clipboard. ON LOAN FROM ATHANOR. THREE UNITS.");
                        s.scanFlag = "act1_c16";
                    }
                    EditorUtility.SetDirty(s);
                }
                Pill(props, "E4_Pill_Second_Wind", DrugType.DFelon, E4PillPlace);
                Pill(props, "E4_Capsule_A", DrugType.Nalcon, new Vector3(164.4f, TopY + 0.72f, -69.5f));
                Pill(props, "E4_Capsule_B", DrugType.NalconLift, new Vector3(164.4f, TopY + 0.72f, -70.1f));
                Pick(props, "L58_Room_Service", PlanLog("L58", "A ROOM-SERVICE ORDER"), new Vector3(161f, TopY + 0.92f, -57.2f), new Vector3(0.2f, 0.02f, 0.28f));
                said.Add($"E4: {three.Length} power armours on a post, the scan C16, a second wind pill and two capsules on the far bed, L58");
            }
            if (t2b != null)
            {
                GameObject figures = Part(t2b, "[Figures]"), props = Part(t2b, "[Props]"), story = Part(t2b, "[Story]");
                (string name, string kind, Vector3 at, float yaw)[] four =
                {
                    ("T2b_Guard_A", "guard_pistol", new Vector3(159f, RecordsY, -63.65f), 270f),
                    ("T2b_Guard_B", "guard_shield", new Vector3(159f, RecordsY, -66.15f), 270f),
                    ("T2b_Guard_C", "guard_pistol", new Vector3(155f, RecordsY, -68.65f), 90f),
                    ("T2b_Guard_D", "guard_pistol", new Vector3(157f, RecordsY, -71.05f), 270f),
                };
                foreach ((string name, string kind, Vector3 at, float yaw) in four)
                {
                    EnemySpawn s = RoomKit.Spawn(figures, name, kind, at, yaw);
                    s.leashUntilFlag = NeverFlag;
                    EditorUtility.SetDirty(s);
                }
                Pick(props, "L57_Records_Index", PlanLog("L57", "THE RECORDS INDEX"), new Vector3(161.25f, RecordsY + 1.4f, -62.4f), new Vector3(0.03f, 0.2f, 0.28f));
                Pick(props, "L66_Recorder", PlanLog("L66", "A RECORDER", true), new Vector3(163.1f, RecordsY + 0.8f, -64.9f), new Vector3(0.16f, 0.05f, 0.2f));
                ScanAt(story, "T2b_Palm_Cards_Scan", new Vector3(162.7f, RecordsY + 1.0f, -59.2f), "C15",
                    DemoPlan.ScanCard("C15", "PLACEHOLDER (C15): a white-gloved hand presses a small hand on an ink pad, then on a white card."), "act1_c15");
                Pill(props, "T2b_Capsule", DrugType.NalconFire, new Vector3(152f, RecordsY + 0.2f, -71.05f));
                said.Add($"T2b: {four.Length} guards on a post, L57, L66, the scan C15, a capsule");
            }
            return string.Join("; ", said);
        }

        // ── The dust tunnel ──────────────────────────────────────────

        private static string Tunnel(GameObject world)
        {
            Room u0 = Find(world, "U0");
            if (u0 == null) return "";
            GameObject made = Fresh(Part(u0, "[Props]"), Made);
            Bounds b = RoomBounds(u0);
            Material mouth = DemoRoom.Colour("brain_mouth", new Color(0.12f, 0.06f, 0.07f));
            float y = b.min.y + 1.15f;
            Transform west = Block(made.transform, "U0_Grabber_Mouth_W", new Vector3(b.min.x + 0.2f, y, b.center.z - 1.0f), new Vector3(0.1f, 0.45f, 0.45f), mouth, false).transform;
            Transform east = Block(made.transform, "U0_Grabber_Mouth_E", new Vector3(b.max.x - 0.2f, y, b.center.z + 1.0f), new Vector3(0.1f, 0.45f, 0.45f), mouth, false).transform;
            TunnelGrabbers grab = Fresh(Part(u0, "[Story]"), GrabbersName).AddComponent<TunnelGrabbers>();
            grab.mouths = new[] { west, east };
            grab.roomId = u0.id;
            grab.flesh = DemoRoom.Colour("grabber_flesh", Grabber.Flesh);
            return $"U0: two grabbers out of the walls at {west.position:F1} and {east.position:F1}";
        }

        /// <summary>The floor rect of a room in the world.</summary>
        private static Bounds RoomBounds(Room room)
        {
            Vector3 a = room.transform.TransformPoint(new Vector3(room.rect.x, 0f, room.rect.y)), c = room.transform.TransformPoint(new Vector3(room.rect.z, room.height, room.rect.w));
            var b = new Bounds(a, Vector3.zero);
            b.Encapsulate(c);
            return b;
        }

        // ── The logs of the wing and of tower 1 ──────────────────────

        private static string Words(GameObject world)
        {
            int logs = 0;
            GameObject Props(string id) { Room r = Find(world, id); return r != null ? Part(r, "[Props]") : null; }
            void Log(string room, string name, string id, string title, Vector3 at, Vector3 size, bool audio = false)
            {
                GameObject props = Props(room);
                if (props == null) return;
                Pick(props, name, PlanLog(id, title, audio), at, size);
                logs++;
            }
            float f = Floor1Y, t = TopY;
            Vector3 sheet = new Vector3(0.21f, 0.02f, 0.28f), box = new Vector3(0.1f, 0.04f, 0.16f);
            Log(Station, "L50_Patient_Board", "L50", "THE PATIENT BOARD", new Vector3(6f, f + 1.7f, -11.2f), new Vector3(1.6f, 0.9f, 0.03f));
            Log(Station, "L63_Dictaphone", "L63", "A DICTAPHONE", new Vector3(6f, f + 1.08f, -15f), box, true);
            Log(Station, "L67_Review_Binder", "L67", "THE REVIEW BINDER", new Vector3(8.9f, f + 0.79f, -12.2f), new Vector3(0.28f, 0.06f, 0.32f));
            Log(Bay, "L51_Bed_Chart", "L51", "A BED CHART", new Vector3(1.65f, f + 0.6f, -28.6f), new Vector3(0.03f, 0.3f, 0.22f)); // the foot of bay 3
            Log(Lounge, "L52_Letter_Home", "L52", "A LETTER HOME", new Vector3(-11f, f + 0.57f, -13f), new Vector3(0.22f, 0.02f, 0.11f));
            Log(Lobby, "L61_Lockdown_Order", "L61", "THE LOCKDOWN ORDER", new Vector3(11.82f, f + 1.4f, -23f), new Vector3(0.02f, 0.3f, 0.21f)); // taped on the east wall, inside the wing door
            Log(Clinic, "L60_Referral_Slip", "L60", "A REFERRAL SLIP", new Vector3(11.75f, f + 0.79f, -28.75f), sheet);
            Log(Reception, "L54_Visitor_Book", "L54", "THE VISITOR BOOK", new Vector3(151.4f, t + 1.07f, -28.4f), new Vector3(0.3f, 0.03f, 0.42f));
            Log(Offices, "L55_Memorandum", "L55", "A MEMORANDUM", new Vector3(163.2f, t + 0.72f, -20.5f), sheet);
            Log(Conference, "L59_Chief_Notebook", "L59", "THE CHIEF'S NOTEBOOK", new Vector3(161.45f, t + 0.77f, -27.9f), new Vector3(0.2f, 0.02f, 0.26f));
            Log(Conference, "L64_Speakerphone", "L64", "THE SPEAKERPHONE", new Vector3(160.9f, t + 0.79f, -33.9f), new Vector3(0.18f, 0.06f, 0.18f), true);
            GameObject station = Props(Station);
            if (station != null) Pill(station, "P5_Capsule", DrugType.Nalcon, new Vector3(7.3f, f + 1.2f, -15f));
            return $"{logs} logs of the wing and of tower 1 at their places (L50 to L55, L59 to L61, L63, L64, L67), a capsule on the counter of P5";
        }

        // ── The rolling shelves of the store W17 ─────────────────────

        /// <summary>
        /// The optional puzzle of the ward storage (PROPOSED). Three rolling shelves stand on one rail along the west wall, with one
        /// free aisle at the north end. Under each shelf lies a pill. A shelf moves only into the free aisle, so she moves the north
        /// shelf first, then the middle one, then the south one: each move opens the next aisle and costs MK (a lift of mk_orzabal).
        /// She pays MK for pills: an MK capsule, a SHORT capsule, and the second wind pill under the last shelf.
        /// </summary>
        internal static void StoreStacks(GameObject parent, Vector3 o)
        {
            GameObject made = Fresh(parent, "W17_Stacks");
            const float railX = 1.35f, south = -25.05f, width = 0.8f, aisle = 1.1f;
            float length = 2f * width + aisle;
            Vector3 start = o + new Vector3(railX, 0f, south), end = o + new Vector3(railX, 0f, south + length);
            Material steel = Mat("shelf_steel", 0.5f, 0.52f, 0.55f), dark = Mat("shelf_rail", 0.1f, 0.1f, 0.11f), board = Mat("shelf_box", 0.55f, 0.45f, 0.32f);
            foreach (float x in new[] { 0.45f, 2.25f })
                Block(made.transform, $"W17_Rail_{x * 100f:0}", o + new Vector3(x, 0.01f, south + length * 0.5f), new Vector3(0.06f, 0.02f, length + width), dark, false);
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = start + Vector3.forward * (i * width);
                var shelf = new GameObject("W17_Rolling_Shelf_" + (char)('A' + i));
                shelf.transform.SetParent(made.transform, true);
                shelf.transform.SetPositionAndRotation(at, Quaternion.identity);
                BoxCollider body = shelf.AddComponent<BoxCollider>();
                body.center = new Vector3(0f, 1.0f, 0f);
                body.size = new Vector3(2.4f, 2.0f, width - 0.04f);
                Block(shelf.transform, "Frame", at + Vector3.up * 1.0f, new Vector3(2.4f, 2.0f, width - 0.04f), steel, false);
                Block(shelf.transform, "Base", at + Vector3.up * 0.06f, new Vector3(2.44f, 0.12f, width), dark, false);
                Block(shelf.transform, "Wheel_Handle", at + new Vector3(1.23f, 1.1f, 0f), new Vector3(0.06f, 0.3f, 0.3f), dark, false);
                for (int k = 0; k < 3; k++)
                    Block(shelf.transform, "Boxes_" + k, at + new Vector3(-0.7f + k * 0.7f, 2.12f, 0f), new Vector3(0.5f, 0.24f, 0.5f), board, false);
                foreach (Transform t in shelf.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
                Rigidbody rb = shelf.AddComponent<Rigidbody>();
                rb.mass = 60f;
                rb.isKinematic = true;
                MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(shelf).ignoreFromBuild = true;
                UnityEngine.AI.NavMeshObstacle carve = shelf.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                carve.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                carve.center = body.center;
                carve.size = body.size;
                carve.carving = true;
                carve.carveOnlyStationary = true;
                LockOnTargetable target = shelf.AddComponent<LockOnTargetable>();
                var so = new SerializedObject(target);
                so.FindProperty("fallbackHeight").floatValue = 1.0f;
                so.FindProperty("isProp").boolValue = true;
                so.FindProperty("heavy").boolValue = false;
                so.FindProperty("unbreakable").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                RailShelf rail = shelf.AddComponent<RailShelf>();
                rail.railStart = start;
                rail.railEnd = end;
                rail.width = width;
                rail.rail = "W17_west";
            }
            // The pills on the floor under the shelves, deep in each aisle that opens (the north shelf first).
            Pill(made, "W17_Stack_Capsule", DrugType.Nalcon, o + new Vector3(0.6f, 0.2f, south + 2f * width + 0.15f));
            Pill(made, "W17_Stack_Short", DrugType.Red, o + new Vector3(0.6f, 0.2f, south + width + 0.15f));
            Pill(made, "W17_Stack_Second_Wind", DrugType.DFelon, o + new Vector3(0.6f, 0.2f, south + 0.15f));
            RoomKit.Sign(made, "W17_Sign_Stacks", "ROLLING STACKS\nONE AISLE AT A TIME", o + new Vector3(0.17f, 2.45f, south + length * 0.5f), Vector3.right, new Vector2(1.6f, 0.4f), 34);
        }

        /// <summary>
        /// The stacks stand since the build of the hall (DressStorage, so the cameras know them). Here their rails get their place
        /// in the world: the build made them in the build frame. A saved scene with no stacks gets them now.
        /// </summary>
        private static string StorePuzzle(Room w17)
        {
            RailShelf[] shelves = w17.GetComponentsInChildren<RailShelf>(true);
            if (shelves.Length == 0)
            {
                if (!w17.GetComponentsInChildren<Transform>(true).Any(t => t.name == "W17_Cage")) return "";
                StoreStacks(Part(w17, "[Props]"), Vector3.zero);
                shelves = w17.GetComponentsInChildren<RailShelf>(true);
            }
            RailShelf[] byPlace = shelves.OrderBy(s => s.transform.position.z).ToArray();
            float length = Vector3.Distance(byPlace[0].railStart, byPlace[0].railEnd);
            Vector3 start = byPlace[0].transform.position;
            foreach (RailShelf s in shelves)
            {
                s.railStart = start;
                s.railEnd = start + Vector3.forward * length;
                EditorUtility.SetDirty(s);
            }
            return $"W17: {shelves.Length} rolling shelves on a rail from {start:F2}, {length:0.0} m, over three pills (RailShelf, PROPOSED)";
        }

        /// <summary>The room specs of the map atlas after round 778 (MapAtlasSetup.ReadWorld): the marks of the ways out.</summary>
        internal static void MapSpecs(Dictionary<string, RoomSpec> specs)
        {
            specs.Remove(Cold); // it moved with a half turn: its old doorway is gone (the corridor P1 marks the way in)
            if (specs.TryGetValue(Conference, out RoomSpec old))
            {
                specs.Remove(Conference); // the room on floor 1 is the open offices now: same place, same doors
                specs[OpenOffices] = old;
            }
            if (specs.TryGetValue("W11", out RoomSpec w11))
                foreach (Door d in w11.Doors)
                    if (d.To == Cold) d.To = "W17"; // the old doorway of the cold room opens into the storage hall
            foreach (RoomSpec s in WingSpecs().Concat(TopSpecs()).Append(RecordsSpec())) specs[s.Id] = s;
        }

        // ── The checks of the patch ──────────────────────────────────

        internal static IEnumerable<(string name, Vector3 a, Vector3 b)> Routes()
        {
            yield return ("the clinic to the wing corridor", new Vector3(10.5f, Floor1Y, -28f), new Vector3(0f, Floor1Y, -19f));
            yield return ("P1 to the four-bed bay", new Vector3(0f, Floor1Y, -19f), new Vector3(-2f, Floor1Y, -26f));
            yield return ("P1 to the day lounge", new Vector3(0f, Floor1Y, -19f), new Vector3(-7f, Floor1Y, -10f));
            yield return ("P1 to the private room", new Vector3(0f, Floor1Y, -19f), new Vector3(-16f, Floor1Y, -25f));
            yield return ("P1 to the nurses' station", new Vector3(0f, Floor1Y, -19f), new Vector3(6f, Floor1Y, -12.5f));
            yield return ("P1 to the cold room", new Vector3(0f, Floor1Y, -19f), new Vector3(-18.6f, Floor1Y, -10.5f));
            yield return ("W11 to the storage hall", new Vector3(8f, 0f, -14f), new Vector3(4.5f, 0f, -22f));
            yield return ("the storage hall to the old storage", new Vector3(4.5f, 0f, -22f), new Vector3(10.5f, 0f, -20f));
            yield return ("the storage hall to the free aisle of the stacks", new Vector3(4.5f, 0f, -22f), new Vector3(1.35f, 0f, -22.5f));
            yield return ("the private room to the lift T1", new Vector3(-16f, Floor1Y, -25f), new Vector3(21.2f, Floor1Y, -32.25f));
            yield return ("the lift T2 to the foyer door", new Vector3(21.2f, Floor1Y, -38.75f), new Vector3(23f, Floor1Y, -35.5f));
            yield return ("the T1 landing to the conference room", new Vector3(152f, TopY, -23.5f), new Vector3(161f, TopY, -27.2f));
            yield return ("the T1 landing to the offices", new Vector3(152f, TopY, -23.5f), new Vector3(163f, TopY, -22f));
            yield return ("the T1 landing to the chief's safe", new Vector3(152f, TopY, -23.5f), new Vector3(152.45f, TopY, -66.9f));
            yield return ("the chief's safe to the executive rooms", new Vector3(152.45f, TopY, -66.9f), new Vector3(161f, TopY, -64f));
            yield return ("the chief's safe to the fire stair", new Vector3(152.45f, TopY, -66.9f), new Vector3(151.5f, TopY, -70.9f));
            yield return ("the chief's safe to the lift T2", new Vector3(152.45f, TopY, -66.9f), new Vector3(153.4f, TopY, -61f));
            yield return ("the records stair to the far shelf", new Vector3(152.5f, RecordsY, -59.1f), new Vector3(162.5f, RecordsY, -71f));
            yield return ("the open offices", new Vector3(40.5f, Floor1Y, -50f), new Vector3(49f, Floor1Y, -50f));
        }

        internal static IEnumerable<string> StillRooms() => new[] { "P0", "P1", "P2", "P3", "P4", "P5", "W16", "W17", "G24", "G13b", "G25", "E1", "E5", "G12", "E2", "E3", "E4", "T2b", "U0" };
    }
}
#endif
