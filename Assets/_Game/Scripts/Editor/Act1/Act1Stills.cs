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
