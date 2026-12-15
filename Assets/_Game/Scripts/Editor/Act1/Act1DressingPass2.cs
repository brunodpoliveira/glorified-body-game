#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using System.Linq;
using System.Text;
using UnityEditor;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using static GlorifiedBody.Editor.Act1.Act1DressingW5W2G1;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The second dressing pass (T87, Bruno 2026-12-15: "Start the dressing pass; also take a gander at the cafeteria rooms and waiting
    /// rooms, there is one on the first floor with the poster"). Ten more rooms of act 1 with the engine of T86 (Act1DressingW5W2G1: each
    /// prop is judged by the clear zones, the touch test, the lenses and the frame rule of every camera that sees the room).
    /// The rule: 6 props for each 10 m2, at least 15, at most 50; the frame rule wins over the count. This pass owns only the roots under a
    /// room's [Props] whose names end in "_&lt;room&gt;dNN" (G7d01, G13bd01 ...).
    /// Batch (each run opens the scenes from disk, changes only the [Props] of these rooms, bakes and saves in the same run):
    ///   tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DressingPass2.Probe   (the room report, the stills before, a dry run: no save)
    ///   tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DressingPass2.Patch   (Act1 and the ward slice: dress, the NavMesh again, save)
    /// Stills: ~/MEGA/glorified/renders/tests/T87_dressing_pass_2/.
    /// </summary>
    public static class Act1DressingPass2
    {
        public static readonly string[] RoomIds = { "G7", "G10", "G11", "G13b", "W18", "G20", "G21", "U0", "W8b", "W15" };
        public static readonly Regex Owned = new Regex(@"_(G7|G10|G11|G13b|W18|G20|G21|U0|W8b|W15)d\d\d$");

        internal static readonly Set T87 = new Set
        {
            Tag = "[T87]", RoomIds = RoomIds, Owned = Owned, FineTouch = true,
            // The most new props of each room: the target of the rule (6 for each 10 m2, at least 15, at most 50) less the whole props
            // that the room holds now (count_whole.py, 2026-12-15), a few more for the frame rule to choose from. G10 (28 of 30) and W15
            // (34 of 30) get a few small things of life only; W8b (31 of 15) a few for the empty corner.
            Caps = new Dictionary<string, int>
            {
                { "G7", 31 }, { "G10", 26 }, { "G11", 11 }, { "G13b", 50 }, { "W18", 32 }, { "G20", 20 }, { "G21", 15 }, { "U0", 7 }, { "W8b", 6 }, { "W15", 8 },
            },
            StillsRoot = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T87_dressing_pass_2"),
            Build = new Dictionary<string, System.Action<Ctx>>
            {
                { "G7", G7 }, { "G10", G10 }, { "G11", G11 }, { "G13b", G13b }, { "W18", W18 }, { "G20", G20 }, { "G21", G21 }, { "U0", U0 }, { "W8b", W8b }, { "W15", W15 },
            },
            Zones = Zones,
        };

        public static void Probe() { Deep(); ProbeOf(T87); }
        public static void Patch() => PatchOf(T87);

        /// <summary>The second pass of four rooms (Bruno 2026-12-15): the same lists, but only G10, G13b, W18 and G20 are taken off and made again.</summary>
        public static void PatchFour() { Shapes(); PatchOf(Only("G10", "G13b", "W18", "G20")); }
        public static void FrameReportFour() => FrameReportOf(Only("G10", "G13b", "W18", "G20"));

        private static Set Only(params string[] ids) => new Set
        {
            Tag = T87.Tag, RoomIds = ids, Owned = T87.Owned, FineTouch = true, Caps = T87.Caps, StillsRoot = T87.StillsRoot, Build = T87.Build, Zones = T87.Zones,
        };

        public const string ShapesFolder = "Assets/_Game/Art/Shared/Props/dressing2";

        /// <summary>
        /// The prefabs of the simple shapes of the second pass (the OBJ files and their one picture come from production code in
        /// renders/tests/T87_dressing_pass_2/shapes/: models.py and atlas.py). One material for all. Run again after a new OBJ.
        /// </summary>
        public static void Shapes()
        {
            AssetDatabase.Refresh();
            string baseMap = ShapesFolder + "/T_Dress2_BaseColor.png", mask = ShapesFolder + "/T_Dress2_MetallicSmoothness.png";
            foreach ((string path, bool colour) in new[] { (baseMap, true), (mask, false) })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.sRGBTexture == colour && ti.alphaIsTransparency == false && ti.maxTextureSize == 2048 && ti.anisoLevel == 4 && ti.textureCompression == TextureImporterCompression.CompressedHQ) continue;
                ti.sRGBTexture = colour; ti.alphaIsTransparency = false; ti.maxTextureSize = 2048; ti.anisoLevel = 4; ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            string matPath = ShapesFolder + "/M_Dress2.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
            mat.SetFloat("_Smoothness", 0.85f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            int n = 0, tris = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ShapesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.isReadable || mi.importAnimation)
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.isReadable = false; mi.importAnimation = false; mi.importNormals = ModelImporterNormals.Import;
                    mi.SaveAndReimport();
                }
                Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                if (mesh == null) { Debug.LogError("[T87] no mesh in " + path); continue; }
                string id = Path.GetFileNameWithoutExtension(path).Substring("SM_Dress2_".Length);
                string prefabPath = $"{ShapesFolder}/PF_Shared_{id}.prefab";
                var old = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                n++; tris += (int)(mesh.GetIndexCount(0) / 3);
                if (old != null && old.GetComponent<MeshFilter>().sharedMesh == mesh && old.GetComponent<MeshRenderer>().sharedMaterial == mat) continue;
                var go = new GameObject("PF_Shared_" + id);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Object.DestroyImmediate(go);
            }
            Debug.Log($"[T87] {n} shapes, {tris} triangles, one material in {ShapesFolder}");
        }
        public static void FrameReport() => FrameReportOf(T87);
        public static void StillsOnly() => StillsOnlyOf(T87);
        /// <summary>Opens both saved scenes: the new props of each room, scripts, meshes and materials. No save.</summary>
        public static void Check()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var sb = new StringBuilder();
                int scripts = 0, faults = 0;
                foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) scripts += UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                foreach (Room r in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => RoomIds.Contains(x.id)).OrderBy(x => x.id))
                {
                    List<Transform> mine = r.transform.Find("[Props]").Cast<Transform>().Where(t => Owned.IsMatch(t.name)).ToList();
                    foreach (Transform t in mine)
                    {
                        bool bad = UnityEditor.PrefabUtility.IsPrefabAssetMissing(t.gameObject)
                            || t.GetComponentsInChildren<MeshFilter>(true).Any(m => m.sharedMesh == null)
                            || t.GetComponentsInChildren<Renderer>(true).Any(x => x.sharedMaterials.Any(m => m == null));
                        if (bad) { faults++; sb.AppendLine($"  FAULT {r.id} {t.name}: a missing prefab, mesh or material"); }
                    }
                    sb.AppendLine($"  {r.id}: {mine.Count} new props");
                }
                Debug.Log($"[T87] check {path}: {scripts} scripts not found in the scene, {faults} faults in the new props\n{sb}");
            }
            Deep();
        }

        /// <summary>The full build (Act1World.Build), after the T86 dressing.</summary>
        public static void World(GameObject world, bool whole) => WorldOf(T87, world, whole);

        /// <summary>The parts of the big groups under [Props] of the rooms (the entrance of G13b is one group of round 610). No save.</summary>
        public static void Deep()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (Room r in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => RoomIds.Contains(x.id)))
            {
                Transform props = r.transform.Find("[Props]");
                if (props == null) continue;
                foreach (Transform t in props.Cast<Transform>())
                {
                    Bounds b = Act1Audit.Bounds(t.gameObject);
                    if (b.size.x < 3f || b.size.z < 3f || t.name == "[Sprinklers]") continue;
                    foreach (Transform k in t.Cast<Transform>().OrderBy(x => x.name))
                    {
                        Bounds kb = Act1Audit.Bounds(k.gameObject);
                        Vector3 lo = props.InverseTransformPoint(kb.min), hi = props.InverseTransformPoint(kb.max);
                        sb.AppendLine($"[T87] deep {r.id} {t.name}/{k.name}: x {lo.x:0.00}..{hi.x:0.00} z {lo.z:0.00}..{hi.z:0.00} y {kb.min.y - r.BaseY:0.00}..{kb.max.y - r.BaseY:0.00} children {k.childCount}");
                    }
                }
            }
            Debug.Log("[T87] the parts of the big groups:\n" + sb);
        }

        /// <summary>The first of the places (a x b) where the thing may stand; the places that failed leave one line in the report.</summary>
        private static GameObject First(Ctx c, float[] a, float[] b, System.Func<float, float, GameObject> place)
        {
            int left = c.left, length = c.log.Length;
            foreach (float p in a)
                foreach (float q in b)
                {
                    GameObject g = U(c, () => place(p, q));
                    if (g == null) continue;
                    c.left = left;
                    c.log.Length = length;
                    c.log.AppendLine($"[T87] {c.room.id} {g.name} took the place {p:0.00}, {q:0.00}");
                    return g;
                }
            c.left = left + 1;
            return null;
        }


        /// <summary>
        /// G7, the family rooms (8 x 7 m, a waiting room; Bruno 2026-12-15 named it). The flat screen TV on its table and the motorbike
        /// poster on the west wall, the capsule by the north wall, two staff hiders by the slides and in the north-east corner. A waiting room in use: two banks
        /// of seats on the south wall with a corkboard over them, two chairs that face the TV, a coffee table on the north wall, the
        /// water cooler, the things of people who waited on the long table in the middle.
        /// </summary>
        private static void G7(Ctx c)
        {
            GameObject s1 = U(c, () => AtWall(c, "waiting_seats", "Waiting_Chairs_G7d01", 'S', 5.75f, Kind.Static));
            GameObject s2 = U(c, () => AtWall(c, "waiting_seats", "Waiting_Chairs_G7d04", 'S', 8.35f, Kind.Static));
            GameObject tea = U(c, () => AtWall(c, "staff_table", "Coffee_Table_G7d10", 'N', 10.2f, Kind.Static, turn: 90f));
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_G7d09", 'N', 4.6f, Kind.Static));
            U(c, () => Free(c, "school_chair", "Chair_G7d30", 6.35f, -13.75f, 270f, Kind.Mover));
            U(c, () => Free(c, "school_chair", "Chair_G7d31", 6.35f, -14.55f, 260f, Kind.Mover));
            U(c, () => OnSeat(c, s1, "toy", "Toy_G7d02", -0.88f, 20f));
            U(c, () => OnSeat(c, s1, "folder", "Folder_G7d03", 0.88f, -10f));
            U(c, () => OnSeat(c, s2, "coffee_mug", "Coffee_Mug_G7d05", 0.3f, 0f));
            U(c, () => OnSeat(c, s2, "paper_flat", "Paper_G7d06", -0.88f, 15f));
            U(c, () => OnTop(c, tea, "coffee_maker", "Coffee_Maker_G7d11", -0.5f, 0f, 180f));
            U(c, () => OnTop(c, tea, "kettle", "Kettle_G7d12", 0.05f, 0.05f, 160f));
            U(c, () => OnTop(c, tea, "coffee_mug", "Coffee_Mug_G7d13", 0.4f, -0.1f, 30f));
            U(c, () => OnTop(c, tea, "coffee_mug", "Coffee_Mug_G7d14", 0.55f, 0.1f, 200f));
            GameObject table = Old(c, "Table_Model"), tableBox = Old(c, "Table");
            U(c, () => OnTop(c, table, "paper_flat", "Paper_G7d20", -1.0f, 0.1f, 12f, tableBox));
            U(c, () => OnTop(c, table, "coffee_mug", "Coffee_Mug_G7d21", -0.45f, -0.2f, 80f, tableBox));
            U(c, () => OnTop(c, table, "soda_can", "Soda_Can_G7d22", 0.85f, -0.15f, 0f, tableBox));
            U(c, () => OnTop(c, table, "folder", "Folder_G7d23", 1.25f, 0.2f, -25f, tableBox));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G7d15", 'N', 9.2f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_G7d18", 'W', -11.2f, Kind.Static));
            U(c, () => Free(c, "toy", "Toy_G7d32", 9.9f, -14.6f, 35f, Kind.Deco));
            GameObject board = U(c, () => AtWall(c, "corkboard", "Corkboard_G7d07", 'S', 7.05f, Kind.Deco, bottom: 1.15f, flat: true));
            U(c, () => Pinned(c, board, "G7d08", -0.35f, 0.42f, 3f));
            U(c, () => Pinned(c, board, "G7d17", 0.05f, 0.38f, -4f));
            U(c, () => Pinned(c, board, "G7d19", 0.38f, 0.45f, 2f));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_G7d24", 'N', 8.0f, Kind.Deco, bottom: 2.4f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_G7d25", 'E', -9.6f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G7d26", 'E', -14.5f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G7d27", 'N', 5.6f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "comment_box", "Comment_Box_G7d28", 'W', -10.9f, Kind.Deco, bottom: 1.0f));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G7d29", 'N', 11.55f, Kind.Deco, bottom: 2.55f, turn: -25f));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G7d33", 'S', 4.45f, Kind.Deco, bottom: 2.55f, turn: 25f));
        }

        /// <summary>
        /// G10, the staff cafeteria. The second pass (Bruno 2026-12-15: "yes, do the second pass on those 4 rooms"): the food of the wall
        /// sign "TONIGHT: SOUP. BREAD. TEA." stands on the hot counter with three cards, and meals stand on both tables. The sign is the
        /// menu board, so there is no second board. The chairs stand on the south side of the tables only (T84, DemoV2) and the north half is the
        /// way of the flank loop between G2, G18 and G5: nothing new stands on that floor. The radio, L25 and the plaque stay clear.
        /// </summary>
        private static void G10(Ctx c)
        {
            GameObject a = Old(c, "Table_A"), b = Old(c, "Table_B"), side = Old(c, "Side_Counter_Model"), sideBox = Old(c, "Side_Counter");
            // The tables: a tray before each chair, the napkins, the salt and the water in the middle.
            U(c, () => OnTop(c, a, "dressing2/meal_tray", "Meal_Tray_G10d11", -0.42f, -0.2f, 180f));
            U(c, () => OnTop(c, a, "dressing2/meal_tray_b", "Meal_Tray_G10d12", 0.4f, -0.2f, 172f));
            U(c, () => OnTop(c, a, "dressing2/table_set", "Table_Set_G10d13", 0.14f, 0.24f, 180f));
            U(c, () => OnTop(c, a, "dressing2/bread_basket_b", "Bread_Basket_G10d30", -0.5f, 0.2f, 180f));
            U(c, () => OnTop(c, b, "dressing2/meal_tray_b", "Meal_Tray_G10d14", -0.4f, -0.2f, 186f));
            U(c, () => OnTop(c, b, "dressing2/meal_tray", "Meal_Tray_G10d15", 0.42f, -0.2f, 180f));
            U(c, () => OnTop(c, b, "dressing2/table_set", "Table_Set_G10d16", -0.14f, 0.24f, 180f));
            U(c, () => OnTop(c, b, "dressing2/bread_basket_b", "Bread_Basket_G10d31", 0.5f, 0.2f, 180f));
            // The hot counter: the soup, the bread and the tea in the gaps between its four trays, what they need on the trays.
            GameObject hot = Old(c, "Hot_Counter_Model"), hot1 = Old(c, "Hot_Counter_Model_1"), hotBox = Old(c, "Hot_Counter"); // two tables end to end, one box
            U(c, () => On(c, hotBox, "dressing2/soup_kettle", "Soup_Kettle_G10d17", 37.5f, -3.5f, 0.853f, 270f));
            U(c, () => On(c, hotBox, "dressing2/bread_basket", "Bread_Basket_G10d18", 37.5f, -2.5f, 0.853f, 270f));
            U(c, () => On(c, hotBox, "dressing2/tea_urn", "Tea_Urn_G10d19", 37.55f, -1.5f, 0.853f, 270f));
            U(c, () => OnTop(c, Old(c, "Tray_0"), "dressing2/bowl_stack", "Bowl_Stack_G10d20", 0.12f, 0f, 90f, hotBox));
            U(c, () => OnTop(c, Old(c, "Tray_1"), "dressing2/meal_set", "Meal_Set_G10d21", 0.05f, 0f, 270f, hotBox));
            U(c, () => OnTop(c, Old(c, "Tray_2"), "dressing2/cup_stack", "Cup_Stack_G10d22", 0.1f, 0f, 90f, hotBox));
            // Under the two counters: the trays, the plates, the tins of the kitchen.
            U(c, () => On(c, hot, "dressing2/tray_pile", "Tray_Pile_G10d23", 37.5f, -4.0f, 0.131f, 270f, hotBox));
            U(c, () => On(c, hot, "dressing2/tin_stack", "Tin_Stack_G10d24", 37.45f, -3.0f, 0.131f, 270f, hotBox));
            U(c, () => On(c, hot1, "dressing2/tin_stack", "Tin_Stack_G10d25", 37.45f, -2.0f, 0.131f, 270f, hotBox));
            U(c, () => On(c, hot1, "dressing2/tray_pile", "Tray_Pile_G10d26", 37.5f, -1.0f, 0.131f, 270f, hotBox));
            // The side counter: cups by the coffee machine.
            U(c, () => OnTop(c, side, "kettle", "Kettle_G10d05", -0.2f, 0f, 170f, sideBox));
            U(c, () => OnTop(c, side, "dressing2/cup_stack", "Cup_Stack_G10d27", 0.22f, 0f, 0f, sideBox));
            U(c, () => On(c, side, "dressing2/tin_stack", "Tin_Stack_G10d28", 30.0f, -4.52f, 0.131f, 0f, sideBox));
            U(c, () => On(c, side, "dressing2/tray_pile", "Tray_Pile_G10d29", 31.0f, -4.52f, 0.131f, 0f, sideBox));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G10d06", 'S', 35.75f, Kind.Static));
        }

        /// <summary>
        /// G11, the staff break room (19 of 29). The lockers, the sink, the counter, the fridge, the table: the staff use it. One more bank of lockers
        /// and the water cooler on the south wall, a bin by the sink, one more chair at the west end of the table, the mugs and the papers of a
        /// break on the table, a kettle and a plant on the counter. The union papers (L14, L28, L37) and the plaque stay clear.
        /// </summary>
        private static void G11(Ctx c)
        {
            U(c, () => AtWall(c, "lockers", "Lockers_G11d01", 'S', 4.6f, Kind.Static));
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_G11d02", 'S', 0.6f, Kind.Static));
            U(c, () => Free(c, "school_chair", "Chair_G11d03", -0.75f, -19.6f, 90f, Kind.Mover));
            GameObject table = Old(c, "Table_Model"), tableBox = Old(c, "Table");
            U(c, () => OnTop(c, table, "coffee_mug", "Coffee_Mug_G11d04", -1.0f, 0.2f, 60f, tableBox));
            U(c, () => OnTop(c, table, "paper_flat", "Paper_G11d05", 0.3f, -0.2f, 9f, tableBox));
            U(c, () => OnTop(c, table, "coffee_mug", "Coffee_Mug_G11d06", 1.2f, 0.15f, 210f, tableBox));
            U(c, () => OnTop(c, table, "folder", "Folder_G11d07", -0.3f, 0.25f, -15f, tableBox));
            GameObject counter = Old(c, "Counter_Model"), counter1 = Old(c, "Counter_Model_1"), counterBox = Old(c, "Counter");
            U(c, () => OnTop(c, counter, "kettle", "Kettle_G11d08", -0.3f, 0f, 190f, counterBox));
            U(c, () => OnTop(c, counter1, "potted_plant", "Potted_Plant_G11d09", 0.8f, 0f, 0f, counterBox));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G11d10", 'W', -18.55f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G11d11", 'S', 3.4f, Kind.Static));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_G11d12", 'N', 2.0f, Kind.Deco, bottom: 2.2f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_G11d13", 'S', 5.4f, Kind.Deco, bottom: 1.5f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G11d14", 'W', -18.55f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G11d15", 'S', -1.6f, Kind.Deco, bottom: 2.5f, turn: 25f));
        }

        /// <summary>
        /// G13b, the main entrance waiting hall (round 610: the reception desk by the street door, three kiosks, three rows of seats, two queue
        /// screens, two vending machines; the shutters are down for the lockdown). The second pass (Bruno 2026-12-15): the hall looks as the
        /// people left it. Coats over the backs of the seats, bags and magazines on them, suitcases at the ends of the rows, a low table with
        /// magazines and three plants, and a toy corner on the north wall between the clinic and the slides. The seat rows keep
        /// their 1.9 m (T84) and the ways between the doors stay free.
        /// </summary>
        private static void G13b(Ctx c)
        {
            // The magazine table at the east end of the second row: the middle of Cam_G13b_02 and Cam_G13b_03.
            U(c, () => Free(c, "dressing2/magazine_table", "Magazine_Table_G13bd30", 7.36f, -4.7f, 0f, Kind.Static));
            // The toy corner, on the north wall between the clinic door and the slides. Cam_G13b_axis stands 3 m from it and has one ray to
            // spare, so each thing takes the first place of its list where that camera stays under the frame rule.
            First(c, new[] { 0.5f, 0.4f, 0.6f, 0.3f, 0.7f, 0.2f }, new[] { -0.55f, -0.6f, -0.65f, -0.5f },
                (x, z) => Free(c, "dressing2/kids_table", "Kids_Table_G13bd32", x, z, 180f, Kind.Static));
            First(c, new[] { 1.25f, 1.1f, 0.95f, 0.8f, 0.5f, 0.2f, -0.1f, -0.4f, -0.6f }, new[] { -1.05f, -1.1f, -0.95f, -0.35f, -0.45f },
                (x, z) => Free(c, "dressing2/toy_blocks", "Toy_Blocks_G13bd33", x, z, 170f, Kind.Static));
            U(c, () => Free(c, "dressing2/play_mat", "Play_Mat_G13bd34", 0.35f, -0.8f, 0f, Kind.Deco));
            // The plants: at the east ends of the third and the first row, and beside the door to G5.
            U(c, () => Free(c, "dressing2/floor_plant", "Floor_Plant_G13bd35", 7.32f, -2.8f, 0f, Kind.Static));
            First(c, new[] { -5.25f, -5.2f, -5.3f }, new[] { 0.02f, 0.1f },
                (z, gap) => AtWall(c, "dressing2/floor_plant", "Floor_Plant_G13bd37", 'E', z, Kind.Static, turn: 60f, gap: gap, tight: true));
            First(c, new[] { 7.3f, 7.38f, 7.46f }, new[] { -6.5f, -6.65f, -6.8f, -6.95f, -7.1f, -6.35f },
                (x, z) => Free(c, "dressing2/floor_plant", "Floor_Plant_G13bd36", x, z, 120f, Kind.Static));
            // The coats and the bags. Row 0 to 5: the first row (west, east), the second, the third. The seats: -0.895, -0.295, 0.295, 0.895.
            var row = new GameObject[6];
            for (int i = 0; i < 6; i++) row[i] = Old(c, "R610_Entrance/Look_Row_Seats_" + i);
            const float s0 = -0.895f, s1 = -0.295f, s2 = 0.295f, s3 = 0.895f, pan = 0.343f;
            U(c, () => InSeat(c, row[4], "dressing2/coat_red", "Coat_G13bd40", s2));
            U(c, () => InSeat(c, row[4], "dressing2/tote", "Tote_G13bd41", s3, pan, -0.1f));
            U(c, () => InSeat(c, row[5], "dressing2/backpack", "Backpack_G13bd42", s1, pan, -0.06f));
            U(c, () => InSeat(c, row[5], "dressing2/coat_navy", "Coat_G13bd43", s3));
            U(c, () => InSeat(c, row[3], "dressing2/coat_camel", "Coat_G13bd44", s2));
            U(c, () => InSeat(c, row[3], "dressing2/handbag", "Handbag_G13bd45", s3, pan, 0f, 8f));
            U(c, () => InSeat(c, row[2], "dressing2/coat_navy", "Coat_G13bd46", s1));
            U(c, () => InSeat(c, row[2], "dressing2/backpack", "Backpack_G13bd47", s3, pan, -0.06f));
            U(c, () => InSeat(c, row[1], "dressing2/coat_red", "Coat_G13bd48", s1));
            U(c, () => InSeat(c, row[1], "dressing2/tote", "Tote_G13bd49", s0, pan, -0.1f));
            U(c, () => InSeat(c, row[0], "dressing2/coat_camel", "Coat_G13bd50", s3));
            GameObject b10s = Old(c, "Bench_10_S_Model"), b6s = Old(c, "Bench_6_S_Model"), b6n = Old(c, "Bench_6_N_Model"), b10n = Old(c, "Bench_10_N_Model");
            U(c, () => InSeat(c, b6n, "dressing2/coat_red", "Coat_G13bd52", s2, also: Old(c, "Bench_6_N")));
            U(c, () => InSeat(c, b6n, "dressing2/tote", "Tote_G13bd53", s1, pan, -0.1f, 0f, Old(c, "Bench_6_N")));
            U(c, () => InSeat(c, b6s, "dressing2/coat_navy", "Coat_G13bd54", s2, also: Old(c, "Bench_6_S")));
            U(c, () => InSeat(c, b10s, "dressing2/handbag", "Handbag_G13bd55", s1, pan, 0f, 0f, Old(c, "Bench_10_S")));
            U(c, () => InSeat(c, b10n, "dressing2/backpack", "Backpack_G13bd56", s2, pan, -0.06f, 0f, Old(c, "Bench_10_N")));
            U(c, () => InSeat(c, row[4], "dressing2/magazines", "Magazines_G13bd57", s0, pan, 0.04f));
            U(c, () => InSeat(c, row[5], "dressing2/magazines", "Magazines_G13bd58", s0, pan, 0.04f, 30f));
            U(c, () => InSeat(c, row[3], "dressing2/magazines", "Magazines_G13bd59", s0, pan, 0.04f, -25f));
            U(c, () => InSeat(c, row[0], "coffee_mug", "Coffee_Mug_G13bd23", s0, pan, 0.05f, 75f));
            U(c, () => InSeat(c, row[2], "toy", "Toy_G13bd15", s0, pan, -0.02f, 10f));
            U(c, () => InSeat(c, b6s, "folder", "Folder_G13bd29", s1, pan, 0.04f, 12f, Old(c, "Bench_6_S")));
            // The suitcases at the west ends of the rows.
            U(c, () => Free(c, "dressing2/suitcase", "Suitcase_G13bd60", 1.66f, -2.85f, 80f, Kind.Static));
            U(c, () => Free(c, "dressing2/suitcase_b", "Suitcase_G13bd61", 1.68f, -4.75f, 95f, Kind.Static));
            U(c, () => AtWall(c, "wheelchair", "Wheelchair_G13bd05", 'E', -1.75f, Kind.Static, turn: 90f));
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_G13bd04", 'E', -2.6f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G13bd02", 'S', 4.05f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_G13bd03", 'N', 4.15f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_G13bd07", 'E', -5.95f, Kind.Static));
            // The desk is one solid of the entrance group (the two monitors and the phone stand on it at 0.76 m), so the group is the host and
            // the things go between the monitors and the phone by hand.
            GameObject entrance = Old(c, "R610_Entrance");
            GameObject OnDesk(string thing, string name, float x, float z, float yaw) { c.host = entrance; return Free(c, thing, name, x, z, yaw, Kind.Deco, 0.765f); }
            U(c, () => OnDesk("in_tray", "In_Tray_G13bd08", -2.1f, -7.36f, 0f));
            U(c, () => OnDesk("clipboard", "Clipboard_G13bd09", -2.72f, -7.45f, 5f));
            U(c, () => OnDesk("coffee_mug", "Coffee_Mug_G13bd10", -1.3f, -7.45f, 140f));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_G13bd19", 'E', -1.9f, Kind.Deco, bottom: 2.6f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_G13bd20", 'E', -2.95f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G13bd21", 'E', -5.0f, Kind.Deco, bottom: 1.5f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G13bd22", 'E', -0.6f, Kind.Deco, bottom: 3.0f, turn: -25f));
        }

        /// <summary>
        /// W18, the drug store off W13 (a reward on the code loop: 2 capsules on the counter). The second pass (Bruno 2026-12-15): a wall of
        /// drugs on each side. Three racks 0.05 m deep (a thing that flat on its wall is no near prop for the frame rule; both cameras were near their limit) full of boxes,
        /// bottles and labelled bins, one shelf over the counter, six labelled bins under it, boxes on the steel shelves. Nothing covers the
        /// capsules or the door.
        /// </summary>
        private static void W18(Ctx c)
        {
            GameObject counter = Old(c, "Counter_Model"), counterBox = Old(c, "Counter");
            U(c, () => AtWall(c, "dressing2/drug_shelf", "Drug_Shelf_W18d20", 'N', 25.8f, Kind.Deco, bottom: 1.15f, gap: 0.001f));
            U(c, () => On(c, counter, "dressing2/bin_row_a", "Bin_Row_W18d21", 25.31f, -9.45f, 0.131f, 180f, counterBox));
            U(c, () => On(c, counter, "dressing2/bin_row_b", "Bin_Row_W18d22", 26.29f, -9.45f, 0.131f, 180f, counterBox));
            U(c, () => AtWall(c, "dressing2/drug_rack_a", "Drug_Rack_W18d23", 'W', -12.67f, Kind.Static, gap: 0.001f, tight: true));
            U(c, () => AtWall(c, "dressing2/drug_rack_b", "Drug_Rack_W18d24", 'E', -12.56f, Kind.Static, gap: 0.001f, tight: true));
            U(c, () => AtWall(c, "dressing2/drug_rack_a", "Drug_Rack_W18d25", 'N', 23.93f, Kind.Static, gap: 0.001f, tight: true));
            U(c, () => On(c, counter, "dressing2/med_bottles", "Med_Bottles_W18d26", 25.8f, -9.36f, 0.853f, 180f, counterBox));
            U(c, () => OnTop(c, counter, "logbook", "Logbook_W18d07", -0.85f, 0.05f, 4f, counterBox));
            GameObject fridge = Old(c, "Fridge_Drugs_Model"), fridgeBox = Old(c, "Fridge_Drugs");
            U(c, () => OnTop(c, fridge, "dressing2/med_boxes_b", "Med_Boxes_W18d28", -0.1f, 0f, 250f, fridgeBox));
            U(c, () => On(c, fridge, "dressing2/cold_sign", "Cold_Sign_W18d29", 26.98f, -11.2f, 1.2f, 270f, fridgeBox));
            // The steel shelves on the south wall: the boards at 0.125, 0.598, 1.071, 1.544 and 1.991 m.
            float[] board = { 0.128f, 0.601f, 1.074f, 1.547f, 1.994f };
            int n = 30;
            for (int s = 0; s < 3; s++)
            {
                GameObject shelf = Old(c, $"Shelves_{s}_Model"), shelfBox = Old(c, "Shelves_" + s);
                float x = 24.2f + 1.3f * s;
                for (int k = 4; k >= 0; k--)
                {
                    string id = (n++).ToString(), thing = (s + k) % 2 == 0 ? "carton_row" : "box_row";
                    float y = board[k], yaw = k % 2 == 0 ? 0f : 180f;
                    U(c, () => On(c, shelf, "dressing2/" + thing, (thing == "box_row" ? "Box_Row_W18d" : "Carton_Row_W18d") + id, x, -13.6f, y, yaw, shelfBox));
                }
            }
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W18d09", 'E', -9.6f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W18d10", 'W', -9.62f, Kind.Static));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W18d11", 'E', -12.0f, Kind.Deco, bottom: 2.15f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_W18d13", 'E', -9.4f, Kind.Deco, bottom: 2.4f, turn: -25f));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_W18d14", 'W', -9.6f, Kind.Deco, bottom: 1.4f, flat: true));
        }

        /// <summary>
        /// G20, the gallery (5 x 6 m, three ways out and a 4 m opening to G2: she sees the fireteam of G2 from here). The second pass (Bruno
        /// 2026-12-15): seven framed prints on the three walls (the sun, the sky, the fields, the tower: the taste of the owners, and no
        /// word about it), and two low tables with leaflets, one under the directory side of the north wall, one on the south wall. The way
        /// from G1 to G2 and the view to G2 stay free. The planter is a puzzle stop of mk_orzabal: no new planter.
        /// </summary>
        private static void G20(Ctx c)
        {
            U(c, () => AtWall(c, "dressing2/print_orbits", "Print_G20d20", 'N', 6.24f, Kind.Deco, bottom: 1.5f, gap: 0.004f));
            U(c, () => AtWall(c, "dressing2/print_tower", "Print_G20d21", 'N', 8.98f, Kind.Deco, bottom: 1.25f, gap: 0.004f));
            U(c, () => AtWall(c, "dressing2/print_horizon", "Print_G20d22", 'N', 7.6f, Kind.Deco, bottom: 2.33f, gap: 0.004f));
            U(c, () => AtWall(c, "dressing2/print_fields", "Print_G20d23", 'W', 4.35f, Kind.Deco, bottom: 1.5f, gap: 0.004f));
            U(c, () => AtWall(c, "dressing2/print_sun", "Print_G20d24", 'S', 6.3f, Kind.Deco, bottom: 1.2f, gap: 0.004f));
            U(c, () => AtWall(c, "dressing2/print_arcs", "Print_G20d25", 'S', 9.35f, Kind.Deco, bottom: 1.3f, gap: 0.004f));
            U(c, () => AtWall(c, "dressing2/leaflet_table", "Leaflet_Table_G20d26", 'S', 6.4f, Kind.Static));
            U(c, () => AtWall(c, "dressing2/leaflet_table", "Leaflet_Table_G20d27", 'N', 6.72f, Kind.Static));
            GameObject benchA = Old(c, "Bench_A_Model"), benchB = Old(c, "Bench_B_Model");
            U(c, () => InSeat(c, benchA, "dressing2/magazines", "Magazines_G20d28", 0.295f, 0.343f, 0.04f, 10f, Old(c, "Bench_A")));
            U(c, () => InSeat(c, benchB, "dressing2/magazines", "Magazines_G20d30", -0.295f, 0.343f, 0.04f, -15f, Old(c, "Bench_B")));
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_G20d01", 'S', 5.45f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_G20d03", 'W', 0.6f, Kind.Static));
            U(c, () => AtWall(c, "comment_box", "Comment_Box_G20d05", 'W', 5.25f, Kind.Deco, bottom: 1.0f));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_G20d06", 'S', 5.45f, Kind.Deco, bottom: 2.1f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_G20d09", 'W', 1.1f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G20d11", 'S', 5.4f, Kind.Deco, bottom: 3.0f, turn: 25f));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G20d12", 'N', 9.6f, Kind.Deco, bottom: 3.0f, turn: -25f));
        }

        /// <summary>
        /// G21, the loading dock (a service space in use, not abandoned): the roller door shut, the bumpers, two pallets with the capsules,
        /// the laundry carts, the cage trolley, the porter who hides by the roller door. Oxygen cylinders and a drum in the south-west corner,
        /// a steel shelf with crates by the roller door, a mop bucket and a stack of crates on the east side, the beacon and the phone of a
        /// dock. The way from the G18 door to the roller door stays free, and so do the pallets.
        /// </summary>
        private static void G21(Ctx c)
        {
            GameObject shelf = U(c, () => AtWall(c, "steel_shelves", "Steel_Shelves_G21d04", 'W', 18.2f, Kind.Static));
            GameObject drum = U(c, () => Free(c, "oil_drum", "Oil_Drum_G21d03", 54.55f, 13.7f, 20f, Kind.Static));
            U(c, () => AtWall(c, "gas_cylinder", "Gas_Cylinder_G21d01", 'W', 13.5f, Kind.Static));
            U(c, () => AtWall(c, "gas_cylinder", "Gas_Cylinder_G21d02", 'W', 13.85f, Kind.Static));
            U(c, () => Free(c, "mop_bucket", "Bucket_G21d07", 57.45f, 13.45f, 0f, Kind.Static));
            GameObject crate = U(c, () => Free(c, "plastic_crate", "Plastic_Crate_G21d08", 58.5f, 16.5f, 90f, Kind.Static));
            U(c, () => OnTop(c, crate, "plastic_crate", "Plastic_Crate_G21d09", 0f, 0f, 84f));
            U(c, () => OnTop(c, shelf, "plastic_crate", "Plastic_Crate_G21d05", 0f, -0.25f, 0f));
            U(c, () => OnTop(c, shelf, "plastic_crate", "Plastic_Crate_G21d06", 0f, 0.27f, 3f));
            U(c, () => OnTop(c, drum, "clipboard", "Clipboard_G21d17", 0.05f, 0f, 30f));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_G21d12", 'S', 54.0f, Kind.Static));
            U(c, () => AtWall(c, "warning_beacon", "Warning_Beacon_G21d10", 'N', 58.3f, Kind.Deco, bottom: 2.6f));
            U(c, () => AtWall(c, "junction_box", "Junction_Box_G21d11", 'E', 17.2f, Kind.Deco, bottom: 1.6f, flat: true));
            U(c, () => AtWall(c, "wall_phone", "Wall_Phone_G21d13", 'S', 57.6f, Kind.Deco, bottom: 1.2f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_G21d14", 'E', 13.5f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "fire_alarm", "Fire_Alarm_G21d16", 'S', 54.6f, Kind.Deco, bottom: 1.4f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_G21d15", 'W', 18.6f, Kind.Deco, bottom: 2.8f, turn: 25f));
        }

        /// <summary>
        /// U0, the dust tunnel (round 510: plastic on the wall, a dust heap, the first growth in a crack; dread before the Crown beat; the
        /// steel door of the art puzzle to U1; the hand truck for the statue copies). A building site still in use: a cement mixer and a
        /// ladder in the east corners, a gas cylinder, a beacon over the steel door. The way from G5 to the steel door, the hand truck and the
        /// dust heap with its crack stay free.
        /// </summary>
        private static void U0(Ctx c)
        {
            // The cement mixer pushed Cam_U0_01 over the frame rule: a stack of two crates stands in its corner.
            GameObject crate = U(c, () => Free(c, "plastic_crate", "Plastic_Crate_U0d08", 21.5f, -16.45f, 90f, Kind.Static));
            U(c, () => OnTop(c, crate, "plastic_crate", "Plastic_Crate_U0d09", 0f, 0f, 96f));
            U(c, () => Free(c, "step_ladder", "Step_Ladder_U0d02", 21.43f, -20.3f, 90f, Kind.Static));
            U(c, () => AtWall(c, "gas_cylinder", "Gas_Cylinder_U0d03", 'E', -17.0f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_U0d04", 'N', 18.95f, Kind.Static));
            U(c, () => AtWall(c, "warning_beacon", "Warning_Beacon_U0d05", 'S', 21.3f, Kind.Deco, bottom: 2.3f));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_U0d07", 'E', -20.4f, Kind.Deco, bottom: 1.6f, flat: true));
        }

        /// <summary>
        /// W8b, the small computer room (31 whole props, most of them disc cases: over the target of 15). The program disc on the desk and
        /// the shelf of disc cases stay clear. The empty south-west corner gets a file cabinet, a bin, an extinguisher, a clock and a card.
        /// </summary>
        private static void W8b(Ctx c)
        {
            GameObject cab = U(c, () => AtWall(c, "file_cabinet", "File_Cabinet_W8bd01", 'W', 6.0f, Kind.Static));
            U(c, () => AtWall(c, "office_bin", "Office_Bin_W8bd02", 'S', 14.1f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W8bd03", 'S', 13.5f, Kind.Static));
            U(c, () => OnTop(c, cab, "clipboard", "Clipboard_W8bd04", 0f, 0f, 95f));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W8bd05", 'E', 8.2f, Kind.Deco, bottom: 2.1f, flat: true));
            U(c, () => AtWall(c, "laminated_card", "Laminated_Card_W8bd06", 'W', 6.9f, Kind.Deco, bottom: 1.45f, flat: true));
            U(c, () => AtWall(c, "cctv_camera", "CCTV_W8bd07", 'N', 13.4f, Kind.Deco, bottom: 2.4f, turn: 25f));
        }

        /// <summary>
        /// W15, the staff break room with Gene's party (34 whole props, spartan: round 290). The east half and the south wall showed bare
        /// floor: a bank of seats on the south wall, a side table under the banner with the leftovers of the party, the water cooler, an
        /// extinguisher and a clock. The party table, the counter and the door stay clear.
        /// </summary>
        private static void W15(Ctx c)
        {
            GameObject seats = U(c, () => AtWall(c, "waiting_seats", "Waiting_Chairs_W15d01", 'S', 31.5f, Kind.Static));
            GameObject side = U(c, () => AtWall(c, "staff_table", "Side_Table_W15d03", 'E', 11.2f, Kind.Static, turn: 90f));
            U(c, () => OnSeat(c, seats, "coffee_mug", "Coffee_Mug_W15d02", 0.3f, 30f));
            U(c, () => OnTop(c, side, "pizza_box", "Pizza_Box_W15d04", 0f, -0.4f, 8f));
            U(c, () => OnTop(c, side, "soda_can", "Soda_Can_W15d05", -0.1f, 0.2f, 0f));
            U(c, () => AtWall(c, "water_cooler", "Water_Cooler_W15d06", 'S', 33.3f, Kind.Static));
            U(c, () => AtWall(c, "fire_extinguisher", "Fire_Extinguisher_W15d07", 'W', 9.7f, Kind.Static));
            U(c, () => AtWall(c, "wall_clock", "Wall_Clock_W15d08", 'S', 28.9f, Kind.Deco, bottom: 2.1f, flat: true));
            U(c, () => OnTop(c, side, "soda_can", "Soda_Can_W15d09", 0.15f, 0.45f, 0f));
        }

        /// <summary>What a prop of this pass must not cover in each room (plan, the frame of the room's [Props]; maxTop 0: nothing).</summary>
        private static List<(string what, float x0, float z0, float x1, float z1, float maxTop)> Zones(string id)
        {
            var z = new List<(string, float, float, float, float, float)>();
            switch (id)
            {
                case "G7":
                    z.Add(("the door to G5", 10.6f, -13.0f, 12.0f, -11.0f, 0f));
                    z.Add(("the door to G13b", 7.0f, -10.5f, 9.0f, -9.0f, 0f));
                    z.Add(("the way between the two doors", 7.2f, -11.8f, 10.6f, -10.5f, 0f));
                    z.Add(("the two staff hiders", 10.2f, -16.0f, 12.0f, -13.4f, 0f));
                    z.Add(("the capsule", 5.5f, -10.5f, 6.5f, -9.5f, 0f));
                    z.Add(("the motorbike poster", 4.0f, -13.3f, 5.0f, -11.7f, 0f));
                    z.Add(("the view of the TV", 4.0f, -14.8f, 5.9f, -13.2f, 0f));
                    break;
                case "G10":
                    z.Add(("the door to G2", 29.0f, -1.3f, 31.0f, -0.15f, 0f));
                    z.Add(("the door to G18", 35.0f, -1.3f, 36.8f, -0.15f, 0f));
                    z.Add(("the door to G5", 28.15f, -4.4f, 29.4f, -2.6f, 0f));
                    z.Add(("the north half (the flank loop of G2, G18 and G5)", 28.15f, -2.05f, 36.6f, -0.15f, 0f));
                    z.Add(("the hider (the cook)", 35.2f, -3.3f, 36.6f, -1.7f, 0f));
                    z.Add(("the hider (the server)", 32.3f, -3.3f, 33.5f, -1.7f, 0f));
                    z.Add(("the front of the hot counter and the radio", 36.0f, -4.5f, 36.7f, -0.5f, 0f));
                    break;
                case "G11":
                    z.Add(("the door to G8", 4.7f, -19.9f, 5.85f, -18.1f, 0f));
                    z.Add(("the door to G15", 1.0f, -21.85f, 3.0f, -20.8f, 0f));
                    z.Add(("the table and its chairs", -0.4f, -21.0f, 4.2f, -18.2f, 1.1f));
                    z.Add(("the front of the sink", -0.95f, -18.2f, -0.25f, -16.6f, 0f));
                    z.Add(("the front of the counter", -1.0f, -17.4f, 4.0f, -16.65f, 0f));
                    z.Add(("the front of the fridge (L14)", 4.6f, -17.6f, 5.85f, -17.0f, 0f));
                    z.Add(("the front of the lockers (L28)", -1.35f, -21.5f, -0.45f, -20.0f, 0f));
                    break;
                case "G13b":
                    z.Add(("the shutters of the street door", -3.95f, -8.85f, -3.3f, -0.15f, 0f));
                    z.Add(("the queue at the reception (the trolley and the barrier)", -3.6f, -6.8f, -0.9f, -3.9f, 0f));
                    // The toy corner stands on the north wall between the clinic door and the slides, the suitcases at the row ends: the aisle keeps 2.5 m.
                    z.Add(("the west aisle (the clinic, the slides and the G13 door)", -1.2f, -9.0f, 1.35f, -1.35f, 0f));
                    z.Add(("the door to G24", -2.8f, -1.4f, -1.2f, 0f, 0f));
                    z.Add(("the slides to G1", 1.65f, -1.5f, 3.95f, 0f, 0f));
                    z.Add(("the front of the kiosks", 1.2f, -8.3f, 3.6f, -7.0f, 0f));
                    z.Add(("the aisle between the first and second rows", 2.0f, -6.26f, 7.0f, -5.14f, 0f));
                    z.Add(("the aisle between the second and third rows", 2.0f, -4.36f, 7.0f, -3.24f, 0f));
                    z.Add(("the front of the third row", 2.0f, -2.46f, 7.0f, -1.0f, 0f));
                    z.Add(("the east aisle (G7 to G20; the row ends keep 0.7 m for the table and the plants)", 7.7f, -8.0f, 10.9f, -1.0f, 0f));
                    z.Add(("the door to G5", 10.6f, -4.9f, 12.0f, -3.1f, 0f));
                    z.Add(("the door to G20", 7.0f, -1.4f, 9.0f, 0f, 0f));
                    z.Add(("the door to G7", 7.0f, -9.0f, 9.0f, -7.6f, 0f));
                    z.Add(("the door to G13", -1.0f, -9.0f, 1.0f, -7.6f, 0f));
                    z.Add(("the front of the vending machines", 10.0f, -7.9f, 10.95f, -6.1f, 0f));
                    break;
                case "W18":
                    z.Add(("the door to W13", 23.15f, -12.0f, 24.4f, -10.0f, 0f));
                    z.Add(("the middle of the room", 24.4f, -12.9f, 26.9f, -10.0f, 0f));
                    z.Add(("the front of the counter (the capsules)", 24.6f, -10.4f, 27.0f, -9.75f, 0f));
                    z.Add(("the front of the drug fridge", 26.3f, -11.6f, 27.0f, -10.8f, 0f));
                    z.Add(("the front of the shelves", 23.8f, -13.35f, 27.4f, -12.9f, 0f));
                    break;
                case "G20":
                    z.Add(("the door to G1", 5.15f, 1.5f, 6.4f, 3.5f, 0f));
                    z.Add(("the opening to G2 (her view of the fireteam)", 8.6f, 0.3f, 10.0f, 4.7f, 0f));
                    z.Add(("the door to G13b", 7.0f, 0.15f, 9.0f, 1.25f, 0f));
                    z.Add(("the way from G1 to G2", 5.15f, 2.0f, 10.0f, 4.55f, 0f));
                    z.Add(("the front of the directory", 7.3f, 5.0f, 8.4f, 5.85f, 0.5f));
                    break;
                case "G21":
                    z.Add(("the door to G18", 55.0f, 13.15f, 57.0f, 14.5f, 0f));
                    z.Add(("the way from the door to the dock", 55.0f, 13.15f, 57.0f, 17.6f, 0f));
                    z.Add(("the roller door and its apron", 54.3f, 17.6f, 57.7f, 18.85f, 0f));
                    z.Add(("the porter who hides", 56.6f, 17.3f, 58.4f, 18.85f, 0f));
                    z.Add(("the pallets with the capsules", 53.15f, 14.5f, 54.6f, 17.3f, 0f));
                    break;
                case "U0":
                    z.Add(("the door to G5", 19.1f, -17.3f, 20.9f, -16.15f, 0f));
                    z.Add(("the steel door to U1", 19.0f, -20.85f, 21.0f, -19.7f, 0f));
                    z.Add(("the way from G5 to U1", 19.3f, -20.85f, 20.7f, -16.15f, 0f));
                    z.Add(("the hand truck and its way out", 18.15f, -20.0f, 20.3f, -18.8f, 0f));
                    z.Add(("the dust heap, the crack and the growth", 20.7f, -19.3f, 21.85f, -17.7f, 0f));
                    break;
                case "W8b":
                    z.Add(("the door to W8", 15.0f, 5.15f, 17.0f, 6.3f, 0f));
                    z.Add(("the way to the desk and the program disc", 15.0f, 5.15f, 16.4f, 8.2f, 0f));
                    z.Add(("the front of the shelf of disc cases", 15.7f, 6.1f, 16.36f, 7.5f, 0f));
                    break;
                case "W15":
                    z.Add(("the door to W2", 24.15f, 11.8f, 25.4f, 13.7f, 0f));
                    z.Add(("the party table and its chairs", 27.8f, 9.15f, 30.2f, 12.0f, 0f));
                    z.Add(("the way from the door to the table", 24.15f, 10.6f, 28.0f, 12.8f, 0f));
                    z.Add(("the front of the counter", 25.9f, 12.5f, 32.2f, 13.35f, 0f));
                    z.Add(("the front of the fridge", 32.5f, 12.2f, 33.85f, 13.0f, 0f));
                    break;
            }
            return z;
        }
    }
}
#endif
