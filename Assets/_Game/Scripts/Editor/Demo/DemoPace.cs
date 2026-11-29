#if UNITY_EDITOR
using System.Collections.Generic;
using GlorifiedBody.Player;
using UnityEngine;

namespace GlorifiedBody.Editor.Demo
{
    /// <summary>
    /// The four rooms for the pace (Bruno, 2026-11-27: "the additional rooms for better pacing", then "All four rooms" on the proposal
    /// renders/game_design/act1_pacing_proposal.png). Plan metres (x east, z north), as DemoPublic and DemoV2. The uses are PROPOSED.
    ///   G20, the gallery: between the stair landing G1 and the concourse G2 (the concourse gives its west 5 m: G2 starts at x 10). A wide
    ///        opening onto the concourse: she sees the fireteam before the fight. No enemy.
    ///   W18, the drug store: off the security post W13 (W9 has no free wall). The security post key opens it: a reward on the code loop.
    ///   G21, the loading dock: off the north wall of the Dining Hall G18, after the set piece. Two capsules, a hider, the roller door shut.
    ///   U0,  the dust tunnel: between the foyer G5 and sector C U1, behind the sheeted door (U1 moves 5 m south).
    ///        Plastic sheets, a dust heap, the first growth in a crack of the wall. No enemy. Dread before the Crown beat.
    /// </summary>
    public static class DemoPace
    {
        public static List<RoomSpec> PublicRooms() => new List<RoomSpec>
        {
            Spec("G20", "THE GALLERY", DemoItems.Floor1, DemoPublic.Music, 5, 0, 10, 6, 6f, G20,
                new Door('W', 2.5f, "G1"), new Door('E', 2.5f, "G2", width: 4f), new Door('S', 8, "G13b")),
            Spec("U0", "THE DUST TUNNEL", DemoItems.Floor1, DemoPublic.Music, 18, -21, 22, -16, 3.2f, U0,
                new Door('N', 20, "G5", flag: DemoPublic.Released), new Door('S', 20, "U1")),
            // North of the Dining Hall, east of the lodge door: the deliveries of the lodge restaurant. East of the kitchen it stood in the
            // garden of G18 (the dining-hall session: keep out of x 43..66, z 0..-20), so it moved here (Bruno: "move G21 out of the garden").
            Spec("G21", "THE LOADING DOCK", DemoItems.Floor1, DemoPublic.Music, 53, 13, 59, 19, 4f, G21, new Door('S', 56, "G18")),
        };

        public static List<RoomSpec> WardRooms() => new List<RoomSpec>
        {
            Spec("W18", "DRUG STORE", DemoItems.Floor2, DemoWard.Music, 23, -14, 28, -9, 3f, W18, new Door('W', -11f, "W13")),
        };

        private static RoomSpec Spec(string id, string title, string floor, string music, float x0, float z0, float x1, float z1, float height, System.Action<DemoRoom> dress, params Door[] doors)
        {
            var spec = new RoomSpec { Id = id, Title = title, Floor = floor, Music = music, X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Height = height, Dress = dress };
            spec.Doors.AddRange(doors);
            return spec;
        }

        /// <summary>
        /// Bench_B, in the middle of the gallery, facing Bench_A (PROPOSED). The art pass gives a bench the stock waiting seats, a row
        /// 2.45 m long, and keeps it off the walls: at the old place (6.2, 0.9) by the south wall the row ran to x 7.85, in front of
        /// the door to G13b (x 7.2 to 8.8), and the NavMesh had no way through it (the walk of 2026-11-29). Here the row covers
        /// x 6.8 to 9.2 and z 1.26 to 1.94: a 1.26 m way along the south wall, and 0.56 m below the line of the west and east doors.
        /// </summary>
        public static readonly Vector3 BenchB = new Vector3(8.0f, 0f, 1.6f);

