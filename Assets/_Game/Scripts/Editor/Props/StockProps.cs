#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GlorifiedBody.Automation;
using GlorifiedBody.Editor.Automation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// The T51 stock props (Bruno, 2026-11-17; ~/MEGA/glorified/production/tests/T51_stock_props/README.md): free
    /// Sketchfab (CC-BY 4.0) and Poly Haven (CC0) models in Assets/_Game/Art/Shared/Props/&lt;group&gt;/ (ASSET_NAMES.md
    /// section 3): SM_Shared_&lt;thing&gt;.fbx, T_Shared_&lt;stem&gt;_&lt;map&gt;.png at 1024, M_Shared_&lt;stem&gt;.mat (URP Lit) and
    /// PF_Shared_&lt;thing&gt;.prefab (the model and a box collider that fits). The credits: CREDITS.md in the same folder.
    /// No room uses them yet: the real level (Act1.unity) is not started. The weapons wait for the T49 hand grips.
    /// The whole chain: tools/props_stock.sh (Blender, the maps, then BuildAll and Sheet).
    /// Some models carry the Sketchfab NoAI mark: never send one, or a shot of one, to an AI tool.
    /// </summary>
    public static class StockProps
    {
        public const string Folder = "Assets/_Game/Art/Shared/Props";
        public const string ManifestPath = Folder + "/props_manifest.json";
        public const int MaxSize = 1024;
        public const int Aniso = 8;
        private const float Tolerance = 0.01f; // metres, for the size and pivot checks

        // ------------------------------------------------------------------ the manifest (tools/props_stock_maps.py)

        [Serializable] public sealed class Maps { public string BaseColor, Normal, MetallicSmoothness, Occlusion, Emission; }

        [Serializable]
        public sealed class Mat
        {
            public string name, stem, alpha_mode;
            public Maps maps;
            public float[] color, emission, tiling;
            public float alpha = 1f, metallic, smoothness = 0.5f, bump_scale = 1f;
            public string[] warnings;
            public string shader;                     // a shader of its own (the T54 rack LEDs), else URP Lit
            public string[] extra_props, extra_files; // its extra textures: the property, the file of the folder
        }

        [Serializable]
        public sealed class Prop
        {
            public string thing, code, group, source, fbx, mount, note;
            public float turn, scale;
            public int tris_source, tris, budget;
            public float[] size_m; // Blender x (width), y (depth), z (height)
            public bool double_sided;
            public bool keep_uv2; // the model's second UV set stays (a shader reads it): no lightmap UV
            public Mat[] materials;
        }

        [Serializable] public sealed class Manifest { public Prop[] props; }

        public static Manifest Load()
        {
            if (!File.Exists(ManifestPath)) throw new FileNotFoundException("run tools/props_stock.sh first", ManifestPath);
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
        }

        public static string GroupFolder(Prop p) => $"{Folder}/{p.group}";
        public static string ModelPath(Prop p) => $"{GroupFolder(p)}/SM_Shared_{p.thing}.fbx";
        public static string PrefabPath(Prop p) => $"{GroupFolder(p)}/PF_Shared_{p.thing}.prefab";
        public static string MaterialPath(Prop p, Mat m) => $"{GroupFolder(p)}/{m.name}.mat";

        // ------------------------------------------------------------------ the import settings

        /// <summary>The map of a texture file of the folder (the last word of the name), or null.</summary>
        public static string MapOf(string assetPath)
        {
            if (!assetPath.StartsWith(Folder + "/") || !assetPath.EndsWith(".png")) return null;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            foreach (string map in new[] { "BaseColor", "Normal", "MetallicSmoothness", "Occlusion", "Emission", "Mask" })
                if (name.EndsWith("_" + map)) return map;
            return null;
        }

        /// <summary>1024, mipmaps, trilinear, aniso 8, high-quality compression (BC7, BC5 for the normals), as the T52
        /// surfaces. BaseColor and Emission sRGB; the normal map a normal map (OpenGL, green up, as glTF); the metal and
        /// the occlusion linear.</summary>
        public static bool Apply(TextureImporter ti, string map)
        {
            string before = EditorJsonUtility.ToJson(ti);
            bool normal = map == "Normal";
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = map == "BaseColor" || map == "Emission";
            ti.convertToNormalmap = false;
            ti.flipGreenChannel = false;
            ti.mipmapEnabled = true;
            ti.streamingMipmaps = true; // 2026-11-26: on. Off, every texture of the whole level stayed at full size in video memory (1477 MB of a 2 GB card): the frames went 4x slower
            ti.maxTextureSize = MaxSize;
            ti.npotScale = TextureImporterNPOTScale.ToNearest;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = Aniso;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.isReadable = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            bool alpha = map == "BaseColor" || map == "MetallicSmoothness";
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = map == "BaseColor";
            return EditorJsonUtility.ToJson(ti) != before;
        }

        /// <summary>Metres from the file, Y up (the axis turn is baked by Blender), no animation, a lightmap UV for the
        /// baked bounce (ART_LESSONS section 1.4), the materials by name (BuildAll remaps them to M_Shared_*).</summary>
        public static void Apply(ModelImporter mi)
        {
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.addCollider = false;
            mi.generateSecondaryUV = !KeepsUv2(mi.assetPath);
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        /// <summary>True when the manifest marks the model's second UV set as used (keep_uv2).</summary>
        private static bool KeepsUv2(string assetPath)
        {
            if (!File.Exists(ManifestPath)) return false;
            foreach (Prop p in Load().props)
                if (p.keep_uv2 && assetPath == ModelPath(p)) return true;
            return false;
        }

        /// <summary>A material with a shader of its own: the base colour, the emission map and the extra textures.</summary>
        private static Material BuildCustomMaterial(Prop p, Mat m, string path, List<string> problems)
        {
            Shader shader = Shader.Find(m.shader);
            if (shader == null) { problems.Add($"{m.name}: no shader {m.shader}"); shader = Shader.Find("Universal Render Pipeline/Lit"); }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader) { name = m.name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;
            Maps maps = m.maps ?? new Maps();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", Tex(p, maps.BaseColor));
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", Tex(p, maps.Emission));
            if (mat.HasProperty("_BaseColor") && m.color != null && m.color.Length >= 3)
                mat.SetColor("_BaseColor", new Color(m.color[0], m.color[1], m.color[2], 1f));
            for (int i = 0; m.extra_props != null && i < m.extra_props.Length; i++)
            {
                Texture2D t = Tex(p, m.extra_files[i]);
                if (t == null) problems.Add($"{m.name}: the map {m.extra_files[i]} does not load");
                mat.SetTexture(m.extra_props[i], t);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ the build

        [MenuItem("GlorifiedBody/Content/Build Stock Props (T51 models, materials, prefabs)", priority = 28)]
        public static void BuildAll()
        {
            var problems = new List<string>();
            var report = new StringBuilder();
            int changed = 0;
            AssetDatabase.Refresh();
            Manifest manifest = Load();
            // 1. The import settings (StockPropsImporter applies them too, from the first import on).
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string map = MapOf(path);
                if (map == null || !(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                if (Apply(ti, map)) { ti.SaveAndReimport(); changed++; }
            }
            // 2. The materials (a group's material is made once: the cleaning set).
            var materials = new Dictionary<string, Material>();
            foreach (Prop p in manifest.props)
                foreach (Mat m in p.materials)
                {
                    string path = MaterialPath(p, m);
                    if (!materials.ContainsKey(path)) materials[path] = BuildMaterial(p, m, path, problems);
                }
            AssetDatabase.SaveAssets();
            // 3. The models: the materials remapped by name, then the prefab and its checks.
            int built = 0;
            foreach (Prop p in manifest.props)
            {
                string fbx = ModelPath(p);
                if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) { problems.Add($"{p.thing}: no model at {fbx}"); continue; }
                Apply(mi);
                foreach (Mat m in p.materials)
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), materials[MaterialPath(p, m)]);
                mi.SaveAndReimport();
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model == null) { problems.Add($"{p.thing}: the model does not load"); continue; }
                if (BuildPrefab(p, model, problems, report)) built++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[StockProps] the check, Unity metres (x width, y height, z depth), the front to +z:\n" + report);
            foreach (string s in problems) Debug.LogError("[StockProps] " + s);
            Debug.Log($"[StockProps] {built} of {manifest.props.Length} prefabs, {materials.Count} materials, {changed} texture imports changed, {problems.Count} problems.");
            // A failure throws, so a batch run (tools/unity.sh exec) ends with an error; a pass returns and the editor quits normally.
            if (problems.Count > 0 || built != manifest.props.Length) throw new Exception($"[StockProps] {problems.Count} problems, {built} of {manifest.props.Length} prefabs");
        }

        private static Texture2D Tex(Prop p, string file) =>
            string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{GroupFolder(p)}/{file}");

        private static Material BuildMaterial(Prop p, Mat m, string path, List<string> problems)
        {
            if (!string.IsNullOrEmpty(m.shader)) return BuildCustomMaterial(p, m, path, problems);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = m.name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;

            Maps maps = m.maps ?? new Maps();
            Texture2D baseMap = Tex(p, maps.BaseColor), normal = Tex(p, maps.Normal), ms = Tex(p, maps.MetallicSmoothness),
                occlusion = Tex(p, maps.Occlusion), emission = Tex(p, maps.Emission);
            foreach ((string file, Texture2D t) in new[] { (maps.BaseColor, baseMap), (maps.Normal, normal), (maps.MetallicSmoothness, ms), (maps.Occlusion, occlusion), (maps.Emission, emission) })
                if (!string.IsNullOrEmpty(file) && t == null) problems.Add($"{m.name}: the map {file} does not load");

            Color c = m.color != null && m.color.Length >= 3 ? new Color(m.color[0], m.color[1], m.color[2], m.color.Length > 3 ? m.color[3] : 1f) : Color.white;
            if (m.alpha_mode == "transparent") c.a *= m.alpha;
            mat.SetFloat("_WorkflowMode", 1f); // metallic
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", c);
            // One tiling for every map (URP Lit reads _BaseMap_ST for all): a tiled source material (the waiting seats' steel).
            var tiling = m.tiling != null && m.tiling.Length == 2 ? new Vector2(m.tiling[0], m.tiling[1]) : Vector2.one;
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetTexture("_MetallicGlossMap", ms);
            // With a map: metal = R, smoothness = A times _Smoothness. Without: the values of the source material.
            mat.SetFloat("_Metallic", ms != null ? 1f : m.metallic);
            mat.SetFloat("_Smoothness", ms != null ? 1f : Mathf.Clamp01(m.smoothness));
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", m.bump_scale > 0f ? m.bump_scale : 1f);
            mat.SetTexture("_OcclusionMap", occlusion);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_ReceiveShadows", 1f);
            bool cutout = m.alpha_mode == "cutout", transparent = m.alpha_mode == "transparent";
            mat.SetFloat("_Surface", transparent ? 1f : 0f);
            mat.SetFloat("_Blend", 0f); // alpha
            mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.SetFloat("_Cull", cutout || transparent || p.double_sided ? (float)CullMode.Off : (float)CullMode.Back);
            Color e = m.emission != null && m.emission.Length >= 3 ? new Color(m.emission[0], m.emission[1], m.emission[2]) : Color.black;
            if (e.maxColorComponent > 0f)
            {
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", e);
                // A script-made URP Lit material with emission needs BakedEmissive, or URP drops _EMISSION later (T38).
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            // URP's own setup: the blend states, the queue, the keywords.
            global::UnityEditor.BaseShaderGUI.SetMaterialKeywords(mat, global::UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>PF_Shared_&lt;thing&gt;: an empty root with the model under it and a box collider of the model's
        /// bounds (2 cm at least on each axis). Checks: the size against the Blender step, the pivot by the mount, the
        /// model's root at identity, every renderer on a URP Lit material with its maps (a pink or missing texture fails).</summary>
        private static bool BuildPrefab(Prop p, GameObject model, List<string> problems, StringBuilder report)
        {
            var root = new GameObject($"PF_Shared_{p.thing}");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.SetParent(root.transform, false);
            var renderers = inst.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { problems.Add($"{p.thing}: no renderer"); Object.DestroyImmediate(root); return false; }
            Bounds b = renderers[0].bounds;
            int tris = 0;
            foreach (Renderer r in renderers)
            {
                b.Encapsulate(r.bounds);
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                foreach (Material m in r.sharedMaterials)
                {
                    string wantShader = "Universal Render Pipeline/Lit";
                    foreach (Mat pm in p.materials)
                        if (m != null && pm.name == m.name && !string.IsNullOrEmpty(pm.shader)) wantShader = pm.shader; // its own shader
                    if (m == null || m.shader == null || m.shader.name != wantShader)
                        problems.Add($"{p.thing}: a renderer without its material ({(m == null ? "none" : m.name + " " + m.shader?.name)}, want {wantShader})");
                    else if (!AssetDatabase.GetAssetPath(m).StartsWith(Folder))
                        problems.Add($"{p.thing}: the material {m.name} is not remapped");
                }
            }
            var box = root.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = Vector3.Max(b.size, Vector3.one * 0.02f);

            // The checks.
            var bad = new List<string>();
            foreach (Transform t in inst.GetComponentsInChildren<Transform>())
                if (t.localRotation != Quaternion.identity && Quaternion.Angle(t.localRotation, Quaternion.identity) > 0.1f)
                    bad.Add($"{t.name} turned {t.localEulerAngles}");
            var want = new Vector3(p.size_m[0], p.size_m[2], p.size_m[1]);
            if ((b.size - want).magnitude > Tolerance) bad.Add($"size {V(b.size)}, the Blender step gave {V(want)}");
            if (p.mount != "source" && Mathf.Abs(b.center.x) > Tolerance) bad.Add($"centre x {b.center.x:0.000}");
            switch (p.mount)
            {
                case "source": // the source origin stays on purpose (the key board and its DUTY KEY share it)
                    break;
                case "ceiling":
                    if (Mathf.Abs(b.max.y) > Tolerance) bad.Add($"top {b.max.y:0.000}, not 0");
                    if (Mathf.Abs(b.center.z) > Tolerance) bad.Add($"centre z {b.center.z:0.000}");
                    break;
                case "wall":
                    if (Mathf.Abs(b.min.y) > Tolerance) bad.Add($"floor {b.min.y:0.000}, not 0");
                    if (Mathf.Abs(b.min.z) > Tolerance) bad.Add($"back {b.min.z:0.000}, not 0");
                    break;
                default:
                    if (Mathf.Abs(b.min.y) > Tolerance) bad.Add($"floor {b.min.y:0.000}, not 0");
                    if (Mathf.Abs(b.center.z) > Tolerance) bad.Add($"centre z {b.center.z:0.000}");
                    break;
            }
            if (tris > Math.Max(p.budget, p.tris) + 2) bad.Add($"{tris} triangles over the budget {p.budget}");
            foreach (string s in bad) problems.Add($"{p.thing}: {s}");
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-20} {1,-5} {2,-8} size {3} tris {4,6} materials {5} {6}",
                p.thing, p.code, p.mount, V(b.size), tris, p.materials.Length, bad.Count == 0 ? "OK" : "FAIL " + string.Join("; ", bad)));

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(p), out bool ok);
            Object.DestroyImmediate(root);
            if (!ok) problems.Add($"{p.thing}: the prefab did not save");
            return ok && bad.Count == 0;
        }

        private static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.000} x {1:0.000} x {2:0.000}", v.x, v.y, v.z);

        // ------------------------------------------------------------------ the check shots

        /// <summary>
        /// The check shots for tools/props_stock_sheet.py: for each prefab a front view (from +z, so the front shows)
        /// and a three-quarter view, 512 px, under a sun and a flat ambient, on a grey floor (a wall behind a wall prop,
        /// a ceiling over a ceiling prop); then the line-up of every prop at its true size beside a 1.70 m figure (Lucy's
        /// height), with the label places in lineup.json. Nothing is saved: an unsaved scene.
        /// Output: ~/MEGA/glorified/renders/tests/T51_stock_props/unity_import/shots/.
        /// </summary>
        [MenuItem("GlorifiedBody/Checks/Stock Props Sheet (shots in renders/tests/T51_stock_props/unity_import/shots)", priority = 63)]
        public static void Sheet()
        {
            string outDir = AutomationArgs.Get("-gbPropShots", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T51_stock_props/unity_import/shots"));
            Directory.CreateDirectory(outDir);
            Manifest manifest = Load();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ambient = new Color(0.36f, 0.36f, 0.39f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient.linear);
            RenderSettings.ambientProbe = sh;
            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f); // from the front right, above
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.09f, 0.1f);
            cam.fieldOfView = 30f;
            var grey = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            grey.SetColor("_BaseColor", new Color(0.32f, 0.32f, 0.33f));
            grey.SetFloat("_Smoothness", 0.1f);

            int shots = 0, failed = 0;
            var placed = new List<(Prop p, GameObject go, Bounds b)>();
            foreach (Prop p in manifest.props)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(p));
                if (prefab == null) { Debug.LogError($"[StockProps] no prefab for {p.thing}"); failed++; continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var box = go.GetComponent<BoxCollider>();
                var b = new Bounds(box.center, box.size); // the root stands at the origin (a collider's own bounds wait for the physics step)
                float span = Mathf.Max(b.size.x, b.size.y, b.size.z);
                var stage = new GameObject("Stage");
                if (p.mount == "ceiling") Quad(stage, grey, new Vector3(0f, 0.001f, 0f), Quaternion.Euler(-90f, 0f, 0f), span * 4f);
                else Quad(stage, grey, new Vector3(0f, -0.001f, 0f), Quaternion.Euler(90f, 0f, 0f), span * 4f);
                if (p.mount == "wall") Quad(stage, grey, new Vector3(0f, span, -0.001f), Quaternion.Euler(0f, 180f, 0f), span * 4f);
                float radius = b.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                cam.nearClipPlane = Mathf.Max(0.005f, dist - radius * 3f);
                cam.farClipPlane = dist + radius * 6f;
                float up = p.mount == "ceiling" ? -1f : 1f;
                var views = new (string name, Vector3 dir)[]
                {
                    ("front", new Vector3(0f, 0.12f * up, 1f).normalized),
                    ("three_quarter", new Vector3(0.75f, 0.45f * up, 1f).normalized),
                };
                // A vehicle (over 3 m) also gets its side and its back: the van's patch, the coupe's plate.
                if (span > 3f)
                    views = new List<(string, Vector3)>(views)
                    {
                        ("side", new Vector3(1f, 0.2f, 0f).normalized),
                        ("back", new Vector3(0f, 0.2f, -1f).normalized),
                    }.ToArray();
                foreach ((string name, Vector3 dir) in views)
                {
                    cam.transform.position = b.center + dir * dist;
                    cam.transform.LookAt(b.center);
                    string file = Path.Combine(outDir, $"{p.thing}_{name}.png");
                    if (ShotRenderer.Render(cam, file, 512, 512, useTargetTexture: true)) shots++;
                    else failed++;
                }
                Object.DestroyImmediate(stage);
                go.SetActive(false);
                placed.Add((p, go, b));
            }

            // The line-up: every prop at its true size, in rows one above the other (3 m apart), a 1.70 m capsule at the
            // start of each row, seen from the front by an orthographic camera, so the sizes compare.
            var figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(figure.GetComponent<Collider>());
            figure.transform.localScale = new Vector3(0.45f, 0.85f, 0.45f);
            var red = new Material(grey);
            red.SetColor("_BaseColor", new Color(0.55f, 0.2f, 0.18f));
            figure.GetComponent<Renderer>().sharedMaterial = red;
            const int rows = 5;
            const float rowGap = 3f;
            int perRow = Mathf.CeilToInt(placed.Count / (float)rows);
            float x = 0f, widest = 0f;
            var lineup = new List<(string thing, Bounds b)>();
            for (int i = 0; i < placed.Count; i++)
            {
                int row = i / perRow;
                float y0 = -row * rowGap;
                if (i % perRow == 0)
                {
                    var fig = Object.Instantiate(figure);
                    fig.transform.position = new Vector3(0.25f, y0 + 0.85f, 0f);
                    x = 0.8f;
                }
                (Prop p, GameObject go, Bounds b) = placed[i];
                var copy = Object.Instantiate(go);
                copy.SetActive(true);
                float lift = p.mount == "ceiling" ? b.size.y : 0f; // a ceiling prop hangs from its top: stand it on the floor
                copy.transform.position = new Vector3(x + b.size.x * 0.5f, y0 + lift, 0f);
                lineup.Add((p.thing, new Bounds(b.center + copy.transform.position, b.size)));
                x += b.size.x + 0.35f;
                widest = Mathf.Max(widest, x);
            }
            Object.DestroyImmediate(figure);
            for (int r = 0; r < rows; r++)
            {
                var strip = new GameObject("Floor");
                Quad(strip, grey, new Vector3(widest * 0.5f, -r * rowGap - 0.001f, 0f), Quaternion.Euler(90f, 0f, 0f), 1f);
                strip.transform.GetChild(0).localScale = new Vector3(widest + 1f, 3f, 1f);
            }
            const int lw = 3200, lh = 2000;
            cam.orthographic = true;
            cam.aspect = (float)lw / lh;
            cam.transform.rotation = Quaternion.Euler(4f, 180f, 0f);
            float tall = rows * rowGap;
            cam.orthographicSize = Mathf.Max(tall * 0.5f, widest / cam.aspect * 0.5f) * 1.04f;
            Vector3 middle = new Vector3(widest * 0.5f, -tall * 0.5f + rowGap - 0.35f, 0f);
            cam.transform.position = middle - cam.transform.forward * 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            // The label places in pixels from the top left, under each prop, for the sheet script.
            var px = new StringBuilder("{\"width\": " + lw + ", \"height\": " + lh + ", \"labels\": [\n");
            for (int i = 0; i < lineup.Count; i++)
            {
                Bounds ob = lineup[i].b;
                Vector3 vp = cam.WorldToViewportPoint(new Vector3(ob.center.x, ob.min.y, ob.max.z));
                px.Append(i == 0 ? "" : ",\n").Append(string.Format(CultureInfo.InvariantCulture, "  {{\"thing\": \"{0}\", \"u\": {1:0.0}, \"v\": {2:0.0}}}",
                    lineup[i].thing, vp.x * lw, (1f - vp.y) * lh));
            }
            px.Append("\n]}\n");
            File.WriteAllText(Path.Combine(outDir, "lineup.json"), px.ToString());
            if (ShotRenderer.Render(cam, Path.Combine(outDir, "lineup.png"), lw, lh, useTargetTexture: true)) shots++;
            else failed++;
            Debug.Log($"[StockProps] check: {shots} shots in {outDir}, {failed} failed.");
            if (failed > 0 || shots == 0) throw new Exception($"[StockProps] {failed} shots failed");
        }

        private static void Quad(GameObject parent, Material m, Vector3 pos, Quaternion rot, float size)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent.transform, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = rot;
            q.transform.localScale = new Vector3(size, size, 1f);
            q.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }

    /// <summary>The import settings of StockProps on every model and map of its folder, from the first import on.</summary>
    public sealed class StockPropsImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            string map = StockProps.MapOf(assetPath);
            if (map != null) StockProps.Apply((TextureImporter)assetImporter, map);
        }

        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith(StockProps.Folder + "/") && assetPath.EndsWith(".fbx"))
                StockProps.Apply((ModelImporter)assetImporter);
        }
    }
}
#endif
