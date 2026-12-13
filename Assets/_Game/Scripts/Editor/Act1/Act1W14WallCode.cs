#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The code painted large on the north wall of the day room W14 (Bruno, 2026-12-13: "the 8675309 clue is too well-hidden. it needs
    /// to be painted onto the wall itself in a large and more obvious way in the kid room; it'll be able to be scanned and commented upon
    /// by lucy as well"). Thick poster paint in a small child's hand, 867 over 5309, each row climbing a little to the right, drips under
    /// some digits. It fills the bay of the roof frames east of the bay of the old crayon code (CodeX), the bay straight in front of
    /// Cam_W14_03, the camera that holds her as she comes in from W2; every W14 camera shows the bay. Since round 728 it is the only copy of
    /// the code in W14: drawing 2 (the door with the red dot) and the small crayon code Sign_Code left (Act1W14Drawings).
    /// The texture: renders/tests/T82_w14_wall_code (an RFab Nano Banana Pro take, the digits set in rows by T82's compose.py).
    /// The paint is an Examinable (Lucy's comment: the row W14_Wall_Code of the writers' game/examine.csv, CANON round 727) and a Scannable.
    /// The two scans point at each other (CANON, round 727): the scan C12 of the paint shows the security post W13 with the terminal where the
    /// code goes in, and the scan C13 of that terminal shows the day room W14 in a wide view; neither shows the number. Both are the grey
    /// placeholder card and a PLACEHOLDER caption until the pictures exist (Nano Banana Pro, later) and DEMO_PLAN §9 has the rows.
    /// In the build (Act1World, after Act1W14Drawings) and on the saved scenes with no rebuild (safe to run again; run it again when the
    /// writers change the row): tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1W14WallCode.Patch
    /// </summary>
    public static class Act1W14WallCode
    {
        public const string Name = "Paint_Wall_Code";
        public const string ExamineType = "W14_Wall_Code";
        public const string Placeholder = "PLACEHOLDER: Lucy on the wall code";
        public const string Folder = "Assets/_Game/Art/Rooms/W14/WallCode";
        public const string TexturePath = Folder + "/T_W14_wall_code.png";
        public const string MaterialPath = Folder + "/M_W14_wall_code.mat";

        /// <summary>The scan of the painted code (round 727): the next free number of DEMO_PLAN §9 (C1 to C11 are taken).</summary>
        public const string ScanNumber = "C12";
        public const string ScanId = "c12_w14_wall_code";
        public const string ScanText = "PLACEHOLDER (C12, a still): the security post W13, with the terminal where the code goes in. The number does not show.";

        /// <summary>The scan of the code terminal of the security post W13 (round 727): the day room W14 in a wide view, no number.</summary>
        public const string TerminalScanNumber = "C13";
        public const string TerminalScanName = "Scan_C13";
        public const string TerminalScanId = "c13_w13_terminal";
        public const string TerminalScanText = "PLACEHOLDER (C13, a still): the children's day room W14 in a wide view. The number does not show.";

        /// <summary>
        /// The paint on the wall (m): 1.0 wide, 1.127 high (the texture's shape), between the foam pads of the bay's two ribs (1.23 m of
        /// clear wall). Its top at 1.75 m: Cam_W14_03 cuts the wall of that bay at about 1.85 m (the first try, 0.95 to 2.19 m, lost the
        /// top row there), so each row of digits is about 0.45 m high.
        /// </summary>
        public static readonly Vector2 Size = new Vector2(1.0f, 1.127f);
        public const float Foot = 0.62f;

        /// <summary>The reach of the Interact key and of the scan from the middle of the paint (horizontal, m): she stands in the bay.</summary>
        public const float Reach = 2.0f;

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Debug.Log($"[Act1W14WallCode] {scene.name}: {BuildBoth()}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            ExamineLinesSetup.Build(); // the game's copy of game/examine.csv (with the row W14_Wall_Code)
            AssetDatabase.SaveAssets();
        }

        public static void World(GameObject world) => Debug.Log("[Act1W14WallCode] " + BuildBoth());

        private static string BuildBoth()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room w14 = rooms.FirstOrDefault(r => r.id == "W14"), w13 = rooms.FirstOrDefault(r => r.id == "W13");
            return (w14 != null ? Build(w14) : "no W14") + "; " + (w13 != null ? BuildTerminalScan(w13) : "no W13");
        }

        /// <summary>The code terminal of the security post: the CodeTerminal that enrols the card (the W8 keypad has no card).</summary>
        public static CodeTerminal Terminal(Room w13) => w13.GetComponentsInChildren<CodeTerminal>(true).FirstOrDefault(t => !string.IsNullOrEmpty(t.cardItemId));

        /// <summary>The scan C13 on the code terminal of W13: a child Scan_C13 aimed at the screen (CodeTerminal itself is not changed).</summary>
        public static string BuildTerminalScan(Room w13)
        {
            CodeTerminal terminal = Terminal(w13);
            if (terminal == null) return "W13 has no code terminal";
            Transform old = terminal.transform.Find(TerminalScanName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var obj = new GameObject(TerminalScanName);
            obj.transform.SetParent(terminal.transform, false);
            obj.transform.position = terminal.transform.position;
            Scannable scan = obj.AddComponent<Scannable>();
            scan.scanId = TerminalScanId;
            scan.caption = TerminalCaption();
            scan.image = TutorialSetup.EnsureScanImage();
            scan.range = Scannable.DefaultRange;
            scan.focus = terminal.transform;
            EditorUtility.SetDirty(scan);
            Act1Art.Changes.Add($"W13\t{terminal.name}/{TerminalScanName}\tthe scan {TerminalScanNumber} on the code terminal: the day room W14 in a wide view (round 727)");
            return $"the scan {TerminalScanNumber} on {terminal.name} at {terminal.transform.position:F2}";
        }

        /// <summary>The ribs of the roof frames of W14 (Act1Art.DayRoom: a frame each 1.75 m), x in the room frame, west to east.</summary>
        public static List<float> Ribs(Room w14)
        {
            Vector4 r = w14.rect;
            float width = r.z - r.x;
            int frames = Mathf.Max(4, Mathf.RoundToInt(width / 1.75f));
            return Enumerable.Range(0, frames).Select(i => r.x + width * (i + 0.5f) / frames).ToList();
        }

        /// <summary>
        /// The x (room frame) of the bay of the crayon code: Sign_Code when the build still has it (Act1Details.DayRoomCode puts it between
        /// two ribs), else the bay it had, the third from the east (round 728: it left the game; the TV in the bay west of it and the paint
        /// in the bay east of it keep their places when a patch runs again).
        /// </summary>
        public static float CodeX(Room w14, bool ignoreSign = false)
        {
            List<float> ribs = Ribs(w14);
            Transform code = ignoreSign ? null : w14.transform.Find("[Props]/" + Act1W14Drawings.CrayonCode);
            if (code != null) return w14.transform.InverseTransformPoint(code.position).x;
            int west = Mathf.Max(0, ribs.Count - 3);
            return (ribs[west] + ribs[west + 1]) * 0.5f;
        }

        /// <summary>The x (room frame) of the middle of the bay east of the crayon code's bay: the bays lie between the ribs of Act1Art.DayRoom.</summary>
        public static float BayX(Room w14)
        {
            List<float> ribs = Ribs(w14);
            int frames = ribs.Count;
            float codeX = CodeX(w14);
            int west = Mathf.Max(0, ribs.FindLastIndex(x => x <= codeX)); // the rib west of the crayon code
            int bay = west + 1 < frames - 1 ? west + 1 : west - 1;          // the next bay east (the last bay: the one west)
            return (ribs[bay] + ribs[bay + 1]) * 0.5f;
        }

        public static string Build(Room w14)
        {
            Transform props = w14.transform.Find("[Props]");
            if (props == null) return "W14 has no [Props]";
            Transform old = props.Find(Name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform root = w14.transform;
            float x = BayX(w14), wallZ = w14.rect.w - DemoRoom.Wall * 0.5f - 0.002f; // painted on the wall face, 2 mm off it
            var paint = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paint.name = Name;
            Object.DestroyImmediate(paint.GetComponent<Collider>()); // the look only: the NavMesh and the camera lines stay as built
            paint.transform.SetParent(props, false);
            // A cube's -z face shows its texture turned 180 degrees: the half turn round z puts the digits upright.
            paint.transform.SetPositionAndRotation(root.TransformPoint(new Vector3(x, Foot + Size.y * 0.5f, wallZ)), root.rotation * Quaternion.Euler(0f, 0f, 180f));
            paint.transform.localScale = new Vector3(Size.x, Size.y, 0.002f);
            Renderer rend = paint.GetComponent<Renderer>();
            rend.sharedMaterial = Paint();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Examinable look = paint.AddComponent<Examinable>();
            look.thing = "the numbers on the wall";
            look.comment = Comment();
            look.range = Reach;
            EditorUtility.SetDirty(look);

            Scannable scan = paint.AddComponent<Scannable>();
            scan.scanId = ScanId;
            scan.caption = Caption();
            scan.image = TutorialSetup.EnsureScanImage(); // the grey placeholder card of every scan with no picture
            scan.range = Reach;
            EditorUtility.SetDirty(scan);

            // Nothing else hangs in the bay (the drawings, the TV).
            var near = props.Cast<Transform>().Where(t => t != paint.transform && (t.name.StartsWith(Act1W14Drawings.Prefix) || t.name == "TV" || t.name == Act1W14Drawings.CrayonCode))
                .Where(t => Mathf.Abs(root.InverseTransformPoint(t.position).x - x) < Size.x * 0.5f + 0.15f).Select(t => t.name).ToList();
            if (near.Count > 0) Debug.LogWarning("[Act1W14WallCode] in the bay of the paint: " + string.Join(", ", near));
            Act1Art.Changes.Add($"W14\t{Name}\tthe code 867 / 5309 painted large in the bay x {x:0.00}, {Size.x:0.00} x {Size.y:0.00} m from {Foot:0.00} m; examined ({ExamineType}) and scanned ({ScanNumber})".Replace(',', '.'));
            return $"the painted code at x {x:0.00} (room frame), wall z {wallZ:0.00}, {Size.x} x {Size.y} m from {Foot} m; comment '{look.comment}'; scan {ScanNumber}";
        }

        /// <summary>Lucy's comment: the writers' row W14_Wall_Code of game/examine.csv (CANON, round 727), else the placeholder.</summary>
        public static string Comment()
        {
            string line = DemoRoom.ExamineLine(ExamineType);
            return string.IsNullOrWhiteSpace(line) || line == Examinable.DefaultComment ? Placeholder : line;
        }

        /// <summary>The caption of the scan: the plan's card when §9 has the row C12, else the placeholder above.</summary>
        public static string Caption() => DemoPlan.HasScan(ScanNumber) ? DemoPlan.ScanCard(ScanNumber, ScanText) : ScanText;

        /// <summary>The caption of the scan C13: the plan's card when §9 has the row, else the placeholder.</summary>
        public static string TerminalCaption() => DemoPlan.HasScan(TerminalScanNumber) ? DemoPlan.ScanCard(TerminalScanNumber, TerminalScanText) : TerminalScanText;

        /// <summary>Fresh poster paint: URP Lit, the alpha cut out, a little sheen.</summary>
        private static Material Paint()
        {
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 1024))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex == null) Debug.LogWarning("[Act1W14WallCode] no texture at " + TexturePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, MaterialPath); }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
#endif