        /// <summary>G20: two rows of waiting seats face each other across the gallery, a planter in the north-west corner.</summary>
        private static void G20(DemoRoom r)
        {
            r.Prop("Bench_A", new Vector3(8.4f, 0f, 4.9f), new Vector3(1.6f, 0.45f, 0.5f), 0.25f);
            r.Prop("Bench_B", BenchB, new Vector3(1.6f, 0.45f, 0.5f), 0.25f);
            r.Planter("Planter_Gallery", new Vector3(5.8f, 0f, 5.2f), new Vector3(0.9f, 0.9f, 0.9f));
            // The directory of the stair arrival (it hung on the old west wall of the concourse), on the north wall, facing the way in.
            r.Sign("Sign_Directory", "THE WARD  -  2ND FLOOR\nTHE CHAPEL\nRECEPTION\nSECURITY", new Vector3(7.6f, 1.6f, 5.83f), Vector3.back, new Vector2(1.2f, 1.2f), 36);
        }

        /// <summary>
        /// The saved Act1 scene: Bench_B and its model to BenchB, then the NavMesh again (Act1NavProps.Rebake). For the scene built before
        /// the move: tools/unity.sh exec GlorifiedBody.Editor.Demo.DemoPace.MoveBenchB.
        /// </summary>
        public static void MoveBenchB()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(GlorifiedBody.Editor.Act1.Act1World.ScenePath);
            Transform props = null;
            foreach (GameObject g in scene.GetRootGameObjects())
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name == "[Props]" && t.parent != null && t.parent.name == "[G20]" && t.Find("Bench_B") != null) props = t;
            if (props == null) { Debug.LogError("[DemoPace] no Bench_B under [G20]/[Props]"); return; }
            // The plan frame is the frame of [Props] (the [World] root carries the plan origin).
            Transform box = props.Find("Bench_B"), model = props.Find("Bench_B_Model");
            box.localPosition = new Vector3(BenchB.x, box.localPosition.y, BenchB.z);
            Vector3 centre = box.position;
            string seen = "none";
            if (model != null)
            {
                Bounds b = default;
                bool any = false;
                foreach (Renderer rr in model.GetComponentsInChildren<Renderer>(true)) { if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds); }
                Vector3 shift = any ? new Vector3(centre.x - b.center.x, 0f, centre.z - b.center.z) : Vector3.zero;
                model.position += shift;
                b.center += shift;
                Vector3 lo = props.InverseTransformPoint(b.min), hi = props.InverseTransformPoint(b.max);
                seen = $"plan x {lo.x:0.00} to {hi.x:0.00}, z {lo.z:0.00} to {hi.z:0.00}";
            }
            // The collider and the obstacle were fitted to the model off the walls (their centres 0.43 m east, 0.44 m north): on the box now.
            BoxCollider col = box.GetComponent<BoxCollider>();
            if (col != null) col.center = new Vector3(0f, col.center.y, 0f);
            UnityEngine.AI.NavMeshObstacle ob = box.GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (ob != null) ob.center = new Vector3(0f, ob.center.y, 0f);
            Debug.Log($"[DemoPace] Bench_B: the box at plan {box.localPosition}, the model {seen}");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            GlorifiedBody.Editor.Act1.Act1NavProps.Rebake();
        }

        /// <summary>U0: plastic on the west wall (Act1Finish makes it cloth), a dust heap, a growth in a crack of the east wall. The room look lights it.</summary>
        private static void U0(DemoRoom r)
        {
            // The plastic lines the west wall (across the way it cut the floor into cells: the first build gave the tunnel 7 cameras).
            for (int i = 0; i < 2; i++)
                r.Box(r.Props, $"Sheeting_{i}", new Vector3(18.3f, 1.6f, -17.3f - i * 2.3f), new Vector3(0.04f, 3.2f, 2.2f), DemoRoom.Colour("sheeting", new Color(0.7f, 0.72f, 0.7f)));
            // No work light here: the stock model of the art pass is 2.7 m wide, and in a 4 m tunnel it closed the way (PaceRoomsTests).
            r.Prop("Dust_Heap", new Vector3(21.3f, 0f, -18.2f), new Vector3(0.9f, 0.25f, 0.7f), 0.55f);
            // The growth (B1 is the brain): a dark, wet fold out of a crack in the east wall, at eye height. PROPOSED.
            r.Box(r.Props, "Crack", new Vector3(21.84f, 1.5f, -18.9f), new Vector3(0.02f, 1.3f, 0.12f), DemoRoom.Colour("crack", new Color(0.08f, 0.07f, 0.07f)));
            r.Box(r.Props, "Growth", new Vector3(21.8f, 1.45f, -18.9f), new Vector3(0.12f, 0.5f, 0.3f), DemoRoom.Colour("growth", new Color(0.32f, 0.12f, 0.14f)));
        }

        /// <summary>W18: shelves of boxes, a drug fridge, a counter with the stock book, two capsules. The security post key opens it.</summary>
        private static void W18(DemoRoom r)
        {
            Door d = r.DoorTo("W13");
            if (d != null) r.LockedLeaf(d, DemoItems.OfficeKey().itemId, "the security post key");
            for (int i = 0; i < 3; i++) r.Prop($"Shelves_{i}", new Vector3(24.2f + i * 1.3f, 0f, -13.6f), new Vector3(1.2f, 2f, 0.5f), 0.6f);
            r.Prop("Fridge_Drugs", new Vector3(27.55f, 0f, -11.2f), new Vector3(0.7f, 1.8f, 0.7f), 0.85f);
            r.Prop("Counter", new Vector3(25.8f, 0f, -9.45f), new Vector3(2.4f, 0.9f, 0.6f), 0.3f);
            r.Capsule("Capsule_W18_A", DrugType.Nalcon, new Vector3(25.3f, 0.92f, -9.45f));
            r.Capsule("Capsule_W18_B", DrugType.NalconLift, new Vector3(26.3f, 0.92f, -9.45f));
        }

        /// <summary>G21: the roller door shut in the north wall, pallets, laundry carts, a cage trolley, a porter who hides, two capsules.</summary>
        private static void G21(DemoRoom r)
        {
            r.Box(r.Props, "Roller_Door", new Vector3(56f, 1.6f, 18.83f), new Vector3(3f, 3.2f, 0.06f), DemoRoom.Grey(0.45f));
            r.Prop("Dock_Bumper_A", new Vector3(54.3f, 0f, 18.7f), new Vector3(0.3f, 0.4f, 0.25f), 0.15f);
            r.Prop("Dock_Bumper_B", new Vector3(57.7f, 0f, 18.7f), new Vector3(0.3f, 0.4f, 0.25f), 0.15f);
            r.Prop("Pallet_A", new Vector3(53.75f, 0f, 15.2f), new Vector3(1f, 0.9f, 1.2f), 0.5f);
            r.Prop("Pallet_B", new Vector3(53.75f, 0f, 16.6f), new Vector3(1f, 1.3f, 1.2f), 0.5f);
            r.Prop("Laundry_Cart_A", new Vector3(58.25f, 0f, 14.4f), new Vector3(0.7f, 1f, 1f), 0.75f);
            r.Prop("Laundry_Cart_B", new Vector3(58.25f, 0f, 15.6f), new Vector3(0.7f, 1f, 1f), 0.75f);
            r.Prop("Cage_Trolley", new Vector3(57.4f, 0f, 17.3f), new Vector3(1.2f, 1.7f, 0.8f), 0.4f);
            r.Figure("Hider_Porter", DemoDining.NightManagerKind, new Vector3(57.4f, 0f, 18.2f), 180f, variant: 2); // behind the cage trolley
            r.Capsule("Capsule_G21_A", DrugType.Nalcon, new Vector3(53.75f, 0.92f, 15.2f));
            r.Capsule("Capsule_G21_B", DrugType.NalconFire, new Vector3(53.75f, 1.32f, 16.6f));
        }
    }
}
#endif
