#if UNITY_EDITOR
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Stills of the saved slice for a quick check of a room's build (round 294), with no play mode: each camera of a room and a few
    /// free views, rendered from the editor at 1280 x 720 to runs/stills/&lt;room&gt;/. Lucy is hidden. Not the bot's shots.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.W16 (or .W14)
    /// </summary>
    public static class Act1Stills
    {
        public static void W16() => Room("W16", new (string, Vector3, Vector3, float)[]
        {
            ("free_machine_low", new Vector3(5.2f, 0.6f, -21.4f), new Vector3(1f, 2.2f, -24f), 70f),
            ("free_machine_hatch", new Vector3(3.9f, 1.6f, -20.6f), new Vector3(1f, 1.9f, -24f), 60f),
            ("free_pod_close", Ring(156f, 3.6f, 1.5f), Ring(156f, 6.2f, 1.3f), 60f),
            ("free_pods_far_side", Ring(20f, 4.8f, 1.6f), Ring(200f, 5f, 1.2f), 75f),
            ("free_valve", Ring(225f, 3.2f, 1.6f), Ring(225f, 6f, 1.2f), 70f),
            ("free_top", new Vector3(1f, 4.9f, -24f) + new Vector3(0.01f, 0f, 0f), new Vector3(1f, 0f, -24.01f), 100f),
        });

        public static void W14() => Room("W14", new (string, Vector3, Vector3, float)[]
        {
            ("free_1_6m_east", new Vector3(-0.8f, 1.6f, 13f), new Vector3(-8f, 2.2f, 12.5f), 70f),
            ("free_1_6m_west", new Vector3(-13f, 1.6f, 10f), new Vector3(-4f, 2.4f, 13f), 70f),
            ("free_roof_low", new Vector3(-1.2f, 1.3f, 9.7f), new Vector3(-6f, 5.6f, 12.6f), 70f),
        });

        /// <summary>A check of the round room (round 294): for the floor near the entry, what hides each point from Cam_W16_00 (runs/w16_sight.txt).</summary>
        public static void W16Sight()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var cam = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(c => c.name == "Cam_W16_00");
            int solid = 1 << LayerMask.NameToLayer("Default");
            var sb = new System.Text.StringBuilder();
            Physics.SyncTransforms();
            for (float x = 4.4f; x <= 6.2f; x += 0.25f)
                for (float z = -24.5f; z <= -18.3f; z += 0.25f)
                {
                    Vector3 p = new Vector3(x, 0f, z);
                    if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(0.3f, 0.8f, 0.3f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 head = p + Vector3.up * 1.6f;
                    bool seen = GlorifiedBody.Automation.CameraCoverage.Sees(cam.transform.position, cam.transform.rotation, cam.fieldOfView, p, GlorifiedBody.Automation.CameraCoverage.GameRoomNear, solid);
                    if (seen) continue;
                    string what = Physics.Linecast(cam.transform.position, head, out RaycastHit hit, solid, QueryTriggerInteraction.Ignore) ? hit.collider.name + " at " + hit.point : "out of frame";
                    sb.AppendLine($"{x:0.00} {z:0.00}: {what}");
                }
            File.WriteAllText(Path.GetFullPath("runs/w16_sight.txt"), sb.ToString());
            Debug.Log("[Act1Stills] W16 sight: runs/w16_sight.txt");
        }

        private static Vector3 Ring(float angle, float r, float y) { float a = angle * Mathf.Deg2Rad; return new Vector3(Act1Details.ColdCentre.x + r * Mathf.Cos(a), y, Act1Details.ColdCentre.y + r * Mathf.Sin(a)); }

        /// <summary>The brain sector B1 (round 295 review: the sheet showed one flat mauve field): each camera, Lucy in the middle of the floor.</summary>
        /// Round 321: the growth; the eye also at its full turn each way (DemoRoom.EyeYaw), and two low views over the raised floor.
        public static void B1()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            FixedCamera eye = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(c => c.name == "Cam_B1_eye");
            GlorifiedBody.Rooms.Room room = eye.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
            Vector3 e = eye.transform.position, f = eye.transform.forward, c = new Vector3(room.Centre.x, room.BaseY, room.Centre.z);
            float yaw = eye.followMaxYaw;
            Room("B1", new (string, Vector3, Vector3, float)[]
            {
                ($"free_eye_left{yaw:0}", e, e + Quaternion.AngleAxis(-yaw, Vector3.up) * f, eye.fieldOfView),
                ($"free_eye_right{yaw:0}", e, e + Quaternion.AngleAxis(yaw, Vector3.up) * f, eye.fieldOfView),
                ("free_floor_low_north", c + new Vector3(0f, 1.6f, -4.5f), c + new Vector3(0f, 0.4f, 4f), 70f),
                ("free_floor_low_west", c + new Vector3(6.5f, 1.6f, 0f), c + new Vector3(-6f, 0.6f, 0f), 70f),
            }, lucyInRoom: true);
        }

        /// <summary>Sector C U1 (round 295 review: the rack moved off the lenses of two cell cameras): each camera, Lucy in the middle.</summary>
        public static void U1() => Room("U1", new (string, Vector3, Vector3, float)[0], lucyInRoom: true);

        /// <summary>The frames of the cameras of G2 (round 383: the cover of the concourse). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.G2</summary>
        public static void G2() => Room("G2", new (string, Vector3, Vector3, float)[0]);

        /// <summary>
        /// Every room camera of the slice (round 300, step 4: the frame rule by eye), or those of the rooms in env GB_ROOMS (comma list):
        /// one 960 x 540 still each to runs/stills/all/&lt;camera&gt;.png, Lucy hidden. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.All
        /// </summary>
        public static void All()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/all");
            Directory.CreateDirectory(dir);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            string only = System.Environment.GetEnvironmentVariable("GB_ROOMS");
            var rooms = new System.Collections.Generic.HashSet<string>((only ?? "").Split(',').Where(x => x.Length > 0));
            int n = 0;
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                GlorifiedBody.Rooms.Room own = fc.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                if (own == null || fc.followPlayerYaw || (rooms.Count > 0 && !rooms.Contains(own.id))) continue;
                Shot(Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 960, 540);
                n++;
            }
            Debug.Log($"[Act1Stills] {n} stills in {dir}");
        }

        /// <summary>
        /// The softlock restore of the Hold (DEMO_PLAN §10.6 item 2): she at her spot in the airlock H5 and the gurney at its spot by the
        /// gap, as the rewind leaves them; every H5 camera, a free view from behind her (cutscene 02c, S9), the floor sign from above,
        /// and the H5 camera that holds her with the hint card over it. To runs/stills/softlock/.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Softlock
        /// </summary>
        public static void Softlock()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/softlock");
            Directory.CreateDirectory(dir);
            GlorifiedBody.Interaction.HoldSoftlock soft = Object.FindFirstObjectByType<GlorifiedBody.Interaction.HoldSoftlock>(FindObjectsInactive.Include);
            GlorifiedBody.Rooms.Room room = Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == "H5");
            soft.transform.SetPositionAndRotation(soft.gurneySpot.position, soft.gurneySpot.rotation);
            GameObject her = GameObject.FindGameObjectsWithTag("Player").FirstOrDefault();
            if (her != null) her.transform.SetPositionAndRotation(soft.herSpot.position, soft.herSpot.rotation);
            // The glass door open, as at the restore (its leaf slides by its open offset).
            if (soft.door != null) soft.door.Open(true);
            foreach (GlorifiedBody.Story.FlagGate g in Object.FindObjectsByType<GlorifiedBody.Story.FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g.flag == soft.openFlag) foreach (Transform c in g.transform) c.gameObject.SetActive(true);  // the door open
                if (g.flag == soft.unlessFlag) foreach (Transform c in g.transform) c.gameObject.SetActive(false); // the tube pulled back
            }
            var near = new System.Collections.Generic.HashSet<string> { "H5" };
            if (room.neighbours != null) near.UnionWith(room.neighbours);
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                if (lr != null && !near.Contains(lr.id)) l.enabled = false;
            }
            Physics.SyncTransforms();
            int n = 0;
            FixedCamera best = null;
            float bestDot = -2f;
            foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.name))
            {
                Shot(Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView);
                n++;
                Vector3 to = (soft.herSpot.position + Vector3.up - fc.transform.position).normalized;
                float dot = Vector3.Dot(fc.transform.forward, to);
                if (dot > bestDot) { bestDot = dot; best = fc; }
            }
            Vector3 back = soft.herSpot.position - soft.herSpot.forward * 2.6f + Vector3.up * 1.1f;
            Shot(Path.Combine(dir, "s9_behind_her.png"), back, Quaternion.LookRotation(soft.herSpot.position + soft.herSpot.forward * 2f + Vector3.up * 0.4f - back), 55f);
            Transform sign = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sign_Gap");
            if (sign != null)
            {
                Vector3 eye = sign.position + Vector3.up * 1.6f + Vector3.right * 0.9f;
                Shot(Path.Combine(dir, "floor_sign.png"), eye, Quaternion.LookRotation(sign.position - eye), 50f);
                n++;
            }
            if (best != null)
            {
                GameObject card = GlorifiedBody.UI.SoftlockHintCard.Preview(GlorifiedBody.Interaction.HoldSoftlock.Lesson);
                Shot(Path.Combine(dir, best.name + "_card.png"), best.transform.position, best.transform.rotation, best.fieldOfView, 1280, 720, card.GetComponent<Canvas>());
                Object.DestroyImmediate(card);
                n++;
            }
            Debug.Log($"[Act1Stills] the softlock restore: {n + 1} stills in {dir}; her spot {soft.herSpot.position}, the gurney spot {soft.gurneySpot.position}");
        }

        /// <summary>
        /// The sinks of round 303 (G6, G15, G11): every camera of each room at 1920 x 1080, with Lucy (1.70 m) beside the first sink
        /// for the scale, and one close view of the first sink at eye height with its faucet running. Writes runs/stills/sinks/.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Sinks
        /// </summary>
        public static void Sinks()
        {
            string dir = Path.GetFullPath("runs/stills/sinks");
            Directory.CreateDirectory(dir);
            int n = 0;
            foreach (string id in new[] { "G6", "G15", "G11" })
            {
                EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
                GlorifiedBody.Rooms.Room room = Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);
                Transform sink = room.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sink_Unit" || t.name.StartsWith("Sink") && t.name.EndsWith("_Model")).OrderBy(t => t.name).FirstOrDefault();
                if (sink == null) { Debug.LogError($"[Act1Stills] {id}: no sink model"); continue; }
                Bounds sb = Act1Audit.Bounds(sink.gameObject);
                Vector3 face = sink.forward; face.y = 0f; face.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, face);
                float depth = Mathf.Abs(Vector3.Dot(sb.size, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z))));
                float width = Mathf.Abs(Vector3.Dot(sb.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
                Vector3 floor = new Vector3(sb.center.x, room.BaseY, sb.center.z);
                if (Vector3.Dot(new Vector3(room.Centre.x, room.BaseY, room.Centre.z) - floor, side) > 0f) side = -side; // she stands on the side toward the middle of the room
                foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player"))
                    p.transform.SetPositionAndRotation(floor + face * (depth * 0.5f + 0.35f) - side * (width * 0.5f + 0.3f), Quaternion.LookRotation(face));
                var near = new System.Collections.Generic.HashSet<string> { id };
                if (room.neighbours != null) near.UnionWith(room.neighbours);
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                    if (lr != null && !near.Contains(lr.id)) l.enabled = false;
                }
                foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.name))
                { Shot(Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 1920, 1080); n++; }
                foreach (GlorifiedBody.Interaction.Fixture f in room.GetComponentsInChildren<GlorifiedBody.Interaction.Fixture>(true))
                    if (f.kind == GlorifiedBody.Interaction.Fixture.Kind.Faucet && f.shown != null) f.shown.SetActive(true);
                Vector3 eye = floor + face * 1.5f + side * 0.4f + Vector3.up * 1.6f, at = floor + Vector3.up * 0.85f;
                Shot(Path.Combine(dir, id + "_close.png"), eye, Quaternion.LookRotation(at - eye), 50f, 1920, 1080);
                n++;
                Debug.Log($"[Act1Stills] {id}: {sink.name} {sb.size.x:0.00} x {sb.size.y:0.00} x {sb.size.z:0.00} m, its top {sb.max.y - room.BaseY:0.00} m over the floor".Replace(',', '.'));
            }
            Debug.Log($"[Act1Stills] the sinks: {n} stills in {dir}");
        }

        /// <summary>
        /// The lift car of G5 (2026-11-21: its walls close it from the west spoke to G13b): Lucy in the car, the cameras that see it
        /// (the car camera, the foyer's lift camera, the cell camera by the door, the low camera of G13b), and a view from over the car,
        /// each with the door shut and open. Writes runs/stills/lift/.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Lift
        /// </summary>
        public static void Lift()
        {
            string dir = Path.GetFullPath("runs/stills/lift");
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Transform car = GameObject.Find("Lift_Car_G5").transform;
            Transform door = Object.FindObjectsByType<GlorifiedBody.Story.FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(g => g.name == "Gate_Lift").transform;
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.transform.SetPositionAndRotation(car.position, car.rotation);
            var near = new System.Collections.Generic.HashSet<string> { "G5", "G13b" };
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                if (lr != null && !near.Contains(lr.id)) l.enabled = false;
            }
            int n = 0;
            foreach (bool open in new[] { false, true })
            {
                for (int i = 0; i < door.childCount; i++) door.GetChild(i).gameObject.SetActive(!open);
                string state = open ? "open" : "shut";
                foreach (string name in new[] { "Cam_G5_car", "Cam_G5_lift", "Cam_G5_11", "Cam_G13b_03" })
                {
                    GameObject cam = GameObject.Find(name);
                    if (cam == null) { Debug.LogWarning("[Act1Stills] no camera " + name); continue; }
                    FixedCamera fc = cam.GetComponent<FixedCamera>();
                    Shot(Path.Combine(dir, $"{name}_{state}.png"), cam.transform.position, cam.transform.rotation, fc.fieldOfView, 1920, 1080);
                    n++;
                }
                Vector3 over = car.position + new Vector3(2.5f, 4.2f, -2.5f);
                Shot(Path.Combine(dir, $"over_the_car_{state}.png"), over, Quaternion.LookRotation(car.position - over), 60f, 1920, 1080);
                n++;
            }
            Debug.Log($"[Act1Stills] the lift car: {n} stills in {dir}");
        }

        /// <summary>
        /// The T62 statues in the slice (CANON round 372): for each room that holds one (the giant Modesty and the four bases of G5, Tuccia
        /// in G4, Puritas in G12, the Veiled Christ in G3, Modesty in W16), every fixed camera of the room that sees the statue (its middle
        /// and its top in the frame, no solid on the line) to runs/stills/statues/, and the camera that shows it best (large, near the
        /// middle of the frame, the face to the lens; G5: the most bases first) at 1920 x 1080 to ~/MEGA/glorified/renders/game/act1_slice/r372_statues/. Lucy is hidden.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Statues
        /// </summary>
        public static void Statues()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/statues");
            string pick = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/r372_statues");
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(pick);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            var rooms = Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int n = 0;
            foreach ((string id, string statue) in new[] { ("G5", "Modesty_Statue"), ("G4", "Copy_Tuccia"), ("G12", "Copy_Puritas"), ("G3", "Copy_Veiled_Christ"), ("W16", "Copy_Modesty") })
            {
                if (!rooms.TryGetValue(id, out GlorifiedBody.Rooms.Room room)) { Debug.LogWarning("[Act1Stills] no room " + id); continue; }
                Transform target = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == statue);
                if (target == null) { Debug.LogWarning($"[Act1Stills] no {statue} in {id}"); continue; }
                Transform look = target.Find("Statue") ?? target; // a copy: its statue on the plinth
                Renderer[] rends = look.GetComponentsInChildren<Renderer>(true);
                Bounds b = rends[0].bounds;
                foreach (Renderer x in rends) b.Encapsulate(x.bounds);
                Transform[] bases = id == "G5" ? room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Plinth_Base_")).ToArray() : new Transform[0];
                // Only the lights of the room and its neighbours (as Room above).
                var near = new System.Collections.Generic.HashSet<string> { id };
                if (room.neighbours != null) near.UnionWith(room.neighbours);
                foreach (Light l in lights)
                {
                    GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                    l.enabled = lr == null || near.Contains(lr.id);
                }
                Physics.SyncTransforms();
                FixedCamera best = null;
                float bestScore = 0f;
                foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.name))
                {
                    Vector3 eye = fc.transform.position;
                    var cam = new GameObject("[Probe]").AddComponent<Camera>();
                    cam.transform.SetPositionAndRotation(eye, fc.transform.rotation);
                    cam.fieldOfView = fc.fieldOfView; cam.aspect = 16f / 9f;
                    bool Sees(Vector3 p, Transform own)
                    {
                        Vector3 v = cam.WorldToViewportPoint(p);
                        if (v.z <= 0.3f || v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f) return false;
                        foreach (RaycastHit h in Physics.RaycastAll(eye, (p - eye).normalized, Vector3.Distance(eye, p) - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                            if (own == null || !h.collider.transform.IsChildOf(own)) return false;
                        return true;
                    }
                    Vector3 mid = b.center, top = new Vector3(b.center.x, b.max.y - b.size.y * 0.1f, b.center.z);
                    bool seen = Sees(mid, target) && Sees(top, target);
                    int basesSeen = bases.Count(x => Sees(x.position + Vector3.up * 0.05f, null));
                    float size = b.size.magnitude / Mathf.Max(0.5f, Vector3.Distance(eye, b.center)) / Mathf.Tan(fc.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    Vector3 vp = cam.WorldToViewportPoint(b.center);
                    float centred = 1f - 0.8f * Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) * 2f; // 1 in the middle of the frame
                    Vector3 toEye = eye - b.center; toEye.y = 0f;
                    float facing = Mathf.Max(0f, Vector3.Dot(target.forward, toEye.normalized)); // 1 when the face looks at the lens
                    Object.DestroyImmediate(cam.gameObject);
                    Debug.Log($"[Act1Stills] {statue} from {fc.name}: seen {seen}, bases {basesSeen}, size {size:0.00}, centred {centred:0.00}, facing {facing:0.00}");
                    if (!seen) continue;
                    Shot(Path.Combine(dir, $"{id}_{fc.name}.png"), eye, fc.transform.rotation, fc.fieldOfView, 960, 540);
                    n++;
                    float score = size * Mathf.Max(0.1f, centred) * (0.4f + 0.6f * facing) + basesSeen * 10f;
                    if (score > bestScore) { bestScore = score; best = fc; }
                }
                if (best == null) { Debug.LogWarning($"[Act1Stills] no camera of {id} sees {statue}"); continue; }
                Shot(Path.Combine(pick, $"{id}_{statue}_{best.name}.png"), best.transform.position, best.transform.rotation, best.fieldOfView, 1920, 1080);
                Debug.Log($"[Act1Stills] {id}: {statue} from {best.name} (score {bestScore:0.00}), {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m at {b.center.ToString("F2")}, the root's turn {target.eulerAngles.y:0}");
            }
            // The solved puzzle, for the size ruling (round 186, OPEN): each copy on its base, facing out of the ring, from the camera of
            // the foyer that saw the most bases, and from the low north camera. Not saved.
            GlorifiedBody.Story.PlinthPuzzle puzzle = Object.FindFirstObjectByType<GlorifiedBody.Story.PlinthPuzzle>(FindObjectsInactive.Include);
            if (puzzle != null && rooms.TryGetValue("G5", out GlorifiedBody.Rooms.Room g5))
            {
                Vector3 c = g5.Centre;
                for (int i = 0; i < puzzle.copies.Length && i < puzzle.bases.Length; i++)
                {
                    Vector3 bp = puzzle.bases[i].position, outward = new Vector3(bp.x - c.x, 0f, bp.z - c.z).normalized;
                    puzzle.copies[i].SetPositionAndRotation(bp + Vector3.up * (puzzle.restHeight - 0.015f), Quaternion.LookRotation(outward));
                }
                var nearG5 = new System.Collections.Generic.HashSet<string> { "G5" };
                if (g5.neighbours != null) nearG5.UnionWith(g5.neighbours);
                foreach (Light l in lights)
                {
                    GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                    l.enabled = lr == null || nearG5.Contains(lr.id);
                }
                foreach (string name in new[] { "Cam_G5_add2", "Cam_G5_low_north", "Cam_G5_add0" })
                {
                    FixedCamera fc = g5.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault(x => x.name == name);
                    if (fc == null) continue;
                    Shot(Path.Combine(pick, $"G5_solved_{name}.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 1920, 1080);
                    n++;
                }
            }
            Debug.Log($"[Act1Stills] the statues: {n} stills in {dir}, the picks in {pick}");
        }

        /// <summary>
        /// The signs of T59 (rounds 344 to 348): for every sign of the level (SignWords), a close view straight at it (1280 x 720, the
        /// plate about 70 % of the frame) and the frame of the camera that shows it best (Act1Signs.Finish measured it; 1920 x 1080),
        /// with the lights of its room and the rooms next to it. Lucy is hidden. Writes runs/stills/signs/ and signs.tsv (the sign's box
        /// on the camera frame, for the sheet: tools/t59_signs_sheet.py).
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Signs; only some signs: -gbSigns Name1,Name2 (a small job).
        /// </summary>
        public static void Signs()
        {
            string only = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbSigns", "");
            var wanted = new System.Collections.Generic.HashSet<string>(only.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/signs");
            Directory.CreateDirectory(dir);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            var cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var tsv = new System.Text.StringBuilder("file\tsign\troom\tgroup\tplate\ttexture\tcamera\tcap_px\tx0\ty0\tx1\ty1\twords\n");
            int n = 0;
            var used = new System.Collections.Generic.HashSet<string>();
            foreach (GlorifiedBody.Rooms.SignWords sw in Object.FindObjectsByType<GlorifiedBody.Rooms.SignWords>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .OrderBy(x => x.GetComponentInParent<GlorifiedBody.Rooms.Room>(true)?.id).ThenBy(x => x.name))
            {
                if (wanted.Count > 0 && !wanted.Contains(sw.name)) continue;
                GlorifiedBody.Rooms.Room room = sw.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                string id = room != null ? room.id : "none";
                // A sign behind a story gate (the lockdown's SEALED) shows for the still.
                var shown = new System.Collections.Generic.List<GameObject>();
                for (Transform t = sw.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); shown.Add(t.gameObject); }
                foreach (TMPro.TMP_Text tmp in sw.GetComponentsInChildren<TMPro.TMP_Text>(true)) tmp.ForceMeshUpdate(true, true);
                var near = new System.Collections.Generic.HashSet<string> { id };
                if (room != null && room.neighbours != null) near.UnionWith(room.neighbours);
                foreach (Light l in lights)
                {
                    GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                    l.enabled = lr == null || near.Contains(lr.id);
                }
                string stem = $"{id}_{sw.name}";
                for (int k = 2; used.Contains(stem); k++) stem = $"{id}_{sw.name}_{k}";
                used.Add(stem);
                // The close view: straight on, from its front.
                Renderer[] rs = sw.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
                Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(sw.transform.position, Vector3.one * 0.3f);
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                Vector3 normal = -sw.transform.forward, up = sw.transform.up;
                Vector3 right = sw.transform.right;
                float w = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(right.x), Mathf.Abs(right.y), Mathf.Abs(right.z))));
                float h = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z))));
                const float fov = 40f;
                float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                float d = Mathf.Max(0.35f, Mathf.Max(w / (0.7f * 2f * tan * 16f / 9f), h / (0.7f * 2f * tan)));
                Vector3 eye = b.center + normal * d;
                Shot(Path.Combine(dir, stem + "_close.png"), eye, Quaternion.LookRotation(-normal, up), fov);
                n++;
                string camName = sw.bestCamera ?? "";
                string box = "\t\t\t";
                if (camName.Length > 0 && cams.TryGetValue(camName, out FixedCamera fc))
                {
                    Shot(Path.Combine(dir, stem + "_cam.png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 1920, 1080);
                    n++;
                    // The sign's box on that frame (pixels from the top left), from the corners of its bounds.
                    float ct = Mathf.Tan(fc.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    Quaternion inv = Quaternion.Inverse(fc.transform.rotation);
                    float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        Vector3 l = inv * (corner - fc.transform.position);
                        if (l.z <= 0.05f) continue;
                        float sx = (l.x / (l.z * ct * 16f / 9f) + 1f) * 0.5f * 1920f, sy = (1f - l.y / (l.z * ct)) * 0.5f * 1080f;
                        x0 = Mathf.Min(x0, sx); x1 = Mathf.Max(x1, sx); y0 = Mathf.Min(y0, sy); y1 = Mathf.Max(y1, sy);
                    }
                    box = string.Join("\t", new[] { x0, y0, x1, y1 }.Select(v => Mathf.Clamp(v, 0f, 1920f).ToString("0", System.Globalization.CultureInfo.InvariantCulture)));
                }
                tsv.Append(string.Join("\t", stem, sw.name, id, sw.group, sw.plate, sw.texture, camName, sw.capPixels.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), box,
                    sw.words.Replace("\n", " / ").Replace("\t", " "))).Append('\n');
                foreach (GameObject g in shown) g.SetActive(false);
            }
            File.WriteAllText(Path.Combine(dir, "signs.tsv"), tsv.ToString());
            Debug.Log($"[Act1Stills] the signs: {n} stills in {dir}");
        }

        /// <summary>
        /// The old and the new view of each camera a build pass moved or added (rows of the camera moves tsv, the format of
        /// devlog-notes/2026-11-21_r300_camera_moves.tsv): runs/stills/camera_moves/&lt;camera&gt;_old.png and _new.png (960 x 540), Lucy hidden.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.CameraMoves -gbMoves &lt;tsv file&gt;
        /// </summary>
        public static void CameraMoves()
        {
            string file = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbMoves", "");
            if (!File.Exists(file)) { Debug.LogError("[Act1Stills] no moves file: " + file); return; }
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/camera_moves");
            Directory.CreateDirectory(dir);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            int n = 0;
            foreach (string line in File.ReadAllLines(file))
            {
                string[] c = line.Split('\t');
                if (c.Length < 17 || c[0] == "camera") continue;
                float F(int i) => float.Parse(c[i], inv);
                Quaternion Q(int yaw, int pitch) => Quaternion.Euler(F(pitch), F(yaw), 0f);
                if (c[3].Length > 0) { Shot(Path.Combine(dir, c[0] + "_old.png"), new Vector3(F(3), F(4), F(5)), Q(6, 7), F(8), 960, 540); n++; }
                Shot(Path.Combine(dir, c[0] + "_new.png"), new Vector3(F(10), F(11), F(12)), Q(13, 14), F(15), 960, 540);
                n++;
            }
            Debug.Log($"[Act1Stills] camera moves: {n} stills in {dir}");
        }

        /// <summary>
        /// The frames of named cameras as they stand in Act1.unity (round 387: the rooms before and after a change), to
        /// runs/stills/cameras/&lt;camera&gt;.png (960 x 540), Lucy hidden. A name that ends in * takes every camera that starts so.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Cameras -gbCams Cam_W8_00,Cam_G2_*
        /// </summary>
        public static void Cameras()
        {
            string[] names = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbCams", "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/cameras");
            Directory.CreateDirectory(dir);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            int n = 0;
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                if (!names.Any(x => x.EndsWith("*") ? fc.name.StartsWith(x.TrimEnd('*')) : fc.name == x)) continue;
                System.Action undo = GameCull(fc);
                Shot(Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 960, 540);
                undo();
                n++;
            }
            Debug.Log($"[Act1Stills] cameras: {n} stills in {dir}");
        }

        /// <summary>
        /// The cull of the game for one fixed camera (2026-12-06: Bruno asked about a blue band over the G12 table; it was the G18 garden
        /// backdrop, which the game does not draw from G12). As RoomTracker.Cull: only the room of the camera and the rooms in its sees
        /// list (else its neighbours) are drawn, walls and things she rides stay; then its CameraSight hides more. Returns the undo.
        /// </summary>
        internal static System.Action GameCull(FixedCamera fc)
        {
            var changed = new System.Collections.Generic.List<(Renderer r, bool on, UnityEngine.Rendering.ShadowCastingMode mode)>();
            var lights = new System.Collections.Generic.List<Light>();
            GlorifiedBody.Rooms.Room own = fc.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
            if (own == null) return () => { };
            var shown = new System.Collections.Generic.HashSet<string> { own.id };
            if (fc.sees != null && fc.sees.Length > 0) shown.UnionWith(fc.sees);
            else if (own.neighbours != null) shown.UnionWith(own.neighbours);
            foreach (GlorifiedBody.Rooms.Room room in Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (shown.Contains(room.id)) continue;
                foreach (Light l in room.GetComponentsInChildren<Light>(true))
                    if (l.enabled) { Light x = l; x.enabled = false; lights.Add(x); }
                foreach (string part in new[] { "[Room]", "[Props]", "[Lights]" })
                {
                    Transform t = room.transform.Find(part);
                    if (t == null) continue;
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r.enabled || r.name.StartsWith("Wall_") || r.name.StartsWith("Lintel_")) continue;
                        if (r.GetComponentInParent<GlorifiedBody.Interaction.Rideable>(true) != null) continue;
                        changed.Add((r, r.enabled, r.shadowCastingMode));
                        r.enabled = false;
                    }
                }
            }
            CameraSight sight = fc.GetComponent<CameraSight>();
            if (sight != null)
            {
                foreach (Renderer r in sight.hidden) if (r != null && r.enabled) { changed.Add((r, true, r.shadowCastingMode)); r.enabled = false; }
                foreach (Renderer r in sight.shadowOnly)
                    if (r != null && r.enabled) { changed.Add((r, true, r.shadowCastingMode)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; }
            }
            return () => { foreach (Light l in lights) l.enabled = true; for (int i = changed.Count - 1; i >= 0; i--) { changed[i].r.enabled = changed[i].on; changed[i].r.shadowCastingMode = changed[i].mode; } };
        }

        public static void Room(string id, (string name, Vector3 eye, Vector3 at, float fov)[] free) => Room(id, free, false);

        public static void Room(string id, (string name, Vector3 eye, Vector3 at, float fov)[] free, bool lucyInRoom)
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath($"runs/stills/{id}");
            Directory.CreateDirectory(dir);
            GlorifiedBody.Rooms.Room room = Object.FindObjectsByType<GlorifiedBody.Rooms.Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player"))
            {
                if (lucyInRoom) p.transform.position = GlorifiedBody.Rooms.RaisedFloor.Lift(new Vector3(room.Centre.x, room.BaseY, room.Centre.z), 1 << LayerMask.NameToLayer("Default")); // on a raised floor (B1)
                else p.SetActive(false);
            }
            // What the camera sees in front of it (round 295: the B1 review): the first collider and renderer on its middle ray.
            foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true))
                if (Physics.Raycast(fc.transform.position, fc.transform.forward, out RaycastHit hit, 60f))
                    Debug.Log($"[Act1Stills] {fc.name}: the middle ray hits {hit.collider.name} at {hit.distance:0.0} m");
            if (lucyInRoom)
                foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).Take(1))
                {
                    var ray = new Ray(fc.transform.position, fc.transform.forward);
                    foreach (Renderer rr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(x => x.enabled && x.gameObject.activeInHierarchy)
                        .Select(x => (x, d: x.bounds.IntersectRay(ray, out float dd) ? dd : -1f)).Where(t => t.d >= 0f && t.d < 40f).OrderBy(t => t.d).Take(8).Select(t => t.x))
                        Debug.Log($"[Act1Stills] on the ray of {fc.name}: {rr.name} ({rr.GetType().Name}) {rr.sharedMaterial?.name} {rr.sharedMaterial?.shader?.name} shadows {rr.shadowCastingMode} layer {rr.renderingLayerMask}");
                }
            // Only the lights of the room and the rooms next to it (as Act1World.BakeProbes): a frame that sees the lamps of both floors breaks
            // URP's light clusters ("sub array range 0-31") and comes out black (round 321: three of the ten B1 stills).
            var near = new System.Collections.Generic.HashSet<string> { id };
            if (room.neighbours != null) near.UnionWith(room.neighbours);
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                GlorifiedBody.Rooms.Room lr = l.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                if (lr != null && !near.Contains(lr.id)) l.enabled = false;
            }
            int n = 0;
            foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.name))
            { Shot(Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView); n++; }
            foreach ((string name, Vector3 eye, Vector3 at, float fov) in free)
            { Shot(Path.Combine(dir, name + ".png"), eye, Quaternion.LookRotation(at - eye), fov); n++; }
            Debug.Log($"[Act1Stills] {id}: {n} stills in {dir}");
        }

        private static void Shot(string file, Vector3 at, Quaternion rot, float fov, int w = 1280, int h = 720, Canvas overlay = null)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = GlorifiedBody.Cameras.FixedCamera.NearClip; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            if (overlay != null)
            {
                // A screen-space card drawn by this camera (an overlay canvas does not reach a render texture).
                overlay.renderMode = RenderMode.ScreenSpaceCamera;
                overlay.worldCamera = cam;
                overlay.planeDistance = cam.nearClipPlane + 0.05f;
                Canvas.ForceUpdateCanvases();
            }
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
