#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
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
    /// Round 610 (Bruno, 2026-12-07): two posh bathrooms off the Dining Hall G18, and the main entrance G13b as a working waiting hall.
    /// Bruno's picks (the question pictures renders/game_design/r607_*.png): option A for the bathrooms, N1 for the clinic.
    /// 1. G22, the GENTLEMEN'S ROOM, and G23, the LADIES' ROOM: north of the hall, west of the lodge door, 5.4 x 5.5 m each, each with its
    ///    own doorway in the north wall of G18 (plan x 41.25 and 47.0, in the gaps between the banquettes). Black granite, a light terrazzo
    ///    floor, brass, dark veneer stalls, marble vanities with long mirrors, warm light. The marked spots (Bruno adds the things later):
    ///    Spot_LoreDocument_G23 on the dressing table of the ladies' room, Spot_Resources_G22 on the towel shelf of the gentlemen's room.
    /// 2. G24, THE CLINIC: a consulting room of 4 x 6 m north of G13b and west of the landing G1, behind a narrow doorway (1.5 m) in the
    ///    north wall of G13b at plan x -2. A desk with a computer, an exam couch behind a screen, a sink, a cabinet, two chairs.
    /// 3. G13b: the double slides (2.4 m, automatic, AutoSlidingDoor) into the landing G1 at plan x 3, the short way of a casualty from the
    ///    street to the stairs and the chair in W8. The A-frame post at x 3 stands on a steel header over the slides. The reception desk by
    ///    the street door, three kiosks, three rows of attached seats, two queue screens hung from the roof frames, two vending machines.
    ///    The benches at x 2 go (the slides, the kiosks). The gear panel of G1 moves from its south wall to its west wall.
    /// All places, sizes, words and dressing PROPOSED. Batch on the saved scene (it holds G1, G13b and G18; the ward slice has none):
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round610.Patch [-gbSave 1]. The sight of the touched rooms needs a bake after it.
    /// </summary>
    public static class Act1Round610
    {
        public const string MenId = "G22", LadiesId = "G23", ClinicId = "G24";
        public const string MenTitle = "GENTLEMEN'S ROOM", LadiesTitle = "LADIES' ROOM", ClinicTitle = "THE CLINIC";
        /// <summary>The plans (x0, z0, x1, z1) in the floor-1 frame (the room roots stand at DemoWorld.Floor1Offset).</summary>
        public static readonly Vector4 MenRect = new Vector4(38f, 13f, 43.4f, 18.5f), LadiesRect = new Vector4(43.4f, 13f, 48.8f, 18.5f), ClinicRect = new Vector4(-4f, 0f, 0f, 6f);
        public const float MenDoorX = 41.25f, LadiesDoorX = 47.0f, ClinicDoorX = -2.0f, DoorWidth = 1.5f, BathHeight = 3.2f, ClinicHeight = 3f;
        public const float SlidesX = 3.0f, SlidesWidth = 2.4f, SlidesHead = 2.5f;
        public const string Art = "Assets/_Game/Art/Rooms/R610", MeshOut = Art + "/Meshes";
        public const string EntranceGroup = "R610_Entrance", SlidesName = "Slides_G13b_G1", LoreSpot = "Spot_LoreDocument_G23", ResourceSpot = "Spot_Resources_G22";
        /// <summary>The words (PROPOSED: the writer confirms them for DEMO_PLAN §7).</summary>
        public const string MenSign = "GENTLEMEN", LadiesSign = "LADIES", ClinicSign = "CLINIC", ReceptionSign = "RECEPTION", SlidesSign = "EMERGENCY. STAIRS TO THE WARDS.";

        private static readonly List<string> Log = new List<string>();

        // ── The batch entry ─────────────────────────────────────────

        public static void Patch()
        {
            bool save = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbSave", "0") == "1";
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Log.Clear();
            string done = Apply();
            Debug.Log("[Act1Round610] " + done);
            foreach (string line in Log) Debug.Log("[Act1Round610] " + line);
            foreach (string line in Cameras()) Debug.Log("[Act1Round610] camera " + line);
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
            if (navRoot != null)
            {
                Act1NavProps.OutOfTheBake(navRoot);
                Physics.SyncTransforms();
                RoomKit.BakeNavMesh(navRoot, Act1World.NavPath);
                Debug.Log("[Act1Round610] the NavMesh again");
            }
            foreach (string line in Walk()) Debug.Log("[Act1Round610] walk " + line);
            if (save)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Act1Round610] saved " + Act1World.ScenePath);
            }
            else
            {
                // A dry run also renders each camera of the touched rooms (Lucy hidden) to runs/stills/r610/, for a look before the save.
                foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
                string dir = Path.GetFullPath("runs/stills/r610");
                Directory.CreateDirectory(dir);
                var shot = typeof(Act1Stills).GetMethod("Shot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                int n = 0;
                foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
                {
                    Room own = fc.GetComponentInParent<Room>(true);
                    if (own == null || fc.followPlayerYaw || !Touched.Contains(own.id)) continue;
                    shot?.Invoke(null, new object[] { Path.Combine(dir, fc.name + ".png"), fc.transform.position, fc.transform.rotation, fc.fieldOfView, 960, 540, null });
                    n++;
                }
                Debug.Log($"[Act1Round610] a dry run: not saved (-gbSave 1 saves); {n} stills in {dir}");
            }
        }

        /// <summary>
        /// The G13b dressing only (the group R610_Entrance), then the NavMesh, then a save: a change to the entrance with no change to a
        /// room, a cut or a camera (so no sight bake). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round610.PatchEntrance
        /// </summary>
        public static void PatchEntrance()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room g13b = rooms.FirstOrDefault(r => r.id == "G13b"), g1 = rooms.FirstOrDefault(r => r.id == "G1");
            if (g13b == null || g1 == null || Props(g13b).Find(EntranceGroup) == null) { Debug.LogError("[Act1Round610] no patched G13b: run Patch first"); return; }
            Debug.Log("[Act1Round610] " + Entrance(g13b, g1));
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<NavMeshSurface>() != null);
            if (navRoot != null)
            {
                Act1NavProps.OutOfTheBake(navRoot);
                Physics.SyncTransforms();
                RoomKit.BakeNavMesh(navRoot, Act1World.NavPath);
            }
            foreach (string line in Walk()) Debug.Log("[Act1Round610] walk " + line);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Act1Round610] saved " + Act1World.ScenePath);
        }

        /// <summary>The whole patch on the open scene. Again on a patched scene: the new rooms and groups are built again, the cuts stay.</summary>
        public static string Apply()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room R(string id) => rooms.FirstOrDefault(r => r.id == id);
            Room g18 = R("G18"), g13b = R("G13b"), g1 = R("G1");
            if (g18 == null || g13b == null || g1 == null) return "no G18, G13b or G1 in this scene";
            foreach (Room old in rooms.Where(r => r.id == MenId || r.id == LadiesId || r.id == ClinicId).ToList()) Object.DestroyImmediate(old.gameObject);
            Directory.CreateDirectory(MeshOut);
            AssetDatabase.Refresh();

            // The props in the way of the new doorways first (the cut leaves props alone).
            ClearG18(g18);
            ClearG13b(g13b, g1);

            // The doorways.
            Log.Add(Opening("R610_G22", g18, null, MenDoorX, DoorWidth, DemoRoom.DoorHeight));
            Log.Add(Opening("R610_G23", g18, null, LadiesDoorX, DoorWidth, DemoRoom.DoorHeight));
            Log.Add(Opening("R610_G24", g13b, null, ClinicDoorX, DoorWidth, DemoRoom.DoorHeight));
            Log.Add(Opening("R610_SLIDES", g13b, g1, SlidesX, SlidesWidth, SlidesHead, casings: false));

            // The rooms.
            Room men = Bathroom(g18, MenId, MenTitle, MenRect, MenDoorX, ladies: false);
            Room ladies = Bathroom(g18, LadiesId, LadiesTitle, LadiesRect, LadiesDoorX, ladies: true);
            Room clinic = Clinic(g13b);
            Link(g18, men, MenDoorX, MenRect.y);
            Link(g18, ladies, LadiesDoorX, LadiesRect.y);
            Link(g13b, clinic, ClinicDoorX, ClinicRect.y);
            Link(g13b, g1, SlidesX, 0f, SlidesWidth);

            // The entrance hall.
            Log.Add(Entrance(g13b, g1));

            // The cameras of the neighbours see into the new rooms.
            Sees(g18, MenId, LadiesId);
            Sees(g13b, ClinicId, "G1");
            Sees(g1, "G13b");

            // The signs.
            var signs = new List<GameObject>
            {
                RoomKit.Sign(Props(g18).gameObject, "Sign_R610_Gentlemen", MenSign, W(g18, MenDoorX - 1.35f, 1.65f, MenRect.y - 0.17f), Vector3.back, new Vector2(0.9f, 0.2f), 40),
                RoomKit.Sign(Props(g18).gameObject, "Sign_R610_Ladies", LadiesSign, W(g18, LadiesDoorX - 1.35f, 1.65f, LadiesRect.y - 0.17f), Vector3.back, new Vector2(0.9f, 0.2f), 40),
                RoomKit.Sign(Props(g13b).gameObject, "Sign_R610_Clinic", ClinicSign, W(g13b, ClinicDoorX, 2.75f, -0.17f), Vector3.back, new Vector2(1.0f, 0.24f), 40),
                RoomKit.Sign(Props(g13b).gameObject, "Sign_R610_Slides", SlidesSign, W(g13b, SlidesX, SlidesHead + 0.47f, -0.62f), Vector3.back, new Vector2(2.6f, 0.26f), 40),
            };
            Act1Signs.DressNew(signs.Where(s => s != null).Select(s => s.GetComponent<SignWords>()).Where(s => s != null), Art + "/Signs");
            return $"{MenId} {men.rect}, {LadiesId} {ladies.rect}, {ClinicId} {clinic.rect}; {signs.Count} signs";
        }

        // ── The place helpers ───────────────────────────────────────

        /// <summary>A world point from a room's plan frame.</summary>
        private static Vector3 W(Room r, float x, float y, float z) => r.transform.position + new Vector3(x, y, z);
        private static Transform Props(Room r) => r.transform.Find("[Props]");

        private static void Hide(Transform parent, params string[] names)
        {
            if (parent == null) return;
            foreach (string n in names)
            {
                Transform t = parent.Find(n);
                if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); Log.Add("hidden " + n); }
            }
        }

        /// <summary>
        /// G18: the table in front of the gentlemen's doorway (Dining_Table_R, plan x 41.2, z 11.1) loses its north chair and moves 0.3 m
        /// south with its three other chairs: 1.5 m of floor between it and the wall. Once (the north chair still shows).
        /// </summary>
        private static void ClearG18(Room g18)
        {
            Transform props = Props(g18), chair = props.Find("Hall_Chair_16");
            if (chair == null || !chair.gameObject.activeSelf) return;
            chair.gameObject.SetActive(false);
            foreach (string n in new[] { "Dining_Table_R", "Hall_Chair_17", "Hall_Chair_18", "Hall_Chair_19" })
            {
                Transform t = props.Find(n);
                if (t != null) t.position += Vector3.back * 0.3f;
            }
            Log.Add("Hall_Chair_16 hidden; Dining_Table_R and its three chairs 0.3 m south, out of the gentlemen's doorway");
        }

        /// <summary>G13b and G1: the benches at x 2, the post at x 3 over the slides, the gear panel of G1.</summary>
        private static void ClearG13b(Room g13b, Room g1)
        {
            Transform props = Props(g13b);
            Hide(props, "Bench_2_N", "Bench_2_N_Model", "Bench_2_S", "Bench_2_S_Model");
            // The post of the A-frame at x 3 over the slides: from the steel header up to the eave (4.2 m).
            Transform post = props.Find("Frame_Post_3,0_N");
            if (post != null)
            {
                float bottom = SlidesHead + 0.3f, top = 4.2f;
                Vector3 p = post.position;
                post.position = new Vector3(p.x, g13b.transform.position.y + (bottom + top) * 0.5f, p.z);
                post.localScale = new Vector3(post.localScale.x, top - bottom, post.localScale.z);
                Log.Add($"Frame_Post_3,0_N on the header: {bottom:0.00} to {top:0.00} m");
            }
            // The gear panel of G1 goes from the south wall (the slides) to the west wall, facing east, north of the save machine: the panel,
            // its model and its log point turn together round the wall point (plan 2.5, 0.15 to 0.15, 3.2). Once (the panel is still south).
            Transform gp = Props(g1), panel = gp.Find("Gear_Panel");
            if (panel != null && panel.position.z - g1.transform.position.z < 1f)
            {
                Vector3 from = W(g1, 2.5f, 0f, 0.15f), to = W(g1, 0.15f, 0f, 3.2f);
                Quaternion turn = Quaternion.Euler(0f, 90f, 0f);
                foreach (string n in new[] { "Gear_Panel", "Gear_Panel_Model", "Art_Gear_G1" })
                {
                    Transform t = gp.Find(n);
                    if (t == null) continue;
                    Vector3 d = t.position - from;
                    Vector3 r = turn * new Vector3(d.x, 0f, d.z);
                    t.SetPositionAndRotation(new Vector3(to.x + r.x, t.position.y, to.z + r.z), turn * t.rotation);
                }
                Log.Add("the G1 gear panel to the west wall at plan z 3.2");
            }
        }

        // ── The doorway cut ─────────────────────────────────────────

        /// <summary>
        /// A doorway in the north wall of a room (plan x, width, head): every wall box, face and mesh of the room (and of the room on the
        /// other side) in the doorway is cut round it, and the casings go on both faces. Once: a marker under [Room] keeps it.
        /// </summary>
        private static string Opening(string tag, Room owner, Room other, float atX, float width, float head, bool casings = true)
        {
            Transform shell = owner.transform.Find("[Room]");
            if (shell.Find("Cut_" + tag) != null) return tag + ": cut before";
            float line = owner.transform.position.z + owner.rect.w, floorY = owner.transform.position.y;
            float x = owner.transform.position.x + atX, d0 = x - width * 0.5f, d1 = x + width * 0.5f;
            var vol = new Bounds();
            vol.SetMinMax(new Vector3(d0, floorY - 0.05f, line - 0.45f), new Vector3(d1, floorY + head, line + 0.45f));
            var lines = new List<string>();
            var shells = new List<Transform> { shell };
            if (other != null) shells.Add(other.transform.Find("[Room]"));
            // Every renderer on an active object, its renderer on or off: a wall can hide its look (the glass block wall of G13b in
            // front of the G1 wall) and still keep its collider, which would shut the doorway. A cut piece keeps the state of its source.
            foreach (Renderer r in shells.SelectMany(s => s.GetComponentsInChildren<Renderer>(false)).ToList())
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                string n = r.name;
                if (n == "Floor" || n == "Ceiling" || n.StartsWith("Face_Floor") || n.StartsWith("Face_Ceiling") || n.StartsWith("Casing_")) continue;
                Bounds b = r.bounds;
                if (!b.Intersects(vol) || b.max.y < floorY + 0.03f) continue;
                RoomFace face = r.GetComponent<RoomFace>();
                if (face != null) { CutFace(face, tag, d0, d1, floorY + head); lines.Add("face " + n + (r.enabled ? "" : " (off)")); continue; }
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) { lines.Add("no mesh " + n); continue; }
                if (mf.sharedMesh.name.StartsWith("Cube") && AxisAligned(r.transform)) { CutBox(r.transform, tag, d0, d1, floorY + head); lines.Add("box " + n + (r.enabled ? "" : " (off)")); continue; }
                lines.Add(Punch(mf, vol, tag) + (r.enabled ? "" : " (renderer off)"));
            }
            // The colliders with no look in the doorway (a wall's own collider stays with its box above).
            foreach (Collider c in shells.SelectMany(s => s.GetComponentsInChildren<Collider>(false)))
                if (c.enabled && !c.isTrigger && c.GetComponent<Renderer>() == null && c.bounds.Intersects(vol) && c.bounds.max.y > floorY + 0.3f && c.bounds.min.y < floorY + head - 0.1f)
                    lines.Add("COLLIDER IN THE WAY " + c.name);
            if (casings) Casings(shell, tag, x, line, d0, d1, floorY + head);
            var mark = new GameObject("Cut_" + tag);
            mark.transform.SetParent(shell, false);
            mark.transform.position = new Vector3(x, floorY, line);
            return $"{tag}: x {d0 - owner.transform.position.x:0.00} to {d1 - owner.transform.position.x:0.00}, head {head:0.00}: " + string.Join("; ", lines);
        }

        private static bool AxisAligned(Transform t)
        {
            Vector3 e = t.rotation.eulerAngles;
            bool Right(float v) => Mathf.Abs(Mathf.DeltaAngle(v, Mathf.Round(v / 90f) * 90f)) < 0.5f;
            return Right(e.x) && Right(e.y) && Right(e.z);
        }

        /// <summary>A box in two round the doorway (along x), and a lintel over it. The old box is hidden.</summary>
        private static void CutBox(Transform t, string tag, float d0, float d1, float head)
        {
            Bounds b = t.GetComponent<Renderer>().bounds;
            foreach ((string suffix, float u0, float u1, float v0, float v1) in new[] { ("a", b.min.x, d0, b.min.y, b.max.y), ("b", d1, b.max.x, b.min.y, b.max.y), ("h", Mathf.Max(b.min.x, d0), Mathf.Min(b.max.x, d1), head, b.max.y) })
            {
                if (u1 - u0 < 0.01f || v1 - v0 < 0.01f) continue;
                GameObject c = Object.Instantiate(t.gameObject, t.parent);
                c.name = $"{t.name}__{tag}{suffix}";
                c.transform.rotation = Quaternion.identity;
                c.transform.position = new Vector3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, b.center.z);
                Vector3 ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
                c.transform.localScale = new Vector3((u1 - u0) / ps.x, (v1 - v0) / ps.y, b.size.z / ps.z);
            }
            t.gameObject.SetActive(false);
        }

        /// <summary>A face in two round the doorway, and the face over it (in its own plane). The old face is hidden.</summary>
        private static void CutFace(RoomFace f, string tag, float d0, float d1, float head)
        {
            Transform t = f.transform;
            Vector3 l0 = t.InverseTransformPoint(new Vector3(d0, head, t.position.z)), l1 = t.InverseTransformPoint(new Vector3(d1, head, t.position.z));
            float x0 = Mathf.Min(l0.x, l1.x), x1 = Mathf.Max(l0.x, l1.x), hw = f.width * 0.5f, hh = f.height * 0.5f;
            float yHead = Mathf.Clamp(l0.y, -hh, hh);
            foreach ((string suffix, float u0, float u1, float v0, float v1) in new[] { ("a", -hw, x0, -hh, hh), ("b", x1, hw, -hh, hh), ("h", Mathf.Max(-hw, x0), Mathf.Min(hw, x1), yHead, hh) })
            {
                if (u1 - u0 < 0.01f || v1 - v0 < 0.01f) continue;
                GameObject c = Object.Instantiate(t.gameObject, t.parent);
                c.name = $"{t.name}__{tag}{suffix}";
                c.transform.position = t.TransformPoint(new Vector3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, 0f));
                RoomFace g = c.GetComponent<RoomFace>();
                g.width = u1 - u0;
                g.height = v1 - v0;
                g.uvOffset = f.uvOffset + new Vector2(u0 + hw, v0 + hh);
                g.Build();
                EditorUtility.SetDirty(g);
            }
            t.gameObject.SetActive(false);
        }

        /// <summary>One vertex while a triangle is clipped: the world point for the tests, the local data for the mesh.</summary>
        private struct V
        {
            public Vector3 W, P, N;
            public Vector4 T;
            public Vector2 U, U2;
            public static V Lerp(V a, V b, float t) => new V
            {
                W = Vector3.Lerp(a.W, b.W, t), P = Vector3.Lerp(a.P, b.P, t), N = Vector3.Lerp(a.N, b.N, t).normalized,
                T = Vector4.Lerp(a.T, b.T, t), U = Vector2.Lerp(a.U, b.U, t), U2 = Vector2.Lerp(a.U2, b.U2, t),
            };
        }

        /// <summary>
        /// A model mesh with the doorway taken out (the glass block wall of G13b, the R399 panels of G18): each triangle in the doorway's
        /// volume is cut against the volume, and the parts outside stay (along x: west, east; over the head; in front, behind). A copy of
        /// the mesh as an asset of its own; its mesh collider follows.
        /// </summary>
        private static string Punch(MeshFilter mf, Bounds vol, string tag)
        {
            Mesh src = mf.sharedMesh;
            if (!src.isReadable) return "NOT READABLE " + mf.name;
            Transform t = mf.transform;
            Vector3[] pos = src.vertices, nor = src.normals;
            Vector4[] tan = src.tangents;
            Vector2[] uv = src.uv, uv2 = src.uv2;
            bool hasN = nor.Length == pos.Length, hasT = tan.Length == pos.Length, hasU = uv.Length == pos.Length, hasU2 = uv2.Length == pos.Length;
            var P = new List<Vector3>(pos); var N = new List<Vector3>(hasN ? nor : new Vector3[pos.Length]);
            var T = new List<Vector4>(hasT ? tan : new Vector4[pos.Length]);
            var U = new List<Vector2>(hasU ? uv : new Vector2[pos.Length]); var U2 = new List<Vector2>(hasU2 ? uv2 : new Vector2[pos.Length]);
            V At(int i) => new V { W = t.TransformPoint(pos[i]), P = pos[i], N = hasN ? nor[i] : Vector3.up, T = hasT ? tan[i] : Vector4.zero, U = hasU ? uv[i] : Vector2.zero, U2 = hasU2 ? uv2[i] : Vector2.zero };
            int Add(V v) { P.Add(v.P); N.Add(v.N); T.Add(v.T); U.Add(v.U); U2.Add(v.U2); return P.Count - 1; }
            // The parts outside the volume: each a set of planes, keep where (axis value * sign) <= limit * sign.
            float x0 = vol.min.x, x1 = vol.max.x, y0 = vol.min.y, y1 = vol.max.y, z0 = vol.min.z, z1 = vol.max.z;
            var parts = new List<(int axis, float limit, bool below)[]>
            {
                new[] { (0, x0, true) },
                new[] { (0, x1, false) },
                new[] { (0, x0, false), (0, x1, true), (1, y1, false) },
                new[] { (0, x0, false), (0, x1, true), (1, y1, true), (1, y0, true) },
                new[] { (0, x0, false), (0, x1, true), (1, y1, true), (1, y0, false), (2, z0, true) },
                new[] { (0, x0, false), (0, x1, true), (1, y1, true), (1, y0, false), (2, z1, false) },
            };
            int cut = 0, made = 0;
            var subs = new List<List<int>>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                var keep = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    V a = At(tris[i]), b = At(tris[i + 1]), c = At(tris[i + 2]);
                    var tb = new Bounds(a.W, Vector3.zero); tb.Encapsulate(b.W); tb.Encapsulate(c.W);
                    if (!tb.Intersects(vol)) { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); continue; }
                    cut++;
                    foreach (var part in parts)
                    {
                        var poly = new List<V> { a, b, c };
                        foreach ((int axis, float limit, bool below) in part)
                        {
                            poly = Clip(poly, axis, limit, below);
                            if (poly.Count < 3) break;
                        }
                        if (poly.Count < 3) continue;
                        int first = Add(poly[0]);
                        for (int k = 1; k + 1 < poly.Count; k++)
                        {
                            int i1 = Add(poly[k]), i2 = Add(poly[k + 1]);
                            keep.Add(first); keep.Add(i1); keep.Add(i2);
                            made++;
                        }
                    }
                }
                subs.Add(keep);
            }
            if (cut == 0) return "nothing to cut in " + mf.name;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = $"{src.name}_{tag}";
            mesh.indexFormat = P.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(P);
            if (hasN) mesh.SetNormals(N);
            if (hasT) mesh.SetTangents(T);
            if (hasU) mesh.SetUVs(0, U);
            if (hasU2) mesh.SetUVs(1, U2);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            string path = $"{MeshOut}/{mf.name}_{tag}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            mf.sharedMesh = mesh;
            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = mesh; }
            EditorUtility.SetDirty(mf.gameObject);
            return $"mesh {mf.name}: {cut} triangles cut into {made} ({path})";
        }

        /// <summary>Sutherland-Hodgman against one axis plane: keep the side at or below the limit (below) or at or above it.</summary>
        private static List<V> Clip(List<V> poly, int axis, float limit, bool below)
        {
            float D(V v) => below ? v.W[axis] - limit : limit - v.W[axis];
            var res = new List<V>(poly.Count + 2);
            for (int i = 0; i < poly.Count; i++)
            {
                V a = poly[i], b = poly[(i + 1) % poly.Count];
                float da = D(a), db = D(b);
                if (da <= 0f) res.Add(a);
                if ((da < 0f && db > 0f) || (da > 0f && db < 0f)) res.Add(V.Lerp(a, b, da / (da - db)));
            }
            return res;
        }

        /// <summary>The casings of the doorway on both faces (a copy of a casing of the build: its material, its depth).</summary>
        private static void Casings(Transform shell, string tag, float x, float line, float d0, float d1, float head)
        {
            Transform src = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(t => t.name.StartsWith("Casing_N_") && t.name.EndsWith("_L") && t.GetComponent<Renderer>() != null);
            if (src == null) return;
            Bounds sb = src.GetComponent<Renderer>().bounds;
            float thick = Mathf.Min(sb.size.x, sb.size.z), across = Mathf.Max(sb.size.x, sb.size.z), y0 = head - DemoRoom.DoorHeight;
            float floorY = shell.position.y;
            Transform parent = shell.Find("[Surfaces]") ?? shell;
            foreach ((string suffix, float along, float wide, float v0, float v1) in new[] { ("L", d0 - thick * 0.5f, thick, floorY, head), ("R", d1 + thick * 0.5f, thick, floorY, head), ("Head", x, d1 - d0 + 2f * thick, head, head + thick) })
            {
                GameObject c = Object.Instantiate(src.gameObject, parent);
                c.name = $"Casing_{tag}_{suffix}";
                c.transform.SetPositionAndRotation(new Vector3(along, (v0 + v1) * 0.5f, line), Quaternion.identity);
                Vector3 ps = parent.lossyScale;
                c.transform.localScale = new Vector3(wide / ps.x, (v1 - v0) / ps.y, across / ps.z);
            }
        }

        // ── The rooms ───────────────────────────────────────────────

        private static Room NewRoom(Room like, string id, string title, Vector4 rect, float height)
        {
            var root = new GameObject("[" + id + "]");
            root.transform.SetParent(like.transform.parent, false);
            root.transform.position = like.transform.position;
            Room room = root.AddComponent<Room>();
            room.id = id;
            room.title = title;
            room.floor = like.floor;
            room.rect = rect;
            room.height = height;
            room.below = like.below;
            room.neighbours = new string[0];
            room.exits = new Room.Exit[0];
            GameObject shell = MenuLoopSetup.EnsureChild(root, "[Room]");
            MenuLoopSetup.EnsureChild(shell, "[Surfaces]");
            foreach (string g in new[] { "[Props]", "[Figures]", "[Story]", "[Music]", "[Cameras]", "[Lights]" }) MenuLoopSetup.EnsureChild(root, g);
            EditorUtility.SetDirty(room);
            return room;
        }

        /// <summary>The doorway in both rooms' exits and neighbours (a door in the north wall of a, at plan x).</summary>
        private static void Link(Room a, Room b, float x, float z, float width = DoorWidth)
        {
            Vector3 mouth = W(a, x, 0f, z);
            AddExit(a, b.id, mouth, Vector3.forward, width);
            AddExit(b, a.id, mouth, Vector3.back, width);
        }

        private static void AddExit(Room room, string to, Vector3 mouthWorld, Vector3 outward, float width)
        {
            Vector3 mouth = room.transform.InverseTransformPoint(mouthWorld);
            mouth.y = 0f;
            room.exits = room.exits.Where(e => !(e.to == to && Vector3.Distance(e.mouth, mouth) < 0.5f)).Concat(new[] { new Room.Exit { mouth = mouth, outward = outward, width = width, to = to } }).ToArray();
            if (!room.neighbours.Contains(to)) room.neighbours = room.neighbours.Concat(new[] { to }).ToArray();
            EditorUtility.SetDirty(room);
        }

        private static void Sees(Room r, params string[] ids)
        {
            foreach (FixedCamera c in r.GetComponentsInChildren<FixedCamera>(true))
            {
                if (c.sees == null || c.sees.Length == 0) continue;
                string[] add = ids.Where(i => !c.sees.Contains(i)).ToArray();
                if (add.Length == 0) continue;
                c.sees = c.sees.Concat(add).ToArray();
                EditorUtility.SetDirty(c);
            }
        }

        /// <summary>A face of a room: a quad that looks along facing, its tile in metres; a collider behind it (the walls and the floor).</summary>
        private static GameObject Face(Transform parent, string name, Vector3 centre, Vector3 facing, float w, float h, Material m, float tile, float collider = 0.3f, bool stretch = false)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(RoomFace));
            go.transform.SetParent(parent, false);
            Quaternion q = facing == Vector3.up ? Quaternion.LookRotation(Vector3.down, Vector3.forward)
                : facing == Vector3.down ? Quaternion.LookRotation(Vector3.up, Vector3.forward) : Quaternion.LookRotation(-facing, Vector3.up);
            go.transform.SetPositionAndRotation(centre, q);
            RoomFace f = go.GetComponent<RoomFace>();
            f.width = w; f.height = h; f.tileMetres = tile; f.colliderDepth = collider; f.stretchUv = stretch;
            f.Build();
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        /// <summary>A plain box (a wall, a counter) with a collider.</summary>
        private static GameObject Block(Transform parent, string name, Vector3 centre, Vector3 size, Material m, bool collider = true)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name;
            c.transform.SetParent(parent, false);
            c.transform.SetPositionAndRotation(centre, Quaternion.identity);
            c.transform.localScale = size;
            c.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(c.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return c;
        }

        /// <summary>A solid collider with no look (a thing of built meshes, a stock model): she and the figures go round it (the bake).</summary>
        private static void Solid(Transform parent, string name, Bounds b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            BoxCollider c = go.AddComponent<BoxCollider>();
            Vector3 ls = go.transform.lossyScale;
            c.size = new Vector3(b.size.x / ls.x, Mathf.Max(0.1f, b.size.y) / ls.y, b.size.z / ls.z);
            go.isStatic = true;
        }

        private static Bounds Box(Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); return b; }

        /// <summary>
        /// The shell of a new room: the floor (a box and its face), the ceiling, the north, west and east walls; the south wall is the
        /// neighbour's wall that the doorway cut. skipEast: the z span of the east wall that a neighbour's wall box already fills.
        /// </summary>
        private static void Shell(Room room, Material wall, Material floor, Material ceiling, float wallTile, float floorTile, float ceilTile, Vector2? skipEast = null)
        {
            Transform shell = room.transform.Find("[Room]"), surf = shell.Find("[Surfaces]");
            Vector4 r = room.rect;
            float h = room.height, wl = DemoRoom.Wall;
            Vector3 o = room.transform.position;
            float x0 = o.x + r.x, z0 = o.z + r.y, x1 = o.x + r.z, z1 = o.z + r.w, y = o.y, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            float ix0 = x0 + wl * 0.5f, ix1 = x1 - wl * 0.5f, iz0 = z0 + wl * 0.5f, iz1 = z1 - wl * 0.5f;
            Block(shell, "Floor", new Vector3(cx, y - 0.05f, cz), new Vector3(x1 - x0, 0.1f, z1 - z0), floor);
            Block(shell, "Ceiling", new Vector3(cx, y + h + 0.05f, cz), new Vector3(x1 - x0 + wl, 0.1f, z1 - z0 + wl), ceiling, collider: false);
            Block(shell, "Wall_N_0", new Vector3(cx, y + h * 0.5f, z1), new Vector3(x1 - x0 + wl, h, wl), wall);
            Block(shell, "Wall_W_0", new Vector3(x0, y + h * 0.5f, cz), new Vector3(wl, h, z1 - z0 + wl), wall);
            if (skipEast == null) Block(shell, "Wall_E_0", new Vector3(x1, y + h * 0.5f, cz), new Vector3(wl, h, z1 - z0 + wl), wall);
            else
            {
                float a = o.z + skipEast.Value.y, b = z1 + wl * 0.5f;
                if (b - a > 0.01f) Block(shell, "Wall_E_0", new Vector3(x1, y + h * 0.5f, (a + b) * 0.5f), new Vector3(wl, h, b - a), wall);
            }
            Face(surf, "Face_Floor", new Vector3(cx, y + 0.002f, cz), Vector3.up, ix1 - ix0, iz1 - iz0, floor, floorTile);
            Face(surf, "Face_Ceiling", new Vector3(cx, y + h - 0.002f, cz), Vector3.down, ix1 - ix0, iz1 - iz0, ceiling, ceilTile, 0f);
            Face(surf, "Face_Wall_N_00", new Vector3(cx, y + h * 0.5f, iz1), Vector3.back, ix1 - ix0, h, wall, wallTile);
            Face(surf, "Face_Wall_W_00", new Vector3(ix0, y + h * 0.5f, cz), Vector3.right, iz1 - iz0, h, wall, wallTile);
            Face(surf, "Face_Wall_E_00", new Vector3(ix1, y + h * 0.5f, cz), Vector3.left, iz1 - iz0, h, wall, wallTile);
        }

        /// <summary>The room's own face of the neighbour's wall on its south side, cut round the doorway (plan x, width).</summary>
        private static void SouthFace(Room room, float doorX, float width, Material wall, float wallTile)
        {
            Transform surf = room.transform.Find("[Room]/[Surfaces]");
            Vector3 o = room.transform.position;
            float wl = DemoRoom.Wall, h = room.height, head = DemoRoom.DoorHeight;
            float ix0 = o.x + room.rect.x + wl * 0.5f, ix1 = o.x + room.rect.z - wl * 0.5f, iz0 = o.z + room.rect.y + wl * 0.5f, y = o.y;
            float d0 = o.x + doorX - width * 0.5f, d1 = o.x + doorX + width * 0.5f;
            Face(surf, "Face_Wall_S_00", new Vector3((ix0 + d0) * 0.5f, y + h * 0.5f, iz0), Vector3.forward, d0 - ix0, h, wall, wallTile);
            Face(surf, "Face_Over_S_01", new Vector3((d0 + d1) * 0.5f, y + (head + h) * 0.5f, iz0), Vector3.forward, d1 - d0, h - head, wall, wallTile, 0f);
            Face(surf, "Face_Wall_S_02", new Vector3((d1 + ix1) * 0.5f, y + h * 0.5f, iz0), Vector3.forward, ix1 - d1, h, wall, wallTile);
        }

        /// <summary>A ceiling lamp of the build (a BreakableLight of G13), copied to a point, its colour and strength set.</summary>
        private static void Lamp(Room room, string name, Vector3 at, Color colour, float scale)
        {
            Transform src = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Lamp_G13_0_0");
            Transform lights = room.transform.Find("[Lights]");
            if (src == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(lights, false);
                go.transform.position = at + Vector3.down * 0.15f;
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point; l.color = colour; l.intensity = 6f * scale; l.range = 7f;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                return;
            }
            GameObject c = Object.Instantiate(src.gameObject, lights);
            c.name = name;
            c.transform.position = at;
            foreach (Light li in c.GetComponentsInChildren<Light>(true))
            {
                li.lightmapBakeType = LightmapBakeType.Realtime;
                li.color = colour;
                li.intensity *= scale;
            }
        }

        /// <summary>Two cameras and their zones: each sees its far part of the room (the frame passes in Cameras tune them).</summary>
        private static void TwoCameras(Room room, string neighbour, Vector3 a, Vector3 lookA, Vector3 b, Vector3 lookB, float fov, bool splitAlongZ)
        {
            GameObject cams = room.transform.Find("[Cameras]").gameObject;
            FixedCamera c0 = MenuLoopSetup.EnsureFixedCamera(cams, $"Cam_{room.id}_00", a, lookA, fov);
            FixedCamera c1 = MenuLoopSetup.EnsureFixedCamera(cams, $"Cam_{room.id}_01", b, lookB, fov);
            FixedCamera like = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Cam_G13_00") ?? Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.GetComponentInParent<Room>() != room);
            foreach (FixedCamera c in new[] { c0, c1 })
            {
                c.sees = new[] { room.id, neighbour };
                if (like != null) c.shadowDistance = like.shadowDistance;
                MenuLoopSetup.EnsureComponent<CameraSight>(c.gameObject);
                EditorUtility.SetDirty(c);
            }
            Vector3 o = room.transform.position;
            Vector4 r = room.rect;
            float x0 = o.x + r.x, x1 = o.x + r.z, z0 = o.z + r.y, z1 = o.z + r.w, mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f, hgt = room.height, y = o.y + hgt * 0.5f;
            if (splitAlongZ)
            {
                // c0 sees the north part, c1 the south part (the doorway).
                MenuLoopSetup.EnsureCameraZone(cams, $"Zone_{room.id}_00", new Vector3((x0 + x1) * 0.5f, y, (mz + z1) * 0.5f), new Vector3(x1 - x0, hgt, z1 - mz), c0, 1);
                MenuLoopSetup.EnsureCameraZone(cams, $"Zone_{room.id}_01", new Vector3((x0 + x1) * 0.5f, y, (z0 + mz) * 0.5f), new Vector3(x1 - x0, hgt, mz - z0), c1, 1);
            }
            else
            {
                MenuLoopSetup.EnsureCameraZone(cams, $"Zone_{room.id}_00", new Vector3((mx + x1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3(x1 - mx, hgt, z1 - z0), c0, 1);
                MenuLoopSetup.EnsureCameraZone(cams, $"Zone_{room.id}_01", new Vector3((x0 + mx) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3(mx - x0, hgt, z1 - z0), c1, 1);
            }
        }

        private static GameObject Stock(Transform parent, string thing, string name, Vector3 foot, float yaw, bool solid = true)
        {
            GameObject m = Act1Details.Stock(parent.gameObject, thing, name, foot, Quaternion.Euler(0f, yaw, 0f), 0f);
            if (m == null) { Log.Add("NO STOCK " + thing); return null; }
            if (solid) Solid(m.transform, "Solid", Act1Audit.Bounds(m));
            return m;
        }

        /// <summary>A stock model against a wall: its back face at the wall line (east, west or north).</summary>
        private static void Snap(GameObject m, float west = float.NaN, float east = float.NaN, float north = float.NaN, float south = float.NaN)
        {
            if (m == null) return;
            Bounds b = Act1Audit.Bounds(m);
            Vector3 d = Vector3.zero;
            if (!float.IsNaN(west)) d.x = west + 0.02f - b.min.x;
            if (!float.IsNaN(east)) d.x = east - 0.02f - b.max.x;
            if (!float.IsNaN(north)) d.z = north - 0.02f - b.max.z;
            if (!float.IsNaN(south)) d.z = south + 0.02f - b.min.z;
            m.transform.position += d;
            Transform s = m.transform.Find("Solid");
            if (s != null) s.position += Vector3.zero; // the solid is a child: it moved with the model
        }

        // ── The materials ───────────────────────────────────────────

        private static Material Brass => Act1Art.LitColour("r610_brass", new Color(0.86f, 0.68f, 0.36f), 0.72f, 0.9f);
        private static Material Lacquer => Act1Art.LitColour("r610_lacquer", new Color(0.035f, 0.035f, 0.04f), 0.75f);
        private static Material Ceramic => Act1Art.LitColour("r610_ceramic", new Color(0.95f, 0.95f, 0.94f), 0.85f);
        private static Material Mirror => Act1Art.LitColour("r610_mirror", new Color(0.72f, 0.75f, 0.78f), 0.9f, 0.35f); // silver: a full metal reads black with no probe
        private static Material Towel => Act1Art.LitColour("r610_towel", new Color(0.93f, 0.92f, 0.88f), 0.1f);
        private static Material Steel => Act1Art.Surface("painted_steel", "G13b", new Color(0.22f, 0.23f, 0.25f), null, "r610_dark");
        private static Material WhiteSteel => Act1Art.Surface("painted_steel", "G13b", new Color(0.88f, 0.9f, 0.92f), null, "r610_white");
        private static Material GlassClear => Act1Art.GlassMaterial();

        /// <summary>A screen face: its picture lit softly (a screen, not a lamp: no sci-fi glow, round 452).</summary>
        private static Material Screen(string name, string texture, float strength)
        {
            string path = $"{Art}/M_R610_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{texture}.png");
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.3f));
            m.SetFloat("_Smoothness", 0.8f);
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── 1. The bathrooms ────────────────────────────────────────

        private static Room Bathroom(Room g18, string id, string title, Vector4 rect, float doorX, bool ladies)
        {
            Room room = NewRoom(g18, id, title, rect, BathHeight);
            Material wall = Act1Art.Surface("granite_black", id), floor = Act1Art.Surface("terrazzo", id, new Color(0.9f, 0.89f, 0.86f));
            Material ceiling = Act1Art.Surface("painted_plaster", id, new Color(0.93f, 0.91f, 0.87f), null, "r610_ceiling");
            Shell(room, wall, floor, ceiling, 2.0f, 2.0f, 2.0f);
            SouthFace(room, doorX, DoorWidth, wall, 2.0f);
            Vector3 o = room.transform.position;
            float wl = DemoRoom.Wall, y = o.y;
            float ix0 = o.x + rect.x + wl * 0.5f, ix1 = o.x + rect.z - wl * 0.5f, iz0 = o.z + rect.y + wl * 0.5f, iz1 = o.z + rect.w - wl * 0.5f;
            Transform props = room.transform.Find("[Props]"), story = room.transform.Find("[Story]");
            var lacquer = new Mesh399(1f); var brass = new Mesh399(1f); var ceramic = new Mesh399(1f); var mirror = new Mesh399(1f); var stone = new Mesh399(2f); var towel = new Mesh399(1f);
            Material wood = Act1Art.Surface("wood_veneer", id, new Color(0.4f, 0.26f, 0.19f), null, "dark");
            var veneer = new Mesh399(1.2f);

            // The stalls along the north wall: dark veneer partitions and doors from 0.12 to 2.2 m, brass rails and pulls, a toilet in each.
            int stalls = ladies ? 3 : 2;
            float sx0 = ladies ? ix0 + 0.1f : ix0 + 0.9f, sw = ladies ? 1.4f : 1.7f, front = iz1 - 1.6f, sx1 = sx0 + stalls * sw;
            for (int i = 0; i <= stalls; i++)
            {
                float px = sx0 + i * sw;
                veneer.Box(new Vector3(px, y + 1.16f, (front + iz1) * 0.5f), new Vector3(0.04f, 2.08f, iz1 - front));
                brass.Box(new Vector3(px, y + 0.06f, front + 0.05f), new Vector3(0.06f, 0.12f, 0.06f)); // the brass foot
            }
            brass.Box(new Vector3((sx0 + sx1) * 0.5f, y + 2.22f, front), new Vector3(sx1 - sx0 + 0.04f, 0.04f, 0.05f)); // the head rail
            for (int i = 0; i < stalls; i++)
            {
                float cx = sx0 + (i + 0.5f) * sw;
                bool ajar = i == stalls - 1;
                // The door: shut, or ajar on the last stall (it shows the toilet).
                if (!ajar) veneer.Box(new Vector3(cx, y + 1.16f, front), new Vector3(sw - 0.06f, 2.08f, 0.04f));
                else
                {
                    // Hinged at the west jamb and swung 70 degrees out into the room.
                    float wd = sw - 0.06f;
                    Vector3 dir = Quaternion.Euler(0f, 70f, 0f) * Vector3.right;
                    veneer.Box(new Vector3(cx - sw * 0.5f + 0.03f, y + 1.16f, front - 0.03f) + dir * (wd * 0.5f), new Vector3(wd, 2.08f, 0.04f), Quaternion.Euler(0f, 70f, 0f));
                }
                if (!ajar) brass.Box(new Vector3(cx + sw * 0.32f, y + 1.05f, front - 0.04f), new Vector3(0.03f, 0.18f, 0.03f)); // the pull
                GameObject wc = Stock(props, "toilet", $"Look_Toilet_{i}", new Vector3(cx, y, iz1 - 0.4f), 180f, solid: false);
                Snap(wc, north: iz1);
            }
            Solid(props, "Solid_Stalls", Box(new Vector3(sx0 - 0.03f, y, front - (ladies ? 0f : 0f) - 0.03f), new Vector3(sx1 + 0.03f, y + 2.2f, iz1)));

            // The vanity: a stone counter at 0.86 m on dark lacquer, two brass taps over white basins, a long mirror in a brass frame,
            // a brass sconce at each end. West wall (gentlemen), east wall (ladies).
            bool west = !ladies;
            float vz0 = iz0 + 1.0f, vz1 = Mathf.Min(front - 0.25f, vz0 + 2.6f), wallX = west ? ix0 : ix1, s = west ? 1f : -1f, depth = 0.58f;
            float cxv = wallX + s * depth * 0.5f, mzv = (vz0 + vz1) * 0.5f;
            lacquer.Box(new Vector3(cxv, y + 0.42f, mzv), new Vector3(depth - 0.06f, 0.72f, vz1 - vz0 - 0.04f));
            stone.Box(new Vector3(cxv, y + 0.83f, mzv), new Vector3(depth, 0.06f, vz1 - vz0));
            foreach (float bz in new[] { vz0 + (vz1 - vz0) * 0.28f, vz0 + (vz1 - vz0) * 0.72f })
            {
                ceramic.Rod(new Vector3(cxv + s * 0.04f, y + 0.86f, bz), new Vector3(cxv + s * 0.04f, y + 1.0f, bz), 0.19f, 0.21f, 18);
                brass.Rod(new Vector3(wallX + s * 0.08f, y + 0.86f, bz), new Vector3(wallX + s * 0.08f, y + 1.14f, bz), 0.018f, 0.018f, 8);
                brass.Rod(new Vector3(wallX + s * 0.08f, y + 1.13f, bz), new Vector3(wallX + s * 0.22f, y + 1.1f, bz), 0.014f, 0.014f, 8);
            }
            float my0 = y + 1.08f, my1 = y + 2.3f, mx = wallX + s * 0.012f;
            mirror.Quad(new Vector3(mx, my0, vz0 + 0.05f), new Vector3(mx, my0, vz1 - 0.05f), new Vector3(mx, my1, vz1 - 0.05f), new Vector3(mx, my1, vz0 + 0.05f), Vector3.right * s);
            brass.Box(new Vector3(wallX + s * 0.02f, my0, mzv), new Vector3(0.04f, 0.04f, vz1 - vz0));
            brass.Box(new Vector3(wallX + s * 0.02f, my1, mzv), new Vector3(0.04f, 0.04f, vz1 - vz0));
            brass.Box(new Vector3(wallX + s * 0.02f, (my0 + my1) * 0.5f, vz0 + 0.03f), new Vector3(0.04f, my1 - my0, 0.04f));
            brass.Box(new Vector3(wallX + s * 0.02f, (my0 + my1) * 0.5f, vz1 - 0.03f), new Vector3(0.04f, my1 - my0, 0.04f));
            foreach (float sz in new[] { vz0 - 0.18f, vz1 + 0.18f })
            {
                brass.Box(new Vector3(wallX + s * 0.03f, y + 1.75f, sz), new Vector3(0.05f, 0.24f, 0.07f));
                ceramic.Rod(new Vector3(wallX + s * 0.1f, y + 1.8f, sz), new Vector3(wallX + s * 0.1f, y + 2.0f, sz), 0.05f, 0.07f, 12);
            }
            Solid(props, "Solid_Vanity", Box(new Vector3(Mathf.Min(wallX, wallX + s * depth), y, vz0), new Vector3(Mathf.Max(wallX, wallX + s * depth), y + 0.9f, vz1)));

            if (!ladies)
            {
                // Gentlemen: three urinals on the east wall with veneer screens between; the towel shelf by the door (the resource spot).
                for (int i = 0; i < 3; i++)
                {
                    float uz = iz0 + 1.2f + i * 0.95f;
                    ceramic.Box(new Vector3(ix1 - 0.16f, y + 0.85f, uz), new Vector3(0.32f, 0.62f, 0.42f));
                    brass.Rod(new Vector3(ix1 - 0.05f, y + 1.16f, uz), new Vector3(ix1 - 0.05f, y + 1.45f, uz), 0.015f, 0.015f, 8);
                }
                for (int i = 0; i < 4; i++)
                {
                    float uz = iz0 + 0.725f + i * 0.95f;
                    if (uz > front - 0.1f) continue;
                    veneer.Box(new Vector3(ix1 - 0.25f, y + 1.0f, uz), new Vector3(0.5f, 1.2f, 0.03f));
                }
                Solid(props, "Solid_Urinals", Box(new Vector3(ix1 - 0.5f, y, iz0 + 0.7f), new Vector3(ix1, y + 1.6f, iz0 + 3.6f)));
                // The towel shelf: an open lacquer étagère in the south-west corner, rolled towels on two shelves, the top shelf bare.
                float tx0 = ix0, tx1 = ix0 + 0.55f, tz0 = iz0 + 0.05f, tz1 = iz0 + 0.8f;
                foreach (float sy in new[] { 0.05f, 0.5f, 0.95f, 1.4f }) lacquer.Box(new Vector3((tx0 + tx1) * 0.5f, y + sy, (tz0 + tz1) * 0.5f), new Vector3(tx1 - tx0, 0.035f, tz1 - tz0));
                foreach (float px in new[] { tx0 + 0.02f, tx1 - 0.02f }) foreach (float pz in new[] { tz0 + 0.02f, tz1 - 0.02f })
                        brass.Box(new Vector3(px, y + 0.72f, pz), new Vector3(0.025f, 1.44f, 0.025f));
                foreach (float sy in new[] { 0.5f, 0.95f })
                    for (int k = 0; k < 4; k++) towel.Rod(new Vector3(tx0 + 0.06f, y + sy + 0.07f, tz0 + 0.12f + k * 0.17f), new Vector3(tx1 - 0.06f, y + sy + 0.07f, tz0 + 0.12f + k * 0.17f), 0.065f, 0.065f, 10);
                Solid(props, "Solid_Towel_Shelf", Box(new Vector3(tx0, y, tz0), new Vector3(tx1, y + 1.45f, tz1)));
                Spot(story, ResourceSpot, new Vector3((tx0 + tx1) * 0.5f, y + 1.42f, (tz0 + tz1) * 0.5f), "the resources (Bruno, round 610): on the bare top shelf of the towel étagère");
            }
            else
            {
                // Ladies: the lounge on the west wall: a banquette, a dressing table with a lit mirror and a stool (the document spot).
                GameObject seat = Stock(props, "banquette", "Look_Lounge_Banquette", new Vector3(ix0 + 0.5f, y, iz0 + 1.0f), 90f);
                Snap(seat, west: ix0);
                float dz0 = iz0 + 2.0f, dz1 = Mathf.Min(front - 0.3f, dz0 + 1.1f), dx1 = ix0 + 0.5f;
                lacquer.Box(new Vector3((ix0 + dx1) * 0.5f, y + 0.74f, (dz0 + dz1) * 0.5f), new Vector3(dx1 - ix0, 0.04f, dz1 - dz0));
                foreach (float lz in new[] { dz0 + 0.04f, dz1 - 0.04f }) brass.Box(new Vector3(dx1 - 0.04f, y + 0.37f, lz), new Vector3(0.03f, 0.72f, 0.03f));
                float my2 = y + 1.0f, my3 = y + 1.85f, mxl = ix0 + 0.012f;
                mirror.Quad(new Vector3(mxl, my2, dz0 + 0.1f), new Vector3(mxl, my2, dz1 - 0.1f), new Vector3(mxl, my3, dz1 - 0.1f), new Vector3(mxl, my3, dz0 + 0.1f), Vector3.right);
                for (int k = 0; k < 5; k++)
                {
                    float bz = Mathf.Lerp(dz0 + 0.06f, dz1 - 0.06f, k / 4f);
                    ceramic.Sphere(new Vector3(ix0 + 0.05f, my3 + 0.06f, bz), 0.035f, 10, 6);
                }
                brass.Rod(new Vector3(dx1 + 0.35f, y, (dz0 + dz1) * 0.5f), new Vector3(dx1 + 0.35f, y + 0.42f, (dz0 + dz1) * 0.5f), 0.03f, 0.03f, 8);
                lacquer.Rod(new Vector3(dx1 + 0.35f, y + 0.42f, (dz0 + dz1) * 0.5f), new Vector3(dx1 + 0.35f, y + 0.48f, (dz0 + dz1) * 0.5f), 0.19f, 0.19f, 16);
                // A small brass tray on the table marks the place of the document.
                brass.Box(new Vector3(ix0 + 0.27f, y + 0.77f, (dz0 + dz1) * 0.5f), new Vector3(0.34f, 0.015f, 0.42f));
                Solid(props, "Solid_Dressing_Table", Box(new Vector3(ix0, y, dz0), new Vector3(dx1, y + 0.78f, dz1)));
                Spot(story, LoreSpot, new Vector3(ix0 + 0.27f, y + 0.79f, (dz0 + dz1) * 0.5f), "the lore document (Bruno, round 610): on the brass tray of the dressing table");
            }

            lacquer.Put(props.gameObject, $"R610_{id}_lacquer", Lacquer);
            brass.Put(props.gameObject, $"R610_{id}_brass", Brass);
            ceramic.Put(props.gameObject, $"R610_{id}_ceramic", Ceramic);
            mirror.Put(props.gameObject, $"R610_{id}_mirror", Mirror, false);
            stone.Put(props.gameObject, $"R610_{id}_stone", Act1Art.Surface("terrazzo", id, new Color(0.96f, 0.95f, 0.93f), null, "r610_counter"));
            veneer.Put(props.gameObject, $"R610_{id}_veneer", wood);
            if (towel.Triangles > 0) towel.Put(props.gameObject, $"R610_{id}_towels", Towel);

            // The light: two warm ceiling lamps (the hall's warm white), clean and bright.
            Color warm = new Color(1f, 0.9f, 0.76f);
            float lx = (ix0 + ix1) * 0.5f;
            Lamp(room, $"Lamp_{id}_0", new Vector3(lx, y + BathHeight, iz0 + (iz1 - iz0) * 0.3f), warm, 0.9f);
            Lamp(room, $"Lamp_{id}_1", new Vector3(lx, y + BathHeight, iz0 + (iz1 - iz0) * 0.72f), warm, 0.9f);

            // The cameras: c0 from the south-east (west room) or south-west corner, high, sees the stalls and the vanity; c1 from the
            // north corner by the stalls sees the doorway.
            float cy = y + BathHeight - 0.35f;
            Vector3 a = new Vector3(ladies ? ix0 + 0.3f : ix1 - 0.3f, cy, iz0 + 0.3f), b = new Vector3(ladies ? ix1 - 0.3f : ix1 - 0.3f, cy, iz1 - 0.3f);
            if (!ladies) b = new Vector3(ix1 - 0.25f, cy, iz1 - 0.25f);
            Vector3 lookA = new Vector3(ladies ? ix1 - 1.4f : ix0 + 1.4f, y + 0.8f, iz1 - 1.5f), lookB = new Vector3(o.x + doorX - (ladies ? 1.2f : 0.6f), y + 0.8f, iz0 + 0.8f);
            TwoCameras(room, g18.id, a, lookA, b, lookB, 74f, splitAlongZ: true);
            Act1PlayFixes.Unhide(room.GetComponentsInChildren<Renderer>(true));
            return room;
        }

        /// <summary>An empty marker where Bruno puts a thing later (it shows as a gizmo in the editor, nothing in the game).</summary>
        private static void Spot(Transform story, string name, Vector3 at, string note)
        {
            var go = new GameObject(name);
            go.transform.SetParent(story, false);
            go.transform.position = at;
            Log.Add($"{name} at {at:F2}: {note}");
        }

        // ── 2. The clinic ───────────────────────────────────────────

        private static Room Clinic(Room g13b)
        {
            Room room = NewRoom(g13b, ClinicId, ClinicTitle, ClinicRect, ClinicHeight);
            Material wall = Act1Art.Surface("white_panel", ClinicId), floor = Act1Art.Surface("vinyl_speckle", ClinicId, new Color(0.86f, 0.9f, 0.94f));
            Material ceiling = Act1Art.Surface("ceiling_tile", ClinicId);
            // G1's west wall box (plan x 0, z -0.15 to 5.15) is the clinic's east wall there: the clinic's own box fills only the rest.
            Shell(room, wall, floor, ceiling, 2.4f, 2.0f, 2.4f, skipEast: new Vector2(0f, 5.15f));
            SouthFace(room, ClinicDoorX, DoorWidth, wall, 2.4f);
            Vector3 o = room.transform.position;
            float wl = DemoRoom.Wall, y = o.y;
            float ix0 = o.x + ClinicRect.x + wl * 0.5f, ix1 = o.x + ClinicRect.z - wl * 0.5f, iz0 = o.z + ClinicRect.y + wl * 0.5f, iz1 = o.z + ClinicRect.w - wl * 0.5f;
            Transform props = room.transform.Find("[Props]");
            // The exam couch along the west wall, its head to the north; the privacy screen at its foot.
            GameObject couch = Stock(props, "exam_table", "Look_Exam_Couch", new Vector3(ix0 + 0.45f, y, iz0 + 3.2f), 0f);
            Snap(couch, west: ix0);
            GameObject screen = Stock(props, "privacy_screen", "Look_Privacy_Screen", new Vector3(ix0 + 0.75f, y, iz0 + 1.7f), 0f);
            // The sink on the north wall, east of the couch.
            GameObject sink = Stock(props, "sink", "Look_Sink", new Vector3(ix0 + 2.0f, y, iz1 - 0.45f), 180f);
            Snap(sink, north: iz1);
            // The doctor's desk on the east wall with the computer; the doctor's chair, the patient's chair.
            GameObject desk = Stock(props, "plain_desk", "Look_Doctor_Desk", new Vector3(ix1 - 0.4f, y, iz0 + 2.4f), 270f);
            Snap(desk, east: ix1);
            if (desk != null)
            {
                Bounds db = Act1Audit.Bounds(desk);
                Stock(props, "desktop_computer", "Look_Desktop_Computer", new Vector3(db.center.x + 0.08f, db.max.y, db.center.z + 0.15f), 270f, solid: false);
                Stock(props, "office_chair", "Look_Doctor_Chair", new Vector3(db.min.x - 0.45f, y, db.center.z), 90f, solid: false);
                Stock(props, "office_chair", "Look_Patient_Chair", new Vector3(db.min.x - 0.25f, y, db.min.z - 0.55f), 20f, solid: false);
            }
            GameObject cab = Stock(props, "file_cabinet", "Look_Cabinet", new Vector3(ix1 - 0.3f, y, iz1 - 0.35f), 270f);
            Snap(cab, east: ix1, north: iz1);
            Stock(props, "wall_clock", "Look_Wall_Clock", new Vector3(ix0 + 3.0f, y + 2.05f, iz1 - 0.03f), 180f, solid: false);
            // The light: one clean clinical lamp.
            Lamp(room, "Lamp_G24_0", new Vector3((ix0 + ix1) * 0.5f, y + ClinicHeight, (iz0 + iz1) * 0.5f), new Color(0.94f, 0.97f, 1f), 1f);
            // The cameras: c0 from the north-east corner sees the doorway and the couch; c1 from the south-east sees the sink and the desk.
            float cy = y + ClinicHeight - 0.35f;
            TwoCameras(room, g13b.id, new Vector3(ix1 - 0.25f, cy, iz0 + 0.3f), new Vector3(ix0 + 1.0f, y + 0.8f, iz1 - 1.2f),
                new Vector3(ix1 - 0.25f, cy, iz1 - 0.3f), new Vector3(ix0 + 1.3f, y + 0.8f, iz0 + 0.9f), 76f, splitAlongZ: true);
            Act1PlayFixes.Unhide(room.GetComponentsInChildren<Renderer>(true));
            return room;
        }

        // ── 3. The entrance hall G13b ───────────────────────────────

        private static string Entrance(Room g13b, Room g1)
        {
            Transform props = Props(g13b);
            for (Transform t = props.Find(EntranceGroup); t != null; t = props.Find(EntranceGroup)) Object.DestroyImmediate(t.gameObject);
            var group = new GameObject(EntranceGroup).transform;
            group.SetParent(props, false);
            Vector3 o = g13b.transform.position;
            float y = o.y;
            Vector3 P(float x, float h, float z) => o + new Vector3(x, h, z);
            var notes = new List<string>();
            var steel = new Mesh399(1.2f); var white = new Mesh399(1.2f); var wood = new Mesh399(1.2f); var glass = new Mesh399(1f); var brass = new Mesh399(1f);

            // The slides: a steel header from post 1 to post 5 (the post at x 3 stands on it), two glass leaves on a track in front of
            // the posts, an AutoSlidingDoor that opens for her and for any figure on the NavMesh.
            float zf = -0.42f, hx0 = 0.89f, hx1 = 5.11f;
            steel.Box(P((hx0 + hx1) * 0.5f, SlidesHead + 0.15f, -0.27f), new Vector3(hx1 - hx0, 0.3f, 0.3f));
            steel.Box(P(SlidesX, SlidesHead + 0.06f, zf), new Vector3(2.0f * SlidesWidth + 0.2f, 0.12f, 0.12f)); // the track
            var slides = new GameObject(SlidesName).transform;
            slides.SetParent(group, false);
            slides.position = P(SlidesX, 0f, zf);
            var leaves = new List<Transform>();
            Material frameM = Steel, paneM = GlassClear;
            foreach (int k in new[] { -1, 1 })
            {
                var leaf = new GameObject(k < 0 ? "Leaf_W" : "Leaf_E").transform;
                leaf.SetParent(slides, false);
                leaf.position = P(SlidesX + k * SlidesWidth * 0.25f, 0f, zf);
                float lw = SlidesWidth * 0.5f, lh = SlidesHead - 0.02f;
                var fr = new Mesh399(1f);
                var pane = new Mesh399(1f);
                Vector3 c = leaf.position;
                fr.Box(c + new Vector3(0f, 0.06f, 0f), new Vector3(lw, 0.12f, 0.05f));
                fr.Box(c + new Vector3(0f, lh - 0.04f, 0f), new Vector3(lw, 0.08f, 0.05f));
                fr.Box(c + new Vector3(-lw * 0.5f + 0.03f, lh * 0.5f, 0f), new Vector3(0.06f, lh, 0.05f));
                fr.Box(c + new Vector3(lw * 0.5f - 0.03f, lh * 0.5f, 0f), new Vector3(0.06f, lh, 0.05f));
                pane.Box(c + new Vector3(0f, lh * 0.5f + 0.02f, 0f), new Vector3(lw - 0.1f, lh - 0.2f, 0.012f));
                GameObject f = fr.Put(leaf.gameObject, $"R610_slides_frame_{(k < 0 ? "W" : "E")}", frameM);
                GameObject p = pane.Put(leaf.gameObject, $"R610_slides_pane_{(k < 0 ? "W" : "E")}", paneM, false);
                foreach (GameObject g in new[] { f, p }) GameObjectUtility.SetStaticEditorFlags(g, 0);
                BoxCollider bc = leaf.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, lh * 0.5f, 0f);
                bc.size = new Vector3(lw, lh, 0.06f);
                NavMeshModifier mod = leaf.gameObject.AddComponent<NavMeshModifier>();
                mod.ignoreFromBuild = true;
                leaves.Add(leaf);
            }
            AutoSlidingDoor auto = slides.gameObject.AddComponent<AutoSlidingDoor>();
            auto.leaves = leaves.ToArray();
            auto.openOffsets = new[] { Vector3.left * (SlidesWidth * 0.5f - 0.05f), Vector3.right * (SlidesWidth * 0.5f - 0.05f) };
            auto.senseCentre = new Vector3(0f, 1.1f, 0.4f);   // from 2.5 m into G13b to 3.3 m into G1
            auto.senseSize = new Vector3(SlidesWidth + 0.6f, 2.2f, 5.8f);
            EditorUtility.SetDirty(auto);
            notes.Add("the slides");

            // The reception desk by the street door: a counter of dark veneer with a stone top and a raised ledge, its front to the north;
            // the staff side to the south with a chair, a monitor and a desk phone.
            float rx0 = -3.55f, rx1 = -0.95f, rz = -6.85f;
            wood.Box(P((rx0 + rx1) * 0.5f, 0.55f, rz), new Vector3(rx1 - rx0, 1.1f, 0.12f));                 // the front
            wood.Box(P(rx1 - 0.06f, 0.55f, rz - 0.45f), new Vector3(0.12f, 1.1f, 0.9f));                      // the east end
            wood.Box(P((rx0 + rx1) * 0.5f, 0.74f, rz - 0.42f), new Vector3(rx1 - rx0, 0.04f, 0.72f));        // the work top
            white.Box(P((rx0 + rx1) * 0.5f, 1.12f, rz + 0.02f), new Vector3(rx1 - rx0 + 0.1f, 0.04f, 0.34f)); // the ledge
            Solid(group, "Solid_Reception", Box(P(rx0, 0f, rz - 0.9f), P(rx1, 1.15f, rz + 0.2f)));
            Stock(group, "monitor", "Look_Reception_Monitor", P(-2.6f, 0.76f, rz - 0.4f), 0f, solid: false);
            Stock(group, "monitor", "Look_Reception_Monitor_2", P(-1.6f, 0.76f, rz - 0.4f), 0f, solid: false);
            Stock(group, "desk_phone", "Look_Reception_Phone", P(-3.15f, 0.76f, rz - 0.35f), 20f, solid: false);
            Stock(group, "office_chair", "Look_Reception_Chair", P(-2.1f, 0f, rz - 1.25f), 0f, solid: false);
            // The queue barrier: two posts and one belt (the model is one post with its belt out to one side; the second post stands
            // at the belt's end, turned round, its belt over the first). North of the trolley (Bruno, round 610: "looks weird without
            // the other pole").
            Stock(group, "queue_barrier", "Look_Queue_Barrier", P(-2.25f, 0f, rz + 1.95f), 0f);
            Stock(group, "queue_barrier", "Look_Queue_Barrier_2", P(-2.25f, 0f, rz + 1.95f), 180f);
            GameObject recSign = RoomKit.Sign(group.gameObject, "Sign_R610_Reception", ReceptionSign, P((rx0 + rx1) * 0.5f, 0.6f, rz + 0.075f), Vector3.forward, new Vector2(1.4f, 0.22f), 40);
            notes.Add("the reception desk");

            // Three kiosks against the south wall, east of the G13 door: a white pedestal, a tilted screen, a ticket slot.
            Material kioskScreen = Screen("kiosk", "T_R610_kiosk_screen", 0.9f);
            var face = new Mesh399(1f);
            for (int i = 0; i < 3; i++)
            {
                float kx = 1.55f + i * 0.85f, kz = -8.45f;
                white.Box(P(kx, 0.55f, kz), new Vector3(0.56f, 1.1f, 0.4f));
                white.Box(P(kx, 1.32f, kz - 0.02f), new Vector3(0.6f, 0.62f, 0.12f), Quaternion.Euler(-18f, 0f, 0f));
                Quaternion tilt = Quaternion.Euler(-18f, 0f, 0f);
                Vector3 c = P(kx, 1.32f, kz + 0.045f);
                Vector3 ax = Vector3.right * 0.24f, ay = tilt * Vector3.up * 0.28f, n = tilt * Vector3.forward;
                face.Picture(c + ax - ay + n * 0.02f, c - ax - ay + n * 0.02f, c - ax + ay + n * 0.02f, c + ax + ay + n * 0.02f, n); // a: the bottom left seen from the north
                steel.Box(P(kx, 0.92f, kz + 0.205f), new Vector3(0.18f, 0.02f, 0.02f)); // the ticket slot
                Solid(group, $"Solid_Kiosk_{i}", Box(P(kx - 0.3f, 0f, kz - 0.22f), P(kx + 0.3f, 1.6f, kz + 0.22f)));
            }
            face.Put(group.gameObject, "R610_kiosk_screens", kioskScreen, false);
            notes.Add("three kiosks");

            // Three rows of attached seats (the waiting_seats model, two to a row), facing north to the screens, the clinic and the slides.
            int seats = 0;
            foreach (float rzs in new[] { -6.3f, -4.65f, -3.0f })
                foreach (float rxs in new[] { 3.25f, 5.75f })
                {
                    GameObject s = Stock(group, "waiting_seats", $"Look_Row_Seats_{seats}", P(rxs, 0f, rzs), 0f);
                    if (s != null) seats++;
                }
            notes.Add(seats + " seat units in rows");

            // Two queue screens hung from the roof on steel rods over the rows, facing south (the seats).
            Material board = Screen("queue_board", "T_R610_queue_board", 1.0f);
            var boards = new Mesh399(1f);
            foreach (float sx in new[] { 3.25f, 6.75f })
            {
                float sz = -1.6f, sy0 = 2.75f, sy1 = 3.75f, sw2 = 0.89f;
                steel.Box(P(sx, (sy0 + sy1) * 0.5f, sz + 0.05f), new Vector3(sw2 * 2f + 0.08f, sy1 - sy0 + 0.08f, 0.08f));
                Vector3 c = P(sx, (sy0 + sy1) * 0.5f, sz - 0.0f);
                boards.Picture(c + new Vector3(-sw2, -0.5f, -0.002f), c + new Vector3(sw2, -0.5f, -0.002f), c + new Vector3(sw2, 0.5f, -0.002f), c + new Vector3(-sw2, 0.5f, -0.002f), Vector3.back); // a: the bottom left seen from the south
                float roofY = 4.2f + 3f * (Mathf.Abs(sz) / 4.5f);
                foreach (float k in new[] { -0.6f, 0.6f }) steel.Rod(P(sx + k, sy1 + 0.04f, sz + 0.05f), P(sx + k, roofY, sz + 0.05f), 0.015f, 0.015f, 6);
            }
            boards.Put(group.gameObject, "R610_queue_boards", board, false);
            notes.Add("two queue screens");

            // Two vending machines against the east wall, south of the G5 door: the drinks fridge of the R1 shop (P76a, Bruno's pick),
            // its glass front to the west (Bruno, round 610: "there is already a vending machine object, use it").
            foreach ((float vz, string vn) in new[] { (-7.45f, "Look_Vending_0"), (-6.6f, "Look_Vending_1") })
            {
                GameObject v = Stock(group, "drinks_fridge", vn, P(11.4f, 0f, vz), 270f);
                Snap(v, east: o.x + 11.85f);
            }
            notes.Add("two vending machines");

            steel.Put(group.gameObject, "R610_G13b_steel", Steel);
            white.Put(group.gameObject, "R610_G13b_white", WhiteSteel);
            wood.Put(group.gameObject, "R610_G13b_wood", Act1Art.Surface("wood_veneer", "G13b", new Color(0.4f, 0.26f, 0.19f), null, "dark"));
            if (recSign != null) Act1Signs.DressNew(new[] { recSign.GetComponent<SignWords>() }.Where(s => s != null), Art + "/Signs");
            Act1PlayFixes.Unhide(group.GetComponentsInChildren<Renderer>(true));
            return "G13b: " + string.Join(", ", notes);
        }

        // ── The camera passes on the touched rooms ──────────────────

        public static readonly string[] Touched = { "G18", MenId, LadiesId, "G13b", ClinicId, "G1" };

        /// <summary>The frame passes of the build on the touched rooms (as Act1InductionRoom.Reframe): the reframe, the 180 rule, the exits.</summary>
        private static List<string> Cameras()
        {
            GameObject world = GameObject.Find("[World]");
            Room[] all = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var owners = all.Where(r => Touched.Contains(r.id)).Select(r => (r.gameObject, r.id)).ToList();
            var lines = new List<string>();
            var added = Touched.Where(id => DemoRoom.FrameRule.Add(id)).ToList();
            GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
            try
            {
                // The new rooms only: the reframe of the old rooms stays as it is (their things did not move, but the bake of the doorways did).
                var fresh = owners.Where(o => o.id == MenId || o.id == LadiesId || o.id == ClinicId).ToList();
                lines.AddRange(Act1Cameras.Reframe(fresh, "round 610").Select(l => "reframed " + l));
                if (world != null) lines.AddRange(Act1Cameras.FixFlips(world, fresh, "round 610", keepAll: true).Select(l => "180 rule " + l));
                if (world != null) lines.AddRange(Act1Cameras.ExitsAndFrames(Wrap(all.Where(r => Touched.Contains(r.id))), world).Select(l => "exits " + l));
            }
            finally
            {
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                foreach (string id in added) DemoRoom.FrameRule.Remove(id);
            }
            foreach (FixedCamera c in owners.SelectMany(o => o.Item1.GetComponentsInChildren<FixedCamera>(true)))
                lines.Add($"{c.name} {DemoRoom.PoseText(c)} fill {DemoRoom.Fill(c.GetComponentInParent<Room>(true).id, c.transform.position, c.transform.rotation, c.fieldOfView, 1 << LayerMask.NameToLayer("Default")):P0}");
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

        /// <summary>The routes of round 610 on the new NavMesh: each a path and its length (the tests walk them in play).</summary>
        public static readonly (string name, string from, Vector3 a, string to, Vector3 b)[] Routes =
        {
            ("street to the slides and the landing", "G13b", new Vector3(-3.2f, 0f, -4.5f), "G1", new Vector3(2.5f, 0f, 2.5f)),
            ("street to the clinic", "G13b", new Vector3(-3.2f, 0f, -4.5f), ClinicId, new Vector3(-2.0f, 0f, 3.0f)),
            ("the aisle to the clinic", "G13b", new Vector3(8.0f, 0f, -4.0f), ClinicId, new Vector3(-1.2f, 0f, 2.0f)),
            ("hall to the gentlemen", "G18", new Vector3(43.5f, 0f, 10.0f), MenId, new Vector3(40.8f, 0f, 15.0f)),
            ("hall to the ladies", "G18", new Vector3(47.0f, 0f, 9.5f), LadiesId, new Vector3(46.0f, 0f, 15.0f)),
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
                bool sa = NavMesh.SamplePosition(wa, out NavMeshHit ha, 1.5f, NavMesh.AllAreas), sb = NavMesh.SamplePosition(wb, out NavMeshHit hb, 1.5f, NavMesh.AllAreas);
                var path = new NavMeshPath();
                bool ok = sa && sb && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                float len = 0f;
                for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                lines.Add($"{name}: {(ok ? "OK" : "NO PATH")} {len:0.0} m (sample {sa}/{sb})");
            }
            return lines;
        }

        /// <summary>The build (Act1World, in the art pass before the last NavMesh bake): the same patch on the built world.</summary>
        public static void World(GameObject world) { Log.Clear(); Debug.Log("[Act1Round610] " + Apply()); foreach (string l in Log) Debug.Log("[Act1Round610] " + l); }
    }
}
#endif
