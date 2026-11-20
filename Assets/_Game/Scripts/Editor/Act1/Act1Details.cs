#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The details the concepts and their notes ask for (round 277: "are you not looking at the concept arts? you should! the
    /// greybox is placeholder, not final shape!"; "look at the notes, too!"). Built over the room after the shell (Act1Art),
    /// visual only: no collider, so the gameplay of the greybox stays. A greybox piece that a detail replaces stops drawing
    /// (its collider and its part in the game stay).
    ///   The Hold (H00 v3b and its faults, v1/v3 for the tube and the collar): the clear ribbed round tube, folded short in a
    ///   collar on the landing that faces the box until EXTEND; the round steel door in the END wall of the airlock; the Font
    ///   of H4 (H04): a chrome ring on a column with SIX jointed arms (a surgical drill, not a power drill), red LED readouts;
    ///   the restraint of H1 (H01): the drain line at neck height, the cage over the head.
    ///   The ward (W02 to W14, P01): the induction machine of W8, the halos of wire over the W11 chairs, the W9 counter in
    ///   black tile, the W4 stalls with shower chairs and the basins under the mirror, the W7 line and dummies, the W3
    ///   cabinet and camera, the purple and blue of W09 v4b in the bounce of every ward room.
    /// </summary>
    public static class Act1Details
    {
        public const string MeshFolder = "Assets/_Game/Art/Rooms/Act1_Greybox";

        public static void Build(Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> s)
        {
            Directory.CreateDirectory(MeshFolder);
            if (rooms.ContainsKey("HT")) Tube(rooms["HT"], rooms["H6"], rooms["H5"], s);
            if (rooms.ContainsKey("H4")) Font(rooms["H4"], s["H4"]);
            if (rooms.ContainsKey("H1")) Restraint(rooms["H1"]);
            if (rooms.ContainsKey("H5"))
                foreach (Light l in rooms["H5"].Story.GetComponentsInChildren<Light>(true))
                    if (l.name == "Lockdown_Light") { l.intensity = 0.7f; l.range = 4.5f; } // the lockdown lamp (the beat) stays, lower: it filled the white ceiling red
            if (rooms.ContainsKey("H6")) TubeConsole(rooms["H6"]);
            if (rooms.ContainsKey("W15")) Kitchen(rooms["W15"]);
            if (rooms.ContainsKey("H8")) SaveRoomCot(rooms["H8"]);
            if (rooms.ContainsKey("H9")) Office(rooms["H9"], s["H9"]);
            if (rooms.ContainsKey("H7")) ControlWindow(rooms["H7"], s["H7"]);
            if (rooms.ContainsKey("W16")) ColdRoom(rooms["W16"], s["W16"], rooms.TryGetValue("W11", out DemoRoom w11) ? w11 : null);
            ReadyModels(rooms);
            Signs(rooms, s);
            Logs(rooms, s);
            if (rooms.ContainsKey("W8")) Induction(rooms["W8"]);
            if (rooms.ContainsKey("W11")) Halos(rooms["W11"]);
            if (rooms.ContainsKey("W9")) TiledCounter(rooms["W9"]);
            if (rooms.ContainsKey("W4")) Showers(rooms["W4"], s["W4"]);
            if (rooms.ContainsKey("W7")) Gym(rooms["W7"], s["W7"]);
            if (rooms.ContainsKey("W3")) PatientRoom(rooms["W3"], s["W3"]);
            if (rooms.ContainsKey("W14")) DayRoomCode(rooms["W14"]);
            Sounds(rooms);
            // Round 278 gave every ward room strong electric blue and purple washers. Round 290 (CANON: "do not light it as a horror-movie
            // hospital"; each room its own look): only the nurses' station W9 (its concept, CANON round 88) and the two corridors keep them,
            // softer. The other rooms have their own white light (Act1Art.LookOf).
            foreach (KeyValuePair<string, DemoRoom> pair in rooms)
                if (pair.Key == "W9" || pair.Key == "W2" || pair.Key == "W5") WardTint(pair.Value, s[pair.Key]);
        }

        // ── Materials and pieces ─────────────────────────────────────

        private static Material Chrome => Act1Art.Surface("chrome");
        private static Material White => Act1Art.Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");

        private static Material Lit(string name, Color c, float smooth = 0.4f, float metal = 0f)
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Glow(string name, Color c, float strength)
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", Color.black);
            m.SetColor("_EmissionColor", c * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject Piece(GameObject parent, string name, PrimitiveType type, Vector3 at, Vector3 scale, Quaternion turn, Material m)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent.transform, false);
            obj.transform.SetPositionAndRotation(at, turn);
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = m;
            return obj;
        }

        /// <summary>A rod from a to b (a scaled cylinder).</summary>
        private static GameObject Rod(GameObject parent, string name, Vector3 a, Vector3 b, float thick, Material m) =>
            Piece(parent, name, PrimitiveType.Cylinder, (a + b) * 0.5f, new Vector3(thick, (b - a).magnitude * 0.5f, thick), Quaternion.FromToRotation(Vector3.up, b - a), m);

        private static GameObject MeshPiece(GameObject parent, string name, Mesh mesh, Vector3 at, Quaternion turn, Vector3 scale, Material m)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            obj.transform.SetPositionAndRotation(at, turn);
            obj.transform.localScale = scale;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = m;
            return obj;
        }

        /// <summary>Hides a greybox piece by name under the root (the collider stays: the game keeps it).</summary>
        private static void Hide(GameObject root, params string[] names)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (names.Any(n => r.name == n || r.name.StartsWith(n))) r.enabled = false;
        }

        /// <summary>An open tube along +z, radius 1, length 1 (from z 0 to 1), its faces both ways (the material draws both sides).</summary>
        private static Mesh TubeMesh()
        {
            string path = $"{MeshFolder}/SM_Act1_tube_open.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = "SM_Act1_tube_open" };
            const int n = 32;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f)); uv.Add(new Vector2(i / (float)n, 0f));
                v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 1f)); uv.Add(new Vector2(i / (float)n, 1f));
            }
            for (int i = 0; i < n; i++) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>A ring in the xy plane, the major radius 1, the given minor radius (a rib of the tube, a halo, the Font's ring).</summary>
        private static Mesh TorusMesh(float minor)
        {
            string path = $"{MeshFolder}/SM_Act1_torus_{Mathf.RoundToInt(minor * 1000)}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            const int n = 40, m = 8;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= m; j++)
                {
                    float a = i * Mathf.PI * 2f / n, b = j * Mathf.PI * 2f / m;
                    Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v.Add(c * (1f + minor * Mathf.Cos(b)) + Vector3.forward * minor * Mathf.Sin(b));
                }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                {
                    int k = i * (m + 1) + j, k2 = (i + 1) * (m + 1) + j;
                    t.AddRange(new[] { k, k2, k + 1, k + 1, k2, k2 + 1 });
                }
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// A bellows along +z from 0 to length (radius 1): bays of the given length, each one swells out by swell between its two
        /// ends (the rings), with fine creases round it, as the clear plastic tube of X-Men 2 (round 290). Its faces draw both sides.
        /// </summary>
        private static Mesh Bellows(float length, float bay, float swell)
        {
            string path = $"{MeshFolder}/SM_Act1_bellows_{Mathf.RoundToInt(length * 100)}_{Mathf.RoundToInt(bay * 100)}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            const int around = 48;
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / bay)), per = 8, rows = bays * per;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= rows; j++)
            {
                float z = length * j / rows, f = (j % per) / (float)per;
                float r = 1f + swell * Mathf.Sin(Mathf.PI * f);
                for (int i = 0; i <= around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    float crease = 1f + 0.012f * Mathf.Sin(a * 9f + j * 1.7f) * Mathf.Sin(Mathf.PI * f); // the film creases between the rings
                    v.Add(new Vector3(Mathf.Cos(a) * r * crease, Mathf.Sin(a) * r * crease, z));
                    uv.Add(new Vector2(i / (float)around * 4f, z / 1.5f));
                }
            }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < around; i++)
                {
                    int k = j * (around + 1) + i, k2 = k + around + 1;
                    t.AddRange(new[] { k, k2, k + 1, k + 1, k2, k2 + 1 });
                }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Material Plastic()
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_tube_plastic.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            // Round 290 ("a true plastic material"): clear film with a cold blue cast, premultiplied (the highlights stay at a low alpha),
            // the creases of the T52 plastic sheet as its normal map, both sides drawn.
            m.SetColor("_BaseColor", new Color(0.7f, 0.85f, 0.95f, 0.1f));
            m.SetFloat("_Smoothness", 0.92f);
            var creases = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Shared/Surfaces/T_Shared_plastic_sheeting_Normal.png");
            if (creases != null) { m.SetTexture("_BumpMap", creases); m.SetFloat("_BumpScale", 0.35f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── The Hold ─────────────────────────────────────────────────

        /// <summary>
        /// The tube (round 277, reference hold_suspended_glass_cell_tube, H00 v1 and v3): clear plastic, round, ribbed, its deck
        /// inside. Out (EXTEND): from the collar on the landing to the airlock. In (the start): folded short in the collar, which
        /// faces the box across the black gap. The round steel door frames the end wall of the airlock (the v3b fault).
        /// </summary>
        private static void Tube(DemoRoom ht, DemoRoom h6, DemoRoom h5, Dictionary<string, RoomSpec> s)
        {
            RoomSpec t = s["HT"];
            Transform gate = ht.Story.transform.Find("Gate_Tube");
            if (gate == null) return;
            Transform old = gate.Find("Tube_Shell");
            if (old != null) Object.DestroyImmediate(old.gameObject); // the flat shell of the first pass
            Hide(gate.gameObject, "Rib_");
            float cz = (t.Z0 + t.Z1) * 0.5f, radius = 1.4f, y = 1.3f, len = t.X1 - t.X0;
            Material plastic = Plastic(), rib = Glow("tube_rib", new Color(0.8f, 0.9f, 1f), 0.6f), steel = Chrome; // the ribs read lit in the dark hall
            Mesh tube = TubeMesh(), ring = TorusMesh(0.03f), collar = TorusMesh(0.12f);
            var shell = new GameObject("Tube_Round");
            shell.transform.SetParent(gate, false);
            // Round 290 (Bruno: "the tube gets a true plastic material and a true model"; hold_xmen2_cell_over_void, hold_suspended_glass_cell_tube):
            // a bellows of clear plastic, each 0.9 m bay swelling out between two white rings, with fine creases.
            const float bay = 0.9f;
            MeshPiece(shell, "Tube_Skin", Bellows(len, bay, 0.07f), new Vector3(t.X0, y, cz), Quaternion.LookRotation(Vector3.right), new Vector3(radius, radius, 1f), plastic)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; // clear plastic: the gap lamps light her through it (round 286)
            int bays = Mathf.Max(1, Mathf.RoundToInt(len / bay));
            for (int k = 0; k <= bays; k++)
            {
                float x = t.X0 + len * k / bays;
                MeshPiece(shell, $"Rib_Ring_{x:0.00}", ring, new Vector3(x, y, cz), Quaternion.LookRotation(Vector3.right), Vector3.one * radius, rib);
            }
            // Four lamps in its crown, shown with it (no bounce baked: it comes and goes). Round 286: stronger, she shows in the tube.
            for (int k = 0; k < 4; k++)
            {
                // A breakable lamp in the tube's crown (round 282), shown with the tube.
                GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(shell, $"Tube_Lamp_{k}", new Vector3(Mathf.Lerp(t.X0, t.X1, (k + 0.5f) / 4f), y + radius - 0.05f, cz),
                    new Color(0.84f, 0.92f, 1f), 10f, 130f, 6.5f, null, new Vector3(0.5f, 0.025f, 0.25f), Glow("tube_lamp", new Color(0.84f, 0.92f, 1f), 2.2f), null);
                Medium(lamp.Lamp);
            }
            GapLamps(ht, t, cz);
            foreach (Transform c in shell.GetComponentsInChildren<Transform>(true)) c.gameObject.isStatic = false;
            // The collar on the landing, facing the box, and the tube folded in it until EXTEND.
            GameObject collarRoot = MenuLoopSetup.EnsureChild(h6.Room, "[Collar]");
            MeshPiece(collarRoot, "Collar_Ring", collar, new Vector3(t.X0 + 0.15f, y, cz), Quaternion.LookRotation(Vector3.right), Vector3.one * (radius + 0.1f), steel);
            MeshPiece(collarRoot, "Collar_Sleeve", tube, new Vector3(t.X0 - 0.2f, y, cz), Quaternion.LookRotation(Vector3.right), new Vector3(radius + 0.15f, radius + 0.15f, 0.6f), steel);
            GameObject folded = MenuLoopSetup.EnsureChild(ht.Story, "Gate_Tube_Folded");
            var fold = MenuLoopSetup.EnsureComponent<GlorifiedBody.Story.FlagGate>(folded);
            fold.flag = DemoHold.TubeOut;
            fold.showWhenRaised = false;
            MeshPiece(folded, "Folded_Skin", Bellows(1.1f, 0.08f, 0.1f), new Vector3(t.X0, y, cz), Quaternion.LookRotation(Vector3.right), new Vector3(radius, radius, 1f), plastic);
            for (float x = t.X0 + 0.08f; x < t.X0 + 1.1f; x += 0.08f)
                MeshPiece(folded, $"Folded_Rib_{x:0.00}", ring, new Vector3(x, y, cz), Quaternion.LookRotation(Vector3.right), Vector3.one * radius, rib);
            // The round steel door: a ring round the airlock's doorway to the tube, in the end wall of the box.
            RoomSpec a = s["H5"];
            GameObject door = MenuLoopSetup.EnsureChild(h5.Room, "[Round_Door]");
            MeshPiece(door, "Round_Door_Ring", collar, new Vector3(a.X0 + 0.02f, y + 0.1f, cz), Quaternion.LookRotation(Vector3.right), Vector3.one * 1.55f, steel);
            MeshPiece(door, "Round_Door_Ring_Out", collar, new Vector3(a.X0 - 0.18f, y + 0.1f, cz), Quaternion.LookRotation(Vector3.right), Vector3.one * 1.55f, steel);
        }

        /// <summary>
        /// The light of the gap (round 286, Bruno: "the gap is pitch black"): three work lamps hung from the roof of the black hall
        /// on steel rods, over the tube's line, 3.3 m over its deck. They are there with the tube in or out, so the gurney ride over
        /// the gap and the walk through the tube are lit, and the black air under her stays black. The landing's lamp and the
        /// lantern of the box are the concept's light (H00 v3b); these are the gameplay light, each a breakable lamp (round 282)
        /// in a dark housing on its rod.
        /// </summary>
        private static void GapLamps(DemoRoom ht, RoomSpec t, float cz)
        {
            GameObject root = MenuLoopSetup.EnsureChild(ht.Root, "[Lights]");
            const float hang = 4.6f, roof = 12f;
            Material housing = Lit("fixture_housing", new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.6f);
            Material rod = Lit("hall_rod", new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.8f);
            for (int k = 0; k < 3; k++)
            {
                Vector3 at = new Vector3(Mathf.Lerp(t.X0, t.X1, (k + 0.5f) / 3f), hang, cz);
                GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, $"Gap_Lamp_{k}", at, new Color(0.92f, 0.95f, 1f), 16f, 85f, 9f,
                    null, new Vector3(0.55f, 0.025f, 0.55f), Glow("gap_lamp", new Color(0.92f, 0.95f, 1f), 2.4f), housing);
                Medium(lamp.Lamp);
                GameObject r = Rod(root, $"Gap_Lamp_{k}_Rod", at + Vector3.up * 0.02f, new Vector3(at.x, roof, at.z), 0.04f, rod);
                r.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// The Font of the Theatre (H04, round 277): a chrome ring on a column from the ceiling, SIX jointed arms (the concept has
        /// four), black square-grid panels with red LED readouts on the upper arms, the tools over the table: a surgical drill
        /// (not a hand power drill), a needle, a lens, a clamp, a scalpel, a suction tip. The drapes are white.
        /// </summary>
        private static void Font(DemoRoom r, RoomSpec s)
        {
            Transform arm = r.Props.transform.Find("Font_Arm_A");
            if (arm == null) return;
            Vector3 centre = new Vector3(arm.position.x + 0.6f, 0f, arm.position.z); // the greybox arms stood 1.2 m apart round the middle
            Hide(r.Props, "Font_Arm_", "Font_Ring");
            Machine(r.Props, "Font", centre, s.Height, 2.35f, 1.0f, 6);
            foreach (Renderer d in r.Props.GetComponentsInChildren<Renderer>(true))
                if (d.name == "Drapes") d.sharedMaterial = Lit("drapes_white", new Color(0.92f, 0.93f, 0.94f), 0.15f);
            // The instrument tray on its stand, by the table.
            Transform table = r.Props.transform.Find("Surgery_Table");
            if (table != null)
            {
                Vector3 at = table.position + new Vector3(-1.4f, 0f, -0.2f);
                Piece(r.Props, "Tray_Stand", PrimitiveType.Cylinder, at + Vector3.up * 0.45f, new Vector3(0.04f, 0.45f, 0.04f), Quaternion.identity, Chrome);
                Piece(r.Props, "Tray", PrimitiveType.Cube, at + Vector3.up * 0.92f, new Vector3(0.55f, 0.03f, 0.38f), Quaternion.identity, Chrome);
            }
            // The booth's glass reads as glass (the greybox pane was a flat pale colour: "a large plain white wall", round 277 review).
            foreach (Renderer g in r.Room.GetComponentsInChildren<Renderer>(true).Concat(r.Props.GetComponentsInChildren<Renderer>(true)))
                if (g.name.StartsWith("Booth_Glass_") || g.name == "Booth_Door") g.sharedMaterial = Act1Art.GlassMaterial();
            // The round speaking grille in the booth's glass door.
            Transform boothDoor = r.Props.transform.Find("Booth_Door");
            if (boothDoor != null)
            {
                GameObject grille = Piece(boothDoor.gameObject, "Speaking_Grille", PrimitiveType.Cylinder, boothDoor.position + Vector3.up * 0.35f + Vector3.back * 0.04f, Vector3.one, Quaternion.Euler(90f, 0f, 0f), Chrome);
                grille.transform.localScale = new Vector3(0.24f / boothDoor.lossyScale.x, 0.01f / boothDoor.lossyScale.z, 0.24f / boothDoor.lossyScale.y);
                grille.isStatic = false;
            }
        }

        /// <summary>A ring machine: a column from the ceiling, a chrome ring, jointed arms down to the tools over its middle.</summary>
        private static void Machine(GameObject parent, string name, Vector3 centre, float ceiling, float ringY, float ringR, int arms)
        {
            GameObject root = new GameObject(name + "_Machine");
            root.transform.SetParent(parent.transform, false);
            Material chrome = Chrome, black = Lit("machine_black", new Color(0.04f, 0.04f, 0.045f), 0.5f), led = Glow("led_red", new Color(1f, 0.08f, 0.05f), 3f);
            Rod(root, "Column", centre + Vector3.up * ringY, centre + Vector3.up * ceiling, 0.22f, chrome);
            MeshPiece(root, "Ring", TorusMesh(0.08f), centre + Vector3.up * ringY, Quaternion.LookRotation(Vector3.up), Vector3.one * ringR, chrome);
            string[] tools = { "Surgical_Drill", "Needle", "Lens", "Clamp", "Scalpel", "Suction" };
            for (int i = 0; i < arms; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / arms;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 shoulder = centre + dir * ringR + Vector3.up * ringY;
                Vector3 elbow = centre + dir * (ringR + 0.45f) + Vector3.up * (ringY - 0.55f);
                Vector3 wrist = centre + dir * 0.45f + Vector3.up * 1.25f;
                Rod(root, $"Arm_{i}_Upper", shoulder, elbow, 0.1f, chrome);
                Rod(root, $"Arm_{i}_Lower", elbow, wrist, 0.08f, chrome);
                Piece(root, $"Arm_{i}_Elbow", PrimitiveType.Sphere, elbow, Vector3.one * 0.16f, Quaternion.identity, chrome);
                // The black square-grid panel and its red readout on the upper arm.
                Vector3 mid = Vector3.Lerp(shoulder, elbow, 0.5f);
                GameObject panel = Piece(root, $"Arm_{i}_Panel", PrimitiveType.Cube, mid + dir * 0.06f, new Vector3(0.14f, 0.3f, 0.03f), Quaternion.LookRotation(dir), black);
                Piece(root, $"Arm_{i}_Readout", PrimitiveType.Cube, mid + dir * 0.08f + Vector3.up * 0.08f, new Vector3(0.1f, 0.04f, 0.01f), Quaternion.LookRotation(dir), led);
                // The tool: the drill is a slim surgical hand piece with a burr, not a power drill.
                string tool = tools[i % tools.Length];
                Vector3 tip = wrist + Vector3.down * 0.22f;
                Rod(root, $"Arm_{i}_{tool}", wrist, tip, tool == "Surgical_Drill" ? 0.045f : 0.03f, tool == "Lens" ? black : chrome);
                if (tool == "Surgical_Drill") Rod(root, $"Arm_{i}_Burr", tip, tip + Vector3.down * 0.08f, 0.012f, chrome);
                if (tool == "Lens") Piece(root, $"Arm_{i}_Glass", PrimitiveType.Sphere, tip, Vector3.one * 0.07f, Quaternion.identity, Glow("lens_blue", new Color(0.4f, 0.6f, 1f), 1.5f));
            }
        }

        /// <summary>The restraint of H1 (H01 faults): the drain line at neck height (it hung at the chest), the cage over the head.</summary>
        private static void Restraint(DemoRoom r)
        {
            Transform frame = r.Props.transform.Find("Restraint_Frame");
            if (frame == null) return;
            Transform line = frame.Find("Drain_Line");
            if (line != null) line.position = new Vector3(line.position.x, 1.47f, line.position.z); // her neck: 1.45 to 1.5 m on a 1.70 m body
        }

        /// <summary>
        /// The tube console of the landing H6 (round 290, Bruno: "the supercomputer texture on the button press of the Hold is
        /// wrong"). The stock model stays (the rack block at the console size, round 287), in a clean light grey plastic in place of
        /// the black rack and its red LED bars: a control console, not a computer rack. On its top, a sloped control panel (built)
        /// with a row of small grey keys and a dark status screen. The EXTEND button is a lit green push button with its label.
        /// </summary>
        private static void TubeConsole(DemoRoom r)
        {
            Transform model = r.Props.transform.Find("Tube_Console_Model");
            if (model == null) { Debug.LogWarning("[Act1Details] no Tube_Console_Model in H6"); return; }
            Material shell = Lit("console_plastic_light", new Color(0.84f, 0.85f, 0.86f), 0.45f);
            Material trim = Lit("console_plastic_mid", new Color(0.55f, 0.57f, 0.6f), 0.4f);
            foreach (Renderer rr in model.GetComponentsInChildren<Renderer>(true))
                rr.sharedMaterials = rr.sharedMaterials.Select(_ => shell).ToArray();
            Bounds b = Act1Audit.Bounds(model.gameObject);
            Transform button = r.Props.transform.Find("Extend_Button");
            // The face of the console that she stands at: the side the button is on (ButtonOnFront put it on the room side).
            Vector3 face = button != null ? (button.position.x < b.center.x ? Vector3.left : Vector3.right) : Vector3.left;
            float halfW = b.extents.z, halfD = b.extents.x;
            // The sloped panel: 15 cm high at the back, 4 cm at the front, over the whole top.
            GameObject panel = new GameObject("Console_Panel");
            panel.transform.SetParent(r.Props.transform, false);
            panel.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
            panel.transform.rotation = Quaternion.LookRotation(face);
            Quaternion tilt = Quaternion.LookRotation(face) * Quaternion.Euler(-12f, 0f, 0f);
            Piece(panel, "Panel_Base", PrimitiveType.Cube, new Vector3(b.center.x, b.max.y + 0.05f, b.center.z), new Vector3(halfW * 2f, 0.1f, halfD * 2f), Quaternion.LookRotation(face), shell);
            GameObject deck = Piece(panel, "Panel_Deck", PrimitiveType.Cube, new Vector3(b.center.x, b.max.y + 0.11f, b.center.z), new Vector3(halfW * 2f - 0.04f, 0.02f, halfD * 2f - 0.04f), tilt, trim);
            Piece(panel, "Status_Screen", PrimitiveType.Cube, deck.transform.position + tilt * new Vector3(0f, 0.012f, -halfD * 0.35f), new Vector3(0.36f, 0.005f, 0.2f), tilt, Glow("console_screen", new Color(0.35f, 0.75f, 0.95f), 0.9f));
            for (int k = 0; k < 6; k++)
                Piece(panel, $"Key_{k}", PrimitiveType.Cube, deck.transform.position + tilt * new Vector3((k - 2.5f) * 0.07f, 0.015f, halfD * 0.3f), new Vector3(0.045f, 0.012f, 0.045f), tilt, Lit("console_key", new Color(0.3f, 0.31f, 0.33f), 0.5f));
            foreach (Renderer rr in panel.GetComponentsInChildren<Renderer>(true)) rr.shadowCastingMode = ShadowCastingMode.On;
            if (button != null)
            {
                GlorifiedBody.Story.FlagSwitch sw = button.GetComponent<GlorifiedBody.Story.FlagSwitch>();
                if (sw != null) { sw.sound = GlorifiedBody.Audio.Sfx.TubeExtend; EditorUtility.SetDirty(sw); } // the motor of the tube and the clunk at the collar
                // The EXTEND button: a round green push button in a light grey bezel, lit; the label over it.
                Renderer old = button.GetComponent<Renderer>();
                if (old != null) old.enabled = false; // the switch keeps its collider and its part in the game
                Vector3 at = button.position;
                Quaternion q = Quaternion.LookRotation(face) * Quaternion.Euler(90f, 0f, 0f);
                GameObject bezel = Piece(panel, "Button_Bezel", PrimitiveType.Cylinder, at + face * 0.01f, new Vector3(0.16f, 0.012f, 0.16f), q, trim);
                GameObject cap = Piece(panel, "Button_Cap", PrimitiveType.Cylinder, at + face * 0.025f, new Vector3(0.11f, 0.02f, 0.11f), q, Glow("extend_button", new Color(0.2f, 1f, 0.35f), 2.2f));
                bezel.isStatic = cap.isStatic = false;
                var glow = new GameObject("Button_Light");
                glow.transform.SetParent(button, false);
                glow.transform.position = at + face * 0.12f;
                Light l = glow.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(0.3f, 1f, 0.45f); l.range = 0.8f; l.intensity = 0.8f; l.shadows = LightShadows.None;
                GlorifiedBody.Editor.RoomKit.Sign(r.Props, "Sign_Extend", "EXTEND", at + Vector3.up * 0.16f + face * 0.02f, face, new Vector2(0.3f, 0.07f), 40);
            }
            Act1Art.Changes.Add("H6\tTube_Console_Model\tthe server rack look (black, red LED bars) -> a light grey plastic console with a built sloped panel; the EXTEND button a lit green push button (round 290)");
        }

        /// <summary>
        /// The steady sounds of the level (round 290, Bruno: "add the final sound effects: fire, water and the sprinklers,
        /// electricity"): the hum of every live console and monitor bank (console_hum), one shower that runs in W4 (shower_run).
        /// The fire alarm (the bell, the sprinklers, the flames), the faucets, the broken lamps and the short play from their own
        /// scripts (FireAlarm, Fixture, BreakableLight, ShortController).
        /// </summary>
        private static void Sounds(Dictionary<string, DemoRoom> rooms)
        {
            string[] hums = { "Tube_Console_Model", "Monitor_Wall_Model", "Booth_Monitors_Model", "Counter_Monitors_Model", "Terminal", "Collar_Computer", "Server", "Code_Terminal" };
            int n = 0;
            foreach (KeyValuePair<string, DemoRoom> pair in rooms)
                foreach (Transform t in pair.Value.Props.transform.Cast<Transform>())
                {
                    if (!hums.Any(h => t.name.StartsWith(h)) || t.GetComponent<GlorifiedBody.Audio.AmbientLoop>() != null) continue;
                    MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(t.gameObject).volume = 0.35f;
                    n++;
                }
            if (rooms.TryGetValue("W4", out DemoRoom w4))
            {
                Transform shower = w4.Props.transform.Find("Shower_1_Model") ?? w4.Props.transform.Find("Shower_1");
                if (shower != null)
                {
                    GlorifiedBody.Audio.AmbientLoop run = MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(shower.gameObject);
                    run.key = GlorifiedBody.Audio.Sfx.ShowerRun;
                    run.volume = 0.55f;
                    n++;
                }
            }
            Debug.Log($"[Act1Details] sounds (round 290): {n} steady sources (console hums, the W4 shower)");
        }

        /// <summary>
        /// The staff kitchen W15 (round 290, Bruno: the coffee machine and the microwave are placeholders, the kitchen is spartan): the
        /// stock microwave P31a and coffee maker P32a at scale 1 on the counter, in the place of the greybox bodies. The fixtures keep
        /// working: the microwave's lit window and the coffee cup are the greybox parts that show while they run. Bruno may still swap
        /// the two models from the round 12 picks.
        /// </summary>
        private static void Kitchen(DemoRoom r)
        {
            foreach ((string holder, string thing, string[] hide) in new[] { ("Microwave", "microwave", new[] { "Body", "Window", "Panel" }), ("Coffee_Machine", "coffee_maker", new[] { "Body", "Spout", "Tray", "Button" }) })
            {
                Transform h = r.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == holder);
                if (h == null) { Debug.LogWarning("[Act1Details] W15: no " + holder); continue; }
                Transform body = h.Find("Body");
                Vector3 foot = body != null ? new Vector3(body.position.x, body.GetComponent<Renderer>().bounds.min.y, body.position.z) : h.position;
                foreach (string n in hide)
                {
                    Transform p = h.Find(n);
                    if (p != null && p.GetComponent<Renderer>() != null) p.GetComponent<Renderer>().enabled = false;
                }
                GameObject model = Stock(h.gameObject, thing, thing + "_Model", foot, h.rotation, 0f);
                if (model != null) Act1Art.Changes.Add($"W15\t{holder}\tthe greybox body -> the stock {thing} at scale 1 (round 290)");
            }
        }

        /// <summary>The save room H8 (round 293: the cot frame P103f): the frame under the mattress, at its 1.9 m length; the mattress on its top.</summary>
        private static void SaveRoomCot(DemoRoom r)
        {
            Transform mattress = r.Props.transform.Find("Cot_Model");
            if (mattress == null) { Debug.LogWarning("[Act1Details] H8: no Cot_Model"); return; }
            Bounds m = Act1Audit.Bounds(mattress.gameObject);
            bool alongX = m.size.x >= m.size.z;
            GameObject frame = Stock(r.Props, "cot_frame", "Look_Cot_Frame", new Vector3(m.center.x, 0f, m.center.z), Quaternion.Euler(0f, alongX ? 0f : 90f, 0f), 0f);
            if (frame == null) return;
            float top = Act1Audit.Bounds(frame).max.y;
            mattress.position += Vector3.up * (top - m.min.y);
            Act1Art.Changes.Add($"H8\tCot_Model\tthe mattress on the cot frame P103f (round 293), its top {top + m.size.y:0.00} m".Replace(',', '.'));
        }

        /// <summary>
        /// The office of Dr. Colton, larger (round 290): the west part that grew is a sitting corner with the files of an executive
        /// office: two filing cabinets on the north wall, a water cooler, a clock over the desk. Stock models at scale 1.
        /// </summary>
        private static void Office(DemoRoom r, RoomSpec s)
        {
            const float w = DemoRoom.Wall * 0.5f;
            Stock(r.Props, "file_cabinet", "Look_File_Cabinet_A", new Vector3(s.X0 + 0.6f, 0f, s.Z1 - w - 0.26f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "file_cabinet", "Look_File_Cabinet_B", new Vector3(s.X0 + 1.1f, 0f, s.Z1 - w - 0.26f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "water_cooler", "Look_Water_Cooler", new Vector3(s.X0 + w + 0.2f, 0f, s.Z0 + 1.2f), Quaternion.Euler(0f, 90f, 0f), 0f);
            Stock(r.Props, "wall_clock", "Look_Wall_Clock", new Vector3(s.X0 + 2.5f, 2.1f, s.Z1 - w - 0.02f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Act1Art.Changes.Add($"H9\tthe office\tlarger (round 290): {s.Width:0.0} x {s.Depth:0.0} m; two filing cabinets, a water cooler, a clock".Replace(',', '.'));
        }

        /// <summary>
        /// The control room of the Hold behind the viewing window of the gallery H7 (round 290, Bruno: "control room props and
        /// greebles"; hold_xmen2_guard_monitor; round 293, the T51 round 12 picks): the console row under the window is the console
        /// P108b (its screens repainted as plain early-2000s screens), the guard station P110a stands behind the middle console, and
        /// the greeble kit P109b to P109f dresses the walls: a wall panel, a panel and a junction box by the window, a fan unit
        /// high on the wall, a duct under the roof. The guard of H7 stands at the station and faces the box across the hall: he
        /// watches who goes in and out (round 290, X-Men 2). Stock models at scale 1, each made solid by Act1Art.Colliders.
        /// </summary>
        private static void ControlWindow(DemoRoom r, RoomSpec s)
        {
            const float w = DemoRoom.Wall * 0.5f;
            var desks = r.Props.transform.Cast<Transform>().Where(t => t.name.StartsWith("Console_Row_Model")).OrderBy(t => t.position.x).ToList();
            if (desks.Count == 0) { Debug.LogWarning("[Act1Details] H7: no console row"); return; }
            Bounds row = Act1Audit.Bounds(desks[0].gameObject);
            foreach (Transform d in desks) { row.Encapsulate(Act1Audit.Bounds(d.gameObject)); MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(d.gameObject).volume = 0.35f; }
            float north = s.Z1 - w;
            Stock(r.Props, "guard_station", "Look_Guard_Station", new Vector3(row.center.x, 0f, row.min.z - 0.9f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "greeble_wall", "Look_Greeble_Wall", new Vector3(row.min.x - 1.6f, 0f, north - 0.05f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "greeble_panel", "Look_Greeble_Panel", new Vector3(Mathf.Min(row.max.x + 1.0f, s.X1 - 0.8f), 0.9f, north - 0.19f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "junction_box", "Look_Junction_Box", new Vector3(row.min.x - 3.3f, 1.1f, north - 0.05f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "greeble_ac", "Look_Greeble_Fan", new Vector3(row.min.x - 0.6f, 2.2f, north - 0.14f), Quaternion.Euler(0f, 180f, 0f), 0f);
            GameObject duct = Stock(r.Props, "greeble_duct", "Look_Greeble_Duct", new Vector3(row.max.x - 1.8f, 0f, north - 0.45f), Quaternion.Euler(0f, 90f, 0f), 0f);
            if (duct != null) { Bounds db = Act1Audit.Bounds(duct); duct.transform.position += Vector3.up * (s.Height - 0.02f - db.max.y); }
            // The guard at the station: south of it, facing the station and the window (north), the box across the hall.
            Transform guard = r.Figures.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Guard_H7");
            if (guard != null)
            {
                guard.position = new Vector3(row.center.x, guard.position.y, row.min.z - 1.75f);
                guard.rotation = Quaternion.identity;
                Act1Art.Changes.Add("H7	Guard_H7	stands at the guard station P110a behind the middle console, facing the box across the hall (round 290)");
            }
            Act1Art.Changes.Add($"H7	Control room	{desks.Count} consoles P108b under the window, the guard station P110a, the greebles P109b to P109f (round 293; P109a, a block of panels 1 m deep, is imported and not placed)");
        }

        /// <summary>
        /// W16, the cold room v2 (DEMO_PLAN §10.5c and §13, CANON rounds 186 to 189). The room grew (Act1Layout.Grow) to hold, from the
        /// door to the far end: the sample racks and the freezers of v1 near the door, then two rows of cryo pods with an aisle between
        /// them, the large pod of the hybrid at the end of the aisle, the vent valve on the far wall past the pods, and the statue copy on
        /// a cart by the racks. The door is a fire door with its lever on the W11 face (Act1Layout). The trap itself is not built.
        /// STAND-INS (built, no model exists; listed in act1_changes.tsv): the vent valve, the statue copy. The pods (P104a), the freezers
        /// (P105a), the racks (P106b, P106c) and the door panel (P107f) are the stock picks of round 293 at their true size.
        /// </summary>
        private static void ColdRoom(DemoRoom r, RoomSpec s, DemoRoom w11)
        {
            const float w = DemoRoom.Wall * 0.5f;
            Material steel = Chrome;
            GameObject Group(string n) { var g = new GameObject(n); g.transform.SetParent(r.Props.transform, false); return g; } // one solid each (Act1Art.Colliders)
            GameObject root = r.Props;
            // The pods (round 293: the stock cryo pod P104a at its true size, 2.5 m): along the west and east walls, their windows to the
            // aisle in the middle, north and south of the steel racks of v1 (the walls behind them: no floor hidden behind a pod).
            float aisle = (s.X0 + s.X1) * 0.5f;
            int made = 0;
            foreach ((string side, float x, float yaw) in new[] { ("W", s.X0 + w + 0.7f, 90f) })
                foreach ((int k, float z) in new[] { (0, s.Z1 - w - 0.52f) }) // in the north-west corner, past the cameras of the north row (a pod in front of a camera filled its frame)
                    if (Stock(r.Props, "cryo_pod", $"Look_Cryo_Pod_{side}_{k}", new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f), 0f) != null) made++;
            // The hybrid's pod on the east wall, facing the aisle, at one even scale of 1.12 (the largest), a red status lamp over it.
            // Round 290 check: nothing tall on the south wall, where the cameras of the south row stand (it filled their frames).
            // Round 290 check 2: on the east wall it filled the frame of Cam_W16_13. It goes into the north-east corner, past the north row.
            GameObject big = Stock(r.Props, "cryo_pod", "Look_Cryo_Pod_Hybrid", new Vector3(s.X1 - w - 0.8f, 0f, s.Z1 - w - 0.6f), Quaternion.Euler(0f, -90f, 0f), 0f); // in the north-east corner, facing the aisle
            if (big != null)
            {
                Vector3 foot = big.transform.position;
                big.transform.localScale *= 1.12f;
                Bounds bb = Act1Audit.Bounds(big);
                big.transform.position += new Vector3(0f, -bb.min.y, 0f);
                Piece(r.Props, "Hybrid_Pod_Status", PrimitiveType.Cube, new Vector3(s.X1 - w - 0.8f, Act1Audit.Bounds(big).max.y + 0.08f, s.Z1 - w - 0.6f), new Vector3(0.06f, 0.06f, 0.3f), Quaternion.identity, Glow("pod_status_red", new Color(1f, 0.25f, 0.15f), 2f));
            }
            // The vent valve on the far (south) wall, past the pods: a pipe from the floor into the wall, a red hand wheel.
            Vector3 valve = new Vector3(aisle - 1f, 1.15f, s.Z0 + w + 0.25f); // between two cameras of the south row
            root = Group("Vent_Valve");
            Rod(root, "Vent_Pipe_Up", new Vector3(valve.x, 0f, valve.z), new Vector3(valve.x, s.Height, valve.z), 0.16f, steel);
            Rod(root, "Vent_Pipe_Stub", valve, valve + Vector3.forward * 0.3f, 0.14f, steel);
            MeshPiece(root, "Vent_Valve_Wheel", TorusMesh(0.12f), valve + Vector3.forward * 0.32f, Quaternion.identity, Vector3.one * 0.22f, Lit("valve_red", new Color(0.8f, 0.1f, 0.08f), 0.45f));
            GlorifiedBody.Editor.RoomKit.Sign(r.Props, "Sign_Vent_Valve", "COOLANT VENT", valve + Vector3.up * 0.55f + Vector3.forward * 0.02f, Vector3.forward, new Vector2(0.7f, 0.16f), 32);
            // The statue copy (normal size, §10.5c item 3) on a steel cart by the racks: a veiled figure in white marble.
            Vector3 cart = new Vector3(s.X0 + 2.2f, 0f, s.Z1 - 1.0f);
            root = Group("Statue_Copy");
            Piece(root, "Statue_Cart", PrimitiveType.Cube, cart + Vector3.up * 0.4f, new Vector3(0.7f, 0.08f, 0.7f), Quaternion.identity, steel);
            foreach (float dx in new[] { -0.3f, 0.3f }) foreach (float dz in new[] { -0.3f, 0.3f })
                Rod(root, "Statue_Cart_Leg", cart + new Vector3(dx, 0.05f, dz), cart + new Vector3(dx, 0.4f, dz), 0.04f, steel);
            Material marble = Lit("statue_marble", new Color(0.93f, 0.92f, 0.9f), 0.6f);
            Piece(root, "Statue_Copy_Plinth", PrimitiveType.Cube, cart + Vector3.up * 0.55f, new Vector3(0.36f, 0.22f, 0.36f), Quaternion.identity, marble);
            Piece(root, "Statue_Copy_Body", PrimitiveType.Capsule, cart + Vector3.up * 1.05f, new Vector3(0.3f, 0.4f, 0.24f), Quaternion.identity, marble);
            Piece(root, "Statue_Copy_Head", PrimitiveType.Sphere, cart + Vector3.up * 1.55f, new Vector3(0.16f, 0.19f, 0.17f), Quaternion.identity, marble);
            // The freezers and the sample racks (round 293: P105a with a solid door, P106b), at their true size, on the west wall.
            // The work in the middle of the room (round 290 check: the floor was bare): two benches with sample racks back to back and a
            // medical cart, all under 1.4 m. Round 290 check 2: every prop of W16 stands in a band of the room that no camera has just in
            // front of it (2 m north of a camera of the grid would fill its frame): z0 + 2.5 to 4.7, z0 + 6.8 to 9.0, and the north end.
            float mid = (s.Z0 + s.Z1) * 0.5f;
            Stock(r.Props, "sample_shelf_blue", "Look_Middle_Rack_A", new Vector3(aisle - 2.2f, 0f, s.Z0 + 7.9f + 0.33f), Quaternion.identity, 0f);
            Stock(r.Props, "sample_shelf_blue", "Look_Middle_Rack_B", new Vector3(aisle - 2.2f, 0f, s.Z0 + 7.9f - 0.33f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Stock(r.Props, "prep_table", "Look_Middle_Bench", new Vector3(aisle + 2.0f, 0f, s.Z0 + 7.9f), Quaternion.identity, 0f);
            Stock(r.Props, "medical_cart", "Look_Middle_Cart", new Vector3(aisle + 2.0f, 0f, s.Z0 + 3.6f), Quaternion.identity, 0f);
            Stock(r.Props, "prep_table", "Look_Middle_Bench_B", new Vector3(aisle - 2.2f, 0f, s.Z0 + 3.6f), Quaternion.identity, 0f);
            // The freezers (round 293: P105a with a solid door) on the west wall; the sample racks P106b stand in the middle.
            Stock(r.Props, "blood_freezer", "Look_Freezer_A", new Vector3(s.X0 + w + 0.42f, 0f, s.Z1 - 4.6f), Quaternion.Euler(0f, 90f, 0f), 0f); // the west wall, facing the aisle
            Stock(r.Props, "blood_freezer", "Look_Freezer_B", new Vector3(s.X0 + w + 0.42f, 0f, s.Z1 - 5.4f), Quaternion.Euler(0f, 90f, 0f), 0f);
            // The fire door's control panel (round 293: P107f) on the W11 face, by the doorway: she locks the door from outside.
            Door door = s.Doors.FirstOrDefault(d => d.To == "W11");
            if (door != null && w11 != null)
                Stock(w11.Props, "door_keypad", "Look_Fire_Door_Panel", new Vector3(door.At + door.Width * 0.5f + 0.45f, 1.25f, s.Z1 + w + 0.025f), Quaternion.identity, 0f);
            // Frost pipes along the roof over the pods.
            root = Group("Coolant_Pipes");
            foreach (float dx in new[] { -2.2f, 2.2f })
                Rod(root, "Coolant_Main", new Vector3(aisle + dx, s.Height - 0.2f, s.Z1 - 3.5f), new Vector3(aisle + dx, s.Height - 0.2f, s.Z0 + 1.5f), 0.12f, steel);
            foreach (string f in new[] { "Look_Freezer_A", "Look_Freezer_B" }) // the hum of the freezers (the manifest: "the freezer hum")
            {
                Transform t = r.Props.transform.Find(f);
                if (t != null) { GlorifiedBody.Audio.AmbientLoop hum = MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(t.gameObject); hum.volume = 0.25f; }
            }
            Act1Art.Changes.Add($"W16\tCold_Room_v2\tthe cold room v2 (round 290): {made} cryo pods along the walls and the hybrid's pod (stock P104a), the vent valve (built), the statue copy on a cart (built), two freezers P105a and two sample racks P106b in the middle (stock), the fire door with its lever and the panel P107f on the W11 face");
        }

        /// <summary>
        /// Phase 2 of round 290 (the level manifest: "a ready model is not placed yet"): the greybox things that have a stock model
        /// ready show it, at scale 1, at their place and turn; the greybox thing keeps its collider and its part in the game (a
        /// fixture still flushes, a pickup is still taken). The toilets of W4 and W6 (P27c), the charts L9 and L2 on a clipboard
        /// (P60a), the warm cup of W14 (P95a), the code terminal of W13 (P11a), the two vans in the yard of W9 (P50b), one toy of
        /// W14 (the plush P70a), the three crates of H7 (P1a).
        /// </summary>
        private static void ReadyModels(Dictionary<string, DemoRoom> rooms)
        {
            int n = 0;
            void Swap(string room, string name, string thing, bool keepWater = false, float yawOffset = 0f)
            {
                if (!rooms.TryGetValue(room, out DemoRoom r)) return;
                foreach (Transform t in r.Root.GetComponentsInChildren<Transform>(true).Where(x => x.name == name).ToList())
                {
                    Renderer[] shown = t.GetComponentsInChildren<Renderer>(true).Where(x => x.enabled).ToArray();
                    if (shown.Length == 0) continue;
                    Bounds b = shown[0].bounds;
                    foreach (Renderer x in shown) b.Encapsulate(x.bounds);
                    foreach (Renderer x in shown) if (!(keepWater && x.name == "Water")) x.enabled = false;
                    GameObject model = Stock(t.gameObject, thing, thing + "_Model", new Vector3(b.center.x, b.min.y, b.center.z), t.rotation * Quaternion.Euler(0f, yawOffset, 0f), 0f);
                    if (model == null) continue;
                    n++;
                    Act1Art.Changes.Add($"{room}\t{name}\tthe greybox shape -> the stock {thing} at scale 1 (round 290, phase 2)");
                }
            }
            Swap("W4", "Toilet", "toilet", keepWater: true);
            Swap("W6", "Toilet", "toilet", keepWater: true);
            Swap("H3", "L9_Chart", "clipboard");
            Swap("W3", "L2_Chart", "clipboard");
            Swap("W14", "Cup_Warm", "coffee_mug");
            Swap("W13", "Terminal", "desktop_computer");
            Swap("W9", "Van_Caveirao", "armoured_van");
            Swap("W9", "Van_MRAP", "armoured_van");
            Swap("W14", "Toy_Ball", "toy"); // the plush toy P70a for one of the toys
            foreach (string crate in new[] { "Crate_H7_A", "Crate_H7_B", "Crate_H7_C" }) Swap("H7", crate, "plastic_crate"); // the crates to throw: P1a
            Debug.Log($"[Act1Details] ready models (round 290, phase 2): {n} greybox shapes show their stock model");
        }

        /// <summary>
        /// The signs of DEMO_PLAN §7 that the build did not have (the level manifest, phase 2 of round 290): the plate on the H1
        /// frame (CANON, round 138), the SEALED panel of the airlock door in the lockdown (shown with the lockdown lamp), the door of
        /// the mapping lab W11 on its W9 face (CANON, round 138). The words are the words of §7.
        /// </summary>
        private static void Signs(Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> s)
        {
            const float w = DemoRoom.Wall * 0.5f;
            int n = 0;
            if (rooms.TryGetValue("H5", out DemoRoom h5))
            {
                Transform gate = h5.Story.transform.Find("Gate_Lockdown");
                RoomSpec a = s["H5"];
                if (gate != null)
                {
                    GameObject sign = GlorifiedBody.Editor.RoomKit.Sign(gate.gameObject, "Sign_Sealed", "SEALED. LOCKDOWN IN EFFECT.", new Vector3(a.X0 + w + 0.02f, 1.7f, a.Z1 - w - 0.5f), Vector3.right, new Vector2(0.75f, 0.2f), 32); // beside the door to the tube
                    n++;
                }
            }
            if (rooms.TryGetValue("W9", out DemoRoom w9) && s.TryGetValue("W11", out RoomSpec lab))
            {
                Door d = lab.Doors.FirstOrDefault(x => x.To == "W9");
                if (d != null)
                {
                    GlorifiedBody.Editor.RoomKit.Sign(w9.Props, "Sign_Mapping_Lab", "PEDIATRIC NEURAL MAPPING. AUTHORIZED STAFF ONLY.", new Vector3(d.At, d.Height + 0.25f, lab.Z1 + w + 0.02f), Vector3.forward, new Vector2(1.6f, 0.2f), 30);
                    n++;
                }
            }
            Debug.Log($"[Act1Details] signs (round 290, phase 2): {n} of 2 signs of §7 placed (the H1 plate: FramePlate)");
        }

        /// <summary>The plate on the H1 frame (CANON words, round 138), on the sign_steel part of the T54 frame. After Act1Unique, which makes the frame.</summary>
        public static void FramePlate(Dictionary<string, DemoRoom> rooms)
        {
            int n = 0;
            if (rooms.TryGetValue("H1", out DemoRoom h1))
            {
                Transform frame = h1.Root.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Restraint_Frame_Model");
                // The plate is the sign_steel part of the frame's one mesh: its sub-mesh bounds, in the world.
                Bounds b = default;
                bool found = false;
                Vector3 face = Vector3.back;
                if (frame != null)
                    foreach (MeshRenderer mr in frame.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Material[] ms = mr.sharedMaterials;
                        MeshFilter mf = mr.GetComponent<MeshFilter>();
                        for (int i = 0; i < ms.Length && mf != null && mf.sharedMesh != null && i < mf.sharedMesh.subMeshCount; i++)
                        {
                            if (ms[i] == null || !ms[i].name.Contains("sign_steel")) continue;
                            Bounds local = mf.sharedMesh.GetSubMesh(i).bounds;
                            Vector3 c = mr.transform.TransformPoint(local.center);
                            Vector3 e = Vector3.Scale(local.extents, mr.transform.lossyScale);
                            Vector3 ex = mr.transform.rotation * e;
                            b = new Bounds(c, new Vector3(Mathf.Abs(ex.x), Mathf.Abs(ex.y), Mathf.Abs(ex.z)) * 2f);
                            Bounds whole = mr.bounds;
                            Vector3 outv = c - whole.center; outv.y = 0f;
                            face = b.size.x < b.size.z ? new Vector3(Mathf.Sign(outv.x == 0f ? 1f : outv.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(outv.z == 0f ? -1f : outv.z));
                            found = true;
                        }
                    }
                if (found)
                {
                    GlorifiedBody.Editor.RoomKit.Sign(h1.Props, "Sign_Frame_Plate",
                        "ALTERIUS\nUPRIGHT RESTRAINT FRAME\nPATIENT SUPPORT, STANDING POSITION\nThis frame holds the patient in the standing position. The cervical drain line must remain connected at all times. Do not disconnect, clamp, or kink the drain line for any reason.\nAuthorized personnel only.\nNEVER ENTER ALONE.",
                        b.center + face * (Vector3.Scale(b.extents, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z))).magnitude + 0.004f), face, new Vector2(Mathf.Max(0.16f, Mathf.Max(b.size.x, b.size.z) * 0.95f), Mathf.Max(0.12f, b.size.y * 0.95f)), 12);
                    n++;
                }
                else Debug.LogWarning("[Act1Details] H1: no sign_steel part on the restraint frame");
            }
            Debug.Log($"[Act1Details] the H1 frame plate (round 290, phase 2): {(n > 0 ? "placed" : "NOT placed")}");
        }

        /// <summary>
        /// The logs of floor 2 that were in no scene (the level manifest, phase 2 of round 290), with the words of DEMO_PLAN §8
        /// (DemoPlan.Log reads them): L11, the memo on the pinboard of W10; L22, the evaluation in a binder on a new steel shelf of
        /// W10 (P3a, and the folder P71a as the binder); L21, the facilities notice pinned over the microwave of W15 (CANON words,
        /// round 138). Act1 only: the greybox scene does not change.
        /// </summary>
        private static void Logs(Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> s)
        {
            const float w = DemoRoom.Wall * 0.5f;
            int n = 0;
            if (rooms.TryGetValue("W10", out DemoRoom w10))
            {
                RoomSpec a = s["W10"];
                Transform board = w10.Props.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Pinboard") && t.GetComponentsInChildren<Renderer>().Any(x => x.enabled));
                if (board != null)
                {
                    Bounds b = Act1Audit.Bounds(board.gameObject);
                    Vector3 face = b.size.x < b.size.z ? (b.center.x < (a.X0 + a.X1) * 0.5f ? Vector3.right : Vector3.left) : (b.center.z < (a.Z0 + a.Z1) * 0.5f ? Vector3.forward : Vector3.back);
                    Vector3 at = new Vector3(b.center.x, b.center.y, b.center.z) + face * (Mathf.Abs(Vector3.Dot(b.extents, face)) + 0.01f);
                    w10.Item("L11_Memo", DemoItems.Log("l11_memo", "A MEMO", DemoPlan.Log("L11", "V3: SURFACE TRACING (GOLD).")), at, new Vector3(0.21f, 0.28f, 0.02f));
                    n++;
                }
                // The shelf with the binder on the free west wall, south of the doorway to W9.
                Vector3 shelf = new Vector3(a.X0 + w + 0.25f, 0f, a.Z0 + 1.0f);
                if (Stock(w10.Props, "steel_shelves", "Look_Binder_Shelf", shelf, Quaternion.Euler(0f, 90f, 0f), 0f) != null)
                {
                    Stock(w10.Props, "folder", "Look_Binder", new Vector3(shelf.x + 0.05f, 1.02f, shelf.z + 0.2f), Quaternion.Euler(0f, 90f, 0f), 0f);
                    w10.Item("L22_Evaluation", DemoItems.Log("l22_evaluation", "AN EVALUATION", DemoPlan.Log("L22", "ROUTE COMPUTE SERIES.")), new Vector3(shelf.x + 0.05f, 1.06f, shelf.z - 0.2f), new Vector3(0.22f, 0.03f, 0.3f));
                    n++;
                }
            }
            if (rooms.TryGetValue("W15", out DemoRoom w15))
            {
                Transform micro = w15.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Microwave");
                if (micro != null)
                {
                    RoomSpec a = s["W15"];
                    Vector3 at = new Vector3(micro.position.x, 1.55f, a.Z1 - w - 0.01f);
                    w15.Item("L21_Notice", DemoItems.Log("l21_facilities_notice", "A FACILITIES NOTICE", DemoPlan.Log("L21", "FACILITIES OFFICE - NOTICE TO FLOOR 2 STAFF")), at, new Vector3(0.21f, 0.3f, 0.02f));
                    n++;
                }
            }
            Debug.Log($"[Act1Details] logs (round 290, phase 2): {n} of 3 logs of §8 placed (L11, L22, L21)");
        }

        // ── The ward ─────────────────────────────────────────────────

        /// <summary>W8 (W08): the reclining chair under a ring of steel arms with instruments, the machine of the induction.</summary>
        private static void Induction(DemoRoom r)
        {
            Transform chair = r.Props.transform.Find("Induction_Chair");
            if (chair == null) return;
            Hide(r.Props, "Machine_Arm_", "Machine_Ring");
            Machine(r.Props, "Induction", new Vector3(chair.position.x, 0f, chair.position.z), 3f, 2.45f, 0.95f, 6);
            chair.GetComponent<Renderer>().sharedMaterial = Lit("leather_black", new Color(0.05f, 0.05f, 0.055f), 0.55f);
        }

        /// <summary>W11 (W11 keep): a halo of wires over each small chair (the chairs stay child size: the documents win).</summary>
        private static void Halos(DemoRoom r)
        {
            Mesh wire = TorusMesh(0.02f);
            foreach (Transform chair in r.Props.transform.Cast<Transform>().Where(t => t.name.StartsWith("Small_Chair_")).ToList())
            {
                Vector3 top = chair.position + Vector3.up * 1.25f;
                GameObject halo = new GameObject(chair.name + "_Halo");
                halo.transform.SetParent(r.Props.transform, false);
                MeshPiece(halo, "Wire_H", wire, top, Quaternion.LookRotation(Vector3.up), Vector3.one * 0.3f, Chrome);
                MeshPiece(halo, "Wire_A", wire, top + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.right), new Vector3(0.3f, 0.3f, 0.3f), Chrome);
                MeshPiece(halo, "Wire_B", wire, top + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.forward), new Vector3(0.3f, 0.3f, 0.3f), Chrome);
                Rod(halo, "Stem", chair.position + Vector3.up * 0.7f + Vector3.back * 0.3f, top + Vector3.back * 0.3f, 0.025f, Chrome);
            }
        }

        /// <summary>W9 (W09 v4b): the counter clad in the black tile.</summary>
        private static void TiledCounter(DemoRoom r)
        {
            Material tile = Act1Art.Surface("tile_black");
            foreach (Transform c in r.Props.transform.Cast<Transform>().Where(t => t.name == "Counter").ToList())
            {
                Renderer box = c.GetComponent<Renderer>();
                if (box == null) continue;
                Bounds b = box.bounds;
                box.enabled = false;
                GameObject clad = new GameObject("Counter_Tile");
                clad.transform.SetParent(r.Props.transform, false);
                void Side(string n, Vector3 at, Quaternion q, float w, float h) => FaceOn(clad, n, at, q, w, h, tile);
                Side("Top", new Vector3(b.center.x, b.max.y + 0.002f, b.center.z), Quaternion.LookRotation(Vector3.down, Vector3.forward), b.size.x, b.size.z);
                Side("N", new Vector3(b.center.x, b.center.y, b.max.z + 0.002f), Quaternion.Euler(0f, 180f, 0f), b.size.x, b.size.y);
                Side("S", new Vector3(b.center.x, b.center.y, b.min.z - 0.002f), Quaternion.identity, b.size.x, b.size.y);
                Side("E", new Vector3(b.max.x + 0.002f, b.center.y, b.center.z), Quaternion.Euler(0f, -90f, 0f), b.size.z, b.size.y);
                Side("W", new Vector3(b.min.x - 0.002f, b.center.y, b.center.z), Quaternion.Euler(0f, 90f, 0f), b.size.z, b.size.y);
            }
        }

        private static void FaceOn(GameObject parent, string name, Vector3 at, Quaternion q, float w, float h, Material m)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            obj.transform.SetPositionAndRotation(at, q);
            obj.AddComponent<MeshFilter>();
            obj.AddComponent<MeshRenderer>().sharedMaterial = m;
            var face = obj.AddComponent<GlorifiedBody.Rendering.RoomFace>();
            face.width = w; face.height = h; face.tileMetres = 1.5f; face.colliderDepth = 0f;
            face.Build();
        }

        /// <summary>W4 (W04): a white shower chair and a chrome hose in each stall, a row of basins under the long mirror, a floor drain.</summary>
        private static void Showers(DemoRoom r, RoomSpec s)
        {
            int n = 0;
            foreach (Transform shower in r.Props.transform.Cast<Transform>().Where(t => t.name.StartsWith("Shower_") && !t.name.Contains("_Model")).ToList()) // not the stock models beside the boxes (round 286: each chair stood twice)
            {
                Vector3 at = shower.position;
                Stock(r.Props, "shower_chair", $"Look_Shower_Chair_{n}", new Vector3(at.x - 0.6f, 0f, at.z), Quaternion.Euler(0f, -90f, 0f), 0f);
                Stock(r.Props, "hand_shower", $"Look_Hose_{n++}", new Vector3(at.x - 0.05f, 1.0f, at.z + 0.3f), Quaternion.Euler(0f, -90f, 0f), 0f);
            }
            Transform mirror = r.Props.transform.Find("Mirror");
            if (mirror != null)
            {
                // Round 287: the dressing basins are the sink model at scale 1 (a 1.82 m sink counter), where one fits beside the
                // sink of the game under the mirror; else it is left out and listed (no built shape).
                float len = mirror.lossyScale.z;
                Transform sink = r.Props.transform.Find("Sink");
                int basins = 0;
                for (int i = 0; i < 3; i++)
                {
                    float z = mirror.position.z + (i - 1) * len / 3f;
                    bool clear = sink == null || Mathf.Abs(sink.position.z - z) >= 1.9f;
                    bool onWall = Mathf.Abs(z - mirror.position.z) + 0.91f <= len * 0.5f + 0.2f;
                    if (!clear || !onWall) continue;
                    Stock(r.Props, "sink", $"Look_Basin_{i}", new Vector3(mirror.position.x + 0.43f, 0f, z), Quaternion.Euler(0f, 90f, 0f), 0f);
                    basins++;
                }
                Act1Art.Changes.Add($"W4\tLook_Basin (3)\tthe sink counter at scale 0.61 -> {basins} at scale 1 (1.82 m long): " + (basins == 0 ? "LEFT OUT, the 3.6 m mirror wall holds only the sink of the game at true size (for Bruno)" : "beside the sink of the game"));
            }
            Piece(r.Props, "Floor_Drain", PrimitiveType.Cylinder, new Vector3((s.X0 + s.X1) * 0.5f + 1f, 0.004f, (s.Z0 + s.Z1) * 0.5f), new Vector3(0.25f, 0.002f, 0.25f), Quaternion.identity, Chrome);
            // One curtain drawn across the first stall.
            Transform stall = r.Props.transform.Find("Stall_Wall_A");
            if (stall != null)
                Piece(r.Props, "Curtain_Drawn", PrimitiveType.Cube, stall.position + new Vector3(0.75f, 1.05f, -1.05f), new Vector3(1.4f, 1.8f, 0.03f), Quaternion.identity, Lit("curtain_white", new Color(0.85f, 0.86f, 0.88f), 0.1f));
        }

        /// <summary>W7 (W07): the white line on the rubber floor, two more padded dummies, the tripod camera.</summary>
        private static void Gym(DemoRoom r, RoomSpec s)
        {
            Piece(r.Room, "Floor_Line", PrimitiveType.Cube, new Vector3((s.X0 + s.X1) * 0.5f, 0.006f, (s.Z0 + s.Z1) * 0.5f - 0.6f), new Vector3(s.Width - 1f, 0.004f, 0.08f), Quaternion.identity, Lit("line_white", new Color(0.9f, 0.9f, 0.9f), 0.3f));
            Transform dummy = r.Props.transform.Find("Padded_Dummy");
            if (dummy != null)
                for (int i = 0; i < 2; i++)
                {
                    Vector3 at = dummy.position + new Vector3(-1.4f * (i + 1), 0f, 0.4f * i);
                    Act1Art.Dummy(r.Props.transform, $"Look_Dummy_{i}", new Vector3(at.x, 0f, at.z), 180f + i * 15f); // round 290: the bust at an adult size, the head top at 1.75 m
                }
            Transform tripod = r.Props.transform.Find("Camera_Tripod");
            if (tripod != null && tripod.GetComponent<Renderer>() != null && tripod.GetComponent<Renderer>().enabled)
            {
                tripod.GetComponent<Renderer>().enabled = false;
                Stock(r.Props, "camera_tripod", "Camera_Tripod_Model", new Vector3(tripod.position.x, 0f, tripod.position.z), Quaternion.Euler(0f, 45f, 0f), 0f);
            }
        }

        /// <summary>
        /// W14 (W14 v3, round 96): the numbers in crayon on the wall UNDER the door with the one red dot. The numbers are the code of
        /// the game, 8 6 7 5 3 0 9 (CANON, rounds 113 and 172; the concept wrote 5 2 8 1).
        /// </summary>
        private static void DayRoomCode(DemoRoom r)
        {
            Transform sign = r.Props.transform.Find("Sign_Code"), door = r.Props.transform.Find("Drawing_Door");
            if (sign == null || door == null) return;
            sign.position = new Vector3(sign.position.x, door.position.y - 0.42f, sign.position.z);
        }

        /// <summary>W3 (W01, the closest look for a patient room): the cabinet by the bed, the camera in the corner.</summary>
        private static void PatientRoom(DemoRoom r, RoomSpec s)
        {
            // Round 286: the wall cabinet at its true size (0.48 x 0.66 x 0.25 m) on the wall, its foot at 1.1 m (it stood 1.6 m tall on the floor).
            Stock(r.Props, "drug_cabinet", "Look_Cabinet", new Vector3(s.X1 - 2.2f, 1.1f, s.Z1 - DemoRoom.Wall * 0.5f - 0.135f), Quaternion.Euler(0f, 180f, 0f), 0f);
            Act1Art.Changes.Add("W3\tLook_Cabinet\tthe wall drug cabinet scaled 2.42 to stand 1.6 m on the floor -> scale 1 (0.66 m) on the wall, its foot at 1.1 m");
            Stock(r.Props, "cctv_camera", "Look_Camera", new Vector3(s.X0 + 0.3f, s.Height - 0.35f, s.Z1 - 0.3f), Quaternion.Euler(0f, 135f, 0f), 0f);
        }

        /// <summary>
        /// The light of the ward (round 278, Bruno: "the blue and purple eletric lights need to be stronger so they'll influence
        /// the whole mood of the room"; the strength of W09 v4b and W04): wall washers in electric blue and purple under the
        /// ceiling, along every wall, a spot every 6 m aimed down at the wall, hard shadows. They colour the walls, the tile and
        /// its reflections. The white ceiling panels stay the key light. The Hold stays white.
        /// </summary>
        private static void WardTint(DemoRoom r, RoomSpec s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            if (root.transform.Find($"Wash_{s.Id}_N_0") != null) return;
            Color purple = new Color(0.62f, 0.22f, 1f), blue = new Color(0.12f, 0.45f, 1f);
            float strength = s.Id == "W9" ? 6f : 3.5f; // round 290: softer (9 and 7): a tint, not the light of the room
            foreach (char side in new[] { 'N', 'S', 'E', 'W' })
            {
                bool alongX = side == 'N' || side == 'S';
                float a0 = alongX ? s.X0 : s.Z0, a1 = alongX ? s.X1 : s.Z1, len = a1 - a0;
                if (len < 3.5f) continue; // round 285: no washer on the short end of a corridor (the rooms are greybox size)
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 6f));
                for (int k = 0; k < n; k++)
                {
                    float along = a0 + len * (k + 0.5f) / n;
                    Vector3 inward = side == 'N' ? Vector3.back : side == 'S' ? Vector3.forward : side == 'E' ? Vector3.left : Vector3.right;
                    Vector3 wall = alongX ? new Vector3(along, 0f, side == 'N' ? s.Z1 : s.Z0) : new Vector3(side == 'E' ? s.X1 : s.X0, 0f, along);
                    Vector3 at = Act1Art.ClearOfLens(r, s, wall + inward * 1.1f + Vector3.up * (s.Height - 0.15f), $"Wash_{s.Id}_{side}_{k}", alongX);
                    Vector3 aim = (alongX ? new Vector3(at.x, 0f, wall.z) : new Vector3(wall.x, 0f, at.z)) + Vector3.up * 0.6f - at;
                    Color c = ((side == 'N' || side == 'E') ^ (k % 2 == 1)) ? purple : blue;
                    Washer(root, $"Wash_{s.Id}_{side}_{k}", at + Vector3.up * 0.15f, Quaternion.LookRotation(aim), c, strength, s.Height + Mathf.Min(s.Width, s.Depth));
                }
            }
        }

        /// <summary>
        /// A blue or purple wall washer (rounds 278, 282): a breakable lamp (BreakableAssets.Lamp) under the ceiling, aimed at its
        /// wall, its panel glowing in its own colour in a dark housing; a break puts the light, its bounce and the glow out.
        /// </summary>
        public static GlorifiedBody.Destruction.BreakableLight Washer(GameObject parent, string name, Vector3 ceiling, Quaternion aim, Color c, float strength, float range)
        {
            GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(parent, name, ceiling, c, strength, 125f, range, aim,
                new Vector3(0.5f, 0.025f, 0.18f), Glow("washer_" + ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant(), c, 2.5f), Lit("fixture_housing", new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.6f));
            Vector3 flat = Vector3.ProjectOnPlane(aim * Vector3.forward, Vector3.up);
            if (flat.sqrMagnitude > 0.01f) lamp.transform.rotation = Quaternion.LookRotation(flat); // the housing faces its wall
            lamp.Lamp.transform.rotation = aim;
            Medium(lamp.Lamp);
            return lamp;
        }

        /// <summary>
        /// The fixture a light comes from (round 281: "light fixtures that show off light"): a dark steel housing behind it and a
        /// lens that glows in the light's own colour (the blue and purple washers too), as a child of the light. No collider.
        /// </summary>
        public static void Fixture(Light l, float size)
        {
            Material housing = Lit("fixture_housing", new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.6f);
            Material lens = Glow("fixture_lens_" + ColorUtility.ToHtmlStringRGB(l.color).ToLowerInvariant(), l.color, 2.5f);
            GameObject body = Piece(l.gameObject, "Fixture_Housing", PrimitiveType.Cube, l.transform.position - l.transform.forward * 0.08f, new Vector3(size, size * 0.4f, 0.14f), l.transform.rotation, housing);
            body.transform.rotation = l.transform.rotation * Quaternion.identity;
            body.transform.localScale = new Vector3(size, size * 0.4f, 0.14f);
            GameObject face = Piece(l.gameObject, "Fixture_Lens", PrimitiveType.Quad, l.transform.position + l.transform.forward * 0.005f, Vector3.one, l.transform.rotation * Quaternion.Euler(0f, 180f, 0f), lens);
            face.transform.localScale = new Vector3(size * 0.9f, size * 0.32f, 1f);
            body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; // the housing does not cut its own light
            face.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Medium(Light l)
        {
            var data = l.GetUniversalAdditionalLightData();
            var so = new SerializedObject(data);
            so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A stock prop (Assets/_Game/Art/Shared/Props) at a place, at scale 1 (round 286), its colliders off. The height and width are not used.</summary>
        private static GameObject Stock(GameObject parent, string thing, string name, Vector3 foot, Quaternion turn, float height, float width = 0f)
        {
            string path = $"{Act1Art.PropsFolder}/{thing}/PF_Shared_{thing}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[Act1Details] no prop " + path); return null; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = name;
            model.transform.SetParent(parent.transform, false);
            model.transform.SetPositionAndRotation(Vector3.zero, turn);
            Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return model;
            Bounds b = rends[0].bounds;
            foreach (Renderer x in rends) b.Encapsulate(x.bounds);
            // Round 286: every stock model at scale 1, its true import size (the height and width of the old fit are not used).
            model.transform.localScale = new Vector3(1f / parent.transform.lossyScale.x, 1f / parent.transform.lossyScale.y, 1f / parent.transform.lossyScale.z);
            b = rends[0].bounds;
            foreach (Renderer x in rends) b.Encapsulate(x.bounds);
            model.transform.position = new Vector3(foot.x - b.center.x, foot.y - b.min.y, foot.z - b.center.z);
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            return model;
        }
    }
}
#endif
