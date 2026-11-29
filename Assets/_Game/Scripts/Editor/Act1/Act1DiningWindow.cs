#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The honeycomb window of the Dining Hall G18 (Bruno, 2026-11-27: "it has a honeycomb viewing window that it is not implemented"; the
    /// foyer of rounds 84 and 92, T34 G18F_foyer_v2_1): a wall of big hexagonal panes in thick concrete frames onto a kept garden at blue hour.
    /// Every camera of the hall looks south or west (the 180 rule of 2026-11-16), so the window is the south wall east of the kitchen (x 44.7
    /// to 58.55), where the hall faces outside. Past it: a lawn, gravel paths, low box hedges, cone and ball topiaries, two lamp posts, tall
    /// hedge walls, and a painted line of trees under the evening sky (T72). The wall pieces behind the window stop drawing and keep their
    /// colliders (the glass is solid). Build runs in the level build (Act1Rooms399.G18) and in Apply on the saved scene.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DiningWindow.Run [-gbSave 1] (stills: runs/stills/t72).
    /// </summary>
    public static class Act1DiningWindow
    {
        /// <summary>The window in the plan frame of G18: the span on the south wall, the sill, the head under the soffit, the hexagon (circumradius).</summary>
        public const float X0 = 44.7f, X1 = 58.55f, Sill = 0.45f, Head = 5.3f, Cell = 0.8f;
        /// <summary>The frame: the mullion width in the wall plane, its depth through the wall, the outer frame width.</summary>
        private const float Mullion = 0.17f, Depth = 0.38f, Outer = 0.26f;
        private const string Art = "Assets/_Game/Art/Rooms/G18";
        public const string Group = "[Honeycomb]", WallGroup = "[Honeycomb Wall]";

        public static readonly string[] Cameras = { "Cam_G18_add0", "Cam_G18_add1", "Cam_G18_add2", "Cam_G18_add3", "Cam_G18_add4", "Cam_G18_add5", "Cam_G18_bar", "Cam_G18_bay_east", "Cam_G18_bay_north", "Cam_G18_entry", "Cam_G18_nave", "Cam_G18_north_aisle" };

        // ── The batch entry: the saved scene, the window, the stills ──

        public static void Run()
        {
            bool save = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbSave", "0") == "1";
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room g18 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G18");
            if (g18 == null) { Debug.LogError("[T72] no room G18 in " + Act1World.ScenePath); return; }
            Apply(g18.gameObject);
            if (save)
            {
                EditorSceneManager.MarkSceneDirty(g18.gameObject.scene);
                EditorSceneManager.SaveScene(g18.gameObject.scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[T72] saved " + Act1World.ScenePath);
            }
            AssetDatabase.SaveAssets(); // the garden's materials keep their maps without a save of the scene (round 541)
            string dir = Path.GetFullPath("runs/stills/t72");
            Directory.CreateDirectory(dir);
            Act1Sauce.GameStills(dir, "_after", Cameras);
            Debug.Log("[T72] stills in " + dir);
        }

        /// <summary>The window on the saved level: the old pieces it replaces go, then Build with the room at the origin (the plan frame).</summary>
        public static void Apply(GameObject root)
        {
            Transform shell = root.transform.Find("[Room]/[R399]");
            Vector3 o = root.transform.position;
            HideWall(o);
            foreach (string n in new[] { "R399_G18_band_Model", "R399_G18_mezzanine_Model", "R399_G18_rail_Model", "R399_G18_balls_Model" })
            {
                Transform t = shell != null ? shell.Find(n) : null;
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            Transform old = root.transform.Find("[Room]/" + Group);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform lights = root.transform.Find("[Lights]");
            if (lights != null) foreach (Transform l in lights.Cast<Transform>().Where(l => l.name.StartsWith("Fill_G18_garden") || l.name.StartsWith("Fill_G18_window") || l.name.StartsWith("Fill_G18_sconce")).ToList()) Object.DestroyImmediate(l.gameObject);
            root.transform.position = Vector3.zero;
            Physics.SyncTransforms();
            try
            {
                Act1Rooms399.G18Upper(root);
                Build(root, false);
            }
            finally
            {
                root.transform.position = o;
                Physics.SyncTransforms();
            }
        }

        /// <summary>The window, the garden and their lights, in the plan frame (the room root at the origin).</summary>
        public static void Build(GameObject root, bool hideWall = true)
        {
            if (hideWall) HideWall(root.transform.position);
            GameObject shell = MenuLoopSetup.EnsureChild(root, "[Room]");
            GameObject group = MenuLoopSetup.EnsureChild(shell, Group);
            // The rest of the hidden wall pieces: their own group, which Apply keeps (a second Apply finds no wall to hide).
            if (hidden.Count > 0) Remainders(MenuLoopSetup.EnsureChild(shell, WallGroup));
            Frame(group);
            Garden(group);
            // No lamps for the window: a cool fill lamp 1.6 m inside lit the pane itself (a lilac veil over the garden, pass 5).
            Hall(root, group);
            int tris = group.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).Sum(m => (int)m.sharedMesh.GetIndexCount(0) / 3);
            Debug.Log($"[T72] the honeycomb window: {tris} triangles, {group.transform.childCount} meshes");
            Act1Art.Changes.Add("G18\tthe Dining Hall\tthe honeycomb window onto the kept garden at blue hour, on the south wall east of the kitchen (T72, 2026-11-27)");
        }

        // ── The wall behind the window ──

        private static readonly List<(Bounds plan, Material m)> hidden = new List<(Bounds, Material)>();

        /// <summary>
        /// Every drawn piece of the south wall line in the window span stops drawing (its collider stays). A wall piece longer or taller than
        /// the window gets its rest back in Remainders. In world metres: the wall pieces of a line may belong to a neighbour room.
        /// </summary>
        private static void HideWall(Vector3 o)
        {
            hidden.Clear();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Room owner = r.GetComponentInParent<Room>(true);
                if (!r.enabled || r.name.StartsWith("R399_") || owner == null || !owner.id.StartsWith("G")) continue; // floor 1 only: floor 2 stands at the same plan
                Bounds b = r.bounds;
                b.center -= o;
                bool onLine = Mathf.Abs(b.center.z) < 0.35f && b.size.z < 0.8f;
                bool inSpan = b.max.x > X0 + 0.15f && b.min.x < X1 - 0.15f && b.min.y < Head && b.max.y > Sill && b.min.y > -1f;
                if (!onLine || !inSpan) continue;
                r.enabled = false;
                bool wall = b.size.x > 1f && b.size.y > 1f;
                if (wall) hidden.Add((b, r.sharedMaterial));
                Debug.Log($"[T72] hidden: {r.name} ({r.transform.parent?.name}) x {b.min.x:0.00}..{b.max.x:0.00} y {b.min.y:0.00}..{b.max.y:0.00} z {b.min.z:0.00}..{b.max.z:0.00}{(wall ? ", its rest rebuilt" : "")}");
            }
        }

        private static void Remainders(GameObject group)
        {
            int k = 0;
            float ox0 = X0 - Outer * 0.5f, ox1 = X1 + Outer * 0.5f, oy0 = Sill - Outer * 0.5f, oy1 = Head + Outer * 0.5f;
            foreach (IGrouping<Material, (Bounds plan, Material m)> byMat in hidden.GroupBy(h => h.m))
            {
                var mesh = new Mesh399(2.4f);
                foreach ((Bounds b, Material _) in byMat)
                {
                    void Piece(float xa, float xb, float ya, float yb)
                    {
                        xa = Mathf.Max(xa, b.min.x); xb = Mathf.Min(xb, b.max.x); ya = Mathf.Max(ya, b.min.y); yb = Mathf.Min(yb, b.max.y);
                        if (xb - xa < 0.02f || yb - ya < 0.02f) return;
                        mesh.Box(new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, b.center.z), new Vector3(xb - xa, yb - ya, b.size.z));
                    }
                    Piece(b.min.x, ox0, b.min.y, b.max.y);
                    Piece(ox1, b.max.x, b.min.y, b.max.y);
                    Piece(ox0, ox1, b.min.y, oy0);
                    Piece(ox0, ox1, oy1, b.max.y);
                }
                if (mesh.Triangles > 0) mesh.Put(group, $"G18_window_wall_{k++}", byMat.Key);
            }
        }

        // ── The honeycomb ──

        private static void Frame(GameObject group)
        {
            Material concrete = Act1Art.Surface("panel_concrete", "G18", new Color(0.36f, 0.35f, 0.36f), null, "frame");
            var frame = new Mesh399(1.2f);
            float cx = (X0 + X1) * 0.5f, cy = (Sill + Head) * 0.5f, d = Depth + 0.06f;
            frame.Box(new Vector3(cx, Sill, 0f), new Vector3(X1 - X0 + Outer, Outer, d));
            frame.Box(new Vector3(cx, Head, 0f), new Vector3(X1 - X0 + Outer, Outer, d));
            frame.Box(new Vector3(X0, cy, 0f), new Vector3(Outer, Head - Sill + Outer, d));
            frame.Box(new Vector3(X1, cy, 0f), new Vector3(Outer, Head - Sill + Outer, d));
            // The sill inside: a deep ledge of the same concrete (the concept's thick frames).
            frame.Box(new Vector3(cx, Sill - 0.06f, 0.24f), new Vector3(X1 - X0 + Outer, 0.1f, 0.2f));

            // Pointy-top hexagons: rows 1.5 a apart, cells sqrt(3) a apart, every other row half a cell over. Each edge once.
            float a = Cell, w = Mathf.Sqrt(3f) * a, dy = 1.5f * a;
            var done = new HashSet<Vector2Int>();
            int edges = 0;
            for (int row = 0; ; row++)
            {
                float y = Sill + 0.42f + row * dy;
                if (y - a > Head) break;
                float off = (row & 1) == 1 ? w * 0.5f : 0f;
                for (float x = X0 + 0.25f + off - w; x < X1 + w; x += w)
                    for (int k = 0; k < 6; k++)
                    {
                        float f0 = (30f + 60f * k) * Mathf.Deg2Rad, f1 = (90f + 60f * k) * Mathf.Deg2Rad;
                        Vector2 p = new Vector2(x + Mathf.Cos(f0) * a, y + Mathf.Sin(f0) * a), q = new Vector2(x + Mathf.Cos(f1) * a, y + Mathf.Sin(f1) * a);
                        if (!Clip(ref p, ref q, X0, X1, Sill, Head)) continue;
                        Vector2 m = (p + q) * 0.5f;
                        if (!done.Add(new Vector2Int(Mathf.RoundToInt(m.x * 50f), Mathf.RoundToInt(m.y * 50f)))) continue;
                        Vector2 along = (q - p).normalized;
                        Quaternion turn = Quaternion.LookRotation(Vector3.forward, new Vector3(-along.y, along.x, 0f));
                        frame.Box(new Vector3(m.x, m.y, 0f), new Vector3((q - p).magnitude + Mullion * 0.6f, Mullion, Depth), turn);
                        edges++;
                    }
            }
            frame.Put(group, "G18_honeycomb", concrete);

            // One pane over the whole window, just outside the middle of the frame.
            var glass = new Mesh399(1f);
            glass.Quad(new Vector3(X0, Sill, -0.04f), new Vector3(X1, Sill, -0.04f), new Vector3(X1, Head, -0.04f), new Vector3(X0, Head, -0.04f), Vector3.forward);
            GameObject pane = glass.Put(group, "G18_honeycomb_glass", WindowGlass(), false);
            // Rounds 491 and 492: the glass is built on the window helper. An outer window (Invincible), the hall to the north of it.
            GlorifiedBody.Editor.Destruction.GlassPanes.Fit(pane, GlorifiedBody.Destruction.GlassPane.Kind.Invincible, inward: Vector3.forward);
            Debug.Log($"[T72] the honeycomb: {edges} mullions, cells {a * 2f:0.00} m tall");
        }

        /// <summary>
        /// The pane of the window (T72 passes 4 to 8). The lit Hold glass of round 290 put a pale lilac veil over the whole garden: a still
        /// with the pane off took a garden pixel from 105 to 36 of 255, and a lit pane with no highlights and no probe reflection still gave
        /// 103. So the pane is unlit: a faint cool tint over the garden, alpha blended, nothing else. The frames carry the window.
        /// </summary>
        private static Material WindowGlass()
        {
            string path = $"{Art}/M_G18_window_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            m.shader = unlit;
            m.shaderKeywords = new string[0];
            m.SetColor("_BaseColor", new Color(0.62f, 0.72f, 0.86f, 0.07f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Liang-Barsky: the part of the segment p q inside the rectangle; false when none is.</summary>
        private static bool Clip(ref Vector2 p, ref Vector2 q, float x0, float x1, float y0, float y1)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = q - p;
            bool Edge(float pp, float qq)
            {
                if (Mathf.Abs(pp) < 1e-6f) return qq >= 0f;
                float t = qq / pp;
                if (pp < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
                return true;
            }
            if (!Edge(-d.x, p.x - x0) || !Edge(d.x, x1 - p.x) || !Edge(-d.y, p.y - y0) || !Edge(d.y, y1 - p.y)) return false;
            Vector2 a = p + d * t0, b = p + d * t1;
            if ((b - a).sqrMagnitude < 0.0004f) return false;
            p = a; q = b;
            return true;
        }

        // ── The kept garden ──

        /// <summary>
        /// A garden surface: lit, and its own texture as a cool emission (the blue hour). Real lamps out there do not reach the frame: URP
        /// keeps the extra lights nearest the camera, and the hall has 38 (T72 pass 2), so the garden shows its own light.
        /// </summary>
        private static Material Tex(string name, string map, Color tint, float smooth, Color dusk, bool clamp = false)
        {
            string path = $"{Art}/M_G18_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            string tp = $"{Art}/{map}.png";
            if (AssetImporter.GetAtPath(tp) is TextureImporter ti)
            {
                TextureWrapMode wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (ti.maxTextureSize != 1024 || ti.wrapMode != wrap) { ti.maxTextureSize = clamp ? 2048 : 1024; ti.wrapMode = wrap; ti.anisoLevel = 4; ti.SaveAndReimport(); }
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            // Round 541 (Bruno: "add textures, normal map"; round 499: "we may add textures to the garden later on"): the normal map
            // of the texture (T_G18_<map>_n, made from the picture), when there is one.
            string np = $"{Art}/{map}_n.png";
            if (AssetImporter.GetAtPath(np) is TextureImporter ni && (ni.textureType != TextureImporterType.NormalMap || ni.maxTextureSize != 1024))
            {
                ni.textureType = TextureImporterType.NormalMap;
                ni.maxTextureSize = 1024;
                ni.wrapMode = TextureWrapMode.Repeat;
                ni.SaveAndReimport();
            }
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", dusk);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Sky(string name, string map, Color tint)
        {
            string path = $"{Art}/M_G18_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            if (map != null)
            {
                string tp = $"{Art}/{map}.png";
                if (AssetImporter.GetAtPath(tp) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 2048)) { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.SaveAndReimport(); }
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            }
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Garden(GameObject group)
        {
            Material lawn = Tex("lawn", "T_G18_lawn", new Color(0.78f, 0.86f, 0.8f), 0.05f, new Color(0.3f, 0.38f, 0.5f));
            Material gravel = Tex("gravel", "T_G18_gravel", new Color(0.82f, 0.82f, 0.85f), 0.08f, new Color(0.44f, 0.48f, 0.6f));
            Material hedge = Tex("hedge", "T_G18_hedge", new Color(0.92f, 1f, 0.92f), 0.12f, new Color(0.17f, 0.22f, 0.31f));
            Material iron = Act1Art.LitColour("g18_lamp_iron", new Color(0.05f, 0.05f, 0.055f), 0.45f, 0.6f);
            Material globe = Act1Art.Emissive("g18_garden_globe", new Color(1f, 0.8f, 0.55f), 2.2f);

            // The ground: the lawn, then the gravel paths on it (the walk along the window, the middle path, the cross path).
            var grass = new Mesh399(3f);
            grass.Quad(new Vector3(42.5f, -0.02f, -0.1f), new Vector3(67f, -0.02f, -0.1f), new Vector3(67f, -0.02f, -19f), new Vector3(42.5f, -0.02f, -19f), Vector3.up);
            grass.Put(group, "G18_garden_lawn", lawn, false);
            var paths = new Mesh399(2f);
            void Path(float xa, float xb, float za, float zb) => paths.Quad(new Vector3(xa, 0.005f, za), new Vector3(xb, 0.005f, za), new Vector3(xb, 0.005f, zb), new Vector3(xa, 0.005f, zb), Vector3.up);
            Path(44.7f, 64.6f, -0.15f, -1.7f);
            Path(50.9f, 52.3f, -1.7f, -16.2f);
            Path(44.7f, 64.6f, -8.0f, -9.2f);
            paths.Put(group, "G18_garden_paths", gravel, false);

            // The hedges: low box edges round four lawn panels, the tall walls of the garden, cones at the corners, a ball in each panel.
            var box = new Mesh399(1.2f);
            void Hedge(float xa, float xb, float za, float zb, float h)
            {
                box.Box(new Vector3((xa + xb) * 0.5f, h * 0.5f, (za + zb) * 0.5f), new Vector3(Mathf.Abs(xb - xa), h, Mathf.Abs(zb - za)));
            }
            // The south-west panel stops short of the hedge round the corner of G17 (round 541).
            var panels = new[] { new Rect(45.1f, -7.6f, 5.4f, 5.5f), new Rect(52.7f, -7.6f, 11.5f, 5.5f), new Rect(45.1f, -14.8f, 5.4f, 5.2f), new Rect(52.7f, -15.9f, 11.5f, 6.3f) };
            const float low = 0.5f, edge = 0.36f;
            foreach (Rect p in panels)
            {
                Hedge(p.xMin, p.xMax, p.yMin, p.yMin + edge, low);
                Hedge(p.xMin, p.xMax, p.yMax - edge, p.yMax, low);
                Hedge(p.xMin, p.xMin + edge, p.yMin + edge, p.yMax - edge, low);
                Hedge(p.xMax - edge, p.xMax, p.yMin + edge, p.yMax - edge, low);
                box.Sphere(new Vector3(p.center.x, 0.55f, p.center.y), 0.6f, 14, 9);
                foreach (Vector2 c in new[] { new Vector2(p.xMin, p.yMin), new Vector2(p.xMax, p.yMin), new Vector2(p.xMin, p.yMax), new Vector2(p.xMax, p.yMax) })
                    box.Lathe(new Vector3(c.x, 0f, c.y), new[] { new Vector2(0.38f, 0f), new Vector2(0.46f, 0.25f), new Vector2(0.36f, 0.9f), new Vector2(0.2f, 1.45f), new Vector2(0f, 1.85f) }, 14);
            }
            // Round 541 (Bruno: "take a look at this supercomputer object sticking out in the garden"): the server room G17 stands in the
            // garden's south-west corner (plan x 44 to 46.15, z -15.85 and south). Its walls have faces only inside, so from the hall its racks
            // stood in the garden. A taller hedge wraps its north and east sides, and the west and south hedges stop at it.
            Hedge(43.6f, 44.6f, -0.2f, -15.0f, 4.2f); // west, before the kitchen's outer wall, to G17
            Hedge(43.6f, 47.0f, -15.0f, -15.8f, 3.4f); // round G17: its north side
            Hedge(46.2f, 47.0f, -15.0f, -17.4f, 3.4f); // round G17: its east side
            Hedge(47.0f, 66.6f, -16.6f, -17.4f, 3.0f); // south, from G17
            Hedge(64.9f, 65.7f, -0.2f, -17.4f, 3.0f); // east
            box.Put(group, "G18_garden_hedges", hedge, true);

            // Two lamp posts by the cross path: black iron, a warm globe.
            var posts = new Mesh399(1f);
            var globes = new Mesh399(1f);
            foreach (float x in new[] { 50.4f, 52.8f })
            {
                Vector3 b = new Vector3(x, 0f, -8.6f);
                posts.Rod(b, b + Vector3.up * 0.12f, 0.12f, 0.1f, 12);
                posts.Rod(b, b + Vector3.up * 2.3f, 0.045f, 0.035f, 10);
                posts.Rod(b + Vector3.up * 2.28f, b + Vector3.up * 2.36f, 0.09f, 0.09f, 12);
                globes.Sphere(b + Vector3.up * 2.55f, 0.2f, 14, 9);
            }
            posts.Put(group, "G18_garden_posts", iron, true);
            globes.Put(group, "G18_garden_globes", globe, false);

            // The far trees and the evening sky (T72 backdrop_1, the hedge band cut off), and the plain sky above it.
            Material trees = Sky("garden_backdrop", "T_G18_garden_backdrop", new Color(0.86f, 0.88f, 0.95f));
            var back = new Mesh399(1f);
            const float bx0 = 31f, bx1 = 81f, by0 = 1.6f, bz = -19.5f;
            float by1 = by0 + (bx1 - bx0) * 568f / 2048f;
            back.Quad(new Vector3(bx0, by0, bz), new Vector3(bx1, by0, bz), new Vector3(bx1, by1, bz), new Vector3(bx0, by1, bz), Vector3.forward);
            back.Put(group, "G18_garden_backdrop", trees, false);
            GameObject bg = group.transform.Find("R399_G18_garden_backdrop_Model").gameObject;
            FitUV(bg.GetComponent<MeshFilter>().sharedMesh);
            var top = new Mesh399(1f);
            top.Quad(new Vector3(bx0, by1 - 0.05f, bz), new Vector3(bx1, by1 - 0.05f, bz), new Vector3(bx1, by1 + 30f, bz - 8f), new Vector3(bx0, by1 + 30f, bz - 8f), Vector3.forward);
            top.Put(group, "G18_garden_sky", Sky("garden_sky", null, new Color(0.2f, 0.4f, 0.62f)), false);
        }

        /// <summary>The backdrop's UVs from metres to 0..1: one picture over the whole quad.</summary>
        private static void FitUV(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            float minX = v.Min(p => p.x), maxX = v.Max(p => p.x), minY = v.Min(p => p.y), maxY = v.Max(p => p.y);
            mesh.uv = v.Select(p => new Vector2((p.x - minX) / (maxX - minX), (p.y - minY) / (maxY - minY))).ToArray();
            EditorUtility.SetDirty(mesh);
        }

        // ── The hall: up-lights on the black walls, a trimmed tree by the window ──

        /// <summary>
        /// The bare black walls (the compare of T72, item 3): brass up-lights as on the walls of the foyer concept, warm pools under the
        /// mezzanine and on the west wall, away from the glass doors and the kitchen door. A trimmed tree in the stock planter (T54, the
        /// planters of G2) in the corner east of the window, off the lanes of the fight; its pot is solid to 1.1 m as in G2.
        /// </summary>
        private static void Hall(GameObject root, GameObject group)
        {
            Material brass = Act1Art.LitColour("g18_sconce_brass", new Color(0.86f, 0.68f, 0.36f), 0.7f, 0.85f);
            Material glow = Act1Art.Emissive("g18_sconce_glow", new Color(1f, 0.78f, 0.5f), 2.4f);
            var cups = new Mesh399(1f);
            var tops = new Mesh399(1f);
            GameObject lights = MenuLoopSetup.EnsureChild(root, "[Lights]");
            const float face = 0.15f, y = 2.2f; // the inner face of the walls (DemoRoom.Wall / 2), the cup height
            var spots = new List<(Vector3 at, Vector3 out_)>();
            foreach (float x in new[] { 36.7f, 38.9f, 43.4f }) spots.Add((new Vector3(x, y, face), Vector3.forward));
            foreach (float z in new[] { 6.6f, 9.0f, 11.4f }) spots.Add((new Vector3(35f + face, y, z), Vector3.right));
            int k = 0;
            foreach ((Vector3 at, Vector3 o) in spots)
            {
                Vector3 c = at + o * 0.16f;
                cups.Box(at + o * 0.015f + Vector3.up * 0.02f, new Vector3(Mathf.Abs(o.z) > 0.5f ? 0.12f : 0.03f, 0.3f, Mathf.Abs(o.x) > 0.5f ? 0.12f : 0.03f));
                cups.Rod(at + o * 0.02f, c, 0.018f, 0.018f, 8);
                cups.Lathe(c + Vector3.down * 0.12f, new[] { new Vector2(0.03f, 0f), new Vector2(0.07f, 0.06f), new Vector2(0.14f, 0.2f), new Vector2(0.15f, 0.22f) }, 18);
                tops.Disc(c + Vector3.up * 0.095f, 0.135f, Vector3.up, 18);
                GameObject go = MenuLoopSetup.EnsureChild(lights, $"Fill_G18_sconce_{k++}");
                go.transform.position = c + Vector3.up * 0.45f + o * 0.05f;
                Light l = MenuLoopSetup.EnsureComponent<Light>(go);
                l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.46f); l.intensity = 1.0f; l.range = 2.4f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
            }
            cups.Put(group, "G18_sconces", brass, false);
            tops.Put(group, "G18_sconce_glow", glow, false);

            GameObject tree = Act1Details.Stock(group, "planter", "G18_Window_Planter", new Vector3(57.85f, 0f, 0.75f), Quaternion.identity, 0f);
            if (tree != null)
            {
                Bounds b = Act1Audit.Bounds(tree);
                var box = tree.AddComponent<BoxCollider>();
                box.center = tree.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y + 0.55f, b.center.z));
                box.size = new Vector3(b.size.x, 1.1f, b.size.z);
                Debug.Log($"[T72] the planter: {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m at {b.center}");
            }
        }
    }
}
#endif
