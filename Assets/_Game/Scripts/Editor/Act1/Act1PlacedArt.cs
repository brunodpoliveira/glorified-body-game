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
            Run("G4", G4);
            Run("G9", G9);
            Run("G12", G12);
            Run("G13", G13);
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
                Debug.Log($"[Act1PlacedArt] {scene.name}: {Apply(Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Patch, then the frames of the fixed cameras (-gbCams, as Act1Stills.Cameras) into runs/stills/cameras.</summary>
        public static void PatchAndFrames()
        {
            Patch();
            Act1Stills.Cameras();
        }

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
            done.Add($"G17: {cylinders} cylinders, the box wall as built");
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
            Bounds top = counter.GetComponent<Renderer>().bounds;
            var things = new List<string>();
            GameObject fridge = Block(Against(props, "drinks_fridge", "Drinks_Fridge_Model", new Vector3(x1, floor, o.z + r.rect.y + 3.0f), Vector3.left));
            things.Add("fridge " + Size(fridge));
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
            things.Add("snacks " + Size(Against(props, "snack_bags", "Snack_Bags_Model", new Vector3(top.min.x + 1.6f, top.max.y - 0.4f, top.min.z), Vector3.back)));
            things.Add("can " + Size(Put(props, "soda_can", "Soda_Can_Model", new Vector3(top.min.x + 2.45f, top.max.y, top.center.z + 0.12f), Quaternion.Euler(0f, 40f, 0f))));
            done.Add("R1: " + string.Join(", ", things));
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
