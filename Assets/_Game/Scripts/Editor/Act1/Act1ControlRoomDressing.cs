#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The control room of the gallery H7, lived in (RULINGS round 575, Bruno on the still h7_1_before_game: "add more control room
    /// bays on this section of the wall and add more grebles to make the control room feel more lived in").
    /// 1. Three more bays of the standing console P113b on the dark north wall west of the console row, between the doorway from H6
    ///    and the greeble wall of round 293: their backs on the wall, their fronts to the room, at the pitch of a bank of bays (1.15 m). One box
    ///    (Console_Bays) is their collider and their NavMesh carve, so no floor point stands in a gap between two cabinets.
    /// 2. The greeble kit of round 293 on the south wall, which the cameras of the room look at: three panels (P109b) and three
    ///    junction boxes (P109f) under the gallery glass and on the solid wall, two fan units (P109d) high on the solid wall. The wall
    ///    panel P109c (2.4 m) and the duct P109e are on the north wall already; the block P109a stays out (it filled the frame of Cam_H7_02).
    /// 3. The night shift's things on the consoles: mugs and clipboards on the ledges, binders (the stock folders stood up) and desk phones on the tops,
    ///    and two office chairs pushed back from the consoles. Clean, nothing glows (rounds 452 and 293). The chairs are movers (round 399:
