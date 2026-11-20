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
        public const string SceneName = "Act1";
        public const string Folder = MenuLoopSetup.ScenesFolder + "/Act1";
        public const string ScenePath = Folder + "/" + SceneName + ".unity";
        public const string NavPath = Folder + "/" + SceneName + "_NavMesh.asset";
        /// <summary>The stretched rooms for the map script (game/act1_map_v3.py), next to the map atlas.</summary>
        public const string LayoutJsonPath = MapAtlasSetup.AtlasFolder + "/act1_layout.json";

        /// <summary>The layout and the art (the default build).</summary>
        [MenuItem("GlorifiedBody/Act 1/Build the slice (layout and art)", priority = 1)]
        public static void BuildAll() => Build(art: true);

        /// <summary>The layout only, greybox look (milestone A of round 276).</summary>
        [MenuItem("GlorifiedBody/Act 1/Build the slice (layout only)", priority = 2)]
        public static void BuildLayout() => Build(art: false);

        /// <summary>The cameras the coverage rule added in the last build (round 279: report every one).</summary>
        public static List<string> AddedCameras = new List<string>();

        public static Act1Layout Layout() => new Act1Layout(DemoItems.Floor2, DemoWard.Rooms());

        private static void Build(bool art)
        {
            Directory.CreateDirectory(Folder);
            // The cameras of the greybox, first (round 279: "use them"): Demo.unity opens alone, then the new scene.
            var ids = new HashSet<string>(DemoWard.Rooms().Select(r => r.Id)) { DemoWorld.Stair };
            List<Act1Cameras.Cam> greyCams = Act1Cameras.ReadGreybox(ids);
            BarkBookSetup.Build();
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

            List<RoomSpec> greybox = DemoWard.Rooms();
            Act1Layout layout = new Act1Layout(DemoItems.Floor2, greybox);
            Debug.Log(layout.Describe());
            var stretched = greybox.ToDictionary(g => g.Id, g => layout.Stretch(g));
            foreach (RoomSpec st in stretched.Values) st.AuthoredCameras = true; // no cell search: the greybox cameras come back (Act1Cameras)
            var ledger = new WallLedger(stretched.Values.ToList());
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
            foreach (DemoRoom r in rooms.Values) r.Root.SetActive(true);
            Physics.SyncTransforms();

            // The stair down from W12: the greybox stair at the stretched door, a wall at its foot (the slice ends).
            RoomSpec w12 = stretched["W12"];
            Door down = w12.Doors.First(d => d.To == DemoWorld.Stair);
            var place = new DemoWorld.StairPlace
            {
                X0 = down.At - 1.5f, X1 = down.At + 1.5f, Top = w12.Z0, RampTop = w12.Z0 - 2f, RampBottom = w12.Z0 - 10f, Bottom = w12.Z0 - 12f, // the greybox width (round 285)
                Drop = -DemoWorld.Floor1Offset.y, BlindFoot = true,
            };
            DemoWorld.StairRoom(world, place);
            DemoWorld.Neighbours(rooms);
            DemoHold.Wire(rooms, hall: false);
            Hall(rooms["HT"], stretched);
            DemoRoom.CameraInset = 0.35f;
            // The greybox cameras at their stretched corners (round 279), then a camera only where the coverage rule needs one.
            // The 180 pass does not run: it moves cameras (DemoWorld.ScreenDirections); the test reports the cuts.
            Room stairRoom = world.GetComponentsInChildren<Room>(true).First(x => x.id == DemoWorld.Stair);
            Act1Cameras.Apply(rooms, stairRoom, warp, greyCams, new Vector3(down.At - (DemoWorld.StairX0 + DemoWorld.StairX1) * 0.5f, 0f, w12.Z0 - DemoWorld.StairTop));
            // Round 290: the open leaf of the freezer of v1 (2.2 m) stood by the W16 door: it goes to the freezers of v2, open beside the
            // first one on the south wall (Act1Details.ColdRoom).
            if (rooms.TryGetValue("W16", out DemoRoom w16))
            {
                Transform leaf = w16.Props.transform.Find("Freezer_Leaf");
                RoomSpec cs = stretched["W16"];
                // Open beside the first freezer on the west wall (Act1Details.ColdRoom), swung into the room.
                if (leaf != null) leaf.SetPositionAndRotation(new Vector3(cs.X0 + DemoRoom.Wall * 0.5f + 0.84f + 0.65f, leaf.position.y, cs.Z1 - 4.6f + 0.45f), Quaternion.identity);
                // The south steel rack of v1 stood on the south wall under a camera of the south row: it goes to the east wall.
                Transform rackS = w16.Props.transform.Find("Rack_S");
                if (rackS != null)
                {
                    Vector3 ss = rackS.localScale;
                    rackS.localScale = new Vector3(ss.z, ss.y, ss.x);
                    rackS.position = new Vector3(cs.X1 - DemoRoom.Wall * 0.5f - ss.z * 0.5f, rackS.position.y, cs.Z0 + 3.6f);
                }
                // The west steel rack of v1 into the same band of the west wall (no camera has it just in front: Act1Details.ColdRoom).
                Transform rackW = w16.Props.transform.Find("Rack_W");
                if (rackW != null) rackW.position = new Vector3(rackW.position.x, rackW.position.y, cs.Z0 + 3.6f);
                // The east steel rack of v1 stood in the middle of the east wall and hid the floor behind it from the cameras: it goes
                // along the north wall, west of the door (its box turned by swapping its scale: a turned box takes no model).
                Transform rackE = w16.Props.transform.Find("Rack_E");
                if (rackE != null)
                {
                    Vector3 sc = rackE.localScale;
                    rackE.localScale = new Vector3(sc.z, sc.y, sc.x);
                    rackE.position = new Vector3((cs.X0 + cs.X1) * 0.5f - 2.2f, rackE.position.y, cs.Z1 - DemoRoom.Wall * 0.5f - sc.x * 0.5f);
                }
                Physics.SyncTransforms();
            }
            // The two shots from the hall (round 277) are gone (round 285: only greybox cameras, and the ones the coverage needs).

            GameObject director = MenuLoopSetup.EnsureChild(world, "[CameraDirector]");
            MenuLoopSetup.EnsureComponent<FixedCameraDirector>(director).SetDefaultCamera(rooms["H1"].Cameras[0]);
            Room h1 = world.transform.Find("[H1]").GetComponent<Room>();
            MenuLoopSetup.EnsureCamera(h1.Centre + new Vector3(0f, 3f, -4f), h1.Centre, 60f);
            RoomKit.BakeNavMesh(world, NavPath);
            if (art)
            {
                Act1Art.Dress(world, rooms, stretched);
                // Round 290 check 2: the art put the true-size model of each W16 side rack 2.5 m south of its box, in front of a camera
                // of the south row (Cam_W16_14, Cam_W16_20). The model goes back to z0 + 3.6, where no camera has it just in front.
                if (rooms.TryGetValue("W16", out DemoRoom w16r))
                    foreach (string rack in new[] { "Rack_S", "Rack_W" })
                    {
                        // The model is its own object (Rack_S_Model); the box keeps the collider fitted to the model: both move.
                        Transform box = w16r.Props.transform.Find(rack), model = w16r.Props.transform.Find(rack + "_Model");
                        if (box == null || model == null) continue;
                        float dz = stretched["W16"].Z0 + 3.6f - Act1Audit.Bounds(model.gameObject).center.z;
                        box.position += new Vector3(0f, 0f, dz);
                        model.position += new Vector3(0f, 0f, dz);
                    }
                // Round 286: the colliders took the true sizes of the props: the NavMesh again, on them.
                Physics.SyncTransforms();
                RoomKit.BakeNavMesh(world, NavPath);
            }
            // Round 290: a room that grew (Act1Layout.Grow) takes a grid of cameras that all look one way (the 180 rule), after the art, so
            // no grid camera hangs over a pod or a freezer.
            Act1Cameras.GridFacing.Clear();
            if (rooms.TryGetValue("H9", out DemoRoom h9)) Act1Cameras.Grid(h9, 5, 1);
            if (rooms.TryGetValue("W16", out DemoRoom w16g)) Act1Cameras.Grid(w16g, 7, 3, north: true); // north: as the W11 camera at the door looks; 7 columns: the door (x 5.25) in the middle of one
            Physics.SyncTransforms();
            AddedCameras = Act1Cameras.AddForCoverage(rooms); // after the art: the test's floor points include the art's floor faces
            MenuLoopSetup.EnsureGameplaySystems();
            MenuLoopSetup.EnsureRuntimeUi();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Resight();
            if (art) BakeProbes();
            MenuLoopSetup.CleanBuildSettings();
            ExportLayout(layout, stretched);
            AssetDatabase.SaveAssets();
            int cameras = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Debug.Log($"[Act1World] built {ScenePath}: {rooms.Count + 1} rooms, {cameras} cameras, art {(art ? "on" : "off")}");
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

        /// <summary>
        /// The reflection probes alone (round 286, Bruno: "Yes, start it"; round 280 still holds: no lightmap bake). The scene has no
        /// lighting data, so a Baked probe had no cubemap and every glossy or metal surface reflected black. Each room's probe is
        /// rendered once from the live light (Lightmapping.BakeReflectionProbe) to Scenes/Act1/Act1_Probes/RP_&lt;room&gt;.exr and set
        /// as the Custom cubemap of that probe. Lucy is hidden for it. Seconds, not the minutes of a bake.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BakeProbes
        /// </summary>
        [MenuItem("GlorifiedBody/Act 1/Bake the reflection probes", priority = 4)]
        public static void BakeProbes()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            Directory.CreateDirectory(ProbeFolder);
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
                string path = $"{ProbeFolder}/RP_{id}.exr";
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
                if (!Lightmapping.BakeReflectionProbe(probe, path)) { failed.Add(id); continue; }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(path) is TextureImporter imp && imp.textureShape != TextureImporterShape.TextureCube)
                {
                    imp.textureShape = TextureImporterShape.TextureCube;
                    imp.SaveAndReimport();
                }
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                if (probe.customBakedTexture == null) { failed.Add(id + " (no cubemap)"); continue; }
                EditorUtility.SetDirty(probe);
                baked++;
            }
            foreach (Renderer r in hidden) r.enabled = true;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Act1World] reflection probes: {baked} baked alone to {ProbeFolder}" + (failed.Count > 0 ? $"; failed: {string.Join(", ", failed)}" : ""));
            if (failed.Count > 0) Debug.LogError("[Act1World] reflection probes failed: " + string.Join(", ", failed));
        }

        /// <summary>The sight lists of the cameras, on the saved scene (as DemoWorld.Resight).</summary>
        public static void Resight()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            GameObject world = scene.GetRootGameObjects().First(g => g.GetComponentInChildren<Room>(true) != null);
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
            EditorSceneManager.SaveScene(scene);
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
        public static void ExportLayout(Act1Layout layout, Dictionary<string, RoomSpec> stretched)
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
                         $"\"greybox\": [{F(g.X0)}, {F(g.Z0)}, {F(g.X1)}, {F(g.Z1)}], \"doors\": [{doors}]}}");
            }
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
