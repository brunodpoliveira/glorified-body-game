#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The standing consoles of the gallery H7 and the tube control of the landing H6 (RULINGS rounds 569, 572 and 573; T51 round 15). Bruno (round 569): "i don't like the control
    /// room computer, it is too small and too sci-fi for my liking ... they have to imply the person uses them standing up"; his pick
    /// (round 572): "P113b". Each desk of the console row under the control window (the console P108b of round 293) becomes the stock
    /// standing_console (P113b: a 1970s cabinet, 1.03 m wide, 1.50 m deep, 1.85 m high, the keyboard ledge at 1.0 m, a plain dark
    /// screen, nothing glows), at the middle of the old desk, its back on the window wall, its front to the room. The six consoles
    /// keep the names Console_Row_Model, Console_Row_Model_1 to _5 (the bot shots and the hum read them).
    /// The cabinets are 1.5 m deep where the desks were 1 m: the box Console_Row (the collider and the NavMesh carve of the row) takes
    /// the new size, and the guard station, the guard and any figure that stood in the new footprint move out by the same step.
    /// In the build (Act1World, after Act1HoldFixes.World) and on the saved scenes (Act1 and the ward slice) with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1GalleryConsoles.Patch
    /// </summary>
    public static class Act1GalleryConsoles
    {
        public const string Thing = "standing_console", RowName = "Console_Row", ModelName = "Console_Row_Model";

        public static string Apply(Room h7)
        {
            if (h7 == null) return "no H7 here";
            Transform props = h7.transform.Find("[Props]");
            Transform box = props != null ? props.Find(RowName) : null;
            if (box == null) return "H7 has no console row";
            List<Transform> desks = props.Cast<Transform>().Where(t => t.name == ModelName || t.name.StartsWith(ModelName + "_")).OrderBy(t => t.position.x).ToList();
            if (desks.Count == 0) return "H7 has no console models";
            string source = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(desks[0].gameObject));
            if (source.Contains("/" + Thing + "/"))
            {
                Bounds done = Act1Audit.Bounds(desks[0].gameObject);
                foreach (Transform d in desks) done.Encapsulate(Act1Audit.Bounds(d.gameObject));
                return $"H7: {desks.Count} standing consoles already; {Tidy(h7, done)}";
            }

            Bounds oldRow = Act1Audit.Bounds(desks[0].gameObject);
            foreach (Transform d in desks) oldRow.Encapsulate(Act1Audit.Bounds(d.gameObject));
            var places = desks.Select(d => (name: d.name, x: Act1Audit.Bounds(d.gameObject).center.x)).ToList();
            float floorY = oldRow.min.y, back = oldRow.max.z;
            foreach (Transform d in desks) Object.DestroyImmediate(d.gameObject);

            var made = new List<GameObject>();
            foreach ((string name, float x) in places)
            {
                GameObject m = Act1Details.Stock(props.gameObject, Thing, name, new Vector3(x, floorY, back - 0.75f), Quaternion.Euler(0f, 180f, 0f), 0f);
                if (m == null) return "no prefab " + Thing;
                Bounds b = Act1Audit.Bounds(m);
                m.transform.position += Vector3.forward * (back - b.max.z);
                MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(m).volume = 0.35f;
                foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                made.Add(m);
            }
            Bounds row = Act1Audit.Bounds(made[0]);
            foreach (GameObject m in made) row.Encapsulate(Act1Audit.Bounds(m));

            // The row's box: its collider and its carve take the new row.
            Vector3 ls = box.lossyScale;
            Vector3 localSize = new Vector3(row.size.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), row.size.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), row.size.z / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
            if (box.GetComponent<BoxCollider>() is BoxCollider col)
            {
                col.center = box.InverseTransformPoint(row.center);
                col.size = localSize;
                EditorUtility.SetDirty(col);
            }
            if (box.GetComponent<NavMeshObstacle>() is NavMeshObstacle ob)
            {
                ob.center = box.InverseTransformPoint(row.center);
                ob.size = localSize;
                EditorUtility.SetDirty(ob);
            }

            // The guard station and the guard keep their step back from the row; a figure in the new footprint stands in front of it.
            float step = row.min.z - oldRow.min.z;
            var moved = new List<string>();
            Transform station = props.Find("Look_Guard_Station");
            if (station != null) { station.position += Vector3.forward * step; moved.Add(station.name); }
            Bounds foot = row;
            foot.Expand(new Vector3(0.6f, 0f, 0.6f));
            foreach (EnemySpawn s in h7.GetComponentsInChildren<EnemySpawn>(true))
            {
                Vector3 p = s.transform.position;
                if (s.name == "Guard_H7") s.transform.position = p + Vector3.forward * step;
                else if (p.x > foot.min.x && p.x < foot.max.x && p.z > foot.min.z) s.transform.position = new Vector3(p.x, p.y, row.min.z - 0.4f);
                else continue;
                EditorUtility.SetDirty(s.transform);
                moved.Add(s.name);
            }
            Act1PlayFixes.Unhide(made.SelectMany(m => m.GetComponentsInChildren<Renderer>(true)));
            return $"H7: {made.Count} standing consoles P113b, the row {row.size.x:0.00} x {row.size.y:0.00} x {row.size.z:0.00} m (was {oldRow.size.z:0.00} m deep), moved {step:0.00} m: {string.Join(", ", moved)}; {Tidy(h7, row)}";
        }

        /// <summary>The east camera of H7 (Cam_H7_02): the tall row filled 21 % of its old frame from (5.33, 2.35, 23.53) (the frame rule,
        /// 15 %), and from the south no pose saw the pocket at the east end of the row. It moves to the north-east corner over the window
        /// wall, under the ceiling, and looks south-west (yaw 223: she keeps her screen direction as she walks east from Cam_H7_01). A
        /// search of the poses round it (2026-12-05, the coverage rule's own floor points, box and face floors): its lens is clear, 12 %
        /// of the frame, every floor point of its zone in view.</summary>
        public static readonly Vector3 EastCamAt = new Vector3(EastCamX, EastCamY, EastCamZ);
        public const float EastCamX = 13.0f, EastCamY = 2.9f, EastCamZ = 28.3f, EastCamPitch = 38f, EastCamYaw = 223f;

        /// <summary>After the row: a crate in its new footprint stands in front of it, and the east camera takes its new pose.</summary>
        private static string Tidy(Room h7, Bounds row)
        {
            var moved = new List<string>();
            foreach (Transform t in h7.transform.Cast<Transform>().Where(t => t.name.StartsWith("Crate_H7_")).ToList())
            {
                Bounds cb = Act1Audit.Bounds(t.gameObject);
                if (cb.max.z <= row.min.z - 0.05f || cb.center.x < row.min.x - 0.3f || cb.center.x > row.max.x + 0.3f) continue;
                t.position += Vector3.forward * (row.min.z - 0.3f - cb.max.z);
                EditorUtility.SetDirty(t);
                moved.Add(t.name);
            }
            GlorifiedBody.Cameras.FixedCamera cam = h7.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>(true).FirstOrDefault(c => c.name == "Cam_H7_02");
            if (cam != null)
            {
                cam.transform.SetPositionAndRotation(h7.transform.position + EastCamAt, Quaternion.Euler(EastCamPitch, EastCamYaw, 0f));
                EditorUtility.SetDirty(cam.transform);
            }
            return $"crates out of the row: {(moved.Count > 0 ? string.Join(", ", moved) : "none")}; Cam_H7_02 at {EastCamAt}, pitch {EastCamPitch}, yaw {EastCamYaw}";
        }

        // ── The tube control of the landing H6 (RULINGS round 573, Bruno: "Yes, use P113b") ──

        public const string TubeName = "Tube_Console_P113b";
        /// <summary>The guard's desk of H6: the middle of its new place on the east wall, from the south wall (m).</summary>
        public const float DeskFromSouth = 1.6f;

        /// <summary>
        /// The tube control of H6 becomes the standing console P113b in place of the grey box H6_console of round 399. The landing is
        /// 4 m wide: on the east wall the 1.5 m deep cabinet filled 19 % of the frame of Cam_H6_00 and hid the floor at the tube door
        /// (the frame rule, the coverage rule). It stands in the north-west corner, its back to the north wall, its front to the landing
        /// and to the camera. The EXTEND button (the FlagSwitch Extend_Button of round 290, its bezel, its lit cap) moves onto the keyboard
        /// ledge at her right hand, its label EXTEND flat on the ledge in front of it; the built panel of the old box goes. The round-290 sign TUBE
        /// CONTROL goes on the north wall beside the console, at its old height. The checkpoint after EXTEND moves with the button (she stands in it as she
        /// presses it). The guard's desk of round 399 moves to the east wall (round 574). The box Tube_Console (the collider) takes the
        /// console's place and size and carves the NavMesh.
        /// </summary>
        public static string Tube(Room h6)
        {
            if (h6 == null) return "no H6 here";
            Transform props = h6.transform.Find("[Props]");
            Transform box = props != null ? props.Find("Tube_Console") : null, button = props != null ? props.Find("Extend_Button") : null;
            if (box == null || button == null) return "H6 has no tube console or no EXTEND button";
            Transform old = props.Find(TubeName), plain = props.Find("H6_console");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (plain != null) plain.gameObject.SetActive(false);
            Transform panel = props.Find("Console_Panel");
            if (panel != null)
                foreach (Transform t in panel.Cast<Transform>())
                    if (t.name != "Button_Bezel" && t.name != "Button_Cap") t.gameObject.SetActive(false);

            // The corner: the faces of the west and north walls (rays from the middle of the room).
            float floorY = h6.BaseY;
            Vector3 o = h6.transform.position;
            Vector3 mid = o + new Vector3((h6.rect.x + h6.rect.z) * 0.5f, 1.5f, (h6.rect.y + h6.rect.w) * 0.5f);
            int solid = 1 << LayerMask.NameToLayer("Default");
            Physics.SyncTransforms();
            float westX = o.x + h6.rect.x + 0.15f, northZ = o.z + h6.rect.w - 0.15f;
            Vector3 nearCorner = new Vector3(westX + 1.0f, mid.y, northZ - 1.0f);
            // The rays see only the room's walls: the props (the console of an earlier patch, the desk) are not walls.
            Transform things = h6.transform.Find("[Props]"), tale = h6.transform.Find("[Story]");
            bool Wall(Vector3 from, Vector3 dir, out RaycastHit hit)
            {
                foreach (RaycastHit h in Physics.RaycastAll(from, dir, 3f, solid, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                    if ((things == null || !h.collider.transform.IsChildOf(things)) && (tale == null || !h.collider.transform.IsChildOf(tale))) { hit = h; return true; }
                hit = default;
                return false;
            }
            if (Wall(nearCorner, Vector3.left, out RaycastHit hw)) westX = hw.point.x;
            if (Wall(nearCorner, Vector3.forward, out RaycastHit hn)) northZ = hn.point.z;
            GameObject m = Act1Details.Stock(props.gameObject, Thing, TubeName, new Vector3(westX + 0.6f, floorY, northZ - 0.8f), Quaternion.Euler(0f, 180f, 0f), 0f);
            if (m == null) return "no prefab " + Thing;
            Bounds b = Act1Audit.Bounds(m);
            m.transform.position += new Vector3(westX + 0.02f - b.min.x, 0f, northZ - 0.02f - b.max.z);
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            b = Act1Audit.Bounds(m);

            // In the console's frame: f its front (out to the landing), across to her right as she faces it.
            Vector3 f = m.transform.forward, right = Vector3.Cross(Vector3.up, -f);
            float D(Vector3 w) => Vector3.Dot(w - b.center, f);
            float frontD = -999f;
            var verts = new List<Vector3>();
            foreach (MeshFilter mf in m.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) foreach (Vector3 v in mf.sharedMesh.vertices) verts.Add(mf.transform.TransformPoint(v));
            foreach (Vector3 w in verts) frontD = Mathf.Max(frontD, D(w));
            // The ledge: the top of the mesh in the front 12 cm (under 1.4 m); the panel over it: the most forward mesh 15 to 35 cm higher.
            float ledge = floorY + 1.0f, panelD = frontD - 0.3f;
            bool anyLedge = false, anyPanel = false;
            foreach (Vector3 w in verts)
                if (D(w) > frontD - 0.12f && w.y < floorY + 1.4f && (!anyLedge || w.y > ledge)) { ledge = w.y; anyLedge = true; }
            foreach (Vector3 w in verts)
                if (w.y > ledge + 0.15f && w.y < ledge + 0.35f && (!anyPanel || D(w) > panelD)) { panelD = D(w); anyPanel = true; }

            // The button on the ledge at her right hand, its cap up; its label EXTEND flat on the ledge in front of it, read from above.
            Vector3 front = new Vector3(b.center.x, 0f, b.center.z) + f * (frontD - 0.16f);
            Vector3 at = front + right * (b.extents.x > b.extents.z ? b.extents.x : b.extents.z) * 0.55f + Vector3.up * (ledge + 0.012f);
            button.position = at;
            EditorUtility.SetDirty(button);
            Transform bezel = panel != null ? panel.Find("Button_Bezel") : null, cap = panel != null ? panel.Find("Button_Cap") : null;
            if (bezel != null) { bezel.SetPositionAndRotation(at, Quaternion.identity); bezel.localScale = new Vector3(0.16f, 0.008f, 0.16f); }
            if (cap != null) { cap.SetPositionAndRotation(at + Vector3.up * 0.016f, Quaternion.identity); cap.localScale = new Vector3(0.11f, 0.016f, 0.11f); }
            Transform glow = button.Find("Button_Light");
            if (glow != null) glow.position = at + Vector3.up * 0.15f;
            Transform label = props.Find("Sign_Extend");
            if (label != null)
                label.SetPositionAndRotation(new Vector3(at.x, ledge + 0.004f, at.z) + f * 0.12f, Quaternion.LookRotation(Vector3.down, -f));

            // The sign TUBE CONTROL on the north wall beside the console (east of it), at its height of round 290, its words to the landing:
            // over the console it was out of the camera's frame.
            Transform sign = h6.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sign_Tube_Control");
            string signNote = "no sign";
            if (sign != null)
            {
                sign.SetPositionAndRotation(new Vector3(b.max.x + 0.6f, floorY + 1.75f, northZ - 0.1f), Quaternion.LookRotation(Vector3.forward)); // in front of the wall panels of round 399
                EditorUtility.SetDirty(sign);
                signNote = $"the sign TUBE CONTROL on the north wall beside it at {sign.position.y - floorY:0.00} m";
            }

            // The checkpoint after EXTEND: round her place at the button (she stands 0.6 m in front of it), facing the tube door (east).
            Transform point = h6.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Checkpoint_H6_Extend");
            if (point != null)
            {
                Vector3 stand = new Vector3(at.x, floorY, at.z) + f * 0.6f;
                point.position = new Vector3(stand.x + 0.2f, floorY, stand.z - 0.2f);
                EditorUtility.SetDirty(point);
            }

            // The guard's desk (round 399, item 6) stood against the console in the corner (Bruno, round 574: "move either console,
            // they're too tightly together"). It goes to the east wall, south of the tube door, its screen to the landing: 1 m and more
            // from the console, out of the way from H7 to the tube (the straight walk line passes 0.7 m west of it).
            string deskNote = "no guard desk";
            Transform desk = props.Find("Guard_Station_Model");
            if (desk != null)
            {
                float eastX = o.x + h6.rect.z - 0.15f;
                Vector3 fromMid = new Vector3(mid.x, mid.y, o.z + h6.rect.y + 1.2f);
                if (Wall(fromMid, Vector3.right, out RaycastHit he)) eastX = he.point.x;
                desk.rotation = Quaternion.Euler(0f, 270f, 0f);
                Bounds db = Act1Audit.Bounds(desk.gameObject);
                desk.position += new Vector3(eastX - 0.02f - db.max.x, 0f, o.z + h6.rect.y + DeskFromSouth - db.center.z);
                EditorUtility.SetDirty(desk);
                db = Act1Audit.Bounds(desk.gameObject);
                float gap = Mathf.Max(b.min.x - db.max.x, db.min.x - b.max.x, b.min.z - db.max.z, db.min.z - b.max.z);
                deskNote = $"the guard desk on the east wall at z {db.center.z:0.00}, {gap:0.00} m from the console";
            }

            // The hidden rack model of round 287 (its hum) goes with the console, its colliders off.
            Transform rack = props.Find("Tube_Console_Model");
            if (rack != null)
            {
                rack.position = new Vector3(b.center.x, rack.position.y, b.center.z);
                foreach (Collider c in rack.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                EditorUtility.SetDirty(rack);
            }

            // The box: its collider takes the console, and it carves (the old box was baked in at the east wall).
            box.position = new Vector3(b.center.x, box.position.y, b.center.z);
            Vector3 ls = box.lossyScale;
            Vector3 localSize = new Vector3(b.size.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), b.size.z / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
            if (box.GetComponent<BoxCollider>() is BoxCollider col)
            {
                col.center = box.InverseTransformPoint(b.center);
                col.size = localSize;
                EditorUtility.SetDirty(col);
            }
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(box.gameObject).ignoreFromBuild = true;
            NavMeshObstacle ob = MenuLoopSetup.EnsureComponent<NavMeshObstacle>(box.gameObject);
            ob.shape = NavMeshObstacleShape.Box;
            ob.center = box.InverseTransformPoint(b.center);
            ob.size = localSize;
            ob.carving = true;
            EditorUtility.SetDirty(ob);
            // Each moved thing comes out of the cameras' baked sight lists: the old bake hid the sign from Cam_H6_00 on its old wall.
            var moved = new List<Renderer>(m.GetComponentsInChildren<Renderer>(true));
            foreach (Transform t in new[] { sign, label, desk, bezel, cap, button })
                if (t != null) moved.AddRange(t.GetComponentsInChildren<Renderer>(true));
            Act1PlayFixes.Unhide(moved);
            return $"H6: the tube control P113b in the north-west corner, {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m; the ledge at {ledge - floorY:0.00} m, EXTEND on it at {at}; {signNote}; the checkpoint at {(point != null ? point.position.ToString() : "-")}; {deskNote}";
        }

        /// <summary>
        /// Two more cameras for the coverage rule (Act1Tests, every floor point in its camera's frame), from a search of the poses round
        /// each (2026-12-05): Cam_H6_exit0 lost two points where the old box stood at the east wall (0.5 m north, the same look), and
        /// Cam_W14_00 missed two points at the south-west corner of the day room before this work (0.3 m higher, 8 degrees steeper,
        /// a wider lens; its yaw stays, so no cut changes her screen direction).
        /// </summary>
        public static readonly (string name, Vector3 at, float pitch, float yaw, float fov)[] CoverageCameras =
        {
            ("Cam_H6_exit0", new Vector3(-11.10f, 2.60f, 33.40f), 35f, 144f, 62f),
            ("Cam_W14_00", new Vector3(-11.75f, 3.70f, 10.03f), 60f, 0f, 92f),
            ("Cam_H7_add0", new Vector3(-9.80f, 2.75f, 23.70f), 32f, 347f, 54f), // round 575: the new bays filled 21 % of its old frame; 8 degrees to the north, a 54 degree lens (12 %)
        };

        public static string Coverage(IEnumerable<GlorifiedBody.Cameras.FixedCamera> cameras)
        {
            var done = new List<string>();
            foreach (GlorifiedBody.Cameras.FixedCamera cam in cameras)
            {
                int k = System.Array.FindIndex(CoverageCameras, c => c.name == cam.name);
                if (k < 0) continue;
                var c = CoverageCameras[k];
                cam.transform.SetPositionAndRotation(c.at, Quaternion.Euler(c.pitch, c.yaw, 0f));
                cam.fieldOfView = c.fov;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(cam.transform);
                done.Add(cam.name);
            }
            return "coverage cameras: " + (done.Count > 0 ? string.Join(", ", done) : "none");
        }

        /// <summary>The build (Act1World.Build, after Act1HoldFixes.World, before the flight of H7).</summary>
        public static void World(GameObject world)
        {
            Debug.Log("[Act1GalleryConsoles] " + Apply(world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == "H7")));
            Debug.Log("[Act1GalleryConsoles] " + Act1ControlRoomDressing.Dress(world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == "H7")));
            Debug.Log("[Act1GalleryConsoles] " + Tube(world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == "H6")));
            Debug.Log("[Act1GalleryConsoles] " + Coverage(world.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>(true)));
        }

        /// <summary>The saved scenes (Act1, then the ward slice), no rebuild, then the NavMesh of each again. The flight of H7 again, for its runners.</summary>
        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room h7 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "H7");
                Debug.Log($"[Act1GalleryConsoles] {scene.name}: {Apply(h7)}");
                Debug.Log($"[Act1GalleryConsoles] {scene.name}: {Act1ControlRoomDressing.Dress(h7)}"); // round 575
                Debug.Log($"[Act1GalleryConsoles] {scene.name}: {Tube(Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "H6"))}");
                Debug.Log($"[Act1GalleryConsoles] {scene.name}: {Coverage(Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))}");
                // The runners of the flight stand in front of the new consoles (Act1GalleryFlight.Runners).
                Debug.Log($"[Act1GalleryConsoles] {scene.name}: {Act1GalleryFlight.Apply(Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))}");
                // The NavMesh again: the guard desk of H6 moved, the console boxes of H6 and H7 changed.
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
                if (navRoot != null)
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, path == Act1World.ScenePath ? Act1World.NavPath : Act1World.WardNavPath);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
#endif
