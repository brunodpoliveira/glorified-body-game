#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 778: the ward storage W17 grows into the old place of the cold room (DEMO_PLAN §5.1, W17). The new part is a hall of
    /// 8 x 8 m (x 0 to 8, z -26 to -18) west of the old room: the old fire doorway of W11 opens into it, and a wide opening joins it
    /// to the old room. Its south side is a cage: behind it the shelves go on into the dark (no floor she walks, no collider). The
    /// rolling shelves of the pill puzzle stand on its west wall (Act1Wing.Story.cs). The hall is built as a room of its own far from
    /// the level (the kit: the shell, the cameras), then its parts go under [W17]: one room, one id.
    /// </summary>
    public static partial class Act1Wing
    {
        public const string Storage = "W17", StorageBuildId = "W17x";
        /// <summary>The hall she walks (world metres, floor 2).</summary>
        public static readonly Vector4 StorageHall = new Vector4(0f, -26f, 8f, -18f);
        public const float StorageOldDoorX = 5.25f, StorageOpeningZ = -20f, StorageOpeningWidth = 2.4f;
        private static string F2 => DemoItems.Floor2;

        private static void ApplyStorage(Scene scene, GameObject world, bool whole, List<string> done)
        {
            Room w17 = Find(world, Storage), w11 = Find(world, "W11");
            if (w17 == null || w11 == null) return;
            if (w17.transform.Find("[Room]/[Grown]") != null) { StorageCeiling(w17); return; }
            if (Find(world, Cold) != null && !ColdMoved(Find(world, Cold))) return; // the cold room still stands in the place
            var spec = Spec(StorageBuildId, "STORAGE", F2, StorageHall.x, StorageHall.y, StorageHall.z, StorageHall.w, 3f, DressStorage,
                D('N', StorageOldDoorX, "W11"), D('E', StorageOpeningZ, Storage, StorageOpeningWidth));
            Dictionary<string, DemoRoom> built = BuildRooms(scene, world, new List<RoomSpec> { spec }, ledger =>
            {
                // The south wall of W11 stands (x 2.85 to 13.15), with its lintel over the old fire doorway.
                ledger.Claim(F2, true, StorageHall.w + BuildShift, 2.85f, 13.15f);
                ledger.Once($"lintel|{F2}|z|{StorageHall.w + BuildShift:0.00}|{StorageOldDoorX - 0.8f:0.00}");
            }, _ => new Vector3(0f, 0f, -BuildShift), "the storage hall");
            GameObject hall = built[StorageBuildId].Root;

            // The cage: the south wall keeps its collider and loses its look; bars stand in its place.
            Transform shell = hall.transform.Find("[Room]");
            foreach (Transform t in shell)
                if (t.name.StartsWith("Wall_S_") && t.GetComponent<Renderer>() != null) t.GetComponent<Renderer>().enabled = false;

            // One room: the parts of the hall go under [W17].
            Transform root = w17.transform;
            GameObject grown = MenuLoopSetup.EnsureChild(root.Find("[Room]").gameObject, "[Grown]");
            foreach (Transform t in Kids(shell)) { t.name = "Hall_" + t.name; t.SetParent(grown.transform, true); }
            foreach (string group in new[] { "[Props]", "[Figures]", "[Story]", "[Lights]" })
            {
                Transform from = hall.transform.Find(group);
                if (from == null) continue;
                GameObject to = MenuLoopSetup.EnsureChild(root.gameObject, group);
                foreach (Transform t in Kids(from)) t.SetParent(to.transform, true);
            }
            GameObject cams = MenuLoopSetup.EnsureChild(root.gameObject, "[Cameras]");
            Transform hallCams = hall.transform.Find("[Cameras]");
            if (hallCams != null)
                foreach (Transform t in Kids(hallCams))
                {
                    t.name = t.name.Replace("_" + StorageBuildId + "_", "_" + Storage + "_x");
                    FixedCamera fc = t.GetComponent<FixedCamera>();
                    if (fc != null) { fc.cameraName = t.name; fc.sees = new[] { Storage, "W11" }; MenuLoopSetup.EnsureComponent<CameraSight>(t.gameObject); EditorUtility.SetDirty(fc); }
                    t.SetParent(cams.transform, true);
                }
            foreach (Transform t in Kids(hall.transform))
                if (t.name.StartsWith("ShotPoint_")) { t.name = t.name.Replace("_" + StorageBuildId + "_", "_" + Storage + "_x"); t.SetParent(root, true); }
            Object.DestroyImmediate(hall);

            // The old room opens to the hall: the shelves and the face of its west wall go (the hall's east wall has the opening).
            foreach (string gone in new[] { "[Props]/Shelves_W", "[Props]/Shelves_W_Model", "[Props]/Shelves_W_Model_1", "[Props]/Shelves_W_Model_2", "[Room]/[Surfaces]/Face_Wall_W_00", "[Room]/[Surfaces]/Skirting_W_00" })
            {
                Transform t = root.Find(gone);
                if (t != null) t.gameObject.SetActive(false);
            }
            Vector4 old = w17.rect;
            w17.rect = new Vector4(Mathf.Min(old.x, StorageHall.x), Mathf.Min(old.y, StorageHall.y), Mathf.Max(old.z, StorageHall.z), Mathf.Max(old.w, StorageHall.w));
            EditorUtility.SetDirty(w17);
            StorageCeiling(w17);
            var mouth = new Vector3(StorageOldDoorX, 0f, StorageHall.w);
            Act1Round610.AddExit(w17, "W11", mouth, Vector3.forward, 1.6f);
            Act1Round610.AddExit(w11, Storage, mouth, Vector3.back, 1.6f);
            Act1Round610.Sees(w11, Storage);
            Lamp(w17, "Hall_Lamp_0", new Vector3(5.2f, 2.7f, -20.5f), new Color(1f, 0.93f, 0.8f), 2.4f, 8f);
            Lamp(w17, "Hall_Lamp_1", new Vector3(4.5f, 2.7f, -24f), new Color(1f, 0.93f, 0.8f), 1.6f, 7f);
            Physics.SyncTransforms();
            Log.Add($"W17: the hall {StorageHall} under [W17], its rect now {w17.rect}; {cams.GetComponentsInChildren<FixedCamera>(true).Length} cameras");
            done.Add("the storage W17 in the old place of the cold room");
        }

        /// <summary>
        /// One ceiling slab over the whole plan of W17 (the old room and the hall): the sight scan of a camera stops at the ceiling of
        /// its room, and the gap test wants a ceiling over the whole rect. The slab of the hall stays for its collider-free shape, not drawn.
        /// </summary>
        private static void StorageCeiling(Room w17)
        {
            Transform ceiling = w17.transform.Find("[Room]/Ceiling"), hall = w17.transform.Find("[Room]/[Grown]/Hall_Ceiling");
            if (ceiling == null) return;
            Vector4 r = w17.rect;
            Vector3 o = w17.transform.position;
            ceiling.position = new Vector3(o.x + (r.x + r.z) * 0.5f, ceiling.position.y, o.z + (r.y + r.w) * 0.5f);
            ceiling.localScale = new Vector3(r.z - r.x + 0.3f, ceiling.localScale.y, r.w - r.y + 0.3f);
            EditorUtility.SetDirty(ceiling);
            Renderer slab = hall != null ? hall.GetComponent<Renderer>() : null;
            if (slab != null && slab.enabled) { slab.enabled = false; EditorUtility.SetDirty(slab); }
        }

        private static List<Transform> Kids(Transform t)
        {
            var list = new List<Transform>();
            foreach (Transform k in t) list.Add(k);
            return list;
        }

        /// <summary>A plain box of the greybox with no collider (a thing she does not reach: the bars, the shelves in the dark).</summary>
        internal static GameObject Ghost(DemoRoom r, GameObject parent, string name, Vector3 centre, Vector3 size, float shade)
        {
            // A material of its own for each shade: DemoRoom.Grey(v) writes the shared grey of the rounded shade again (a shade of
            // 0.105 changed the 0.10 grey of every room in the first dry run).
            GameObject box = r.Box(parent, name, centre, size, DemoRoom.Colour("wing_shade_" + Mathf.RoundToInt(shade * 1000f), new Color(shade, shade, shade * 1.05f)));
            Collider c = box.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            box.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return box;
        }

        private static void DressStorage(DemoRoom r)
        {
            float x0 = StorageHall.x, z0 = StorageHall.y, x1 = StorageHall.z;
            Backing(r, "Back_N", true, StorageHall.w, 2.85f, 7.85f, 3f, -1f, StorageOldDoorX, 1.6f); // the south wall of W11, from this side
            // The part she walks.
            r.Prop("W17_Shelves_N", P(1.5f, 0f, -18.45f), new Vector3(2.4f, 2.0f, 0.5f), 0.3f);
            r.Prop("W17_Shelves_E", P(7.55f, 0f, -24f), new Vector3(0.6f, 2.0f, 3.2f), 0.3f);
            r.Prop("W17_Box_D", P(6.9f, 0f, -18.6f), new Vector3(0.6f, 0.5f, 0.6f), 0.45f);
            r.Prop("W17_Box_E", P(6.9f, 0.5f, -18.6f), new Vector3(0.5f, 0.4f, 0.5f), 0.5f);
            r.Prop("W17_Pallet", P(4.2f, 0f, -24.9f), new Vector3(1.2f, 0.9f, 1.0f), 0.4f);
            // The rolling stacks of the optional puzzle (Act1Wing.Story.cs), here so that the camera search knows them, and their own
            // camera: from the east, down the aisles, so every aisle that opens shows its floor.
            StoreStacks(r.Props, P(0f, 0f, 0f));
            r.ExtraCamera("stacks", P(5.0f, 2.85f, -23.7f), P(1.0f, 0.4f, -23.7f), 58f, P(1.75f, 1.5f, -23.7f), new Vector3(3.5f, 3f, 3.9f));
            // The cage on the south side (the wall under it keeps its collider): posts, rails, bars, a shut gate with its plate.
            GameObject cage = MenuLoopSetup.EnsureChild(r.Props, "W17_Cage");
            for (float x = x0; x <= x1 + 0.01f; x += 1f) Ghost(r, cage, $"Post_{x:0}", P(x, 1.5f, z0), new Vector3(0.07f, 3f, 0.07f), 0.5f);
            foreach (float y in new[] { 0.08f, 1.2f, 2.3f, 2.95f }) Ghost(r, cage, $"Rail_{y * 100f:0}", P((x0 + x1) * 0.5f, y, z0), new Vector3(x1 - x0, 0.05f, 0.05f), 0.5f);
            for (float x = x0 + 0.125f; x < x1; x += 0.125f) Ghost(r, cage, $"Bar_{x * 1000f:0}", P(x, 1.5f, z0), new Vector3(0.012f, 3f, 0.012f), 0.42f);
            Ghost(r, cage, "Gate_Frame_L", P(5.4f, 1.1f, z0 + 0.03f), new Vector3(0.08f, 2.2f, 0.08f), 0.62f);
            Ghost(r, cage, "Gate_Frame_R", P(6.6f, 1.1f, z0 + 0.03f), new Vector3(0.08f, 2.2f, 0.08f), 0.62f);
            Ghost(r, cage, "Gate_Frame_T", P(6f, 2.2f, z0 + 0.03f), new Vector3(1.28f, 0.08f, 0.08f), 0.62f);
            Ghost(r, cage, "Gate_Lock", P(5.55f, 1.05f, z0 + 0.06f), new Vector3(0.14f, 0.2f, 0.06f), 0.15f);
            r.Sign("W17_Sign_Cage", "CONTROLLED STORE\nPHARMACY STAFF ONLY", P(6f, 1.55f, z0 + 0.1f), Vector3.forward, new Vector2(0.9f, 0.34f), 36); // the words PROPOSED
            // Behind the cage: the store goes on into the dark (no collider, no floor of the map). The shades fall with the distance.
            GameObject dark = MenuLoopSetup.EnsureChild(r.Room, "W17_Beyond");
            Ghost(r, dark, "Deck", P(1f, -0.05f, -28.5f), new Vector3(14f, 0.1f, 5f), 0.07f);
            Ghost(r, dark, "Roof", P(1f, 3.05f, -28.5f), new Vector3(14f, 0.1f, 5f), 0.03f);
            Ghost(r, dark, "Back_S", P(1f, 1.5f, -31f), new Vector3(14.3f, 3f, 0.3f), 0.025f);
            Ghost(r, dark, "Back_W", P(-6f, 1.5f, -28.5f), new Vector3(0.3f, 3f, 5.3f), 0.025f);
            Ghost(r, dark, "Back_E", P(8f, 1.5f, -28.6f), new Vector3(0.3f, 3f, 4.9f), 0.03f);
            Ghost(r, dark, "Back_N", P(-3.1f, 1.5f, -26f), new Vector3(5.9f, 3f, 0.3f), 0.03f);
            int row = 0;
            for (float x = -4.6f; x <= 7.1f; x += 1.6f, row++)
            {
                float fade = x < 0f ? 0.55f : 1f; // the rows west of the cage are further from her
                for (int k = 0; k < 3; k++)
                {
                    float z = -26.9f - k * 1.35f, shade = new[] { 0.17f, 0.105f, 0.055f }[k] * fade;
                    Ghost(r, dark, $"Row_{row}_{k}", P(x, 1.1f, z), new Vector3(0.5f, 2.2f, 1.3f), shade);
                    Ghost(r, dark, $"Row_{row}_{k}_Boxes", P(x, 2.35f, z), new Vector3(0.44f, 0.3f, 0.9f), shade * 1.5f);
                }
            }
            // Two far lamps of the store: small pale panels, no light of their own (the effect of a long room, as the server room G17).
            Ghost(r, dark, "Far_Lamp_0", P(1.4f, 2.96f, -29.6f), new Vector3(0.9f, 0.03f, 0.2f), 0.4f);
            Ghost(r, dark, "Far_Lamp_1", P(4.6f, 2.96f, -30.3f), new Vector3(0.9f, 0.03f, 0.2f), 0.26f);
        }
    }
}
#endif
