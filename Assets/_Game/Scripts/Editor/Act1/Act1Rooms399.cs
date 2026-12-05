#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Combat;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Editor.Destruction;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The rooms of round 399 (Bruno's walk of 2026-11-25): the landing H6 from the X-Men 2 references, the comms closet G9b with the hall
    /// of cubes behind its glass, the main entrance G13b with its glass block roof and the lockdown, the larger chapel G4, the Dining Hall
    /// G18 from its references, and the bonsai of handprints of G3. Lower runs at the plan place, before the rooms of floor 1 move down;
    /// Upper runs after the art of floor 2. The shapes are built (Mesh399), the surfaces are the T52 ones and tools/fx/surfaces399.py.
    /// </summary>
    public static class Act1Rooms399
    {
        public const string Art = "Assets/_Game/Art/Rooms/R399";

        public static void Lower(Dictionary<string, DemoRoom> rooms)
        {
            Surfaces();
            if (rooms.TryGetValue("G3", out DemoRoom g3)) G3(g3);
            if (rooms.TryGetValue("G4", out DemoRoom g4)) G4(g4);
            if (rooms.TryGetValue("G9b", out DemoRoom g9b)) G9b(g9b);
            if (rooms.TryGetValue("G13b", out DemoRoom g13b)) G13b(g13b);
            if (rooms.TryGetValue("G16", out DemoRoom g16)) GratingBed(g16, 19.4f, 20.6f);
            if (rooms.TryGetValue("G18", out DemoRoom g18)) G18(g18);
            Debug.Log("[Act1Rooms399] G3, G4, G9b, G13b, G16 (the bed under the grating), G18");
        }

        public static void Upper(Dictionary<string, DemoRoom> rooms)
        {
            Surfaces();
            if (rooms.TryGetValue("H6", out DemoRoom h6)) H6(h6);
            Debug.Log("[Act1Rooms399] H6");
        }

        // ── Materials and helpers ────────────────────────────────────

        private static void Surfaces()
        {
            SharedSurfaces.BuildOne("steel_grating");
            SharedSurfaces.BuildOne("glass_block");
            Directory.CreateDirectory(Art);
        }

        private static Material Lit(string name, Color c, float smooth, float metal = 0f, string map = null, string normal = null)
        {
            string path = $"{Art}/M_R399_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (map != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{map}.png"));
            if (normal != null)
            {
                string np = $"{Art}/{normal}.png";
                if (AssetImporter.GetAtPath(np) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(np));
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Glow(string name, Color c, float strength, string map = null)
        {
            Material m = Lit("glow_" + name, Color.black, 0.2f);
            m.SetColor("_EmissionColor", c * strength);
            if (map != null) m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{map}.png"));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>An unlit see-through material (a shaft of light: additive; a lettering: alpha).</summary>
        private static Material Veil(string name, Color c, string map, bool additive)
        {
            string path = $"{Art}/M_R399_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            string tp = $"{Art}/{map}.png";
            if (AssetImporter.GetAtPath(tp) is TextureImporter ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material White => Act1Art.Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");
        private static Material Chrome => Act1Art.Surface("chrome");

        private static GameObject Shell(DemoRoom r) => MenuLoopSetup.EnsureChild(r.Room, "[R399]");

        /// <summary>Hides the greybox look of a thing; its colliders and its part in the game stay.</summary>
        private static void Hide(DemoRoom r, params string[] starts)
        {
            foreach (Renderer x in r.Root.GetComponentsInChildren<Renderer>(true))
                if (starts.Any(s => x.name.StartsWith(s) || HasAncestor(x.transform, s, r.Root.transform)) && !x.name.StartsWith("R399_")) x.enabled = false;
        }

        private static bool HasAncestor(Transform t, string start, Transform stop)
        {
            for (Transform p = t.parent; p != null && p != stop; p = p.parent) if (p.name.StartsWith(start)) return true;
            return false;
        }

        private static Light Fill(DemoRoom r, string name, Vector3 at, Color colour, float intensity, float range)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            GameObject go = MenuLoopSetup.EnsureChild(root, name);
            go.transform.position = at;
            Light l = MenuLoopSetup.EnsureComponent<Light>(go);
            l.type = LightType.Point;
            l.color = colour; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        private static void Washer(DemoRoom r, string id, Vector3 ceiling, Vector3 target, Color colour, float intensity, float angle, float range)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            BreakableAssets.Lamp(root, id, ceiling, colour, intensity, angle, range, Quaternion.LookRotation((target - ceiling).normalized, Vector3.forward), new Vector3(0.18f, 0.03f, 0.18f),
                Act1Art.Emissive("washer_" + ColorUtility.ToHtmlStringRGB(colour), colour, 2.4f));
        }

        private static GameObject Prefab(string thing) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{thing}/PF_Shared_{thing}.prefab");

        private static string FirstPrefab(params string[] things) => things.FirstOrDefault(t => Prefab(t) != null);

        private static Transform Find(DemoRoom r, string name) => r.Root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>A prop she lifts with mk_orzabal: a box collider, the prop target, its place in the saves, out of the NavMesh bake.</summary>
        internal static GameObject Movable(GameObject parent, string name, Vector3 foot, Quaternion turn, Vector3 size, string thing)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.SetPositionAndRotation(foot + Vector3.up * size.y * 0.5f, turn);
            root.AddComponent<BoxCollider>().size = size;
            LockOnTargetable target = root.AddComponent<LockOnTargetable>();
            var so = new SerializedObject(target);
            so.FindProperty("fallbackHeight").floatValue = 0f;
            so.FindProperty("isProp").boolValue = true;
            so.FindProperty("heavy").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<MovableProp>();
            PropAssets.OutOfTheBake(root, Vector3.zero, size);
            GameObject model = Act1Details.Stock(root, thing, name + "_Model", foot, turn, 0f);
            if (model != null) foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            return root;
        }

        /// <summary>The way the back of a chair model looks in its own space: where its points over 60 % of its height lie.</summary>
        private static Vector3 BackOf(GameObject prefab)
        {
            Vector3 sum = Vector3.zero;
            Bounds all = new Bounds();
            bool first = true;
            var pts = new List<Vector3>();
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(mf.sharedMesh))
                {
                    using (var v = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
                    {
                        data[0].GetVertices(v);
                        Matrix4x4 m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        for (int i = 0; i < v.Length; i++)
                        {
                            Vector3 p = m.MultiplyPoint3x4(v[i]);
                            pts.Add(p);
                            if (first) { all = new Bounds(p, Vector3.zero); first = false; } else all.Encapsulate(p);
                        }
                    }
                }
            }
            int n = 0;
            foreach (Vector3 p in pts) if (p.y > all.min.y + all.size.y * 0.65f) { sum += p - all.center; n++; }
            sum.y = 0f;
            return n == 0 || sum.sqrMagnitude < 1e-6f ? Vector3.back : sum.normalized;
        }

        // ── G16: the bed under the grating ───────────────────────────

        /// <summary>The floor of the riser room is a cutout grating now: 45 cm under it a dark slab and steel joists, not the void. The gap has its own pit.</summary>
        private static void GratingBed(DemoRoom r, float gap0, float gap1)
        {
            Demo.RoomSpec s = r.Spec;
            const float w = DemoRoom.Wall * 0.5f, y = -0.45f;
            var slab = new Mesh399(2.4f);
            var joists = new Mesh399(1f);
            foreach ((float a, float b) in new[] { (s.X0 + w, gap0), (gap1, s.X1 - w) })
            {
                slab.Quad(new Vector3(a, y, s.Z0 + w), new Vector3(b, y, s.Z0 + w), new Vector3(b, y, s.Z1 - w), new Vector3(a, y, s.Z1 - w), Vector3.up);
                for (float x = a + 0.3f; x < b; x += 0.9f) joists.Box(new Vector3(x, -0.12f, (s.Z0 + s.Z1) * 0.5f), new Vector3(0.06f, 0.2f, s.Depth - 2f * w));
            }
            slab.Put(Shell(r), s.Id + "_bed", Act1Art.Surface("concrete_floor", s.Id, new Color(0.22f, 0.22f, 0.23f), null, "bed"), false);
            joists.Put(Shell(r), s.Id + "_joists", Act1Art.Surface("painted_steel", s.Id, new Color(0.2f, 0.2f, 0.21f), null, "joist"), false);
        }

        // ── G3: the bonsai of handprints ─────────────────────────────

        private static void G3(DemoRoom r)
        {
            Demo.RoomSpec s = r.Spec;
            float wall = s.Z1 - DemoRoom.Wall * 0.5f, mid = (s.X0 + s.X1) * 0.5f;
            Hide(r, "Donor_Wall"); // the pink box: its thin collider stays, the granite of the wall shows
            Material granite = Act1Art.Surface("granite_black", "G3", new Color(0.8f, 0.8f, 0.84f), null, "plinth");
            var plinth = new Mesh399(2f);
            plinth.Box(new Vector3(mid, 0.29f, wall - 0.19f), new Vector3(7.6f, 0.58f, 0.38f));
            plinth.Box(new Vector3(mid, 0.59f, wall - 0.2f), new Vector3(7.7f, 0.03f, 0.42f));
            GameObject p = plinth.Put(r.Props, "G3_plinth", granite);
            BoxCollider pc = p.AddComponent<BoxCollider>();
            pc.center = p.transform.InverseTransformPoint(new Vector3(mid, 0.3f, wall - 0.19f));
            pc.size = new Vector3(7.6f, 0.6f, 0.38f);
            var chrome = new Mesh399(1f);
            foreach (float x in new[] { s.X0 + 0.42f, s.X1 - 0.42f })
            {
                chrome.Lathe(new Vector3(x, 0f, wall - 0.26f), new[] { new Vector2(0.24f, 0f), new Vector2(0.24f, 0.12f), new Vector2(0.17f, 0.2f), new Vector2(0.17f, s.Height - 0.2f), new Vector2(0.24f, s.Height - 0.1f), new Vector2(0.24f, s.Height) }, 18);
                for (int k = 0; k < 18; k++)
                {
                    float f = k / 18f * 2f * Mathf.PI;
                    Vector3 d = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * 0.17f;
                    chrome.Rod(new Vector3(x, 0.2f, wall - 0.26f) + d, new Vector3(x, s.Height - 0.2f, wall - 0.26f) + d, 0.018f, 0.018f, 5, false);
                }
            }
            chrome.Put(r.Props, "G3_columns", Chrome);

            // The tree (tools/fx/bonsai_blender.py): 551 palms of a real hand, the twisting trunk, in relief on the granite.
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/G3_bonsai.bytes");
            if (data == null) { Debug.LogError("[Act1Rooms399] no G3_bonsai.bytes: run tools/fx/bonsai_blender.py"); return; }
            Material[] mats =
            {
                Lit("bonsai_bark", new Color(0.42f, 0.37f, 0.4f), 0.42f, 0f, "T_G3_bark_BaseColor", "T_G3_bark_Normal"),
                Lit("bonsai_palm_a", new Color(1f, 0.86f, 0.94f), 0.28f, 0f, "T_G3_palm_BaseColor"),
                Lit("bonsai_palm_b", new Color(0.86f, 0.68f, 0.8f), 0.28f, 0f, "T_G3_palm_BaseColor"),
                Lit("bonsai_palm_c", new Color(1f, 0.95f, 0.98f), 0.28f, 0f, "T_G3_palm_BaseColor"),
            };
            var root = new GameObject("Donor_Tree_Model");
            root.transform.SetParent(r.Props.transform, false);
            root.transform.position = new Vector3(mid, 0.6f, wall - 0.005f);
            int tris = 0;
            using (var br = new BinaryReader(new MemoryStream(data.bytes)))
            {
                int parts = br.ReadInt32();
                for (int k = 0; k < parts; k++)
                {
                    int vc = br.ReadInt32(), ic = br.ReadInt32();
                    Vector3[] V() { var a = new Vector3[vc]; for (int i = 0; i < vc; i++) a[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); return a; }
                    Vector3[] v = V(), nn = V();
                    var uv = new Vector2[vc];
                    for (int i = 0; i < vc; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    var idx = new int[ic];
                    for (int i = 0; i < ic; i++) idx[i] = br.ReadInt32();
                    string path = $"{Art}/SM_G3_bonsai_{k}.asset";
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    bool fresh = mesh == null;
                    if (fresh) mesh = new Mesh { name = $"SM_G3_bonsai_{k}" }; else mesh.Clear();
                    mesh.indexFormat = vc > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                    mesh.vertices = v; mesh.normals = nn; mesh.uv = uv; mesh.triangles = idx;
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                    var go = new GameObject($"Donor_Tree_Part_{k}");
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mats[k];
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                    tris += ic / 3;
                }
            }
            // The washers of the concept: a row of small downlights on the tree, and a violet glow from the floor behind the bench.
            for (int k = 0; k < 5; k++)
            {
                float x = mid - 3f + k * 1.5f;
                Washer(r, $"Lamp_G3_wash_{k}", new Vector3(x, s.Height, wall - 1.5f), new Vector3(x, 1.9f, wall), k % 2 == 0 ? new Color(1f, 0.88f, 0.95f) : new Color(0.92f, 0.8f, 1f), 13f, 74f, 6f);
            }
            foreach (float x in new[] { mid - 2.6f, mid + 2.6f }) Fill(r, $"Fill_G3_{x:0}", new Vector3(x, 0.5f, wall - 1.1f), new Color(0.5f, 0.32f, 1f), 1.5f, 3.6f);
            Act1Art.Changes.Add($"G3\tDonor_Wall\tthe pink box -> the bonsai of handprints in relief (551 palms, {tris} triangles) on the black granite, a plinth, two fluted columns, five washers (round 399)");
        }

        // ── G4: the chapel ───────────────────────────────────────────

        private static void G4(DemoRoom r)
        {
            Demo.RoomSpec s = r.Spec;
            Vector3 c = DemoPublic.ChapelCentre;
            float h = s.Height, R = DemoPublic.ChapelRadius;
            GameObject shell = Shell(r);
            Hide(r, "Chapel_Panel_", "Altar_Step_", "Screen_Flake_");
            // The round wall in the dark stone blocks, open at the way in.
            Material stone = Act1Art.Surface("stone_block", "G4", new Color(0.62f, 0.6f, 0.58f), null, "ring");
            var ring = new Mesh399(1.6f);
            const float way = 196.7f, half = 14f;
            ring.Lathe(c, new[] { new Vector2(R - 0.07f, 0f), new Vector2(R - 0.07f, h) }, 64, way + half, way - half + 360f, inward: true);
            ring.Put(shell, "G4_ring", stone);
            var dark = new Mesh399(1f);
            dark.Lathe(c, new[] { new Vector2(R - 0.12f, 0f), new Vector2(R - 0.12f, 0.16f), new Vector2(R - 0.07f, 0.18f) }, 64, way + half, way - half + 360f, inward: true);
            dark.Put(shell, "G4_skirting", Act1Art.LitColour("skirting_black", new Color(0.05f, 0.05f, 0.055f), 0.5f), false);
            // The altar: the T54 model shows; its block is the only tall solid (the steps are three low discs she walks on).
            Transform altar = Find(r, "Altar");
            if (altar != null)
            {
                altar.SetPositionAndRotation(c + Vector3.up * 0.95f, Quaternion.identity);
                Vector3 ps = altar.parent.lossyScale;
                altar.localScale = new Vector3(1.8f / ps.x, 1f / ps.y, 0.88f / ps.z);
                BoxCollider box = altar.GetComponent<BoxCollider>();
                if (box != null) { box.center = Vector3.zero; box.size = Vector3.one; box.enabled = true; }
            }
            // The screen of brass flakes (Bertoia, the concept G04_chapel_1), from the skylight to the steps.
            var flakes = new Mesh399(1f);
            var random = new System.Random(93);
            float Rnd(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int k = 0; k < 44; k++)
            {
                float x = -1.75f + 3.5f * k / 43f, z = 1.82f + Rnd(-0.14f, 0.14f);
                flakes.Box(c + new Vector3(x, (0.6f + h) * 0.5f, z), new Vector3(0.006f, h - 0.6f, 0.006f));
                int n = random.Next(9, 15);
                for (int j = 0; j < n; j++)
                    flakes.Box(c + new Vector3(x + Rnd(-0.03f, 0.03f), Rnd(0.75f, h - 0.35f), z), new Vector3(Rnd(0.06f, 0.13f), Rnd(0.04f, 0.09f), 0.008f), Quaternion.Euler(Rnd(-12f, 12f), Rnd(-40f, 40f), Rnd(-8f, 8f)));
            }
            flakes.Put(r.Props, "G4_screen", Lit("bertoia_brass", new Color(0.9f, 0.7f, 0.34f), 0.72f, 0.85f));
            // The light well: a white rim, the lit disc over it, the shaft.
            var rim = new Mesh399(1f);
            rim.Lathe(c, new[] { new Vector2(1.5f, h), new Vector2(1.5f, h - 0.5f), new Vector2(1.42f, h - 0.52f), new Vector2(1.32f, h - 0.5f) }, 40);
            rim.Lathe(c, new[] { new Vector2(1.32f, h - 0.5f), new Vector2(1.32f, h) }, 40, 0f, 360f, inward: true);
            rim.Put(shell, "G4_rim", White);
            Hide(r, "Chapel_Skylight");
            var sky = new Mesh399(1f);
            sky.Disc(c + Vector3.up * (h - 0.05f), 1.32f, Vector3.down, 40);
            sky.Put(shell, "G4_sky", Glow("chapel_sky", new Color(1f, 0.97f, 0.88f), 2.6f), false);
            var shaft = new Mesh399(h - 0.5f);
            foreach ((float top, float foot) in new[] { (1.3f, 2.1f), (1.16f, 1.85f), (1.02f, 1.6f), (0.86f, 1.34f), (0.68f, 1.05f), (0.48f, 0.75f), (0.25f, 0.4f) })
                shaft.Lathe(c, new[] { new Vector2(foot, 0.45f), new Vector2(top, h - 0.05f) }, 32);
            GameObject sh = shaft.Put(shell, "G4_shaft", Veil("chapel_shaft", new Color(1f, 0.96f, 0.86f, 0.016f), "T_R399_shaft", true), false);
            sh.isStatic = false;
            Washer(r, "Lamp_G4_shaft", c + Vector3.up * (h - 0.02f), c, new Color(1f, 0.96f, 0.86f), 15f, 46f, 9f);
            Fill(r, "Fill_G4_altar", c + Vector3.up * 2.2f, new Color(1f, 0.94f, 0.82f), 1.2f, 5.5f);
            // The pews, of dark walnut: a seat, a back, two ends.
            var wood = new Mesh399(1.2f);
            foreach (Transform pew in r.Props.transform.Cast<Transform>().Where(t => t.name.StartsWith("Pew_")).ToList())
            {
                Vector3 foot = new Vector3(pew.position.x, 0f, pew.position.z);
                Quaternion q = Quaternion.Euler(0f, pew.eulerAngles.y, 0f);
                wood.Box(foot + q * new Vector3(0f, 0.44f, 0.02f), new Vector3(1.4f, 0.05f, 0.42f), q);
                wood.Box(foot + q * new Vector3(0f, 0.7f, -0.2f), new Vector3(1.4f, 0.46f, 0.05f), q * Quaternion.Euler(-8f, 0f, 0f));
                wood.Box(foot + q * new Vector3(0f, 0.24f, -0.12f), new Vector3(1.3f, 0.3f, 0.04f), q);
                foreach (float x in new[] { -0.72f, 0.72f })
                {
                    wood.Box(foot + q * new Vector3(x, 0.3f, 0f), new Vector3(0.06f, 0.6f, 0.46f), q);
                    wood.Box(foot + q * new Vector3(x, 0.74f, -0.16f), new Vector3(0.06f, 0.36f, 0.14f), q);
                    wood.Box(foot + q * new Vector3(x, 0.62f, 0.02f), new Vector3(0.08f, 0.04f, 0.44f), q);
                }
                foreach (Renderer x in pew.GetComponentsInChildren<Renderer>(true)) x.enabled = false;
            }
            wood.Put(r.Props, "G4_pews", Act1Art.Surface("wood_veneer", "G4", new Color(0.46f, 0.34f, 0.26f), null, "pew"));
            Candles(r, "Chapel_Candles");
            Act1Art.Changes.Add("G4\tthe chapel\t8 x 8 m -> 11 x 11 m, 6 m high, ring 5.2 m; the altar block alone is tall (the old collider was a 4.4 m cube), walkable steps, seven pews, the brass screen, the light well and its shaft, three more cameras (round 399)");
        }

        /// <summary>The final candle stand, when its prefab is in the project; else the built boxes stay.</summary>
        private static void Candles(DemoRoom r, string name)
        {
            string thing = FirstPrefab("candelabrum", "candle_stand");
            Transform foot = Find(r, name + "_Foot");
            if (thing == null || foot == null) return;
            Vector3 at = new Vector3(foot.position.x, 0f, foot.position.z);
            Hide(r, name + "_");
            GameObject model = Act1Details.Stock(r.Props, thing, name + "_Model", at, Quaternion.identity, 0f);
            if (model == null) return;
            float top = Act1Audit.Bounds(model).max.y;
            Fill(r, "Fill_" + name, at + Vector3.up * (top + 0.15f), new Color(1f, 0.72f, 0.38f), 1.1f, 3.2f);
        }

        // ── G9b: the comms closet ────────────────────────────────────

        private static void G9b(DemoRoom r)
        {
            Demo.RoomSpec s = r.Spec;
            const float w = DemoRoom.Wall * 0.5f;
            float face = s.Z0 + w, x0 = s.X0 + w, x1 = s.X1 - w, mid = (x0 + x1) * 0.5f, sill = 0.78f, head = 2.72f;
            GameObject shell = Shell(r);
            // The glass: the south face of the closet goes, a sill, a head, three panes in steel.
            Transform surfaces = r.Room.transform.Find("[Surfaces]");
            if (surfaces != null)
                foreach (Transform t in surfaces.Cast<Transform>().Where(t => t.name.StartsWith("Face_Wall_S") || t.name.StartsWith("Skirting_S")).ToList()) Object.DestroyImmediate(t.gameObject);
            Material wall = Act1Art.Surface("painted_plaster", "G9b", new Color(0.7f, 0.72f, 0.82f));
            Material steel = Act1Art.Surface("painted_steel", "G9b", new Color(0.46f, 0.48f, 0.56f), null, "frame");
            var plaster = new Mesh399(2f);
            plaster.Quad(new Vector3(x0, 0f, face + 0.002f), new Vector3(x1, 0f, face + 0.002f), new Vector3(x1, sill, face + 0.002f), new Vector3(x0, sill, face + 0.002f), Vector3.forward);
            plaster.Quad(new Vector3(x0, head, face + 0.002f), new Vector3(x1, head, face + 0.002f), new Vector3(x1, s.Height, face + 0.002f), new Vector3(x0, s.Height, face + 0.002f), Vector3.forward);
            plaster.Put(shell, "G9b_wall", wall, false);
            var frame = new Mesh399(1.2f);
            frame.Box(new Vector3(mid, sill, face), new Vector3(x1 - x0, 0.08f, 0.16f));
            frame.Box(new Vector3(mid, head, face), new Vector3(x1 - x0, 0.1f, 0.14f));
            for (int k = 0; k <= 3; k++) frame.Box(new Vector3(Mathf.Lerp(x0 + 0.03f, x1 - 0.03f, k / 3f), (sill + head) * 0.5f, face), new Vector3(0.06f, head - sill, 0.1f));
            frame.Put(shell, "G9b_frame", steel);
            var pane = new Mesh399(1f);
            pane.Quad(new Vector3(x0, sill, face - 0.02f), new Vector3(x1, sill, face - 0.02f), new Vector3(x1, head, face - 0.02f), new Vector3(x0, head, face - 0.02f), Vector3.forward);
            GlorifiedBody.Editor.Destruction.GlassPanes.SealedWindow(pane.Put(shell, "G9b_glass", Act1Art.GlassMaterial(), false)); // round 492: on the window helper
            // The desk under the glass, the width of the closet: the three PCs stand on it, each over its UPS unit.
            var desk = new Mesh399(1.2f);
            desk.Box(new Vector3(mid, 0.73f, face + 0.24f), new Vector3(3.1f, 0.04f, 0.48f));
            foreach (float x in new[] { mid - 1.5f, mid, mid + 1.5f }) desk.Box(new Vector3(x, 0.36f, face + 0.22f), new Vector3(0.05f, 0.7f, 0.4f));
            GameObject deskObj = desk.Put(r.Props, "G9b_desk", Act1Art.Surface("wood_veneer", "G9b", new Color(0.62f, 0.56f, 0.5f), null, "desk"));
            BoxCollider dc = deskObj.AddComponent<BoxCollider>();
            dc.center = deskObj.transform.InverseTransformPoint(new Vector3(mid, 0.375f, face + 0.24f));
            dc.size = new Vector3(3.1f, 0.75f, 0.48f);
            // The 19 inch racks at the boxes of the plan.
            foreach (string name in new[] { "Rack_N", "Rack_E" })
            {
                Transform t = Find(r, name);
                if (t == null) continue;
                Transform body = t.Find("Intact/Body") ?? t;
                Renderer br = body.GetComponent<Renderer>();
                if (br == null) continue;
                Bounds b = br.bounds;
                br.enabled = false;
                Racks(r, name, b, name == "Rack_N" ? Vector3.back : Vector3.left);
            }
            Backdrop(r, x0, x1, face);
            Act1Art.Changes.Add("G9b\tRack_N, Rack_E\tthe cube racks (1.9 m square, over the UPS units) -> 19 inch racks at the boxes; the south wall a glass with the hall of supercomputers behind it (CameraBackdrop); a desk with the three PCs, the UPS units in front of it (round 399)");
        }

        private static void Racks(DemoRoom r, string name, Bounds b, Vector3 front)
        {
            bool alongX = Mathf.Abs(front.z) > 0.5f;
            float len = alongX ? b.size.x : b.size.z, depth = alongX ? b.size.z : b.size.x;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.6f));
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Quaternion q = Quaternion.LookRotation(-front);
            var steel = new Mesh399(1.2f); var units = new Mesh399(1f); var green = new Mesh399(1f); var amber = new Mesh399(1f); var cable = new Mesh399(1f);
            var random = new System.Random(name.GetHashCode() & 0xffff);
            for (int k = 0; k < n; k++)
            {
                Vector3 c = b.center + along * ((k + 0.5f) / n - 0.5f) * len;
                float wide = len / n - 0.02f, y0 = b.min.y, h = b.size.y;
                foreach (float sx in new[] { -1f, 1f }) steel.Box(c + along * sx * (wide * 0.5f - 0.02f), alongX ? new Vector3(0.04f, h, depth) : new Vector3(depth, h, 0.04f));
                steel.Box(new Vector3(c.x, b.max.y - 0.02f, c.z), alongX ? new Vector3(wide, 0.04f, depth) : new Vector3(depth, 0.04f, wide));
                steel.Box(new Vector3(c.x, y0 + 0.06f, c.z), alongX ? new Vector3(wide, 0.12f, depth) : new Vector3(depth, 0.12f, wide));
                steel.Box(c - front * (depth * 0.5f - 0.02f), alongX ? new Vector3(wide, h, 0.02f) : new Vector3(0.02f, h, wide));
                for (float y = y0 + 0.16f; y < b.max.y - 0.14f;)
                {
                    float uh = random.Next(3) == 0 ? 0.18f : 0.089f;
                    Vector3 u = new Vector3(c.x, y + uh * 0.5f, c.z) + front * (depth * 0.5f - 0.1f);
                    units.Box(u, alongX ? new Vector3(wide - 0.1f, uh - 0.008f, 0.12f) : new Vector3(0.12f, uh - 0.008f, wide - 0.1f));
                    int leds = random.Next(2, 7);
                    for (int j = 0; j < leds; j++)
                        (random.Next(4) == 0 ? amber : green).Box(u + front * 0.062f + along * (-wide * 0.36f + j * 0.035f) + Vector3.up * (uh * 0.2f), Vector3.one * 0.011f);
                    if (random.Next(3) == 0) cable.Rod(u + front * 0.07f + along * 0.1f, u + front * 0.1f + along * 0.18f + Vector3.down * 0.12f, 0.008f, 0.008f, 5, false);
                    y += uh + 0.012f;
                }
            }
            GameObject holder = MenuLoopSetup.EnsureChild(r.Props, name + "_Model");
            steel.Put(holder, "G9b_" + name, Act1Art.Surface("painted_steel", "G9b", new Color(0.3f, 0.31f, 0.36f), null, "rack"));
            units.Put(holder, "G9b_" + name + "_units", Lit("rack_unit", new Color(0.1f, 0.105f, 0.115f), 0.4f));
            green.Put(holder, "G9b_" + name + "_green", Glow("rack_green", new Color(0.3f, 1f, 0.4f), 1.8f), false);
            amber.Put(holder, "G9b_" + name + "_amber", Glow("rack_amber", new Color(1f, 0.6f, 0.15f), 1.8f), false);
            if (cable.Triangles > 0) cable.Put(holder, "G9b_" + name + "_cable", Lit("rack_cable", new Color(0.2f, 0.3f, 0.6f), 0.3f), false);
        }

        /// <summary>The hall behind the glass (the concept G09b_dark_room_v2_1): four files of cubes to the far dark, a glossy floor, strips of light. Off the map, so it draws only for a camera of the closet.</summary>
        private static void Backdrop(DemoRoom r, float x0, float x1, float face)
        {
            GameObject prefab = Prefab("server_rack");
            GameObject old = r.Root.transform.Find("[Backdrop]") != null ? r.Root.transform.Find("[Backdrop]").gameObject : null;
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("[Backdrop]");
            root.transform.SetParent(r.Root.transform, false);
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(root).ignoreFromBuild = true;
            float mid = (x0 + x1) * 0.5f, near = face - 0.35f, far = face - 40f, left = mid - 7.5f, right = mid + 7.5f, top = 4.2f;
            var floor = new Mesh399(1.2f);
            floor.Quad(new Vector3(left, -0.02f, near), new Vector3(right, -0.02f, near), new Vector3(right, -0.02f, far), new Vector3(left, -0.02f, far), Vector3.up);
            floor.Put(root, "G9b_hall_floor", Act1Art.Surface("raised_floor", "G9b", new Color(0.2f, 0.21f, 0.26f), 0.82f, "hall"), false);
            var black = new Mesh399(2.4f);
            black.Quad(new Vector3(left, top, near), new Vector3(right, top, near), new Vector3(right, top, far), new Vector3(left, top, far), Vector3.down);
            black.Quad(new Vector3(left, 0f, near), new Vector3(left, 0f, far), new Vector3(left, top, far), new Vector3(left, top, near), Vector3.right);
            black.Quad(new Vector3(right, 0f, near), new Vector3(right, 0f, far), new Vector3(right, top, far), new Vector3(right, top, near), Vector3.left);
            black.Quad(new Vector3(left, 0f, far), new Vector3(right, 0f, far), new Vector3(right, top, far), new Vector3(left, top, far), Vector3.forward);
            black.Put(root, "G9b_hall_shell", Act1Art.Surface("black_panel", "G9b", new Color(0.14f, 0.14f, 0.2f), null, "hall"), false);
            var strip = new Mesh399(1f);
            foreach (float x in new[] { mid - 5.2f, mid, mid + 5.2f })
                for (float z = near - 2f; z > far; z -= 5f) strip.Box(new Vector3(x, top - 0.04f, z), new Vector3(0.12f, 0.04f, 2.2f));
            strip.Put(root, "G9b_hall_strips", Glow("hall_strip", new Color(0.5f, 0.55f, 1f), 0.8f), false);
            int cubes = 0;
            if (prefab != null)
                foreach (float x in new[] { -5.4f, -2.5f, 2.5f, 5.4f })
                    for (int k = 0; k < 12; k++)
                    {
                        float z = near - 2.6f - k * 3f;
                        var cube = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                        cube.name = $"Hall_Cube_{cubes++}";
                        cube.transform.SetParent(root.transform, false);
                        cube.transform.position = new Vector3(mid + x, 0f, z);
                        foreach (Collider c in cube.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                        foreach (Renderer x2 in cube.GetComponentsInChildren<Renderer>(true)) { x2.shadowCastingMode = ShadowCastingMode.Off; x2.receiveShadows = false; }
                        foreach (Transform t in cube.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
                    }
            for (int k = 0; k < 4; k++)
            {
                var go = new GameObject($"Hall_Light_{k}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(mid, 2.6f, near - 3f - k * 7f);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = k % 2 == 0 ? new Color(0.5f, 0.5f, 1f) : new Color(1f, 0.25f, 0.2f);
                l.intensity = 2.2f; l.range = 8f; l.shadows = LightShadows.None;
            }
            root.SetActive(false);
            CameraBackdrop show = MenuLoopSetup.EnsureComponent<CameraBackdrop>(r.Root);
            show.backdrop = root;
            EditorUtility.SetDirty(show);
        }

        // ── G13b: the main entrance ──────────────────────────────────

        private static void G13b(DemoRoom r)
        {
            Demo.RoomSpec s = r.Spec;
            const float w = DemoRoom.Wall * 0.5f, eave = 4.2f, ridge = 7.2f, plinth = 0.8f;
            float x0 = s.X0, x1 = s.X1, mid = (s.Z0 + s.Z1) * 0.5f, half = (s.Z1 - s.Z0) * 0.5f;
            GameObject shell = Shell(r);
            Material block = Act1Art.Surface("glass_block"), studs = Act1Art.Surface("granite_studs", "G13b");
            Hide(r, "Roof_Glass_", "Glass_Wall_", "Shutter_Slat_", "Shutter_Light_");
            // The glass block roof: both slopes, from the eaves to the ridge, in metres.
            var glass = new Mesh399(1.6f);
            foreach (float k in new[] { -1f, 1f })
            {
                Vector3 nn = new Vector3(0f, -half, -k * (ridge - eave)).normalized; // seen from below
                float ze = mid + k * half;
                glass.Quad(new Vector3(x0, eave, ze), new Vector3(x1, eave, ze), new Vector3(x1, ridge, mid), new Vector3(x0, ridge, mid), nn);
            }
            // The north and south walls: a granite plinth, then glass block to the eaves, cut at the doorways by the faces of Act1Art.Shell.
            var steel = new Mesh399(1.2f);
            Transform surfaces = r.Room.transform.Find("[Surfaces]");
            if (surfaces != null)
                foreach (RoomFace f in surfaces.GetComponentsInChildren<RoomFace>(true).ToList())
                {
                    bool n = f.name.StartsWith("Face_Wall_N"), so = f.name.StartsWith("Face_Wall_S");
                    if (f.name.StartsWith("Face_Wall_W") || f.name.StartsWith("Skirting_W")) { Object.DestroyImmediate(f.gameObject); continue; }
                    if (!n && !so) continue;
                    float cx = f.transform.position.x, z = f.transform.position.z, len = f.width;
                    Vector3 look = n ? Vector3.back : Vector3.forward;
                    float gz = z + look.z * 0.01f;
                    glass.Quad(new Vector3(cx - len * 0.5f, plinth, gz), new Vector3(cx + len * 0.5f, plinth, gz), new Vector3(cx + len * 0.5f, eave, gz), new Vector3(cx - len * 0.5f, eave, gz), look, new Vector2(cx - len * 0.5f - x0, 0f));
                    steel.Box(new Vector3(cx, plinth, gz + look.z * 0.02f), new Vector3(len, 0.06f, 0.06f));
                    steel.Box(new Vector3(cx, eave - 0.05f, gz + look.z * 0.04f), new Vector3(len, 0.14f, 0.1f));
                    f.height = plinth;
                    f.transform.position = new Vector3(cx, plinth * 0.5f, z);
                    f.Build();
                }
            GlorifiedBody.Editor.Destruction.GlassPanes.SealedWindow(glass.Put(shell, "G13b_glass", block, false)); // round 492: on the window helper
            // The mullions of the roof, under the glass, between the concrete frames.
            float side = Mathf.Sqrt(half * half + (ridge - eave) * (ridge - eave)), slope = Mathf.Atan2(ridge - eave, half) * Mathf.Rad2Deg;
            foreach (float k in new[] { -1f, 1f })
            {
                Quaternion q = Quaternion.Euler(k * slope, 0f, 0f);
                for (float x = x0 + 2f; x < x1; x += 2f) steel.Box(new Vector3(x, (eave + ridge) * 0.5f - 0.05f, mid + k * half * 0.5f), new Vector3(0.06f, 0.08f, side), q);
                foreach (float u in new[] { 0.25f, 0.5f, 0.75f })
                    steel.Box(new Vector3((x0 + x1) * 0.5f, Mathf.Lerp(eave, ridge, u) - 0.05f, mid + k * half * (1f - u)), new Vector3(x1 - x0, 0.06f, 0.06f), q);
            }
            steel.Put(shell, "G13b_mullions", Act1Art.Surface("painted_steel", "G13b", new Color(0.24f, 0.25f, 0.27f), null, "mullion"), false);
            // The gable of the west end over the shutters, in the stud panels.
            var gable = new Mesh399(2.4f);
            float gx = x0 + w + 0.01f;
            gable.Quad(new Vector3(gx, eave, s.Z0 + w), new Vector3(gx, eave, s.Z1 - w), new Vector3(gx, s.Height, s.Z1 - w), new Vector3(gx, s.Height, s.Z0 + w), Vector3.right);
            gable.Put(shell, "G13b_gable", studs, false);
            // The shutters: ribbed slats, daylight in the slots, the guide rails, a hazard band on the bottom bar.
            var slats = new Mesh399(1f);
            var day = new Mesh399(1f);
            var rails = new Mesh399(1f);
            float sx = x0 + 0.24f, zw = s.Z1 - s.Z0 - 0.6f;
            day.Quad(new Vector3(x0 + 0.16f, 0.02f, mid - zw * 0.5f), new Vector3(x0 + 0.16f, 0.02f, mid + zw * 0.5f), new Vector3(x0 + 0.16f, eave, mid + zw * 0.5f), new Vector3(x0 + 0.16f, eave, mid - zw * 0.5f), Vector3.right);
            for (float y = 0.1f; y < eave - 0.05f; y += 0.2f)
                slats.Extrude(new[] { new Vector2(0f, 0f), new Vector2(0.03f, 0.03f), new Vector2(0.045f, 0.09f), new Vector2(0.03f, 0.15f), new Vector2(0f, 0.18f) }, new Vector3(sx, y, mid - zw * 0.5f), Vector3.right, Vector3.up, new Vector3(0f, 0f, zw), Vector3.right);
            foreach (float z in new[] { mid - zw * 0.5f, mid + zw * 0.5f }) rails.Box(new Vector3(sx + 0.03f, eave * 0.5f, z), new Vector3(0.14f, eave, 0.12f));
            rails.Box(new Vector3(sx + 0.04f, eave + 0.14f, mid), new Vector3(0.36f, 0.42f, zw + 0.2f));
            rails.Box(new Vector3(sx + 0.03f, 0.06f, mid), new Vector3(0.1f, 0.12f, zw));
            slats.Put(r.Props, "G13b_shutters", Lit("shutter_steel", new Color(0.34f, 0.35f, 0.37f), 0.5f, 0.55f));
            day.Put(shell, "G13b_daylight", Glow("shutter_daylight", new Color(0.95f, 0.97f, 1f), 1.2f), false);
            rails.Put(r.Props, "G13b_rails", Act1Art.Surface("painted_steel", "G13b", new Color(0.2f, 0.2f, 0.22f), null, "rail"));
            // The lockdown: red beacons on the posts and over the shutters, and a lit board on the east wall. The words are the words of the sign (the plan): LOCKDOWN. SHELTER IN PLACE.
            Material red = Glow("lockdown_red", new Color(1f, 0.1f, 0.06f), 3.2f), dark = Lit("beacon_base", new Color(0.06f, 0.06f, 0.065f), 0.4f);
            var bases = new Mesh399(1f);
            var domes = new List<Renderer>();
            var at = new List<Vector3> { new Vector3(x0 + 0.5f, eave - 0.25f, mid - 2.6f), new Vector3(x0 + 0.5f, eave - 0.25f, mid + 2.6f) };
            foreach (float x in new[] { x0 + 5f, x0 + 9f, x0 + 13f })
                foreach (float k in new[] { -1f, 1f }) at.Add(new Vector3(x, 3.3f, mid + k * (half - 0.34f)));
            GameObject blink = MenuLoopSetup.EnsureChild(r.Story, "Lockdown_Beacons");
            for (int i = 0; i < at.Count; i++)
            {
                bases.Rod(at[i] + Vector3.down * 0.05f, at[i] + Vector3.down * 0.01f, 0.1f, 0.1f, 14);
                var dome = new Mesh399(1f);
                dome.Sphere(at[i] + Vector3.up * 0.03f, 0.085f, 12, 8);
                GameObject d = dome.Put(blink, $"G13b_beacon_{i}", red, false);
                d.isStatic = false;
                domes.Add(d.GetComponent<Renderer>());
                Fill(r, $"Fill_G13b_red_{i}", at[i] + Vector3.down * 0.25f, new Color(1f, 0.12f, 0.08f), i < 2 ? 2.2f : 1.3f, i < 2 ? 5.5f : 4f);
            }
            bases.Put(r.Props, "G13b_beacons", dark, false);
            Blink b = MenuLoopSetup.EnsureComponent<Blink>(blink);
            b.lights = domes.ToArray();
            b.seconds = 0.7f;
            EditorUtility.SetDirty(b);
            var board = new Mesh399(1f);
            var face = new Mesh399(1f);
            float bx = x1 - w - 0.1f, by = 3.75f; // on the east wall, over the way to the foyer: the axis camera and the shutters see it
            board.Box(new Vector3(bx, by, mid), new Vector3(0.16f, 0.82f, 4.2f));
            face.Picture(new Vector3(bx - 0.085f, by - 0.34f, mid + 2.04f), new Vector3(bx - 0.085f, by - 0.34f, mid - 2.04f), new Vector3(bx - 0.085f, by + 0.34f, mid - 2.04f), new Vector3(bx - 0.085f, by + 0.34f, mid + 2.04f), Vector3.left);
            board.Put(r.Props, "G13b_board", dark, false);
            Material led = Glow("lockdown_led", Color.white, 2.2f, "T_R399_lockdown");
            face.Put(r.Props, "G13b_board_face", led, false);
            Act1Art.Changes.Add("G13b\tthe roof and the lockdown\tthe flat glass colour -> the glass block surface (roof, north and south walls); ribbed shutters with daylight in the slots; eight red beacons, a lit board (the words of Sign_Lockdown); Cam_G13b_lockdown (round 399)");
        }

        // ── G18: the Dining Hall ─────────────────────────────────────

        private static void G18(DemoRoom r)
        {
            Demo.RoomSpec s = r.Spec;
            const float w = DemoRoom.Wall * 0.5f;
            float x0 = s.X0 + w, x1 = s.X1 - w, z0 = s.Z0 + w, z1 = s.Z1 - w, h = s.Height, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            GameObject shell = Shell(r);
            Material lacquer = Lit("hall_lacquer", new Color(0.03f, 0.03f, 0.035f), 0.72f), black = Act1Art.Surface("black_panel", "G18"), brass = Lit("hall_brass", new Color(0.86f, 0.68f, 0.36f), 0.7f, 0.85f);
            Material linen = Lit("hall_linen", new Color(0.86f, 0.85f, 0.83f), 0.15f), china = Lit("hall_china", new Color(0.93f, 0.93f, 0.92f), 0.7f), rose = Lit("hall_rose", new Color(0.5f, 0.2f, 0.24f), 0.3f);
            Material wood = Act1Art.Surface("wood_veneer", "G18", new Color(0.4f, 0.26f, 0.19f), null, "dark");
            Material lilac = Act1Art.Surface("painted_plaster", "G18", new Color(0.6f, 0.46f, 0.68f), null, "lilac");

            // 1. The round black columns (the boxes keep their colliders).
            Hide(r, "Column_");
            var columns = new Mesh399(1.5f);
            foreach (float x in new[] { 41f, 47f, 53f })
                foreach (float z in new[] { 3.8f, 9.2f })
                    columns.Lathe(new Vector3(x, 0f, z), new[] { new Vector2(0.47f, 0f), new Vector2(0.47f, 0.1f), new Vector2(0.42f, 0.16f), new Vector2(0.44f, 0.22f), new Vector2(0.36f, 0.32f), new Vector2(0.34f, 0.4f), new Vector2(0.33f, 5.1f),
                        new Vector2(0.38f, 5.16f), new Vector2(0.36f, 5.24f), new Vector2(0.5f, 5.5f), new Vector2(0.5f, 5.62f), new Vector2(0.5f, h) }, 28);
            columns.Put(shell, "G18_columns", lacquer);

            // 2. The terrazzo with its dark circles.
            var circles = new Mesh399(2f);
            foreach (float x in new[] { 41f, 47f, 53f }) circles.Disc(new Vector3(x, 0.005f, 6.5f), 1.9f, Vector3.up, 56);
            foreach (float x in new[] { 38f, 44f, 50f, 56f }) foreach (float z in new[] { 2.4f, 10.6f }) circles.Disc(new Vector3(x, 0.005f, z), 0.55f, Vector3.up, 32);
            circles.Put(shell, "G18_circles", Act1Art.Surface("granite_black", "G18", new Color(0.75f, 0.75f, 0.82f), null, "circle"), false);

            // 3. The lilac band of the upper walls (G18Upper, with the mezzanine), the soffit and the blue cove line.
            const float soffit = 1.0f;
            G18Upper(shell, x0, x1, z0, z1);
            var sof = new Mesh399(2f);
            var line = new Mesh399(1f);
            void Edge(Vector3 c, float len, bool alongX, Vector3 look)
            {
                sof.Box(new Vector3(c.x, 5.5f, c.z) - look * (soffit * 0.5f), alongX ? new Vector3(len, 0.2f, soffit) : new Vector3(soffit, 0.2f, len));
                line.Box(new Vector3(c.x, 5.66f, c.z) + look * 0.02f, alongX ? new Vector3(len, 0.11f, 0.04f) : new Vector3(0.04f, 0.11f, len));
            }
            Edge(new Vector3(cx, 0f, z1 - soffit), x1 - x0 - 2f * soffit, true, Vector3.back);
            Edge(new Vector3(cx, 0f, z0 + soffit), x1 - x0 - 2f * soffit, true, Vector3.forward);
            Edge(new Vector3(x0 + soffit, 0f, cz), z1 - z0, false, Vector3.right);
            Edge(new Vector3(x1 - soffit, 0f, cz), z1 - z0, false, Vector3.left);
            sof.Put(shell, "G18_soffit", lilac, false);
            line.Put(shell, "G18_cove", Glow("hall_cove", new Color(0.06f, 0.42f, 1f), 1.7f), false);
            Color blue = new Color(0.2f, 0.45f, 1f), wash = new Color(0.72f, 0.42f, 1f);
            for (int k = 0; k < 4; k++)
            {
                float x = Mathf.Lerp(x0 + 3f, x1 - 3f, k / 3f);
                Fill(r, $"Fill_G18_cove_S{k}", new Vector3(x, 5.3f, z0 + 1.5f), blue, 2.6f, 5.2f);
                Fill(r, $"Fill_G18_cove_N{k}", new Vector3(x, 5.3f, z1 - 1.5f), blue, 2.6f, 5.2f);
                Fill(r, $"Fill_G18_wash_S{k}", new Vector3(x + 1.4f, 3.95f, z0 + 0.6f), wash, 1.5f, 3.8f);
                Fill(r, $"Fill_G18_wash_N{k}", new Vector3(x + 1.4f, 3.95f, z1 - 0.6f), wash, 1.5f, 3.8f);
            }
            foreach (float z in new[] { cz - 3f, cz + 3f })
            {
                Fill(r, $"Fill_G18_cove_W{z:0}", new Vector3(x0 + 1.5f, 5.3f, z), blue, 2.6f, 5.2f);
                Fill(r, $"Fill_G18_cove_E{z:0}", new Vector3(x1 - 1.5f, 5.3f, z), blue, 2.6f, 5.2f);
            }

            // 4. The coffered ceiling of hexagons, two skylights in it.
            var coffers = new Mesh399(2.4f);
            var skies = new[] { new Rect(45.2f, 4.7f, 3.6f, 3.6f), new Rect(51.4f, 4.7f, 3.6f, 3.6f) };
            const float flat = 1.25f;
            float a0 = flat / Mathf.Sqrt(3f);
            int row = 0;
            for (float z = z0 + soffit + 0.3f; z < z1 - soffit; z += a0 * 1.5f, row++)
                for (float x = x0 + soffit + (row % 2 == 0 ? 0.3f : 0.3f + flat * 0.5f); x < x1 - soffit; x += flat)
                {
                    if (skies.Any(q => q.Contains(new Vector2(x, z)))) continue;
                    for (int k = 0; k < 3; k++) // three sides a cell: the neighbours bring the rest
                    {
                        float f0 = (30f + 60f * k) * Mathf.Deg2Rad, f1 = (90f + 60f * k) * Mathf.Deg2Rad;
                        Vector3 p = new Vector3(x + Mathf.Cos(f0) * a0, 0f, z + Mathf.Sin(f0) * a0), q = new Vector3(x + Mathf.Cos(f1) * a0, 0f, z + Mathf.Sin(f1) * a0);
                        Vector3 m = (p + q) * 0.5f;
                        if (m.x < x0 + soffit || m.x > x1 - soffit || m.z < z0 + soffit || m.z > z1 - soffit) continue;
                        coffers.Box(new Vector3(m.x, h - 0.16f, m.z), new Vector3(a0 + 0.08f, 0.32f, 0.14f), Quaternion.LookRotation(Vector3.Cross(Vector3.up, (q - p).normalized)));
                    }
                }
            coffers.Put(shell, "G18_coffers", Act1Art.Surface("panel_concrete", "G18", new Color(0.62f, 0.62f, 0.66f), null, "coffer"), false);
            var dusk = new Mesh399(1f);
            var bars = new Mesh399(1.2f);
            foreach (Rect q in skies)
            {
                dusk.Quad(new Vector3(q.xMin, h - 0.02f, q.yMin), new Vector3(q.xMax, h - 0.02f, q.yMin), new Vector3(q.xMax, h - 0.02f, q.yMax), new Vector3(q.xMin, h - 0.02f, q.yMax), Vector3.down);
                for (int k = 0; k <= 4; k++)
                {
                    float f = k / 4f;
                    bars.Box(new Vector3(Mathf.Lerp(q.xMin, q.xMax, f), h - 0.12f, q.center.y), new Vector3(k % 4 == 0 ? 0.14f : 0.05f, 0.22f, q.height));
                    bars.Box(new Vector3(q.center.x, h - 0.12f, Mathf.Lerp(q.yMin, q.yMax, f)), new Vector3(q.width, 0.22f, k % 4 == 0 ? 0.14f : 0.05f));
                }
                Fill(r, $"Fill_G18_sky_{q.x:0}", new Vector3(q.center.x, 4.9f, q.center.y), new Color(0.55f, 0.7f, 1f), 1.8f, 6f);
            }
            dusk.Put(shell, "G18_skylights", Glow("hall_dusk", new Color(0.16f, 0.26f, 0.46f), 1f), false);
            bars.Put(shell, "G18_sky_bars", Act1Art.Surface("painted_steel", "G18", new Color(0.18f, 0.19f, 0.2f), null, "bars"), false);

            // 6. The curved banquettes on the long walls.
            Hide(r, "Banquette_");
            var seats = new Mesh399(1f);
            var kicks = new Mesh399(1f);
            foreach (Transform t in r.Props.transform.Cast<Transform>().Where(t => t.name.StartsWith("Banquette_")).ToList())
            {
                Renderer br = t.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name == "Body") ?? t.GetComponentInChildren<Renderer>(true);
                if (br == null) continue;
                Bounds b = br.bounds;
                bool north = b.center.z > cz;
                const float arc = 36f, Rb = 2.2f;
                Vector3 c = new Vector3(b.center.x, 0f, north ? z1 - 0.03f - Rb : z0 + 0.03f + Rb);
                float m = north ? 0f : 180f;
                seats.Lathe(c, new[] { new Vector2(1.54f, 0.1f), new Vector2(1.54f, 0.4f), new Vector2(1.58f, 0.46f), new Vector2(2.0f, 0.46f), new Vector2(1.98f, 0.54f), new Vector2(2.03f, 1.06f), new Vector2(2.08f, 1.12f), new Vector2(2.18f, 1.12f), new Vector2(2.18f, 0.1f) }, 24, m - arc, m + arc, inward: true);
                kicks.Lathe(c, new[] { new Vector2(1.6f, 0f), new Vector2(1.6f, 0.1f) }, 20, m - arc, m + arc, inward: true);
                for (int k = 0; k <= 22; k++)
                {
                    float f = (m - arc + 2f * arc * k / 22f) * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f));
                    seats.Rod(c + d * 1.99f + Vector3.up * 0.52f, c + d * 2.03f + Vector3.up * 1.08f, 0.055f, 0.055f, 8, false);
                }
                foreach (float e in new[] { -arc, arc })
                {
                    Quaternion q = Quaternion.Euler(0f, m + e, 0f);
                    seats.Box(c + q * new Vector3(0f, 0.28f, 1.86f), new Vector3(0.08f, 0.56f, 0.66f), q);
                    seats.Box(c + q * new Vector3(0f, 0.6f, 2.1f), new Vector3(0.08f, 1.04f, 0.18f), q);
                }
            }
            seats.Put(r.Props, "G18_banquettes", rose);
            kicks.Put(r.Props, "G18_kicks", lacquer, false);

            // 7. The soldiers' cover: rectangular tables on their sides, the cloth half off.
            foreach (Transform t in r.Props.transform.Cast<Transform>().Where(t => t.name.StartsWith("Table_Side_")).ToList())
            {
                Transform body = t.Find("Intact/Body") ?? t;
                Renderer br = body.GetComponent<Renderer>();
                if (br == null) continue;
                Bounds b = br.bounds;
                br.enabled = false;
                bool thinX = b.size.x < b.size.z;
                Vector3 front = thinX ? Vector3.left : b.center.z > cz ? Vector3.back : Vector3.forward, along = thinX ? Vector3.forward : Vector3.right;
                var tw = new Mesh399(1.2f);
                var tc = new Mesh399(1f);
                Quaternion q = Quaternion.LookRotation(front);
                Vector3 c = b.center;
                tw.Box(c, new Vector3(1.4f, 0.9f, 0.05f), q);
                tw.Box(c - front * 0.06f, new Vector3(1.24f, 0.06f, 0.08f), q);
                tw.Rod(c - front * 0.03f, c - front * 0.5f, 0.05f, 0.05f, 12);
                tw.Rod(c - front * 0.5f, c - front * 0.54f, 0.28f, 0.28f, 20);
                const int folds = 16;
                for (int k = 0; k < folds; k++)
                {
                    float u0 = (k / (float)folds - 0.5f) * 1.46f, u1 = ((k + 1) / (float)folds - 0.5f) * 1.46f;
                    float d0 = k % 2 == 0 ? 0.035f : 0.075f, d1 = k % 2 == 0 ? 0.075f : 0.035f;
                    float low0 = c.y - 0.05f - 0.22f * Mathf.PerlinNoise(k * 0.4f, t.GetSiblingIndex()), low1 = c.y - 0.05f - 0.22f * Mathf.PerlinNoise((k + 1) * 0.4f, t.GetSiblingIndex());
                    Vector3 P(float u, float y, float d) => new Vector3(c.x, y, c.z) + along * u + front * d;
                    Vector3 tl = P(u0, b.max.y + 0.012f, 0.03f), tr = P(u1, b.max.y + 0.012f, 0.03f), bl = P(u0, low0, d0), br2 = P(u1, low1, d1);
                    tc.Quad(bl, br2, tr, tl, front);
                    tc.Quad(bl, br2, tr, tl, -front);
                    tc.Quad(tl, tr, P(u1, b.max.y + 0.012f, -0.04f), P(u0, b.max.y + 0.012f, -0.04f), Vector3.up);
                }
                GameObject parent = body.parent.gameObject;
                foreach (GameObject g in new[] { tw.Put(parent, "G18_" + t.name, wood), tc.Put(parent, "G18_" + t.name + "_cloth", linen) }) g.isStatic = false;
            }

            // 8. The laid tables: plates, glasses, a candle; the chairs round them (she lifts each with mk_orzabal).
            GameObject chairPrefab = Prefab("restaurant_chair");
            Vector3 back = chairPrefab != null ? BackOf(chairPrefab) : Vector3.back;
            Physics.SyncTransforms();
            int chairs = 0;
            var spawns = r.Figures.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && t.name != "Hall_Team").Select(t => t.position).ToList();
            foreach (Transform t in r.Root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Dining_Table_") && t.name.EndsWith("_Model")).ToList())
            {
                Bounds b = Act1Audit.Bounds(t.gameObject);
                Vector3 c = new Vector3(b.center.x, 0f, b.center.z);
                float top = b.max.y + 0.002f;
                var plates = new Mesh399(1f);
                var glasses = new Mesh399(1f);
                var gold = new Mesh399(1f);
                for (int k = 0; k < 4; k++)
                {
                    Quaternion q = Quaternion.Euler(0f, k * 90f, 0f);
                    Vector3 p = c + q * new Vector3(0f, 0f, 0.4f) + Vector3.up * top;
                    plates.Lathe(p, new[] { new Vector2(0.07f, 0f), new Vector2(0.125f, 0.014f), new Vector2(0.13f, 0.018f), new Vector2(0.125f, 0.018f), new Vector2(0.07f, 0.006f), new Vector2(0f, 0.005f) }, 18);
                    plates.Box(p + q * new Vector3(-0.17f, 0.006f, 0f), new Vector3(0.07f, 0.012f, 0.17f), q);
                    gold.Box(p + q * new Vector3(0.16f, 0.004f, 0f), new Vector3(0.014f, 0.006f, 0.19f), q);
                    gold.Box(p + q * new Vector3(0.19f, 0.004f, 0f), new Vector3(0.014f, 0.006f, 0.17f), q);
                    Vector3 g = c + q * new Vector3(0.14f, 0f, 0.24f) + Vector3.up * top;
                    glasses.Lathe(g, new[] { new Vector2(0.032f, 0f), new Vector2(0.006f, 0.006f), new Vector2(0.005f, 0.085f), new Vector2(0.034f, 0.115f), new Vector2(0.038f, 0.16f), new Vector2(0.03f, 0.2f) }, 12);
                }
                foreach (float d in new[] { -0.06f, 0.06f })
                {
                    plates.Rod(c + new Vector3(d, top, 0.02f), c + new Vector3(d, top + 0.1f + (d > 0f ? 0.05f : 0f), 0.02f), 0.022f, 0.022f, 10);
                }
                foreach (GameObject g in new[] { plates.Put(t.gameObject, "G18_" + t.name + "_china", china), glasses.Put(t.gameObject, "G18_" + t.name + "_glass", Act1Art.GlassMaterial(), false), gold.Put(t.gameObject, "G18_" + t.name + "_cutlery", brass, false) }) g.isStatic = false;
                if (chairPrefab == null) continue;
                for (int k = 0; k < 4; k++)
                {
                    Quaternion q = Quaternion.Euler(0f, k * 90f, 0f);
                    Vector3 p = c + q * new Vector3(0f, 0f, 0.94f);
                    if (p.x < x0 + 0.45f || p.x > x1 - 0.45f || p.z < z0 + 0.45f || p.z > z1 - 0.45f) continue;
                    if (r.Spec.Doors.Any(d => Vector3.Distance(p, r.Mouth(d)) < 1.9f) || spawns.Any(f => Vector2.Distance(new Vector2(f.x, f.z), new Vector2(p.x, p.z)) < 0.95f)) continue;
                    if (Physics.CheckBox(p + Vector3.up * 0.6f, new Vector3(0.26f, 0.5f, 0.26f), q, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                    // The back of the chair away from the table, a little turned: a room left in a hurry.
                    Vector3 away = q * Quaternion.Euler(0f, (chairs * 37 % 40) - 20f, 0f) * Vector3.forward;
                    Movable(r.Props, $"Hall_Chair_{chairs:00}", p, Quaternion.Euler(0f, Vector3.SignedAngle(back, away, Vector3.up), 0f), new Vector3(0.44f, 0.88f, 0.48f), "restaurant_chair");
                    chairs++;
                    Physics.SyncTransforms();
                }
            }

            // 9. The bar, the menu stand, the lodge door.
            Transform barT = Find(r, "Bar");
            if (barT != null)
            {
                Bounds b = (barT.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name == "Body") ?? barT.GetComponentInChildren<Renderer>(true)).bounds;
                Hide(r, "Bar");
                var front = new Mesh399(2.4f); var top = new Mesh399(1.2f); var glow = new Mesh399(1f); var rails = new Mesh399(1f); var bottles = new Mesh399(1f); var amber = new Mesh399(1f);
                front.Box(b.center + Vector3.down * 0.04f + Vector3.right * 0.08f, new Vector3(b.size.x - 0.16f, b.size.y - 0.08f, b.size.z));
                for (int k = 0; k < 9; k++) front.Box(new Vector3(b.min.x + 0.14f, 0.55f, Mathf.Lerp(b.min.z + 0.1f, b.max.z - 0.1f, k / 8f)), new Vector3(0.06f, 1.0f, 0.1f));
                top.Box(new Vector3(b.center.x, b.max.y - 0.025f, b.center.z), new Vector3(b.size.x + 0.04f, 0.05f, b.size.z + 0.04f));
                glow.Box(new Vector3(b.min.x + 0.1f, b.max.y - 0.075f, b.center.z), new Vector3(0.02f, 0.02f, b.size.z - 0.1f));
                rails.Rod(new Vector3(b.min.x - 0.02f, 0.2f, b.min.z + 0.1f), new Vector3(b.min.x - 0.02f, 0.2f, b.max.z - 0.1f), 0.022f, 0.022f, 10);
                for (int k = 0; k < 5; k++) rails.Rod(new Vector3(b.min.x + 0.12f, 0.2f, Mathf.Lerp(b.min.z + 0.2f, b.max.z - 0.2f, k / 4f)), new Vector3(b.min.x - 0.02f, 0.2f, Mathf.Lerp(b.min.z + 0.2f, b.max.z - 0.2f, k / 4f)), 0.012f, 0.012f, 8, false);
                var rnd = new System.Random(18);
                foreach (float y in new[] { 1.45f, 1.95f })
                {
                    top.Box(new Vector3(x1 - 0.1f, y, b.center.z), new Vector3(0.2f, 0.04f, b.size.z - 1f));
                    glow.Box(new Vector3(x1 - 0.02f, y + 0.035f, b.center.z), new Vector3(0.015f, 0.03f, b.size.z - 1.1f));
                    for (float z = b.min.z + 0.65f; z < b.max.z - 0.6f; z += 0.12f + 0.1f * (float)rnd.NextDouble())
                    {
                        float bh = 0.16f + 0.08f * (float)rnd.NextDouble();
                        Mesh399 m = rnd.Next(2) == 0 ? bottles : amber;
                        Vector3 p = new Vector3(x1 - 0.1f, y + 0.02f, z);
                        m.Lathe(p, new[] { new Vector2(0.034f, 0f), new Vector2(0.034f, bh), new Vector2(0.013f, bh + 0.05f), new Vector2(0.013f, bh + 0.11f), new Vector2(0f, bh + 0.11f) }, 10);
                    }
                }
                front.Put(r.Props, "G18_bar", black); top.Put(r.Props, "G18_bar_top", wood); rails.Put(r.Props, "G18_bar_rail", brass, false);
                glow.Put(r.Props, "G18_bar_glow", Glow("hall_bar", new Color(1f, 0.72f, 0.36f), 2.2f), false);
                bottles.Put(r.Props, "G18_bottles", Lit("bottle_green", new Color(0.05f, 0.12f, 0.07f), 0.9f), false);
                amber.Put(r.Props, "G18_bottles_b", Lit("bottle_amber", new Color(0.3f, 0.13f, 0.03f), 0.9f), false);
                foreach (float z in new[] { b.center.z - 2f, b.center.z + 2f }) Fill(r, $"Fill_G18_bar_{z:0}", new Vector3(x1 - 0.5f, 1.8f, z), new Color(1f, 0.7f, 0.36f), 1.8f, 3.4f);
            }
            Transform menu = Find(r, "Menu_Stand");
            if (menu != null)
            {
                Hide(r, "Menu_Stand");
                Vector3 p = new Vector3(37.4f, 0f, 1.2f);
                var stand = new Mesh399(1f);
                stand.Rod(p, p + Vector3.up * 0.02f, 0.18f, 0.18f, 20);
                stand.Rod(p, p + Vector3.up * 0.9f, 0.014f, 0.014f, 8, false);
                stand.Box(p + new Vector3(-0.02f, 1.02f, 0f), new Vector3(0.03f, 0.36f, 0.5f));
                stand.Put(r.Props, "G18_menu", brass);
            }
            Transform lodge = Find(r, "Lodge_Door");
            if (lodge != null)
            {
                Hide(r, "Lodge_Door");
                Vector3 p = new Vector3(DemoDining.LodgeDoor.x, 0f, z1 - 0.04f);
                var leaf = new Mesh399(1.2f);
                var trim = new Mesh399(1f);
                foreach (float k in new[] { -1f, 1f })
                {
                    leaf.Box(p + new Vector3(k * 0.5f, 1.2f, 0f), new Vector3(0.98f, 2.4f, 0.07f));
                    foreach (float y in new[] { 0.62f, 1.75f }) leaf.Box(p + new Vector3(k * 0.5f, y, -0.04f), new Vector3(0.66f, y < 1f ? 0.8f : 0.95f, 0.03f));
                    trim.Rod(p + new Vector3(k * 0.1f, 0.95f, -0.1f), p + new Vector3(k * 0.1f, 1.4f, -0.1f), 0.016f, 0.016f, 10);
                }
                trim.Box(p + new Vector3(0f, 2.46f, -0.02f), new Vector3(2.3f, 0.12f, 0.14f));
                foreach (float k in new[] { -1f, 1f }) trim.Box(p + new Vector3(k * 1.08f, 1.22f, -0.02f), new Vector3(0.12f, 2.44f, 0.14f));
                leaf.Put(r.Props, "G18_lodge", wood);
                trim.Put(r.Props, "G18_lodge_trim", brass);
            }

            // 10. The chandeliers and the candelabrum: the final prefabs when they are in the project, else a built ring of globes.
            bool made = Prefab("chandelier") != null;
            foreach (float x in new[] { 44f, 50f, 56f })
            {
                Hide(r, $"Chandelier_{x:0}");
                Vector3 c = new Vector3(x, 4.75f, 6.5f);
                if (made)
                {
                    GameObject m = Act1Details.Stock(r.Props, "chandelier", $"Chandelier_{x:0}_Model", c, Quaternion.identity, 0f);
                    if (m != null) { Bounds b = Act1Audit.Bounds(m); m.transform.position += Vector3.up * (h - 0.35f - b.max.y); }
                }
                else Chandelier(r, x, c, h, brass);
                Fill(r, $"Fill_G18_chandelier_{x:0}", c + Vector3.down * 0.5f, new Color(1f, 0.78f, 0.48f), 2.4f, 6f);
            }
            Candles(r, "Hall_Candelabrum");
            Act1DiningWindow.Build(r.Root); // T72: the honeycomb window onto the kept garden (2026-11-27)
            Act1Art.Changes.Add($"G18\tthe Dining Hall\tthe references (dining_hall_ref_blue_cove_1, _2, G18_dining_hall_1): the blue cove, the lilac band, warm pools; round columns, dark circles, hexagon coffers, two skylights, the mezzanine of black spheres, curved banquettes, six laid tables, {chairs} chairs (mk_orzabal), the cover as tables on their sides, the bar, the lodge door (round 399)");
        }

        /// <summary>
        /// The parts of G18 that the honeycomb window cuts (T72, 2026-11-27), in the plan frame: the lilac band of the upper walls, and the
        /// mezzanine (a ledge on the south and west walls, no one stands on it) with its balustrade of black spheres. On the south wall both stop
        /// at the window (Act1DiningWindow.X0, X1). Act1DiningWindow.Apply calls the first form on the saved level.
        /// </summary>
        internal static void G18Upper(GameObject root)
        {
            const float w = DemoRoom.Wall * 0.5f;
            GlorifiedBody.Rooms.Room room = root.GetComponent<GlorifiedBody.Rooms.Room>();
            G18Upper(MenuLoopSetup.EnsureChild(MenuLoopSetup.EnsureChild(root, "[Room]"), "[R399]"), room.rect.x + w, room.rect.z - w, room.rect.y + w, room.rect.w - w);
        }

        private static void G18Upper(GameObject shell, float x0, float x1, float z0, float z1)
        {
            float cx = (x0 + x1) * 0.5f;
            Material lacquer = Lit("hall_lacquer", new Color(0.03f, 0.03f, 0.035f), 0.72f), black = Act1Art.Surface("black_panel", "G18");
            Material lilac = Act1Art.Surface("painted_plaster", "G18", new Color(0.6f, 0.46f, 0.68f), null, "lilac");
            float wx0 = Act1DiningWindow.X0 - 0.15f, wx1 = Act1DiningWindow.X1 + 0.15f;

            const float band0 = 3.75f, band1 = 5.4f;
            var upper = new Mesh399(2f);
            void Wall(Vector3 a, Vector3 b, Vector3 look)
            {
                Vector3 o = look * 0.014f;
                upper.Quad(a + o + Vector3.up * band0, b + o + Vector3.up * band0, b + o + Vector3.up * band1, a + o + Vector3.up * band1, look);
            }
            Vector3 nw = new Vector3(x0, 0f, z1), ne = new Vector3(x1, 0f, z1), sw = new Vector3(x0, 0f, z0), se = new Vector3(x1, 0f, z0);
            Wall(nw, ne, Vector3.back); Wall(se, ne, Vector3.left); Wall(sw, nw, Vector3.right);
            Wall(sw, new Vector3(wx0, 0f, z0), Vector3.forward);
            if (x1 - wx1 > 0.02f) Wall(new Vector3(wx1, 0f, z0), se, Vector3.forward);
            upper.Put(shell, "G18_band", lilac, false);

            const float ledge = 0.85f, y0 = 3.2f, y1 = 3.72f;
            float end = Act1DiningWindow.X0 - 0.35f; // the south run stops before the window
            var mezz = new Mesh399(2.4f);
            var rail = new Mesh399(1f);
            var balls = new Mesh399(1f);
            mezz.Box(new Vector3((x0 + end) * 0.5f, (y0 + y1) * 0.5f, z0 + ledge * 0.5f), new Vector3(end - x0, y1 - y0, ledge));
            mezz.Box(new Vector3(x0 + ledge * 0.5f, (y0 + y1) * 0.5f, (z0 + ledge + z1) * 0.5f), new Vector3(ledge, y1 - y0, z1 - z0 - ledge));
            void Balustrade(Vector3 from, Vector3 to)
            {
                float len = (to - from).magnitude;
                Vector3 d = (to - from) / len;
                foreach (float y in new[] { 0.28f, 0.6f, 0.92f }) rail.Rod(from + Vector3.up * y, to + Vector3.up * y, y > 0.9f ? 0.028f : 0.014f, y > 0.9f ? 0.028f : 0.014f, 8, false);
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.8f));
                for (int k = 0; k <= n; k++)
                {
                    Vector3 p = from + d * len * k / n;
                    rail.Rod(p, p + Vector3.up * 0.92f, 0.012f, 0.012f, 6, false);
                    if (k % 2 == 1) { balls.Sphere(p + Vector3.up * 0.15f, 0.125f, 12, 8); balls.Sphere(p + Vector3.up * 0.42f, 0.125f, 12, 8); }
                    else { balls.Sphere(p + Vector3.up * 0.28f, 0.125f, 12, 8); balls.Sphere(p + Vector3.up * 0.55f, 0.125f, 12, 8); }
                }
            }
            Balustrade(new Vector3(x0 + ledge - 0.08f, y1, z0 + ledge - 0.08f), new Vector3(end - 0.05f, y1, z0 + ledge - 0.08f));
            Balustrade(new Vector3(end - 0.05f, y1, z0 + ledge - 0.08f), new Vector3(end - 0.05f, y1, z0 + 0.05f)); // the return at the end
            // Round 570: the west run stops at the landing of the stair (Act1DiningShutters) and turns to the wall there.
            float landing = Act1DiningShutters.LandingZ0 - 0.05f;
            Balustrade(new Vector3(x0 + ledge - 0.08f, y1, z0 + ledge - 0.08f), new Vector3(x0 + ledge - 0.08f, y1, landing));
            Balustrade(new Vector3(x0 + ledge - 0.08f, y1, landing), new Vector3(x0 + 0.05f, y1, landing));
            mezz.Put(shell, "G18_mezzanine", black);
            rail.Put(shell, "G18_rail", Chrome, false);
            balls.Put(shell, "G18_balls", lacquer, false);
        }

        private static void Chandelier(DemoRoom r, float x, Vector3 c, float ceiling, Material brass)
        {
            var metal = new Mesh399(1f);
            var globes = new Mesh399(1f);
            metal.Rod(c, new Vector3(c.x, ceiling, c.z), 0.012f, 0.012f, 8, false);
            foreach ((float R, float y, int n) in new[] { (0.75f, 0f, 12), (0.45f, 0.28f, 8) })
                for (int k = 0; k < n; k++)
                {
                    Quaternion q0 = Quaternion.Euler(0f, 360f * k / n, 0f), q1 = Quaternion.Euler(0f, 360f * (k + 1) / n, 0f);
                    Vector3 p = c + Vector3.up * y + q0 * Vector3.forward * R, q = c + Vector3.up * y + q1 * Vector3.forward * R;
                    metal.Rod(p, q, 0.016f, 0.016f, 8, false);
                    if (k % 2 == 0) metal.Rod(p, c + Vector3.up * (y + 0.35f), 0.006f, 0.006f, 6, false);
                    metal.Rod(p, p + Vector3.up * 0.05f, 0.02f, 0.03f, 8);
                    globes.Sphere(p + Vector3.up * 0.11f, 0.06f, 10, 7);
                }
            metal.Put(r.Props, $"G18_chandelier_{x:0}", brass, false);
            globes.Put(r.Props, $"G18_globes_{x:0}", Glow("hall_globe", new Color(1f, 0.82f, 0.55f), 2.6f), false);
        }

        // ── H6: the landing, from the X-Men 2 references ─────────────

        private static void H6(DemoRoom r)
        {
            Demo.RoomSpec s = r.Spec;
            const float w = DemoRoom.Wall * 0.5f;
            float x0 = s.X0 + w, x1 = s.X1 - w, z0 = s.Z0 + w, z1 = s.Z1 - w, h = s.Height;
            GameObject shell = Shell(r);
            Material white = Act1Art.Surface("white_panel", "H6", new Color(0.86f, 0.92f, 0.96f)), plastic = Lit("hold_plastic", new Color(0.8f, 0.86f, 0.9f), 0.5f), glow = Glow("hold_tile", new Color(0.45f, 0.95f, 1f), 1.7f);
            // 1. The window over the hall, in the east wall south of the console: an arch with lit tiles, the lettering on the glass.
            float a = z0 + 0.45f, b = 33.0f, sill = 0.95f, head = 2.62f, chamfer = 0.55f;
            Transform surfaces = r.Room.transform.Find("[Surfaces]");
            if (surfaces != null)
                foreach (RoomFace f in surfaces.GetComponentsInChildren<RoomFace>(true).Where(f => f.name.StartsWith("Face_Wall_E")).ToList())
                {
                    float f0 = f.transform.position.z - f.width * 0.5f, f1 = f.transform.position.z + f.width * 0.5f;
                    if (f1 < a || f0 > b) continue;
                    var cut = new Mesh399(2.4f);
                    float x = f.transform.position.x;
                    void Part(float za, float zb, float ya, float yb)
                    {
                        if (zb - za < 0.01f || yb - ya < 0.01f) return;
                        cut.Quad(new Vector3(x, ya, zb), new Vector3(x, ya, za), new Vector3(x, yb, za), new Vector3(x, yb, zb), Vector3.left, new Vector2(f1 - zb, ya));
                    }
                    Part(f0, f1, 0f, sill); Part(f0, f1, head, h); Part(f0, a, sill, head); Part(b, f1, sill, head);
                    cut.Put(shell, "H6_wall_E", white, false);
                    Object.DestroyImmediate(f.gameObject);
                }
            var pane = new Mesh399(1f);
            pane.Quad(new Vector3(x1 - 0.01f, sill, b), new Vector3(x1 - 0.01f, sill, a), new Vector3(x1 - 0.01f, head, a), new Vector3(x1 - 0.01f, head, b), Vector3.left);
            GlorifiedBody.Editor.Destruction.GlassPanes.SealedWindow(pane.Put(shell, "H6_glass", Act1Art.GlassMaterial(), false)); // round 492: on the window helper
            var letters = new Mesh399(1f);
            float lz = (a + b) * 0.5f, lw = 1.15f;
            letters.Picture(new Vector3(x1 - 0.03f, 1.3f, lz + lw), new Vector3(x1 - 0.03f, 1.3f, lz - lw), new Vector3(x1 - 0.03f, 1.3f + lw * 2f * 0.3125f, lz - lw), new Vector3(x1 - 0.03f, 1.3f + lw * 2f * 0.3125f, lz + lw), Vector3.left);
            letters.Put(shell, "H6_letters", Veil("hold_letters", Color.white, "T_H6_restricted", false), false);
            var frame = new Mesh399(1f);
            var tiles = new Mesh399(1f);
            // The frame: a deep white arch of six pieces, its inner faces lit tiles (hold_xmen2_cell_over_void, the first picture).
            Vector2[] arch = { new Vector2(a, sill), new Vector2(a, head - chamfer), new Vector2(a + chamfer, head), new Vector2(b - chamfer, head), new Vector2(b, head - chamfer), new Vector2(b, sill), new Vector2(a, sill) };
            for (int k = 0; k + 1 < arch.Length; k++)
            {
                Vector3 p = new Vector3(x1 - 0.14f, arch[k].y, arch[k].x), q = new Vector3(x1 - 0.14f, arch[k + 1].y, arch[k + 1].x), d = (q - p).normalized;
                Quaternion turn = Quaternion.LookRotation(d, Vector3.right);
                frame.Box((p + q) * 0.5f, new Vector3(0.16f, 0.3f, (q - p).magnitude + 0.14f), turn);
                if (k == 5) continue; // the sill has no tile
                int n = Mathf.Max(1, Mathf.RoundToInt((q - p).magnitude / 0.7f));
                for (int j = 0; j < n; j++)
                    tiles.Box(Vector3.Lerp(p, q, (j + 0.5f) / n) + Vector3.left * 0.155f, new Vector3(0.09f, 0.02f, (q - p).magnitude / n * 0.7f), turn);
            }
            // The corners over the chamfers close to the wall.
            frame.Put(shell, "H6_arch", plastic);
            // 2. Lit arcs round the collar of the tube, only where the room has wall.
            float cz = (s.Doors.First(d => d.Side == 'E').At), cy = 1.3f;
            for (int k = 0; k < 24; k++)
            {
                float f0 = (k + 0.14f) / 24f * 2f * Mathf.PI, f1 = (k + 0.86f) / 24f * 2f * Mathf.PI, fm = (f0 + f1) * 0.5f;
                Vector3 m = new Vector3(x1 - 0.06f, cy + Mathf.Cos(fm) * 1.72f, cz + Mathf.Sin(fm) * 1.72f);
                if (m.z > z1 - 0.1f || m.y > h - 0.1f || m.y < 0.12f || m.z < 34.12f) continue;
                tiles.Box(m, new Vector3(0.04f, 0.11f, 0.32f), Quaternion.AngleAxis(fm * Mathf.Rad2Deg, Vector3.right));
            }
            tiles.Put(shell, "H6_tiles", glow, false);
            // 3. The coves: the walls run into the ceiling in a curve (the guard room of the film).
            var cove = new Mesh399(2.4f);
            const float R = 0.42f;
            var profile = new List<Vector2>();
            for (int k = 0; k <= 8; k++) { float f = k / 8f * Mathf.PI * 0.5f; profile.Add(new Vector2(R - R * Mathf.Cos(f), h - R + R * Mathf.Sin(f) - 0.004f)); }
            cove.Extrude(profile.ToArray(), new Vector3(x0 + 0.004f, 0f, z0), Vector3.right, Vector3.up, new Vector3(0f, 0f, z1 - z0), new Vector3(1f, -1f, 0f));
            cove.Extrude(profile.ToArray(), new Vector3(x0, 0f, z1 - 0.004f), Vector3.back, Vector3.up, new Vector3(x1 - x0, 0f, 0f), new Vector3(0f, -1f, -1f));
            cove.Put(shell, "H6_cove", white, false);
            // 4. The ceiling: recessed tiles, some lit, some off, in deep white frames.
            var coffer = new Mesh399(1f);
            var lit = new Mesh399(1f);
            var off = new Mesh399(1f);
            var lamps = r.Root.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true).Select(l => l.transform.position).ToList();
            int n2 = 0;
            for (float z = z0 + 0.75f; z < z1 - 0.5f; z += 1.02f)
                for (int k = 0; k < 3; k++, n2++)
                {
                    Vector3 c = new Vector3(Mathf.Lerp(x0 + 0.85f, x1 - 0.6f, k / 2f) + (n2 / 3 % 2 == 0 ? 0.12f : -0.12f), h - 0.004f, z);
                    if (lamps.Any(l => Mathf.Abs(l.x - c.x) < 0.95f && Mathf.Abs(l.z - c.z) < 0.85f)) continue;
                    const float hx = 0.36f, hz = 0.3f, rim = 0.07f, deep = 0.09f;
                    coffer.Box(c + new Vector3(-hx, -deep * 0.5f, 0f), new Vector3(rim, deep, hz * 2f + rim));
                    coffer.Box(c + new Vector3(hx, -deep * 0.5f, 0f), new Vector3(rim, deep, hz * 2f + rim));
                    coffer.Box(c + new Vector3(0f, -deep * 0.5f, -hz), new Vector3(hx * 2f - rim, deep, rim));
                    coffer.Box(c + new Vector3(0f, -deep * 0.5f, hz), new Vector3(hx * 2f - rim, deep, rim));
                    (n2 % 5 < 2 ? lit : off).Quad(c + new Vector3(-hx, -0.006f, -hz), c + new Vector3(hx, -0.006f, -hz), c + new Vector3(hx, -0.006f, hz), c + new Vector3(-hx, -0.006f, hz), Vector3.down);
                }
            coffer.Put(shell, "H6_coffers", plastic, false);
            lit.Put(shell, "H6_lit", Glow("hold_ceiling", new Color(0.7f, 0.95f, 1f), 1.5f), false);
            off.Put(shell, "H6_off", Lit("hold_dark_tile", new Color(0.12f, 0.16f, 0.18f), 0.4f), false);
            // 5. The control pedestal in place of the rack (its panel, keys and EXTEND button of round 290 stay), and the angular consoles.
            Transform model = r.Props.transform.Find("Tube_Console_Model");
            if (model != null)
            {
                Bounds mb = Act1Audit.Bounds(model.gameObject);
                foreach (Renderer x in model.GetComponentsInChildren<Renderer>(true)) x.enabled = false;
                var ped = new Mesh399(1f);
                ped.Box(new Vector3(mb.center.x, 0.06f, mb.center.z), new Vector3(mb.size.x - 0.1f, 0.12f, mb.size.z - 0.1f));
                ped.Box(new Vector3(mb.center.x, (0.12f + mb.max.y) * 0.5f, mb.center.z), new Vector3(mb.size.x, mb.max.y - 0.12f, mb.size.z));
                ped.Box(new Vector3(mb.min.x - 0.01f, mb.max.y * 0.55f, mb.center.z), new Vector3(0.03f, mb.max.y * 0.5f, mb.size.z * 0.7f));
                ped.Put(r.Props, "H6_console", plastic);
            }
            Transform collar = r.Props.transform.Find("Tube_Collar");
            if (collar != null)
            {
                foreach (Renderer x in collar.GetComponentsInChildren<Renderer>(true)) x.enabled = false;
                foreach (Collider x in collar.GetComponentsInChildren<Collider>(true)) x.enabled = false;
            }
            // 6. The guard's desk with the tall monitor, at the west wall, facing the portal (hold_xmen2_guard_monitor).
            GameObject station = Act1Details.Stock(r.Props, "guard_station", "Guard_Station_Model", new Vector3(x0 + 0.5f, 0f, 35.3f), Quaternion.Euler(0f, 90f, 0f), 0f);
            GameObject console = Act1Details.Stock(r.Props, "control_console", "Guard_Console_Model", new Vector3(x0 + 0.5f, 0f, 33.4f), Quaternion.Euler(0f, 90f, 0f), 0f);
            foreach (GameObject g in new[] { station, console })
            {
                if (g == null) continue;
                Bounds gb = Act1Audit.Bounds(g);
                g.transform.position += Vector3.right * (x0 + 0.02f - gb.min.x);
                gb = Act1Audit.Bounds(g);
                var solid = new GameObject("Solid");
                solid.transform.SetParent(g.transform, false);
                solid.transform.SetPositionAndRotation(gb.center, Quaternion.identity);
                Vector3 ls = solid.transform.lossyScale;
                solid.AddComponent<BoxCollider>().size = new Vector3(gb.size.x / Mathf.Abs(ls.x), gb.size.y / Mathf.Abs(ls.y), gb.size.z / Mathf.Abs(ls.z));
            }
            Fill(r, "Fill_H6_window", new Vector3(x1 - 0.6f, 2.0f, lz), new Color(0.4f, 0.9f, 1f), 1.6f, 3.6f);
            Fill(r, "Fill_H6_portal", new Vector3(x1 - 0.7f, 2.2f, 34.6f), new Color(0.4f, 0.9f, 1f), 1.6f, 3.4f);
            Act1Art.Changes.Add("H6\tthe landing\tthe black box with a grating -> the white room of the X-Men 2 references: the arched window over the hall with RESTRICTED AREA on the glass, lit tiles, the lit ring of the portal, curved coves, recessed ceiling tiles, the guard's desk; no grating in H6, H7 and the tube (round 399)");
        }
    }
}
#endif
