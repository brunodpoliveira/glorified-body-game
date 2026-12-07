#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The picked stock models in place of the last boxes of act 1 (2026-12-06, the level manifest: "model ready, not placed").
    /// Each model is at its true size (round 286). The old boxes keep their colliders, their parts in the game (Examinable, Rideable,
    /// FlagGate, the halon fire) and their names: only their renderers go off. A new model takes the camera sight lists of the box it
    /// replaces. The new things of R1 and R2 are set dressing: a box collider and a NavMesh carve each, out of the bake.
    ///   H4  the steel gurney: the gurney P19a on the Steel_Gurney (it moves with it).
    ///   G4  the seven pews: the chapel pew in place of the built walnut pews of round 399.
    ///   G9  the cold coffee (C7): a mug on the desk. G12: the full cup is a mug, the speakerphone at Colton's place with his card.
    ///   G13 the queue barrier P97a on its two posts. G17: the four halon cylinders P65c.
    ///   R1  the drinks fridge with the TV P14a on it, the chips and snacks, a can. R2: the tool chest, the tyres, an oil drum.
    ///       R3: the barrier P83a on the gate (it goes up with the gate).
    /// Bruno's notes on the frames (2026-12-06): the till P36c is a whole checkout counter, so it stands on the floor at the end of the
    /// counter, its keypad to the attendant; a second fridge, more chips and snacks fill the shop. In the saved scenes only (the builders
    /// make them right since): the R1 arcade turns its screen to the shop, the G9 monitors turn to the room, the G9 COMMS plaque moves
    /// clear of the door casing. Act1TollYard opens the R3 yard to the sky.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlacedArt.Patch (the saved scenes Act1 and Act1_Ward).
    /// </summary>
    public static class Act1PlacedArt
    {
        private static readonly List<string> done = new List<string>();

        /// <summary>The pass on the rooms of one scene. It can run again: each model is made again in its place.</summary>
        public static string Apply(IEnumerable<Room> rooms)
        {
            done.Clear();
            var byId = new Dictionary<string, Room>();
            foreach (Room r in rooms) if (r != null && !byId.ContainsKey(r.id)) byId[r.id] = r;
            void Run(string id, System.Action<Room> pass)
            {
                if (byId.TryGetValue(id, out Room r)) pass(r);
            }
            Run("H4", H4);
            Run("W7", W7);
            Run("G4", G4);
            Run("G9", G9);
            Run("G12", G12);
            Run("G13", G13);
            Run("G16", G16);
            Run("G17", G17);
            Run("R1", R1);
            Run("R2", R2);
            Run("R3", R3);
            return string.Join("; ", done);
        }

        /// <summary>The build (Act1World.Build, after Act1GalleryFlight.World). Resight bakes the sight lists after it.</summary>
        public static void World(GameObject world) => Debug.Log("[Act1PlacedArt] " + Apply(world.GetComponentsInChildren<Room>(true)));

        /// <summary>The saved scenes (Act1, then the ward slice), no rebuild. The new colliders are out of the bake (a carve each).</summary>
        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Debug.Log($"[Act1PlacedArt] {scene.name}: {Apply(rooms)}");
                Debug.Log($"[Act1PlacedArt] {scene.name}, the saved-scene fixes: {SavedFixes(rooms)}");
                Room r3 = rooms.FirstOrDefault(x => x.id == "R3");
                if (r3 != null) Debug.Log($"[Act1TollYard] {scene.name}: {Act1TollYard.Apply(r3)}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The frames of the fixed cameras of -gbCams (as Act1Stills.Cameras) to runs/stills/cameras_before, then Patch and the round 589
        /// patch (Act1Round589), then the frames again into runs/stills/cameras.
        /// </summary>
        public static void PatchAndFrames()
        {
            Act1Stills.Cameras();
            const string dir = "runs/stills/cameras", before = "runs/stills/cameras_before";
            if (System.IO.Directory.Exists(before)) System.IO.Directory.Delete(before, true);
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Move(dir, before);
            Patch();
            Act1Round589.Patch();
            Act1Stills.Cameras();
        }

        // ── The saved scenes only (the builders make these right since 2026-12-06) ──

        /// <summary>The fixes of Bruno's notes that the builders now make: each looks first and changes only what is wrong.</summary>
        private static string SavedFixes(IEnumerable<Room> rooms)
        {
            var notes = new List<string>();
            foreach (Room r in rooms)
            {
                if (r.id == "R1") notes.Add("R1 arcade: " + Arcade(r));
                if (r.id == "G9") notes.Add("G9 monitors: " + Monitors(r) + "; G9 COMMS plaque: " + ClearOfCasing(r, "Sign_Comms"));
            }
            return string.Join("; ", notes);
        }

        /// <summary>R1: the Machina cabinet turns its screen (the ScreenFace quad shows to its -z) to the shop, its back on the south wall.</summary>
        private static string Arcade(Room r)
        {
            Transform cab = Find(r, "Machina_Cabinet");
            Transform face = cab != null ? cab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ArcadeCabinetSetup.FaceName) : null;
            if (face == null) return "no cabinet";
            Vector3 screen = -face.forward;
            screen.y = 0f;
            float turn = Vector3.SignedAngle(screen, Vector3.forward, Vector3.up);
            if (Mathf.Abs(turn) < 1f) return "faces the shop";
            Bounds before = Act1Audit.Bounds(cab.gameObject);
            cab.RotateAround(before.center, Vector3.up, turn);
            Bounds after = Act1Audit.Bounds(cab.gameObject);
            float wall = r.transform.position.z + r.rect.y + Half + 0.02f;
            cab.position += new Vector3(before.center.x - after.center.x, 0f, wall - after.min.z);
            return $"turned {turn:0} degrees, z {after.min.z + wall - after.min.z:0.00}..{after.max.z + wall - after.min.z:0.00}";
        }

        /// <summary>G9: the wall of monitors turns about its foot to the room, and the ALL NOMINAL plate goes back on its monitor.</summary>
        private static string Monitors(Room r)
        {
            Transform wall = Find(r, "Screen_Monitors");
            Renderer[] faces = wall != null ? wall.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("CrtFace_")).OrderBy(x => x.name).ToArray() : new Renderer[0];
            if (faces.Length == 0) return "no monitors";
            Transform f0 = faces[0].transform;
            if (Vector3.Dot(-f0.forward, r.Centre - f0.position) > 0f) return "face the room";
            wall.RotateAround(wall.position, Vector3.up, 180f);
            Transform plate = Find(r, "Sign_Azoth_Nominal");
            if (plate != null)
            {
                Transform face = faces[faces.Length / 2].transform;
                plate.position = face.GetComponent<Renderer>().bounds.center + (-face.forward) * 0.012f;
            }
            return "turned 180 degrees" + (plate != null ? ", the plate moved with its monitor" : "");
        }

        /// <summary>A sign on a wall moves along the wall until it is 0.05 m clear of each door casing beside it.</summary>
        private static string ClearOfCasing(Room r, string name)
        {
            Transform sign = Find(r, name);
            if (sign == null) return "no " + name;
            Vector3 along = Vector3.ProjectOnPlane(sign.right, Vector3.up).normalized;
            float moved = 0f;
            foreach (Renderer casing in r.GetComponentsInChildren<Renderer>(true).Where(x => x.name.StartsWith("Casing_")))
            {
                Bounds s = Act1Audit.Bounds(sign.gameObject), c = casing.bounds;
                if (c.max.y <= s.min.y || c.min.y >= s.max.y) continue;
                Vector3 wallNormal = Vector3.Cross(along, Vector3.up);
                if (Mathf.Abs(Vector3.Dot(c.center - s.center, wallNormal)) > 0.4f) continue;
                float s0 = Vector3.Dot(s.center, along) - Mathf.Abs(Vector3.Dot(s.extents, Abs(along))), s1 = s0 + 2f * Mathf.Abs(Vector3.Dot(s.extents, Abs(along)));
                float c0 = Vector3.Dot(c.center, along) - Mathf.Abs(Vector3.Dot(c.extents, Abs(along))), c1 = c0 + 2f * Mathf.Abs(Vector3.Dot(c.extents, Abs(along)));
                if (c1 + 0.05f <= s0 || c0 - 0.05f >= s1) continue;
                float shift = (c0 + c1) < (s0 + s1) ? c1 + 0.05f - s0 : c0 - 0.05f - s1;
                sign.position += along * shift;
                moved += shift;
            }
            return Mathf.Abs(moved) < 0.001f ? "clear" : $"moved {Mathf.Abs(moved):0.00} m along the wall";
        }

        /// <summary>The bounds of a box by its collider (a renderer that is off may give no bounds), else by its renderer.</summary>
        private static Bounds Shape(Transform t)
        {
            Collider c = t.GetComponent<Collider>();
            return c != null && c.enabled ? c.bounds : t.GetComponent<Renderer>().bounds;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ── Each room ────────────────────────────────────────────────

        /// <summary>H4: the gurney P19a under the Steel_Gurney (long on its x, the steel gurney long on its z). The cube parts go off.</summary>
        private static void H4(Room r)
        {
            Transform g = Find(r, "Steel_Gurney");
            Transform deck = g != null ? g.Find("Deck") : null;
            if (deck == null) { done.Add("H4: no Steel_Gurney"); return; }
            float floor = Act1Audit.Bounds(g.gameObject).min.y;
            Renderer[] parts = g.Cast<Transform>().Where(t => !t.name.EndsWith("_Model")).Select(t => t.GetComponent<Renderer>()).Where(x => x != null).ToArray();
            GameObject m = Put(g, "gurney", "Gurney_Model", new Vector3(deck.position.x, floor, deck.position.z), g.rotation * Quaternion.Euler(0f, 90f, 0f));
            Swap(parts, m);
            done.Add("H4: gurney " + Size(m));
        }

        /// <summary>
        /// W7: the bars (two rails at 0.9 m, DemoWard) stood on nothing (Bruno, 2026-12-06: "the bars don't have supports"). A steel
        /// post with a foot plate under each end of each rail, in the rail's material. No colliders: the rails keep theirs, so the
        /// frame rule and the NavMesh do not change.
        /// </summary>
        private static void W7(Room r)
        {
            Transform props = Props(r);
            Transform old = props.Find("Bars_Posts");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var rails = props.Cast<Transform>().Where(t => t.name.StartsWith("Bars_Rail")).Select(t => t.GetComponent<Renderer>()).Where(x => x != null).ToList();
            if (rails.Count == 0) { done.Add("W7: no Bars_Rail"); return; }
            var posts = new GameObject("Bars_Posts");
            posts.transform.SetParent(props, false);
            float floor = r.BaseY;
            int n = 0;
            foreach (Renderer rail in rails)
            {
                Bounds b = rail.bounds;
                bool alongX = b.size.x >= b.size.z;
                float half = (alongX ? b.size.x : b.size.z) * 0.5f - 0.12f;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 at = b.center + (alongX ? Vector3.right : Vector3.forward) * side * half;
                    float top = b.center.y;
                    GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    post.name = $"Post_{rail.name}_{(side < 0f ? "A" : "B")}";
                    Object.DestroyImmediate(post.GetComponent<Collider>());
                    post.transform.SetParent(posts.transform, true);
                    post.transform.position = new Vector3(at.x, floor + (top - floor) * 0.5f, at.z);
                    post.transform.localScale = Div(new Vector3(0.045f, (top - floor) * 0.5f, 0.045f), posts.transform.lossyScale);
                    post.GetComponent<Renderer>().sharedMaterial = rail.sharedMaterial;
                    GameObject foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    foot.name = post.name + "_Foot";
                    Object.DestroyImmediate(foot.GetComponent<Collider>());
                    foot.transform.SetParent(posts.transform, true);
                    foot.transform.position = new Vector3(at.x, floor + 0.006f, at.z);
                    foot.transform.localScale = Div(new Vector3(0.16f, 0.012f, 0.16f), posts.transform.lossyScale);
                    foot.GetComponent<Renderer>().sharedMaterial = rail.sharedMaterial;
                    n++;
                }
            }
            foreach (Transform t in posts.transform) t.gameObject.isStatic = true;
            Swap(new Renderer[0], posts);
            done.Add($"W7: {n} posts under {rails.Count} rails, the floor at {floor:0.00}");
        }

        /// <summary>G4: the chapel pew at each Pew_i (the boxes keep their colliders), in place of the built pews of round 399.</summary>
        private static void G4(Room r)
        {
            Transform props = Props(r);
            Renderer[] built = props.Cast<Transform>().Where(t => t.name.EndsWith("G4_pews_Model")).Select(t => t.GetComponent<Renderer>()).Where(x => x != null).ToArray();
            var pews = props.Cast<Transform>().Where(t => t.name.StartsWith("Pew_") && !t.name.EndsWith("_Model")).ToList();
            var models = new List<GameObject>();
            foreach (Transform pew in pews)
            {
                Hide(pew);
                float floor = pew.position.y - pew.lossyScale.y * 0.5f;
                models.Add(Put(props, "chapel_pew", pew.name + "_Model", new Vector3(pew.position.x, floor, pew.position.z), Quaternion.Euler(0f, pew.eulerAngles.y + PewTurn, 0f)));
            }
            foreach (GameObject m in models) Swap(built, m);
            foreach (Renderer b in built) Object.DestroyImmediate(b.gameObject);
            done.Add($"G4: {models.Count(m => m != null)} pews {(models.Count > 0 ? Size(models[0]) : "")}, {built.Length} built pews removed");
        }

        /// <summary>The turn of the stock pew to the pews of round 399 (their back at -z, the seat to +z).</summary>
        private const float PewTurn = 0f;

        /// <summary>G9: the cold coffee of C7, a mug on the right of the desk. It is part of the intact desk, so it goes when the desk breaks.</summary>
        private static void G9(Room r)
        {
            Transform intact = Find(r, "Desk")?.Find("Intact");
            Transform desk = intact != null ? intact.Find("Desk_Model") : null;
            if (desk == null) { done.Add("G9: no desk"); return; }
            Bounds b = Act1Audit.Bounds(desk.gameObject);
            GameObject m = Put(intact, "coffee_mug", "Cold_Coffee_Model", new Vector3(b.max.x - 0.35f, b.max.y, b.center.z - 0.1f), Quaternion.Euler(0f, 150f, 0f));
            done.Add("G9: the cold coffee " + Size(m));
        }

        /// <summary>G12: the full cup (Cup_Full keeps its collider and its text) is a mug. The speakerphone at Colton's card.</summary>
        private static void G12(Room r)
        {
            Transform props = Props(r);
            Transform cup = Find(r, "Cup_Full"), coffee = Find(r, "Cup_Coffee"), card = Find(r, "Card_Colton");
            if (cup != null)
            {
                Bounds b = cup.GetComponent<Renderer>().bounds;
                GameObject m = Put(props, "coffee_mug", "Cup_Full_Model", new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.Euler(0f, 210f, 0f));
                Swap(new[] { cup.GetComponent<Renderer>(), coffee != null ? coffee.GetComponent<Renderer>() : null }, m);
                done.Add("G12: the full cup " + Size(m));
            }
            if (card != null)
            {
                // The card stands against the north edge of the speakerphone (DEMO_PLAN §5.2 G12, r61). The projector is west of it.
                Bounds c = Act1Audit.Bounds(card.gameObject);
                GameObject m = Put(props, "speakerphone", "Speakerphone_Model", new Vector3(c.center.x + 0.05f, c.min.y, c.min.z - 0.135f), Quaternion.identity);
                Swap(new Renderer[0], m);
                done.Add("G12: the speakerphone " + Size(m));
            }
            // The projector screen P15a at its true size in the corner beside the wall slide (round 596, Bruno picked option B).
            Transform slide = Find(r, "Screen_Slide");
            if (slide != null)
            {
                Bounds s = Act1Audit.Bounds(slide.gameObject);
                GameObject m = Block(PutAt(props, "projector_screen", "Projector_Screen_Model", new Vector3(s.max.x + 0.55f, r.BaseY, s.min.z - 0.95f), 90f, Vector3.one));
                if (m != null) Swap(new Renderer[0], m);
                done.Add("G12: the projector screen " + Size(m));
            }
        }

        /// <summary>G13: the queue barrier P97a (two posts and a belt, 1.76 m) on the line of Post_A and Post_B. The posts keep their colliders.</summary>
        private static void G13(Room r)
        {
            Transform a = Find(r, "Post_A"), b = Find(r, "Post_B"), tape = Find(r, "Tape_A");
            if (a == null || b == null) { done.Add("G13: no posts"); return; }
            Vector3 mid = (a.position + b.position) * 0.5f;
            Vector3 line = b.position - a.position;
            float floor = a.position.y - a.lossyScale.y * 0.5f;
            GameObject m = Put(Props(r), "queue_barrier", "Queue_Barrier_Model", new Vector3(mid.x, floor, mid.z), Quaternion.Euler(0f, Mathf.Atan2(line.x, line.z) * Mathf.Rad2Deg - 90f, 0f));
            Swap(new[] { a, b, tape }.Where(t => t != null).Select(t => t.GetComponent<Renderer>()).ToArray(), m);
            done.Add("G13: the queue barrier " + Size(m));
        }

        /// <summary>
        /// G17: a gas cylinder P65c at each Halon_Cylinder_i (the cylinders keep their colliders). The wall of archive boxes stays the
        /// built box (3.6 x 2.2 m): the P66a model is a loose pile of boxes on a black pallet with a pole, not a unit of a wall. Stacked
        /// two by two it showed the pallets in the air and the cage behind it (2026-12-06), so Bruno decides.
        /// </summary>
        private static void G17(Room r)
        {
            Transform props = Props(r);
            int cylinders = 0;
            foreach (Transform c in props.Cast<Transform>().Where(t => t.name.StartsWith("Halon_Cylinder_") && !t.name.EndsWith("_Model")).ToList())
            {
                float floor = c.position.y - c.lossyScale.y;
                GameObject m = Put(props, "gas_cylinder", c.name + "_Model", new Vector3(c.position.x, floor, c.position.z), Quaternion.Euler(0f, 30f * cylinders, 0f));
                Swap(new[] { c.GetComponent<Renderer>() }, m);
                cylinders++;
            }
            // Two piles of archive boxes P66a on their pallets in front of the ends of the built wall (round 596, Bruno picked option B).
            // They stand 1 m in from the ends: 0.75 m put the west pile over the frame rule in Cam_G17_add2 (17 %).
            // They are children of Archive_Boxes, so they burn away with the wall, and their carve goes with them: the way to the cage opens.
            Transform boxes = props.Find("Archive_Boxes"), wall = boxes != null ? boxes.Find("Box_Wall") : null;
            int piles = 0;
            if (wall != null)
            {
                Bounds w = wall.GetComponent<Collider>().bounds;
                foreach ((string name, float x, float yaw) in new[] { ("Archive_Pile_W", w.min.x + 1f, 0f), ("Archive_Pile_E", w.max.x - 1f, 180f) })
                {
                    GameObject m = Block(PutAt(boxes, "archive_boxes", name, new Vector3(x, w.min.y, w.max.z + 0.55f), yaw, Vector3.one));
                    if (m == null) continue;
                    m.isStatic = false;
                    Swap(new Renderer[0], m);
                    piles++;
                }
            }
            done.Add($"G17: {cylinders} cylinders, the box wall as built, {piles} piles of boxes in front of it");
        }

        /// <summary>
        /// R1: the drinks fridge on the east wall, clear of the R2 doorway. The TV P14a stands on the fridge, its screen to the shop (the
        /// TV_Till box with the news and the Interact text goes with it). The chips on the north wall behind the till, the snacks on the
        /// front of the counter, a can by the till. Each place keeps the four cameras under the frame rule (Act1PlacedArtDump.Fills,
        /// 2026-12-06: the counter and the west wall put the TV box and the chips in the near zone of Cam_R1_add0). No ice freezer: no
        /// place in the room was clear of the cameras and of the doorway, and it stands on the forecourt, which is not built.
        /// </summary>
        private static void R1(Room r)
        {
            Transform props = Props(r);
            Vector3 o = r.transform.position;
            float x1 = o.x + r.rect.z - Half, z1 = o.z + r.rect.w - Half, floor = o.y;
            Transform counter = Find(r, "Counter"), tv = Find(r, "TV_Till"), face = Find(r, "TV_Till_Face");
            if (counter == null) { done.Add("R1: no counter"); return; }
            Bounds top = Shape(counter);
            var things = new List<string> { Checkout(r, props, counter, floor, out float deck) };
            top.max = new Vector3(top.max.x, deck, top.max.z); // the board is as high as the deck of the till (Bruno, 2026-12-06)
            // Two fridges side by side on the east wall (Bruno, 2026-12-06: "drink machines to fill in the frame"), clear of the casing of the R2 door.
            GameObject fridge = Block(Against(props, "drinks_fridge", "Drinks_Fridge_Model", new Vector3(x1, floor, o.z + r.rect.y + 3.15f), Vector3.left));
            things.Add("fridge " + Size(fridge));
            things.Add("fridge 2 " + Size(Block(Against(props, "drinks_fridge", "Drinks_Fridge_Model_2", new Vector3(x1, floor, o.z + r.rect.y + 2.33f), Vector3.left))));
            if (tv != null && fridge != null)
            {
                Bounds f = Act1Audit.Bounds(fridge);
                GameObject m = Put(props, "flat_tv", "TV_Till_Model", new Vector3(f.center.x, f.max.y, f.center.z), Quaternion.Euler(0f, 270f, 0f));
                Bounds b = Act1Audit.Bounds(m);
                tv.position = b.center; // the news, the Interact range and its collider stay on the TV_Till box
                tv.localScale = Div(b.size, tv.parent.lossyScale);
                Swap(new[] { tv.GetComponent<Renderer>(), face != null ? face.GetComponent<Renderer>() : null }, m);
                things.Add("TV " + Size(m));
            }
            things.Add("chips " + Size(Against(props, "chips_bags", "Chips_Bags_Model", new Vector3(o.x + r.rect.x + 5.4f, floor + 1.0f, z1), Vector3.back)));
            things.Add("chips 2 " + Size(Against(props, "chips_bags", "Chips_Bags_Model_2", new Vector3(o.x + r.rect.x + 3.5f, floor + 1.0f, z1), Vector3.back)));
            things.Add("snacks " + Size(Against(props, "snack_bags", "Snack_Bags_Model", new Vector3(top.min.x + 1.6f, top.max.y - 0.4f, top.min.z), Vector3.back)));
            things.Add("snacks 2 " + Size(Against(props, "snack_bags", "Snack_Bags_Model_2", new Vector3(top.min.x + 0.8f, top.max.y - 0.4f, top.min.z), Vector3.back)));
            things.Add("snacks 3 " + Size(Against(props, "snack_bags", "Snack_Bags_Model_3", new Vector3(top.min.x + 2.4f, top.max.y - 0.4f, top.min.z), Vector3.back)));
            things.Add("can " + Size(Put(props, "soda_can", "Soda_Can_Model", new Vector3(top.min.x + 2.45f, top.max.y, top.center.z + 0.12f), Quaternion.Euler(0f, 40f, 0f))));
            things.Add(ShopShelves(r, props));
            done.Add("R1: " + string.Join(", ", things));
        }

        /// <summary>
        /// R1: the till P36c is a whole checkout counter (0.9 m, a drawer and a keypad), so it stands at the east end of the counter, long
        /// along it, its keypad to the attendant behind the counter (Bruno, 2026-12-06: it stood on the counter, turned to the customers).
        /// A plinth of the counter's look lifts its deck to mid-chest, 1.2 m (Bruno, 2026-12-06). The counter box keeps its collider and
        /// its Interact at its built height (its renderer is off); a board of its look, as high as the deck, covers the rest of its length.
        /// The counter collider stays low, because a taller box near the four cameras of the room broke the frame rule. The sheet L12 lies on that board
        /// beside the till.
        /// </summary>
        private static string Checkout(Room r, Transform props, Transform counter, float floor, out float deck)
        {
            Transform till = Find(r, "Till_Model");
            Renderer box = counter.GetComponent<Renderer>();
            Bounds c = Shape(counter);
            deck = c.max.y;
            if (till == null || box == null) return "no till model";
            // Long along the counter. Of the two ways round, the keypad (the sloped faces of its top) looks to the attendant.
            till.rotation = Quaternion.identity;
            Bounds b0 = Act1Audit.Bounds(till.gameObject);
            float along = b0.size.x >= b0.size.z ? 0f : 90f;
            Vector3 keys = Sloped(till.gameObject);
            Transform clerk = Find(r, "Attendant");
            Vector3 toClerk = clerk != null ? clerk.position - c.center : Vector3.forward;
            toClerk.y = 0f;
            float yaw = Vector3.Dot(Quaternion.Euler(0f, along, 0f) * keys, toClerk) >= 0f ? along : along + 180f;
            till.rotation = Quaternion.Euler(0f, yaw, 0f);
            Bounds b = Act1Audit.Bounds(till.gameObject);
            till.position += new Vector3(c.max.x - b.max.x, floor - b.min.y, c.center.z - b.center.z);
            b = Act1Audit.Bounds(till.gameObject);
            // The board: the counter's look from its west end to the till, as high as the deck of the till.
            // Mid-chest (Bruno, 2026-12-06: "so the client can easily put in their groceries"): the deck of the till at 1.2 m (Lucy is
            // 1.70 m). The till keeps its true size on a plinth of the counter's look; the board takes the same height.
            float lift = Mathf.Max(0f, floor + CounterHeight - Deck(till.gameObject));
            till.position += Vector3.up * lift;
            b = Act1Audit.Bounds(till.gameObject);
            Transform oldPlinth = props.Find("Till_Plinth");
            if (oldPlinth != null) Object.DestroyImmediate(oldPlinth.gameObject);
            if (lift > 0.01f)
            {
                GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plinth.name = "Till_Plinth";
                Object.DestroyImmediate(plinth.GetComponent<Collider>());
                plinth.transform.SetParent(props, true);
                plinth.transform.position = new Vector3(b.center.x, floor + lift * 0.5f, b.center.z);
                plinth.transform.localScale = Div(new Vector3(b.size.x - 0.04f, lift, b.size.z - 0.04f), props.lossyScale);
                plinth.GetComponent<Renderer>().sharedMaterial = box.sharedMaterial;
                plinth.isStatic = false;
                Swap(new[] { box }, plinth);
            }
            deck = Deck(till.gameObject);
            float h = deck - floor;
            // The counter box (its collider and its Interact) at its built height (DemoCoda), also on a scene that an earlier patch raised.
            counter.position = new Vector3(counter.position.x, floor + BuiltCounterHeight * 0.5f, counter.position.z);
            counter.localScale = new Vector3(counter.localScale.x, BuiltCounterHeight / Mathf.Max(0.01f, counter.parent.lossyScale.y), counter.localScale.z);
            // The Till box (its Examinable, its obstacle, its collider) covers the till model from the floor to the deck. It stood with its
            // bottom on the deck: its collider floated 1.2 to 2.1 m over the till. The whole outline of the model (up to the top of its
            // screen) was no better: both put R1 cameras over the frame rule. Over the deck the model's own mesh is what the eye meets.
            Transform tillBox = Find(r, "Till");
            if (tillBox != null && tillBox.TryGetComponent(out BoxCollider tillCollider))
            {
                var body = new Bounds();
                body.SetMinMax(new Vector3(b.min.x, floor, b.min.z), new Vector3(b.max.x, deck, b.max.z));
                tillBox.position += body.center - Shape(tillBox).center;
                tillCollider.size = Div(Abs(Quaternion.Inverse(tillBox.rotation) * body.size), Abs(tillBox.lossyScale));
                tillCollider.center = tillBox.InverseTransformPoint(body.center);
            }
            Transform old = props.Find("Counter_Board");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Counter_Board";
            Object.DestroyImmediate(board.GetComponent<Collider>());
            board.transform.SetParent(props, true);
            board.transform.position = new Vector3((c.min.x + b.min.x - 0.01f) * 0.5f, floor + h * 0.5f, c.center.z);
            board.transform.localScale = Div(new Vector3(b.min.x - 0.01f - c.min.x, h, c.size.z), props.lossyScale);
            board.GetComponent<Renderer>().sharedMaterial = box.sharedMaterial;
            board.isStatic = false;
            Swap(new[] { box }, board);
            Swap(new[] { box }, till.gameObject);
            box.enabled = false;
            Transform sheet = Find(r, "L12_Till_Sheet");
            if (sheet != null)
            {
                Bounds s = Act1Audit.Bounds(sheet.gameObject);
                sheet.position += new Vector3(b.min.x - 0.25f - s.center.x, deck + 0.001f - s.min.y, 0f);
            }
            return $"the till on the floor, yaw {yaw:0}, x {b.min.x:0.00}..{b.max.x:0.00}, the board to x {b.min.x - 0.01f:0.00}, {h:0.00} m high (the deck of the till)";
        }

        /// <summary>The deck of the shop counter and the till: mid-chest for Lucy (1.70 m), Bruno 2026-12-06.</summary>
        private const float CounterHeight = 1.2f;

        /// <summary>The height of the R1 counter box as DemoCoda builds it: the collider of the counter.</summary>
        private const float BuiltCounterHeight = 0.95f;

        /// <summary>The height of the largest flat face of a model that looks up (the deck of a counter, not its register).</summary>
        private static float Deck(GameObject model)
        {
            Bounds all = Act1Audit.Bounds(model);
            var area = new Dictionary<int, float>();
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    float s = n.magnitude * 0.5f;
                    if (s < 1e-6f || n.y / (2f * s) < 0.95f) continue;
                    float y = (a.y + b.y + c.y) / 3f;
                    if (y < all.min.y + all.size.y * 0.5f) continue;
                    int key = Mathf.RoundToInt(y * 50f);
                    area[key] = (area.TryGetValue(key, out float x) ? x : 0f) + s;
                }
            }
            return area.Count > 0 ? area.OrderByDescending(p => p.Value).First().Key / 50f : all.max.y;
        }

        /// <summary>
        /// R1: the snacks in the shop itself (Bruno, 2026-12-06: "the snacks are behind the counter; add more racks and more snacks to
        /// them"). Two more shop shelves P75a beside Shelf_A on the west wall make a row of three, and each level of each shelf carries
        /// a strip of snack bags, its front to the shop. The middle of the shop stays free: the way to the till and the poster beat.
        /// </summary>
        private static string ShopShelves(Room r, Transform props)
        {
            Transform first = Find(r, "Shelf_A_Model");
            if (first == null) return "no Shelf_A_Model";
            Bounds a = Act1Audit.Bounds(first.gameObject);
            var shelves = new List<GameObject> { first.gameObject };
            float step = a.size.z + 0.01f;
            for (int i = 0; i < 2; i++)
            {
                float dz = i == 0 ? -step : step;
                GameObject s = Block(Put(props, "shop_shelf", i == 0 ? "Shelf_B_Model" : "Shelf_C_Model", new Vector3(a.center.x, a.min.y, a.center.z + dz), first.rotation));
                if (s != null) { Swap(new Renderer[0], s); shelves.Add(s); }
            }
            Vector3 front = Mathf.Abs(a.center.x - r.Centre.x) > Mathf.Abs(a.center.z - r.Centre.z) ? new Vector3(Mathf.Sign(r.Centre.x - a.center.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(r.Centre.z - a.center.z));
            float yaw = Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg;
            Vector3 strip = PrefabSize("snack_bags");
            int bags = 0;
            for (int k = 0; k < shelves.Count; k++)
            {
                GameObject s = shelves[k];
                Bounds b = Act1Audit.Bounds(s);
                List<float> levels = Levels(s);
                for (int j = 0; j < levels.Count; j++)
                {
                    float room = j + 1 < levels.Count ? levels[j + 1] - levels[j] : b.max.y + 0.5f - levels[j];
                    if (room < strip.y + 0.03f) continue;
                    Vector3 edge = new Vector3(front.x > 0f ? b.max.x : front.x < 0f ? b.min.x : b.center.x, levels[j], front.z > 0f ? b.max.z : front.z < 0f ? b.min.z : b.center.z);
                    Vector3 foot = edge - front * (strip.z * 0.5f + 0.06f);
                    GameObject m = Put(props, "snack_bags", $"Shelf_Snacks_{k}_{j}", foot, Quaternion.Euler(0f, yaw, 0f));
                    if (m != null) { Swap(new Renderer[0], m); bags++; }
                }
            }
            return $"{shelves.Count} shelves on the wall, {bags} strips of snacks on their levels";
        }

        /// <summary>The heights of the shelves of a shelf unit: its large flat faces that look up, inside its footprint, low to high.</summary>
        private static List<float> Levels(GameObject model)
        {
            Bounds all = Act1Audit.Bounds(model);
            var area = new Dictionary<int, float>();
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    float s = n.magnitude * 0.5f;
                    if (s < 1e-6f || n.y / (2f * s) < 0.95f) continue;
                    float y = (a.y + b.y + c.y) / 3f;
                    if (y < all.min.y + 0.05f) continue;
                    int key = Mathf.RoundToInt(y * 50f); // 2 cm bins
                    area[key] = (area.TryGetValue(key, out float x) ? x : 0f) + s;
                }
            }
            float footprint = all.size.x * all.size.z;
            var levels = new List<float>();
            foreach (int key in area.Where(p => p.Value > footprint * 0.25f).Select(p => p.Key).OrderBy(k => k))
                if (levels.Count == 0 || key / 50f - levels.Last() > 0.12f) levels.Add(key / 50f);
            return levels;
        }

        /// <summary>The way the sloped faces of a model's top look (flat on the floor plane, in the model's frame as it stands).</summary>
        private static Vector3 Sloped(GameObject model)
        {
            Bounds all = Act1Audit.Bounds(model);
            Vector3 sum = Vector3.zero;
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue; // the editor reads a mesh that is not Read/Write
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    if ((a.y + b.y + c.y) / 3f < all.min.y + all.size.y * 0.7f) continue;
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    float area = n.magnitude;
                    if (area < 1e-8f) continue;
                    n /= area;
                    if (n.y < 0.2f || n.y > 0.97f) continue;
                    sum += new Vector3(n.x, 0f, n.z) * area;
                }
            }
            return sum.sqrMagnitude > 1e-10f ? sum.normalized : Vector3.forward;
        }

        /// <summary>
        /// R2: behind the rail (the workshop, where the mechanics stand), the tyres against the rail at the west end, clear of the way of the
        /// spare mechanic to the switch, the tool chest against the rail at the east end, clear of the way of the mechanic to the switch, and
        /// an oil drum in the north-east corner, clear of the switch post. On the south wall the chest put Cam_R2_02 over the frame rule.
        /// </summary>
        private static void R2(Room r)
        {
            Transform props = Props(r);
            Vector3 o = r.transform.position;
            float x0 = o.x + r.rect.x + Half, x1 = o.x + r.rect.z - Half, z0 = o.z + r.rect.y + Half, z1 = o.z + r.rect.w - Half, floor = o.y;
            Transform rail = Find(r, "Rail");
            float railN = rail != null ? rail.GetComponent<Renderer>().bounds.max.z : z0 + 4.65f;
            Vector3 tyres = PrefabSize("tyres");
            var things = new List<string>
            {
                "tyres " + Size(Block(Against(props, "tyres", "Tyres_Model", new Vector3(x0 + 0.02f + tyres.x * 0.5f, floor, railN), Vector3.forward))),
                "drum " + Size(Block(Put(props, "oil_drum", "Oil_Drum_Model", new Vector3(x1 - 0.35f, floor, z1 - 0.45f), Quaternion.Euler(0f, 25f, 0f)))),
                "chest " + Size(Block(Against(props, "tool_chest", "Tool_Chest_Model", new Vector3(x1 - 2.05f, floor, railN), Vector3.forward))),
            };
            done.Add("R2: " + string.Join(", ", things));
        }

        /// <summary>R3: the barrier P83a (5.7 m, the post and the arm) under the gate, on the line of the arm. FlagGate lifts it with the gate.</summary>
        private static void R3(Room r)
        {
            Transform gate = Find(r, "Gate_Barrier");
            Transform arm = gate != null ? gate.Find("Barrier") : null;
            if (arm == null) { done.Add("R3: no barrier"); return; }
            Bounds b = arm.GetComponent<Renderer>().bounds;
            bool alongZ = b.size.z > b.size.x;
            GameObject m = Put(gate, "barrier", "Barrier_Model", new Vector3(b.center.x, r.transform.position.y, b.center.z), Quaternion.Euler(0f, alongZ ? 90f : 0f, 0f));
            Swap(new[] { arm.GetComponent<Renderer>() }, m);
            done.Add("R3: the barrier " + Size(m));
        }

        // ── Tools ────────────────────────────────────────────────────

        /// <summary>Half a wall: the wall face is this far inside the room's rect.</summary>
        private const float Half = 0.15f;

        private static Transform Props(Room r) => r.transform.Find("[Props]") ?? r.transform;

        private static Transform Find(Room r, string name) =>
            r.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static void Hide(Transform t)
        {
            var x = t != null ? t.GetComponent<Renderer>() : null;
            if (x != null) x.enabled = false;
        }

        private static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

        private static string Size(GameObject m)
        {
            if (m == null) return "NOT MADE";
            Vector3 s = Act1Audit.Bounds(m).size;
            return $"{s.x:0.00} x {s.y:0.00} x {s.z:0.00} m";
        }

        private static Vector3 PrefabSize(string thing)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{thing}/PF_Shared_{thing}.prefab");
            if (prefab == null) return Vector3.one;
            var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Vector3 s = Act1Audit.Bounds(m).size;
            Object.DestroyImmediate(m);
            return s;
        }

        /// <summary>A stock model at its true size, its foot at the point (made again if it is there).</summary>
        private static GameObject Put(Transform parent, string thing, string name, Vector3 foot, Quaternion turn)
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            return Act1Details.Stock(parent.gameObject, thing, name, foot, turn, 0f);
        }

        /// <summary>
        /// G16: each riser crate (a 1.12 m box of the gap puzzle: she pushes it, rides it, it fills the gap) is a block of 24 plastic
        /// crates P1a, 2 x 3 x 4, each scaled a little to fill the box (round 596, Bruno picked option B). The models are children of the
        /// crate, so they move with it. The crate keeps its collider, its Rigidbody and its scripts; its own look and slats go off.
        /// </summary>
        private static void G16(Room r)
        {
            int made = 0;
            foreach (string n in new[] { "Riser_Crate_A", "Riser_Crate_B" })
            {
                Transform crate = Find(r, n);
                if (crate == null) continue;
                Transform old = crate.Find("Crates_Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                Bounds b = crate.GetComponent<Collider>().bounds;
                var block = new GameObject("Crates_Model");
                block.transform.SetParent(crate, false);
                Vector3 one = PrefabSize("plastic_crate");
                Vector3 k = new Vector3(b.size.x / (2f * one.x), b.size.y / (4f * one.y), b.size.z / (3f * one.z));
                for (int ix = 0; ix < 2; ix++)
                    for (int iz = 0; iz < 3; iz++)
                        for (int iy = 0; iy < 4; iy++)
                        {
                            GameObject m = PutAt(block.transform, "plastic_crate", $"Crate_{ix}{iz}{iy}",
                                new Vector3(b.min.x + (ix + 0.5f) * b.size.x / 2f, b.min.y + iy * b.size.y / 4f, b.min.z + (iz + 0.5f) * b.size.z / 3f), 0f, k);
                            if (m == null) continue;
                            foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                            foreach (Transform t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                            made++;
                        }
                Swap(crate.GetComponentsInChildren<Renderer>(true).Where(x => !x.transform.IsChildOf(block.transform)).ToArray(), block);
            }
            done.Add($"G16: {made} plastic crates in the two riser blocks");
        }

        /// <summary>A stock model turned by yaw, at a world scale, its foot (the bottom middle of its bounds) at foot.</summary>
        private static GameObject PutAt(Transform parent, string thing, string name, Vector3 foot, float yaw, Vector3 worldScale)
        {
            GameObject m = Put(parent, thing, name, foot, Quaternion.Euler(0f, yaw, 0f));
            if (m == null) return null;
            m.transform.localScale = Div(worldScale, parent.lossyScale);
            Bounds b = Act1Audit.Bounds(m);
            m.transform.position += new Vector3(foot.x - b.center.x, foot.y - b.min.y, foot.z - b.center.z);
            return m;
        }

        /// <summary>A stock model with its back on a wall face: the foot is the point on the face, inward is the way into the room.</summary>
        private static GameObject Against(Transform parent, string thing, string name, Vector3 wallFoot, Vector3 inward)
        {
            GameObject m = Put(parent, thing, name, wallFoot, Quaternion.Euler(0f, Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg, 0f));
            if (m == null) return null;
            Bounds b = Act1Audit.Bounds(m);
            float depth = Mathf.Abs(inward.x) > 0.5f ? b.size.x : b.size.z;
            m.transform.position += inward * (depth * 0.5f + 0.02f);
            return m;
        }

        /// <summary>A collider the size of the model and a NavMesh carve, out of the bake (PropAssets.OutOfTheBake).</summary>
        private static GameObject Block(GameObject m)
        {
            if (m == null) return null;
            Bounds b = Act1Audit.Bounds(m);
            Vector3 local = Quaternion.Inverse(m.transform.rotation) * b.size;
            Vector3 size = Div(new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)), m.transform.lossyScale);
            Vector3 centre = m.transform.InverseTransformPoint(b.center);
            var box = m.GetComponent<BoxCollider>() ?? m.AddComponent<BoxCollider>();
            box.enabled = true;
            box.center = centre;
            box.size = size;
            PropAssets.OutOfTheBake(m, centre, size);
            return m;
        }

        /// <summary>
        /// The old renderers go off, and the model takes their place in the sight lists of the cameras: hidden where all of them were
        /// hidden, shadow only where all were hidden or shadow only. Otherwise it is drawn (the list leaves it out).
        /// </summary>
        private static void Swap(Renderer[] olds, GameObject model)
        {
            var from = new HashSet<Renderer>(olds.Where(x => x != null));
            foreach (Renderer x in from) x.enabled = false;
            if (model == null) return;
            Renderer[] news = model.GetComponentsInChildren<Renderer>(true);
            var set = new HashSet<Renderer>(news);
            foreach (CameraSight s in Object.FindObjectsByType<CameraSight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                List<Renderer> hidden = s.hidden.Where(x => x != null && !set.Contains(x)).ToList();
                List<Renderer> shadow = s.shadowOnly.Where(x => x != null && !set.Contains(x)).ToList();
                if (from.Count > 0 && from.All(x => hidden.Contains(x))) hidden.AddRange(news);
                else if (from.Count > 0 && from.All(x => hidden.Contains(x) || shadow.Contains(x))) shadow.AddRange(news);
                if (hidden.Count != s.hidden.Length || shadow.Count != s.shadowOnly.Length || !hidden.SequenceEqual(s.hidden) || !shadow.SequenceEqual(s.shadowOnly))
                {
                    s.hidden = hidden.ToArray();
                    s.shadowOnly = shadow.ToArray();
                    EditorUtility.SetDirty(s);
                }
            }
        }
    }
}
#endif
