using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Destruction;

namespace GlorifiedBody.Spectacle
{
    /// <summary>
    /// The imported props break too (Bruno, 2026-11-25, item 1.1: "imported objects like tables, desks, chairs etc should be
    /// breakable as well"). In the real level (Act1Art) a prop is a greybox box (its collider, its renderer off) with its stock
    /// model beside it, "Name" and "Name_Model" under the room's [Props]. The fifteen greybox types of DemoRoom were already
    /// Breakables (the model sits in their Intact root), but their cut pieces kept the grey greybox material.
    ///
    /// At a scene load this pass, at run time (no rebuild of the level):
    /// 1. wraps each box and model of a type in Types into a new Breakable: the box and the model are its intact root, the
    ///    debris is made here from the model's bounds and its own material: planks and splinters for wood, bent plates and
    ///    tubes for metal, chunks for plastic, shards for glass;
    /// 2. gives the cut pieces of the old breakables the material of their model (no grey boxes fly out of a wood desk).
    /// A prop with a part of the story (an Interactable that is not Examinable, a movable prop, a body) stays whole.
    /// The ids are stable ("rt_" + the room path), so the room damage ledger keeps what broke. The props of the level
    /// carve their NavMesh hole while they stand (Editor/Act1/Act1NavProps), so a break opens the floor. Health PROPOSED.
    /// </summary>
    public static class PropBreakables
    {
        /// <summary>The types (the name, or the name before its last "_tag"), their kind and their health.</summary>
        public static readonly Dictionary<string, (Breakable.Kind kind, float health)> Types = new Dictionary<string, (Breakable.Kind, float)>
        {
            // Tables and desks (wood).
            { "Table", (Breakable.Kind.Wood, 40f) }, { "Dining_Table", (Breakable.Kind.Wood, 40f) }, { "Table_Side", (Breakable.Kind.Wood, 30f) },
            { "TV_Table", (Breakable.Kind.Wood, 35f) }, { "Office_Desk", (Breakable.Kind.Wood, 70f) }, { "Terminal_Desk", (Breakable.Kind.Wood, 70f) },
            { "Host_Stand", (Breakable.Kind.Wood, 30f) }, { "Pallet", (Breakable.Kind.Wood, 30f) }, { "Flip_Chart", (Breakable.Kind.Wood, 15f) },
            { "Screen_Program_Table", (Breakable.Kind.Wood, 40f) }, { "Bench", (Breakable.Kind.Wood, 50f) }, { "Pizza_Boxes", (Breakable.Kind.Wood, 8f) },
            // Chairs and seats.
            { "Chair", (Breakable.Kind.Plastic, 25f) }, { "Empty_Chair", (Breakable.Kind.Plastic, 25f) }, { "Security_Chair", (Breakable.Kind.Plastic, 25f) },
            { "Hall_Chair", (Breakable.Kind.Wood, 20f) }, { "Small_Chair", (Breakable.Kind.Wood, 18f) }, { "Spare_Small_Chair", (Breakable.Kind.Wood, 18f) }, { "Waiting_Chairs", (Breakable.Kind.Metal, 60f) },
            // Carts, stands and frames (metal).
            { "Supply_Cart", (Breakable.Kind.Metal, 50f) }, { "Trolley", (Breakable.Kind.Metal, 50f) }, { "Steel_Tray", (Breakable.Kind.Metal, 30f) },
            { "Supply", (Breakable.Kind.Metal, 50f) }, { "Drain_Cart", (Breakable.Kind.Metal, 25f) }, { "Gown_Rack", (Breakable.Kind.Metal, 30f) },
            { "Camera_Tripod", (Breakable.Kind.Metal, 20f) }, { "Ladder", (Breakable.Kind.Metal, 30f) }, { "Privacy_Screen", (Breakable.Kind.Metal, 30f) },
            // Cabinets with glass, screens, machines (plastic, glass).
            { "Drug_Cabinet", (Breakable.Kind.Glass, 20f) }, { "Key_Cabinet", (Breakable.Kind.Glass, 20f) },
            { "Monitor", (Breakable.Kind.Glass, 15f) }, { "Clerk_Monitor", (Breakable.Kind.Glass, 15f) }, { "Counter_Monitors", (Breakable.Kind.Glass, 20f) },
            { "Printer", (Breakable.Kind.Plastic, 50f) }, { "Desktop_Tree", (Breakable.Kind.Plastic, 20f) }, { "PC", (Breakable.Kind.Plastic, 20f) },
            { "Till", (Breakable.Kind.Plastic, 25f) }, { "Bucket", (Breakable.Kind.Plastic, 10f) }, { "Kettle", (Breakable.Kind.Plastic, 8f) },
        };

