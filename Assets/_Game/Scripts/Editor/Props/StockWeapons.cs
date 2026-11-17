#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// The T51 stock weapons (2026-11-17; ~/MEGA/glorified/production/tests/T51_stock_props/README.md) in
    /// Assets/_Game/Art/Shared/Weapons/&lt;thing&gt;/: SM_Shared_&lt;thing&gt;.fbx with its hold points as empties,
    /// T_Shared_&lt;thing&gt;_&lt;map&gt;.png at 1024, M_Shared_&lt;thing&gt;.mat (URP Lit) and PF_Weapon_&lt;thing&gt;.prefab.
    /// The prefab's root is the grip: the model under it, and the points "grip" (at zero), "muzzle", "support", "forearm"
    /// as its children. InvectorEnemyFactory puts the prefabs on the enemy kinds (EnemyGun and EnemyShield read the
    /// points by name). The whole chain: tools/weapons_stock.sh. Credits: CREDITS.md in the same folder.
    /// Some models carry the Sketchfab NoAI mark (W6c, the scalpel): never send one, or a shot of one, to an AI tool.
    /// </summary>
    public static class StockWeapons
    {
        public const string Folder = "Assets/_Game/Art/Shared/Weapons";
        public const string ManifestPath = Folder + "/weapons_manifest.json";
        public static readonly string[] PointNames = { "grip", "muzzle", "support", "forearm" };

        [Serializable] public sealed class Point { public string name; public float[] at; }

        [Serializable]
        public sealed class Weapon
        {
            public string thing, code, fbx;
            public float roll;
            public float[] size_m;
            public bool double_sided;
            public StockProps.Mat[] materials;
            public Point[] points;
        }

        [Serializable] public sealed class Manifest { public Weapon[] props; }

        public static string ModelPath(string thing) => $"{Folder}/{thing}/SM_Shared_{thing}.fbx";
        public static string PrefabPath(string thing) => $"{Folder}/{thing}/PF_Weapon_{thing}.prefab";

        /// <summary>The weapon's prefab, or null before tools/weapons_stock.sh (the vendor model stays then).</summary>
        public static GameObject Load(string thing) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(thing));

        /// <summary>The map of a texture file of the folder (the last word of the name), or null.</summary>
        public static string MapOf(string assetPath)
        {
            if (!assetPath.StartsWith(Folder + "/") || !assetPath.EndsWith(".png")) return null;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            foreach (string map in new[] { "BaseColor", "Normal", "MetallicSmoothness", "Occlusion", "Emission" })
                if (name.EndsWith("_" + map)) return map;
            return null;
        }

        /// <summary>Batch: tools/unity.sh exec GlorifiedBody.Editor.Props.StockWeapons.BuildAll</summary>
        [MenuItem("GlorifiedBody/Content/Build Stock Weapons (T51 models, materials, prefabs)", priority = 29)]
        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            if (!File.Exists(ManifestPath)) throw new FileNotFoundException("run tools/weapons_stock.sh first", ManifestPath);
            Manifest manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            var problems = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string map = MapOf(path);
                if (map != null && AssetImporter.GetAtPath(path) is TextureImporter ti && StockProps.Apply(ti, map)) ti.SaveAndReimport();
            }
            int built = 0;
            foreach (Weapon w in manifest.props)
            {
                var materials = new Dictionary<string, Material>();
                foreach (StockProps.Mat m in w.materials) materials[m.name] = BuildMaterial(w, m, problems);
                AssetDatabase.SaveAssets();
                string fbx = ModelPath(w.thing);
                if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) { problems.Add($"{w.thing}: no model at {fbx}"); continue; }
                StockProps.Apply(mi);
                foreach (StockProps.Mat m in w.materials)
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), materials[m.name]);
                mi.SaveAndReimport();
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model == null) { problems.Add($"{w.thing}: the model does not load"); continue; }
                if (BuildPrefab(w, model, problems)) built++;
            }
            AssetDatabase.SaveAssets();
            foreach (string s in problems) Debug.LogError("[StockWeapons] " + s);
            Debug.Log($"[StockWeapons] {built} of {manifest.props.Length} prefabs, {problems.Count} problems.");
            if (problems.Count > 0 || built != manifest.props.Length) throw new Exception($"[StockWeapons] {problems.Count} problems, {built} of {manifest.props.Length} prefabs");
        }

        /// <summary>
        /// PF_Weapon_&lt;thing&gt;: the root at the grip, the model under it (turned by roll about the muzzle line), and
        /// the points as the root's children. Checks: a grip point, every renderer on its URP Lit material, the size
        /// against the Blender step.
        /// </summary>
        private static bool BuildPrefab(Weapon w, GameObject model, List<string> problems)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var found = new Dictionary<string, Vector3>();
            foreach (string n in PointNames)
            {
                Transform t = FindDeep(inst.transform, n);
                if (t == null) continue;
                found[n] = inst.transform.InverseTransformPoint(t.position);
                Object.DestroyImmediate(t.gameObject); // the root's own children replace the FBX empties
            }
            if (!found.TryGetValue("grip", out Vector3 grip)) { problems.Add($"{w.thing}: no grip point in {ModelPath(w.thing)}"); Object.DestroyImmediate(inst); return false; }
            // The roll turns the model about the muzzle line (+z), around the grip.
            Quaternion roll = Quaternion.AngleAxis(w.roll, Vector3.forward);
            var root = new GameObject($"PF_Weapon_{w.thing}");
            inst.name = "model";
            inst.transform.SetParent(root.transform, false);
            inst.transform.localRotation = roll;
            inst.transform.localPosition = -(roll * grip);
            foreach (string n in PointNames)
            {
                if (!found.TryGetValue(n, out Vector3 p)) continue;
                var point = new GameObject(n).transform;
                point.SetParent(root.transform, false);
                point.localPosition = roll * (p - grip);
            }

            var bad = new List<string>();
            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) bad.Add("no renderer");
            Bounds b = new Bounds();
            bool any = false;
            foreach (Renderer r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds local = mf.sharedMesh.bounds; // in the model's own axes (the roll left out)
                    if (!any) { b = local; any = true; } else b.Encapsulate(local);
                }
                foreach (Material m in r.sharedMaterials)
                    if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit" || !AssetDatabase.GetAssetPath(m).StartsWith(Folder))
                        bad.Add($"a renderer without its URP Lit material ({(m == null ? "none" : m.name)})");
            }
            var want = new Vector3(w.size_m[0], w.size_m[2], w.size_m[1]);
            if (any && (b.size - want).magnitude > 0.01f) bad.Add($"size {V(b.size)}, the Blender step gave {V(want)}");
            string pts = string.Join(", ", found.Keys);
            foreach (string s in bad) problems.Add($"{w.thing}: {s}");
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(w.thing), out bool ok);
            Object.DestroyImmediate(root);
            if (!ok) problems.Add($"{w.thing}: the prefab did not save");
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[StockWeapons] {0} ({1}): size {2}, points {3}, grip->muzzle {4}, roll {5}",
                w.thing, w.code, V(b.size), pts, found.TryGetValue("muzzle", out Vector3 mz) ? $"{(mz - grip).magnitude:0.000} m" : "-", w.roll));
            return ok && bad.Count == 0;
        }

        /// <summary>A URP Lit material from the manifest (the same rules as StockProps' materials, in this folder).</summary>
        private static Material BuildMaterial(Weapon w, StockProps.Mat m, List<string> problems)
        {
            string path = $"{Folder}/{w.thing}/{m.name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = m.name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;
            StockProps.Maps maps = m.maps ?? new StockProps.Maps();
            Texture2D Tex(string file)
            {
                if (string.IsNullOrEmpty(file)) return null;
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{w.thing}/{file}");
                if (t == null) problems.Add($"{m.name}: the map {file} does not load");
                return t;
            }
            Texture2D baseMap = Tex(maps.BaseColor), normal = Tex(maps.Normal), ms = Tex(maps.MetallicSmoothness), occlusion = Tex(maps.Occlusion);
            Color c = m.color != null && m.color.Length >= 3 ? new Color(m.color[0], m.color[1], m.color[2], m.color.Length > 3 ? m.color[3] : 1f) : Color.white;
            bool cutout = m.alpha_mode == "cutout", transparent = m.alpha_mode == "transparent";
            if (transparent) c.a *= m.alpha;
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", c);
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.SetFloat("_Metallic", ms != null ? 1f : m.metallic);
            mat.SetFloat("_Smoothness", ms != null ? 1f : Mathf.Clamp01(m.smoothness));
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", m.bump_scale > 0f ? m.bump_scale : 1f);
            mat.SetTexture("_OcclusionMap", occlusion);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.SetFloat("_Surface", transparent ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.SetFloat("_Cull", cutout || transparent || w.double_sided ? (float)CullMode.Off : (float)CullMode.Back);
            mat.SetTexture("_EmissionMap", null);
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            global::UnityEditor.BaseShaderGUI.SetMaterialKeywords(mat, global::UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.000} x {1:0.000} x {2:0.000}", v.x, v.y, v.z);
    }

    /// <summary>The import settings of StockWeapons on every model and map of its folder, from the first import on.</summary>
    public sealed class StockWeaponsImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            string map = StockWeapons.MapOf(assetPath);
            if (map != null) StockProps.Apply((TextureImporter)assetImporter, map);
        }

        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith(StockWeapons.Folder + "/") && assetPath.EndsWith(".fbx"))
                StockProps.Apply((ModelImporter)assetImporter);
        }
    }
}
#endif
