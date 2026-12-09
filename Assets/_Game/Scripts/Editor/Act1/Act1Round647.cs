#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Rounds 647, 648 and 656 (Bruno, 2026-12-08 and 2026-12-09, CANON), in the build (Act1World, after Act1InteractLight.World) and on
    /// the saved scenes with no rebuild:
    /// - L4, the whiteboard of W11: SCHEDULED, 31 DEC, 06:00 (the item from the row L4, DemoItems.BoardWords; the board's own words).
    /// - X1, the car park: the mother's bay on the way to the Corvo. A reserved sign (FAMILY OBSERVATION, DE HOMEM-CRISTO), the bay
    ///   empty, its asphalt dry inside the lines while the rain wets the rest. Visual only: no collider on the walk, the NavMesh as it was.
    /// - G9, the security office: Stevens' chair empty, his desk microphone still bent toward it, half a sandwich on a paper on the
    ///   desk, and one monitor shows the empty cell H1 (a render of the cell from a corner, in the look of a security feed).
    /// - H1 and H4, the wake in the new order: the tableau of the Theater through the clear walls (WakeTableau: the nurse in red lays
    ///   out the tray, sets the arms, checks a clipboard, goes back into the booth), then the pull, then the frame alarm and Stevens'
    ///   speech on the speaker (take C, DemoHold.StevensSteps; subtitles only, no voice yet).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round647.Patch (safe to run again).
    /// The feed picture: GlorifiedBody.Editor.Act1.Act1Round647.RenderCellFeed (a raw render; production cctv_feed.py makes the look).
    /// </summary>
    public static class Act1Round647
    {
        public const string ArtFolder = "Assets/_Game/Art/Rooms/Act1_Round647";
        public const string FeedTexture = ArtFolder + "/T_G9_cell_feed.png";
        public static readonly List<string> Log = new List<string>();

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Apply();
                Debug.Log($"[Act1Round647] {scene.name}:\n  " + string.Join("\n  ", Log));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build (Act1World.Build, after Act1InteractLight.World).</summary>
        public static void World(GameObject world)
        {
            Apply();
            foreach (string line in Log) Debug.Log("[Act1Round647] " + line);
        }

        /// <summary>Everything on the open scene. Each part says what it did in Log.</summary>
        public static void Apply()
        {
            Log.Clear();
            Directory.CreateDirectory(ArtFolder);
            Log.Add(Board());
            Log.Add(Bay());
            Log.Add(Office());
            Log.Add(Wake());
        }

        private static IEnumerable<T> All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        private static Room RoomOf(string id) => All<Room>().FirstOrDefault(r => r.id == id);
        private static Transform Part(Room r, string part) => r != null ? r.transform.Find(part) : null;
        private static Transform Find(Room r, string name) => r == null ? null : r.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static GameObject Fresh(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>A piece of a built prop: a primitive with no collider, a material, not static (nothing bakes it).</summary>
        private static GameObject Piece(GameObject parent, string name, PrimitiveType type, Vector3 at, Quaternion rot, Vector3 size, Material m, bool shadow = true)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.name = name;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent.transform, false);
            p.transform.SetPositionAndRotation(at, rot);
            p.transform.localScale = size;
            Renderer r = p.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        // ── L4: the whiteboard of W11 (round 647, item 3) ───────────────

        /// <summary>
        /// The words on the board (Act1Logs.Board calls it at the build): the board's own words, no title. The column CORES (round 123,
        /// its place PROPOSED) stands to the right of the main block, one name a line.
        /// </summary>
        public static void BoardText(GameObject sign, ItemDefinition item)
        {
            foreach (Transform c in sign.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
            OnTheSheet(sign.transform);
            string body = (item != null ? item.logText ?? "" : "").Trim();
            int cores = body.IndexOf("CORES:", System.StringComparison.Ordinal);
            string main = cores > 0 ? body.Substring(0, cores).Trim() : body;
            string column = cores > 0 ? body.Substring(cores).Trim() : "";
            column = Regex.Replace(column, @"^CORES:\s*", "CORES:\n");
            column = Regex.Replace(column, @"\.\s+", ".\n").Trim();
            Color ink = new Color(0.05f, 0.09f, 0.34f);
            TextMeshPro a = SignText.Make(sign, "Words", main, new Vector2(0.64f, 0.55f), SignText.Face.Arimo, ink, true, true, 0.055f);
            a.alignment = TextAlignmentOptions.TopLeft;
            a.transform.localPosition = new Vector3(-0.155f, 0f, 0f);
            TextMeshPro b = null;
            if (column.Length > 0)
            {
                b = SignText.Make(sign, "Words_Cores", column, new Vector2(0.27f, 0.55f), SignText.Face.Arimo, ink, true, true, 0.055f);
                b.alignment = TextAlignmentOptions.TopLeft;
                b.transform.localPosition = new Vector3(0.335f, 0f, 0f);
                float size = Mathf.Min(a.fontSize, b.fontSize);
                a.fontSize = b.fontSize = size;
                b.ForceMeshUpdate(true, true);
            }
            a.ForceMeshUpdate(true, true);
            foreach (TextMeshPro t in new[] { a, b }.Where(t => t != null))
            {
                Act1Logs.InkText(t);
                t.transform.localRotation = Quaternion.Euler(0f, 0f, 1.2f);
                t.gameObject.isStatic = false;
                EditorUtility.SetDirty(t);
            }
        }

        /// <summary>
        /// The board hangs a little turned from the wall: the words lie on its white sheet, not on the plane of the wall (the left of
        /// the text went behind the sheet). The sheet is the largest face of the whiteboard model that looks out to the room.
        /// </summary>
        private static void OnTheSheet(Transform sign)
        {
            Vector3 viewer = -sign.forward;
            MeshRenderer board = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(m => m.enabled && m.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && (m.bounds.ClosestPoint(sign.position) - sign.position).magnitude < 0.5f
                    && (m.name + " " + f.sharedMesh.name + " " + (m.transform.parent != null ? m.transform.parent.name : "")).ToLowerInvariant().Contains("board"))
                .OrderBy(m => (m.bounds.center - sign.position).sqrMagnitude).FirstOrDefault();
            if (board == null) return;
            Mesh mesh = board.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices;
            int[] tri = mesh.triangles;
            Matrix4x4 w = board.transform.localToWorldMatrix;
            float best = 0f;
            Vector3 n = Vector3.zero, at = Vector3.zero;
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = w.MultiplyPoint3x4(v[tri[i]]), b = w.MultiplyPoint3x4(v[tri[i + 1]]), c = w.MultiplyPoint3x4(v[tri[i + 2]]);
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = cross.magnitude * 0.5f;
                if (area < 1e-5f) continue;
                Vector3 nn = cross.normalized;
                if (Vector3.Dot(nn, viewer) < 0.85f || area <= best) continue;
                best = area; n = nn; at = (a + b + c) / 3f;
            }
            if (best <= 0f) return;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
            sign.rotation = Quaternion.LookRotation(-n, up);
            sign.position = sign.position - Vector3.Dot(sign.position - at, n) * n + n * 0.004f; // 4 mm off the sheet
        }

        private static string Board()
        {
            ItemDefinition item = DemoItems.L4(); // the asset from the row L4 of §8 (DemoItems.BoardWords)
            Transform sign = All<Transform>().FirstOrDefault(t => t.name == "Look_L4_Words");
            Vector3 was = sign != null ? -sign.forward : Vector3.zero;
            if (sign == null) return $"L4 item '{item.logText.Split('\n')[0]}', no board in this scene";
            BoardText(sign.gameObject, item);
            string shown = string.Join(" | ", sign.GetComponentsInChildren<TextMeshPro>(true).Select(t => t.text.Replace("\n", " ")));
            return $"L4 board (on the sheet, facing {(-sign.forward):F2}, {Vector3.Angle(was, -sign.forward):0.0} degrees from the wall plane): {shown}";
        }

        // ── X1: the mother's bay (round 656, item 2) ───────────────────

        /// <summary>The words of the reserved sign (PROPOSED: the written form of round 165; the writer or Bruno can change them).</summary>
        public const string BayWords = "RESERVED\nFAMILY OBSERVATION\nDE HOMEM-CRISTO";
        public const float AsphaltTile = 3f; // Act1Art.Tiles["asphalt"]: metres a tile

        /// <summary>
        /// The mother's bay: a bay along the south wall of the car park, on her way from the door to the Corvo (she walks the lane through
        /// it). Painted lines, the reserved sign on the wall over it, and inside the lines the asphalt dry (a copy of the asphalt, light and
        /// matt) while the rest of the floor is wet (a copy, dark and glossy: the rain of X1 is a sound bed, so the wet is in the material).
        /// No collider and no NavMesh change: the lines and the patch are 2 to 4 mm over the floor.
        /// </summary>
        private static string Bay()
        {
            Room x1 = RoomOf("X1");
            if (x1 == null) return "X1: not in this scene";
            Transform props = Part(x1, "[Props]"), shell = Part(x1, "[Room]");
            Transform corvo = props != null ? props.Find("Car_Human_Model") ?? props.Find("Car_Human") : null;
            Transform west = props != null ? props.Find("Car_West_65_Model") ?? props.Find("Car_West_65") : null;
            Transform wall = shell != null ? shell.Find("Wall_S_0") : null;
            if (corvo == null || west == null || wall == null) return "X1: no Corvo, west car or south wall";
            float floorY = x1.BaseY;
            float wallZ = wall.GetComponent<Renderer>().bounds.max.z;
            float x0 = Act1Audit.Bounds(west.gameObject).center.x - 1.2f, x1e = Act1Audit.Bounds(corvo.gameObject).min.x - 0.25f;
            float z0 = wallZ + 0.04f, z1 = wallZ + 2.0f;
            GameObject bay = Fresh(props, "Family_Bay");
            bay.transform.position = new Vector3((x0 + x1e) * 0.5f, floorY, (z0 + z1) * 0.5f);
            // The rest of the floor is wet: every flat asphalt face of the room takes the wet copy.
            Material wet = Act1Art.Surface("asphalt", "X1", new Color(0.36f, 0.37f, 0.4f), 0.82f, "wet");
            int wetFaces = 0;
            foreach (Renderer r in x1.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(bay.transform) || r.sharedMaterial == null) continue;
                bool asphalt = r.sharedMaterial.name == "M_Shared_asphalt" || r.sharedMaterial == wet;
                if (!asphalt || r.bounds.size.y > 0.2f || r.bounds.center.y > floorY + 0.2f) continue;
                r.sharedMaterial = wet;
                wetFaces++;
            }
            // Inside the lines: dry (the plain asphalt, lighter, matt), in the floor's own scale.
            Material dry = Act1Art.Surface("asphalt", "X1", new Color(1.45f, 1.43f, 1.4f), 0.02f, "dry");
            float len = x1e - x0 - 0.1f, depth = z1 - z0 - 0.05f;
            dry.SetTextureScale("_BaseMap", new Vector2(len / AsphaltTile, depth / AsphaltTile));
            dry.SetTextureOffset("_BaseMap", new Vector2(((x0 + 0.05f) / AsphaltTile) % 1f, (z0 / AsphaltTile) % 1f));
            EditorUtility.SetDirty(dry);
            Piece(bay, "Bay_Dry", PrimitiveType.Quad, new Vector3((x0 + x1e) * 0.5f, floorY + 0.002f, z0 + depth * 0.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(len, depth, 1f), dry, false);
            // The lines: clean white paint (round 452 era: the hospital is working, no grunge).
            Material paint = Act1Art.LitColour("x1_bay_paint", new Color(0.86f, 0.86f, 0.82f), 0.3f);
            const float w = 0.1f, h = 0.004f;
            Piece(bay, "Bay_Line_Front", PrimitiveType.Cube, new Vector3((x0 + x1e) * 0.5f, floorY + h * 0.5f, z1), Quaternion.identity, new Vector3(x1e - x0 + w, h, w), paint, false);
            Piece(bay, "Bay_Line_W", PrimitiveType.Cube, new Vector3(x0, floorY + h * 0.5f, (z0 + z1) * 0.5f), Quaternion.identity, new Vector3(w, h, z1 - z0), paint, false);
            Piece(bay, "Bay_Line_E", PrimitiveType.Cube, new Vector3(x1e, floorY + h * 0.5f, (z0 + z1) * 0.5f), Quaternion.identity, new Vector3(w, h, z1 - z0), paint, false);
            // The reserved sign on the wall over the bay, the plate of the Coda (Act1Signs: X1 takes Plate.Coda).
            GameObject sign = RoomKit.Sign(props.gameObject, "Sign_Family_Bay", BayWords, new Vector3((x0 + x1e) * 0.5f, floorY + 1.75f, wallZ + 0.03f), Vector3.forward, new Vector2(1.1f, 0.55f), 64);
            sign.transform.SetParent(bay.transform, true);
            Act1Signs.DressNew(new[] { sign.GetComponent<SignWords>() }, Act1Details.MeshFolder + "/Signs647");
            foreach (Collider c in bay.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Transform t in bay.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            return $"X1 bay x {x0:0.00}..{x1e:0.00}, z {z0:0.00}..{z1:0.00} (dry {len:0.00} x {depth:0.00} m), {wetFaces} floor faces wet, sign '{sign.GetComponent<SignWords>().words.Replace('\n', '/')}' plate {sign.GetComponent<SignWords>().plate}";
        }

        // ── G9: the empty chair (round 656, item 3) ─────────────────────

        public const string FeedMaterial = ArtFolder + "/M_G9_cell_feed.mat";

        /// <summary>
        /// The security office as Stevens left it: the chair empty, a gooseneck desk microphone still bent toward it, half a sandwich on
        /// its paper, and one monitor (not the middle one: the AZOTH plate is on it) with the empty cell H1 in the look of the feeds.
        /// The microphone and the sandwich are built here (PLACEHOLDERS: no kit or library model of either).
        /// </summary>
        private static string Office()
        {
            Room g9 = RoomOf("G9");
            if (g9 == null) return "G9: not in this scene";
            Transform props = Part(g9, "[Props]");
            Transform desk = props != null ? props.Find("Desk") : null;
            Transform chair = props != null ? props.Find("Security_Chair") : null;
            if (desk == null || chair == null) return "G9: no desk or chair";
            // The desk as it stands (the model of Desk/Intact: the breakable desk swaps it for its debris, and the things on it go too).
            Transform intact = desk.Find("Intact");
            Transform model = desk.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Desk_Model");
            Bounds db = Act1Audit.Bounds((model ?? desk).gameObject);
            Transform log = props.Find("L5_Logbook");
            float top = model != null ? db.max.y : log != null ? log.GetComponent<Collider>().bounds.min.y : db.max.y;
            Vector3 toChair = Mathf.Abs(chair.position.z - db.center.z) > Mathf.Abs(chair.position.x - db.center.x)
                ? new Vector3(0f, 0f, Mathf.Sign(chair.position.z - db.center.z)) : new Vector3(Mathf.Sign(chair.position.x - db.center.x), 0f, 0f); // the front of the desk
            Transform holder = intact != null ? intact : props;
            // The microphone: a weighted base at the back of the desk, between the logbook and the mug, a gooseneck up and over, its head to the chair.
            Vector3 baseAt = new Vector3(db.center.x, top, db.center.z) - toChair * (Mathf.Min(db.size.x, db.size.z) * 0.5f - 0.1f);
            GameObject mic = Fresh(holder, "Desk_Mic");
            mic.transform.position = baseAt;
            Material black = Act1Art.LitColour("g9_mic_black", new Color(0.035f, 0.035f, 0.04f), 0.45f, 0.2f);
            Material foam = Act1Art.LitColour("g9_mic_foam", new Color(0.05f, 0.05f, 0.055f), 0.05f);
            Material steel = Act1Art.LitColour("g9_mic_steel", new Color(0.55f, 0.56f, 0.58f), 0.7f, 0.9f);
            Material red = Act1Art.LitColour("g9_mic_key", new Color(0.55f, 0.05f, 0.04f), 0.5f);
            Piece(mic, "Mic_Base", PrimitiveType.Cylinder, baseAt + Vector3.up * 0.012f, Quaternion.identity, new Vector3(0.13f, 0.012f, 0.13f), black);
            Piece(mic, "Mic_Key", PrimitiveType.Cube, baseAt + Vector3.up * 0.027f + toChair * 0.035f, Quaternion.LookRotation(toChair), new Vector3(0.03f, 0.008f, 0.02f), red);
            Vector3 p0 = baseAt + Vector3.up * 0.025f, p1 = p0 + Vector3.up * 0.32f, p2 = p0 + Vector3.up * 0.36f + toChair * 0.22f;
            Vector3 head = p0 + Vector3.up * 0.2f + toChair * 0.38f;
            Vector3 prev = p0;
            const int segs = 12;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 q = Mathf.Pow(1 - t, 3) * p0 + 3 * Mathf.Pow(1 - t, 2) * t * p1 + 3 * (1 - t) * t * t * p2 + t * t * t * head;
                Vector3 d = q - prev;
                Piece(mic, $"Mic_Neck_{i:00}", PrimitiveType.Cylinder, (prev + q) * 0.5f, Quaternion.FromToRotation(Vector3.up, d.normalized), new Vector3(0.016f, d.magnitude * 0.5f + 0.002f, 0.016f), i % 2 == 0 ? steel : black);
                prev = q;
            }
            Vector3 mouth = new Vector3(chair.position.x, top + 0.45f, chair.position.z); // a seated man's mouth over the desk
            Vector3 aim = (mouth - head).normalized;
            GameObject capsule = Piece(mic, "Mic_Head", PrimitiveType.Capsule, head + aim * 0.045f, Quaternion.FromToRotation(Vector3.up, aim), new Vector3(0.045f, 0.045f, 0.045f), foam);
            // Half a sandwich on its paper, at the right of the desk, by the keyboard side.
            GameObject lunch = Fresh(holder, "Half_Sandwich");
            float end = Mathf.Abs(toChair.z) > 0.5f ? db.max.x : db.max.z;
            Vector3 at = Mathf.Abs(toChair.z) > 0.5f ? new Vector3(end - 0.17f, top, db.center.z) + toChair * 0.16f : new Vector3(db.center.x, top, end - 0.17f) + toChair * 0.16f;
            lunch.transform.position = at;
            Material paper = Act1Art.LitColour("g9_sandwich_paper", new Color(0.93f, 0.91f, 0.86f), 0.15f);
            Material bread = Act1Art.LitColour("g9_sandwich_bread", new Color(0.86f, 0.72f, 0.5f), 0.1f);
            Material crumb = Act1Art.LitColour("g9_sandwich_crumb", new Color(0.95f, 0.9f, 0.78f), 0.05f);
            Material ham = Act1Art.LitColour("g9_sandwich_ham", new Color(0.86f, 0.5f, 0.46f), 0.3f);
            Material leaf = Act1Art.LitColour("g9_sandwich_leaf", new Color(0.42f, 0.62f, 0.24f), 0.3f);
            Piece(lunch, "Paper", PrimitiveType.Cube, at + Vector3.up * 0.0015f, Quaternion.Euler(0f, 17f, 0f), new Vector3(0.26f, 0.003f, 0.22f), paper, false);
            Mesh tri = TriPrism();
            Quaternion turn = Quaternion.Euler(0f, -24f, 0f);
            float y = top + 0.003f;
            foreach ((string n, float h, float inset, Material m, Material face) in new[]
            {
                ("Bread_Low", 0.014f, 0f, bread, crumb), ("Leaf", 0.006f, -0.006f, leaf, leaf), ("Ham", 0.008f, 0.004f, ham, ham), ("Bread_Top", 0.014f, 0f, bread, crumb),
            })
            {
                GameObject layer = new GameObject(n);
                layer.transform.SetParent(lunch.transform, false);
                layer.transform.SetPositionAndRotation(new Vector3(at.x, y, at.z), turn);
                layer.transform.localScale = new Vector3(0.11f - inset, h, 0.11f - inset);
                layer.AddComponent<MeshFilter>().sharedMesh = tri;
                MeshRenderer mr = layer.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { m, face };
                y += h;
            }
            // A bite out of the cut side: no. The cut face shows the crumb and the layers; the crust is the side and the top.
            foreach (Transform t in mic.GetComponentsInChildren<Transform>(true).Concat(lunch.GetComponentsInChildren<Transform>(true))) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            // The feed: a face of the monitor wall, not the middle one, the lowest row, left of the middle.
            string feed = Feed(g9);
            bool nobody = !g9.GetComponentsInChildren<GlorifiedBody.Enemy.EnemySpawn>(true).Any(e => Vector3.Distance(Flat(e.transform.position), Flat(chair.position)) < 0.8f);
            return $"G9 (on {holder.name}, scale {holder.lossyScale:F2}): the mic at {baseAt:F2} head {head:F2} aimed {Vector3.Angle(Flat(aim), Flat(chair.position - head)):0} degrees off the chair; the half sandwich at {at:F2}; {feed}; the chair empty {nobody}";
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>A right triangle prism, 1 x 1 x 1 (legs on x and z, height y), its origin at the right angle: submesh 0 the crust (top, bottom, legs), 1 the cut face.</summary>
        private static Mesh TriPrism()
        {
            string path = ArtFolder + "/SM_G9_sandwich_half.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = "SM_G9_sandwich_half" };
            Vector3 a = new Vector3(-0.33f, 0f, -0.33f), b = new Vector3(0.67f, 0f, -0.33f), c = new Vector3(-0.33f, 0f, 0.67f), up = Vector3.up;
            var v = new List<Vector3>(); var crust = new List<int>(); var cut = new List<int>();
            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s, List<int> into) { int i = v.Count; v.Add(p); v.Add(q); v.Add(r); v.Add(s); into.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            void Tri(Vector3 p, Vector3 q, Vector3 r) { int i = v.Count; v.Add(p); v.Add(q); v.Add(r); crust.AddRange(new[] { i, i + 1, i + 2 }); }
            Tri(a + up, c + up, b + up);   // top
            Tri(a, b, c);                  // bottom
            Quad(a, a + up, b + up, b, crust); // leg on x
            Quad(c, c + up, a + up, a, crust); // leg on z
            Quad(b, b + up, c + up, c, cut);   // the cut, the hypotenuse
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(crust, 0);
            mesh.SetTriangles(cut, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>The face of the monitor wall with the empty cell: a copy of its material with the feed picture (T_G9_cell_feed).</summary>
        private static string Feed(Room g9)
        {
            Transform wall = g9.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Screen_Monitors");
            if (wall == null) return "no monitor wall";
            Renderer[] faces = wall.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("CrtFace")).OrderBy(r => r.name).ToArray();
            if (faces.Length == 0) return "no monitor faces";
            Texture2D pic = AssetDatabase.LoadAssetAtPath<Texture2D>(FeedTexture);
            if (pic == null) return $"no feed picture at {FeedTexture} (run RenderCellFeed and cctv_feed.py)";
            // The lowest row, the face left of the middle one (the AZOTH plate is on the middle face, faces.Length / 2).
            float low = faces.Min(f => f.bounds.center.y);
            Renderer[] row = faces.Where(f => Mathf.Abs(f.bounds.center.y - low) < 0.05f).OrderBy(f => f.bounds.center.x).ToArray();
            Renderer middle = faces[faces.Length / 2];
            Renderer pick = row.Where(f => f != middle).OrderBy(f => Mathf.Abs(f.bounds.center.x - (row[row.Length / 2].bounds.center.x - 0.6f))).First();
            Material feed = AssetDatabase.LoadAssetAtPath<Material>(FeedMaterial);
            // A first version of this patch put the feed on the face itself: that face gets its idle look back.
            Renderer old = faces.FirstOrDefault(f => f.sharedMaterial != null && f.sharedMaterial == feed);
            Material idle = faces.First(f => f.sharedMaterial != null && f.sharedMaterial != feed).sharedMaterial;
            if (old != null) { old.sharedMaterial = idle; EditorUtility.SetDirty(old); }
            if (feed == null) { feed = new Material(idle); AssetDatabase.CreateAsset(feed, FeedMaterial); }
            else feed.CopyPropertiesFromMaterial(idle);
            feed.name = "M_G9_cell_feed";
            feed.SetTexture("_BaseMap", pic);
            feed.SetColor("_BaseColor", Color.white);
            feed.SetTextureScale("_BaseMap", Vector2.one);
            feed.SetTextureOffset("_BaseMap", Vector2.zero);
            EditorUtility.SetDirty(feed);
            // The face quad stands behind the screen of the monitor model (the stock monitor shows its own picture): the feed is a quad
            // of its own on the front of that model's screen, turned as the face.
            string rc = pick.name.Substring("CrtFace".Length); // "_0_3"
            Transform tv = wall.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tv" + rc + "_Model");
            Bounds mb = tv != null ? Act1Audit.Bounds(tv.gameObject) : pick.bounds;
            Vector3 normal = pick.transform.rotation * Vector3.back; // a quad shows its face to -z
            Vector3 room = g9.Centre - pick.bounds.center; room.y = 0f;
            if (Vector3.Dot(normal, room) < 0f) normal = -normal;
            float reach = Mathf.Abs(Vector3.Dot(mb.extents, new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z))));
            float front = Vector3.Dot(mb.center - pick.bounds.center, normal) + reach + 0.004f;
            Transform holder = pick.transform.parent;
            Transform was = holder.Find("Feed_Screen_Cell");
            if (was != null) Object.DestroyImmediate(was.gameObject);
            GameObject screen = Piece(holder.gameObject, "Feed_Screen_Cell", PrimitiveType.Quad, new Vector3(pick.bounds.center.x, pick.bounds.center.y, pick.bounds.center.z) + normal * front,
                Quaternion.LookRotation(-normal, Vector3.up), Vector3.one, feed, false);
            float w = Mathf.Min(0.45f, Mathf.Max(pick.bounds.size.x, pick.bounds.size.z));
            screen.transform.localScale = Vector3.one;
            screen.transform.localScale = new Vector3(w / screen.transform.lossyScale.x, w * 320f / 592f / screen.transform.lossyScale.y, 1f);
            GameObjectUtility.SetStaticEditorFlags(screen, 0);
            pick = screen.GetComponent<Renderer>();
            return $"the cell feed on {pick.name} over {(tv != null ? tv.name : "the face")} at {pick.bounds.center:F3} (of {faces.Length} faces, idle {idle.name}, size {pick.bounds.size.x:0.00} x {pick.bounds.size.y:0.00})";
        }

        /// <summary>
        /// The raw picture for the feed: the cell H1 empty, from a ceiling corner as a security camera, 1280 x 720 (edit mode, no figure in
        /// the scene). GB_FEED_OUT = the png. production cctv_feed.py makes T_G9_cell_feed.png from it (the look of the other feeds).
        /// </summary>
        public static void RenderCellFeed()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string file = System.Environment.GetEnvironmentVariable("GB_FEED_OUT");
            // The cage down, as it is after she pulls free (the frame's own fall, UprightRestraint.CageFall).
            Transform pivot = All<Transform>().FirstOrDefault(t => t.name == "Restraint_Cage_Pivot");
            if (pivot != null) pivot.localRotation *= Quaternion.Euler(CageDown);
            // The cell empty: the figure of her that stands in the frame in the saved scene is not drawn.
            foreach (Transform t in All<Transform>().Where(t => t.CompareTag("Player")))
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Act1ArtPuzzleLock.Shot(file, FeedAt, Quaternion.LookRotation(FeedLook - FeedAt), FeedFov);
            Debug.Log($"[Act1Round647] the raw feed at {file}");
        }

        public static readonly Vector3 FeedAt = new Vector3(25.3f, 2.85f, 33.3f), FeedLook = new Vector3(29.3f, 0.6f, 36.2f), CageDown = Vector3.zero;
        public const float FeedFov = 70f;


        // ── H1 and H4: the wake in the new order (rounds 647 and 648, item 4) ──

        /// <summary>The view of the tableau from the cell: from its north-west corner, eye high, through the clear walls to the Theater (the look test of 2026-12-09: the clearest of five views through the glass).</summary>
        public const string BoothNurse = "Nurse_Booth"; // DemoHold.H4: r.Figure("Nurse_Booth", ...)
        public static readonly Vector3 ViewAt = new Vector3(26.0f, 1.6f, 37.6f), ViewLook = new Vector3(11.8f, 1.1f, 45.4f);
        public const float ViewFov = 19f;

        /// <summary>
        /// The wake (DemoHold.H1 builds the same in the greybox; this keeps the saved scenes in step): cutscene 01 is the title card and the
        /// black, the frame takes the Interact key after the tableau and sounds its alarm at the break, Stevens' speech (H1_Stevens, take C)
        /// plays after the break, and the tableau of the Theater is in the cell (H1_Tableau, WakeTableau).
        /// </summary>
        private static string Wake()
        {
            Room h1 = RoomOf("H1"), h4 = RoomOf("H4");
            if (h1 == null || h4 == null) return "wake: no H1 or H4 in this scene";
            UprightRestraint frame = h1.GetComponentInChildren<UprightRestraint>(true);
            Transform story = Part(h1, "[Story]");
            if (frame == null || story == null) return "wake: no frame or [Story] in H1";
            CutsceneAsset opening = DemoHold.WakeOpening();
            frame.alarmSound = GlorifiedBody.Audio.Sfx.HalonHorn;
            frame.readyFlag = DemoHold.TableauDone;
            EditorUtility.SetDirty(frame);
            ScriptedSequence wake = story.GetComponentsInChildren<ScriptedSequence>(true).FirstOrDefault(q => q.name == "H1_Wake");
            int plays = 0;
            if (wake != null)
            {
                foreach (ScriptStep st in wake.steps.Where(st => st.kind == StepKind.Cutscene)) { st.cutscene = opening; plays++; }
                EditorUtility.SetDirty(wake);
            }
            Transform oldBeat = story.Find(DemoHold.StevensBeat);
            if (oldBeat != null) Object.DestroyImmediate(oldBeat.gameObject);
            ScriptedSequence stevens = RoomKit.Sequence(DemoHold.StevensBeat, DemoHold.StevensDone, DemoHold.StevensSteps().ToArray());
            stevens.transform.SetParent(story, true);
            stevens.runOnStart = true;
            EditorUtility.SetDirty(stevens);
            string tableau = Tableau(h1, h4, frame, story);
            return $"wake: cutscene 01 {opening.shots.Length} shots ({string.Join(", ", opening.shots.Select(sh => sh.still != null ? sh.still.name : "clip"))}), {plays} play step(s) on it; "
                + $"the frame: ready on {frame.readyFlag}, alarm {frame.alarmSound}; H1_Stevens {stevens.steps.Count} steps, lines {string.Join(" | ", stevens.steps.Where(st => st.kind == StepKind.Say).Select(st => st.id))}; {tableau}";
        }

        /// <summary>
        /// The tableau of the Theater (WakeTableau): the laid-out tray on the tray stand by the table, the Font as the arms she sets, a
        /// clipboard on the table, the booth door, and the walk of the nurse: out of the booth, the tray, the arms (two settings), the
        /// clipboard, back into the booth. The booth nurse (Nurse_Booth, rounds 633 to 640) stays where she is.
        /// </summary>
        private static string Tableau(Room h1, Room h4, UprightRestraint frame, Transform story)
        {
            Transform props = Part(h4, "[Props]");
            Transform tray = props != null ? props.Find("Tray") : null, table = props != null ? props.Find("Surgery_Table") : null;
            Transform font = props != null ? props.Find("Font_Machine") : null, door = props != null ? props.Find("Booth_Door") : null;
            Transform drapes = props != null ? props.Find("Drapes") : null;
            Transform nurse = h4.GetComponentsInChildren<GlorifiedBody.Enemy.EnemySpawn>(true).Select(e => e.transform).FirstOrDefault(t => t.name.StartsWith(BoothNurse));
            if (tray == null || table == null || font == null || door == null || nurse == null) return $"tableau: missing tray {tray != null}, table {table != null}, Font {font != null}, door {door != null}, nurse {nurse != null}";
            GameObject root = Fresh(story, "H1_Tableau");
            WakeTableau t = root.AddComponent<WakeTableau>();
            t.restraint = frame;
            t.boothDoor = door.GetComponent<GlorifiedBody.Interaction.GlassDoor>();
            t.boothNurse = BoothNurse;

            // The laid-out tray: a sterile wrap and the instruments in a row, on the empty tray of the stand.
            Bounds tb = Act1Audit.Bounds(tray.gameObject);
            GameObject laid = Fresh(props, "Tableau_Tray");
            laid.transform.position = new Vector3(tb.center.x, tb.max.y, tb.center.z);
            Material wrap = Act1Art.LitColour("h4_sterile_wrap", new Color(0.42f, 0.62f, 0.66f), 0.15f);
            Material chrome = Act1Art.LitColour("h4_instrument_steel", new Color(0.78f, 0.8f, 0.83f), 0.85f, 1f);
            Piece(laid, "Wrap", PrimitiveType.Cube, laid.transform.position + Vector3.up * 0.002f, Quaternion.identity, new Vector3(tb.size.x * 0.92f, 0.004f, tb.size.z * 0.9f), wrap, false);
            float[] lengths = { 0.16f, 0.14f, 0.18f, 0.13f, 0.15f, 0.12f };
            for (int i = 0; i < lengths.Length; i++)
            {
                float x = Mathf.Lerp(-tb.size.x * 0.36f, tb.size.x * 0.36f, i / (lengths.Length - 1f));
                Piece(laid, $"Instrument_{i}", PrimitiveType.Cube, laid.transform.position + new Vector3(x, 0.008f, 0f), Quaternion.identity, new Vector3(0.012f, 0.008f, lengths[i]), chrome, false);
            }
            t.tray = laid;

            // The arms: the Font turns about its column (not static: it moves in play).
            Transform column = font.Find("Column");
            Vector3 pivot = column != null ? column.position : Act1Audit.Bounds(font.gameObject).center;
            foreach (Transform x in font.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(x.gameObject, 0);
            t.arms = new[] { font };
            t.armPivot = new Vector3(pivot.x, 0f, pivot.z);

            // The clipboard on the foot of the table (built: a board, a sheet, a steel clip; PLACEHOLDER, seen from 20 m).
            Bounds top = Act1Audit.Bounds((drapes ?? table).gameObject);
            Vector3 toCell = (h1.Centre - table.position); toCell.y = 0f; toCell.Normalize();
            Vector3 restAt = new Vector3(top.max.x - 0.25f, top.max.y + 0.006f, top.min.z + 0.2f);
            GameObject clip = Fresh(props, "Tableau_Clipboard");
            clip.transform.SetPositionAndRotation(restAt, Quaternion.Euler(0f, 8f, 0f));
            Material board = Act1Art.LitColour("h4_clipboard_board", new Color(0.36f, 0.24f, 0.14f), 0.3f);
            Material sheet = Act1Art.LitColour("h4_clipboard_sheet", new Color(0.92f, 0.92f, 0.9f), 0.1f);
            Piece(clip, "Board", PrimitiveType.Cube, restAt, clip.transform.rotation, new Vector3(0.23f, 0.008f, 0.32f), board, false);
            Piece(clip, "Sheet", PrimitiveType.Cube, restAt + Vector3.up * 0.005f + clip.transform.rotation * new Vector3(0f, 0f, -0.01f), clip.transform.rotation, new Vector3(0.21f, 0.002f, 0.28f), sheet, false);
            Piece(clip, "Clip", PrimitiveType.Cube, restAt + Vector3.up * 0.008f + clip.transform.rotation * new Vector3(0f, 0f, 0.14f), clip.transform.rotation, new Vector3(0.1f, 0.01f, 0.03f), chrome, false);
            t.clipboard = clip;
            t.clipboardRest = restAt;
            t.clipboardRestEuler = new Vector3(0f, 8f, 0f);

            // The walk (world points from the props, so a moved room keeps it): the booth door, the tray, the arms, the clipboard, back.
            Vector3 d = door.position; d.y = h4.BaseY;
            float boothZ = Mathf.Sign(nurse.position.z - d.z); // the booth side of the glass
            Vector3 inside = d + new Vector3(0f, 0f, boothZ * 0.65f), outside = d - new Vector3(0f, 0f, boothZ * 0.65f);
            Vector3 trayStop = new Vector3(tb.center.x, h4.BaseY, tb.center.z + boothZ * 0.55f);
            Vector3 tableN = new Vector3(Act1Audit.Bounds(table.gameObject).min.x + 0.2f, h4.BaseY, Act1Audit.Bounds(table.gameObject).max.z + 0.55f);
            Vector3 armA = new Vector3(pivot.x + 1.7f, h4.BaseY, pivot.z - 0.5f), armB = new Vector3(pivot.x + 0.9f, h4.BaseY, pivot.z - 1.5f);
            Bounds tab = Act1Audit.Bounds(table.gameObject);
            Vector3 aroundS = new Vector3(tb.center.x, h4.BaseY, tab.min.z - 0.7f);
            Vector3 clipStop = new Vector3(restAt.x, h4.BaseY, tab.min.z - 0.45f);
            Vector3 cornerSE = new Vector3(tab.max.x + 0.7f, h4.BaseY, tab.min.z - 0.2f);
            float Yaw(Vector3 from, Vector3 to) => Quaternion.LookRotation(new Vector3(to.x - from.x, 0f, to.z - from.z)).eulerAngles.y;
            float toCellYaw = Quaternion.LookRotation(toCell).eulerAngles.y;
            t.stops = new[]
            {
                new WakeTableau.Stop { at = inside, yaw = boothZ > 0 ? 180f : 0f, hold = 0.9f, act = "door_open" },
                new WakeTableau.Stop { at = outside, yaw = boothZ > 0 ? 180f : 0f, hold = 0f, act = "" },
                new WakeTableau.Stop { at = tableN, yaw = 270f, hold = 0f, act = "" },
                new WakeTableau.Stop { at = trayStop, yaw = Yaw(trayStop, tb.center), hold = 2.2f, act = "tray" },
                new WakeTableau.Stop { at = armA, yaw = Yaw(armA, pivot), hold = 2.0f, act = "arm0" },
                new WakeTableau.Stop { at = armB, yaw = Yaw(armB, pivot), hold = 2.0f, act = "arm1" },
                new WakeTableau.Stop { at = aroundS, yaw = 90f, hold = 0f, act = "" },
                new WakeTableau.Stop { at = clipStop, yaw = Yaw(clipStop, restAt), hold = 1.0f, act = "clipboard" },
                new WakeTableau.Stop { at = clipStop, yaw = toCellYaw, hold = 3.2f, act = "" },
                new WakeTableau.Stop { at = clipStop, yaw = Yaw(clipStop, restAt), hold = 0.8f, act = "clipboard_down" },
                new WakeTableau.Stop { at = cornerSE, yaw = 0f, hold = 0f, act = "" },
                new WakeTableau.Stop { at = outside, yaw = boothZ > 0 ? 0f : 180f, hold = 0f, act = "" },
                new WakeTableau.Stop { at = inside, yaw = boothZ > 0 ? 0f : 180f, hold = 0.9f, act = "door_close" },
            };

            // The view: from the cell through the clear walls; the room cull draws the rooms between (the cameras' sees of H1, and H4 on the way).
            t.viewAt = ViewAt;
            t.viewLook = ViewLook;
            t.viewFov = ViewFov;
            var sees = new List<string> { "H1", "H2", "H2b", "H3", "H3b", "H4" };
            foreach (GlorifiedBody.Cameras.FixedCamera c in h1.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>(true))
                foreach (string id in c.sees) if (!sees.Contains(id)) sees.Add(id);
            t.viewSees = sees.ToArray();
            EditorUtility.SetDirty(t);
            float walk = 0f;
            for (int i = 1; i < t.stops.Length; i++) walk += Vector3.Distance(t.stops[i - 1].at, t.stops[i].at);
            float time = walk / t.walkSpeed + t.stops.Sum(st => st.hold);
            return $"tableau: {t.stops.Length} stops, {walk:0.0} m, about {time:0} s; the tray at {laid.transform.position:F2}; the Font about {t.armPivot:F2}; the clipboard at {restAt:F2}; the view {ViewAt:F2} fov {ViewFov}, sees {string.Join(",", sees)}";
        }

    }
}
#endif
