#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The crayon drawings of the day room W14 (rounds 599 to 602, Bruno's picks; renders/game/w14_drawings_20261207/takes, copies in
    /// renders/selected/act1/props/w14_drawings): sheets of paper on the north wall at a child's height, between the ribs, above the foam
    /// pads. They replace the coloured boxes of the greybox (Drawing_Sun, Drawing_House, the car, the door and its dot, Drawing_Green).
    /// Each is examined, not taken (round 601, Bruno: "all the pictures will be able to be examined but not collected (like the warning
    /// signs)"): an Examinable with Lucy's comment ("Lucy comments on each", round 602). The comments are CANON (round 605), read from
    /// the writers' game/lines/W14_drawings.md (subtitles only until the voices, round 592).
    /// Round 728 (Bruno, 2026-12-13: "remove the paper illustration with the 8675309 clue; keep only the large painted one ( i also see a
    /// smal faintedo ne, delete it aw well)"): drawing 2 (the door with the red dot and the code) and the small crayon code Sign_Code under
    /// it leave W14. The large paint (Act1W14WallCode) is the only clue. Drawings 1, 3, 4, 5 and 6 keep their numbers, places and tilts.
    /// In the build (Act1World, World, after Act1Details.DayRoomCode) and on the saved scenes with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1W14Drawings.Patch (safe to run again).
    /// </summary>
    public static class Act1W14Drawings
    {
        public const string Folder = "Assets/_Game/Art/Rooms/W14/Drawings";
        public const string Prefix = "Drawing_";

        /// <summary>The five drawings: the texture, the sheet (m, an A4 page), the gap between the ribs (0 west to 4 east), the place in a shared gap.
        /// No drawing 2 since round 728: the numbers of the others stay (the textures, the headings of game/lines/W14_drawings.md).</summary>
        public static readonly (int n, string name, Vector2 size, int gap, float shift)[] Drawings =
        {
            (1, "black_car", new Vector2(0.42f, 0.31f), 1, -0.27f),
            (3, "house_family", new Vector2(0.42f, 0.31f), 0, 0f),
            (4, "veiled_lady", new Vector2(0.31f, 0.42f), 1, 0.27f),
            (5, "chair_lamps", new Vector2(0.42f, 0.31f), 2, 0f),
            (6, "rocket_city", new Vector2(0.42f, 0.31f), 4, 0f),
        };

        /// <summary>The number of the drawing that left the game in round 728 (the door with the red dot and the code).</summary>
        public const int Removed = 2;

        /// <summary>The small crayon code under drawing 2, which left the game in round 728 with it (Act1Details.DayRoomCode places it in the build).</summary>
        public const string CrayonCode = "Sign_Code";

        /// <summary>The greybox boxes the drawings replace.</summary>
        public static readonly string[] Old = { "Drawing_Sun", "Drawing_House", "Drawing_Car_Body", "Drawing_Car_Wheel_A", "Drawing_Car_Wheel_B", "Drawing_Door", "Drawing_Door_Dot", "Drawing_Green" };

        /// <summary>The middle of a sheet over the floor (m): the foam pads at the foot of the ribs stand 0.9 m high.</summary>
        public const float Middle = 1.18f;

        public static string Name(int n) => Drawings.First(d => d.n == n).name;
        public static string TexturePath(int n) => $"{Folder}/T_W14_drawing_{n}_{Name(n)}.png";

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room w14 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "W14");
                Debug.Log($"[Act1W14Drawings] {scene.name}: {(w14 != null ? Build(w14) : "no W14")}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        public static void World(GameObject world)
        {
            Room w14 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "W14");
            Debug.Log("[Act1W14Drawings] " + (w14 != null ? Build(w14) : "no W14"));
        }

        public static string Build(Room w14)
        {
            Transform props = w14.transform.Find("[Props]");
            if (props == null) return "W14 has no [Props]";
            // The north wall's face, in the frame of the room root: 0.15 m inside the room line (DemoV2.Label), the drawings 4 mm off it.
            Transform root = w14.transform;
            float wallZ = w14.rect.w - 0.15f - 0.004f;
            int removed = 0;
            foreach (string n in Old)
            {
                Transform t = props.Find(n);
                if (t != null) { Object.DestroyImmediate(t.gameObject); removed++; }
            }
            foreach (Transform t in props.Cast<Transform>().Where(t => t.name.StartsWith(Prefix) && char.IsDigit(t.name[Prefix.Length])).ToList())
                Object.DestroyImmediate(t.gameObject); // drawing 2 of a saved scene goes here too (round 728)
            // Round 728: the small crayon code goes. The bays of the TV and of the paint keep their places (Act1W14WallCode.CodeX).
            int crayon = 0;
            foreach (Transform t in props.Cast<Transform>().Where(t => t.name == CrayonCode).ToList())
            {
                float cx = root.InverseTransformPoint(t.position).x, want = Act1W14WallCode.CodeX(w14, ignoreSign: true);
                if (Mathf.Abs(cx - want) > 0.05f) Debug.LogWarning($"[Act1W14Drawings] {CrayonCode} stood at x {cx:0.00}, not in the bay of Act1W14WallCode.CodeX ({want:0.00}): check the TV and the paint");
                Object.DestroyImmediate(t.gameObject);
                crayon++;
            }
            // The ribs of the room (Act1Art.DayRoom, as Act1Details.DayRoomCode counts them): a frame each 1.75 m across the north wall.
            float x0 = w14.rect.x, x1 = w14.rect.z, width = x1 - x0;
            int frames = Mathf.Max(4, Mathf.RoundToInt(width / 1.75f));
            float Gap(int i) => x0 + width * (i + 1) / frames; // between the ribs i and i + 1
            float floorY = 0f;
            var log = new List<string>();
            // The tilts of rounds 599 to 602: one draw for each of the six first numbers, so each sheet keeps its tilt with no drawing 2.
            var rng = new System.Random(602);
            double[] draws = Enumerable.Range(0, 6).Select(_ => rng.NextDouble()).ToArray();
            foreach ((int n, string name, Vector2 size, int gap, float shift) in Drawings)
            {
                float x = Gap(Mathf.Clamp(gap, 0, frames - 2)) + shift;
                float y = floorY + Middle;
                var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sheet.name = $"{Prefix}{n}_{name}";
                Object.DestroyImmediate(sheet.GetComponent<Collider>());
                sheet.transform.SetParent(props, false);
                float tilt = (float)(draws[n - 1] * 6.0 - 3.0); // pinned by hand
                // 2026-12-13: a cube's -z face shows its texture turned 180 degrees (the drawings hung upside down until then): a half turn round z.
                sheet.transform.SetPositionAndRotation(root.TransformPoint(new Vector3(x, y, wallZ)), root.rotation * Quaternion.Euler(0f, 0f, 180f + tilt));
                sheet.transform.localScale = new Vector3(size.x, size.y, 0.002f);
                sheet.GetComponent<Renderer>().sharedMaterial = Paper(n);
                sheet.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Examinable look = sheet.AddComponent<Examinable>();
                look.thing = "the drawing";
                look.comment = Comment(n, name);
                look.range = 1.4f;
                EditorUtility.SetDirty(look);
                log.Add($"{n} at x {x:0.00}");
            }
            Act1Art.Changes.Add($"W14\tDrawing_1. 3..6\tthe five crayon drawings of rounds 599 to 602 in place of {removed} greybox boxes (examined, not taken); drawing 2 and {CrayonCode} left in round 728");
            return $"{Drawings.Length} drawings ({string.Join(", ", log)}), wall z {wallZ:0.00}, {removed} old boxes removed, {crayon} crayon code removed, {frames} frames";
        }

        /// <summary>The writers' file of Lucy's comments (CANON, round 605): the first LUCY line under "## Drawing n:" (no Drawing 2 since round 728).</summary>
        public const string CommentsFile = "lines/W14_drawings.md";

        /// <summary>Lucy's comment on drawing n (round 605). No file or no line: a PLACEHOLDER, and the build warns.</summary>
        public static string Comment(int n, string name)
        {
            (string speaker, string text) line = GlorifiedBody.Editor.Demo.DemoScripts.Lines(CommentsFile, $"Drawing {n}:", "*").FirstOrDefault(l => l.speaker == "LUCY");
            if (!string.IsNullOrEmpty(line.text)) return line.text;
            Debug.LogWarning($"[Act1W14Drawings] no LUCY line for drawing {n} in {CommentsFile}");
            return $"PLACEHOLDER: Lucy's comment on drawing {n}, {name.Replace('_', ' ')}.";
        }

        /// <summary>A matte paper material with the drawing (URP Lit, no gloss).</summary>
        private static Material Paper(int n)
        {
            string path = $"{Folder}/M_W14_drawing_{n}.mat";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(n));
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
#endif
