#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Characters;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The real level, act 1 (Bruno, round 276: "can we get started on building the actual demo level?"). The first slice
    /// is floor 2: the Hold (H1 to H9, HT, H2b, H3b) and the ward (W2 to W17), with the stair S1 down from W12 as its end
    /// (a wall at its foot: floor 1 is not in the slice). The room code is the greybox code (DemoWard.Rooms, DemoHold,
    /// DemoV2): the layout table (Act1Layout) stretches the plan, the warp (Act1Warp) moves each room's dressing to the
    /// stretched room, and the cells place the cameras for the new sizes. Demo.unity is not touched (DemoRoom.Warp is null
    /// there). Then the art (Act1Art): surfaces, props, light.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BuildAll, then
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.Bake (the bounce light, minutes).
    /// </summary>
    public static class Act1World
    {
        /// <summary>
        /// The shift of the coda rooms X1, R1, R1b, R2 and R3 after the move down (round 729, Bruno: "move the rooms away"): with the land
        /// of the forecourt (Act1Forecourt) they stood over the rooms of the ground floor in world space, so the sight scan of their
        /// cameras met the hospital (and the hospital's met them). She comes to the coda by a cut (DemoBrain.B2, DemoCoda), so no doorway
        /// joins them. Act1OldFailures.CodaMove moved the rooms of the saved scenes by it (2026-12-13). The coda faces south (the forecourt, the
        /// road, the backdrop), so it moves south, away from the hospital.
        /// </summary>
        public static readonly Vector3 CodaOffset = new Vector3(0f, 0f, -100f); // 30 m south of the hospital: the coda box with the land was z -51.6 to 5.6, the rooms of the hospital reach z -64

        /// <summary>The coda rooms (round 729): they stand on their own map floor.</summary>
        public static readonly string[] CodaRooms = { "X1", "R1", "R1b", "R2", "R3" };

        public const string SceneName = "Act1";
        public const string Folder = MenuLoopSetup.ScenesFolder + "/Act1";
        /// <summary>The whole level (round 295, CANON: "act1 dot unity to point towards the whole level"): floor 2, the stair, floor 1, sector C, the brain, the car park, the coda.</summary>
        public const string ScenePath = Folder + "/" + SceneName + ".unity";
        public const string NavPath = Folder + "/" + SceneName + "_NavMesh.asset";
        /// <summary>The ward slice for the tests and the quick walk (round 295: "we can have sliced rooms for testing"): floor 2 and the stair, a wall at its foot.</summary>
        public const string WardSceneName = "Act1_Ward";
        public const string WardScenePath = Folder + "/" + WardSceneName + ".unity";
        public const string WardNavPath = Folder + "/" + WardSceneName + "_NavMesh.asset";
        /// <summary>The stretched rooms for the map script (game/act1_map_v3.py), next to the map atlas.</summary>
        public const string LayoutJsonPath = MapAtlasSetup.AtlasFolder + "/act1_layout.json";

        /// <summary>The whole level: the layout and the art (the default build), then the ward slice.</summary>
        [MenuItem("GlorifiedBody/Act 1/Build the whole level and the ward slice (layout and art)", priority = 1)]
        public static void BuildAll()
        {
            skipProbes = true;
            try { Build(art: true, whole: true); Build(art: true, whole: false); }
            finally { skipProbes = false; }
            Debug.Log("[Act1World] the reflection probes are not baked in this run: run tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BakeAllProbes next " +
                      "(a probe bake in the same session as the build breaks URP's light clusters, \"sub array range\"; a fresh session is clean)");
        }

        /// <summary>BuildAll leaves the probes to a fresh session (BakeAllProbes).</summary>
        private static bool skipProbes;

        /// <summary>The whole level only (Act1.unity), no slice.</summary>
        public static void BuildWhole()
        {
            skipProbes = true; // the probes in a fresh session: BakeWholeProbes (as BuildAll)
            try { Build(art: true, whole: true); }
            finally { skipProbes = false; }
        }

        /// <summary>The ward slice only (Act1_Ward.unity).</summary>
        public static void BuildWard() => Build(art: true, whole: false);

        /// <summary>The layout only, greybox look (milestone A of round 276), the whole level.</summary>
        [MenuItem("GlorifiedBody/Act 1/Build the whole level (layout only)", priority = 2)]
        public static void BuildLayout() => Build(art: false, whole: true);

        /// <summary>The cameras the coverage rule added in the last build (round 279: report every one).</summary>
        public static List<string> AddedCameras = new List<string>();

        public static Act1Layout Layout() => new Act1Layout(DemoItems.Floor2, DemoWard.Rooms());

        /// <summary>The rooms below the stair (round 295): floor 1, sector C, the brain, the car park and the coda, as DemoWorld builds them.</summary>
        public static List<RoomSpec> LowerRooms() => DemoPublic.Rooms();

        private static void Build(bool art, bool whole)
        {
            string scenePath = whole ? ScenePath : WardScenePath, navPath = whole ? NavPath : WardNavPath;
            // 2026-12-14: the baked camera sight (round 449) of the saved scene, read before the build replaces it (Act1SightCarry).
            List<Act1SightCarry.Cam> sightBakes = art ? Act1SightCarry.Read(scenePath) : null;
            // 2026-12-14 (Bruno: "Build the carry"): the camera rigs of the saved scene, put back after the last camera pass (Act1CameraCarry).
            Act1CameraCarry.Saved cameraRigs = art ? Act1CameraCarry.Read(scenePath) : null;
            Directory.CreateDirectory(Folder);
            List<RoomSpec> lowerSpecs = whole ? LowerRooms() : new List<RoomSpec>();
            // The cameras of the greybox, first (round 279: "use them"): the copy of the Demo.unity cameras (Act1Cameras.GreyboxJsonPath).
            var ids = new HashSet<string>(DemoWard.Rooms().Select(r => r.Id)) { DemoWorld.Stair };
            List<Act1Cameras.Cam> greyCams = Act1Cameras.ReadGreybox(ids);
            BarkBookSetup.Build();
            ExamineLinesSetup.Build(); // game/examine.csv for the lines the game adds in play (the gun comment)
            BulletinSetup.Build();
            GlorifiedBody.Editor.Destruction.BreakableAssets.EnsureAll();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CharacterCatalog catalog = MenuLoopSetup.LoadCatalog();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.35f);
            var sun = new GameObject("Light");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.9f;
            light.shadows = LightShadows.Hard;
            light.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
            sun.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            var world = new GameObject("[World]");
            world.AddComponent<RoomTracker>();
            DemoRoom.Lucy = MenuLoopSetup.EnsureLucy(catalog, Vector3.zero, 0f);
            Act1Art.Begin();
            Act1Art.ReportTag = whole ? "" : "ward_";
            Act1Details.MeshFolder = whole ? Act1Details.MeshRoot : Act1Details.MeshRoot + "/Ward"; // each scene its own generated meshes (round 295)
            Directory.CreateDirectory(Act1Details.MeshFolder);

            List<RoomSpec> greybox = DemoWard.Rooms();
            Act1Layout layout = new Act1Layout(DemoItems.Floor2, greybox);
            Debug.Log(layout.Describe());
            var stretched = greybox.ToDictionary(g => g.Id, g => layout.Stretch(g));
            foreach (RoomSpec st in stretched.Values) st.AuthoredCameras = true; // no cell search: the greybox cameras come back (Act1Cameras)
            var ledger = new WallLedger(stretched.Values.Concat(lowerSpecs).ToList());

            // Round 295: the rooms below the stair FIRST, at their plan place (the greybox code places by plan metres), as DemoWorld builds
            // them: the same room code, the same cell cameras and the 180 pass (DemoWorld.ScreenDirections), then the art at the plan place
            // (Act1Art places by world metres), the coverage cameras, then the move down under the stair (DemoWorld.Floor1Offset).
            var lower = new Dictionary<string, DemoRoom>();
            List<string> lowerAdded = new List<string>();
            // The frame rule on every room of both floors (round 300, Bruno: "Yes, all rooms"): no near wall, wall top or prop fills a frame,
            // and every lens stands 0.35 m clear of any solid (round 300, step 1; the near clip plane is 0.1 m since round 302).
            DemoRoom.FrameRule.Clear();
            foreach (RoomSpec spec in lowerSpecs) DemoRoom.FrameRule.Add(spec.Id);
            foreach (RoomSpec g in greybox) DemoRoom.FrameRule.Add(g.Id);
            DemoRoom.FrameRule.Add(DemoWorld.Stair);
            Act1Cameras.Moves.Clear();
            if (whole)
            {
                DemoRoom.Warp = null;
                DemoRoom.CameraInset = 0.35f; // the greybox inset: the same cell cameras as Demo.unity
                foreach (RoomSpec spec in lowerSpecs) lower[spec.Id] = DemoWorld.BuildOne(scene, world, spec, catalog, ledger);
                foreach (DemoRoom r in lower.Values) r.Root.SetActive(true);
                Physics.SyncTransforms();
                foreach (DemoRoom r in lower.Values) r.Reframe(); // the frame rule, now that every shared wall stands
                Physics.SyncTransforms();
                DemoWorld.ScreenDirections(world, lower);
                // The brain fight's wiring BEFORE the art (round 295 review): it paints every renderer of B1's room with the greybox brain
                // colour, so after the art it painted the textured faces flat and unlit.
                DemoBrain.Wire(lower);
                if (art)
                {
                    Act1Art.DressRooms(lower, lowerSpecs.ToDictionary(sp => sp.Id, sp => sp));
                    Act1Lower.Build(lower, lowerSpecs.ToDictionary(sp => sp.Id, sp => sp));
                    Act1Growth.Build(lower); // rounds 301 and 321: the growth of B1, before the camera passes (its flesh is in their frames)
                    Act1Words.Build(lower); // sweep items 9 and 10: the signs and logs with no code, the Machina cabinet in R1
                    Act1Rooms399.Lower(lower); // round 399: G3, G4, G9b, G13b, G18
                    Act1Trap.PlanPhase(lower); // sweep item 3: the fuse room G16 and the fuse door of G3
                    Act1Finish.Rooms(lower); // rounds 399 and 400: the finishing pass (screens, sinks, sheets, fire, G16, G19)
                    Physics.SyncTransforms();
                    Act1Art.SolidProps(lower); // the colliders at the plan place (Act1Art.Colliders reads the room's rect)
                    Physics.SyncTransforms();
                }
                Act1Cameras.DropBlocked(lower); // a lens that a true-size prop blocks goes; the coverage adds one where needed
                // Round 300, step 2: the frame rule again after the props (the art adds them): the lenses clear, the cell cameras reframed in
                // their cells, then every camera still unclean takes the nearest clean pose.
                // Round 300, step 4: the frame rule meets the drawn meshes too (the sheets, the ribs, the props with no collider).
                Debug.Log($"[FrameRule] floor 1: {GlorifiedBody.Automation.CameraCoverage.MakeSightProxies()} sight proxies");
                Act1Cameras.ClearLenses(Act1Cameras.Owners(lower.Values), "floor 1, after the props");
                foreach (DemoRoom r in lower.Values)
                    foreach (string m in r.Reframe()) Act1Cameras.Moves.Add(m + " (floor 1, its cell after the props)");
                Physics.SyncTransforms();
                Act1Cameras.Reframe(Act1Cameras.Owners(lower.Values), "floor 1, after the props");
                lowerAdded = Act1Cameras.AddForCoverage(lower);
                // A camera the coverage added can flip her screen direction at a cut with a cell camera: the 180 pass again (it moves only cell
                // cameras), then the coverage again for what that move left.
                Physics.SyncTransforms();
                DemoWorld.ScreenDirections(world, lower);
                lowerAdded.AddRange(Act1Cameras.AddForCoverage(lower));
                // Round 300: the cameras the frame passes and the coverage placed, checked on the 180 rule (the test checks every cut).
                Act1Cameras.FixFlips(world, Act1Cameras.Owners(lower.Values), "floor 1");
                lowerAdded.AddRange(Act1Cameras.AddForCoverage(lower));
                Act1Cameras.FixFlips(world, Act1Cameras.Owners(lower.Values), "floor 1, again");
                Act1Cameras.Check(Act1Cameras.Owners(lower.Values), "floor 1");
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); // the rooms move: the proxies would stay behind
                foreach (DemoRoom r in lower.Values) r.Root.transform.position += DemoWorld.Floor1Offset;
                // Round 729 (Bruno: "move the rooms away"): the coda rooms stand apart from the hospital (she comes to them by a cut).
                foreach (DemoRoom r in lower.Values)
                {
                    if (!CodaRooms.Contains(r.Spec.Id)) continue;
                    r.Root.transform.position += CodaOffset;
                    // The points of the coda's scripts (the back door of the R1 choice) were in plan metres: they move with the room.
                    foreach (GlorifiedBody.Story.ScriptedSequence sq in r.Root.GetComponentsInChildren<GlorifiedBody.Story.ScriptedSequence>(true))
                        foreach (GlorifiedBody.Story.ScriptStep st in sq.steps)
                            if (st.point != Vector3.zero) st.point += DemoWorld.Floor1Offset + CodaOffset;
                }
                Physics.SyncTransforms();
            }

            var rooms = new Dictionary<string, DemoRoom>();
            var warp = new Act1Warp(layout, stretched);
            DemoRoom.Warp = warp;
            DemoRoom.CameraInset = 0.7f; // a cell camera 0.35 m from a tiled wall saw the wall fill a side of its frame (round 276 review)
            try
            {
                foreach (RoomSpec g in greybox) rooms[g.Id] = DemoWorld.BuildOne(scene, world, stretched[g.Id], catalog, ledger);
            }
            finally { DemoRoom.Warp = null; }
            foreach (string note in warp.Notes) Debug.Log("[Act1Warp] " + note);
            foreach (DemoRoom r in rooms.Values.Concat(lower.Values)) r.Root.SetActive(true);
            Physics.SyncTransforms();

            // The stair down from W12: the greybox stair at the stretched door. The ward slice ends there (a wall at its foot); the whole
            // level goes on down to G1 (round 295).
            RoomSpec w12 = stretched["W12"];
            Door down = w12.Doors.First(d => d.To == DemoWorld.Stair);
            var place = new DemoWorld.StairPlace
            {
                X0 = down.At - 1.5f, X1 = down.At + 1.5f, Top = w12.Z0, RampTop = w12.Z0 - 2f, RampBottom = w12.Z0 - 10f, Bottom = w12.Z0 - 12f, // the greybox width (round 285)
                Drop = -DemoWorld.Floor1Offset.y, BlindFoot = !whole,
            };
            DemoWorld.StairRoom(world, place);
            var all = rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value);
            DemoWorld.Neighbours(all);
            DemoHold.Wire(rooms, hall: false);
            if (whole)
            {
                DemoWorld.Reinforcement(all); // the second fireteam of G2 (TeamReinforcement)
                // DemoBrain.Wire ran at the plan place, before the art (see above).
                DemoDark.Wire(all);           // the dark room of G9 and G9b
            }
            Hall(rooms["HT"], stretched);
            DemoRoom.CameraInset = 0.35f;
            // The greybox cameras at their stretched corners (round 279), then a camera only where the coverage rule needs one.
            // The 180 pass does not run: it moves cameras (DemoWorld.ScreenDirections); the test reports the cuts.
            Room stairRoom = world.GetComponentsInChildren<Room>(true).First(x => x.id == DemoWorld.Stair);
            Act1Cameras.Apply(rooms, stairRoom, warp, greyCams, new Vector3(down.At - (DemoWorld.StairX0 + DemoWorld.StairX1) * 0.5f, 0f, w12.Z0 - DemoWorld.StairTop));
            // Round 294: W16 is round; its things stand round the wall (Act1Details.ColdRoom, in the art).
            // Round 294: W14 grew to 14 x 8 m. A grid of four cameras along its south wall, all looking north at the wall of the code
            // (the 180 rule), placed BEFORE the art: the roof leaves its ribs clear of the lenses (Act1Art.DayRoom). The low camera that
            // looks up at the roof stays (round 279, the open ruling of rounds 147 and 148).
            Act1Cameras.GridFacing.Clear();
            if (rooms.TryGetValue("W14", out DemoRoom w14c))
            {
                Act1Cameras.Grid(w14c, 4, 1, north: true, camY: 3.4f); // 3.4 m in the 6 m room: the floor beside each lens and the far wall both in frame
                Act1Cameras.Keep(w14c, warp, greyCams, "Cam_W14_low");
            }
            // The two shots from the hall (round 277) are gone (round 285: only greybox cameras, and the ones the coverage needs).

            GameObject director = MenuLoopSetup.EnsureChild(world, "[CameraDirector]");
            MenuLoopSetup.EnsureComponent<FixedCameraDirector>(director).SetDefaultCamera(rooms["H1"].Cameras[0]);
            Room h1 = world.transform.Find("[H1]").GetComponent<Room>();
            MenuLoopSetup.EnsureCamera(h1.Centre + new Vector3(0f, 3f, -4f), h1.Centre, 60f);
            RoomKit.BakeNavMesh(world, navPath);
            if (art)
            {
                Act1Art.Dress(world, rooms, stretched, lower);
                Act1Finish.Rooms(rooms); // rounds 399 and 400: the finishing pass of floor 2
                Act1PlayFixes.Rooms(rooms); // round 553: the W14 show trigger at the doorways, the TV on the wall (before the last bake)
                if (whole) Act1Trap.Build(world, rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value)); // sweep items 2 and 3: the cold room trap, the copies to their rooms
                Debug.Log($"[Act1World] {Act1Logs.Build(rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value))} pickups show their carriers (round 399)");
                Act1Finish.World(rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value)); // rounds 399 and 400: the movable props, the sprinklers, the alarms, the hand truck
                Act1Rooms399.Upper(rooms); // round 399: the landing H6
                if (rooms.TryGetValue("W3", out DemoRoom w3)) Act1WardDoor.Build(w3.Root); // 2026-11-27: the double door of W3 and the ward beyond
                Act1InductionRoom.World(world); // rounds 569 to 572: the chair P114c and its program, the door to W9 and its keypad, the computer room W8b
                // Round 610 (2026-12-07): the bathrooms G22 and G23 off the Dining Hall, the clinic G24, the G13b waiting hall and the slides to G1.
                // Before the last bake (its props are out of it, its doorways in it); its camera pass comes after the last exit pass (WorldCameras).
                if (whole) Act1Round610.World(world);
                Debug.Log("[Act1World] the H4 table: " + Act1TheaterFixes.FitTable()); // 2026-12-06: the table's box under the drapes, the back rest its own box (the switch reaches the drapes)
                Act1NavProps.OutOfTheBake(world); // 2026-11-26: a prop that breaks carves its hole, and the hole goes with the prop
                // Round 286: the colliders took the true sizes of the props: the NavMesh again, on them.
                Physics.SyncTransforms();
                RoomKit.BakeNavMesh(world, navPath);
                if (whole)
                {
                    Debug.Log("[Act1World] the R2 to R3 door after the bake: " + Act1Audit.DoorRow(88.5f, -11f));
                }
            }
            // Round 290: a room that grew (Act1Layout.Grow) takes a grid of cameras that all look one way (the 180 rule), after the art, so
            // no grid camera hangs over a pod or a freezer.
            if (rooms.TryGetValue("H9", out DemoRoom h9)) Act1Cameras.Grid(h9, 4, 1); // round 294: 8.5 m wide, four cells
            if (rooms.TryGetValue("W16", out DemoRoom w16g)) Act1Cameras.Round(w16g); // round 294: the round room, eight cameras round the ring
            Physics.SyncTransforms();
            // Round 300, step 3: the frame rule on floor 2 (the greybox cameras, the grids and the stair): the lenses clear, then the nearest
            // clean pose for each camera still unclean, before the coverage rule adds a camera where the floor needs one.
            var floor2 = Act1Cameras.Owners(rooms.Values, stairRoom);
            Debug.Log($"[FrameRule] floor 2: {GlorifiedBody.Automation.CameraCoverage.MakeSightProxies()} sight proxies");
            Act1Cameras.ClearLenses(floor2, "floor 2");
            Act1Cameras.Reframe(floor2, "floor 2");
            AddedCameras = Act1Cameras.AddForCoverage(rooms); // after the art: the test's floor points include the art's floor faces
            Act1Cameras.FixFlips(world, floor2, "floor 2"); // round 300: the 180 rule on the moved and added cameras
            AddedCameras.AddRange(Act1Cameras.AddForCoverage(rooms));
            Act1Cameras.FixFlips(world, floor2, "floor 2, again");
            if (whole)
            {
                // Round 300, step 5: floor 1 again, in its final place with every thing of both floors built (Cam_G12_side passed at 11 % before
                // the move and failed at 17 % in the saved scene), then the 180 rule on the whole level.
                Act1Cameras.Reframe(Act1Cameras.Owners(lower.Values), "floor 1, in its place");
                var everyOwner = floor2.Concat(Act1Cameras.Owners(lower.Values)).ToList();
                var everyRoom = rooms.Concat(lower.Where(kv => !rooms.ContainsKey(kv.Key))).ToDictionary(kv => kv.Key, kv => kv.Value);
                Act1Cameras.FixFlips(world, everyOwner, "the whole level"); // after the trap and the art of both floors
                // The coverage again with no new camera (a 180 move may leave up to a tenth of a camera's points; a camera added here met
                // flips no pass could fix), then a last 180 pass that keeps every point.
                AddedCameras.AddRange(Act1Cameras.AddForCoverage(everyRoom, patchOnly: true));
                Act1Cameras.FixFlips(world, everyOwner, "the whole level, last", keepAll: true);
                Act1Cameras.Check(Act1Cameras.Owners(lower.Values), "floor 1, in its place");
            }
            AddedCameras.AddRange(lowerAdded);
            Act1Cameras.Check(floor2, "floor 2");
            GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); // never saved (DontSave), but gone before the save all the same
            foreach (string m in Act1Cameras.Moves) Debug.Log("[FrameMove] " + m);
            Debug.Log($"[FrameMove] {Act1Cameras.Moves.Count} camera moves by the frame passes");
            DemoRoom.FrameRule.Clear();
            // T59 (rounds 344 to 348): the plate of each sign's group or its own texture, the lit words, the 14 px rule from the final cameras.
            // Round 570: the lock of the Dining Hall G18 (the shutters, the stair, the breaker, the panel), before its signs are dressed.
            if (art) Act1DiningShutters.World(world);
            if (art) Act1Signs.Finish(world, Act1Art.ReportTag);
            // 2026-11-30, after the signs are dressed: the paper notes become logs, the signs with reading text are read in place, the SHORT capsules.
            if (art) Act1PlayFixes.World(rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value));
            // 2026-12-04: the airlock's signs on its glass, its reader takes the card, the stock keypad on every reader, no glow on the pickups.
            if (art) Act1HoldFixes.World(world);
            // Rounds 569 and 572: the standing consoles P113b under the window of the gallery H7, in place of the desks P108b.
            if (art) Act1GalleryConsoles.World(world);
            // Round 569: the unarmed scientists of the gallery H7 run to H8 ahead of her, and the door shuts behind them.
            if (art) Act1GalleryFlight.World(world);
            // 2026-12-06: the picked stock models in place of the last boxes (H4, G4, G9, G12, G13, G17, R1, R2, R3).
            if (art) Act1PlacedArt.World(world);
            // 2026-12-06: the toll yard R3 under the open sky (Bruno: "the barrier should be on the open skies, not in a closed-off room").
            if (art) Act1TollYard.World(world);
            // 2026-12-07 (Bruno): the forecourt of the GALLOP station R1b, south of the shop, with its canopy, pumps, signs and freezer.
            if (art) Act1Forecourt.World(world);
            // Rounds 583 to 586: the obligatory art puzzle: the U0 steel door, the reward drawer in the base of Modesty, the PA and the lamps.
            if (art) Act1ArtPuzzleLock.World(world);
            // Round 598: the G8 squad at her first visit, and L13 on the launcher case when the firemen come to G8.
            if (art) Act1Round598.World(world);
            // Rounds 599 to 602: the six crayon drawings of the day room W14 (examined, not taken).
            if (art) Act1W14Drawings.World(world);
            // 2026-12-13 (Bruno: the code "painted onto the wall itself in a large and more obvious way"): 867 / 5309 in the bay east of the crayon code, examined and scanned (C12).
            if (art) Act1W14WallCode.World(world);
            // 2026-12-07 (Bruno): Chéri's Employee of the Month plaques in G10 and G11, beside the corkboards.
            if (art) Act1CheriPlaques.World(world);
            // Round 598: the four one-way shortcut doors SC1 to SC4, their pull stations, and every fire door lever unlit (2026-12-07).
            if (art) Act1Shortcuts.World(world);
            // Round 615: the framed motivational poster of G7, on the wall a G7 camera shows best.
            if (art) Act1G7Poster.World(world);
            // Round 616: the two documents of the chapel G4, the book of intentions on a lectern and the notice of the week on the wall.
            if (art) Act1ChapelDocs.World(world);
            // 2026-12-07 (Bruno: "the candles are too close to the chair"): the chapel's candle stand round the ring, away from the pew.
            if (art) Act1ChapelCandles.World(world);
            // Round 618: the switches, the halon abort button and the UPS units are unlit as every interactable. The crates are lit.
            if (art) Act1InteractLight.World(world);
            // Rounds 647, 648 and 656: the whiteboard's transfer time, the mother's dry bay in X1, the empty chair of G9, the wake in the new order.
            if (art) Act1Round647.World(world);
            // Round 673: the cameras of the cold room W16 (the low cameras, the close-up through the frosted port of bay 2), and L48 and L49 in U1.
            if (art) Act1Round673.World(world);
            // Round 732: the enemy ladder of act 1: the call 1B in W9, the W9 fireteam from W12, the W2 lift post, the W5 guards to W13, the G5 shotgun, the G2 grenadier.
            if (art) Act1Round732.World(world);
            // Round 752: no tableau in the wake, Stevens' speech in H3 after the guards, her back on the backboard and the straps round her body.
            if (art) Act1Round752.World(world);
            // Round 778: the act 1 expansion in greybox: the patient wing, the lifts T1 and T2, the tops of the towers, the records floor, with their gameplay.
            if (art) Act1Wing.World(world, whole);
            // The last camera pass (2026-11-22, Bruno: "Fix the exits"), after the signs: their faces are in the sight proxies of the frame rule
            // (Act1FrameRuleTests). The frames over their limit, then every exit in the view of the camera of the floor in front of it.
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            var camRooms = rooms.Concat(lower.Where(kv => !rooms.ContainsKey(kv.Key))).ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (string line in Act1Cameras.ExitsAndFrames(camRooms, world)) Debug.Log("[Act1Exits] " + line);
            foreach (string row in Act1Cameras.MoveRows) Debug.Log("[Act1ExitsTsv]\t" + row);
            // Rounds 610 and 736 to 739: the camera passes of the new rooms G22, G23 and G24 (the reframe, the 180 rule, the exit pass) and the G22
            // corner (MenCorner), as Act1Round610.PatchNewRooms ran them on the saved scene. Those rooms are not DemoRooms, so the last exit pass
            // above leaves them out. The cameras of G18, G13b and G1 keep the poses of the build's own passes (their exit pass in Cameras() ran
            // over 30 minutes in batch). The exit pass looks at the whole world: about 30 minutes with no log line (check the CPU).
            if (art && whole)
            {
                Act1Round610.WorldNewRoomCameras(world);
                // T84 steps 2 and F: the exit and frame pass on G4 and G11 with the frame rule on (Cam_G4_08, Cam_G11_03; the pass above runs
                // after DemoRoom.FrameRule.Clear), as Act1OldFailures.Patch ran it on the saved scenes.
                foreach (string line in Act1Round610.ExitCameras("G4", "G11")) Debug.Log("[Act1World] T84 " + line);
                GlorifiedBody.Automation.CameraCoverage.MakeSightProxies(); // WorldNewRoomCameras drops the proxies: the dressing below needs them
            }
            // 2026-12-14 (Bruno): the dressing of W5, W2 and G1 (T86), after the last camera pass: it judges each prop by the final frames.
            // 2026-12-14 (Bruno: "Build the carry"): the camera passes are searches, so a fresh build finds other cameras than the saved
            // scene holds. The saved rig of each room (its [Cameras] group and ShotPoint_ markers) comes back if the room's shell did not
            // change. A room with a new shell keeps the cameras of the passes above. Report: runs/camera_carry_<scene>.txt.
            if (art && cameraRigs != null) Debug.Log("[Act1World] camera carry: " + Act1CameraCarry.Apply(world, cameraRigs, camRooms));
            if (art) Act1DressingW5W2G1.World(world, whole);
            if (art) Act1DressingPass2.World(world, whole); // 2026-12-15 (Bruno): the dressing pass 2 of ten rooms (T87), after T86
            GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            if (art) Act1Grade.Add(scene); // round 404: the strong grade, the dark rooms lifted
            if (art && whole) Act1ZoneLight.World(world); // round 655: the zone light (after the grade: G18 copies it for its local volume)
            if (art && !whole) Debug.Log("[Act1Tint] " + Act1Tint.World(world)); // round 470: the ward slice keeps the purple and blue tint (no zone light there)
            // 2026-12-14: the breakable props out of the bake again. The first pass (above, after the art) runs before the props of the later
            // passes (Act1PlacedArt: the R1 snack shelves, the H7 console row ...), so those kept their colliders in the bake. The pass keeps a carve that is there.
            if (art) Act1NavProps.OutOfTheBake(world);
            // The hand fixes of the saved scene that no builder makes (Act1CameraCarry.PoseRows), last, before the save.
            if (art && cameraRigs != null) Debug.Log("[Act1World] hand-fix poses: " + Act1CameraCarry.ApplyPoses(world, cameraRigs));
            EditorSceneManager.SaveScene(scene, scenePath);
            Resight(scenePath);
            if (art) Act1SightCarry.Apply(scenePath, sightBakes); // the bakes back on the cameras that did not move; the rest listed for a new bake
            if (art && !skipProbes) BakeProbes(scenePath, whole ? ProbeFolder : WardProbeFolder);
            else if (art) ReuseProbes(scenePath, whole ? ProbeFolder : WardProbeFolder);
            MenuLoopSetup.CleanBuildSettings();
            if (whole) ExportLayout(layout, stretched, lower);
            AssetDatabase.SaveAssets();
            int cameras = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Debug.Log($"[Act1World] built {scenePath}: {rooms.Count + lower.Count + 1} rooms, {cameras} cameras, art {(art ? "on" : "off")}");
        }

        /// <summary>
        /// The second Act1NavProps pass of Build on the saved scenes, with no build (2026-12-14: for the scenes of a build that ran before that
        /// pass was in Build). Run BakeAllProbes after it: its fresh NavMesh bake uses the new modifiers.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.NavPropsAgain
        /// </summary>
        public static void NavPropsAgain()
        {
            foreach (string path in new[] { ScenePath, WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                GameObject world = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[World]");
                if (world == null) { Debug.LogError("[Act1World] no [World] in " + path); continue; }
                Act1NavProps.OutOfTheBake(world);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[Act1World] the breakable props out of the bake again: " + path);
            }
        }

        public const string LightingPath = "Assets/_Game/Rendering/GB_Act1Bake.lighting";

        /// <summary>
        /// The bounce light of the slice (the standing pick of 2026-10-22): the look test's numbers (indirect only, the spots stay
        /// live and hard, two bounces, the ambient occlusion), at 5 texels a metre for a whole floor on this PC's 4 cores.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.Bake
        /// </summary>
        [MenuItem("GlorifiedBody/Act 1/Bake the slice", priority = 3)]
        public static void Bake()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (settings == null)
            {
                settings = Object.Instantiate(LookTestSetup.EnsureLightingSettings());
                AssetDatabase.CreateAsset(settings, LightingPath);
            }
            settings.name = "GB_Act1Bake";
            settings.lightmapResolution = 5f;
            settings.indirectSampleCount = 128;
            settings.directSampleCount = 16;
            settings.lightmapMaxSize = 2048;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            LookTestSetup.Bake(ScenePath, settings);
        }

        public const string ProbeFolder = Folder + "/Act1_Probes";
        public const string WardProbeFolder = Folder + "/Act1_Ward_Probes";

        /// <summary>
        /// The reflection probes alone (round 286, Bruno: "Yes, start it"; round 280 still holds: no lightmap bake). The scene has no
        /// lighting data, so a Baked probe had no cubemap and every glossy or metal surface reflected black. Each room's probe is
        /// rendered once from the live light (Lightmapping.BakeReflectionProbe) to Scenes/Act1/Act1_Probes/RP_&lt;room&gt;.exr and set
        /// as the Custom cubemap of that probe. Lucy is hidden for it. Seconds, not the minutes of a bake.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BakeProbes
        /// </summary>
        [MenuItem("GlorifiedBody/Act 1/Bake the reflection probes", priority = 4)]
        public static void BakeProbes() => BakeProbes(ScenePath, ProbeFolder);

        /// <summary>The probes of both scenes again, with no build (tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BakeAllProbes).</summary>
        public static void BakeAllProbes()
        {
            BakeProbes(ScenePath, ProbeFolder);
            BakeProbes(WardScenePath, WardProbeFolder);
        }

        /// <summary>The probes of the whole level only (tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BakeWholeProbes), after BuildWhole.</summary>
        public static void BakeWholeProbes() => BakeProbes(ScenePath, ProbeFolder);

        public static void BakeProbes(string scenePath, string probeFolder) => BakeProbes(scenePath, probeFolder, null);

        /// <summary>
        /// Round 778: with a list of room ids, only the probes of those rooms (a room that moved: Act1Wing.ColdProbe). Then there is no
        /// NavMesh bake and no tint pass, so use it only for a room with no tinted cubemap.
        /// </summary>
        public static void BakeProbes(string scenePath, string probeFolder, ICollection<string> only)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath);
            // The NavMesh again in this fresh session (sweep 2026-11-20): the bake in the build session left the doorway R2 to R3 out
            // (its sources were the two floors only, and a bake of the same scene in a fresh session joins them). Then the probes.
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
            if (navRoot != null && only == null)
            {
                RoomKit.BakeNavMesh(navRoot, scenePath == ScenePath ? NavPath : WardNavPath);
                if (scenePath == ScenePath) Debug.Log("[Act1World] the R2 to R3 door after the fresh bake: " + Act1Audit.DoorRow(88.5f, -11f));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Directory.CreateDirectory(probeFolder);
            var hidden = new List<Renderer>();
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player"))
                foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hidden.Add(r); }
            int baked = 0;
            var failed = new List<string>();
            foreach (ReflectionProbe probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(p => p.name))
            {
                Room room = probe.GetComponentInParent<Room>(true);
                string id = room != null ? room.id : probe.gameObject.name;
                if (only != null && !only.Contains(id)) continue;
                string path = $"{probeFolder}/RP_{id}.exr";
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
                // Round 399: the whole room, not only the pieces with a static flag. Without this the bake saw almost no wall or floor, and
                // every probe of the level held Unity's default navy background: all metal and every glossy floor reflected blue.
                probe.renderDynamicObjects = true;
                Free(probe, room);
                probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = Color.black;
                // Round 295: only the lights of its room and the rooms next to it (the whole level has about 270 lamps; a cubemap face that
                // saw the lamps of both floors broke URP's light clusters, "sub array range 0-31"). The room reflects its own light.
                var near = new HashSet<string> { id };
                if (room != null && room.neighbours != null) near.UnionWith(room.neighbours);
                var off = new List<Light>();
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    Room lr = l.GetComponentInParent<Room>(true);
                    if (l.enabled && lr != null && !near.Contains(lr.id)) { l.enabled = false; off.Add(l); }
                }
                // The other probes off too: URP's Forward+ bins the probes with the lights (the same cluster error with many probes in view).
                var otherProbes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Where(p => p != probe && p.enabled).ToList();
                foreach (ReflectionProbe p in otherProbes) p.enabled = false;
                bool ok = Lightmapping.BakeReflectionProbe(probe, path);
                foreach (ReflectionProbe p in otherProbes) p.enabled = true;
                foreach (Light l in off) l.enabled = true;
                if (!ok) { failed.Add(id); continue; }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(path) is TextureImporter imp && imp.textureShape != TextureImporterShape.TextureCube)
                {
                    imp.textureShape = TextureImporterShape.TextureCube;
                    imp.SaveAndReimport();
                }
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                if (probe.customBakedTexture == null) { failed.Add(id + " (no cubemap)"); continue; }
                // A white, strongly lit room (the Hold) reflected itself to pure white on its own glossy floor: its probe is dimmed to the level of the others.
                float light = Brightness(path);
                probe.intensity = light > ProbeLight ? ProbeLight / light : 1f;
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[Act1World] probe {0}: mean light {1:0.00}, intensity {2:0.00}", id, light, probe.intensity));
                EditorUtility.SetDirty(probe);
                baked++;
            }
            foreach (Renderer r in hidden) r.enabled = true;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Act1World] reflection probes: {baked} baked alone to {probeFolder}" + (failed.Count > 0 ? $"; failed: {string.Join(", ", failed)}" : ""));
            if (failed.Count > 0) Debug.LogError("[Act1World] reflection probes failed: " + string.Join(", ", failed));
            if (only != null) return;
            if (scenePath == ScenePath) Act1ZoneLight.Reflections(scenePath, probeFolder); // round 655: the zone rooms' tinted cubemaps
            else if (scenePath == WardScenePath) Act1Tint.Reflections(scenePath, probeFolder); // round 471: the ward slice's tinted cubemaps
        }

        /// <summary>The mean light a probe may give, linear (round 399, PROPOSED).</summary>
        private const float ProbeLight = 0.2f;

        /// <summary>The mean of a cubemap file, linear.</summary>
        private static float Brightness(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return 0f;
            if (!imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null) return 0f;
            float sum = 0f;
            int n = 0, mip = Mathf.Max(0, cube.mipmapCount - 4);
            for (int f = 0; f < 6; f++)
                foreach (Color c in cube.GetPixels((CubemapFace)f, mip)) { sum += Mathf.Min(4f, c.r * 0.21f + c.g * 0.72f + c.b * 0.07f); n++; }
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>The probe stands clear of any solid (the G5 probe stood inside the statue of Modesty); its box stays the room's box.</summary>
        private static void Free(ReflectionProbe probe, Room room)
        {
            Transform t = probe.transform;
            Vector3 box = t.position + probe.center;
            int solid = LayerMask.GetMask("Default");
            float reach = Mathf.Min(probe.size.x, probe.size.z) * 0.5f - 0.8f;
            foreach (float d in new[] { 0f, 0.9f, 1.5f, 2.2f, 3f })
            {
                if (d > 0f && d > reach) break;
                for (int k = 0; k < (d == 0f ? 1 : 8); k++)
                {
                    float a = k * Mathf.PI * 0.25f;
                    Vector3 p = box + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                    if (Physics.CheckSphere(p, 0.55f, solid, QueryTriggerInteraction.Ignore)) continue;
                    if (d > 0f) Debug.Log($"[Act1World] probe {(room != null ? room.id : probe.name)}: moved {d:0.0} m out of a solid");
                    t.position = p;
                    probe.center = box - p;
                    return;
                }
            }
        }

        /// <summary>
        /// The cubemaps of the last probe bake on the new build's probes (2026-11-21, T59): a build with no probe bake (BuildAll) left every
        /// Custom probe with no cubemap, so glossy and metal surfaces reflected black until BakeAllProbes ran. A cubemap that exists is set
        /// again; a room with none is logged. BakeAllProbes still renders them fresh.
        /// </summary>
        public static void ReuseProbes(string scenePath, string probeFolder)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath);
            int set = 0;
            var missing = new List<string>();
            foreach (ReflectionProbe probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (probe.customBakedTexture != null) continue;
                Room room = probe.GetComponentInParent<Room>(true);
                string id = room != null ? room.id : probe.gameObject.name;
                var tex = AssetDatabase.LoadAssetAtPath<Texture>($"{probeFolder}/RP_{id}.exr");
                if (tex == null) { missing.Add(id); continue; }
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
                probe.customBakedTexture = tex;
                EditorUtility.SetDirty(probe);
                set++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Act1World] reflection probes: {set} take the cubemap of the last bake in {probeFolder}" + (missing.Count > 0 ? $"; none for {string.Join(", ", missing)}" : "") +
                      " (run BakeAllProbes for fresh ones)");
            if (scenePath == ScenePath) Act1ZoneLight.Reflections(scenePath, probeFolder); // round 655: the zone rooms' tinted cubemaps
            else if (scenePath == WardScenePath) Act1Tint.Reflections(scenePath, probeFolder); // round 471: the ward slice's tinted cubemaps
        }

        /// <summary>The sight lists of the cameras, on the saved scene (as DemoWorld.Resight did before the Demo scene was retired).</summary>
        public static void Resight() => Resight(ScenePath);

        public static void Resight(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath);
            GameObject world = scene.GetRootGameObjects().First(g => g.GetComponentInChildren<Room>(true) != null);
            SightAll(world);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>The sight lists of every camera of an open world (Resight, and Act1Wing after its camera pass). It does not save.</summary>
        internal static void SightAll(GameObject world)
        {
            DemoWorld.Sight(world);
            // The box of the Hold has clear walls (§5.0): its cameras draw the tube and the landing across the hall too. The wall
            // boxes stay solid for the sight scan, so this is added by hand. Only the cull reads it.
            string[] box = { "H1", "H2", "H2b", "H3", "H3b", "H4", "H5" };
            string[] across = box.Concat(new[] { "HT", "H6", "H7" }).ToArray();
            foreach (FixedCamera cam in world.GetComponentsInChildren<FixedCamera>(true))
            {
                Room own = cam.GetComponentInParent<Room>(true);
                bool inBox = own != null && box.Contains(own.id), gallery = own != null && (own.id == "H7" || own.id == "H6" || own.id == "HT");
                if (own == null || !(inBox || gallery)) continue;
                cam.sees = (cam.sees ?? new string[0]).Concat(new[] { own.id }).Concat(across).Distinct().OrderBy(id => id, System.StringComparer.Ordinal).ToArray();
                EditorUtility.SetDirty(cam);
            }
        }

        /// <summary>
        /// The black hall of the Hold (§5.0) at the size of the stretched box: the greybox hall (DemoHold.Hall) with every edge
        /// through the layout. The box hangs in it on four cables at its corners. Visual only, no collider, no shadow.
        /// </summary>
        private static void Hall(DemoRoom tube, Dictionary<string, RoomSpec> s)
        {
            GameObject hall = MenuLoopSetup.EnsureChild(tube.Root, "[Hall]");
            Material black = DemoRoom.Colour("hall_black", new Color(0.02f, 0.02f, 0.025f));
            // The hall is larger than in the greybox (round 277: the box is a lantern in a black hall, H00 v3b): room round the box for the view.
            float x0 = s["H6"].X0 - 0.3f, x1 = s["H1"].X1 + 12f, z0 = s["H7"].Z1, z1 = s["H4"].Z1 + 8f, y0 = -12f, y1 = 12f;
            float southFrom = s["H6"].X1; // from the landing on (the greybox wall started half way along the tube: a camera of the tube saw past its end)
            void Piece(string name, Vector3 centre, Vector3 size, Material m)
            {
                GameObject obj = RoomKit.Box(hall, name, centre, size);
                Object.DestroyImmediate(obj.GetComponent<Collider>());
                Renderer r = obj.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Piece("Hall_Pit", new Vector3((x0 + x1) * 0.5f, y0, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.2f, z1 - z0), black);
            Piece("Hall_North", new Vector3((x0 + x1) * 0.5f, 0f, z1), new Vector3(x1 - x0, y1 - y0, 0.2f), black);
            Piece("Hall_East", new Vector3(x1, 0f, (z0 + z1) * 0.5f), new Vector3(0.2f, y1 - y0, z1 - z0), black);
            Piece("Hall_South", new Vector3((southFrom + x1) * 0.5f, 0f, z0 + 0.3f), new Vector3(x1 - southFrom, y1 - y0, 0.2f), black);
            Piece("Hall_Top", new Vector3((x0 + x1) * 0.5f, y1, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.2f, z1 - z0), black);
            Piece("Hall_West", new Vector3(x0, 0f, (z0 + z1) * 0.5f), new Vector3(0.2f, y1 - y0, z1 - z0), black);
            // The four cables at the corners of the box (H5 to H1, H5 to H4 north).
            Material steel = DemoRoom.Colour("hall_cable", new Color(0.4f, 0.4f, 0.42f));
            // Four single cables, one at each corner of the box (H00 v3b had pairs: its fault, round 277).
            foreach ((string n, float x, float z) in new[] { ("SW", s["H5"].X0 + 0.15f, s["H5"].Z0 + 0.15f), ("SE", s["H1"].X1 - 0.15f, s["H1"].Z0 + 0.15f),
                ("NE", s["H1"].X1 - 0.15f, s["H1"].Z1 - 0.15f), ("NW", s["H4"].X0 + 0.15f, s["H4"].Z1 - 0.15f) })
                Piece($"Cable_{n}", new Vector3(x, 6f, z), new Vector3(0.06f, 6f, 0.06f), steel);
        }

        /// <summary>
        /// Two cameras out in the black hall that frame the box as H00 v3b does (round 277, item 9): from the south-east (the box,
        /// the landing far left) and from the north-east (the box, the gallery's lit window behind it). They have no zone: a
        /// camera outside the box needs see-through walls for the coverage rule (the walls are solid boxes for the sight scan),
        /// so they are shots for now, not play cameras. Under H1's cameras.
        /// </summary>
        private static void HallCameras(Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(rooms["H1"].Root, "[Cameras]");
            Vector3 box = new Vector3((s["H5"].X0 + s["H1"].X1) * 0.5f, 0.6f, (s["H1"].Z0 + s["H1"].Z1) * 0.5f);
            var cams = new List<FixedCamera>
            {
                MenuLoopSetup.EnsureFixedCamera(root, "Cam_H1_hall", new Vector3(s["H1"].X1 + 9f, 1.2f, s["H1"].Z0 - 4.5f), box + new Vector3(-3f, 0f, 2f), 55f),
                MenuLoopSetup.EnsureFixedCamera(root, "Cam_H1_hall_north", new Vector3(s["H1"].X1 + 10f, 2.6f, s["H4"].Z1 + 6f), box + new Vector3(-4f, 0f, -3f), 60f),
            };
            foreach (FixedCamera c in cams)
            {
                c.sees = new[] { "H1", "H2", "H2b", "H3", "H3b", "H4", "H5", "H6", "H7", "HT" };
                rooms["H1"].Cameras.Add(c);
            }
            MenuLoopSetup.EnsureShotPoints(cams.ToArray());
            foreach (FixedCamera c in cams)
            {
                GameObject shot = GameObject.Find("ShotPoint_" + c.cameraName);
                if (shot != null) shot.transform.SetParent(rooms["H1"].Root.transform, true);
            }
        }

        // ── The export for the map ───────────────────────────────────

        /// <summary>
        /// The stretched rooms for the map script: id, title, x0, z0, x1, z1 (metres, x east, z north, the ward's frame), the
        /// greybox rect, and the doors (side, at, to, width). Next to the map atlas: Resources/Map/act1_layout.json.
        /// </summary>
        public static void ExportLayout(Act1Layout layout, Dictionary<string, RoomSpec> stretched, Dictionary<string, DemoRoom> lower = null)
        {
            string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            var sb = new StringBuilder();
            sb.Append("{\n  \"floor\": \"").Append(layout.Floor).Append("\",\n  \"note\": \"Act1 slice, round 276: every room edge and door through the layout table (Act1Layout.Bands). Metres, x east, z north.\",\n");
            sb.Append("  \"bands\": [\n");
            sb.Append(string.Join(",\n", Act1Layout.Bands.Select(b => $"    {{\"axis\": \"{b.Axis}\", \"from\": {F(b.From)}, \"to\": {F(b.To)}, \"scale\": {F(b.Scale)}, \"why\": \"{b.Why.Replace("\"", "'")}\"}}")));
            sb.Append($"\n  ],\n  \"default_scale\": {F(Act1Layout.RoomScale)},\n  \"rooms\": [\n");
            var rows = new List<string>();
            foreach (RoomSpec s in stretched.Values.OrderBy(r => r.Id, System.StringComparer.Ordinal))
            {
                RoomSpec g = layout.Greybox(s.Id);
                string doors = string.Join(", ", s.Doors.Select(d =>
                {
                    Vector3 m = d.Side == 'N' ? new Vector3(d.At, 0f, s.Z1) : d.Side == 'S' ? new Vector3(d.At, 0f, s.Z0) : d.Side == 'E' ? new Vector3(s.X1, 0f, d.At) : new Vector3(s.X0, 0f, d.At);
                    return $"{{\"side\": \"{d.Side}\", \"at\": {F(d.At)}, \"x\": {F(m.x)}, \"z\": {F(m.z)}, \"to\": \"{d.To}\", \"width\": {F(d.Width)}, \"fire\": {(d.Fire ? "true" : "false")}}}";
                }));
                rows.Add($"    {{\"id\": \"{s.Id}\", \"title\": \"{s.Title.Replace("\"", "'")}\", \"x0\": {F(s.X0)}, \"z0\": {F(s.Z0)}, \"x1\": {F(s.X1)}, \"z1\": {F(s.Z1)}, " +
                         $"\"width\": {F(s.Width)}, \"depth\": {F(s.Depth)}, \"height\": {F(s.Height)}, " +
                         $"\"greybox\": [{F(g.X0)}, {F(g.Z0)}, {F(g.X1)}, {F(g.Z1)}], \"doors\": [{doors}]" +
                         (s.Id == "W16" ? $", \"round\": {{\"x\": {F(Act1Details.ColdCentre.x)}, \"z\": {F(Act1Details.ColdCentre.y)}, \"r\": {F(Act1Details.ColdRadius)}, \"machine\": 2.3}}" : "") + "}");
            }
            // Round 295: the rooms below the stair, at their plan place (the frame of the map atlas, floor 1 metres), with their map floor.
            if (lower != null)
                foreach (DemoRoom dr in lower.Values.OrderBy(r => r.Spec.Id, System.StringComparer.Ordinal))
                {
                    RoomSpec s = dr.Spec;
                    string doors = string.Join(", ", s.Doors.Select(d => $"{{\"side\": \"{d.Side}\", \"at\": {F(d.At)}, \"to\": \"{d.To}\", \"width\": {F(d.Width)}, \"fire\": {(d.Fire ? "true" : "false")}}}"));
                    rows.Add($"    {{\"id\": \"{s.Id}\", \"title\": \"{s.Title.Replace("\"", "'")}\", \"map_floor\": \"{s.Floor}\", \"x0\": {F(s.X0)}, \"z0\": {F(s.Z0)}, \"x1\": {F(s.X1)}, \"z1\": {F(s.Z1)}, " +
                             $"\"width\": {F(s.Width)}, \"depth\": {F(s.Depth)}, \"height\": {F(s.Height)}, \"greybox\": [{F(s.X0)}, {F(s.Z0)}, {F(s.X1)}, {F(s.Z1)}], \"doors\": [{doors}]}}");
                }
            Act1InductionRoom.Layout(rows, F); // round 569: the computer room W8b and its doorway in W8
            Act1Forecourt.Layout(rows, F); // 2026-12-07: the forecourt R1b and its doorway in the shop R1
            Room stair = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == DemoWorld.Stair);
            if (stair != null)
                rows.Add($"    {{\"id\": \"S1\", \"title\": \"STAIRS\", \"x0\": {F(stair.rect.x)}, \"z0\": {F(stair.rect.y)}, \"x1\": {F(stair.rect.z)}, \"z1\": {F(stair.rect.w)}, " +
                         $"\"width\": {F(stair.rect.z - stair.rect.x)}, \"depth\": {F(stair.rect.w - stair.rect.y)}, \"height\": 3, \"greybox\": null, \"doors\": []}}");
            sb.Append(string.Join(",\n", rows)).Append("\n  ]\n}\n");
            File.WriteAllText(LayoutJsonPath, sb.ToString());
            AssetDatabase.ImportAsset(LayoutJsonPath);
            Debug.Log($"[Act1World] the layout for the map: {LayoutJsonPath}, {rows.Count} rooms");
        }

        /// <summary>The layout JSON again with no build (after a change of the table only the export; the scene needs BuildAll).</summary>
        public static void Export()
        {
            Act1Layout layout = Layout();
            ExportLayout(layout, layout.Rooms.ToDictionary(g => g.Id, g => layout.Stretch(g)));
        }
    }
}
#endif