        /// <summary>
        /// The heavy props (Bruno, round 2: "yes, if taken enough damage"): they break too, but their health grows with their
        /// size (HeavyHealth), so an explosion or many shots breaks them, not one burst. Their kind.
        /// </summary>
        public static readonly Dictionary<string, Breakable.Kind> Heavy = new Dictionary<string, Breakable.Kind>
        {
            { "Fridge", Breakable.Kind.Metal }, { "Lockers", Breakable.Kind.Metal }, { "Locker", Breakable.Kind.Metal },
            { "Shelves", Breakable.Kind.Metal }, { "Shelf", Breakable.Kind.Metal }, { "Linen_Shelf", Breakable.Kind.Metal }, { "Rack", Breakable.Kind.Metal },
            { "Kettle_Shelf", Breakable.Kind.Metal }, { "Dummy_Rack", Breakable.Kind.Metal }, { "Server_Rack", Breakable.Kind.Metal },
            { "Counter", Breakable.Kind.Wood }, { "Console_Row", Breakable.Kind.Metal }, { "Pass", Breakable.Kind.Metal }, { "Hot_Counter", Breakable.Kind.Metal },
            { "Side_Counter", Breakable.Kind.Metal }, { "Range", Breakable.Kind.Metal }, { "Walk_In", Breakable.Kind.Metal },
            { "Sink", Breakable.Kind.Plaster }, { "Scrub_Sink", Breakable.Kind.Metal }, { "Shower", Breakable.Kind.Metal }, { "toilet", Breakable.Kind.Plaster },
            { "Bed", Breakable.Kind.Metal }, { "Treatment_Bed", Breakable.Kind.Metal }, { "Surgery_Table", Breakable.Kind.Metal }, { "Cot", Breakable.Kind.Wood },
            { "Banquette", Breakable.Kind.Wood }, { "Cement_Mixer", Breakable.Kind.Metal }, { "Wall_Phone", Breakable.Kind.Plastic },
            { "Desk_Phone", Breakable.Kind.Plastic }, { "Gear_Panel", Breakable.Kind.Metal }, { "Key_Board", Breakable.Kind.Plastic },
            { "Foil_Tray", Breakable.Kind.Metal }, { "Cake", Breakable.Kind.Plastic }, { "Chandelier", Breakable.Kind.Glass },
        };

        /// <summary>The health of a heavy prop by its size: 80 plus 180 a cubic metre, 120 to 500 (a fridge about 240). PROPOSED.</summary>
        public static float HeavyHealth(Bounds b) => Mathf.Clamp(80f + b.size.x * b.size.y * b.size.z * 180f, 120f, 500f);

