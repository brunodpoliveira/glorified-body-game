#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The forecourt of the GALLOP service station (Bruno, 2026-12-07; RULINGS rounds 595 and 596 left it OPEN: it had no room). The look
    /// is the T30 take B concept, reference/act1_raven/gallop_logo_colours.png (DEMO_PLAN §5.3, rounds 209 to 213), at night with snow.
    /// R1b, THE FORECOURT, is a room of 8 x 9 m south of the shop R1, on the side of its exit to X1 (the car). She walks out of the shop
    /// through a doorway in its south wall, which is now a glass shop front.
    /// 1. The shop front: the old south wall of R1 hides (its colliders stay, cut round the doorway). A cream kerb, glass panes in green
    ///    frames, a cream header with the GALLOP stripe band and the lit shop sign over the doorway.
    /// 2. The forecourt: wet panel_concrete under a snow_frost layer at its edges, two pump islands, the canopy on four cream columns with
    ///    green bases, the white_panel soffit with three lamps, the GALLOP fascia and stripe band on its four sides. Two pumps P73a, one
    ///    on each island, both turned to the middle lane. The pump has no GALLOP decal: its paint carries the brand (CANON, round 269).
    /// 3. The ice freezer P67b against the shop front, west of the doorway (CANON, round 596).
    /// 4. Out there (no collider): the lit pole sign with the prices 2.49 and 1.79 at the road edge, the road along the open south side, the
    ///    drives on the west and the east (the cars come in from the road and leave in front of the shop), the snow ground, falling snow, the
    ///    night backdrop. No kerb and no rail: a collider 2 m tall with no look on each open side keeps her on the forecourt.
    /// 5. Four fixed cameras at the road edge toward the shop (round 625) and a fifth for the patch by the east column (round 627), zones
    /// point by point under the 180 rule. The R1 cameras see R1b through the glass.
    /// The places, the sizes and the third lamp are PROPOSED. The forecourt keeps the falling snow of R3 and its night.
    /// Batch on the saved scene: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Forecourt.Patch [-gbSave 1]. A dry run renders the
    /// cameras of R1, R1b and R2 to runs/stills/forecourt/. Then the sight bake: GB_SIGHT_ROOMS=R1,R1b,R2,R3 Act1CameraSight.Bake.
    /// The build: Act1World runs World after Act1TollYard.World.
    /// </summary>
    public static class Act1Forecourt
    {
        public const string Id = "R1b", Title = "THE FORECOURT";
        /// <summary>The plan of R1b (x0, z0, x1, z1) in the frame of the coda rooms (R1 is 60, 20, 68, 26 in the same frame).</summary>
        public static readonly Vector4 Rect = new Vector4(60f, 11f, 68f, 20f);
        public const float DoorX = 64.6f, DoorWidth = 1.5f, Height = 5f;
        public const float Soffit = 4.0f, FasciaHeight = 0.8f;
        public const string Front = "[ShopFront]", CutMark = "Cut_R1b_Door";
        private const float LaneWest = 62f, LaneEast = 66f, IslandZ0 = 12.6f, IslandZ1 = 17.0f, IslandH = 0.15f;
        private const float CanopyX0 = 60.3f, CanopyX1 = 67.7f, CanopyZ0 = 12.2f, CanopyZ1 = 17.4f;
        private const float PoleX = 73.8f, PoleZ = 11.6f; // at the road edge, east of the east drive

        private static readonly List<string> Log = new List<string>();

        // ── The batch entries ───────────────────────────────────────

        public static void Patch()
        {
            bool save = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbSave", "0") == "1";
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Log.Clear();
            Debug.Log("[Act1Forecourt] " + Apply());
            foreach (string line in Log) Debug.Log("[Act1Forecourt] " + line);
            foreach (string line in Cameras()) Debug.Log("[Act1Forecourt] camera " + line);
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
            if (navRoot != null)
            {
                Act1NavProps.OutOfTheBake(navRoot);
                Physics.SyncTransforms();
                RoomKit.BakeNavMesh(navRoot, Act1World.NavPath);
                Debug.Log("[Act1Forecourt] the NavMesh again");
            }
            foreach (string line in Walk()) Debug.Log("[Act1Forecourt] walk " + line);
            if (save)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Act1Forecourt] saved " + Act1World.ScenePath);
            }
            else
            {
                Debug.Log($"[Act1Forecourt] a dry run: not saved (-gbSave 1 saves); {Stills("runs/stills/forecourt")} stills");
            }
        }

        /// <summary>
        /// The stills of the saved scene for the sheet: each camera of R1, R1b and R2 with the cull of the game (only the rooms the camera
        /// sees), and three views from outside. Nothing is saved. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Forecourt.Shots
        /// </summary>
        public static void Shots()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Debug.Log($"[Act1Forecourt] {Stills("runs/stills/forecourt_saved")} stills");
        }

        /// <summary>
        /// A search for the fewest forecourt cameras that frame every floor point by the rule of the coverage pass (CameraCoverage.Sees:
        /// her head and hip in frame, a clear line to her head). Poses on a grid of the room, greedy, with the frame rule (Fill) on each
        /// pick. Three runs: any yaw, the cameras that look north (to the shop), the cameras that look south (to the road). It logs and
        /// changes nothing. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Forecourt.CamSearch
        /// </summary>
        public static void CamSearch()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room fc = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == Id);
            if (fc == null) { Debug.Log("[CamSearch] no R1b"); return; }
            int solid = 1 << LayerMask.NameToLayer("Default");
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            Physics.SyncTransforms();
            try
            {
                Vector3 o = fc.transform.position;
                BoxCollider floor = fc.transform.Find("[Room]/Floor").GetComponent<BoxCollider>();
                Bounds fb = floor.bounds;
                var pts = new List<Vector3>();
                for (float x = fb.min.x + 0.45f; x <= fb.max.x - 0.45f; x += 0.5f)
                    for (float z = fb.min.z + 0.45f; z <= fb.max.z - 0.45f; z += 0.5f)
                    {
                        var p = new Vector3(x, fb.max.y, z);
                        if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(GlorifiedBody.Automation.CameraCoverage.PlayerRadius, 0.8f, GlorifiedBody.Automation.CameraCoverage.PlayerRadius), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                        pts.Add(p);
                    }
                var cands = new List<(Vector3 p, Quaternion q, float fov, System.Collections.BitArray seen, int n)>();
                for (float x = Rect.x + 0.4f; x <= Rect.z - 0.39f; x += 0.6f)
                    for (float z = Rect.y + 0.4f; z <= Rect.w - 0.39f; z += 0.6f)
                    {
                        bool under = x > CanopyX0 - 0.2f && x < CanopyX1 + 0.2f && z > CanopyZ0 - 0.2f && z < CanopyZ1 + 0.2f;
                        foreach (float h in under ? new[] { 3.3f, 3.7f } : new[] { 3.3f, 3.9f })
                        {
                            Vector3 cp = o + new Vector3(x, h, z);
                            if (DemoRoom.OverATallThing(cp, solid)) continue;
                            for (float yaw = 0f; yaw < 360f; yaw += 15f)
                                foreach (float pitch in new[] { 15f, 20f, 25f, 30f, 40f, 50f })
                                    foreach (float fov in new[] { 62f, 72f, 84f })
                                    {
                                        Quaternion q = Quaternion.Euler(pitch, yaw, 0f);
                                        if (!DemoRoom.ClearLens(cp, q, fov)) continue;
                                        var bits = new System.Collections.BitArray(pts.Count);
                                        int n = 0;
                                        for (int i = 0; i < pts.Count; i++)
                                            if (GlorifiedBody.Automation.CameraCoverage.Sees(cp, q, fov, pts[i], GlorifiedBody.Automation.CameraCoverage.GameRoomNear, solid)) { bits[i] = true; n++; }
                                        if (n >= 8) cands.Add((cp, q, fov, bits, n));
                                    }
                        }
                    }
                Debug.Log($"[CamSearch] {pts.Count} floor points, {cands.Count} poses");
                float limit = DemoRoom.LimitOf(Id, $"Cam_{Id}_00") - Act1Cameras.FrameMargin;
                foreach ((string run, System.Func<float, bool> yawOk) in new (string, System.Func<float, bool>)[]
                {
                    ("any yaw", y => true),
                    ("north (to the shop)", y => Mathf.Abs(Mathf.DeltaAngle(y, 0f)) <= 70f),
                    ("south (to the road)", y => Mathf.Abs(Mathf.DeltaAngle(y, 180f)) <= 70f),
                })
                    Greedy(run, c => yawOk(c.q.eulerAngles.y));
                foreach ((string run, System.Func<float, bool> yawOk) in new (string, System.Func<float, bool>)[]
                {
                    ("framed (pitch 30 or less, fov 72 or less), any yaw", y => true),
                    ("framed, north (to the shop)", y => Mathf.Abs(Mathf.DeltaAngle(y, 0f)) <= 70f),
                    ("framed, south (to the road)", y => Mathf.Abs(Mathf.DeltaAngle(y, 180f)) <= 70f),
                })
                    Greedy(run, c => yawOk(c.q.eulerAngles.y) && Mathf.DeltaAngle(0f, c.q.eulerAngles.x) <= 30.5f && c.fov <= 72.5f);
                void Greedy(string run, System.Func<(Vector3 p, Quaternion q, float fov, System.Collections.BitArray seen, int n), bool> ok)
                {
                    var covered = new System.Collections.BitArray(pts.Count);
                    var lines = new List<string>();
                    for (int k = 0; k < 8; k++)
                    {
                        var order = cands.Where(ok).Select(c =>
                        {
                            int gain = 0;
                            for (int i = 0; i < pts.Count; i++) if (c.seen[i] && !covered[i]) gain++;
                            return (c, gain);
                        }).Where(t => t.gain > 0).OrderByDescending(t => t.gain).ThenByDescending(t => t.c.n).Take(400).ToList();
                        if (order.Count == 0) break;
                        bool picked = false;
                        foreach ((var c, int gain) in order)
                        {
                            float fill = DemoRoom.Fill(Id, c.p, c.q, c.fov, solid, limit + 0.01f);
                            if (fill >= limit) continue;
                            covered.Or(c.seen);
                            Vector3 lp = c.p - o;
                            lines.Add($"pick {k}: plan ({lp.x:0.0}, {lp.y:0.0}, {lp.z:0.0}) yaw {c.q.eulerAngles.y:0} pitch {c.q.eulerAngles.x:0} fov {c.fov:0}: +{gain} (sees {c.n}), fill {fill:P0}");
                            picked = true;
                            break;
                        }
                        if (!picked) { lines.Add($"pick {k}: no pose under the frame limit {limit:P0}"); break; }
                        int have = 0;
                        for (int i = 0; i < pts.Count; i++) if (covered[i]) have++;
                        if (have == pts.Count) break;
                    }
                    var miss = new List<string>();
                    for (int i = 0; i < pts.Count; i++) if (!covered[i]) { Vector3 lp = pts[i] - o; miss.Add($"({lp.x:0.0},{lp.z:0.0})"); }
                    Debug.Log($"[CamSearch] {run}: {lines.Count} cameras, {pts.Count - miss.Count}/{pts.Count} points\n  " + string.Join("\n  ", lines)
                        + (miss.Count > 0 ? "\n  missed: " + string.Join(" ", miss.Take(40)) : ""));
                }
            }
            finally { GlorifiedBody.Automation.CameraCoverage.DropSightProxies(); }
        }

        /// <summary>The build (Act1World, after Act1TollYard.World): the same patch on the built world.</summary>
        public static void World(GameObject world)
        {
            Log.Clear();
            Debug.Log("[Act1Forecourt] " + Apply());
            foreach (string l in Log) Debug.Log("[Act1Forecourt] " + l);
        }

        // ── The patch ───────────────────────────────────────────────

        /// <summary>The whole patch on the open scene. Again on a patched scene: R1b and the shop front are built again, the cut stays.</summary>
        public static string Apply()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room r1 = rooms.FirstOrDefault(r => r.id == "R1"), r2 = rooms.FirstOrDefault(r => r.id == "R2"), r3 = rooms.FirstOrDefault(r => r.id == "R3");
            if (r1 == null || r2 == null) return "no R1 or R2 in this scene";
            foreach (Room old in rooms.Where(r => r.id == Id).ToList()) Object.DestroyImmediate(old.gameObject);

            Room fc = NewRoom(r1);
            Log.Add(Ground(fc));
            Log.Add(ShopFront(r1, fc));
            Log.Add(Canopy(fc));
            Log.Add(Pumps(fc));
            Log.Add(Freezer(fc));
            Log.Add(PoleSign(fc));
            Log.Add(Exterior(fc));
            Log.Add(Cars(fc));
            Log.Add(GarageBack(fc));
            Log.Add(Snow(fc));
            Log.Add(Dusk(fc));
            Log.Add(ShopLight(r1));

            // The doorway in both rooms' exits, and the sight through the glass.
            Vector3 mouth = W(fc, DoorX, 0f, Rect.w);
            AddExit(fc, r1.id, mouth, Vector3.forward, DoorWidth);
            AddExit(r1, fc.id, mouth, Vector3.back, DoorWidth);
            int seen = 0;
            foreach (FixedCamera c in r1.GetComponentsInChildren<FixedCamera>(true))
            {
                if (c.sees == null || c.sees.Length == 0 || c.sees.Contains(Id)) continue;
                c.sees = c.sees.Concat(new[] { Id }).OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
                EditorUtility.SetDirty(c);
                seen++;
            }
            Log.Add($"{seen} R1 cameras see {Id} through the glass");
            Log.Add(TwoCameras(fc));

            // The toll yard keeps its night out of the forecourt (Act1TollYard reads the rooms that stand round it).
            if (r3 != null) Log.Add("R3 again: " + Act1TollYard.Apply(r3));
            return $"{Id} {fc.rect} at {fc.transform.position}";
        }

        // ── The room ────────────────────────────────────────────────

        private static Vector3 W(Room r, float x, float y, float z) => r.transform.position + new Vector3(x, y, z);
        private static Transform Group(Room r, string name) => r.transform.Find(name) ?? MenuLoopSetup.EnsureChild(r.gameObject, name).transform;

        private static Room NewRoom(Room r1)
        {
            var root = new GameObject("[" + Id + "]");
            root.transform.SetParent(r1.transform.parent, false);
            root.transform.position = r1.transform.position;
            Room room = root.AddComponent<Room>();
            room.id = Id;
            room.title = Title;
            room.floor = r1.floor;
            room.rect = Rect;
            room.height = Height;
            room.below = r1.below;
            room.open = true;
            room.neighbours = new string[0];
            room.exits = new Room.Exit[0];
            GameObject shell = MenuLoopSetup.EnsureChild(root, "[Room]");
            MenuLoopSetup.EnsureChild(shell, "[Surfaces]");
            foreach (string g in new[] { "[Props]", "[Figures]", "[Story]", "[Music]", "[Cameras]", "[Lights]" }) MenuLoopSetup.EnsureChild(root, g);
            Ceiling(room);
            // The music of the shop (the coda piece, round 309).
            GlorifiedBody.Audio.RoomMusic src = r1.GetComponentInChildren<GlorifiedBody.Audio.RoomMusic>(true);
            GlorifiedBody.Audio.RoomMusic key = MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.RoomMusic>(root.transform.Find("[Music]").gameObject);
            key.Key = src != null ? src.Key : DemoCoda.CodaMusic;
            EditorUtility.SetDirty(key);
            EditorUtility.SetDirty(room);
            return room;
        }

        /// <summary>
        /// The ceiling of the sight scan (T84, 2026-12-13: DemoTests.NoCamera_SeesAnotherRoom found "R1b: no ceiling"): a box over the
        /// room's plan at the room's height, its renderer off (the forecourt is open to the sky) and no collider, as Act1TollYard does for
        /// R3. RoomSight stops a ray at it. Again on a room that has one: the old box goes first.
        /// </summary>
        internal static GameObject Ceiling(Room room)
        {
            Transform shell = room.transform.Find("[Room]");
            if (shell == null) return null;
            for (Transform old = shell.Find("Ceiling"); old != null; old = shell.Find("Ceiling")) Object.DestroyImmediate(old.gameObject);
            Vector3 o = room.transform.position;
            Vector3 under = new Vector3(o.x + (room.rect.x + room.rect.z) * 0.5f, RoomSight.CeilingY(room), o.z + (room.rect.y + room.rect.w) * 0.5f);
            // DemoRoom.Ceiling (RoomKit.Box) takes a point in the frame of the shell.
            GameObject ceiling = DemoRoom.Ceiling(shell.gameObject, shell.InverseTransformPoint(under), new Vector2(room.rect.z - room.rect.x + DemoRoom.Wall, room.rect.w - room.rect.y + DemoRoom.Wall));
            ceiling.GetComponent<Renderer>().enabled = false;
            ceiling.isStatic = false;
            EditorUtility.SetDirty(ceiling);
            return ceiling;
        }

        private static void AddExit(Room room, string to, Vector3 mouthWorld, Vector3 outward, float width)
        {
            Vector3 mouth = room.transform.InverseTransformPoint(mouthWorld);
            mouth.y = 0f;
            room.exits = room.exits.Where(e => !(e.to == to && Vector3.Distance(e.mouth, mouth) < 0.5f)).Concat(new[] { new Room.Exit { mouth = mouth, outward = outward, width = width, to = to } }).ToArray();
            if (!room.neighbours.Contains(to)) room.neighbours = room.neighbours.Concat(new[] { to }).ToArray();
            EditorUtility.SetDirty(room);
        }

        // ── The materials ───────────────────────────────────────────

        private static readonly Color Cream = new Color(0.93f, 0.9f, 0.8f), Green = new Color(0.11f, 0.31f, 0.2f);
        private static Material Wet => Act1Art.Surface("panel_concrete", Id, new Color(0.82f, 0.82f, 0.83f), 0.62f, "wet");
        private static Material IslandTop => Act1Art.Surface("panel_concrete", Id, new Color(0.95f, 0.94f, 0.9f), 0.3f, "island");
        private static Material CreamPlaster => Act1Art.Surface("painted_plaster", Id, Cream, null, "cream");
        private static Material CreamSteel => Act1Art.Surface("painted_steel", Id, Cream, null, "cream");
        private static Material GreenSteel => Act1Art.Surface("painted_steel", Id, Green, null, "green");
        private static Material SoffitMat => Act1Art.Surface("white_panel", Id);
        private static readonly Color CanopyGreen = new Color(0.62f, 1f, 0.76f);

        private static Material GreenTube(Material src)
        {
            if (src.name.StartsWith("M_R1b_tube")) return src;
            string path = $"Assets/_Game/Art/Rooms/R1b/M_R1b_tube_{src.name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(src);
            Color e = src.GetColor("_EmissionColor");
            float k = Mathf.Max(e.r, e.g, e.b);
            m.SetColor("_EmissionColor", CanopyGreen * k);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Asphalt => Act1Art.Surface("asphalt", Id, new Color(0.55f, 0.55f, 0.57f), 0.45f, "wet");
        private static Material Frost => Act1Art.Surface("snow_frost");
        /// <summary>The frost on the asphalt and the concrete of R1b: the shared frost at 60 %, in 4.5 m repeats, so its pattern does not repeat in the frame.</summary>
        private static Material SoftFrost => Act1Art.Surface("snow_frost", Id, new Color(1f, 1f, 1f, 0.6f), null, "soft");
        private const float FrostTile = 4.5f;
        private static Material NightMat => ItemAssets.UnlitMaterial("yard_night", new Color(0.012f, 0.016f, 0.028f));
        private static Material Shared(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{SharedSurfaces.Folder}/M_Shared_{name}.mat");

        /// <summary>
        /// The fascia of the canopy: its own picture lit a little from inside (a backlit panel, as on the concept; the soffit lamps point
        /// down and leave it black). Not a glow: about a fifth of the shop sign. PROPOSED.
        /// </summary>
        private static Material Fascia(string name)
        {
            Material shared = Shared(name);
            if (shared == null) { Log.Add("NO M_Shared_" + name); return CreamSteel; }
            string folder = $"{Act1Art.ArtFolder}/{Id}";
            Directory.CreateDirectory(folder);
            string path = $"{folder}/M_{Id}_{name}_backlit.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shared); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(shared);
            Texture tex = shared.GetTexture("_BaseMap");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * 0.28f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── The shapes ──────────────────────────────────────────────

        /// <summary>A box, its world centre and size; a collider only when asked. Not static: the lamps and the probes light it (as R3).</summary>
        private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material m, bool collider = false, bool shadows = true)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            if (!collider) Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.SetPositionAndRotation(centre, Quaternion.identity);
            Vector3 ps = parent.lossyScale;
            b.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            Renderer r = b.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            b.isStatic = false;
            return b;
        }

        /// <summary>A collider with no look.</summary>
        private static GameObject Solid(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, Quaternion.identity);
            BoxCollider c = go.AddComponent<BoxCollider>();
            Vector3 ls = go.transform.lossyScale;
            c.size = new Vector3(size.x / ls.x, size.y / ls.y, size.z / ls.z);
            go.isStatic = true;
            return go;
        }

        /// <summary>A flat picture (the built-in quad, UV 0 to 1): it shows to facing. No collider, no shadow.</summary>
        private static GameObject Quad(Transform parent, string name, Vector3 centre, Vector3 facing, float w, float h, Material m)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            Quaternion rot = facing == Vector3.down ? Quaternion.LookRotation(Vector3.up, Vector3.forward)
                : facing == Vector3.up ? Quaternion.LookRotation(Vector3.down, Vector3.forward) : Quaternion.LookRotation(-facing, Vector3.up);
            q.transform.SetPositionAndRotation(centre, rot);
            Vector3 ps = parent.lossyScale;
            q.transform.localScale = new Vector3(w / ps.x, h / ps.y, 1f / ps.z);
            Renderer r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.isStatic = false;
            return q;
        }

        /// <summary>A stock model at its true size, its foot at the point, turned by yaw; a box collider and a NavMesh carve (out of the bake).</summary>
        private static GameObject Stock(Transform parent, string thing, string name, Vector3 foot, float yaw, bool solid = true)
        {
            GameObject m = Act1Details.Stock(parent.gameObject, thing, name, foot, Quaternion.Euler(0f, yaw, 0f), 0f);
            if (m == null) { Log.Add("NO STOCK " + thing); return null; }
            foreach (Transform t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            if (!solid) return m;
            Bounds b = Act1Audit.Bounds(m);
            Vector3 local = Quaternion.Inverse(m.transform.rotation) * b.size;
            Vector3 ls = m.transform.lossyScale;
            Vector3 size = new Vector3(Mathf.Abs(local.x) / ls.x, Mathf.Abs(local.y) / ls.y, Mathf.Abs(local.z) / ls.z);
            Vector3 centre = m.transform.InverseTransformPoint(b.center);
            BoxCollider box = m.GetComponent<BoxCollider>() ?? m.AddComponent<BoxCollider>();
            box.enabled = true;
            box.center = centre;
            box.size = size;
            PropAssets.OutOfTheBake(m, centre, size);
            return m;
        }

        private static string Size(GameObject m)
        {
            if (m == null) return "NOT MADE";
            Vector3 s = Act1Audit.Bounds(m).size;
            return $"{s.x:0.00} x {s.y:0.00} x {s.z:0.00} m";
        }

        // ── 1. The ground ───────────────────────────────────────────

        private static string Ground(Room fc)
        {
            Transform shell = fc.transform.Find("[Room]"), surf = shell.Find("[Surfaces]");
            float y = fc.transform.position.y;
            Vector3 P(float x, float h, float z) => W(fc, x, h, z);
            float cx = (Rect.x + Rect.z) * 0.5f, cz = (Rect.y + Rect.w) * 0.5f, w = Rect.z - Rect.x, d = Rect.w - Rect.y;
            // The floor: a box with its collider (she and the figures stand on it), its top at the floor line.
            GameObject floor = Box(shell, "Floor", P(cx, -0.05f, cz), new Vector3(w, 0.1f, d), Wet, collider: true, shadows: false);
            floor.isStatic = true; // the NavMesh reads colliders; static for the batching only
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);
            // The look of the floor is a face with its texture in world metres (Bruno, 2026-12-07: "the transition between one texture and the
            // next ... too jarring"): a box maps its texture once over each side, so its slabs had another size than the drives and the road.
            floor.GetComponent<Renderer>().enabled = false;
            GroundFace(fc, surf, "Floor_Face", Rect.x, Rect.y, Rect.z, Rect.w, 0f, Wet, Act1Art.Tiles["panel_concrete"]);
            // The snow ground and the road: Exterior. The forecourt is open to
            // the road for its full width (Bruno, 2026-12-07: "how will the cars get in there?"): no kerb, no rail. The cars come in from the
            // road, pass the pumps and leave by the drives on the west and the east, in front of the shop.
            // The drives and the road share one asphalt and one frost, both in world metres: the drive runs into the road with no line.
            float ta = Act1Art.Tiles["asphalt"], tf = FrostTile;
            GroundFace(fc, surf, "Drive_W", DriveW.x, DriveW.y, DriveW.z, DriveW.w, -0.012f, Asphalt, ta);
            GroundFace(fc, surf, "Drive_E", DriveE.x, DriveE.y, DriveE.z, DriveE.w, -0.012f, Asphalt, ta);
            GroundFace(fc, surf, "Frost_Drive_W", DriveW.x, DriveW.y, DriveW.z, DriveW.w, -0.0095f, SoftFrost, tf);
            GroundFace(fc, surf, "Frost_Drive_E", DriveE.x, DriveE.y, DriveE.z, DriveE.w, -0.0095f, SoftFrost, tf);
            // The snow layer on the forecourt itself: the strips the canopy does not cover (round 213: a layer with alpha).
            GroundFace(fc, surf, "Frost_S", Rect.x, Rect.y, Rect.z, CanopyZ0, 0.004f, SoftFrost, tf);
            GroundFace(fc, surf, "Frost_N", Rect.x, CanopyZ1, Rect.z, Rect.w, 0.004f, SoftFrost, tf);
            // Slush over the joints of the concrete and the asphalt (the drives on the west and the east, the road on the south).
            Material slush = EdgeMat("edge_slush", "T_R1b_edge_slush");
            EdgeStrip(fc, surf, "Slush_W", Rect.x, (DriveW.y + DriveW.w) * 0.5f, DriveW.w - DriveW.y, 0.9f, 90f, 0.006f, slush);
            EdgeStrip(fc, surf, "Slush_E", Rect.z, (DriveE.y + DriveE.w) * 0.5f, DriveE.w - DriveE.y, 0.9f, 90f, 0.006f, slush);
            EdgeStrip(fc, surf, "Slush_S", cx, Rect.y, Rect.z - Rect.x, 0.9f, 0f, 0.006f, slush);
            // The edge of the play: a collider 2 m tall with no look on each open side keeps her on the forecourt (as the other rooms
            // under the open sky). Nothing stands there that a car must go round.
            var sides = new (string n, Vector3 c, Vector3 s)[]
            {
                ("S", P(cx, 0f, Rect.y), new Vector3(w, 0f, 0.25f)),
                ("W", P(Rect.x, 0f, cz), new Vector3(0.25f, 0f, d)),
                ("E", P(Rect.z, 0f, cz), new Vector3(0.25f, 0f, d)),
            };
            foreach ((string n, Vector3 c, Vector3 s) in sides)
                Solid(shell, "Bound_" + n, new Vector3(c.x, y + 1f, c.z), new Vector3(Mathf.Max(s.x, 0.25f) + 0.25f, 2f, Mathf.Max(s.z, 0.25f)));
            return $"the ground: the floor {w:0} x {d:0} m (wet panel_concrete), snow_frost at its edges, open to the road on S, drives on W and E (no kerb, no rail); all in world metres, slush over the joints";
        }

        // ── 2. The shop front ───────────────────────────────────────

        /// <summary>
        /// The south wall of R1 becomes the glass shop front of the concept. Its renderers hide (both faces), its colliders stay and are cut
        /// round the doorway (once: CutMark). The new front is in R1 ([ShopFront]), so the R1 cameras draw it with the shop.
        /// </summary>
        private static string ShopFront(Room r1, Room fc)
        {
            Transform shell = r1.transform.Find("[Room]");
            Vector3 o = r1.transform.position;
            float line = o.z + r1.rect.y, y = o.y, h = r1.height, wl = DemoRoom.Wall;
            float x0 = o.x + r1.rect.x, x1 = o.x + r1.rect.z, d0 = o.x + DoorX - DoorWidth * 0.5f, d1 = o.x + DoorX + DoorWidth * 0.5f, head = DemoRoom.DoorHeight;
            var lines = new List<string>();
            Material inside = null;
            Transform old = shell.Find(Front);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            // The old wall: every renderer on the line of the south wall, between the side walls.
            int hidden = 0;
            foreach (Renderer x in shell.GetComponentsInChildren<Renderer>(true))
            {
                string n = x.name;
                if (n == "Floor" || n == "Ceiling" || n.StartsWith("Face_Floor") || n.StartsWith("Face_Ceiling")) continue;
                Bounds b = x.bounds;
                if (b.size.z > 0.5f || Mathf.Abs(b.center.z - line) > 0.32f || b.max.x < x0 + 0.2f || b.min.x > x1 - 0.2f || b.max.y < y + 0.05f) continue;
                if (n.StartsWith("Face_Wall") && inside == null && b.center.z > line) inside = x.sharedMaterial;
                if (x.enabled) { x.enabled = false; hidden++; }
            }
            lines.Add($"{hidden} renderers of the south wall hidden");
            // The colliders in the doorway: each cut in three (west, east, over the head), once.
            if (shell.Find(CutMark) == null)
            {
                var vol = new Bounds();
                vol.SetMinMax(new Vector3(d0, y + 0.05f, line - 0.45f), new Vector3(d1, y + head, line + 0.45f));
                int cut = 0;
                foreach (Collider c in shell.GetComponentsInChildren<Collider>(false).ToList())
                {
                    if (!c.enabled || c.isTrigger || !c.bounds.Intersects(vol)) continue;
                    Bounds b = c.bounds;
                    if (b.size.z > 0.6f) continue; // the side walls and the floor
                    c.enabled = false;
                    var parts = new GameObject($"{c.name}__R1b");
                    parts.transform.SetParent(c.transform.parent, false);
                    foreach ((string s, float a0, float a1, float v0, float v1) in new[] { ("a", b.min.x, d0, b.min.y, b.max.y), ("b", d1, b.max.x, b.min.y, b.max.y), ("h", Mathf.Max(b.min.x, d0), Mathf.Min(b.max.x, d1), y + head, b.max.y) })
                    {
                        if (a1 - a0 < 0.01f || v1 - v0 < 0.01f) continue;
                        Solid(parts.transform, "Part_" + s, new Vector3((a0 + a1) * 0.5f, (v0 + v1) * 0.5f, b.center.z), new Vector3(a1 - a0, v1 - v0, b.size.z));
                    }
                    cut++;
                }
                var mark = new GameObject(CutMark);
                mark.transform.SetParent(shell, false);
                mark.transform.position = new Vector3(o.x + DoorX, y, line);
                lines.Add($"{cut} colliders cut round the doorway, x {DoorX - DoorWidth * 0.5f:0.00} to {DoorX + DoorWidth * 0.5f:0.00}");
            }
            else lines.Add("the doorway: cut before");

            // The new front.
            Transform front = MenuLoopSetup.EnsureChild(shell.gameObject, Front).transform;
            Material plaster = inside ?? CreamPlaster;
            const float kerb = 0.35f, top = 3.4f, mull = 0.09f;
            float xa = x0 + wl * 0.5f, xb = x1 - wl * 0.5f, oz = line - wl * 0.5f; // the inner faces of the side walls; the outer face
            Box(front, "Front_Kerb_W", new Vector3((xa + d0) * 0.5f, y + kerb * 0.5f, line), new Vector3(d0 - xa, kerb, wl), plaster);
            Box(front, "Front_Kerb_E", new Vector3((d1 + xb) * 0.5f, y + kerb * 0.5f, line), new Vector3(xb - d1, kerb, wl), plaster);
            Box(front, "Front_Header", new Vector3((x0 + x1) * 0.5f, y + (head + top) * 0.5f, line), new Vector3(x1 - x0 + wl, top - head, wl), plaster);
            // The frames: green steel, one at each edge of the doorway, the rest even across each side.
            var xs = new List<float> { xa + mull * 0.5f, d0 - mull * 0.5f, d1 + mull * 0.5f, xb - mull * 0.5f };
            foreach ((float a, float b) in new[] { (xa, d0), (d1, xb) })
            {
                int bays = Mathf.Max(1, Mathf.RoundToInt((b - a) / 1.4f));
                for (int i = 1; i < bays; i++) xs.Add(a + (b - a) * i / bays);
            }
            xs.Sort();
            for (int i = 0; i < xs.Count; i++)
                Box(front, $"Front_Frame_{i}", new Vector3(xs[i], y + (kerb + head) * 0.5f, line), new Vector3(mull, head - kerb, wl * 0.6f), GreenSteel);
            Box(front, "Front_Frame_Sill_W", new Vector3((xa + d0) * 0.5f, y + kerb + 0.03f, line), new Vector3(d0 - xa, 0.06f, wl * 0.6f), GreenSteel);
            Box(front, "Front_Frame_Sill_E", new Vector3((d1 + xb) * 0.5f, y + kerb + 0.03f, line), new Vector3(xb - d1, 0.06f, wl * 0.6f), GreenSteel);
            Box(front, "Front_Frame_Head", new Vector3((xa + xb) * 0.5f, y + head - 0.04f, line), new Vector3(xb - xa, 0.08f, wl * 0.6f), GreenSteel);
            // The glass: one pane for each bay, a destructible pane of round 500 (round 729, Bruno: "destructible"; GlassPanes.Make): its
            // thin box takes the hits, and the old wall colliders still keep her in when it breaks.
            Material glass = Act1Art.GlassMaterial();
            int panes = 0;
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i] + mull * 0.5f, b = xs[i + 1] - mull * 0.5f, mid = (a + b) * 0.5f;
                if (b - a < 0.1f || (mid > d0 && mid < d1)) continue;
                GameObject pane = GlorifiedBody.Editor.Destruction.GlassPanes.Make(front.gameObject, $"Front_Glass_{panes++}", new Vector3(mid, y + (kerb + head) * 0.5f, line),
                    Quaternion.identity, new Vector3(b - a, head - kerb - 0.06f, 0.02f), GlorifiedBody.Destruction.GlassPane.Kind.Destructible, look: glass).gameObject;
                pane.GetComponent<Renderer>().receiveShadows = false;
            }
            // The stripe band and the lit shop sign on the outer face of the header (round 212), over the doorway.
            float bandH = top - head - 0.1f;
            Quad(front, "Gallop_Stripe_Band", new Vector3((x0 + x1) * 0.5f, y + head + 0.05f + bandH * 0.5f, oz - 0.005f), Vector3.back, x1 - x0 + wl, bandH, Fascia("gallop_stripe"));
            float signW = 3.2f, signH = 0.8f;
            float sx = Mathf.Clamp(o.x + DoorX, x0 + signW * 0.5f + 0.2f, x1 - signW * 0.5f - 0.2f);
            Box(front, "Gallop_Shop_Sign_Box", new Vector3(sx, y + head + 0.05f + bandH * 0.5f, oz - 0.06f), new Vector3(signW + 0.08f, signH + 0.08f, 0.1f), GreenSteel);
            Quad(front, "Gallop_Shop_Sign", new Vector3(sx, y + head + 0.05f + bandH * 0.5f, oz - 0.115f), Vector3.back, signW, signH, Shared("gallop_shop_sign"));
            lines.Add($"the glass front: {panes} panes, {xs.Count} frames, the stripe band, the lit shop sign {signW} x {signH} m");
            return "the shop front: " + string.Join("; ", lines);
        }

        // ── 3. The canopy ───────────────────────────────────────────

        private static string Canopy(Room fc)
        {
            Transform props = fc.transform.Find("[Props]"), lights = fc.transform.Find("[Lights]");
            Vector3 P(float x, float h, float z) => W(fc, x, h, z);
            float y = fc.transform.position.y;
            Transform canopy = MenuLoopSetup.EnsureChild(props.gameObject, "Canopy").transform;
            float cx = (CanopyX0 + CanopyX1) * 0.5f, cz = (CanopyZ0 + CanopyZ1) * 0.5f, w = CanopyX1 - CanopyX0, d = CanopyZ1 - CanopyZ0;
            // The deck (cream), the soffit under it (white steel panels), the fascia on its four sides.
            Box(canopy, "Canopy_Deck", P(cx, Soffit + FasciaHeight * 0.5f, cz), new Vector3(w, FasciaHeight, d), CreamSteel);
            Quad(canopy, "Canopy_Soffit", P(cx, Soffit - 0.004f, cz), Vector3.down, w - 0.02f, d - 0.02f, SoffitMat);
            Material fascia = Fascia("gallop_fascia"), stripe = Fascia("gallop_stripe");
            float fy = Soffit + FasciaHeight * 0.5f, logoW = FasciaHeight * 4f; // the fascia picture is 4:1
            int faces = 0;
            foreach ((string n, Vector3 facing, float len, Vector3 mid, Vector3 along) in new[]
            {
                ("S", Vector3.back, w, P(cx, fy, CanopyZ0 - 0.006f), Vector3.right),
                ("N", Vector3.forward, w, P(cx, fy, CanopyZ1 + 0.006f), Vector3.left),
                ("W", Vector3.left, d, P(CanopyX0 - 0.006f, fy, cz), Vector3.back),
                ("E", Vector3.right, d, P(CanopyX1 + 0.006f, fy, cz), Vector3.forward),
            })
            {
                Quad(canopy, $"Fascia_{n}_Logo", mid, facing, logoW, FasciaHeight, fascia);
                float rest = (len - logoW) * 0.5f;
                if (rest > 0.02f)
                {
                    Quad(canopy, $"Fascia_{n}_Stripe_A", mid - along * (logoW + rest) * 0.5f, facing, rest, FasciaHeight, stripe);
                    Quad(canopy, $"Fascia_{n}_Stripe_B", mid + along * (logoW + rest) * 0.5f, facing, rest, FasciaHeight, stripe);
                }
                faces++;
            }
            // The islands, the columns on their ends (a green base, then cream).
            int cols = 0;
            foreach (float lx in new[] { LaneWest, LaneEast })
            {
                Box(canopy, $"Island_{lx:0}", P(lx, IslandH * 0.5f, (IslandZ0 + IslandZ1) * 0.5f), new Vector3(1.2f, IslandH, IslandZ1 - IslandZ0), IslandTop, collider: true);
                foreach (float z in new[] { IslandZ0 + 0.4f, IslandZ1 - 0.4f })
                {
                    Box(canopy, $"Column_{lx:0}_{z:0.0}_Base", P(lx, IslandH + 0.3f, z), new Vector3(0.42f, 0.6f, 0.42f), GreenSteel);
                    Box(canopy, $"Column_{lx:0}_{z:0.0}", P(lx, (IslandH + 0.6f + Soffit) * 0.5f, z), new Vector3(0.36f, Soffit - IslandH - 0.6f, 0.36f), CreamPlaster);
                    Solid(canopy, $"Column_{lx:0}_{z:0.0}_Solid", P(lx, Soffit * 0.5f, z), new Vector3(0.42f, Soffit, 0.42f));
                    cols++;
                }
            }
            // The lamps in the soffit: copies of a lamp of the build (a BreakableLight: the short breaks them too). Their light is the green of
            // the fluorescent tubes at the station of Paris, Texas (Bruno, 2026-12-07: "lighting need to be redone to better homage paris texas").
            Transform src = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Lamp_G13_0_0");
            int lamps = 0;
            foreach (float lx in new[] { 61.4f, 64f, 66.6f })
            {
                Vector3 at = P(lx, Soffit, cz);
                string name = $"Lamp_{Id}_{lamps}";
                if (src == null)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(lights, false);
                    go.transform.position = at + Vector3.down * 0.15f;
                    Light l = go.AddComponent<Light>();
                    l.type = LightType.Point; l.color = CanopyGreen; l.intensity = 8f; l.range = 9f;
                    l.lightmapBakeType = LightmapBakeType.Realtime;
                    l.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
                }
                else
                {
                    GameObject c = Object.Instantiate(src.gameObject, lights);
                    c.name = name;
                    c.transform.position = at;
                    // Its own id in the damage ledger (a copy keeps the id of its source).
                    foreach (GlorifiedBody.Destruction.Breakable br in c.GetComponentsInChildren<GlorifiedBody.Destruction.Breakable>(true))
                    {
                        var so = new SerializedObject(br);
                        SerializedProperty idp = so.FindProperty("id");
                        if (idp != null) { idp.stringValue = br.gameObject == c ? name : name + "_" + br.name; so.ApplyModifiedPropertiesWithoutUndo(); }
                    }
                    foreach (Light li in c.GetComponentsInChildren<Light>(true))
                    {
                        li.lightmapBakeType = LightmapBakeType.Realtime;
                        li.color = CanopyGreen;
                        li.intensity *= 1.4f;
                        li.range = Mathf.Max(li.range, 8f);
                    }
                    // The tubes glow green too: an R1b copy of each glowing material of the lamp (the G13 lamp keeps its own).
                    foreach (Renderer rr in c.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] ms = rr.sharedMaterials;
                        for (int i = 0; i < ms.Length; i++)
                            if (ms[i] != null && ms[i].IsKeywordEnabled("_EMISSION")) ms[i] = GreenTube(ms[i]);
                        rr.sharedMaterials = ms;
                    }
                }
                lamps++;
            }
            return $"the canopy {w:0.0} x {d:0.0} m, soffit {Soffit} m: {faces} fascia sides, 2 islands, {cols} columns, {lamps} lamps" + (src == null ? " (no Lamp_G13_0_0: plain lights)" : "");
        }

        // ── 4. The pumps, the freezer, the pole sign ────────────────

        private static string Pumps(Room fc)
        {
            Transform props = fc.transform.Find("[Props]");
            var said = new List<string>();
            // Each pump on its island, its long side along the island, its front to the middle lane (P73a: its front is its +z).
            foreach ((float lx, float yaw) in new[] { (LaneWest, 90f), (LaneEast, -90f) })
            {
                GameObject m = Stock(props, "fuel_pump", $"Fuel_Pump_{lx:0}", W(fc, lx, IslandH, (IslandZ0 + IslandZ1) * 0.5f), yaw);
                if (m != null)
                {
                    Bounds b = Act1Audit.Bounds(m);
                    if (b.size.x > b.size.z) // the long side across the island: turn it a quarter more
                    {
                        Object.DestroyImmediate(m);
                        m = Stock(props, "fuel_pump", $"Fuel_Pump_{lx:0}", W(fc, lx, IslandH, (IslandZ0 + IslandZ1) * 0.5f), yaw + 90f);
                    }
                }
                said.Add($"pump at x {lx:0}: {Size(m)}");
            }
            return "the pumps P73a (no decal, round 269): " + string.Join(", ", said);
        }

        private static string Freezer(Room fc)
        {
            Transform props = fc.transform.Find("[Props]");
            float face = Rect.w - DemoRoom.Wall * 0.5f;
            GameObject m = Stock(props, "ice_freezer", "Ice_Freezer", W(fc, 61.4f, 0f, face), 180f);
            if (m == null) return "NO ice freezer";
            Bounds b = Act1Audit.Bounds(m);
            float want = fc.transform.position.z + face - 0.04f;
            m.transform.position += new Vector3(0f, 0f, want - b.max.z);
            return $"the ice freezer P67b against the shop front, west of the doorway, its front to the forecourt: {Size(m)}";
        }

        private static string PoleSign(Room fc)
        {
            Transform props = fc.transform.Find("[Props]");
            Transform pole = MenuLoopSetup.EnsureChild(props.gameObject, "Pole_Sign").transform;
            Vector3 P(float x, float h, float z) => W(fc, x, h, z);
            const float signW = 1.6f, signH = 3.2f, bottom = 3.4f, deep = 0.34f; // the picture is 1:2
            float top = bottom + signH;
            Box(pole, "Pole_Plinth", P(PoleX, 0.2f, PoleZ), new Vector3(0.9f, 0.4f, signW + 0.6f), IslandTop);
            foreach (float s in new[] { -1f, 1f })
                Box(pole, $"Pole_Leg_{(s < 0 ? "S" : "N")}", P(PoleX, top * 0.5f + 0.1f, PoleZ + s * (signW * 0.5f + 0.12f)), new Vector3(0.22f, top + 0.2f, 0.22f), GreenSteel);
            Box(pole, "Pole_Box", P(PoleX, bottom + signH * 0.5f, PoleZ), new Vector3(deep, signH + 0.1f, signW + 0.1f), GreenSteel);
            Material lit = Shared("gallop_pole_sign");
            Quad(pole, "Pole_Sign_W", P(PoleX - deep * 0.5f - 0.004f, bottom + signH * 0.5f, PoleZ), Vector3.left, signW, signH, lit);
            Quad(pole, "Pole_Sign_E", P(PoleX + deep * 0.5f + 0.004f, bottom + signH * 0.5f, PoleZ), Vector3.right, signW, signH, lit);
            return $"the pole sign {signW} x {signH} m (lit, prices 2.49 and 1.79) at x {PoleX}, z {PoleZ}, {top + 0.2f:0.0} m tall";
        }

        // ── 5. The night and the snow ───────────────────────────────

        // The land round the station (Bruno, 2026-12-07: "it cuts out too early so the edges of the space are too clearly visible"). The
        // forecourt cameras look north to the shop, and past the drives they see far: the snow ground goes on to the trees, the road
        // goes on both ways under its street lamps, and the night stands behind the trees. All of it is on the R1b root with no collider,
        // so the room cull shows it only with the forecourt (the car park X1 and the loading dock G21 share this ground in plan).
        private const float LandX0 = 14f, LandX1 = 126f, LandZ0 = -20f, LandZ1 = 34f, RoadZ0 = 6.6f, RoadZ1 = 11f;
        private static readonly Vector4 DriveW = new Vector4(55.5f, 11f, 60f, 19.6f), DriveE = new Vector4(68f, 11f, 72.5f, 17.9f); // x0, z0, x1, z1

        private static string Exterior(Room fc)
        {
            Transform surf = fc.transform.Find("[Room]/[Surfaces]");
            Transform land = MenuLoopSetup.EnsureChild(fc.transform.Find("[Props]").gameObject, "Exterior").transform;
            foreach (Transform old in land.Cast<Transform>().ToList()) Object.DestroyImmediate(old.gameObject);
            foreach (string n in new[] { "Night_S", "Night_W", "Snow_Ground", "Road", "Frost_Ground_S" })
            {
                Transform was = surf.Find(n);
                if (was != null) Object.DestroyImmediate(was.gameObject);
            }
            Vector3 P(float x, float h, float z) => W(fc, x, h, z);
            var rnd = new System.Random(627);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var notes = new List<string>();

            // The ground and the road.
            float lx = (LandX0 + LandX1) * 0.5f, lz = (LandZ0 + LandZ1) * 0.5f;
            Box(land, "Snow_Ground", P(lx, -0.04f, lz), new Vector3(LandX1 - LandX0, 0.02f, LandZ1 - LandZ0), SnowMat("snow_ground", (LandX1 - LandX0) / 6f, (LandZ1 - LandZ0) / 6f), shadows: false);
            float rz = (RoadZ0 + RoadZ1) * 0.5f;
            GroundFace(fc, land, "Road", LandX0, RoadZ0, LandX1, RoadZ1, -0.016f, Asphalt, Act1Art.Tiles["asphalt"]);
            GroundFace(fc, land, "Frost_Road", LandX0, RoadZ0, LandX1, RoadZ1, -0.0135f, SoftFrost, FrostTile);
            Material paint = Act1Art.LitColour("r1b_road_paint", new Color(0.82f, 0.82f, 0.78f), 0.35f);
            int dashes = 0;
            for (float x = LandX0 + 1f; x < LandX1 - 2f; x += 6f, dashes++)
                Box(land, $"Road_Dash_{dashes:00}", P(x + 1.5f, -0.013f, rz), new Vector3(3f, 0.004f, 0.14f), paint, shadows: false);
            Box(land, "Road_Edge_S", P(lx, -0.013f, RoadZ0 + 0.25f), new Vector3(LandX1 - LandX0, 0.004f, 0.12f), paint, shadows: false);
            // The north edge line stops at the mouth of the station (the drives and the forecourt, x 55.5 to 72.5).
            Box(land, "Road_Edge_NW", P((LandX0 + 55.5f) * 0.5f, -0.013f, RoadZ1 - 0.25f), new Vector3(55.5f - LandX0, 0.004f, 0.12f), paint, shadows: false);
            Box(land, "Road_Edge_NE", P((72.5f + LandX1) * 0.5f, -0.013f, RoadZ1 - 0.25f), new Vector3(LandX1 - 72.5f, 0.004f, 0.12f), paint, shadows: false);
            // The ploughed snow on the verges, and the snow trodden flat by the road.
            GroundFace(fc, land, "Frost_Verge_S", LandX0, RoadZ0 - 4.8f, LandX1, RoadZ0, -0.026f, SoftFrost, FrostTile);
            // The snow runs out onto the asphalt in a ragged edge (Bruno, 2026-12-07: "the transition between one texture and the next ... too
            // jarring"): strips of snow that fade into the road and into the drives where the snow ground meets them.
            Material edge = EdgeMat("edge_snow", "T_R1b_edge_snow", 0.25f, "T_R1b_edge_snow_Normal");
            const float ew = 1.5f;
            int edges = 0;
            void Edge(string n, float x, float z, float len, float yaw) { EdgeStrip(fc, land, "Snow_Edge_" + n, x, z, len, ew, yaw, -0.009f, edge); edges++; }
            Edge("Road_S", lx, RoadZ0 + ew * 0.5f, LandX1 - LandX0, 0f);
            Edge("Road_NW", (LandX0 + DriveW.x) * 0.5f, RoadZ1 - ew * 0.5f, DriveW.x - LandX0, 180f);
            Edge("Road_NE", (DriveE.z + LandX1) * 0.5f, RoadZ1 - ew * 0.5f, LandX1 - DriveE.z, 180f);
            Edge("Drive_W", DriveW.x + ew * 0.5f, (DriveW.y + DriveW.w) * 0.5f + 0.4f, DriveW.w - DriveW.y + 0.8f, 90f);
            Edge("Drive_W_N", (DriveW.x + DriveW.z) * 0.5f, DriveW.w - ew * 0.5f, DriveW.z - DriveW.x, 180f);
            Edge("Drive_E", DriveE.z - ew * 0.5f, (DriveE.y + DriveE.w) * 0.5f, DriveE.w - DriveE.y, 270f);
            // A drift of snow over each corner where two strips end, so no straight end shows.
            Material blob = EdgeMat("edge_blob", "T_R1b_edge_blob", 1f);
            foreach ((string n, float x, float z) in new[] { ("SW", DriveW.x, DriveW.y), ("NW", DriveW.x, DriveW.w), ("N", DriveW.z, DriveW.w), ("SE", DriveE.z, DriveE.y), ("NE", DriveE.z, DriveE.w) })
            {
                Face(land, "Snow_Drift_" + n, W(fc, x, -0.007f, z), Quaternion.Euler(0f, (x * 37f + z * 53f) % 360f, 0f) * Quaternion.Euler(90f, 0f, 0f), 3.2f, 3.2f, blob, 3.2f, Vector2.zero);
                edges++;
            }
            Material bank = SnowMat("snow_bank", 1f, 2f);
            int banks = 0;
            void Banks(float x0, float x1, float z, string side)
            {
                for (float x = x0; x < x1 - 1f; banks++)
                {
                    float len = Mathf.Min(R(4f, 7f), x1 - x);
                    GameObject b = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Object.DestroyImmediate(b.GetComponent<Collider>());
                    b.name = $"Snow_Bank_{side}_{banks:00}";
                    b.transform.SetParent(land, false);
                    b.transform.position = P(x + len * 0.5f, R(0.02f, 0.1f), z + R(-0.15f, 0.15f));
                    b.transform.rotation = Quaternion.Euler(0f, R(-3f, 3f), 90f);
                    b.transform.localScale = new Vector3(R(0.45f, 0.7f), len * 0.5f, R(0.9f, 1.3f));
                    b.GetComponent<Renderer>().sharedMaterial = bank;
                    b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    x += len + R(0.2f, 1.2f);
                }
            }
            Banks(LandX0, LandX1, RoadZ0 - 0.7f, "S");
            Banks(LandX0, 54.8f, RoadZ1 + 0.7f, "NW");
            Banks(73.2f, LandX1, RoadZ1 + 0.7f, "NE");
            notes.Add($"the snow ground {LandX1 - LandX0:0} x {LandZ1 - LandZ0:0} m, the road {LandX1 - LandX0:0} m with its lines (asphalt and frost in world metres), {edges} ragged snow edges, {banks} snow banks on the verges");

            // The street lamps on the south verge: steel poles with an arm over the road and a sodium head. The two by the station light.
            Material steel = Act1Art.LitColour("yard_pole", new Color(0.22f, 0.23f, 0.25f), 0.4f, 0.6f);
            Material sodium = Act1Art.Emissive("yard_sodium", new Color(1f, 0.74f, 0.42f), 3f);
            const float poleH = 7.5f, arm = 2.4f;
            float pz = RoadZ0 - 1.3f;
            int lamps = 0;
            foreach (float x in new[] { 22f, 47f, 78f, 103f })
            {
                Box(land, $"Lamp_Pole_{lamps}", P(x, poleH * 0.5f, pz), new Vector3(0.16f, poleH, 0.16f), steel, shadows: true);
                Box(land, $"Lamp_Arm_{lamps}", P(x, poleH - 0.1f, pz + arm * 0.5f), new Vector3(0.1f, 0.1f, arm), steel, shadows: false);
                Box(land, $"Lamp_Head_{lamps}", P(x, poleH - 0.22f, pz + arm - 0.1f), new Vector3(0.36f, 0.14f, 0.8f), sodium, shadows: false);
                if (x > 40f && x < 85f)
                {
                    var go = new GameObject($"Lamp_Light_{lamps}");
                    go.transform.SetParent(land, false);
                    go.transform.position = P(x, poleH - 0.4f, pz + arm - 0.1f);
                    go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    Light l = go.AddComponent<Light>();
                    l.type = LightType.Spot; l.color = new Color(1f, 0.6f, 0.28f); l.intensity = 14f; l.range = 14f; l.spotAngle = 120f;
                    l.shadows = LightShadows.None;
                    l.lightmapBakeType = LightmapBakeType.Realtime;
                }
                lamps++;
            }
            notes.Add($"{lamps} street lamps on the south verge (two light the road by the station)");

            // The pines: a belt south of the road and groups west and east. Each is a card of a snow-laden spruce (three pictures, T_r629
            // takes pines_b), three planes 60 degrees apart, cut out on the alpha and seen from both sides.
            Material[] cards = { PineCard("A"), PineCard("B"), PineCard("C") };
            int trees = 0;
            void Pine(float x, float z, float h)
            {
                Transform t = new GameObject($"Pine_{trees:00}").transform;
                t.SetParent(land, false);
                t.position = P(x, 0f, z);
                int k = rnd.Next(3);
                Texture tex = cards[k].GetTexture("_BaseMap");
                float w = h * (tex != null ? tex.width / (float)tex.height : 0.6f), turn = R(0f, 60f);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 face = Quaternion.Euler(0f, turn + i * 60f, 0f) * Vector3.forward;
                    Quad(t, $"Card_{i}", P(x, h * 0.5f - 0.05f, z), face, w, h, cards[k]);
                }
                trees++;
            }
            for (float x = LandX0 + 2f; x < LandX1 - 2f; x += R(2.2f, 4f))
                Pine(x, R(-3.5f, -9f), R(6.5f, 10.5f));
            for (float x = LandX0 + 4f; x < LandX1 - 4f; x += R(3.5f, 6f))
                Pine(x, R(-10f, -16f), R(8f, 12f));
            for (float z = 14f; z < LandZ1 - 2f; z += R(2.5f, 4f))
                Pine(R(42f, 50f), z, R(6f, 9.5f));
            for (float x = 88f; x < LandX1 - 3f; x += R(3f, 5f))
                Pine(x, R(28f, 32f), R(7f, 11f));
            notes.Add($"{trees} pines (cards of three spruces): a belt south of the road, a group west, a group north-east");

            // Behind the trees on four sides: the dusk picture (Bruno, 2026-12-07: "distant background ... redo to better homage paris texas"):
            // the snow plain, a far town and an overpass under their sodium lights, radio masts, a crimson horizon under a violet sky. Unlit,
            // mirrored at each repeat. The picture is 3 times as wide as it is tall, its horizon 4 m over its foot: the eye line of the cameras.
            const float aspect = 1584f / 528f, foot = -0.5f;
            float pw = (LandX1 - LandX0) * 0.5f, ph = pw / aspect, sw = LandZ1 - LandZ0, sh = sw / aspect;
            Quad(land, "Backdrop_S", P(lx, foot + ph * 0.5f, LandZ0), Vector3.forward, LandX1 - LandX0, ph, Backdrop(2f));
            Quad(land, "Backdrop_N", P(lx, foot + ph * 0.5f, LandZ1), Vector3.back, LandX1 - LandX0, ph, Backdrop(2f));
            Quad(land, "Backdrop_W", P(LandX0, foot + sh * 0.5f, lz), Vector3.right, sw, sh, Backdrop(1f));
            Quad(land, "Backdrop_E", P(LandX1, foot + sh * 0.5f, lz), Vector3.left, sw, sh, Backdrop(1f));
            // Over the pictures the violet of their top edge, for a frame that looks high.
            const float sky = 30f;
            Material dusk = LandMaterial("dusk_sky", "Universal Render Pipeline/Unlit");
            dusk.SetColor("_BaseColor", new Color(41f, 31f, 46f) / 255f);
            EditorUtility.SetDirty(dusk);
            Box(land, "Night_S", P(lx, foot + ph + sky * 0.5f, LandZ0 - 0.1f), new Vector3(LandX1 - LandX0, sky, 0.1f), dusk, shadows: false);
            Box(land, "Night_N", P(lx, foot + ph + sky * 0.5f, LandZ1 + 0.1f), new Vector3(LandX1 - LandX0, sky, 0.1f), dusk, shadows: false);
            Box(land, "Night_W", P(LandX0 - 0.1f, foot + sh + sky * 0.5f, lz), new Vector3(0.1f, sky, LandZ1 - LandZ0), dusk, shadows: false);
            Box(land, "Night_E", P(LandX1 + 0.1f, foot + sh + sky * 0.5f, lz), new Vector3(0.1f, sky, LandZ1 - LandZ0), dusk, shadows: false);
            notes.Add($"the dusk picture on four sides, x {LandX0:0} to {LandX1:0}, z {LandZ0:0} to {LandZ1:0}");
            return string.Join("; ", notes);
        }

        // The pictures of the land (T_r629, Nano Banana Pro): the snow tile and its normal map, three spruce cards, the backdrop.
        private const string LandArt = "Assets/_Game/Art/Rooms/R1b/Textures";

        private static Texture2D LandTexture(string name, bool normal = false, bool cutout = false, bool mirror = false)
        {
            string path = $"{LandArt}/{name}.png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Log.Add("NO TEXTURE " + path); return null; }
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            TextureWrapMode wrap = cutout ? TextureWrapMode.Clamp : mirror ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
            if (ti.textureType != type || ti.alphaIsTransparency != cutout || ti.wrapMode != wrap || ti.maxTextureSize != 2048)
            {
                ti.textureType = type;
                ti.alphaIsTransparency = cutout;
                ti.alphaSource = cutout ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.wrapMode = wrap;
                ti.maxTextureSize = 2048;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material LandMaterial(string name, string shader)
        {
            string path = $"Assets/_Game/Art/Rooms/R1b/M_R1b_{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader.name != shader) m.shader = Shader.Find(shader);
            return m;
        }

        /// <summary>The snow of the ground and the banks: the T_r629 tile with its normal map, a cool white, a little shine.</summary>
        private static Material SnowMat(string name, float tileU, float tileV)
        {
            Material m = LandMaterial(name, "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", LandTexture("T_R1b_snow_BaseColor"));
            m.SetTextureScale("_BaseMap", new Vector2(tileU, tileV));
            m.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.92f));
            m.SetTexture("_BumpMap", LandTexture("T_R1b_snow_Normal", normal: true));
            m.SetFloat("_BumpScale", 0.8f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 0.22f);
            SnowGlow(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The snow gives back the crimson and violet of the dusk sky (the homage to Paris, Texas): a faint emission on its own picture.</summary>
        private static void SnowGlow(Material m)
        {
            m.SetTexture("_EmissionMap", LandTexture("T_R1b_snow_BaseColor"));
            m.SetColor("_EmissionColor", new Color(0.3f, 0.17f, 0.21f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        /// <summary>A strip that blends one ground into the next: a picture with its alpha (snow on the asphalt, or slush over a joint), on top.</summary>
        private static Material EdgeMat(string name, string texture, float repeatU = 0.25f, string normal = null)
        {
            Material m = LandMaterial(name, "Universal Render Pipeline/Lit");
            Texture2D t = LandTexture(texture, cutout: true);
            if (t != null && t.wrapModeU != TextureWrapMode.Repeat)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
                ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            m.SetTexture("_BaseMap", t);
            m.SetTextureScale("_BaseMap", new Vector2(repeatU, 1f)); // a strip picture is 4 times as long as the strip is wide
            Texture2D n = normal != null ? LandTexture(normal, normal: true) : null;
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", 0.8f);
            if (n != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.92f));
            m.SetFloat("_Smoothness", 0.22f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 1; // over the frost layers
            SnowGlow(m);
            m.SetTexture("_EmissionMap", t); // the glow on the strip's own picture, in its own place
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The grade of the forecourt cameras (the homage to Paris, Texas, Bruno 2026-12-07): a local volume round their places gives back the colour
        /// that the milky grade of the game takes away (round 411: saturation -45), so the green of the tubes and the crimson of the sky are full.
        /// The shop has its own box with the same profile (ShopLight). The numbers are PROPOSED.
        /// </summary>
        private static string Dusk(Room fc)
        {
            const string path = "Assets/_Game/Rendering/Grade/GB_R1b_Dusk.asset";
            var p = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            foreach (UnityEngine.Rendering.VolumeComponent c in p.components.ToList()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
            var ca = p.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            ca.saturation.overrideState = true; ca.saturation.value = 0f;
            ca.contrast.overrideState = true; ca.contrast.value = 4f;
            var split = p.Add<UnityEngine.Rendering.Universal.SplitToning>(true);
            split.shadows.overrideState = true; split.shadows.value = new Color(0.44f, 0.53f, 0.52f);
            split.highlights.overrideState = true; split.highlights.value = new Color(0.5f, 0.5f, 0.5f);
            split.balance.overrideState = true; split.balance.value = 0f;
            foreach (UnityEngine.Rendering.VolumeComponent c in p.components) if (!AssetDatabase.IsSubAsset(c)) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            var go = new GameObject("Grade_Dusk");
            go.transform.SetParent(fc.transform, false);
            go.transform.position = W(fc, (Rect.x + Rect.z) * 0.5f, 3f, (Rect.y - 1f + Rect.w - 0.3f) * 0.5f);
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(Rect.z - Rect.x + 2f, 6f, Rect.w - 0.3f - (Rect.y - 1f));
            var v = go.AddComponent<UnityEngine.Rendering.Volume>();
            v.isGlobal = false;
            v.priority = 2f;
            v.blendDistance = 0.5f;
            v.sharedProfile = p;
            return $"the dusk grade round the forecourt cameras: saturation 0, contrast 4, teal shadows ({box.size.x:0.0} x {box.size.z:0.0} m)";
        }

        /// <summary>
        /// The shop R1 in the same tube light as the canopy (Bruno, 2026-12-07: "make the shop interior the same blue light"): every lamp of
        /// the shop gets the green-blue of the tubes, and each glowing lamp panel an R1b copy in that colour. The fridges and the signs keep
        /// their own light. The shop cameras get the dusk grade too, so the colour is as full as on the forecourt. Again on a patched scene: the same.
        /// </summary>
        private static string ShopLight(Room r1)
        {
            var named = new SortedSet<string>();
            int lights = 0, panels = 0;
            foreach (Light l in r1.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional) continue;
                l.color = CanopyGreen;
                named.Add(l.gameObject.name);
                lights++;
            }
            foreach (Renderer rr in r1.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = rr.sharedMaterials;
                bool hit = false;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && ms[i].IsKeywordEnabled("_EMISSION") && (ms[i].name.Contains("light_panel") || ms[i].name.StartsWith("M_R1b_tube")))
                    {
                        ms[i] = GreenTube(ms[i]);
                        hit = true;
                    }
                if (hit) { rr.sharedMaterials = ms; panels++; }
            }
            Transform was = r1.transform.Find("Grade_Dusk_Shop");
            if (was != null) Object.DestroyImmediate(was.gameObject);
            var go = new GameObject("Grade_Dusk_Shop");
            go.transform.SetParent(r1.transform, false);
            go.transform.position = r1.transform.position + new Vector3((r1.rect.x + r1.rect.z) * 0.5f, r1.height * 0.5f, (r1.rect.y + r1.rect.w) * 0.5f);
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(r1.rect.z - r1.rect.x, r1.height, r1.rect.w - r1.rect.y);
            var v = go.AddComponent<UnityEngine.Rendering.Volume>();
            v.isGlobal = false;
            v.priority = 2f;
            v.blendDistance = 0.3f;
            v.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/_Game/Rendering/Grade/GB_R1b_Dusk.asset");
            return $"the shop in the tube light: {lights} lights ({string.Join(", ", named.Take(12))}), {panels} lamp panels green; the dusk grade on the shop cameras";
        }

        /// <summary>A flat face on the ground, its texture in world metres from the plan origin: two faces with one material meet with no seam.</summary>
        private static GameObject GroundFace(Room fc, Transform parent, string name, float x0, float z0, float x1, float z1, float h, Material m, float tile)
        {
            GameObject go = Face(parent, name, W(fc, (x0 + x1) * 0.5f, h, (z0 + z1) * 0.5f), Quaternion.Euler(90f, 0f, 0f), x1 - x0, z1 - z0, m, tile, new Vector2(x0, z0));
            return go;
        }

        /// <summary>
        /// A blend strip on the ground: <paramref name="length"/> along its centre line, <paramref name="width"/> across. The alpha of its picture
        /// falls from the snow side to the other, in the direction <paramref name="yaw"/> (0 north, 90 east).
        /// </summary>
        private static GameObject EdgeStrip(Room fc, Transform parent, string name, float cx, float cz, float length, float width, float yaw, float h, Material m)
            => Face(parent, name, W(fc, cx, h, cz), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f), length, width, m, width, new Vector2(cx * 0.37f + cz * 0.61f, 0f));

        private static GameObject Face(Transform parent, string name, Vector3 centre, Quaternion rotation, float w, float h, Material m, float tile, Vector2 uvOrigin)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.AddComponent<MeshFilter>();
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var face = go.AddComponent<GlorifiedBody.Rendering.RoomFace>();
            face.width = w; face.height = h; face.tileMetres = tile; face.colliderDepth = 0f; face.uvOffset = uvOrigin;
            face.Build();
            return go;
        }

        /// <summary>A spruce card: the picture cut out on its alpha, both sides, lit by the lamps.</summary>
        private static Material PineCard(string k)
        {
            Material m = LandMaterial("pine_" + k, "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", LandTexture("T_R1b_pine_" + k, cutout: true));
            m.SetColor("_BaseColor", new Color(0.92f, 0.94f, 0.98f));
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The dusk picture, unlit, repeated (mirrored) along a wall.</summary>
        private static Material Backdrop(float repeat)
        {
            Material m = LandMaterial(repeat > 1.5f ? "backdrop_long" : "backdrop", "Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", LandTexture("T_R1b_dusk", mirror: true));
            m.SetTextureScale("_BaseMap", new Vector2(repeat, 1f));
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Parked cars, the stock picks of the car park X1 (P74a and the other T51 cars, Bruno 2026-12-07: "add some cars (selected
        /// already)"): one on the west drive, one on the east drive at the shutter of the service bay, one by the west wall of the shop.
        /// They stand off the forecourt (she cannot reach them), so they have no collider and do not change her floor or her cameras.
        /// </summary>
        private static string Cars(Room fc)
        {
            Transform props = fc.transform.Find("[Props]");
            Transform cars = MenuLoopSetup.EnsureChild(props.gameObject, "Cars").transform;
            foreach (Transform old in cars.Cast<Transform>().ToList()) Object.DestroyImmediate(old.gameObject);
            var said = new List<string>();
            foreach ((string thing, string name, float x, float z, float yaw) in new[]
            {
                ("car_sedan", "Car_Drive_W", 57.75f, 15.2f, 0f),     // leaves by the west drive
                ("car_wagon", "Car_Drive_E", 70.25f, 15.4f, 180f),   // waits at the shutter of the service bay
                ("car_compact", "Car_Shop_W", 57.6f, 23.2f, 0f),     // the attendant's car, by the west wall of the shop
            })
            {
                GameObject m = Stock(cars, thing, name, W(fc, x, 0f, z), yaw, solid: false);
                if (m == null) { said.Add("NO " + thing); continue; }
                Bounds b = Act1Audit.Bounds(m);
                if (b.size.x > b.size.z) // its long side along the drive (north to south)
                {
                    Object.DestroyImmediate(m);
                    m = Stock(cars, thing, name, W(fc, x, 0f, z), yaw + 90f, solid: false);
                }
                foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                said.Add($"{thing} {name}: {Size(m)}");
            }
            return "the parked cars: " + string.Join(", ", said);
        }

        /// <summary>
        /// The back of the service bay R2 seen from the forecourt: R2 stands 2 m south of the shop front, from x 68, and its walls show only
        /// from inside. Its south face closes the east drive, so it carries the bay's roller shutter for the cars, over the drive (closed:
        /// set dressing, round 629: "Keep the shutter"), in the look of the shop: a concrete_block plinth, cream plaster, the GALLOP stripe band and a green coping,
        /// with a steel staff door under a wall lamp and a downpipe. The short west face goes on with the plinth, the plaster and the band.
        /// </summary>
        private static string GarageBack(Room fc)
        {
            Transform surf = fc.transform.Find("[Room]/[Surfaces]");
            foreach (string n in new[] { "Garage_Back_S", "Garage_Back_W", "Garage_Back_Coping" })
            {
                Transform was = surf.Find(n);
                if (was != null) Object.DestroyImmediate(was.gameObject);
            }
            Transform back = MenuLoopSetup.EnsureChild(fc.transform.Find("[Props]").gameObject, "Garage_Back").transform;
            foreach (Transform old in back.Cast<Transform>().ToList()) Object.DestroyImmediate(old.gameObject);
            Vector3 P(float x, float h, float z) => W(fc, x, h, z);
            const float h = 3.7f, plinth = 0.9f, bandH = 0.42f, fz = 17.97f, wx = 67.97f;
            const float shutX = 70.25f, shutW = 3.4f, shutH = 3.0f, doorX = 74.4f, doorW = 1f, doorH = 2.1f;
            Material block = Act1Art.Surface("concrete_block", Id, new Color(0.7f, 0.7f, 0.68f), null, "garage_plinth");
            Material shutter = Act1Art.Surface("roller_shutter", Id, new Color(0.78f, 0.79f, 0.8f), null, "garage_back");
            Material stripe = Fascia("gallop_stripe");
            void Shadowed(GameObject g) => g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // The south face, in spans round the shutter and the door.
            float s0 = shutX - shutW * 0.5f - 0.12f, s1 = shutX + shutW * 0.5f + 0.12f;
            var spans = new (float a, float b)[] { (68f, s0), (s1, 76f) };
            foreach ((float a, float b) in spans)
            {
                Shadowed(Quad(back, $"Plinth_S_{a:0}", P((a + b) * 0.5f, plinth * 0.5f, fz), Vector3.back, b - a, plinth, block));
                Shadowed(Quad(back, $"Plaster_S_{a:0}", P((a + b) * 0.5f, plinth + (h - plinth) * 0.5f, fz + 0.002f), Vector3.back, b - a, h - plinth, CreamPlaster));
            }
            Shadowed(Quad(back, "Plaster_S_Over", P(shutX, shutH + (h - shutH) * 0.5f, fz + 0.002f), Vector3.back, s1 - s0, h - shutH, CreamPlaster));
            Quad(back, "Band_S", P(72f, h - 0.36f - bandH * 0.5f, fz - 0.012f), Vector3.back, 8f, bandH, stripe);
            Box(back, "Coping_S", P(72f, h + 0.08f, fz), new Vector3(8.1f, 0.16f, 0.2f), GreenSteel);
            // The roller shutter, closed, in a green steel frame with its box over it.
            Quad(back, "Shutter", P(shutX, shutH * 0.5f, fz - 0.03f), Vector3.back, shutW, shutH, shutter);
            Box(back, "Shutter_Box", P(shutX, shutH + 0.2f, fz - 0.16f), new Vector3(shutW + 0.24f, 0.4f, 0.32f), GreenSteel);
            foreach (float s in new[] { -1f, 1f })
                Box(back, $"Shutter_Jamb_{(s < 0 ? "W" : "E")}", P(shutX + s * (shutW * 0.5f + 0.06f), shutH * 0.5f, fz - 0.06f), new Vector3(0.12f, shutH, 0.12f), GreenSteel);
            Box(back, "Shutter_Sill", P(shutX, 0.02f, fz - 0.08f), new Vector3(shutW, 0.04f, 0.16f), GreenSteel, shadows: false);
            // The staff door, its frame, the wall lamp over it (a warm light that reaches the drive) and the downpipe at the corner.
            Box(back, "Door_Leaf", P(doorX, doorH * 0.5f, fz - 0.025f), new Vector3(doorW, doorH, 0.05f), GreenSteel);
            Box(back, "Door_Frame_Head", P(doorX, doorH + 0.05f, fz - 0.04f), new Vector3(doorW + 0.16f, 0.1f, 0.08f), CreamSteel);
            foreach (float s in new[] { -1f, 1f })
                Box(back, $"Door_Frame_{(s < 0 ? "W" : "E")}", P(doorX + s * (doorW * 0.5f + 0.04f), doorH * 0.5f, fz - 0.04f), new Vector3(0.08f, doorH, 0.08f), CreamSteel);
            Box(back, "Door_Handle", P(doorX + doorW * 0.5f - 0.12f, 1.02f, fz - 0.08f), new Vector3(0.14f, 0.03f, 0.04f), CreamSteel, shadows: false);
            Material warm = Act1Art.Emissive("r1b_wall_lamp", new Color(1f, 0.9f, 0.72f), 2.5f);
            Box(back, "Wall_Lamp", P(doorX, doorH + 0.45f, fz - 0.1f), new Vector3(0.34f, 0.2f, 0.2f), warm, shadows: false);
            var lg = new GameObject("Wall_Lamp_Light");
            lg.transform.SetParent(back, false);
            lg.transform.position = P(doorX, doorH + 0.3f, fz - 0.45f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.88f, 0.7f); l.intensity = 3f; l.range = 5f; l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            Box(back, "Downpipe", P(75.85f, (h + 0.1f) * 0.5f, fz - 0.08f), new Vector3(0.1f, h + 0.1f, 0.1f), GreenSteel);
            // The west face (2 m, x 67.97).
            Shadowed(Quad(back, "Plinth_W", P(wx, plinth * 0.5f, 19f), Vector3.left, 2f, plinth, block));
            Shadowed(Quad(back, "Plaster_W", P(wx - 0.002f, plinth + (h - plinth) * 0.5f, 19f), Vector3.left, 2f, h - plinth, CreamPlaster));
            Quad(back, "Band_W", P(wx - 0.012f, h - 0.36f - bandH * 0.5f, 19f), Vector3.left, 2f, bandH, stripe);
            Box(back, "Coping_W", P(wx, h + 0.08f, 19f), new Vector3(0.2f, 0.16f, 2.1f), GreenSteel);
            return $"the back of R2 in the look of the shop: a closed roller shutter {shutW} x {shutH} m over the east drive (round 629), a staff door under a wall lamp, the stripe band, a downpipe";
        }

        private static string Snow(Room fc)
        {
            Transform surf = fc.transform.Find("[Room]/[Surfaces]");
            GameObject fall = new GameObject("Snow_Fall");
            fall.transform.SetParent(surf, false);
            fall.transform.position = W(fc, 64f, 7f, 14f);
            fall.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem p = fall.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule m = p.main;
            m.loop = true; m.playOnAwake = true; m.prewarm = true; m.maxParticles = 2000;
            m.startLifetime = 9f; m.startSpeed = 0.9f; m.gravityModifier = 0.02f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            m.startColor = new Color(0.95f, 0.96f, 1f, 0.85f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule e = p.emission;
            e.rateOverTime = 200f;
            ParticleSystem.ShapeModule s = p.shape;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(16f, 14f, 0.1f);
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.35f, -0.1f); v.y = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            ParticleSystemRenderer pr = fall.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FxAssets.Folder + "/M_Fx_dot.mat");
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            return "the snow falls" + (pr.sharedMaterial == null ? " (NO M_Fx_dot)" : "");
        }

        // ── 6. The cameras ──────────────────────────────────────────

        /// <summary>
        /// Four cameras at the road edge that look at the shop front and its lit sign, as in the concept: 30 degrees down, a 72 degree lens
        /// (Bruno, 2026-12-07, round 625: "4 toward the shop"; the poses from the search CamSearch, "framed, north"). A fifth camera of the
        /// same framing looks north-east from the south-east at the patch east of the south column of the east island, which only
        /// Cam_R1b_01 frames of the four (round 627: "A, a fifth camera"): there a cut from 01 to 00 or 03 flips her screen direction.
        /// The patch picks its pose: the nearest to the south-east road edge with which every run of floor points gets its cameras with
        /// no flip. The zones go point by point, so the coverage pass and the 180 pass find nothing to move.
        /// </summary>
        private static string TwoCameras(Room fc)
        {
            GameObject cams = fc.transform.Find("[Cameras]").gameObject;
            foreach (Transform old in cams.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(old.gameObject);
            Vector3 P(float x, float h, float z) => W(fc, x, h, z);
            const float pitch = 30f;
            var poses = new List<(string n, Vector3 at, Quaternion q, float fov)>
            {
                ("00", P(62.2f, 3.9f, 12.0f), Quaternion.Euler(pitch, 60f, 0f), 72f),   // the west side: north-east to the shop door and the sign
                ("01", P(67.6f, 3.7f, 13.8f), Quaternion.Euler(pitch, 315f, 0f), 72f),  // the east side: north-west to the freezer and the west lane
                ("02", P(64.6f, 3.9f, 11.4f), Quaternion.Euler(pitch, 315f, 0f), 62f),  // the road edge, middle: north-west
                ("03", P(63.4f, 3.3f, 11.4f), Quaternion.Euler(pitch, 45f, 0f), 72f),   // the road edge, middle: north-east
            };

            // The floor points of the coverage pass: a 0.5 m grid of the floor, where she can stand.
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            Bounds fb = fc.transform.Find("[Room]/Floor").GetComponent<BoxCollider>().bounds;
            Vector3 o = fc.transform.position;
            var xs = new List<float>();
            for (float x = fb.min.x + 0.45f; x <= fb.max.x - 0.45f; x += 0.5f) xs.Add(x);
            var zs = new List<float>();
            for (float z = fb.min.z + 0.45f; z <= fb.max.z - 0.45f; z += 0.5f) zs.Add(z);
            Vector3 half = new Vector3(GlorifiedBody.Automation.CameraCoverage.PlayerRadius, 0.8f, GlorifiedBody.Automation.CameraCoverage.PlayerRadius);
            bool[,] stand = new bool[xs.Count, zs.Count];
            for (int i = 0; i < xs.Count; i++)
                for (int k = 0; k < zs.Count; k++)
                    stand[i, k] = !Physics.CheckBox(new Vector3(xs[i], fb.max.y + 0.9f, zs[k]), half, Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
            bool[,] SeesAll((string n, Vector3 at, Quaternion q, float fov) c)
            {
                var r = new bool[xs.Count, zs.Count];
                for (int i = 0; i < xs.Count; i++)
                    for (int k = 0; k < zs.Count; k++)
                        r[i, k] = stand[i, k] && GlorifiedBody.Automation.CameraCoverage.Sees(c.at, c.q, c.fov, new Vector3(xs[i], fb.max.y, zs[k]),
                            GlorifiedBody.Automation.CameraCoverage.GameRoomNear, solid);
                return r;
            }
            var seen = poses.Select(SeesAll).ToList();

            // The 180 rule (ScreenDirection): a cut flips when her walk goes right on one screen and left on the other, mostly sideways
            // on both. A walk east goes right on all five screens, so a cut she crosses east or west does not flip. A walk north goes
            // left on 00, 03 and 04 (they look north-east) and right on 01 and 02 (north-west), unless it goes mostly into the depth of
            // one. So each run of points from the road to the shop (one x) gets its cameras by a short search along the run: each point
            // to a camera that frames it, no change of camera that flips a walk north, the fewest changes, the camera across first
            // (01 and 02 west of the west lane, 00, 03 and 04 east of it).
            int[][] fam = { new[] { 0, 3, 4 }, new[] { 1, 2 } };
            (int?[,] who, int mixed, int blind, int moved) Solve(List<(string n, Vector3 at, Quaternion q, float fov)> cs, List<bool[,]> sv)
            {
                int n = cs.Count, blind = 0, moved = 0, mixed = 0;
                var who = new int?[xs.Count, zs.Count];
                var flip = new Dictionary<(int, int, int, int), bool>();
                bool Flip(int a, int b, int i, int k)
                {
                    if (a == b) return false;
                    if (flip.TryGetValue((a, b, i, k), out bool f)) return f;
                    Vector3 at = new Vector3(xs[i], fb.max.y, (zs[k - 1] + zs[k]) * 0.5f);
                    return flip[(a, b, i, k)] = GlorifiedBody.Automation.ScreenDirection.Flips(cs[a].at, cs[a].q, cs[b].at, cs[b].q, at, Vector3.forward);
                }
                for (int i = 0; i < xs.Count; i++)
                {
                    int want = xs[i] - o.x < LaneWest + 0.6f ? 1 : 0;
                    int[] mine = fam[want].Where(c => c < n).ToArray(), theirs = fam[1 - want].Where(c => c < n).ToArray();
                    float Pref(int c) => mine.Contains(c) ? (c == mine[0] ? 0f : 0.1f) : 0.4f;
                    int k = 0;
                    while (k < zs.Count)
                    {
                        if (!stand[i, k]) { k++; continue; }
                        int k0 = k;
                        while (k + 1 < zs.Count && stand[i, k + 1]) k++;
                        int len = k - k0 + 1;
                        k++;
                        var cost = new float[len, n];
                        var from = new int[len, n];
                        for (int j = 0; j < len; j++)
                        {
                            bool any = Enumerable.Range(0, n).Any(c => sv[c][i, k0 + j]);
                            for (int c = 0; c < n; c++)
                            {
                                cost[j, c] = float.PositiveInfinity; from[j, c] = -1;
                                // A point no camera frames (none in the end: the log counts them) takes the camera across.
                                if (!(sv[c][i, k0 + j] || (!any && c == mine[0]))) continue;
                                if (j == 0) { cost[j, c] = Pref(c); continue; }
                                for (int b = 0; b < n; b++)
                                {
                                    if (float.IsPositiveInfinity(cost[j - 1, b]) || Flip(b, c, i, k0 + j)) continue;
                                    float v = cost[j - 1, b] + (b == c ? 0f : 1f) + Pref(c);
                                    if (v < cost[j, c]) { cost[j, c] = v; from[j, c] = b; }
                                }
                            }
                            if (!any) blind++;
                        }
                        int end = Enumerable.Range(0, n).OrderBy(c => cost[len - 1, c]).First();
                        if (float.IsPositiveInfinity(cost[len - 1, end]))
                        {
                            mixed++; // no clean way along this run: each point to its first camera (the flips show in the log)
                            for (int j = 0; j < len; j++)
                                who[i, k0 + j] = mine.Concat(theirs).Where(c => sv[c][i, k0 + j]).DefaultIfEmpty(mine[0]).First();
                            continue;
                        }
                        for (int j = len - 1, c = end; j >= 0; c = from[j, c], j--)
                        {
                            who[i, k0 + j] = c;
                            if (c != mine[0]) moved++;
                        }
                    }
                }
                return (who, mixed, blind, moved);
            }

            // The fifth camera: the pose nearest the south-east road edge, of the same framing, with which no run is left with a flip.
            var four = Solve(poses, seen);
            string fifth = "not needed";
            if (four.mixed > 0 || four.blind > 0)
            {
                float limit = DemoRoom.LimitOf(Id, $"Cam_{Id}_04") - Act1Cameras.FrameMargin;
                Vector3 corner = P(67.5f, 3.5f, 11.2f);
                var tried = 0;
                var cands = new List<(string n, Vector3 at, Quaternion q, float fov)>();
                for (float x = 63.5f; x <= Rect.z - 0.3f; x += 0.5f)
                    for (float z = Rect.y - 0.4f; z <= 13.01f; z += 0.4f)
                        foreach (float h in new[] { 3.3f, 3.7f, 3.9f })
                            foreach (float yaw in new[] { 45f, 40f, 50f, 30f, 60f, 20f })
                                foreach (float fov in new[] { 72f, 62f })
                                    cands.Add(("04", P(x, h, z), Quaternion.Euler(pitch, yaw, 0f), fov));
                foreach (var c in cands.OrderBy(c => Vector3.Distance(c.at, corner) + Mathf.Abs(Mathf.DeltaAngle(c.q.eulerAngles.y, 45f)) / 30f + (c.fov != 72f ? 0.5f : 0f)))
                {
                    if (DemoRoom.OverATallThing(c.at, solid) || !DemoRoom.ClearLens(c.at, c.q, c.fov)) continue;
                    var sv = SeesAll(c);
                    tried++;
                    var five = Solve(poses.Append(c).ToList(), seen.Append(sv).ToList());
                    if (five.mixed > 0 || five.blind > 0) continue;
                    if (DemoRoom.Fill(Id, c.at, c.q, c.fov, solid, limit + 0.01f) >= limit) continue;
                    poses.Add(c);
                    seen.Add(sv);
                    four = five;
                    fifth = $"the fifth from {tried} poses tried";
                    break;
                }
                if (poses.Count == 4) fifth = $"NO fifth camera found ({tried} poses tried): {four.mixed} runs with a flip";
            }
            (int?[,] who, int mixed, int blind, int moved) = four;

            FixedCamera like = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name.StartsWith("Cam_R1_"));
            var made = new List<FixedCamera>();
            foreach (var sp in poses)
            {
                FixedCamera c = MenuLoopSetup.EnsureFixedCamera(cams, $"Cam_{Id}_{sp.n}", sp.at, sp.at + sp.q * Vector3.forward * 5f, sp.fov);
                c.transform.rotation = sp.q;
                c.sees = new[] { "R1", Id }; // not R2: its walls show only from inside (the garage back in GarageBack)
                if (like != null) c.shadowDistance = like.shadowDistance;
                MenuLoopSetup.EnsureComponent<CameraSight>(c.gameObject);
                EditorUtility.SetDirty(c);
                made.Add(c);
            }
            // A cell is 0.5 m round its point; the cells at the edge of the grid reach the edge of the floor.
            float X0(int i) => i == 0 ? fb.min.x : xs[i] - 0.25f;
            float X1(int i) => i == xs.Count - 1 ? fb.max.x : xs[i] + 0.25f;
            float Z0(int k) => k == 0 ? fb.min.z : zs[k] - 0.25f;
            float Z1(int k) => k == zs.Count - 1 ? fb.max.z : zs[k] + 0.25f;
            const float hgt = 2.5f;
            int zones = 0;
            for (int k = 0; k < zs.Count; k++)
                for (int i = 0; i < xs.Count;)
                {
                    if (who[i, k] == null) { i++; continue; }
                    int c = who[i, k].Value, j = i;
                    while (j + 1 < xs.Count && who[j + 1, k] == c) j++;
                    float x0 = X0(i), x1 = X1(j), z0 = Z0(k), z1 = Z1(k);
                    MenuLoopSetup.EnsureCameraZone(cams, $"Zone_{Id}_{made[c].name.Substring(made[c].name.Length - 2)}_{zones:00}",
                        new Vector3((x0 + x1) * 0.5f, fb.max.y + hgt * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, hgt, z1 - z0), made[c], 1);
                    zones++;
                    i = j + 1;
                }
            int ignore = LayerMask.NameToLayer("Ignore Raycast");
            foreach (CameraZone z in cams.GetComponentsInChildren<CameraZone>(true)) z.gameObject.layer = ignore;
            Physics.SyncTransforms();
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var live = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).Where(z => z.fixedCamera != null && z.GetComponentInParent<Room>(true) != null).ToList();
            foreach (var cut in GlorifiedBody.Automation.ScreenDirection.Cuts(rooms, live, solid))
                if ((made.Contains(cut.from.fixedCamera) || made.Contains(cut.to.fixedCamera)) && GlorifiedBody.Automation.ScreenDirection.Flips(cut))
                    Debug.Log($"[Act1Forecourt] flip: {cut.from.name} ({cut.from.fixedCamera.name}) to {cut.to.name} ({cut.to.fixedCamera.name}) at {cut.at.ToString("F1")} plan {(cut.at - o).ToString("F1")} walk {cut.walk.ToString("F0")}");
            return $"{made.Count} cameras toward the shop ({fifth}): {string.Join("; ", made.Select(DemoRoom.PoseText))}; {zones} zones, {moved} points to a camera other than the one across, {blind} points no camera frames, {mixed} runs with a flip";
        }

        public static readonly string[] Touched = { "R1", Id, "R2" };

        /// <summary>The frame passes on the new room (as Act1Round610): the reframe, the 180 rule, then the exits of R1, R1b and R2.</summary>
        private static List<string> Cameras()
        {
            GameObject world = GameObject.Find("[World]");
            Room[] all = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var owners = all.Where(r => Touched.Contains(r.id)).Select(r => (r.gameObject, r.id)).ToList();
            var lines = new List<string>();
            var added = Touched.Where(id => DemoRoom.FrameRule.Add(id)).ToList();
            // The exits pass reads every exit of the world. What it changes in the other rooms (a zone of G4 in the dry run) is not this
            // task: their cameras and zones as they were, then back after the passes.
            var others = all.Where(r => !Touched.Contains(r.id)).ToList();
            var camWas = others.SelectMany(r => r.GetComponentsInChildren<FixedCamera>(true))
                .ToDictionary(c => c, c => (c.transform.position, c.transform.rotation, c.fieldOfView));
            var zoneWas = others.SelectMany(r => r.GetComponentsInChildren<CameraZone>(true)).Select(z => (z, parent: z.transform.parent.gameObject, z.name,
                z.GetComponent<BoxCollider>().bounds.center, z.GetComponent<BoxCollider>().bounds.size, z.fixedCamera, z.priority, z.gameObject.layer)).ToList();
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            try
            {
                var fresh = owners.Where(o => o.id == Id).ToList();
                lines.AddRange(Act1Cameras.Reframe(fresh, "forecourt").Select(l => "reframed " + l));
                if (world != null) lines.AddRange(Act1Cameras.FixFlips(world, fresh, "forecourt", keepAll: true).Select(l => "180 rule " + l));
                if (world != null) lines.AddRange(Act1Cameras.ExitsAndFrames(Wrap(all.Where(r => Touched.Contains(r.id))), world).Select(l => "exits " + l));
            }
            finally
            {
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                foreach (string id in added) DemoRoom.FrameRule.Remove(id);
            }
            int back = 0;
            foreach (Room r in others)
            {
                foreach (FixedCamera c in r.GetComponentsInChildren<FixedCamera>(true).Where(c => !camWas.ContainsKey(c)).ToList()) { Object.DestroyImmediate(c.gameObject); back++; }
                foreach (CameraZone z in r.GetComponentsInChildren<CameraZone>(true).Where(z => !zoneWas.Any(w => w.z == z)).ToList()) { Object.DestroyImmediate(z.gameObject); back++; }
            }
            foreach (var kv in camWas)
            {
                if (kv.Key == null) continue;
                Transform t = kv.Key.transform;
                if (t.position == kv.Value.position && t.rotation == kv.Value.rotation && kv.Key.fieldOfView == kv.Value.fieldOfView) continue;
                t.SetPositionAndRotation(kv.Value.position, kv.Value.rotation);
                kv.Key.fieldOfView = kv.Value.fieldOfView;
                EditorUtility.SetDirty(kv.Key);
                back++;
            }
            foreach (var w in zoneWas)
            {
                if (w.z != null && w.z.fixedCamera == w.fixedCamera && w.z.priority == w.priority) continue;
                if (w.z == null && w.parent == null) continue;
                MenuLoopSetup.EnsureCameraZone(w.parent, w.name, w.center, w.size, w.fixedCamera, w.priority);
                w.parent.transform.Find(w.name).gameObject.layer = w.layer;
                back++;
            }
            if (back > 0) lines.Add($"{back} changes of the passes in other rooms put back (not this task)");
            // The floor cameras of the coverage pass come with no sees list: the shop and the forecourt, as the two cameras.
            Room court = all.FirstOrDefault(r => r.id == Id);
            if (court != null)
                foreach (FixedCamera c in court.GetComponentsInChildren<FixedCamera>(true))
                {
                    if (c.sees == null || c.sees.Length == 0) c.sees = new[] { "R1", Id };
                    MenuLoopSetup.EnsureComponent<CameraSight>(c.gameObject);
                    EditorUtility.SetDirty(c);
                }
            foreach (FixedCamera c in owners.SelectMany(o => o.Item1.GetComponentsInChildren<FixedCamera>(true)))
                lines.Add($"{c.name} {DemoRoom.PoseText(c)} fill {DemoRoom.Fill(c.GetComponentInParent<Room>(true).id, c.transform.position, c.transform.rotation, c.fieldOfView, 1 << LayerMask.NameToLayer("Default")):P0} sees {string.Join(",", c.sees ?? new string[0])}");
            return lines;
        }

        private static Dictionary<string, DemoRoom> Wrap(IEnumerable<Room> rooms)
        {
            var map = new Dictionary<string, DemoRoom>();
            System.Reflection.ConstructorInfo ctor = typeof(DemoRoom).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null,
                new[] { typeof(RoomSpec), typeof(GameObject), typeof(GlorifiedBody.Characters.CharacterCatalog), typeof(WallLedger) }, null);
            foreach (Room r in rooms)
            {
                var spec = new RoomSpec { Id = r.id, Title = r.title, Floor = r.floor, X0 = r.rect.x, Z0 = r.rect.y, X1 = r.rect.z, Z1 = r.rect.w, Height = r.height };
                var room = (DemoRoom)ctor.Invoke(new object[] { spec, r.gameObject, null, null });
                room.Cameras.AddRange(r.GetComponentsInChildren<FixedCamera>(true));
                map[r.id] = room;
            }
            return map;
        }

        // ── The walk check (after the bake) ─────────────────────────

        /// <summary>The routes on the new NavMesh, in the plan frame of the coda rooms: the forecourt, and the old ways of R1 to R3.</summary>
        public static readonly (string name, string from, Vector3 a, string to, Vector3 b)[] Routes =
        {
            ("the shop to the forecourt", "R1", new Vector3(64f, 0f, 21.6f), Id, new Vector3(64f, 0f, 12f)),
            ("the forecourt to the freezer and back in", Id, new Vector3(64f, 0f, 11.8f), "R1", new Vector3(63f, 0f, 23.4f)),
            ("between the pumps (the middle lane)", Id, new Vector3(64f, 0f, 11.8f), Id, new Vector3(64f, 0f, 19.2f)),
            ("the west lane", Id, new Vector3(60.8f, 0f, 11.8f), Id, new Vector3(60.8f, 0f, 18.6f)),
            ("the forecourt to the back door of R1 (R2)", Id, new Vector3(64f, 0f, 12f), "R2", new Vector3(70f, 0f, 21f)),
            // Not on to R3: the shutter of R2 (DemoCoda.Shutter, a FlagGate) carves the door until the story opens it.
            ("the shop to the R2 shutter (the old way)", "R1", new Vector3(64f, 0f, 21.6f), "R2", new Vector3(74.8f, 0f, 20f)),
        };

        public static List<string> Walk()
        {
            var lines = new List<string>();
            Room[] all = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach ((string name, string from, Vector3 a, string to, Vector3 b) in Routes)
            {
                Room ra = all.FirstOrDefault(r => r.id == from), rb = all.FirstOrDefault(r => r.id == to);
                if (ra == null || rb == null) { lines.Add(name + ": no room"); continue; }
                Vector3 wa = ra.transform.position + a, wb = rb.transform.position + b;
                bool sa = NavMesh.SamplePosition(wa, out NavMeshHit ha, 1.0f, NavMesh.AllAreas), sb = NavMesh.SamplePosition(wb, out NavMeshHit hb, 1.0f, NavMesh.AllAreas);
                var path = new NavMeshPath();
                bool ok = sa && sb && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                float len = 0f;
                for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                lines.Add($"{name}: {(ok ? "OK" : "NO PATH")} {len:0.0} m (sample {sa}/{sb})");
            }
            // No way off the forecourt: a point past each open edge is off the mesh.
            Room fc = all.FirstOrDefault(r => r.id == Id);
            if (fc != null)
                foreach ((string side, Vector3 p) in new[] { ("S", new Vector3(64f, 0f, 10.6f)), ("W", new Vector3(59.6f, 0f, 15f)), ("E", new Vector3(69.2f, 0f, 15f)) })
                {
                    bool on = NavMesh.SamplePosition(fc.transform.position + p, out NavMeshHit h, 0.4f, NavMesh.AllAreas);
                    lines.Add($"past the {side} edge: " + (on ? "ON THE MESH at " + h.position : "off the mesh (good)"));
                }
            return lines;
        }

        // ── The map ─────────────────────────────────────────────────

        /// <summary>The forecourt in act1_layout.json (Act1World.ExportLayout): its row on the map floor of the road, and its doorway in R1.</summary>
        public static void Layout(List<string> rows, System.Func<float, string> F)
        {
            string Door(string side, string to) => $"{{\"side\": \"{side}\", \"at\": {F(DoorX)}, \"to\": \"{to}\", \"width\": {F(DoorWidth)}, \"fire\": false}}";
            for (int i = 0; i < rows.Count; i++)
            {
                if (!rows[i].Contains("{\"id\": \"R1\",") || rows[i].Contains($"\"to\": \"{Id}\"")) continue;
                int end = rows[i].LastIndexOf("]");
                rows[i] = rows[i].Substring(0, end) + (rows[i][end - 1] == '[' ? "" : ", ") + Door("S", Id) + rows[i].Substring(end);
            }
            rows.RemoveAll(r => r.Contains($"{{\"id\": \"{Id}\","));
            rows.Add($"    {{\"id\": \"{Id}\", \"title\": \"{Title}\", \"map_floor\": \"{DemoItems.FloorRoad}\", \"x0\": {F(Rect.x)}, \"z0\": {F(Rect.y)}, \"x1\": {F(Rect.z)}, \"z1\": {F(Rect.w)}, " +
                     $"\"width\": {F(Rect.z - Rect.x)}, \"depth\": {F(Rect.w - Rect.y)}, \"height\": {F(Height)}, \"greybox\": [{F(Rect.x)}, {F(Rect.y)}, {F(Rect.z)}, {F(Rect.w)}], \"doors\": [{Door("N", "R1")}]}}");
        }

        // ── The stills ──────────────────────────────────────────────

        /// <summary>
        /// Each camera of R1, R1b and R2 with the cull of the game (only the rooms in its sees list are drawn), Lucy hidden, and three views
        /// from outside the forecourt for the sheet (R1 and R1b drawn, as the forecourt cameras draw them). Returns the number of stills.
        /// </summary>
        public static int Stills(string folder)
        {
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            string dir = Path.GetFullPath(folder);
            Directory.CreateDirectory(dir);
            var shot = typeof(Act1Stills).GetMethod("Shot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (shot == null) { Debug.LogError("[Act1Forecourt] no Act1Stills.Shot"); return 0; }
            Room[] all = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var was = all.ToDictionary(r => r, r => r.gameObject.activeSelf);
            void Only(IEnumerable<string> ids)
            {
                var set = new HashSet<string>(ids);
                foreach (Room r in all) r.gameObject.SetActive(set.Contains(r.id));
            }
            int n = 0;
            try
            {
                foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
                {
                    Room own = fc.GetComponentInParent<Room>(true);
                    if (own == null || fc.followPlayerYaw || !Touched.Contains(own.id)) continue;
                    Only((fc.sees != null && fc.sees.Length > 0 ? fc.sees : own.neighbours ?? new string[0]).Concat(new[] { own.id })); // as RoomTracker.Cull
                    shot.Invoke(null, new object[] { Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 1280, 720, null });
                    n++;
                }
                Room fcRoom = all.FirstOrDefault(r => r.id == Id);
                if (fcRoom != null)
                {
                    Only(new[] { "R1", Id }); // as the forecourt cameras: the night walls of R3 and the shell of R2 are not in their view
                    Vector3 o = fcRoom.transform.position;
                    foreach ((string name, Vector3 at, Vector3 look) in new[]
                    {
                        ("View_concept", new Vector3(57.5f, 3.6f, 9.0f), new Vector3(65.5f, 2.0f, 17.5f)),
                        ("View_road", new Vector3(71.5f, 2.2f, 8.6f), new Vector3(63.5f, 2.2f, 17f)),
                        ("View_door", new Vector3(64.6f, 1.6f, 13.2f), new Vector3(63.5f, 1.4f, 20f)),
                        ("View_top", new Vector3(65.5f, 26f, 11.5f), new Vector3(65.5f, 0f, 13.5f)), // the ground from above: the joints and the edges
                    })
                    {
                        Vector3 p = o + at;
                        shot.Invoke(null, new object[] { Path.Combine(dir, name + ".png"), p, Quaternion.LookRotation(o + look - p), 60f, 1280, 720, null });
                        n++;
                    }
                }
            }
            finally
            {
                foreach (KeyValuePair<Room, bool> kv in was) if (kv.Key != null) kv.Key.gameObject.SetActive(kv.Value);
            }
            return n;
        }
    }
}
#endif
