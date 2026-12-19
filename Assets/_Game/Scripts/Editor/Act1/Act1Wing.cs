#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 778 (Bruno, 2026-12-18: "accepted, start greyboxing now"): the GREYBOX of the act 1 expansion in the real level
    /// (DEMO_PLAN §5.2b, the plan game/act1_wing_towers_plan.py). Plain shapes and unlit greys; the gameplay is real.
    /// - The patient wing north of the core, on floor 1: the wing door room P0 (the 2 x 4 m stub of the plan behind the clinic G24),
    ///   the corridor P1, the four-bed bay P2, the day lounge P3, the private room P4, the nurses' station P5.
    /// - The cold room W16 moves from the ward to the west end of P1 (a half turn: its entry is in its south wall now), with its fire door.
    /// - Act1Wing.Storage.cs: the ward storage W17 grows into the old place of W16. Act1Wing.Towers.cs: the lifts and the tops.
    ///   Act1Wing.Story.cs: the gates, the key, the spawns, the logs and the scans.
    /// The new rooms are DemoRooms (the room kit of the greybox: the shell, the doorways, the cell cameras by the coverage rule). They are
    /// built far from the level (BuildShift on z, under a root of their own) so that no room of the level is in their camera search, then
    /// they move to their place. Every position in this file is in WORLD metres (the frame of the map atlas); P() adds the build shift.
    /// Patch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Wing.Patch (-gbSave 1 saves; -gbScene act1|ward; a dry run saves stills
    /// to runs/stills/wing/). Safe to run again: a part that stands is left as it is (-gbRebuild 1 builds the new rooms again).
    /// BuildAll: Act1Wing.World(world), after the last patch of the level.
    /// </summary>
    public static partial class Act1Wing
    {
        /// <summary>The build frame: world x, world z + BuildShift, the room's floor at y 0.</summary>
        public const float BuildShift = 600f;
        public const float Floor1Y = -4f;
        public const string Lobby = "P0", Corridor = "P1", Bay = "P2", Lounge = "P3", Private = "P4", Station = "P5", Cold = "W16", Clinic = "G24";
        public static readonly string[] WingIds = { Lobby, Corridor, Bay, Lounge, Private, Station };
        /// <summary>The cold room in the wing (world metres): 14 x 13 m as built, its south wall on the north wall of P1.</summary>
        public static readonly Vector4 ColdRect = new Vector4(-30f, -17f, -16f, -4f);
        /// <summary>The door from P1 into the cold room (world x): the old entry, 4.25 m off the room's middle, after the half turn.</summary>
        public const float ColdDoorX = -27.25f;
        public const float WingDoorX = 10.5f, WingDoorWidth = 1.6f;
        public const string WingDoorName = "FireDoor_P0_G24", ColdDoorName = "FireDoor_P1_W16";

        internal static readonly List<string> Log = new List<string>();
        private static string F1 => DemoItems.Floor1;

        /// <summary>A world point in the build frame.</summary>
        internal static Vector3 P(float x, float y, float z) => new Vector3(x, y, z + BuildShift);

        internal static Door D(char side, float at, string to, float width = 1.6f, bool fire = false, bool jammed = false, string leverRoom = "", bool unbreakable = false, int pocket = 1, string leverFlag = "", string jamFlag = "", bool exitShot = true) =>
            new Door(side, side == 'E' || side == 'W' ? at + BuildShift : at, to, width, "", fire, DemoRoom.DoorHeight, pocket, jammed, leverFlag, jamFlag, leverRoom, unbreakable, exitShot);

        internal static RoomSpec Spec(string id, string title, string floor, float x0, float z0, float x1, float z1, float height, Action<DemoRoom> dress, params Door[] doors)
        {
            var s = new RoomSpec { Id = id, Title = title, Floor = floor, Music = DemoPublic.Music, X0 = x0, Z0 = z0 + BuildShift, X1 = x1, Z1 = z1 + BuildShift, Height = height, Dress = dress };
            s.Doors.AddRange(doors);
            return s;
        }

        // ── The patch and the build hook ─────────────────────────────

        /// <summary>
        /// The reflection probe of the cold room again, alone: the room moved with a half turn, so its cube showed the room turned.
        /// Run it in a fresh session after the patch saved the scene (a probe bake in the build session breaks URP's light clusters).
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Wing.ColdProbe
        /// </summary>
        public static void ColdProbe() => Act1World.BakeProbes(Act1World.ScenePath, Act1World.ProbeFolder, new[] { Cold });

        public static void Patch()
        {
            bool save = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbSave", "0") == "1";
            string which = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbScene", "both");
            foreach ((string path, string nav, bool whole) in new[] { (Act1World.ScenePath, Act1World.NavPath, true), (Act1World.WardScenePath, Act1World.WardNavPath, false) })
            {
                if (which == "act1" && !whole || which == "ward" && whole) continue;
                if (!File.Exists(path)) { Debug.LogWarning("[Act1Wing] no scene " + path); continue; }
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                GameObject world = GameObject.Find("[World]");
                if (world == null) { Debug.LogError("[Act1Wing] no [World] in " + path); continue; }
                Log.Clear();
                string done = Apply(scene, world, whole);
                Debug.Log($"[Act1Wing] {scene.name}: {done}");
                foreach (string line in Log) Debug.Log("[Act1Wing] " + line);
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
                // A dry run bakes into an asset of its own (the saved scene keeps its NavMesh), removed at the end.
                string navOut = save ? nav : nav.Replace(".asset", "_dry.asset");
                if (navRoot != null)
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, navOut);
                    Debug.Log("[Act1Wing] the NavMesh again: " + navOut);
                }
                foreach (string line in Walk(whole)) Debug.Log("[Act1Wing] walk " + line);
                if (GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbDump", save ? "0" : "1") == "1") Dump(scene);
                if (save)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[Act1Wing] saved " + path);
                }
                else Debug.Log("[Act1Wing] a dry run: not saved (-gbSave 1 saves)");
                if (GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbStills", save ? "0" : "1") == "1") Stills(scene.name);
                if (!save)
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    AssetDatabase.DeleteAsset(navOut);
                }
            }
        }

        /// <summary>The build of the level (Act1World.Build, the whole level and the ward slice), after the last patch.</summary>
        public static void World(GameObject world, bool whole)
        {
            Log.Clear();
            Debug.Log("[Act1Wing] " + Apply(world.scene, world, whole));
            foreach (string line in Log) Debug.Log("[Act1Wing] " + line);
        }

        /// <summary>Every part that does not stand yet. The parts in order; each one says what it did.</summary>
        internal static string Apply(Scene scene, GameObject world, bool whole)
        {
            var done = new List<string>();
            bool rebuild = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRebuild", "0") == "1";
            Room cold = Find(world, Cold);
            if (whole)
            {
                if (rebuild) foreach (string id in WingIds) Remove(world, id);
                if (Find(world, Corridor) == null)
                {
                    BuildRooms(scene, world, WingSpecs(), ClaimWing, _ => new Vector3(0f, Floor1Y, -BuildShift), "the wing");
                    WingLights(world);
                    done.Add("the wing P0 to P5");
                }
                if (cold != null && !ColdMoved(cold)) done.Add(MoveCold(world, cold));
                done.Add(WingDoor(world));
                done.Add(Links(world));
                done.Add(ColdWallTop(world));
            }
            else if (cold != null)
            {
                // The ward slice has no floor 1: the cold room leaves it (its tests run on the whole level).
                Remove(world, Cold);
                Unlink(world, "W11", Cold);
                done.Add("the ward slice: the cold room goes (it is in the wing of the whole level)");
            }
            ApplyStorage(scene, world, whole, done);
            ApplyTowers(scene, world, whole, done, rebuild);
            ApplyStory(scene, world, whole, done);
            done.Add(Signs(world, whole));
            done.Add(Mend(world));
            if (whole) done.Add(CameraMend(world));
            done.RemoveAll(string.IsNullOrEmpty);
            // The sight lists, last: the cull draws the rooms a camera sees, and DemoTests.TheCull compares each list with a new scan.
            if (done.Count > 0) { Act1World.SightAll(world); done.Add("the sight lists of every camera"); }
            return done.Count == 0 ? "nothing to do" : string.Join("; ", done);
        }

        // ── The rooms of the wing ────────────────────────────────────

        public static List<RoomSpec> WingSpecs() => new List<RoomSpec>
        {
            // 4 m wide, as the clinic (2026-12-18: at 2 m its walls filled 81 % of the frame of its one camera, and no pose passed the frame rule).
            Spec(Lobby, "THE WING DOOR", F1, 8f, -25f, 12f, -21f, 3f, DressLobby,
                D('S', WingDoorX, Clinic, WingDoorWidth, fire: true, jammed: true, leverRoom: "none", unbreakable: true, pocket: -1), D('N', WingDoorX, Corridor)),
            Spec(Corridor, "THE WING CORRIDOR", F1, -30f, -21f, 12f, -17f, 3f, DressCorridor,
                D('S', WingDoorX, Lobby), D('S', -2f, Bay), D('S', -16f, Private), D('N', -5f, Lounge), D('N', 6f, Station), D('N', ColdDoorX, Cold)),
            Spec(Bay, "THE FOUR-BED BAY", F1, -8f, -31f, 4f, -21f, 3f, DressBay, D('N', -2f, Corridor)),
            Spec(Lounge, "THE DAY LOUNGE", F1, -12f, -17f, 1f, -7f, 3f, DressLounge, D('S', -5f, Corridor)),
            Spec(Private, "THE PRIVATE ROOM", F1, -20f, -29f, -12f, -21f, 3f, DressPrivate, D('N', -16f, Corridor)),
            Spec(Station, "THE NURSES' STATION", F1, 2f, -17f, 10f, -11f, 3f, DressStation, D('S', 6f, Corridor)),
        };

        /// <summary>
        /// The walls that stand already: the north wall of the clinic G24 under the wing door room, and the entry wall of the cold room
        /// (its own box covers x -24.85 to -15.85 after the move; the part with the door was a wall of W11, so P1 builds that part).
        /// </summary>
        private static void ClaimWing(WallLedger ledger)
        {
            ledger.Claim(F1, true, -25f + BuildShift, 8.35f, 12.65f);
            ledger.Once($"lintel|{F1}|z|{-25f + BuildShift:0.00}|{WingDoorX - WingDoorWidth * 0.5f:0.00}");
            ledger.Claim(F1, true, -17f + BuildShift, -24.85f, -15.85f);
        }

        /// <summary>
        /// The face of a wall that an old room built (the ledger gave it to that room): in the real level a shell box draws only its
        /// shadow (Act1Art), and the old room's faces look into the old room. So the new room gets a thin plain face on its side, with no
        /// collider. inward: from the wall line into the new room. a, b: along the wall. y0, y1: over the floor.
        /// </summary>
        internal static GameObject Backing(DemoRoom r, string name, bool alongX, float line, float a, float b, float y0, float y1, float inward)
        {
            if (b - a < 0.02f || y1 - y0 < 0.02f) return null;
            Renderer like = r.Room.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name.StartsWith("Wall_"));
            float at = line + inward * 0.17f, mid = (a + b) * 0.5f;
            Vector3 centre = alongX ? new Vector3(mid, (y0 + y1) * 0.5f, at + BuildShift) : new Vector3(at, (y0 + y1) * 0.5f, mid + BuildShift);
            Vector3 size = alongX ? new Vector3(b - a, y1 - y0, 0.04f) : new Vector3(0.04f, y1 - y0, b - a);
            GameObject box = r.Box(r.Room, name, centre, size, like != null ? like.sharedMaterial : DemoRoom.Grey(0.3f));
            Collider c = box.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            box.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return box;
        }

        /// <summary>The backing of a wall with one doorway in it: the two sides and the piece over the doorway.</summary>
        internal static void Backing(DemoRoom r, string name, bool alongX, float line, float a, float b, float height, float inward, float doorAt, float doorWidth)
        {
            Backing(r, name + "_a", alongX, line, a, doorAt - doorWidth * 0.5f, 0f, height, inward);
            Backing(r, name + "_b", alongX, line, doorAt + doorWidth * 0.5f, b, 0f, height, inward);
            Backing(r, name + "_h", alongX, line, doorAt - doorWidth * 0.5f, doorAt + doorWidth * 0.5f, DemoRoom.DoorHeight, height, inward);
        }

        private static void DressLobby(DemoRoom r)
        {
            Backing(r, "Back_S", true, -25f, 8.15f, 11.85f, 3f, 1f, WingDoorX, WingDoorWidth); // the clinic's north wall, from this side
            r.Sign("P0_Sign_Wing", "PATIENT WING", P(10.5f, 2.62f, -21f - 0.17f), Vector3.back, new Vector2(1.5f, 0.36f));
        }

        private static void DressCorridor(DemoRoom r)
        {
            Backing(r, "Back_N_Cold", true, -17f, -24.85f, -15.85f, 0f, 3f, -1f); // the entry wall of the cold room, from this side
            // The door plates, beside each doorway (the words PROPOSED).
            foreach ((string tag, string words, float x, bool north) in new[]
            {
                ("Bay", "BAY 1\nFOUR BEDS", -2f, false), ("Private", "ROOM 2\nPRIVATE", -16f, false), ("Lounge", "DAY LOUNGE", -5f, true),
                ("Station", "NURSES' STATION", 6f, true), ("Cold", "COLD STORAGE\nAUTHORISED STAFF ONLY", ColdDoorX, true),
            })
                r.Sign("P1_Sign_" + tag, words, P(x + 1.35f, 1.65f, north ? -17f - 0.17f : -21f + 0.17f), north ? Vector3.back : Vector3.forward, new Vector2(0.9f, 0.4f), 40);
            // Things along the corridor: cover for her and for the fireteam (plain boxes; the trolleys break).
            r.Prop("P1_Trolley_A", P(3.5f, 0f, -17.55f), new Vector3(1.0f, 0.9f, 0.5f), 0.45f);
            r.Prop("P1_Trolley_B", P(-10f, 0f, -20.45f), new Vector3(1.0f, 0.9f, 0.5f), 0.45f);
            r.Prop("P1_Bench_A", P(-21f, 0f, -17.5f), new Vector3(1.8f, 0.45f, 0.5f), 0.35f);
            r.Prop("P1_Bench_B", P(-8.5f, 0f, -17.5f), new Vector3(1.8f, 0.45f, 0.5f), 0.35f);
            r.Prop("P1_Wheelchair", P(9f, 0f, -17.6f), new Vector3(0.65f, 0.9f, 0.7f), 0.4f);
            r.Prop("P1_Linen_Cart", P(-24f, 0f, -20.4f), new Vector3(1.1f, 1.0f, 0.6f), 0.5f);
            r.Prop("P1_End_Window", P(-29.8f, 0.9f, -19f), new Vector3(0.06f, 1.3f, 2.2f), 0.08f); // the dark window at the west end
        }

        private static void DressBay(DemoRoom r)
        {
            // Four beds, the heads on the west and east walls. The patients cannot run (the kind "patient" stays in its bed).
            (float x, float z, bool west)[] beds = { (-6.8f, -28.6f, true), (-6.8f, -24.4f, true), (2.8f, -28.6f, false), (2.8f, -24.4f, false) };
            for (int i = 0; i < beds.Length; i++)
            {
                (float x, float z, bool west) = beds[i];
                r.Prop($"P2_Bed_{i + 1}", P(x, 0f, z), new Vector3(2.1f, 0.55f, 1f), 0.55f);
                EnemySpawn patient = r.Figure($"P2_Patient_{i + 1}", "patient", P(x + (west ? -0.7f : 0.7f), 0.55f, z), west ? 90f : 270f);
                patient.fate = "wing_patient_" + (i + 1);
                EditorUtility.SetDirty(patient);
                r.Prop($"P2_Locker_{i + 1}", P(x + (west ? -0.75f : 0.75f), 0f, z + 0.95f), new Vector3(0.45f, 0.8f, 0.45f), 0.4f);
                r.Prop($"P2_Curtain_Rail_{i + 1}", P(x, 2.2f, z - 1.0f), new Vector3(2.4f, 0.05f, 0.05f), 0.6f);
            }
            r.Prop("P2_Sink", P(3.5f, 0f, -21.5f), new Vector3(0.6f, 0.85f, 0.5f), 0.6f);
            r.Sign("P2_Sign_Bay", "BAY 1. REST. NO VISITORS AFTER 20:00.", P(-2f, 1.9f, -31f + 0.17f), Vector3.forward, new Vector2(2.6f, 0.36f), 40);
        }

        private static void DressLounge(DemoRoom r)
        {
            // Two recliners with the calm patients, the TV on the north wall, chairs, a side table, the save machine.
            for (int i = 0; i < 2; i++)
            {
                float x = -5.4f + i * 2.6f;
                r.Prop($"P3_Recliner_{i + 1}", P(x, 0f, -12.6f), new Vector3(0.9f, 0.5f, 2.0f), 0.5f);
                EnemySpawn patient = r.Figure($"P3_Patient_{i + 1}", "patient", P(x, 0.5f, -13.25f), 0f);
                patient.line = i == 0 ? "Is mine done?" : ""; // PLACEHOLDER: the theme of W3 (DEMO_PLAN §5.2b, P3); the writer gives the lines
                patient.fate = "lounge_patient_" + (i + 1);
                EditorUtility.SetDirty(patient);
            }
            r.Prop("P3_TV", P(-4f, 1.5f, -7.3f), new Vector3(1.5f, 0.85f, 0.1f), 0.1f);
            r.Prop("P3_TV_Cabinet", P(-4f, 0f, -7.45f), new Vector3(1.8f, 0.6f, 0.5f), 0.35f);
            r.Prop("P3_Sofa", P(-1.2f, 0f, -10f), new Vector3(0.9f, 0.7f, 2.2f), 0.45f);
            r.Prop("P3_Side_Table", P(-11f, 0f, -13f), new Vector3(0.6f, 0.55f, 0.6f), 0.4f);
            r.Prop("P3_Chair_A", P(-10.6f, 0f, -11.6f), new Vector3(0.6f, 0.8f, 0.6f), 0.45f);
            r.Prop("P3_Chair_B", P(-10.6f, 0f, -14.4f), new Vector3(0.6f, 0.8f, 0.6f), 0.45f);
            r.Prop("P3_Plant", P(0.3f, 0f, -16.3f), new Vector3(0.5f, 1.2f, 0.5f), 0.3f);
            SaveAssets.SavePoint("P3_Save_Machine", P(-8f, 0f, -7.6f), 180f); // the plan's mark (-8, -9.5): against the north wall
        }

        private static void DressPrivate(DemoRoom r)
        {
            // The bed that rolls and the executive on it: Act1Wing.Story.cs (the palm of the tower lift).
            r.Prop("P4_Armchair", P(-13f, 0f, -27.8f), new Vector3(0.8f, 0.85f, 0.8f), 0.45f);
            r.Prop("P4_Wardrobe", P(-12.5f, 0f, -22.2f), new Vector3(0.6f, 2.0f, 1.4f), 0.3f);
            r.Prop("P4_Drip_Stand", P(-19.5f, 0f, -24.8f), new Vector3(0.3f, 1.8f, 0.3f), 0.6f);
            r.Prop("P4_Monitor", P(-19.6f, 1.2f, -27.2f), new Vector3(0.1f, 0.4f, 0.5f), 0.1f);
            r.Sign("P4_Sign_Private", "DO NOT DISTURB.\nNO VISITORS EXCEPT\nTHE EXECUTIVE OFFICE.", P(-16f, 1.9f, -29f + 0.17f), Vector3.forward, new Vector2(1.5f, 0.5f), 30); // rounds 788 and 789: no initials
        }

        private static void DressStation(DemoRoom r)
        {
            r.Prop("P5_Counter", P(6f, 0f, -15f), new Vector3(3.6f, 1.05f, 0.7f), 0.4f);
            r.Prop("P5_Desk", P(8.9f, 0f, -12.2f), new Vector3(1.4f, 0.76f, 0.7f), 0.4f);
            r.Prop("P5_Chair", P(8.9f, 0f, -13.1f), new Vector3(0.55f, 0.8f, 0.55f), 0.45f);
            r.Prop("P5_Cabinet", P(9.5f, 0f, -16.2f), new Vector3(0.6f, 1.8f, 1.0f), 0.3f);
            r.Prop("P5_Fridge", P(2.5f, 0f, -11.5f), new Vector3(0.7f, 1.7f, 0.7f), 0.6f);
            r.Sign("P5_Patient_Board", "PATIENT BOARD", P(6f, 2.35f, -11f - 0.17f), Vector3.back, new Vector2(2.4f, 0.3f), 44);
        }

        /// <summary>The night lights of the wing (DEMO_PLAN §5.2b: "the night lights only"): dim, cold, no shadow.</summary>
        private static void WingLights(GameObject world)
        {
            var night = new Color(0.55f, 0.68f, 1f);
            for (float x = -27f; x <= 9f; x += 6f) Lamp(Find(world, Corridor), $"Night_{x:0}", new Vector3(x, 2.6f, -19f), night, 2.2f, 7f);
            Lamp(Find(world, Lobby), "Night_0", new Vector3(10.5f, 2.6f, -23f), night, 2f, 5f);
            foreach ((string id, Vector3[] at) in new[]
            {
                (Bay, new[] { new Vector3(-5f, 2.6f, -26f), new Vector3(1f, 2.6f, -26f) }),
                (Lounge, new[] { new Vector3(-8.5f, 2.6f, -12f), new Vector3(-2.5f, 2.6f, -12f) }),
                (Private, new[] { new Vector3(-16f, 2.6f, -25f) }),
                (Station, new[] { new Vector3(6f, 2.6f, -14f) }),
            })
                for (int i = 0; i < at.Length; i++) Lamp(Find(world, id), "Night_" + i, at[i], id == Lounge ? new Color(1f, 0.86f, 0.7f) : night, 2.6f, 8f);
        }

        // ── The cold room moves ──────────────────────────────────────

        private static bool ColdMoved(Room cold) => cold.transform.position.y < -1f;

        /// <summary>
        /// The cold room W16 from the ward to the west end of P1: a half turn about its middle (its entry was in its north wall and P1
        /// lies south of it), 4 m down to floor 1. The room's root keeps no turn (Room.Contains reads the rect with none). The fire door of
        /// its entry was a prop of W11: it goes with the room, to P1, and its world vectors turn with it.
        /// </summary>
        private static string MoveCold(GameObject world, Room cold)
        {
            Transform root = cold.transform;
            Vector4 old = cold.rect;
            Vector3 from = root.position + new Vector3((old.x + old.z) * 0.5f, 0f, (old.y + old.w) * 0.5f);
            var to = new Vector3((ColdRect.x + ColdRect.z) * 0.5f, Floor1Y, (ColdRect.y + ColdRect.w) * 0.5f);
            Room w11 = Find(world, "W11"), p1 = Find(world, Corridor);
            Transform door = w11 != null ? w11.transform.Find("[Props]/FireDoor_W11_W16") : null;
            var pivot = new GameObject("[ColdMove]").transform;
            pivot.position = from;
            var kids = new List<Transform>();
            foreach (Transform k in root) kids.Add(k);
            foreach (Transform k in kids) k.SetParent(pivot, true);
            if (door != null) door.SetParent(pivot, true);
            Quaternion turn = Quaternion.Euler(0f, 180f, 0f);
            pivot.SetPositionAndRotation(to, turn);
            root.position = new Vector3(0f, Floor1Y, 0f);
            foreach (Transform k in kids) k.SetParent(root, true);
            // A reflection probe has no turn (its box is on the world axes); its cube needs a new bake (Act1World.BakeProbes).
            foreach (ReflectionProbe probe in root.GetComponentsInChildren<ReflectionProbe>(true)) probe.transform.rotation = Quaternion.identity;
            if (door != null)
            {
                Transform props = p1 != null ? p1.transform.Find("[Props]") : root.Find("[Props]");
                door.SetParent(props, true);
                door.name = ColdDoorName;
                FireDoor fd = door.GetComponent<FireDoor>();
                if (fd != null)
                {
                    fd.outward = turn * fd.outward;
                    fd.openOffset = turn * fd.openOffset;
                    EditorUtility.SetDirty(fd);
                }
            }
            Object.DestroyImmediate(pivot.gameObject);
            cold.rect = ColdRect;
            cold.floor = F1;
            cold.neighbours = new[] { Corridor };
            cold.exits = new[] { new Room.Exit { mouth = new Vector3(ColdDoorX, 0f, ColdRect.y), outward = Vector3.back, width = 1.6f, to = Corridor } };
            EditorUtility.SetDirty(cold);
            foreach (FixedCamera c in root.GetComponentsInChildren<FixedCamera>(true))
            {
                if (c.sees == null || c.sees.Length == 0) continue;
                c.sees = c.sees.Select(id => id == "W11" ? Corridor : id).Where(id => id == Cold || id == Corridor).Distinct().ToArray();
                EditorUtility.SetDirty(c);
            }
            Unlink(world, "W11", Cold);
            Physics.SyncTransforms();
            Log.Add($"the cold room: from {from:F2} to {to:F2}, a half turn; the door {(door != null ? door.position.ToString("F2") : "MISSING")}; rebake its reflection probe and its camera sights");
            return "the cold room W16 at the west end of P1";
        }

        /// <summary>
        /// The cold room is 5 m high and the corridor 3 m. The wall between them is the corridor's, so over it the cold room was open
        /// from 3 m to 5 m, and three cameras of the ring saw into the corridor over the door (Act1Tests, the sight rule). A wall piece
        /// closes it along the whole south side of the cold room.
        /// </summary>
        private static string ColdWallTop(GameObject world)
        {
            Room cold = Find(world, Cold), p1 = Find(world, Corridor);
            if (cold == null || p1 == null || cold.height <= p1.height + 0.05f) return "";
            Transform shell = cold.transform.Find("[Room]");
            if (shell == null) return "";
            Vector3 o = cold.transform.position;
            float x0 = o.x + cold.rect.x, x1 = o.x + cold.rect.z, z = o.z + cold.rect.y, low = o.y + p1.height, high = o.y + cold.height;
            Transform old = shell.Find("Wall_S_Top");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject top = Block(shell, "Wall_S_Top", new Vector3((x0 + x1) * 0.5f, (low + high) * 0.5f, z), new Vector3(x1 - x0, high - low, 0.3f), DemoRoom.Grey(0.2f));
            top.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return $"W16: a wall piece over the corridor wall, {low - o.y:0.0} m to {high - o.y:0.0} m (no camera sees into P1 over the door)";
        }

        /// <summary>
        /// A repair on a scene of the first builds: the neighbour list of the stair S1, which DemoWorld.Neighbours emptied (BuildRooms
        /// keeps it now). The list is the rooms of its exits.
        /// </summary>
        private static string Mend(GameObject world)
        {
            var did = new List<string>();
            Room stair = Find(world, DemoWorld.Stair);
            if (stair != null && stair.neighbours.Length == 0 && stair.exits.Length > 0)
            {
                stair.neighbours = stair.exits.Select(e => e.to).Where(t => !string.IsNullOrEmpty(t) && Find(world, t) != null).Distinct().ToArray();
                EditorUtility.SetDirty(stair);
                did.Add($"S1: its neighbour list is back ({string.Join(", ", stair.neighbours)})");
            }
            // The second wind pill of E4 lay in the middle of a bed, 1.47 m from the floor she walks (DemoTests.TheCapsules: 1.2 m at most).
            Room exec = Find(world, ExecRooms);
            Transform pill = exec != null ? exec.transform.Find("[Props]/E4_Pill_Second_Wind") : null;
            if (pill != null && (pill.position - E4PillPlace).sqrMagnitude > 0.0001f)
            {
                pill.position = E4PillPlace;
                EditorUtility.SetDirty(pill);
                did.Add("E4: the second wind pill lies by the edge of the bed");
            }
            return string.Join("; ", did);
        }

        /// <summary>The rooms of the last camera pass: the new rooms, and the old rooms this build moved or grew.</summary>
        internal static readonly string[] CameraRooms =
        {
            Lobby, Corridor, Bay, Lounge, Private, Station, Cold, Storage, OpenOffices, Reception, Offices, Conference, Bridge, Suite, ExecRooms, Records
        };

        /// <summary>
        /// The old rooms where this build put a thing or changed a wall: the lift cars in the main entrance, the wing door in the wall
        /// of the clinic, the mouths in the dust tunnel. The frame rule runs on them too (Act1FrameRuleTests: 55 % and 58 % at the
        /// cars, 18 % in the clinic, 15 % in the tunnel), then the 180 rule and the coverage rule with no new camera.
        /// </summary>
        internal static readonly string[] FrameOnlyRooms = { Entrance, "G24", "U0" };

        /// <summary>
        /// The camera rules on the rooms in their place in the level (2026-12-18, the first run of Act1Tests on the wing). BuildRooms runs
        /// the passes on the new rooms alone, before they move: the 0.5 m grid of the rules falls on other points after the move, the
        /// rooms next door are not there (the header of the clinic's doorway stood 0.2 m from the lens of the lobby), and the cold room
        /// moved with no pass at all. So, as the late pass of round 610: the lens clearance, the coverage rule, the 180 rule (a move keeps
        /// every floor point), then the coverage rule with no new camera. Safe to run again: a camera that keeps the rules does not move.
        /// </summary>
        private static string CameraMend(GameObject world)
        {
            Room[] mine = world.GetComponentsInChildren<Room>(true).Where(r => CameraRooms.Contains(r.id)).ToArray();
            if (mine.Length == 0) return "";
            var owners = mine.Select(r => (r.gameObject, r.id)).ToList();
            List<string> ruled = CameraRooms.Where(id => DemoRoom.FrameRule.Add(id)).ToList();
            var lines = new List<string>();
            int bad;
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            try
            {
                const string pass = "the wing in the level";
                Physics.SyncTransforms();
                lines.AddRange(Act1Cameras.ClearLenses(owners, pass).Select(l => "lens: " + l));
                lines.AddRange(Act1Cameras.Reframe(owners, pass).Select(l => "frame: " + l));
                Dictionary<string, DemoRoom> wrap = Act1Round610.Wrap(mine);
                // The low cameras of the cold room keep their pose and their zones (round 673: they look up, and they stay on in a
                // fight). A floor point that a low camera does not frame goes to a ring camera, by a zone of 0.5 m. Without this the
                // coverage pass added a camera with a zone of 3.5 x 5.5 m for two points, over the zone of Cam_W16_low_7, or it turned
                // the low camera down (Round673Tests, 2026-12-18).
                Room[] coldOnly = mine.Where(r => r.id == Cold).ToArray();
                lines.AddRange(LowCameraSteps(coldOnly.FirstOrDefault()).Select(l => "low camera: " + l));
                // Then the points of its ring cameras, with no new camera: a ring camera moves a little, or a camera that stands takes
                // a box of 0.5 m. A new camera here took a zone of 1.2 x 9.3 m through the middle of the room, over the low zones.
                if (coldOnly.Length > 0) lines.AddRange(Act1Cameras.AddForCoverage(Act1Round610.Wrap(coldOnly), patchOnly: true).Select(l => "added: " + l));
                lines.AddRange(Act1Cameras.AddForCoverage(wrap).Select(l => "added: " + l));
                lines.AddRange(Act1Cameras.FixFlips(world, owners, pass, keepAll: true).Select(l => "180 rule: " + l));
                lines.AddRange(PatchFlips(world, mine).Select(l => "180 rule: " + l));
                lines.AddRange(Act1Cameras.AddForCoverage(wrap, patchOnly: true).Select(l => "added: " + l));
                Room[] old = world.GetComponentsInChildren<Room>(true).Where(r => FrameOnlyRooms.Contains(r.id)).ToArray();
                var oldOwners = old.Select(r => (r.gameObject, r.id)).ToList();
                ruled.AddRange(FrameOnlyRooms.Where(id => DemoRoom.FrameRule.Add(id)));
                Physics.SyncTransforms();
                lines.AddRange(Act1Cameras.ClearLenses(oldOwners, pass).Select(l => "lens: " + l));
                List<string> reframed = Act1Cameras.Reframe(oldOwners, pass);
                lines.AddRange(reframed.Select(l => "frame: " + l));
                if (reframed.Count > 0)
                {
                    lines.AddRange(Act1Cameras.FixFlips(world, oldOwners, pass, keepAll: true).Select(l => "180 rule: " + l));
                    lines.AddRange(Act1Cameras.AddForCoverage(Act1Round610.Wrap(old), patchOnly: true).Select(l => "added: " + l));
                }
                owners.AddRange(oldOwners);
                // The exit rule, last (Bruno, 2026-11-05: "i also need to see the exits"): the camera of the floor in front of an exit
                // shows the exit.
                // Act1Cameras.ExitsAndFrames: a patch first, then a move of the camera, then a new camera. Only the rooms with an exit
                // out of view go in: the pass moves no camera of another room.
                int solid = 1 << LayerMask.NameToLayer("Default");
                Room[] blind = mine.Concat(old).Where(r => r.exits.Any(e => !e.noShot && !Act1Cameras.ExitShows(world, r, e, solid))).ToArray();
                if (blind.Length > 0) lines.AddRange(Act1Cameras.ExitsAndFrames(Act1Round610.Wrap(blind), world));
                foreach (Room r in mine)
                    foreach (FixedCamera c in r.GetComponentsInChildren<FixedCamera>(true))
                    {
                        if (c.GetComponent<CameraSight>() == null) c.gameObject.AddComponent<CameraSight>();
                        if (c.sees == null || c.sees.Length == 0) c.sees = new[] { r.id }.Concat(r.neighbours).Distinct().ToArray();
                        EditorUtility.SetDirty(c);
                    }
                bad = Act1Cameras.Check(owners, pass);
                foreach (Room r in mine.Concat(old))
                    foreach (Room.Exit e in r.exits)
                        if (!e.noShot && !Act1Cameras.ExitShows(world, r, e, solid)) { bad++; Log.Add($"cameras, EXIT OUT OF VIEW: {r.id} to {e.to}"); }
            }
            finally
            {
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                foreach (string id in ruled) DemoRoom.FrameRule.Remove(id);
            }
            foreach (string l in lines) Log.Add("cameras, " + l);
            Log.Add($"cameras in the level: {lines.Count} changes, {bad} cameras against the frame rule or the lens clearance");
            return lines.Count == 0 ? "" : $"the camera rules in the level: {lines.Count} changes";
        }

        /// <summary>
        /// The floor points of a room (the grid of the coverage test, Act1Cameras.Points) that belong to a low camera (a camera with
        /// "_low_" in its name) and are out of its frame: each goes to the camera of the zone under the low zone, when that camera
        /// frames it, else to the nearest camera of the room that frames it. No camera moves.
        /// </summary>
        private static List<string> LowCameraSteps(Room room)
        {
            var lines = new List<string>();
            if (room == null) return lines;
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            GameObject camRoot = MenuLoopSetup.EnsureChild(room.gameObject, "[Cameras]");
            CameraZone[] zones = room.GetComponentsInChildren<CameraZone>(false).Where(z => z.isActiveAndEnabled && z.fixedCamera != null).ToArray();
            FixedCamera[] high = room.GetComponentsInChildren<FixedCamera>(false).Where(c => !c.name.Contains("_low_") && !c.notInCombat).ToArray();
            bool Frames(FixedCamera c, Vector3 q) => GlorifiedBody.Automation.CameraCoverage.Sees(c.transform.position, c.transform.rotation, c.fieldOfView, q, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, solid);
            var floors = new List<(Vector3 c, float w, float d, BoxCollider box)>();
            foreach (GlorifiedBody.Rendering.RoomFace face in room.GetComponentsInChildren<GlorifiedBody.Rendering.RoomFace>(false).Where(f => f.name.EndsWith("Floor")))
                floors.Add((face.transform.position, face.width, face.height, null));
            foreach (BoxCollider box in room.GetComponentsInChildren<BoxCollider>(false).Where(x => x.name.EndsWith("Floor") && !x.isTrigger))
                floors.Add((new Vector3(box.bounds.center.x, box.bounds.max.y, box.bounds.center.z), box.bounds.size.x, box.bounds.size.z, box));
            var seen = new HashSet<Vector2Int>();
            int n = 0;
            foreach ((Vector3 c, float w, float d, BoxCollider fb) in floors)
                for (float dx = -w * 0.5f + 0.45f; dx <= w * 0.5f - 0.45f; dx += 0.5f)
                    for (float dz = -d * 0.5f + 0.45f; dz <= d * 0.5f - 0.45f; dz += 0.5f)
                    {
                        Vector3 p = new Vector3(c.x + dx, fb != null ? c.y : c.y - 0.002f, c.z + dz);
                        if (fb != null)
                        {
                            if (!fb.Raycast(new Ray(p + Vector3.up * 0.5f, Vector3.down), out RaycastHit top, 20f)) continue;
                            p.y = top.point.y;
                        }
                        p = RaisedFloor.Lift(p, solid);
                        if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(GlorifiedBody.Automation.CameraCoverage.PlayerRadius, 0.8f, GlorifiedBody.Automation.CameraCoverage.PlayerRadius), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                        if (!seen.Add(new Vector2Int(Mathf.RoundToInt(p.x * 100f), Mathf.RoundToInt(p.z * 100f)))) continue; // a face and a box floor share the point
                        CameraZone best = null;
                        foreach (CameraZone z in zones)
                            if (z.Contains(p + Vector3.up) && (best == null || z.priority >= best.priority)) best = z;
                        if (best == null || !best.fixedCamera.name.Contains("_low_") || Frames(best.fixedCamera, p)) continue;
                        FixedCamera to = zones.Where(z => z.Contains(p + Vector3.up) && high.Contains(z.fixedCamera) && Frames(z.fixedCamera, p))
                                              .OrderByDescending(z => z.priority).Select(z => z.fixedCamera).FirstOrDefault()
                                         ?? high.Where(x => Frames(x, p)).OrderBy(x => (x.transform.position - p).sqrMagnitude).FirstOrDefault();
                        if (to == null) { lines.Add($"{room.id}: the point {p.x:0.00} {p.z:0.00} of {best.fixedCamera.name}: no camera of the room frames it"); continue; }
                        string name = $"Zone_{to.name.Replace("Cam_", "")}_low{n++}";
                        MenuLoopSetup.EnsureCameraZone(camRoot, name, new Vector3(p.x, room.BaseY + 1.5f, p.z), new Vector3(0.5f, 3f, 0.5f), to, best.priority + 1);
                        lines.Add($"{name} ({room.id}): the point {p.x:0.00} {p.z:0.00} goes from {best.fixedCamera.name} to {to.name}");
                    }
            Physics.SyncTransforms();
            return lines;
        }

        /// <summary>
        /// A flip that no camera move takes away (FixFlips: "no clean pose with fewer near it"): the cut moves one step. One of the two
        /// floor cells of the flipping step goes to the camera of the other cell (a zone of 0.5 m over it, above both zones), when that
        /// camera frames the cell and the room then has fewer flips. Else nothing changes.
        /// </summary>
        private static List<string> PatchFlips(GameObject world, Room[] mine)
        {
            var lines = new List<string>();
            int solid = 1 << LayerMask.NameToLayer("Default");
            foreach (Room room in mine)
            {
                for (int guard = 0; guard < 4; guard++)
                {
                    List<GlorifiedBody.Automation.ScreenDirection.Cut> flips = RoomFlips(world, room, solid);
                    if (flips.Count == 0) break;
                    bool better = false;
                    foreach (GlorifiedBody.Automation.ScreenDirection.Cut cut in flips)
                    {
                        Vector3 p = cut.at - cut.walk * 0.25f, q = cut.at + cut.walk * 0.25f;
                        foreach ((Vector3 cell, CameraZone to) in new[] { (q, cut.from), (p, cut.to) })
                        {
                            FixedCamera cam = to.fixedCamera;
                            Transform t = cam.transform;
                            if (!GlorifiedBody.Automation.CameraCoverage.Sees(t.position, t.rotation, cam.fieldOfView, cell, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, solid)) continue;
                            GameObject camRoot = MenuLoopSetup.EnsureChild(room.gameObject, "[Cameras]");
                            int n = 0;
                            while (camRoot.transform.Find($"Zone_{cam.name.Replace("Cam_", "")}_step{n}") != null) n++;
                            string name = $"Zone_{cam.name.Replace("Cam_", "")}_step{n}";
                            var centre = new Vector3(cell.x, room.BaseY + 1.5f, cell.z);
                            MenuLoopSetup.EnsureCameraZone(camRoot, name, centre, new Vector3(0.5f, 3f, 0.5f), cam, Mathf.Max(cut.from.priority, cut.to.priority) + 1);
                            Physics.SyncTransforms();
                            int after = RoomFlips(world, room, solid).Count;
                            if (after < flips.Count)
                            {
                                lines.Add($"{name} ({room.id}): the cell at {cell.x:0.00} {cell.z:0.00} goes to {cam.name}, {flips.Count} to {after} flipping steps");
                                better = true;
                                break;
                            }
                            Object.DestroyImmediate(camRoot.transform.Find(name).gameObject);
                            Physics.SyncTransforms();
                        }
                        if (better) break;
                    }
                    if (!better)
                    {
                        Log.Add($"cameras, 180 rule: {room.id}: {flips.Count} flipping steps stay (no camera move and no zone step takes them away)");
                        break;
                    }
                }
            }
            return lines;
        }

        /// <summary>The flipping cut steps on the floor of one room, between two cameras that do not turn (the zones as they are now).</summary>
        private static List<GlorifiedBody.Automation.ScreenDirection.Cut> RoomFlips(GameObject world, Room room, int solid)
        {
            Physics.SyncTransforms();
            List<CameraZone> zones = world.GetComponentsInChildren<CameraZone>(false).Where(z => z.isActiveAndEnabled && z.fixedCamera != null).ToList();
            return GlorifiedBody.Automation.ScreenDirection.Cuts(new[] { room }, zones, solid)
                .Where(c => !c.from.fixedCamera.followPlayerYaw && !c.to.fixedCamera.followPlayerYaw && GlorifiedBody.Automation.ScreenDirection.Flips(c)).ToList();
        }

        /// <summary>A room no longer opens into another: its exits, its neighbours and what its cameras see.</summary>
        internal static void Unlink(GameObject world, string roomId, string gone)
        {
            Room r = Find(world, roomId);
            if (r == null) return;
            r.exits = r.exits.Where(e => e.to != gone).ToArray();
            r.neighbours = r.neighbours.Where(n => n != gone).ToArray();
            EditorUtility.SetDirty(r);
            foreach (FixedCamera c in r.GetComponentsInChildren<FixedCamera>(true))
            {
                if (c.sees == null || !c.sees.Contains(gone)) continue;
                c.sees = c.sees.Where(id => id != gone).ToArray();
                EditorUtility.SetDirty(c);
            }
        }

        // ── The wing door in the clinic's north wall ─────────────────

        /// <summary>
        /// The doorway in the north wall of the clinic G24 (plan x -2, the back door of the clinic). The fire door in it is a prop of
        /// P0: shut at the start, no lever, no kick breaks it. The sink that stood on that wall moves to the east wall.
        /// </summary>
        private static string WingDoor(GameObject world)
        {
            Room g24 = Find(world, Clinic), p0 = Find(world, Lobby);
            if (g24 == null || p0 == null) return "";
            Transform shell = g24.transform.Find("[Room]");
            if (shell == null || shell.Find("Cut_wing") != null) return "";
            Transform sink = g24.transform.Find("[Props]/Look_Sink");
            if (sink != null && sink.position.z > -26.2f)
            {
                // 1.8 m of sink does not fit beside the doorway: it goes to the east wall, between the cabinet and the desk.
                sink.SetPositionAndRotation(new Vector3(11.93f, sink.position.y, -26.7f), Quaternion.Euler(0f, 270f, 0f));
                Log.Add("G24: the sink moves from the north wall to the east wall (11.93, -26.7): it stood in the way of the wing door");
            }
            Log.Add("G24 " + Act1Round610.Opening("wing", g24, p0, WingDoorX - g24.transform.position.x, WingDoorWidth, DemoRoom.DoorHeight));
            Transform props = g24.transform.Find("[Props]");
            RoomKit.Sign(props.gameObject, "Sign_Wing_Lockdown", "PATIENT WING.\nLOCKDOWN.", new Vector3(WingDoorX, Floor1Y + 2.64f, -25f - 0.17f), Vector3.back, new Vector2(1.5f, 0.44f), 44);
            return "the wing door in the clinic G24";
        }

        /// <summary>The doorways between the new rooms and the rooms that stood: exits, neighbours, what the cameras see.</summary>
        private static string Links(GameObject world)
        {
            Room g24 = Find(world, Clinic), p0 = Find(world, Lobby), p1 = Find(world, Corridor), cold = Find(world, Cold);
            if (g24 == null || p0 == null || p1 == null) return "";
            var mouth = new Vector3(WingDoorX, Floor1Y, -25f);
            Act1Round610.AddExit(g24, Lobby, mouth, Vector3.forward, WingDoorWidth);
            Act1Round610.Sees(g24, Lobby);
            // A camera of a new room sees its own room and the rooms behind its doorways, until the sight bake says more.
            foreach (string id in WingIds)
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
            return "";
        }

        // ── The kit: rooms built far away, then put in place ─────────

        /// <summary>
        /// The rooms of the specs, built by the greybox room kit under a root of their own (no room of the level is in the search of
        /// their cameras), with the camera passes of the level build (the frame rule, the 180 rule, the coverage rule), then moved to
        /// their place under [World]. place: the root position of a room, by its id.
        /// </summary>
        internal static Dictionary<string, DemoRoom> BuildRooms(Scene scene, GameObject world, List<RoomSpec> specs, Action<WallLedger> claims, Func<string, Vector3> place, string tag)
        {
            var temp = new GameObject("[WingBuild]");
            IRoomWarp warp = DemoRoom.Warp;
            float inset = DemoRoom.CameraInset;
            List<string> ruled = specs.Select(s => s.Id).Where(id => DemoRoom.FrameRule.Add(id)).ToList();
            var rooms = new Dictionary<string, DemoRoom>();
            bool proxies = false;
            try
            {
                DemoRoom.Warp = null;
                DemoRoom.CameraInset = 0.35f;
                CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
                // The level is off while the new rooms are built: its cameras and floors are not in the passes below (they scan the scene).
                world.SetActive(false);
                var ledger = new WallLedger(specs);
                claims?.Invoke(ledger);
                foreach (RoomSpec s in specs) rooms[s.Id] = DemoWorld.BuildOne(scene, temp, s, catalog, ledger);
                foreach (DemoRoom r in rooms.Values) r.Root.SetActive(true);
                Physics.SyncTransforms();
                foreach (DemoRoom r in rooms.Values) r.Reframe();
                Physics.SyncTransforms();
                DemoWorld.ScreenDirections(temp, rooms);
                GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
                proxies = true;
                var owners = Act1Cameras.Owners(rooms.Values);
                Act1Cameras.ClearLenses(owners, tag);
                foreach (DemoRoom r in rooms.Values) r.Reframe();
                Physics.SyncTransforms();
                Act1Cameras.Reframe(owners, tag);
                List<string> added = Act1Cameras.AddForCoverage(rooms);
                Physics.SyncTransforms();
                DemoWorld.ScreenDirections(temp, rooms);
                added.AddRange(Act1Cameras.AddForCoverage(rooms));
                Act1Cameras.FixFlips(temp, owners, tag);
                added.AddRange(Act1Cameras.AddForCoverage(rooms));
                Act1Cameras.FixFlips(temp, owners, tag + ", again");
                Act1Cameras.Check(owners, tag);
                // DemoWorld.Neighbours also writes the stair's list from the rooms it gets. These are not the rooms of the stair, so the
                // list of S1 stays as it is (2026-12-18: the first builds emptied it, and Act1Tests found W12 and G1 with no way back).
                Room stair = world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == DemoWorld.Stair);
                string[] stairList = stair != null ? stair.neighbours : null;
                DemoWorld.Neighbours(rooms);
                if (stair != null) stair.neighbours = stairList;
                Log.Add($"{tag}: {rooms.Count} rooms, {rooms.Values.Sum(r => r.Root.GetComponentsInChildren<FixedCamera>(true).Length)} cameras ({added.Count} added by the coverage rule)");
            }
            finally
            {
                world.SetActive(true);
                if (proxies) GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                DemoRoom.Warp = warp;
                DemoRoom.CameraInset = inset;
                foreach (string id in ruled) DemoRoom.FrameRule.Remove(id);
            }
            foreach (DemoRoom r in rooms.Values)
            {
                r.Root.transform.SetParent(world.transform, true);
                r.Root.transform.position = place(r.Spec.Id);
                MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
                foreach (FixedCamera c in r.Root.GetComponentsInChildren<FixedCamera>(true)) MenuLoopSetup.EnsureComponent<CameraSight>(c.gameObject);
            }
            Object.DestroyImmediate(temp);
            Physics.SyncTransforms();
            return rooms;
        }

        internal static Room Find(GameObject world, string id) => world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == id);

        internal static void Remove(GameObject world, string id)
        {
            Room r = Find(world, id);
            if (r != null) Object.DestroyImmediate(r.gameObject);
        }

        /// <summary>A plain lamp of the greybox under the room's [Lights]: a point light, live, no shadow (the figures are lit; the greys are
        /// not). at: world x and z, y over the room's floor.</summary>
        internal static Light Lamp(Room room, string name, Vector3 at, Color colour, float intensity, float range)
        {
            if (room == null) return null;
            GameObject lights = MenuLoopSetup.EnsureChild(room.gameObject, "[Lights]");
            GameObject go = MenuLoopSetup.EnsureChild(lights, name);
            go.transform.position = new Vector3(at.x, room.transform.position.y + at.y, at.z);
            Light l = MenuLoopSetup.EnsureComponent<Light>(go);
            l.type = LightType.Point;
            l.color = colour;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        // ── The checks of a patch ────────────────────────────────────

        /// <summary>Routes on the new NavMesh (the tests walk them in play): each a path and its length.</summary>
        internal static List<string> Walk(bool whole)
        {
            var lines = new List<string>();
            if (!whole) return lines;
            foreach ((string name, Vector3 a, Vector3 b) in Routes())
            {
                var path = new UnityEngine.AI.NavMeshPath();
                bool okA = UnityEngine.AI.NavMesh.SamplePosition(a, out UnityEngine.AI.NavMeshHit ha, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                bool okB = UnityEngine.AI.NavMesh.SamplePosition(b, out UnityEngine.AI.NavMeshHit hb, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                bool found = okA && okB && UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path);
                float len = 0f;
                if (found) for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                if (found && path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete && path.corners.Length > 0)
                {
                    // Where the NavMesh is on the straight line from the end of the part path to the goal (a probe for a shut doorway).
                    Vector3 from = path.corners[path.corners.Length - 1], to = hb.position;
                    var probe = new System.Text.StringBuilder();
                    int steps = Mathf.Min(40, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.1f));
                    for (int i = 0; i <= steps; i++)
                    {
                        Vector3 q = from + (to - from).normalized * (i * 0.1f);
                        probe.Append(UnityEngine.AI.NavMesh.SamplePosition(q, out _, 0.06f, UnityEngine.AI.NavMesh.AllAreas) ? '#' : '.');
                    }
                    lines.Add($"{name}: the NavMesh each 0.1 m from {from:F2} to the goal: {probe}");
                    foreach (Collider c in Physics.OverlapSphere(from + (to - from).normalized * 0.5f + Vector3.up * 1f, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                        lines.Add($"{name}: a collider near the break: {PathOf(c.transform)} layer {LayerMask.LayerToName(c.gameObject.layer)} {c.bounds.center:F2} {c.bounds.size:F2}");
                }
                string end = found && path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete && path.corners.Length > 0 ? ", it ends at " + path.corners[path.corners.Length - 1].ToString("F2") : "";
                lines.Add($"{name}: {(found ? path.status.ToString() : "NO POINT" + (okA ? "" : " a") + (okB ? "" : " b"))}, {len:0.0} m{end}");
            }
            return lines;
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        /// <summary>The objects of the new and changed rooms as text (the form of SceneDump), to runs/stills/wing/.</summary>
        internal static void Dump(Scene scene)
        {
            var ids = new HashSet<string>(StillRooms());
            var lines = new List<string>();
            string F(Vector3 v) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000}", v.x, v.y, v.z);
            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!ids.Contains(room.id)) continue;
                lines.Add($"ROOM {room.id} | rect {room.rect} | root {F(room.transform.position)} | floor {room.floor} | neighbours {string.Join(",", room.neighbours)} | exits {string.Join(" ", room.exits.Select(e => e.to + "@" + F(e.mouth + room.transform.position)))}");
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                {
                    string path = t.name;
                    for (Transform p = t.parent; p != null && p != room.transform.parent; p = p.parent) path = p.name + "/" + path;
                    Renderer rend = t.GetComponent<Renderer>();
                    Collider col = t.GetComponent<Collider>();
                    string comps = string.Join(" ", t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name));
                    lines.Add($"{path} | {F(t.position)} | {F(t.eulerAngles)} | {(rend != null ? F(rend.bounds.size) : "-")} | {(col != null ? (col.enabled ? "col" : "col off") : "-")} {(rend != null && !rend.enabled ? "rend off" : "")} {(t.gameObject.activeInHierarchy ? "" : "OFF")} | {comps}");
                }
            }
            lines.Sort(System.StringComparer.Ordinal);
            string file = System.IO.Path.GetFullPath($"runs/stills/wing/{scene.name}_dump.txt");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            File.WriteAllLines(file, lines);
            Debug.Log($"[Act1Wing] {lines.Count} lines in {file}");
        }

        /// <summary>Edit renders of every camera of the new and changed rooms (Lucy hidden), to runs/stills/wing/.</summary>
        internal static void Stills(string sceneName)
        {
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            string dir = System.IO.Path.GetFullPath("runs/stills/wing/" + sceneName);
            Directory.CreateDirectory(dir);
            var shot = typeof(Act1Stills).GetMethod("Shot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            string only = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbStillRooms", "");
            var ids = new HashSet<string>(only.Length > 0 ? only.Split(',') : StillRooms());
            int n = 0;
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                Room own = fc.GetComponentInParent<Room>(true);
                if (own == null || fc.followPlayerYaw || !ids.Contains(own.id)) continue;
                shot?.Invoke(null, new object[] { System.IO.Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 960, 540, null });
                n++;
            }
            Debug.Log($"[Act1Wing] {n} stills in {dir}");
        }
    }
}
#endif