        /// <summary>
        /// Never broken, and why: a part of the story or a puzzle, or a thing whose break would open a way the level keeps shut
        /// (round 2: "any prop with a story interaction, and anything whose break would block a route or a puzzle"). The debris
        /// of a break freezes with no collider, so a break never blocks a way; it can only open one. A prop with an
        /// interaction that is not Examine, or a body, stays whole by itself (HasStory).
        /// </summary>
        public static readonly Dictionary<string, string> LeftOut = new Dictionary<string, string>
        {
            { "Tube_Console", "the tube's button (the ride)" }, { "Halon_Cylinder", "the halon system (a puzzle)" },
            { "Padded_Dummy", "the training target (the tutorial)" }, { "Monitor_Wall", "the security beat" }, { "Tv", "the broadcasts" },
            { "Radio", "a story item" }, { "Altar", "the chapel's story prop" }, { "Whiteboard", "in-world text and clues" },
            { "Corkboard", "in-world text and clues" }, { "Pinboard", "in-world text and clues" }, { "Booth", "the H4 booth and the toll booth: walls of a room or a way" },
            { "Work_Light", "the brain fight's lamps" }, { "Lamp_Base", "lamps are their own breakables" }, { "Desk_Lamp_Base", "lamps are their own breakables" },
            { "Car_On_Lift", "a vehicle: box debris would read wrong" }, { "Car_Human", "a vehicle" }, { "Car_North", "a vehicle" }, { "Car_West", "a vehicle" },
            { "Planter", "the planters are mk_orzabal's puzzle stops (DEMO_PLAN 10.5)" },
        };

        public static int Installed { get; private set; }
        public static int Reskinned { get; private set; }
        public static readonly SortedDictionary<string, int> InstalledByType = new SortedDictionary<string, int>();
        public static readonly SortedDictionary<string, string> SkippedByType = new SortedDictionary<string, string>();
        public static readonly List<Breakable> Made = new List<Breakable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Installed = Reskinned = MovableMade = HeavyMade = RowMembers = 0;
            InstalledByType.Clear();
            SkippedByType.Clear();
            Made.Clear();
            electric.Clear();
            attached.Clear();
            SceneManager.sceneLoaded -= OnLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Breakable.OnBroken -= Sparks;
            Breakable.OnBroken += Sparks;
        }

        /// <summary>The breakables with electrics in them (a monitor, a computer, a printer, a till): their break sparks.</summary>
        private static readonly HashSet<Breakable> electric = new HashSet<Breakable>();
        private static readonly string[] ElectricWords = { "Monitor", "PC", "Desktop", "Printer", "Till", "Copier" };

        /// <summary>The thin things on a prop (a note, a magnet, a sign): they fall when it breaks (round 2 check).</summary>
        private static readonly Dictionary<Breakable, List<Renderer>> attached = new Dictionary<Breakable, List<Renderer>>();

        private static void Attach(Breakable b, Bounds bounds, Transform self)
        {
            if (b == null) return;
            List<Renderer> on = Attachments.On(bounds, self);
            if (on.Count > 0) attached[b] = on;
        }