///    the chairs of every room move; Bruno, 2026-12-12: "movable chairs"), small, so they make no hole in the NavMesh (NavMovers).
    /// The flight to H8 (the west end of the row to the fire door at x 4) and the fight in the middle of the room keep their floor:
    /// nothing new stands south of z 26.3 but the chairs and the wall things.
    /// Called by Act1GalleryConsoles (World and Patch) after the row.
    /// </summary>
    public static class Act1ControlRoomDressing
    {
        public const string GroupName = "Control_Room_Dressing", BayName = "Console_Bay_Model", BayBox = "Console_Bays";
        /// <summary>The middles of the three new bays in x (world metres; H7's frame is the world frame).</summary>
        public static readonly float[] BayX = { -8.35f, -7.2f, -6.05f };
        /// <summary>The east end of the plinth east of the bays: the face of the greeble wall of round 293.</summary>
        public const float BoxEastX = -3.55f;
        public const string PlinthName = "Bay_Plinth";

        public static string Dress(Room h7)
        {
            if (h7 == null) return "no H7 here";
            Transform props = h7.transform.Find("[Props]");
            if (props == null) return "H7 has no props";
            Vector3 o = h7.transform.position;
            float floorY = o.y, north = o.z + h7.rect.w - DemoRoom.Wall * 0.5f, south = o.z + h7.rect.y + DemoRoom.Wall * 0.5f, east = o.x + h7.rect.z - DemoRoom.Wall * 0.5f;
            for (Transform t = props.Find(GroupName); t != null; t = props.Find(GroupName)) Object.DestroyImmediate(t.gameObject);
            foreach (Transform t in props.Cast<Transform>().Where(t => t.name == BayBox || t.name == PlinthName || t.name.StartsWith(BayName)).ToList()) Object.DestroyImmediate(t.gameObject);
            var made = new List<GameObject>();

            // 1. The bays: the same model, turn and depth as the row (backs 0.1 m off the wall face, as the row stands).
            List<Transform> row = props.Cast<Transform>().Where(t => t.name.StartsWith(Act1GalleryConsoles.ModelName)).OrderBy(t => t.position.x).ToList();
            float back = row.Count > 0 ? Act1Audit.Bounds(row[0].gameObject).max.z : north - 0.1f;
            var bays = new List<GameObject>();
            for (int i = 0; i < BayX.Length; i++)
            {
                GameObject m = Act1Details.Stock(props.gameObject, Act1GalleryConsoles.Thing, i == 0 ? BayName : BayName + "_" + i, new Vector3(o.x + BayX[i], floorY, back - 0.75f), Quaternion.Euler(0f, 180f, 0f), 0f);
                if (m == null) return "no prefab " + Act1GalleryConsoles.Thing;
                Bounds b = Act1Audit.Bounds(m);
                m.transform.position += Vector3.forward * (back - b.max.z);
                foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                bays.Add(m);
            }
            made.AddRange(bays);
            Bounds bank = Act1Audit.Bounds(bays[0]);
            foreach (GameObject m in bays) bank.Encapsulate(Act1Audit.Bounds(m));
            Solid(props, BayBox, bank, true);
            // East of the bank, to the greeble wall: a low plinth for the next bay (the cable plinth of a control room). From Cam_H7_00 the
            // bank hid the floor of that alcove (the coverage rule); a fourth bay there, under Cam_H7_01, filled 33 % of its frame.
            Plinth(props, bank.max.x + 0.05f, o.x + BoxEastX, bank.min.z + 0.1f, back + 0.08f, floorY);
            Transform jb = props.Find("Look_Junction_Box");
            if (jb != null)
            {
                Bounds jbb = Act1Audit.Bounds(jb.gameObject);
                jb.position += Vector3.right * (bank.max.x + 0.16f - jbb.min.x); // out of the last bay's side
                EditorUtility.SetDirty(jb);
            }

            var group = new GameObject(GroupName);
            group.transform.SetParent(props, false);
            made.Add(group);

            // 2. The greebles on the south wall (each with its back on the wall face, its front to the room).
            int greebles = 0;
            GameObject Wall(string thing, string name, float x, float y, float yawOffset = 0f)
            {
                GameObject g = Act1Details.Stock(group, thing, name, new Vector3(o.x + x, floorY + y, south + 0.3f), Quaternion.Euler(0f, yawOffset, 0f), 0f);
                if (g == null) return null;
                Bounds b = Act1Audit.Bounds(g);
                g.transform.position += Vector3.forward * (south + 0.01f - b.min.z);
                greebles++;
                return g;
            }
            // The south wall is the gallery's glass from 1.40 to 2.80 m (x -11.85 to 1.00 and 7.00 to 13.85): under the glass go the
            // low things, on the two solid stretches (x 1.00 to 3.20 and 4.80 to 7.00, the fire door between) the tall ones.
            Wall("greeble_panel", "Look_Greeble_Panel_S", 2.1f, 0.9f);
            Wall("greeble_ac", "Look_Greeble_Fan_S", 2.1f, 2.25f);
            Wall("greeble_ac", "Look_Greeble_Fan_S2", 6.1f, 2.25f);
            Wall("junction_box", "Look_Junction_Box_S", 6.3f, 0.95f);
            Wall("greeble_panel", "Look_Greeble_Panel_S2", -7.9f, 0.2f);
            Wall("junction_box", "Look_Junction_Box_S2", -2.6f, 0.45f);
            Wall("greeble_panel", "Look_Greeble_Panel_S3", 9.0f, 0.2f);
            Wall("junction_box", "Look_Junction_Box_S3", 10.6f, 0.45f);
            // P109a, the block of panels 1 m deep, stays out (as in round 293): in the south-east corner it filled 26 % of the frame of
            // Cam_H7_02 (the frame rule, 15 %).

            // 3. The night shift's things on the consoles (the bays and the row, west to east).
            var consoles = bays.Concat(row.Select(t => t.gameObject)).OrderBy(c => c.transform.position.x).ToList();
            int things = 0;
            GameObject On(GameObject console, string thing, string name, Vector3 at, float yaw)
            {
                GameObject g = Act1Details.Stock(group, thing, name, at, Quaternion.Euler(0f, yaw, 0f), 0f);
                if (g != null) things++;
                return g;
            }
            for (int i = 0; i < consoles.Count; i++)
            {
                GameObject c = consoles[i];
                Bounds b = Act1Audit.Bounds(c);
                List<Vector3> verts = Verts(c);
                float ledgeZ = b.min.z + 0.07f, topZ = b.center.z + 0.25f;
                float side = (i % 2 == 0 ? -1f : 1f) * 0.36f;
                string k = i.ToString();
                // A mug on the ledge (every console but two).
                if (i % 4 != 3)
                {
                    float x = b.center.x + side;
                    On(c, "coffee_mug", "Look_Mug_" + k, new Vector3(x, Surface(verts, x, ledgeZ, floorY + 1.4f, b.min.y + 1.0f), ledgeZ), 40f * i);
                }
                // On the top: a stack of folders, a clipboard, or a desk phone.
                float tx = b.center.x - side * 0.6f, ty = Surface(verts, tx, topZ, floorY + 2.5f, b.max.y);
                switch (i % 3)
                {
                    case 0:
                        // Binders: the folders of the stock kit stood up in a row on the top, their spines to the room.
                        int count = 3 + i % 2;
                        for (int f = 0; f < count; f++)
                        {
                            float bx = tx - 0.06f * count * 0.5f + 0.06f * f, bz = b.center.z + 0.05f;
                            GameObject binder = Upright(group, $"Look_Binder_{k}_{f}", new Vector3(bx, Surface(verts, bx, bz, floorY + 2.5f, b.max.y), bz), 4f * ((f * 7 + i) % 3 - 1));
                            if (binder != null) things++;
                        }
                        break;
                    case 1:
                        // A clipboard on the ledge, on the other side of the keyboard from the mug.
                        float cx = b.center.x - side;
                        On(c, "clipboard", "Look_Clipboard_" + k, new Vector3(cx, Surface(verts, cx, ledgeZ + 0.02f, floorY + 1.4f, b.min.y + 1.0f), ledgeZ + 0.02f), 8f * (i % 3) - 6f);
                        break;
                    default:
                        On(c, "desk_phone", "Look_Desk_Phone_" + k, new Vector3(tx, ty, topZ), 180f + 12f * i);
                        break;
                }
            }

            // Two office chairs pushed back from the consoles, turned as their users left them: movers mk_orzabal lifts (ChairsMove).
            int chairs = 0;
            GameObject Named(string n) => consoles.FirstOrDefault(c => c.name == n);
            foreach ((GameObject c, float dx, float dz, float yaw) in new[] { (Named(BayName + "_1"), 0.3f, -1.05f, 205f), (Named(Act1GalleryConsoles.ModelName + "_4"), -0.25f, -1.1f, 160f) })
            {
                if (c == null) continue;
                Bounds b = Act1Audit.Bounds(c);
                GameObject chair = On(c, "office_chair", "Look_Office_Chair_" + chairs, new Vector3(b.center.x + dx, floorY, b.min.z + dz), yaw);
                if (chair == null) continue;
                Mover(group.transform, chair);
                chairs++;
            }
            things -= chairs;

            foreach (GameObject g in made)
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
                    if (r.GetComponent<MeshFilter>() != null && r.bounds.size.y < 0.4f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Act1PlayFixes.Unhide(made.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)));
            return $"H7 lived in: {bays.Count} more bays P113b at x {bank.min.x:0.00} to {bank.max.x:0.00}; {greebles} greebles P109b, P109d, P109f on the south wall; {things} things on the consoles; {chairs} chairs pushed back";
        }

        /// <summary>
        /// The office chairs of H7 on a saved scene become movers (Bruno, 2026-12-12: the "movable chairs" of the gallery cut holes in the NavMesh).
        /// Each had a static box with a carve (Solid_Office_Chair_n) and a collider of its own in the bake. Now each is one root
        /// (Office_Chair_n) with the model under it, one box, a body, the lock point and the save (Act1Finish.Dynamic). Returns the number made.
        /// </summary>
        public static int ChairsMove(GameObject world)
        {
            int n = 0;
            foreach (Room h7 in world.GetComponentsInChildren<Room>(true).Where(r => r.id == "H7"))
            {
                Transform group = h7.transform.Find("[Props]/" + GroupName);
                if (group == null) continue;
                foreach (Transform model in group.Cast<Transform>().Where(t => t.name.StartsWith("Look_Office_Chair_")).ToList())
                {
                    Transform solid = group.Find(model.name.Replace("Look_", "Solid_"));
                    if (solid != null) Object.DestroyImmediate(solid.gameObject);
                    Mover(group, model.gameObject);
                    n++;
                }
            }
            Debug.Log($"[Act1ControlRoomDressing] {n} office chairs of H7 made movers");
            return n;
        }

        /// <summary>A chair model under its own mover root (Office_Chair_n), at the middle of what it shows.</summary>
        private static GameObject Mover(Transform group, GameObject model)
        {
            Bounds b = Act1Audit.Bounds(model);
            var root = new GameObject(model.name.Replace("Look_", ""));
            root.transform.SetParent(group, false);
            root.transform.position = b.center;
            model.transform.SetParent(root.transform, true);
            Act1Finish.Dynamic(root, b.size, 6f);
            EditorUtility.SetDirty(root);
            return root;
        }

        /// <summary>The stock folder (it lies flat) stood up on its long edge, its thin side along x: a binder on a shelf or a top.</summary>
        private static GameObject Upright(GameObject group, string name, Vector3 foot, float lean)
        {
            foreach (Vector3 e in new[] { new Vector3(0f, 0f, 90f), new Vector3(90f, 0f, 0f), new Vector3(90f, 90f, 0f), new Vector3(0f, 90f, 90f), new Vector3(90f, 0f, 90f) })
            {
                GameObject g = Act1Details.Stock(group, "folder", name, foot, Quaternion.Euler(e.x, e.y, e.z + lean), 0f);
                if (g == null) return null;
                Bounds b = Act1Audit.Bounds(g);
                if (b.size.x < 0.06f && b.size.y > 0.2f)
                {
                    // A binder is thicker than a folder: a holder with no turn widens it in x (its spine 5 cm).
                    var holder = new GameObject(name);
                    holder.transform.SetParent(group.transform, false);
                    holder.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                    g.transform.SetParent(holder.transform, true);
                    float k = Mathf.Clamp(0.05f / Mathf.Max(0.005f, b.size.x), 1f, 4f);
                    holder.transform.localScale = new Vector3(k, 1f, 1f);
                    return holder;
                }
                Object.DestroyImmediate(g);
            }
            return null;
        }

        /// <summary>A low painted-steel plinth on the floor (0.22 m, a kick strip of the console colour), solid, carved.</summary>
        private static void Plinth(Transform props, float x0, float x1, float z0, float z1, float floorY)
        {
            if (x1 - x0 < 0.2f) return;
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = PlinthName;
            p.transform.SetParent(props, false);
            p.transform.position = new Vector3((x0 + x1) * 0.5f, floorY + 0.11f, (z0 + z1) * 0.5f);
            p.transform.localScale = new Vector3(x1 - x0, 0.22f, z1 - z0);
            p.layer = LayerMask.NameToLayer("Default");
            p.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("h7_bay_plinth", new Color(0.78f, 0.79f, 0.77f), 0.35f);
            GameObject kick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(kick.GetComponent<Collider>());
            kick.name = "Kick_Strip";
            kick.transform.SetParent(p.transform, false);
            kick.transform.localPosition = new Vector3(0f, -0.25f, -0.502f);
            kick.transform.localScale = new Vector3(1f, 0.5f, 0.004f);
            kick.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("h7_bay_kick", new Color(0.1f, 0.1f, 0.11f), 0.3f);
            NavMeshObstacle ob = p.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.size = Vector3.one;
            ob.carving = true;
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(p).ignoreFromBuild = true;
            Act1PlayFixes.Unhide(p.GetComponentsInChildren<Renderer>(true));
        }

        /// <summary>The points of a model's meshes in the world.</summary>
        private static List<Vector3> Verts(GameObject m)
        {
            var list = new List<Vector3>();
            foreach (MeshFilter mf in m.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) foreach (Vector3 v in mf.sharedMesh.vertices) list.Add(mf.transform.TransformPoint(v));
            return list;
        }

        /// <summary>The top of the mesh near a point (within 6 cm in plan, under a height): where a small thing stands.</summary>
        private static float Surface(List<Vector3> verts, float x, float z, float under, float fallback)
        {
            float best = float.NegativeInfinity;
            foreach (Vector3 v in verts)
                if (v.y < under && v.y > best && Mathf.Abs(v.x - x) < 0.06f && Mathf.Abs(v.z - z) < 0.06f) best = v.y;
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        /// <summary>A box collider of the bounds with no turn, and a carve (out of the bake): she and the figures go round it.</summary>
        private static void Solid(Transform parent, string name, Bounds b, bool carve)
        {
            var solid = new GameObject(name);
            solid.transform.SetParent(parent, false);
            solid.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            Vector3 ls = solid.transform.lossyScale;
            BoxCollider c = solid.AddComponent<BoxCollider>();
            c.size = new Vector3(b.size.x / ls.x, Mathf.Max(0.1f, b.size.y) / ls.y, b.size.z / ls.z);
            solid.layer = LayerMask.NameToLayer("Default");
            if (!carve) return;
            NavMeshObstacle ob = solid.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.size = c.size;
            ob.carving = true;
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(solid).ignoreFromBuild = true;
        }

        private static void Solid(GameObject parent, string name, Bounds b, bool carve) => Solid(parent.transform, name, b, carve);
    }
}
#endif
