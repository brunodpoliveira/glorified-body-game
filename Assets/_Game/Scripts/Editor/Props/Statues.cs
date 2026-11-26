#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// The four statue copies of the art puzzle (T62, CANON round 372; DEMO_PLAN §10.5b and §10.5c): Puritas, Tuccia, Modesty and
    /// the Veiled Christ, TRELLIS.2 meshes baked to about 60,000 triangles, one marble material (a flat colour, a normal map, an AO
    /// map). One set of files for each statue in Assets/_Game/Art/Shared/Statues/ (ASSET_NAMES.md section 3):
    /// SM_Shared_statue_&lt;thing&gt;.fbx, T_Shared_statue_&lt;thing&gt;_Normal.png and _Occlusion.png, M_Shared_statue_&lt;thing&gt;.mat (URP Lit)
    /// and PF_Shared_statue_&lt;thing&gt;.prefab: an empty root (the pivot at the floor centre, the face to +z) and the model under it
    /// ("Model", a nested instance of the FBX, turned by the statue's yaw). No collider: the user of the prefab adds its own simple one.
    /// A FIXED MESH (Bruno fixes the faces and the specks later): tools/statues_import.sh writes the FBX and the maps over the old
    /// files. They keep their .meta files, so the prefabs, the materials and the scenes follow with no change of code. The chain:
    /// tools/statues_import.sh (Blender, then BuildAll). The folder is not the stock props folder: StockPropsImporter caps its maps
    /// at 1024 and wants its manifest.
    /// </summary>
    public static class Statues
    {
        public const string Folder = "Assets/_Game/Art/Shared/Statues";

        /// <summary>The marble of the T62 bake (statue_bake.py): a linear colour, roughness 0.38. No grunge (the hospital is working).</summary>
        public static readonly Color MarbleLinear = new Color(0.86f, 0.85f, 0.82f);
        public const float Roughness = 0.38f;

        public sealed class Statue
        {
            public string thing;     // the file stem: puritas, tuccia, modesty, veiled_christ
            public string title;
            public float height;     // m, the real size of the T62 bake (y)
            public float length;     // m, the longest flat side after the turn (x or z)
            public float yaw;        // degrees: the turn of the model so its face (the front of the source picture) looks to +z
            public int maxSize;      // the import size of its maps
        }

        /// <summary>
        /// The four, oldest first. The facing: the T62 bake writes the face to +z of the GLB (the camera side of the source
        /// picture), and tools/statues_blender.py keeps it at +z in Unity. The Veiled Christ lies along z in the file (its source
        /// picture saw the long side, the bake put the length on the depth axis): its long side, the side that shows the face, is at +x,
        /// so a turn of -90 degrees brings it to +z. The sizes are checked by BuildAll.
        /// Modesty keeps 2048 maps: the giant Modesty of the foyer (x2) fills the low cameras. The other three are props of 1024.
        /// </summary>
        public static readonly Statue[] All =
        {
            new Statue { thing = "puritas", title = "Puritas (Corradini)", height = 0.75f, length = 0.48f, yaw = 0f, maxSize = 1024 },
            new Statue { thing = "tuccia", title = "The Vestal Tuccia (Corradini)", height = 1.6f, length = 0.51f, yaw = 0f, maxSize = 1024 },
            new Statue { thing = "modesty", title = "Modesty (Corradini)", height = 1.6f, length = 0.79f, yaw = 0f, maxSize = 2048 },
            new Statue { thing = "veiled_christ", title = "The Veiled Christ (Sanmartino)", height = 0.66f, length = 1.8f, yaw = -90f, maxSize = 1024 },
        };

        public static Statue Find(string thing) => All.FirstOrDefault(s => s.thing == thing);
        public static string ModelPath(string thing) => $"{Folder}/SM_Shared_statue_{thing}.fbx";
        public static string PrefabPath(string thing) => $"{Folder}/PF_Shared_statue_{thing}.prefab";
        public static string MaterialPath(string thing) => $"{Folder}/M_Shared_statue_{thing}.mat";
        public static string MapPath(string thing, string map) => $"{Folder}/T_Shared_statue_{thing}_{map}.png";

        /// <summary>The statue of a file of the folder, or null.</summary>
        public static Statue Of(string assetPath)
        {
            if (!assetPath.StartsWith(Folder + "/")) return null;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            return All.FirstOrDefault(s => name.Contains("_statue_" + s.thing) && (name.EndsWith("_statue_" + s.thing) || name.EndsWith("_Normal") || name.EndsWith("_Occlusion")));
        }

        // ------------------------------------------------------------------ the import settings

        /// <summary>The normal map a normal map (OpenGL, green up, as glTF); the AO linear (URP reads its green channel; the bake is grey).</summary>
        public static bool Apply(TextureImporter ti, Statue s)
        {
            string before = EditorJsonUtility.ToJson(ti);
            bool normal = ti.assetPath.EndsWith("_Normal.png");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.sRGBTexture = false;
            ti.convertToNormalmap = false;
            ti.flipGreenChannel = false;
            ti.mipmapEnabled = true;
            ti.streamingMipmaps = true; // 2026-11-26: on. Off, every texture of the whole level stayed at full size in video memory (1477 MB of a 2 GB card): the frames went 4x slower
            ti.maxTextureSize = s.maxSize;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.isReadable = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            return EditorJsonUtility.ToJson(ti) != before;
        }

        /// <summary>Metres from the file, Y up (Blender bakes the axis turn), no animation, the normals from the file, Mikk tangents
        /// (the bake's tangent space), no lightmap UV (the copies move; the live light of Act1 has no bake), the material remapped.</summary>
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
            mi.generateSecondaryUV = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        // ------------------------------------------------------------------ the build

        [MenuItem("GlorifiedBody/Content/Build Statues (T62 copies, materials, prefabs)", priority = 29)]
        public static void BuildAll()
        {
            var problems = new List<string>();
            var report = new StringBuilder();
            AssetDatabase.Refresh();
            int changed = 0, built = 0;
            foreach (Statue s in All)
            {
                foreach (string map in new[] { "Normal", "Occlusion" })
                {
                    string path = MapPath(s.thing, map);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) { problems.Add($"{s.thing}: no map {path} (run tools/statues_import.sh)"); continue; }
                    if (Apply(ti, s)) { ti.SaveAndReimport(); changed++; }
                }
                Material mat = BuildMaterial(s, problems);
                if (!(AssetImporter.GetAtPath(ModelPath(s.thing)) is ModelImporter mi)) { problems.Add($"{s.thing}: no model {ModelPath(s.thing)} (run tools/statues_import.sh)"); continue; }
                Apply(mi);
                // Every material of the file (the Blender step names it M_Shared_statue_<thing>; a file from elsewhere may not) to the statue's own.
                foreach (var id in mi.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).ToList()) mi.RemoveRemap(id);
                foreach (string name in SourceMaterials(mi)) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
                mi.SaveAndReimport();
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(s.thing));
                if (model == null) { problems.Add($"{s.thing}: the model does not load"); continue; }
                if (BuildPrefab(s, model, mat, problems, report)) built++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Statues] the check, Unity metres (x width, y height, z depth), the face to +z:\n" + report);
            foreach (string p in problems) Debug.LogError("[Statues] " + p);
            Debug.Log($"[Statues] {built} of {All.Length} prefabs, {changed} texture imports changed, {problems.Count} problems.");
            if (problems.Count > 0 || built != All.Length) throw new Exception($"[Statues] {problems.Count} problems, {built} of {All.Length} prefabs");
        }

        /// <summary>The names of the materials in the model file (from its sub-assets after an import with the materials in the prefab).</summary>
        private static IEnumerable<string> SourceMaterials(ModelImporter mi)
        {
            var names = new HashSet<string> { "M_Shared_statue_" + Of(mi.assetPath)?.thing };
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(mi.assetPath))
                if (o is Material m) names.Add(m.name);
            foreach (Renderer r in AssetDatabase.LoadAllAssetsAtPath(mi.assetPath).OfType<Renderer>())
                foreach (Material m in r.sharedMaterials) if (m != null) names.Add(m.name);
            return names.Where(n => !string.IsNullOrEmpty(n));
        }

        private static Material BuildMaterial(Statue s, List<string> problems)
        {
            string path = MaterialPath(s.thing);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader) { name = "M_Shared_statue_" + s.thing }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath(s.thing, "Normal"));
            Texture2D ao = AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath(s.thing, "Occlusion"));
            if (normal == null || ao == null) problems.Add($"{s.thing}: a map does not load (normal {normal != null}, AO {ao != null})");
            mat.SetFloat("_WorkflowMode", 1f); // metallic
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", MarbleLinear.gamma); // the material colour is sRGB; the bake's value is linear
            mat.SetTexture("_MetallicGlossMap", null);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 1f - Roughness);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1f);
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.SetTexture("_EmissionMap", null);
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_ReceiveShadows", 1f);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            global::UnityEditor.BaseShaderGUI.SetMaterialKeywords(mat, global::UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// PF_Shared_statue_&lt;thing&gt;: made once, then changed in place (the scenes keep their link): the "Model" child, a nested
        /// instance of the FBX, turned by the yaw, its renderers on the marble, shadows on. Checks: the size and the pivot at the floor
        /// centre (2 cm), one renderer at least, the maps on the material.
        /// </summary>
        private static bool BuildPrefab(Statue s, GameObject model, Material mat, List<string> problems, StringBuilder report)
        {
            string path = PrefabPath(s.thing);
            bool loaded = File.Exists(path);
            GameObject root = loaded ? PrefabUtility.LoadPrefabContents(path) : new GameObject($"PF_Shared_statue_{s.thing}");
            try
            {
                Transform holder = root.transform.Find("Model");
                bool stale = holder != null && PrefabUtility.GetCorrespondingObjectFromSource(holder.gameObject) != model;
                if (stale) { Object.DestroyImmediate(holder.gameObject); holder = null; }
                if (holder == null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    inst.name = "Model";
                    inst.transform.SetParent(root.transform, false);
                    holder = inst.transform;
                }
                holder.localPosition = Vector3.zero;
                holder.localRotation = Quaternion.Euler(0f, s.yaw, 0f);
                holder.localScale = Vector3.one;
                Renderer[] renderers = holder.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) { problems.Add($"{s.thing}: no renderer"); return false; }
                int tris = 0;
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    b.Encapsulate(r.bounds);
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) tris += (int)Enumerable.Range(0, mf.sharedMesh.subMeshCount).Sum(i => (long)mf.sharedMesh.GetIndexCount(i)) / 3;
                }
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                if (Mathf.Abs(b.size.y - s.height) > 0.02f) problems.Add($"{s.thing}: {b.size.y:0.000} m high, {s.height} wanted");
                if (Mathf.Abs(Mathf.Max(b.size.x, b.size.z) - s.length) > 0.03f) problems.Add($"{s.thing}: {Mathf.Max(b.size.x, b.size.z):0.000} m across, {s.length} wanted");
                if (b.size.x < b.size.z) problems.Add($"{s.thing}: the wide side is not along x after the turn, so the face is not to +z (x {b.size.x:0.00}, z {b.size.z:0.00})");
                if (Mathf.Abs(b.min.y) > 0.02f || Mathf.Abs(b.center.x) > 0.05f || Mathf.Abs(b.center.z) > 0.05f)
                    problems.Add($"{s.thing}: the pivot is not at the floor centre (min y {b.min.y:0.000}, centre x {b.center.x:0.000} z {b.center.z:0.000})");
                if (mat.GetTexture("_BumpMap") == null || mat.GetTexture("_OcclusionMap") == null) problems.Add($"{s.thing}: the material has no normal or AO map");
                report.AppendLine($"  {s.thing}: {b.size.x:0.000} x {b.size.y:0.000} x {b.size.z:0.000} m, centre {b.center.x:0.000} {b.center.z:0.000}, min y {b.min.y:0.000}, {tris} triangles, yaw {s.yaw}, maps {s.maxSize}");
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                if (loaded) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ the users

        /// <summary>
        /// An instance of the statue prefab (the link kept: a fixed mesh reaches every scene), its foot at the point, turned and scaled.
        /// Null when the prefab is missing (run tools/statues_import.sh): the caller keeps its stand-in.
        /// </summary>
        public static GameObject Place(Transform parent, string thing, string name, Vector3 foot, Quaternion rotation, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(thing));
            if (prefab == null) { Debug.LogError($"[Statues] no prefab {PrefabPath(thing)}: run tools/statues_import.sh; the stand-in stays"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(foot, rotation);
            go.transform.localScale = Vector3.one * scale / (parent != null ? parent.lossyScale.x : 1f);
            return go;
        }

        // ------------------------------------------------------------------ the check shots

        /// <summary>BuildAll, then Sheet, in one batch run. Batch: tools/unity.sh exec GlorifiedBody.Editor.Props.Statues.BuildAndSheet</summary>
        public static void BuildAndSheet()
        {
            BuildAll();
            Sheet();
        }

        /// <summary>
        /// The check of the facing and the material: each prefab in an empty scene, a key light, shot from the front (+z), the side (+x)
        /// and the three-quarter, 900 x 900, to runs/statues/. Batch: tools/unity.sh exec GlorifiedBody.Editor.Props.Statues.Sheet
        /// </summary>
        public static void Sheet()
        {
            string dir = Path.GetFullPath("runs/statues");
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.34f);
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.3f;
            key.shadows = LightShadows.Hard;
            key.transform.rotation = Quaternion.Euler(40f, 150f, 0f); // from the front left, high
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 2f;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.25f, 0.25f, 0.27f) };
            foreach (Statue s in All)
            {
                GameObject go = Place(null, s.thing, s.thing, Vector3.zero, Quaternion.identity, 1f);
                if (go == null) continue;
                Bounds b = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                float d = Mathf.Max(b.size.x, b.size.y, b.size.z) * 2.2f;
                Vector3 look = b.center;
                foreach ((string view, float deg) in new[] { ("front", 0f), ("q34", 35f), ("side", 90f) })
                {
                    Vector3 dir2 = Quaternion.Euler(0f, deg, 0f) * Vector3.forward; // from +z, turning to +x
                    Vector3 eye = look + dir2 * d + Vector3.up * b.size.y * 0.15f;
                    Shot(Path.Combine(dir, $"{s.thing}_{view}.png"), eye, Quaternion.LookRotation(look - eye), 35f, 900, 900);
                }
                Object.DestroyImmediate(go);
            }
            Debug.Log("[Statues] the check shots in " + dir);
        }

        private static void Shot(string file, Vector3 at, Quaternion rot, float fov, int w, int h)
        {
            var go = new GameObject("[Still]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(at, rot);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.12f, 0.13f);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
    }

    /// <summary>The import settings of Statues on its maps and models, from the first import on (a fixed file dropped in keeps them).</summary>
    public sealed class StatuesImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            Statues.Statue s = Statues.Of(assetPath);
            if (s != null && assetPath.EndsWith(".png")) Statues.Apply((TextureImporter)assetImporter, s);
        }

        private void OnPreprocessModel()
        {
            if (Statues.Of(assetPath) != null && assetPath.EndsWith(".fbx")) Statues.Apply((ModelImporter)assetImporter);
        }
    }
}
#endif