        private static void Sparks(Breakable b)
        {
            if (b == null || !SpectacleFx.Enabled) return;
            if (attached.TryGetValue(b, out List<Renderer> on)) { Attachments.Drop(on, b.Bounds.center); attached.Remove(b); }
            if (!electric.Contains(b)) return;
            SpectacleFx.Sparks(b.Bounds.center, Vector3.up, 36);
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!SpectacleFx.Enabled) return;
            Install(scene);
        }

        public static bool TypeOf(string name, out string type, out Breakable.Kind kind, out float health)
        {
            kind = Breakable.Kind.Wood;
            health = 0f;
            type = name;
            for (string t = name; ; t = t.Substring(0, t.LastIndexOf('_')))
            {
                if (Types.TryGetValue(t, out var spec)) { type = t; (kind, health) = spec; return true; }
                if (Heavy.TryGetValue(t, out Breakable.Kind heavyKind)) { type = t; kind = heavyKind; health = -1f; return true; } // -1: by its size
                if (LeftOut.ContainsKey(t)) { type = t; return false; }
                if (t.LastIndexOf('_') <= 0) { type = Strip(name); return false; }
            }
        }

        private static string Strip(string name)
        {
            int cut = name.LastIndexOf('_');
            return cut > 0 && char.IsDigit(name[name.Length - 1]) ? name.Substring(0, cut) : name;
        }

        /// <summary>Makes the props of the scene breakable. Returns the number made.</summary>
        public static int Install(Scene scene)
        {
            int made = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform props in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "[Props]").ToList())
                {
                    foreach (Breakable old in props.GetComponentsInChildren<Breakable>(true)) Reskin(old);
                    // The model beside its box (Act1Art, 2026-11-19) or under it (the level of 2026-11-25).
                    foreach (Transform model in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("_Model")).ToList())
                    {
                        string boxName = model.name.Substring(0, model.name.Length - "_Model".Length);
                        Transform box = model.parent != null && model.parent.name == boxName ? model.parent : model.parent == props ? props.Find(boxName) : null;
                        if (box == null || box.parent != props) continue;
                        if (box == null || box.GetComponent<Breakable>() != null) continue;
                        if (!TypeOf(boxName, out string type, out Breakable.Kind kind, out float health))
                        {
                            SkippedByType[type] = LeftOut.TryGetValue(type, out string why) ? why : "not in the list";
                            continue;
                        }
                        if (HasStory(box) || HasStory(model))
                        {
                            SkippedByType[type + " (" + boxName + ")"] = "a part of the story";
                            continue;
                        }
                        // A prop her powers lift (a chair, a hall chair, a dining table): it breaks where it is (PropShatter).
                        bool movable = IsMovable(box) || IsMovable(model);
                        if (movable && !model.IsChildOf(box))
                        {
                            SkippedByType[type + " (" + boxName + ")"] = "a movable prop with its model beside it";
                            continue;
                        }
                        Breakable b = movable ? Shatter(box, model, kind, health, Path(props) + "/" + boxName)
                                              : Wrap(props, box, model, kind, health, Path(props) + "/" + boxName);
                        if (movable && b != null) MovableMade++;
                        if (b != null && ElectricWords.Any(w => boxName.StartsWith(w))) electric.Add(b);
                        if (b == null) continue;
                        made++;
                        InstalledByType[type] = InstalledByType.TryGetValue(type, out int n) ? n + 1 : 1;
                    }
                }
            Installed += made;
            if (made > 0 || Reskinned > 0)
                Debug.Log($"[PropBreakables] {scene.name}: {made} imported props made breakable ({string.Join(", ", InstalledByType.Select(p => p.Key + " " + p.Value))}); " +
                          $"{HeavyMade} heavy (health by size), {MovableMade} movable, {RowMembers} row boxes; {Reskinned} old breakables take their model's material; " +
                          $"left whole: {string.Join(", ", SkippedByType.Select(p => p.Key + " (" + p.Value + ")"))}.");
            return made;
        }

        private static string Path(Transform t)
        {
            var parts = new List<string>();
            for (Transform p = t; p != null; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static bool HasStory(Transform t)
        {
            foreach (GlorifiedBody.Interaction.Interactable i in t.GetComponentsInChildren<GlorifiedBody.Interaction.Interactable>(true))
                if (!(i is GlorifiedBody.Interaction.Examinable)) return true;
            return t.GetComponentInChildren<GlorifiedBody.Core.Health>(true) != null;
        }

        private static bool IsMovable(Transform t) =>
            t.GetComponentInChildren<GlorifiedBody.Interaction.MovableProp>(true) != null
            || t.GetComponentInChildren<Rigidbody>(true) != null
            || t.GetComponentInChildren<GlorifiedBody.Combat.LockOnTargetable>(true) != null;

        /// <summary>The heavy props made breakable (health by size) and the row boxes that went with a model.</summary>
        public static int HeavyMade { get; private set; }
        public static int RowMembers { get; private set; }

        /// <summary>The movable props made breakable (PropShatter on the prop itself).</summary>
        public static int MovableMade { get; private set; }

        /// <summary>A movable prop: the Breakable on the prop, the model its intact part, the debris under it until the break.</summary>
        public static Breakable Shatter(Transform box, Transform model, Breakable.Kind kind, float health, string id)
        {
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) return null;
            if (health < 0f) { health = HeavyHealth(bounds); HeavyMade++; }
            bool wasActive = box.gameObject.activeSelf;
            box.gameObject.SetActive(false); // Breakable.Awake waits for the parts
            // The debris root stands beside the prop, unscaled (the box is a scaled cube: under it the pieces were stretched),
            // and follows it until the break (PropShatter).
            var debris = new GameObject(box.name + "_Debris");
            debris.transform.SetParent(box.parent, false);
            debris.transform.SetPositionAndRotation(box.position, box.rotation);
            MakeDebris(debris.transform, bounds, kind, ModelMaterial(model));
            debris.SetActive(false);
            PropShatter b = box.gameObject.AddComponent<PropShatter>();
            b.Follow(debris.transform);
            b.Bind(id, kind, health, false, model.gameObject, debris, null, new Greeble[0], 3.5f);
            box.gameObject.SetActive(wasActive);
            Made.Add(b);
            Attach(b, bounds, box);
            return b;
        }

        private static Material ModelMaterial(Transform model)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                if (r.enabled && r.sharedMaterial != null && !(r is ParticleSystemRenderer)) return r.sharedMaterial;
            return null;
        }

        /// <summary>The cut pieces of an old breakable take the material of its stock model, when it has one.</summary>
        private static void Reskin(Breakable b)
        {
            if (b == null || b.IntactRoot == null) return;
            Transform model = b.IntactRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("_Model"));
            if (model == null) return;
            Material m = ModelMaterial(model);
            if (m == null) return;
            Transform debris = b.transform.Find("Debris");
            if (debris == null || b.IsBroken) return;
            // Round 2 check: the greybox box's cut pieces in the model's material made a mound larger than the desk. The debris
            // is made again from the model's bounds: smaller pieces, more of them, their volume about the model's.
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) return;
            foreach (Transform old in debris.Cast<Transform>().ToList())
            {
                old.SetParent(null, false);
                Object.Destroy(old.gameObject);
            }
            MakeDebris(debris, bounds, b.Material, m);
            b.RebindDebris();
            Reskinned++;
            Attach(b, b.Bounds, b.transform);
        }

        /// <summary>Wraps a box and its model into a Breakable with debris made from the model. Null when it has no bounds.</summary>
        public static Breakable Wrap(Transform parent, Transform box, Transform model, Breakable.Kind kind, float health, string id)
        {
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) return null;
            if (health < 0f) { health = HeavyHealth(bounds); HeavyMade++; }
            Material material = ModelMaterial(model);
            // A row (a bank of lockers, a run of shelves): one model over several boxes. The other boxes of the row go with it,
            // or their colliders would stand there after the break.
            var members = new List<Transform>();
            Bounds inner = bounds;
            inner.Expand(-0.1f);
            TypeOf(box.name, out string rowType, out _, out _);
            foreach (Transform other in parent.Cast<Transform>().ToList())
            {
                if (other == box || other == model || other.name.EndsWith("_Model") || other.GetComponent<Breakable>() != null) continue;
                if (other.GetComponentInChildren<Transform>() != null && other.Find(other.name + "_Model") != null) continue;
                Collider c = other.GetComponent<Collider>();
                Renderer r = other.GetComponent<Renderer>();
                if (c == null || (r != null && r.enabled) || !c.bounds.Intersects(inner)) continue;
                if (!TypeOf(other.name, out string otherType, out _, out _) || otherType != rowType) continue;
                members.Add(other);
            }

            var root = new GameObject(box.name + "_Break");
            root.SetActive(false); // Breakable.Awake waits for the parts
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var intact = new GameObject("Intact");
            intact.transform.SetParent(root.transform, false);
            box.SetParent(intact.transform, true);
            if (!model.IsChildOf(box)) model.SetParent(intact.transform, true);
            foreach (Transform m in members) m.SetParent(intact.transform, true);
            RowMembers += members.Count;
            var debris = new GameObject("Debris");
            debris.transform.SetParent(root.transform, false);
            MakeDebris(debris.transform, bounds, kind, material);
            debris.SetActive(false);
            Breakable b = root.AddComponent<Breakable>();
            b.Bind(id, kind, health, false, intact, debris, null, new Greeble[0], 3.5f);
            root.SetActive(true);
            Made.Add(b);
            Attach(b, bounds, root.transform);
            return b;
        }

        /// <summary>The pieces in the model's bounds: their count by its size, their shape by its kind.</summary>
        private static void MakeDebris(Transform debris, Bounds bounds, Breakable.Kind kind, Material material)
        {
            int layer = Breakables.DebrisLayer >= 0 ? Breakables.DebrisLayer : 0;
            Vector3 size = bounds.size;
            float volume = size.x * size.y * size.z;
            int count = Mathf.Clamp(Mathf.RoundToInt(volume * 30f) + 8, 8, 24); // round 2: more, smaller pieces
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            var rng = new System.Random(debris.parent.name.GetHashCode());
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // A chair is a steel frame with a plastic seat and back: tubes, bent plates and chunks (round 2 check).
            bool chair = debris.parent.name.Contains("Chair");
            for (int i = 0; i < count; i++)
            {
                Mesh mesh;
                Vector3 scale;
                Breakable.Kind shape = chair ? (i % 3 == 0 ? Breakable.Kind.Metal : i % 3 == 1 ? Breakable.Kind.Plastic : Breakable.Kind.Metal) : kind;
                switch (shape)
                {
                    case Breakable.Kind.Wood:
                        // Boards and splinters: long and thin, the length a part of the longest side.
                        bool splinter = i % 3 == 0;
                        mesh = splinter ? ChunkMeshes.Splinter() : ChunkMeshes.Rock(i % 4);
                        scale = splinter ? new Vector3(R(0.03f, 0.06f), R(0.02f, 0.04f), longest * R(0.25f, 0.5f))
                                         : new Vector3(longest * R(0.2f, 0.45f), R(0.025f, 0.05f), R(0.08f, 0.2f));
                        break;
                    case Breakable.Kind.Metal:
                        // Bent plates and tubes.
                        bool tube = i % 3 == 0;
                        mesh = tube ? ChunkMeshes.Splinter() : ChunkMeshes.BentPlate(i % 2 == 0 ? 30f : 55f);
                        scale = tube ? new Vector3(R(0.025f, 0.04f), R(0.025f, 0.04f), longest * R(0.3f, 0.55f))
                                     : new Vector3(longest * R(0.2f, 0.35f), R(0.5f, 1f), longest * R(0.2f, 0.35f));
                        break;
                    case Breakable.Kind.Glass:
                        mesh = ChunkMeshes.Rock(i % 4);
                        scale = new Vector3(R(0.05f, 0.14f), R(0.005f, 0.012f), R(0.05f, 0.14f));
                        break;
                    default:
                        // Plastic: chunky pieces.
                        mesh = ChunkMeshes.Rock(i % 4);
                        float s = Mathf.Clamp(longest * R(0.15f, 0.3f), 0.05f, 0.3f);
                        scale = new Vector3(s, s * R(0.5f, 0.9f), s * R(0.6f, 1f));
                        break;
                }
                var g = new GameObject("Piece_" + i);
                g.layer = layer;
                g.transform.SetParent(debris, false);
                g.transform.position = new Vector3(R(bounds.min.x, bounds.max.x), R(bounds.min.y + size.y * 0.2f, bounds.max.y), R(bounds.min.z, bounds.max.z));
                g.transform.rotation = Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f));
                g.transform.localScale = scale;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = g.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                g.AddComponent<BoxCollider>();
                var body = g.AddComponent<Rigidbody>();
                body.mass = Mathf.Max(0.2f, scale.x * scale.y * scale.z * 600f);
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                g.AddComponent<DebrisPiece>();
            }
            // The pieces' volume about the prop's (a box of each piece's size is an upper bound): never a mound larger than it.
            float pieces = 0f;
            foreach (Transform p in debris) pieces += Mathf.Abs(p.localScale.x * p.localScale.y * p.localScale.z);
            float budget = Mathf.Max(0.0005f, volume * 0.45f);
            if (pieces > budget)
            {
                float k = Mathf.Pow(budget / pieces, 1f / 3f);
                foreach (Transform p in debris) p.localScale *= k;
            }
        }
    }
}
