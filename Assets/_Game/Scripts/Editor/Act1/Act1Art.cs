#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The art pass of the slice (round 276, milestone B): every room of floor 2 gets its real surfaces, its props and its
    /// light, over the greybox shell (the shell keeps its colliders and casts the shadows; it no longer draws).
    ///   Surfaces: T52 (production/tests/T52_level_textures/README.md §1.1, §1.2) by room, a tint per room where the plan says
    ///   so (Looks). One face per wall piece inside each room, the floor, the ceiling (RoomFace: the UV in metres over the
    ///   texture's real size, Tiles), skirting, door casings in painted steel, chrome rails in the corridors. The box of the
    ///   Hold has clear walls where it faces the black hall, in white steel frames (DEMO_PLAN §5.0).
    ///   Props: a greybox box with a stock model (Assets/_Game/Art/Shared/Props, T51/T54) shows the model at its place and
    ///   size (Models); the box keeps its collider and its part in the game. The rest stay boxes, lit now.
    ///   Light: the standing pick of 2026-10-22: live hard spots with the baked bounce, ambient near black. A light panel in
    ///   the ceiling over each spot. W9: a purple and an electric blue fill with no shadow (the tint in the shadows and the
    ///   reflections, round 84). W14: the fanned concrete beams with light slots (rounds 94, 95).
    /// The bake: Act1World.Bake.
    /// </summary>
    public static class Act1Art
    {
        public const string ArtFolder = "Assets/_Game/Art/Rooms";
        public const string LitFolder = "Assets/_Game/Art/Rooms/Act1_Greybox";
        public const string PropsFolder = "Assets/_Game/Art/Shared/Props";

        /// <summary>Metres for one repeat of each texture (the T52 wall checks): its real size. The texel density is 2048 px over this.</summary>
        public static readonly Dictionary<string, float> Tiles = new Dictionary<string, float>
        {
            { "tile_black", 1.5f },    // 5 x 5 tiles of 30 cm: 1365 px/m
            { "ceiling_grid", 3.6f },  // 6 x 6 cells of 60 cm: 569 px/m
            { "carpet_felt", 2.0f },   // 1024 px/m
            { "white_panel", 2.4f },   // 853 px/m
            { "black_panel", 2.4f },
            { "painted_steel", 1.2f }, // 1707 px/m
            { "painted_plaster", 2.0f },
            { "rubber_floor", 2.0f },
            { "foam_mats", 2.0f },     // 1 m mats
            { "tile_white", 0.9f },    // 15 cm tiles: 2276 px/m
            { "steel_grating", 1.2f },
            { "concrete_block", 1.6f },
            { "panel_concrete", 4.8f },
            { "board_concrete", 2.4f },
            { "wood_veneer", 1.2f },
            { "chrome", 1.0f },
        };

        /// <summary>The surfaces of a room: wall, floor, ceiling (texture things), their tints, the light.</summary>
        public sealed class Look
        {
            public string Wall = "tile_black", Floor = "tile_black", Ceiling = "ceiling_grid";
            public Color WallTint = Color.white, FloorTint = Color.white, CeilingTint = Color.white;
            public Color Light = new Color(0.92f, 0.96f, 1f);
            public float Intensity = 9f, Spacing = 4.2f;
            /// <summary>The box of the Hold: the walls that face the hall are clear, in white steel frames.</summary>
            public bool ClearOutside;
            /// <summary>The box of the Hold (round 277): every wall and the floor are clear glass in white frames.</summary>
            public bool GlassBox;
            /// <summary>The landing H6 (round 277): a steel platform on the far wall, a rail where it faces the hall.</summary>
            public bool RailOutside;
            /// <summary>The gallery H7 (round 277): the long lit window over the hall in the wall that faces it.</summary>
            public bool WindowOutside;
            public bool Rails;
        }

        private static Look L(string wall, string floor, string ceiling) => new Look { Wall = wall, Floor = floor, Ceiling = ceiling };

        private static readonly Color HoldWhite = new Color(0.95f, 0.97f, 1f), Warm = new Color(1f, 0.9f, 0.76f);

        /// <summary>
        /// The room table (T52 §1.1, §1.2; DEMO_PLAN §5.0, §5.1). The Hold box: white panel walls and floors, bright, clear
        /// outside walls. The theater floor: white tile. The landing and the gallery: black panel, steel grating. The office: the
        /// black lacquered wall, walnut. The ward: black tile walls and floors under the black ceiling grid; W7 rubber, W9 grey
        /// felt, W12 block and cast concrete, W14 colour walls on foam mats.
        /// </summary>
        public static Look LookOf(string id)
        {
            switch (id)
            {
                case "H1": case "H2": case "H2b": case "H3": case "H3b": case "H5":
                    return new Look { Wall = "white_panel", Floor = "white_panel", Ceiling = "white_panel", Light = HoldWhite, Intensity = 20f, Spacing = 3.4f, ClearOutside = true, GlassBox = true,
                        FloorTint = new Color(0.86f, 0.87f, 0.88f) };
                case "H4":
                    return new Look { Wall = "white_panel", Floor = "tile_white", Ceiling = "white_panel", Light = HoldWhite, Intensity = 20f, Spacing = 3.4f, ClearOutside = true, GlassBox = true };
                case "H8":
                    return new Look { Wall = "white_panel", Floor = "white_panel", Ceiling = "white_panel", Light = HoldWhite, Intensity = 9f, Spacing = 3.6f, FloorTint = new Color(0.86f, 0.87f, 0.88f) };
                case "H6":
                    return new Look { Wall = "black_panel", Floor = "steel_grating", Ceiling = "black_panel", Light = new Color(0.85f, 0.9f, 1f), Intensity = 12f, Spacing = 4f, RailOutside = true };
                case "H7":
                    return new Look { Wall = "black_panel", Floor = "steel_grating", Ceiling = "black_panel", Light = new Color(0.85f, 0.9f, 1f), Intensity = 10f, Spacing = 5f, WindowOutside = true };
                case "H9":
                    return new Look { Wall = "black_panel", Floor = "wood_veneer", Ceiling = "black_panel", Light = Warm, Intensity = 8f, Spacing = 4f, FloorTint = new Color(0.8f, 0.72f, 0.66f) };
                case "W7":
                    return new Look { Floor = "rubber_floor", Rails = false };
                case "W9":
                    return new Look { Floor = "carpet_felt", FloorTint = new Color(0.62f, 0.62f, 0.66f), Light = new Color(0.94f, 0.94f, 1f), Intensity = 8f };
                case "W12":
                    return new Look { Rails = true, Intensity = 8f }; // no concept: the ward zone P01 (round 277)
                case "W14":
                    return new Look { Wall = "painted_plaster", Floor = "foam_mats", Ceiling = "board_concrete", Light = Warm, Intensity = 14f, CeilingTint = new Color(0.75f, 0.75f, 0.75f) };
                case "W2": case "W5":
                    return new Look { Rails = true, Spacing = 5f };
                case "W16":
                    return new Look { Light = new Color(0.8f, 0.9f, 1f), Intensity = 8f };
                default:
                    return new Look { Spacing = 4.5f }; // the ward: square panels in the grid (W02, P01); round 285: fewer for the greybox sizes
            }
        }

        /// <summary>The colour walls of W14, one colour for each wall piece in turn (the concept W14_day_room_v3_1).</summary>
        private static readonly Color[] DayRoomColours =
        {
            new Color(0.93f, 0.74f, 0.2f), new Color(0.86f, 0.36f, 0.3f), new Color(0.2f, 0.62f, 0.56f), new Color(0.3f, 0.55f, 0.82f), new Color(0.3f, 0.66f, 0.32f),
        };

        public static void Dress(GameObject world, Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> stretched)
        {
            Directory.CreateDirectory(LitFolder);
            // The light of the level: no sun indoors, the ambient near black (the standing pick).
            foreach (Light sun in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).ToList())
                Object.DestroyImmediate(sun.gameObject);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.028f, 0.045f); // near black, a little violet (W09 v4b)
            RenderSettings.fog = false;
            // No sky in the reflections (the glass of the box showed a blue sky): each room has its own baked reflection probe.
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;

            var casings = new HashSet<string>();
            int faces = 0, models = 0, lights = 0, lit = 0;
            var missing = new Dictionary<string, List<string>>();
            foreach (KeyValuePair<string, DemoRoom> pair in rooms.OrderBy(p => p.Key, System.StringComparer.Ordinal))
            {
                string id = pair.Key;
                DemoRoom r = pair.Value;
                RoomSpec s = stretched[id];
                Look look = LookOf(id);
                GameObject surfaces = MenuLoopSetup.EnsureChild(r.Room, "[Surfaces]");
                if (id == "HT") faces += Tube(r, s, surfaces);
                else faces += Shell(r, s, look, surfaces, stretched, casings);
                lit += Relight(r.Root);
                models += Props(r, id, missing);
                lights += Lights(r, s, look);
                Probes(r, s);
                Reflection(r, s);
            }
            Act1Details.Build(rooms, stretched); // the concepts and their notes (round 277)
            Act1Unique.Build(rooms); // the T54 unique props (round 283)
            if (rooms.TryGetValue("W14", out DemoRoom w14)) DayRoom(w14, stretched["W14"]);
            Room stair = world.GetComponentsInChildren<Room>(true).FirstOrDefault(x => x.id == DemoWorld.Stair);
            if (stair != null) { lit += Relight(stair.gameObject); lights += StairLights(stair); StairWalls(stair); }
            Hall(world, stretched);
            foreach (KeyValuePair<string, List<string>> m in missing.OrderBy(p => p.Key, System.StringComparer.Ordinal))
                Debug.Log($"[Act1Art] {m.Key}: boxes with no model: {string.Join(", ", m.Value.Distinct())}");
            Debug.Log($"[Act1Art] dressed: {faces} faces, {models} prop models, {lights} lights, {lit} greybox materials lit");
            // Round 282: every visible fixture is a breakable lamp. The lights that are not, and where they are.
            var plain = world.GetComponentsInChildren<Light>(true).Where(l => l.GetComponentInParent<GlorifiedBody.Destruction.BreakableLight>(true) == null).ToList();
            int breakable = world.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true).Length;
            Debug.Log($"[Act1Art] breakable lamps: {breakable}; lights that are not: {plain.Count}: {string.Join(", ", plain.Select(l => l.GetComponentInParent<Room>(true)?.id + "/" + l.name))}");
        }

        // ── Materials ────────────────────────────────────────────────

        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>The surface material of a thing for a room: the shared T52 material, or a room copy with its tint (ASSET_NAMES §3: M_&lt;Id&gt;_&lt;thing&gt;).</summary>
        public static Material Surface(string thing, string room = null, Color? tint = null, float? smoothness = null, string variant = "")
        {
            string sharedPath = $"{SharedSurfaces.Folder}/M_Shared_{thing}.mat";
            var shared = AssetDatabase.LoadAssetAtPath<Material>(sharedPath);
            if (shared == null) { Debug.LogError("[Act1Art] no material " + sharedPath); return DemoRoom.Grey(0.5f); }
            if (!shared.doubleSidedGI) { shared.doubleSidedGI = true; EditorUtility.SetDirty(shared); } // a face lights both sides in the bake
            if ((tint == null || tint.Value == Color.white) && smoothness == null) return shared;
            string key = $"{room}|{thing}|{tint}|{smoothness}|{variant}";
            if (cache.TryGetValue(key, out Material m) && m != null) return m;
            string folder = $"{ArtFolder}/{room}";
            Directory.CreateDirectory(folder);
            string suffix = (tint.HasValue ? "" : "_gloss") + (string.IsNullOrEmpty(variant) ? "" : "_" + variant);
            string path = $"{folder}/M_{room}_{thing}{suffix}.mat";
            int n = 1;
            while (cache.Values.Any(x => x != null && AssetDatabase.GetAssetPath(x) == path)) path = $"{folder}/M_{room}_{thing}_{++n}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shared); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(shared);
            if (tint.HasValue) m.SetColor("_BaseColor", tint.Value);
            if (smoothness.HasValue) m.SetFloat("_Smoothness", smoothness.Value);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            cache[key] = m;
            return m;
        }

        private static Material LitColour(string name, Color c, float smoothness = 0.25f, float metallic = 0f)
        {
            string path = $"{LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Emissive(string name, Color c, float strength)
        {
            string path = $"{LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", Color.black); // the panel shows its own light only, never the colour of a lamp near it
            m.SetColor("_EmissionColor", c * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; // URP drops _EMISSION without it (CLAUDE.md, T38)
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material GlassMaterial() => Glass();

        /// <summary>
        /// A ceiling that shows its own pattern in the dark (round 277 review: "a plain black ceiling"): the texture as a faint
        /// emission. The ward's black grid shows its lines; the box's white frames read white (H00 v3b, W02, P01).
        /// </summary>
        private static Material Glowing(string thing, string room, float strength)
        {
            Material m = Surface(thing, room, Color.white * 0.999f, null, "glow");
            m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", Color.white * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Glass()
        {
            string path = $"{LitFolder}/M_Act1_hold_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.06f, 0.07f, 0.08f, 0.16f)); // dark and see-through: the hall shows, the gloss carries the glass (round 277 review)
            m.SetFloat("_Smoothness", 0.97f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── The shell ────────────────────────────────────────────────

        private static GameObject Face(GameObject parent, string name, Vector3 centre, Quaternion rotation, float width, float height, Material m, string thing, bool shadows = true)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            obj.transform.SetPositionAndRotation(centre, rotation);
            obj.isStatic = true;
            obj.AddComponent<MeshFilter>();
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveGI = ReceiveGI.Lightmaps;
            RoomFace face = obj.AddComponent<RoomFace>();
            face.width = width;
            face.height = height;
            face.tileMetres = thing != null && Tiles.TryGetValue(thing, out float t) ? t : 2f;
            face.colliderDepth = 0f;
            face.Build();
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return obj;
        }

        private static GameObject Trim(GameObject parent, string name, Vector3 centre, Vector3 size, Material m)
        {
            GameObject obj = RoomKit.Box(parent, name, centre, size);
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            return obj;
        }

        private static readonly Quaternion FaceN = Quaternion.identity, FaceS = Quaternion.Euler(0f, 180f, 0f), FaceE = Quaternion.Euler(0f, 90f, 0f), FaceW = Quaternion.Euler(0f, -90f, 0f);

        /// <summary>The floor, the ceiling and the four walls of a room as faces; the shell boxes cast the shadows only.</summary>
        private static int Shell(DemoRoom r, RoomSpec s, Look look, GameObject surfaces, Dictionary<string, RoomSpec> all, HashSet<string> casings)
        {
            int count = 0;
            string id = s.Id;
            foreach (Renderer shell in r.Room.GetComponentsInChildren<Renderer>(true))
            {
                if (shell.transform.IsChildOf(surfaces.transform)) continue;
                string n = shell.name;
                if (n == "Floor" || n == "Ceiling" || n.StartsWith("Wall_") || n.StartsWith("Lintel_")) shell.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            const float w = DemoRoom.Wall * 0.5f, lift = 0.002f;
            if (look.GlassBox) GlassFloor(surfaces, s, Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white"));
            else Face(surfaces, "Face_Floor", new Vector3((s.X0 + s.X1) * 0.5f, lift, (s.Z0 + s.Z1) * 0.5f), Quaternion.LookRotation(Vector3.down, Vector3.forward), s.Width - DemoRoom.Wall, s.Depth - DemoRoom.Wall,
                Surface(look.Floor, id, look.FloorTint == Color.white ? (Color?)null : look.FloorTint), look.Floor, shadows: false);
            Material ceiling = look.GlassBox ? Glowing("white_panel", "Hold", 0.85f) : look.Ceiling == "ceiling_grid" ? Glowing("ceiling_grid", "Ward", 0.5f)
                : Surface(look.Ceiling, id, look.CeilingTint == Color.white ? (Color?)null : look.CeilingTint);
            Face(surfaces, "Face_Ceiling", new Vector3((s.X0 + s.X1) * 0.5f, s.Height - lift, (s.Z0 + s.Z1) * 0.5f), Quaternion.LookRotation(Vector3.up, Vector3.forward), s.Width - DemoRoom.Wall, s.Depth - DemoRoom.Wall,
                ceiling, look.Ceiling, shadows: false);
            count += 2;
            Material skirting = LitColour("skirting_black", new Color(0.05f, 0.05f, 0.055f), 0.5f);
            Material frame = Surface("painted_steel", "Shared", new Color(0.13f, 0.13f, 0.14f), null, "frame"); // dark: a cell camera over a doorway sees the casing at arm's length
            Material white = Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");
            Material chrome = Surface("chrome");
            Material glass = Glass();
            int colour = 0;
            foreach (char side in new[] { 'N', 'S', 'E', 'W' })
            {
                bool alongX = side == 'N' || side == 'S';
                float a0 = (alongX ? s.X0 : s.Z0) + w, a1 = (alongX ? s.X1 : s.Z1) - w;
                float line = side == 'N' ? s.Z1 - w - lift : side == 'S' ? s.Z0 + w + lift : side == 'E' ? s.X1 - w - lift : s.X0 + w + lift;
                Quaternion rot = side == 'N' ? FaceN : side == 'S' ? FaceS : side == 'E' ? FaceE : FaceW;
                Vector3 inward = side == 'N' ? Vector3.back : side == 'S' ? Vector3.forward : side == 'E' ? Vector3.left : Vector3.right;
                Vector3 At(float along, float y, float off = 0f) => alongX ? new Vector3(along, y, line) + inward * off : new Vector3(line, y, along) + inward * off;
                // The cuts of the side: doorways, and where another room stands behind the wall.
                List<Door> doors = s.Doors.Where(d => d.Side == side).OrderBy(d => d.At).ToList();
                var cuts = new SortedSet<float> { a0, a1 };
                foreach (Door d in doors) { cuts.Add(Mathf.Clamp(d.At - d.Width * 0.5f, a0, a1)); cuts.Add(Mathf.Clamp(d.At + d.Width * 0.5f, a0, a1)); }
                float wallLine = side == 'N' ? s.Z1 : side == 'S' ? s.Z0 : side == 'E' ? s.X1 : s.X0;
                var behind = new List<(float a, float b)>();
                foreach (RoomSpec o in all.Values)
                {
                    if (o.Id == id) continue;
                    bool touches = side == 'N' ? Mathf.Abs(o.Z0 - wallLine) < 0.01f : side == 'S' ? Mathf.Abs(o.Z1 - wallLine) < 0.01f : side == 'E' ? Mathf.Abs(o.X0 - wallLine) < 0.01f : Mathf.Abs(o.X1 - wallLine) < 0.01f;
                    if (!touches) continue;
                    float oa = alongX ? o.X0 : o.Z0, ob = alongX ? o.X1 : o.Z1;
                    if (ob <= a0 || oa >= a1) continue;
                    behind.Add((oa, ob));
                    cuts.Add(Mathf.Clamp(oa, a0, a1));
                    cuts.Add(Mathf.Clamp(ob, a0, a1));
                }
                float[] at = cuts.ToArray();
                for (int i = 0; i + 1 < at.Length; i++)
                {
                    float a = at[i], b = at[i + 1], mid = (a + b) * 0.5f, len = b - a;
                    if (len < 0.02f) continue;
                    Door gap = doors.FirstOrDefault(d => mid > d.At - d.Width * 0.5f && mid < d.At + d.Width * 0.5f);
                    string tag = $"{side}_{i:00}";
                    bool exterior = !behind.Any(p => mid > p.a && mid < p.b);
                    bool outside = look.GlassBox || (look.ClearOutside && exterior);
                    if (look.RailOutside && exterior && side != 'W')
                    {
                        // The landing faces the hall: no wall to see, a chrome rail (the wall box stays: she cannot fall).
                        Trim(surfaces, "Rail_Top_" + tag, At(mid, 1.05f, 0.05f), alongX ? new Vector3(len, 0.06f, 0.06f) : new Vector3(0.06f, 0.06f, len), chrome);
                        Trim(surfaces, "Rail_Mid_" + tag, At(mid, 0.55f, 0.05f), alongX ? new Vector3(len, 0.04f, 0.04f) : new Vector3(0.04f, 0.04f, len), chrome);
                        int stands = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                        for (int k = 0; k <= stands; k++) Trim(surfaces, $"Rail_Post_{tag}_{k}", At(a + len * k / stands, 0.53f, 0.05f), new Vector3(0.05f, 1.06f, 0.05f), chrome);
                        Trim(surfaces, "Kick_" + tag, At(mid, 0.06f, 0.05f), alongX ? new Vector3(len, 0.12f, 0.02f) : new Vector3(0.02f, 0.12f, len), chrome);
                        count++;
                        continue;
                    }
                    if (look.WindowOutside && exterior)
                    {
                        // The long lit window of the gallery over the hall (v3b): black panel under and over a band of glass.
                        Face(surfaces, "Face_Under_Window_" + tag, At(mid, 0.7f), rot, len, 1.4f, Surface(look.Wall, id), look.Wall);
                        Face(surfaces, "Window_" + tag, At(mid, 2.1f), rot, len, 1.4f, glass, null, shadows: false);
                        Face(surfaces, "Face_Over_Window_" + tag, At(mid, (2.8f + s.Height) * 0.5f), rot, len, s.Height - 2.8f, Surface(look.Wall, id), look.Wall);
                        Trim(surfaces, "Window_Sill_" + tag, At(mid, 1.4f, 0.04f), alongX ? new Vector3(len, 0.05f, 0.1f) : new Vector3(0.1f, 0.05f, len), chrome);
                        int mullions = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
                        for (int k = 0; k <= mullions; k++) Trim(surfaces, $"Mullion_{tag}_{k}", At(a + len * k / mullions, 2.1f, 0.02f), new Vector3(0.05f, 1.4f, 0.05f), chrome);
                        count += 3;
                        continue;
                    }
                    if (gap != null)
                    {
                        // Over the doorway (or a window: also under it).
                        float top = string.IsNullOrEmpty(gap.To) && string.IsNullOrEmpty(gap.Flag) && !gap.Fire ? DemoRoom.DoorHeight : gap.Height;
                        if (s.Height - top > 0.02f)
                        {
                            Face(surfaces, "Face_Over_" + tag, At(mid, (top + s.Height) * 0.5f), rot, len, s.Height - top, Surface(look.Wall, id), look.Wall);
                            count++;
                        }
                        if (string.IsNullOrEmpty(gap.To) && string.IsNullOrEmpty(gap.Flag) && !gap.Fire) // the yard window of W9: its sill
                        {
                            Face(surfaces, "Face_Under_" + tag, At(mid, 0.45f), rot, len, 0.9f, Surface(look.Wall, id), look.Wall);
                            count++;
                        }
                        continue;
                    }
                    if (outside)
                    {
                        // The clear wall of the box: glass in white steel frames, a white plinth and a head rail.
                        Face(surfaces, "Glass_" + tag, At(mid, s.Height * 0.5f), rot, len, s.Height, glass, null, shadows: false);
                        Trim(surfaces, "Plinth_" + tag, At(mid, 0.1f, 0.02f), alongX ? new Vector3(len, 0.2f, 0.06f) : new Vector3(0.06f, 0.2f, len), white);
                        Trim(surfaces, "Head_" + tag, At(mid, s.Height - 0.08f, 0.02f), alongX ? new Vector3(len, 0.16f, 0.06f) : new Vector3(0.06f, 0.16f, len), white);
                        int posts = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                        for (int k = 0; k <= posts; k++)
                        {
                            float p = a + len * k / posts;
                            Trim(surfaces, $"Post_{tag}_{k}", At(p, s.Height * 0.5f, 0.02f), new Vector3(0.05f, s.Height, 0.05f), white);
                        }
                        count++;
                        continue;
                    }
                    Material wallMaterial = id == "W14" ? Surface("painted_plaster", "W14", DayRoomColours[colour % DayRoomColours.Length], null, "colour" + (colour++ % DayRoomColours.Length)) : Surface(look.Wall, id, look.WallTint == Color.white ? (Color?)null : look.WallTint, id == "H9" ? 0.8f : (float?)null);
                    Face(surfaces, "Face_Wall_" + tag, At(mid, s.Height * 0.5f), rot, len, s.Height, wallMaterial, look.Wall);
                    Face(surfaces, "Skirting_" + tag, At(mid, 0.06f, 0.006f), rot, len, 0.12f, skirting, null, shadows: false);
                    if (look.Rails && len > 1f) Trim(surfaces, "Rail_" + tag, At(mid, 0.92f, 0.07f), alongX ? new Vector3(len - 0.2f, 0.06f, 0.05f) : new Vector3(0.05f, 0.06f, len - 0.2f), chrome);
                    count += 2;
                }
                // The casings of the doorways (once for the two rooms of a doorway): painted steel, chrome in the box.
                foreach (Door d in doors)
                {
                    Vector3 mouth = side == 'N' ? new Vector3(d.At, 0f, s.Z1) : side == 'S' ? new Vector3(d.At, 0f, s.Z0) : side == 'E' ? new Vector3(s.X1, 0f, d.At) : new Vector3(s.X0, 0f, d.At);
                    string key = $"{mouth.x:0.00}|{mouth.z:0.00}";
                    if (!casings.Add(key)) continue;
                    bool window = string.IsNullOrEmpty(d.To) && string.IsNullOrEmpty(d.Flag) && !d.Fire;
                    float top = window ? DemoRoom.DoorHeight : d.Height, bottom = window ? 0.9f : 0f;
                    Material m = id.StartsWith("H") && id != "H9" && id != "H6" && id != "H7" ? white : id.StartsWith("W") ? chrome : frame; // the ward: steel frames in chrome (P01, round 277)
                    Vector3 across = alongX ? Vector3.right : Vector3.forward;
                    Vector3 depth = alongX ? new Vector3(0f, 0f, DemoRoom.Wall + 0.06f) : new Vector3(DemoRoom.Wall + 0.06f, 0f, 0f);
                    Vector3 post = Abs(across * 0.08f) + Vector3.up * (top - bottom) + depth;
                    Trim(surfaces, $"Casing_{side}_{d.At:0.0}_L", mouth - across * (d.Width * 0.5f + 0.04f) + Vector3.up * (bottom + top) * 0.5f, post, m);
                    Trim(surfaces, $"Casing_{side}_{d.At:0.0}_R", mouth + across * (d.Width * 0.5f + 0.04f) + Vector3.up * (bottom + top) * 0.5f, post, m);
                    Trim(surfaces, $"Casing_{side}_{d.At:0.0}_Head", mouth + Vector3.up * (top + 0.04f), Abs(across * (d.Width + 0.16f)) + Vector3.up * 0.08f + depth, m);
                    if (window) Trim(surfaces, $"Casing_{side}_{d.At:0.0}_Sill", mouth + Vector3.up * (bottom - 0.03f), Abs(across * (d.Width + 0.16f)) + Vector3.up * 0.06f + depth, m);
                    count += 3;
                }
            }
            return count;
        }

        /// <summary>
        /// The floor of the glass box (round 277: "Hold rooms are fully glass, the ground and walls"): a clear pane she walks on
        /// (the floor box under it keeps the collider), a white steel grid every 1.5 m, the black hall below.
        /// </summary>
        private static void GlassFloor(GameObject surfaces, RoomSpec s, Material white)
        {
            Face(surfaces, "Glass_Floor", new Vector3((s.X0 + s.X1) * 0.5f, 0.003f, (s.Z0 + s.Z1) * 0.5f), Quaternion.LookRotation(Vector3.down, Vector3.forward), s.Width - DemoRoom.Wall, s.Depth - DemoRoom.Wall, FloorGlass(), null, shadows: false);
            int nx = Mathf.Max(1, Mathf.RoundToInt(s.Width / 1.5f)), nz = Mathf.Max(1, Mathf.RoundToInt(s.Depth / 1.5f));
            for (int i = 1; i < nx; i++) Trim(surfaces, $"Floor_Frame_X_{i}", new Vector3(s.X0 + s.Width * i / nx, 0.01f, (s.Z0 + s.Z1) * 0.5f), new Vector3(0.06f, 0.02f, s.Depth - DemoRoom.Wall), white);
            for (int j = 1; j < nz; j++) Trim(surfaces, $"Floor_Frame_Z_{j}", new Vector3((s.X0 + s.X1) * 0.5f, 0.01f, s.Z0 + s.Depth * j / nz), new Vector3(s.Width - DemoRoom.Wall, 0.02f, 0.06f), white);
            // The deep white beams of the box's floor frame, under it, seen from the hall.
            Trim(surfaces, "Floor_Beam_S", new Vector3((s.X0 + s.X1) * 0.5f, -0.15f, s.Z0), new Vector3(s.Width + DemoRoom.Wall, 0.3f, DemoRoom.Wall), white);
            Trim(surfaces, "Floor_Beam_N", new Vector3((s.X0 + s.X1) * 0.5f, -0.15f, s.Z1), new Vector3(s.Width + DemoRoom.Wall, 0.3f, DemoRoom.Wall), white);
            Trim(surfaces, "Floor_Beam_W", new Vector3(s.X0, -0.15f, (s.Z0 + s.Z1) * 0.5f), new Vector3(DemoRoom.Wall, 0.3f, s.Depth), white);
            Trim(surfaces, "Floor_Beam_E", new Vector3(s.X1, -0.15f, (s.Z0 + s.Z1) * 0.5f), new Vector3(DemoRoom.Wall, 0.3f, s.Depth), white);
        }

        private static Material FloorGlass()
        {
            string path = $"{LitFolder}/M_Act1_hold_floor_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Glass()); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(Glass());
            m.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.88f, 0.55f)); // milky glass: it catches the white light, the hall shows dimly through (H00 v3b "glows like a lantern")
            m.SetFloat("_Smoothness", 0.8f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The tube HT: its deck (shown by EXTEND, as in the greybox) in steel grating, a clear ribbed plastic shell over it, the ribs white.</summary>
        private static int Tube(DemoRoom r, RoomSpec s, GameObject surfaces)
        {
            Transform gate = r.Story.transform.Find("Gate_Tube");
            if (gate == null) return 0;
            Transform floor = gate.Find("Tube_Floor");
            if (floor != null)
            {
                floor.GetComponent<Renderer>().sharedMaterial = Surface("steel_grating", "HT", new Color(0.8f, 0.82f, 0.85f));
                floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (Transform c in r.Room.transform)
                if (c.name == "Ceiling" && c.GetComponent<Renderer>() != null) c.GetComponent<Renderer>().enabled = false; // the hall's dark over the tube
            Material sheet = Surface("plastic_sheeting");
            Material rib = Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");
            float cx = (s.X0 + s.X1) * 0.5f, cz = (s.Z0 + s.Z1) * 0.5f, len = s.X1 - s.X0, half = (s.Z1 - s.Z0) * 0.5f, h = s.Height - 0.08f; // over the cell cameras (2.75 m): they look from inside the tube
            GameObject shell = new GameObject("Tube_Shell");
            shell.transform.SetParent(gate, false);
            Face(shell, "Tube_Side_N", new Vector3(cx, h * 0.5f, cz + half), FaceS, len, h, sheet, "plastic_sheeting", shadows: false);
            Face(shell, "Tube_Side_S", new Vector3(cx, h * 0.5f, cz - half), FaceN, len, h, sheet, "plastic_sheeting", shadows: false);
            Face(shell, "Tube_Top", new Vector3(cx, h, cz), Quaternion.LookRotation(Vector3.up, Vector3.forward), len, half * 2f, sheet, "plastic_sheeting", shadows: false);
            for (float x = s.X0 + 0.4f; x < s.X1; x += 0.9f)
            {
                Trim(shell, $"Ring_{x:0.0}_N", new Vector3(x, h * 0.5f, cz + half - 0.02f), new Vector3(0.05f, h, 0.04f), rib);
                Trim(shell, $"Ring_{x:0.0}_S", new Vector3(x, h * 0.5f, cz - half + 0.02f), new Vector3(0.05f, h, 0.04f), rib);
                Trim(shell, $"Ring_{x:0.0}_T", new Vector3(x, h - 0.02f, cz), new Vector3(0.05f, 0.04f, half * 2f), rib);
            }
            foreach (Transform t in shell.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false; // it comes and goes with EXTEND
            // Three dim lamps along the tube's top, shown with it.
            for (int k = 0; k < 3; k++)
            {
                Light l = LookTestSetup.Spot(shell, $"Tube_Lamp_{k}", new Vector3(Mathf.Lerp(s.X0, s.X1, (k + 0.5f) / 3f), h - 0.1f, cz), Quaternion.Euler(90f, 0f, 0f), HoldWhite, 6f, 120f, 5f);
                l.lightmapBakeType = LightmapBakeType.Realtime; // it comes and goes: no bounce baked from it
                Medium(l);
            }
            return 3;
        }

        // ── The greybox things, lit ──────────────────────────────────

        /// <summary>
        /// The greybox things keep their colour, lit now (an unlit box in the light of the spots read as a hole). The ones that
        /// shine stay unlit: the lamps, the screens, the readers, the flames, the signs, the glass, the hall.
        /// </summary>
        private static int Relight(GameObject root)
        {
            string[] shine = { "alarm", "crt", "screen", "terminal", "reader", "lamp", "flame", "hall_", "glass", "pane", "mirror", "sign", "warning", "drain_line", "filter" };
            int count = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader == null || m.shader.name != ItemAssets.UnlitShaderName) continue;
                    string name = m.name.Replace("GB_Unlit_", "");
                    if (!name.StartsWith("demo_") || shine.Any(k => name.Contains(k))) continue;
                    if (m.GetFloat("_Surface") > 0.5f) continue; // a see-through pane
                    Color c = m.GetColor("_BaseColor");
                    mats[i] = Textured(name.Substring(5), c);
                    changed = true;
                    count++;
                }
                if (changed) r.sharedMaterials = mats;
            }
            return count;
        }

        /// <summary>
        /// Round 281 ("apply all of the props and textures"): no flat colour is left on a greybox thing. Each greybox colour
        /// becomes a T52 texture with that colour as its tint: steel and chrome things the brushed chrome, wood the walnut, the
        /// planters the cast concrete, the toys and the rest the painted steel (it reads as paint on any shape). One material for
        /// each colour, `Art/Rooms/Shared/M_Shared_<thing>_<colour>.mat`.
        /// </summary>
        private static Material Textured(string name, Color c)
        {
            string thing = name.Contains("chrome") || name.Contains("steel") || name.Contains("cable") || name.Contains("rib") ? "chrome"
                : name.Contains("wood") || name.Contains("desk") || name.Contains("pinboard") ? "wood_veneer"
                : name.Contains("planter") ? "panel_concrete"
                : name.Contains("mat") ? "foam_mats"
                : "painted_steel";
            Color tint = thing == "chrome" ? Color.Lerp(Color.white, c, 0.3f) : new Color(Mathf.Clamp01(c.r * 1.15f), Mathf.Clamp01(c.g * 1.15f), Mathf.Clamp01(c.b * 1.15f), 1f);
            return Surface(thing, "Shared", tint, null, ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant());
        }

        // ── Props ────────────────────────────────────────────────────

        /// <summary>The greybox prop types (the name before its last tags) that have a stock model, and the model.</summary>
        private static readonly Dictionary<string, string> Models = new Dictionary<string, string>
        {
            { "Bed", "hospital_bed" }, { "Treatment_Bed", "hospital_bed" }, { "Gurney", "gurney" },
            { "Small_Chair", "school_chair" }, { "Spare_Small_Chair", "school_chair" }, { "Chair", "office_chair" }, { "Empty_Chair", "office_chair" },
            { "Filing", "file_cabinet" }, { "Kettle", "kettle" }, { "Fridge", "fridge" }, { "Bin", "office_bin" },
            { "Shelf", "steel_shelves" }, { "Shelves", "steel_shelves" }, { "Linen_Shelf", "steel_shelves" }, { "Rack", "steel_shelves" },
            { "Whiteboard", "whiteboard" }, { "Monitor_Cart", "medical_cart" }, { "Dressing_Cart", "medical_cart" }, { "Cart", "medical_cart" },
            { "Supply_Cart", "medical_cart" }, { "Laundry_Cart", "medical_cart" }, { "Steel_Tray", "medical_cart" },
            { "Drug_Cabinet", "drug_cabinet" }, { "Privacy_Screen", "privacy_screen" }, { "Camera_Tripod", "camera_tripod" }, { "Padded_Dummy", "padded_dummy" },
            { "Radio", "radio" }, { "Wall_Phone", "wall_phone" }, { "Printer", "floor_copier" }, { "Surgery_Table", "exam_table" },
            { "Gown_Rack", "clothes_rack" }, { "Scrub_Sink", "sink" }, { "Shower", "shower_head" }, { "Box_C", "archive_boxes" },
            // Round 281: every box that has a model takes it (the shape out of proportion stretches to the box: Bruno annotates).
            { "Desk", "office_desk" }, { "Desk_A", "office_desk" }, { "Desk_B", "office_desk" }, { "Terminal_Desk", "office_desk" },
            { "Locker", "lockers" }, { "Sink", "sink" }, { "Cot", "mattress" }, { "Monitor_Wall", "monitor" }, { "Counter_Monitors", "monitor" },
            { "Booth_Monitors", "monitor" }, { "Table", "restaurant_table" }, { "Low_Table", "restaurant_table" }, { "TV_Table", "restaurant_table" },
            { "Pinboard", "corkboard" }, { "Box", "archive_boxes" }, { "Box_A", "plastic_crate" }, { "Box_B", "plastic_crate" }, { "Key_Cabinet", "drug_cabinet" },
            { "Dummy_Rack", "steel_shelves" }, { "Kettle_Shelf", "steel_shelves" }, { "Booth_Console", "prep_table" }, { "Tube_Console", "server_rack" },
            { "Console_Row", "prep_table" }, { "Counter", "prep_table" }, { "Drain_Cart", "iv_stand" }, { "Supply", "medical_cart" },
        };

        /// <summary>A bench by its height: a seat (waiting seats) or a work bench (a prep table).</summary>
        private static string ModelFor(string name, Vector3 size)
        {
            if (name == "Bench" || name.StartsWith("Bench_")) return size.y > 0.7f ? "prep_table" : "waiting_seats";
            for (string type = name; ; type = type.Substring(0, type.LastIndexOf('_')))
            {
                if (Models.TryGetValue(type, out string thing)) return thing;
                if (type.LastIndexOf('_') <= 0) return null;
            }
        }

        private static int Props(DemoRoom r, string id, Dictionary<string, List<string>> missing)
        {
            int count = 0;
            foreach (Transform t in r.Props.transform.Cast<Transform>().ToList())
            {
                if (t.name.EndsWith("_Model")) continue;
                GlorifiedBody.Destruction.Breakable breakable = t.GetComponent<GlorifiedBody.Destruction.Breakable>();
                Transform body = breakable != null ? t.Find("Intact/Body") : t;
                Renderer box = body != null ? body.GetComponent<Renderer>() : null;
                MeshFilter filter = body != null ? body.GetComponent<MeshFilter>() : null;
                if (box == null || filter == null || filter.sharedMesh == null || filter.sharedMesh.name != "Cube") continue;
                Vector3 size = body.lossyScale;
                if (Quaternion.Angle(body.rotation, Quaternion.identity) > 0.5f) continue;
                string thing = id == "W9" && t.name == "Counter" ? null : ModelFor(t.name, size); // the W9 counter is clad in tile (Act1Details)
                if (thing == null)
                {
                    if (size.y > 0.3f && size.x * size.z > 0.04f) Add(missing, id, Type(t.name));
                    continue;
                }
                GameObject model = Place(thing, body, box.bounds, r, breakable != null ? t.Find("Intact") : r.Props.transform, t.name + "_Model");
                if (model == null) { Add(missing, id, Type(t.name) + " (" + thing + " does not fit)"); continue; }
                box.enabled = false; // the box keeps its collider and its part: the model shows
                count++;
            }
            return count;
        }

        private static string Type(string name)
        {
            int i = name.LastIndexOf('_');
            return i > 0 && (char.IsDigit(name[i + 1]) || name.Length - i <= 2) ? name.Substring(0, i) : name;
        }

        private static void Add(Dictionary<string, List<string>> map, string id, string what)
        {
            if (!map.TryGetValue(id, out List<string> list)) map[id] = list = new List<string>();
            list.Add(what);
        }

        /// <summary>
        /// The stock model at a box: its long side along the box's long side, its front (+z) away from the nearest wall, one scale
        /// that fits the box (the model's proportions stay). A model much out of the box's proportions is refused (null).
        /// </summary>
        private static GameObject Place(string thing, Transform body, Bounds box, DemoRoom r, Transform parent, string name)
        {
            string path = $"{PropsFolder}/{thing}/PF_Shared_{thing}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = name;
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) { Object.DestroyImmediate(model); return null; }
            Bounds mb = rends[0].bounds;
            foreach (Renderer rr in rends) mb.Encapsulate(rr.bounds);
            // The turn: the model's long side along the box's long side; of the two turns that do it, the one whose front (+z) looks
            // away from the nearest wall (or to the room's middle).
            RoomSpec s = r.Spec;
            Vector3 c = box.center;
            float dN = s.Z1 - c.z, dS = c.z - s.Z0, dE = s.X1 - c.x, dW = c.x - s.X0;
            float nearest = Mathf.Min(dN, dS, dE, dW);
            Vector3 away = nearest == dN ? Vector3.back : nearest == dS ? Vector3.forward : nearest == dE ? Vector3.left : Vector3.right;
            Vector3 toMiddle = new Vector3((s.X0 + s.X1) * 0.5f - c.x, 0f, (s.Z0 + s.Z1) * 0.5f - c.z).normalized;
            bool boxLongX = box.size.x >= box.size.z, modelLongX = mb.size.x >= mb.size.z;
            float[] turns = boxLongX == modelLongX ? new[] { 0f, 180f } : new[] { 90f, -90f };
            float Score(float y) { Vector3 f = Quaternion.Euler(0f, y, 0f) * Vector3.forward; return Vector3.Dot(f, away) * 2f + Vector3.Dot(f, toMiddle); }
            float yaw = Score(turns[0]) >= Score(turns[1]) ? turns[0] : turns[1];
            Vector3 msize = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f ? new Vector3(mb.size.z, mb.size.y, mb.size.x) : mb.size;
            // A long box of shelves or seats takes a row of models.
            int copies = 1;
            float longBox = Mathf.Max(box.size.x, box.size.z), longModel = boxLongX ? msize.x : msize.z;
            if ((thing == "steel_shelves" || thing == "waiting_seats" || thing == "monitor" || thing == "lockers") && longBox / longModel > 1.5f) copies = Mathf.RoundToInt(longBox / longModel);
            // One scale that fits the box; a thin box (a screen, a board on a wall) fits by its height and its long side only.
            var ratios = new List<float> { box.size.y / msize.y };
            if (box.size.x >= 0.15f) ratios.Add(box.size.x / (msize.x * (boxLongX ? copies : 1)));
            if (box.size.z >= 0.15f) ratios.Add(box.size.z / (msize.z * (boxLongX ? 1 : copies)));
            float scale = ratios.Min(), largest = ratios.Max(), sy = ratios[0];
            bool stretch = largest / scale > 2.2f; // out of proportion: one scale would look tiny, so it stretches to the box (round 281)
            scale = Mathf.Min(scale * 1.08f, sy * 1.05f); // a little over the box in plan reads better than a gap; never over its height
            model.transform.SetParent(parent, true);
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            model.transform.localScale = Vector3.one * scale / Mathf.Max(0.0001f, parent.lossyScale.x);
            if (stretch)
            {
                // Each axis to the box (in the model's own axes after its turn).
                bool swapped = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;
                float kx = box.size.x / Mathf.Max(0.01f, msize.x), ky = box.size.y / Mathf.Max(0.01f, msize.y), kz = box.size.z / Mathf.Max(0.01f, msize.z);
                if (box.size.x < 0.15f) kx = Mathf.Min(ky, kz);
                if (box.size.z < 0.15f) kz = Mathf.Min(ky, kx);
                Vector3 local = swapped ? new Vector3(kz, ky, kx) : new Vector3(kx, ky, kz);
                if (copies > 1) local = Vector3.one * Mathf.Min(ky, swapped ? kz : kx);
                model.transform.localScale = local / Mathf.Max(0.0001f, parent.lossyScale.x);
            }
            // The foot on the box's foot, the middle on the box's middle.
            rends = model.GetComponentsInChildren<Renderer>(true);
            Bounds nb = rends[0].bounds;
            foreach (Renderer rr in rends) nb.Encapsulate(rr.bounds);
            model.transform.position += new Vector3(box.center.x - nb.center.x, box.min.y - nb.min.y, box.center.z - nb.center.z);
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false; // the box stays the thing of the game
            foreach (Renderer rr in rends) rr.shadowCastingMode = ShadowCastingMode.On;
            if (copies > 1)
            {
                Vector3 along = boxLongX ? Vector3.right : Vector3.forward;
                float step = longBox / copies;
                Vector3 first = model.transform.position - along * step * (copies - 1) * 0.5f;
                model.transform.position = first;
                for (int k = 1; k < copies; k++)
                {
                    var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    copy.name = name + "_" + k;
                    copy.transform.SetParent(parent, false);
                    copy.transform.SetPositionAndRotation(first + along * step * k, model.transform.rotation);
                    copy.transform.localScale = model.transform.localScale;
                    foreach (Collider col in copy.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                }
            }
            return model;
        }

        // ── Light ────────────────────────────────────────────────────

        /// <summary>A grid of ceiling lights: a hard spot down under a light panel in the ceiling, every Spacing metres.</summary>
        private static int Lights(DemoRoom r, RoomSpec s, Look look)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            if (s.Id == "HT") return 0; // the tube is lit by the box and the landing
            int nx = Mathf.Max(1, Mathf.RoundToInt(s.Width / look.Spacing)), nz = Mathf.Max(1, Mathf.RoundToInt(s.Depth / look.Spacing));
            Material panel = Emissive("light_panel_" + ColorUtility.ToHtmlStringRGB(look.Light), look.Light, 2.2f);
            int count = 0;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = s.X0 + s.Width * (i + 0.5f) / nx, z = s.Z0 + s.Depth * (j + 0.5f) / nz;
                    if (s.Id == "W14") continue; // the slots of the day room light it (DayRoom)
                    // A breakable lamp (round 282, BreakableAssets.Lamp): a square panel in the grid (W02, W09, P01), the hard spot under
                    // it and its fake bounce; a break puts all three out.
                    GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, $"Lamp_{s.Id}_{i}_{j}", new Vector3(x, s.Height, z),
                        look.Light, look.Intensity, 112f, s.Height + 4f, null, new Vector3(0.9f, 0.025f, 0.9f), panel, null);
                    Medium(lamp.Lamp);
                    count++;
                }
            return count;
        }

        /// <summary>The 4096 atlas holds 64 spots at the medium tier (512): a room of 18 spots fits (round 276).</summary>
        private static void Medium(Light l)
        {
            UniversalAdditionalLightData data = l.GetUniversalAdditionalLightData();
            var so = new SerializedObject(data);
            so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>W9 (round 84, CANON round 88): a purple and an electric blue fill, low, no shadow: the tint lives in the shadows and the reflections.</summary>
        private static int W9Tint(DemoRoom r, RoomSpec s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            int n = 0;
            foreach ((string name, Color c, float fx) in new[] { ("Fill_Purple", new Color(0.55f, 0.32f, 1f), 0.25f), ("Fill_Blue", new Color(0.22f, 0.5f, 1f), 0.75f) })
            {
                // Baked only, little direct light and a strong bounce: no purple pool, no purple highlight; the colour lives in the
                // lightmap's dark parts and in the room's reflection probe (round 84: "in the reflections and the shadows only").
                Light l = LookTestSetup.Point(root, name, new Vector3(s.X0 + s.Width * fx, 0.6f, (s.Z0 + s.Z1) * 0.5f), c, 0.35f, Mathf.Max(s.Width, s.Depth));
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.bounceIntensity = 6f;
                n++;
            }
            return n;
        }

        /// <summary>
        /// W14 (rounds 94, 95, concept W14_day_room_v3_1): fanned concrete beams across the ceiling, down the long walls as ribs
        /// between the colour panels, and the light slots between the beams.
        /// </summary>
        private static void DayRoom(DemoRoom r, RoomSpec s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Room, "[Beams]");
            GameObject lights = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            Material concrete = Surface("board_concrete");
            Material slot = Emissive("light_slot", new Color(1f, 0.96f, 0.88f), 3f);
            int beams = Mathf.Max(4, Mathf.RoundToInt(s.Width / 2.2f));
            float fan = 14f;
            for (int i = 0; i < beams; i++)
            {
                float t = (i + 0.5f) / beams, x = s.X0 + s.Width * t, yaw = Mathf.Lerp(-fan, fan, t);
                GameObject beam = Trim(root, $"Beam_{i}", new Vector3(x, s.Height - 0.11f, (s.Z0 + s.Z1) * 0.5f), new Vector3(0.45f, 0.22f, s.Depth - 0.4f), concrete); // over the cell cameras (2.75 m)
                beam.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                foreach (float z in new[] { s.Z0 + 0.325f, s.Z1 - 0.325f })
                {
                    float dx = Mathf.Tan(yaw * Mathf.Deg2Rad) * (z - (s.Z0 + s.Z1) * 0.5f);
                    char side = z < s.Z0 + 1f ? 'S' : 'N';
                    if (s.Doors.Any(d => d.Side == side && Mathf.Abs(x + dx - d.At) < d.Width * 0.5f + 0.4f)) continue; // never in a doorway
                    // The ribs lean in as they rise (W14 v3: the beams lean in and fan across the ceiling).
                    GameObject rib = Trim(root, $"Rib_{i}_{side}", new Vector3(x + dx, s.Height * 0.5f, z), new Vector3(0.45f, s.Height, 0.35f), concrete);
                    rib.transform.rotation = Quaternion.Euler(side == 'S' ? 7f : -7f, 0f, 0f);
                }
                if (i + 1 < beams)
                {
                    float sx = s.X0 + s.Width * (i + 1f) / beams, syaw = Mathf.Lerp(-fan, fan, (i + 1f) / beams);
                    // The light slot between two beams: two breakable strip lamps (round 282), turned with the fan.
                    float half = (s.Depth - 1.2f) * 0.5f;
                    foreach (float f in new[] { 0.3f, 0.7f })
                    {
                        float dz = Mathf.Lerp(s.Z0, s.Z1, f) - (s.Z0 + s.Z1) * 0.5f;
                        Vector3 at = new Vector3(sx + Mathf.Tan(syaw * Mathf.Deg2Rad) * dz, s.Height, (s.Z0 + s.Z1) * 0.5f + dz);
                        GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(lights, $"Slot_Lamp_{i}_{f:0.0}", at, Warm, 16f, 100f, s.Height + 4f,
                            null, new Vector3(0.3f, 0.025f, half - 0.1f), slot, null);
                        lamp.transform.rotation = Quaternion.Euler(0f, syaw, 0f);
                        Medium(lamp.Lamp);
                    }
                }
            }
            // The look of the room (round 95): beanbags, greenery in planters.
            GameObject props = r.Props;
            var spots = new[] { ("beanbag/PF_Shared_beanbag_a", 0.18f, 0.25f), ("beanbag/PF_Shared_beanbag_b", 0.3f, 0.2f), ("beanbag/PF_Shared_beanbag_a", 0.82f, 0.3f),
                ("fern/PF_Shared_fern_b", 0.06f, 0.88f), ("fern/PF_Shared_fern_c", 0.94f, 0.88f), ("fern/PF_Shared_fern_a", 0.5f, 0.92f) };
            int n = 0;
            foreach ((string prefab, float fx, float fz) in spots)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsFolder}/{prefab}.prefab");
                if (asset == null) continue;
                Vector3 at = new Vector3(Mathf.Lerp(s.X0 + 0.8f, s.X1 - 0.8f, fx), 0f, Mathf.Lerp(s.Z0 + 0.8f, s.Z1 - 0.8f, fz));
                if (Physics.CheckBox(at + Vector3.up * 0.5f, new Vector3(0.5f, 0.45f, 0.5f), Quaternion.identity, 1 << LayerMask.NameToLayer("Default"), QueryTriggerInteraction.Ignore)) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                model.name = "Look_" + Path.GetFileName(prefab) + "_" + n++;
                model.transform.SetParent(props.transform, true);
                model.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, n * 47f, 0f));
                foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false; // the look only: the NavMesh and the cameras stay as built
            }
        }

        /// <summary>The stair S1: no concept, the ward zone (P01): black tile on its two long walls.</summary>
        private static void StairWalls(Room stair)
        {
            GameObject root = MenuLoopSetup.EnsureChild(stair.transform.Find("[Room]").gameObject, "[Surfaces]");
            Vector4 rc = stair.rect;
            float h = 3f + 4f, y = (3f - 4f) * 0.5f, len = rc.w - rc.y, z = (rc.y + rc.w) * 0.5f;
            Material tile = Surface("tile_black");
            Face(root, "Face_Wall_W", new Vector3(rc.x + 0.152f, y, z), FaceW, len, h, tile, "tile_black");
            Face(root, "Face_Wall_E", new Vector3(rc.z - 0.152f, y, z), FaceE, len, h, tile, "tile_black");
            foreach (Renderer r in stair.transform.Find("[Room]").GetComponentsInChildren<Renderer>(true))
                if (r.name == "Wall_W" || r.name == "Wall_E") r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        private static int StairLights(Room stair)
        {
            GameObject root = MenuLoopSetup.EnsureChild(stair.gameObject, "[Lights]");
            Vector4 rc = stair.rect;
            float x = (rc.x + rc.z) * 0.5f;
            Material white = Emissive("light_panel_stair", new Color(0.9f, 0.95f, 1f), 2.2f);
            GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, "Lamp_S1_Top", new Vector3(x, 3f, rc.w - 1.5f), new Color(0.9f, 0.95f, 1f), 8f, 110f, 8f, null, new Vector3(0.9f, 0.025f, 0.9f), white, null);
            GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, "Lamp_S1_Foot", new Vector3(x, -1.0f, rc.y + 1.5f), new Color(0.9f, 0.95f, 1f), 8f, 110f, 8f, null, new Vector3(0.9f, 0.025f, 0.9f), white, null);
            // The ward's electric purple and blue (round 278) wash the two long walls.
            Act1Details.Washer(root, "Wash_S1_W", new Vector3(x + 1f, 2.75f, (rc.y + rc.w) * 0.5f), Quaternion.LookRotation(new Vector3(-1f, -1.2f, 0f)), new Color(0.62f, 0.22f, 1f), 7f, 12f);
            Act1Details.Washer(root, "Wash_S1_E", new Vector3(x - 1f, 0.35f, rc.y + 3f), Quaternion.LookRotation(new Vector3(1f, -0.6f, 0f)), new Color(0.12f, 0.45f, 1f), 7f, 12f);
            return 4;
        }

        /// <summary>Light probes over the floor (2.5 m apart, at 0.5, 1.4 and 2.4 m): they light the figures and the props in the bounce.</summary>
        private static void Probes(DemoRoom r, RoomSpec s)
        {
            if (s.Id == "HT") return;
            GameObject obj = MenuLoopSetup.EnsureChild(r.Root, "[Probes]");
            LightProbeGroup group = MenuLoopSetup.EnsureComponent<LightProbeGroup>(obj);
            var points = new List<Vector3>();
            int nx = Mathf.Max(2, Mathf.CeilToInt(s.Width / 2.5f) + 1), nz = Mathf.Max(2, Mathf.CeilToInt(s.Depth / 2.5f) + 1);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    foreach (float y in new[] { 0.5f, 1.4f, 2.4f })
                        points.Add(new Vector3(Mathf.Lerp(s.X0 + 0.4f, s.X1 - 0.4f, i / (nx - 1f)), Mathf.Min(y, s.Height - 0.3f), Mathf.Lerp(s.Z0 + 0.4f, s.Z1 - 0.4f, j / (nz - 1f))));
            group.probePositions = points.ToArray();
        }

        /// <summary>A baked reflection probe over the room, box projected: the glossy tile and the glass reflect the room's own light panels.</summary>
        private static void Reflection(DemoRoom r, RoomSpec s)
        {
            GameObject obj = MenuLoopSetup.EnsureChild(r.Root, "[Reflection]");
            obj.transform.position = new Vector3((s.X0 + s.X1) * 0.5f, s.Height * 0.5f, (s.Z0 + s.Z1) * 0.5f);
            ReflectionProbe probe = MenuLoopSetup.EnsureComponent<ReflectionProbe>(obj);
            probe.mode = ReflectionProbeMode.Baked;
            probe.boxProjection = true;
            probe.size = new Vector3(s.Width, s.Height + 0.2f, Mathf.Max(s.Depth, 2.4f));
            probe.resolution = 128;
            probe.importance = 1;
            probe.blendDistance = 0.5f;
        }

        /// <summary>The hall of the Hold: matte black panels, unlit by the box's own light (the cull draws it with the tube).</summary>
        private static void Hall(GameObject world, Dictionary<string, RoomSpec> s)
        {
            Transform hall = world.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "[Hall]");
            if (hall == null) return;
            Material black = Surface("black_panel", "HT", new Color(0.18f, 0.18f, 0.2f), null, "hall");
            foreach (Renderer r in hall.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Hall_")) r.sharedMaterial = black;
                else if (r.name.StartsWith("Cable_")) r.sharedMaterial = Surface("chrome");
        }
    }
}
#endif
