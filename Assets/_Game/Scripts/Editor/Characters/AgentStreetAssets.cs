#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Editor.Characters
{
    /// <summary>
    /// The box of roses of the men in black (T69, rounds 431 to 433, 443, 464) as the prefab AgentDraw loads:
    /// Assets/_Game/Resources/Agents/PF_rose_box. From Assets/_Game/Art/Agents/RoseBox/SM_rose_box.fbx and its atlas
    /// (tools/rose_box.sh wrote them). The root is the carry point: the middle of the box, the long side along +z, the lid up.
    /// Its children: Base and Tray (they fall with the box), Lid (with its Window: it flies off at the draw), Rose_01 to Rose_12 (the
    /// debris). Base, Lid and each rose carry a box collider; AgentDraw turns them off while he carries the box.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Characters.AgentStreetAssets.BuildRoseBox
    /// </summary>
    public static class AgentStreetAssets
    {
        public const string Folder = "Assets/_Game/Art/Agents/RoseBox";
        public const string Fbx = Folder + "/SM_rose_box.fbx";
        public const string Atlas = Folder + "/T_rose_box_atlas.png";
        public const string PrefabPath = "Assets/_Game/Resources/" + AgentDraw.BoxResource + ".prefab";

        public static void BuildRoseBox()
        {
            if (!File.Exists(Fbx) || !File.Exists(Atlas)) { Debug.LogError($"[AgentStreetAssets] no {Fbx} or {Atlas} (run tools/rose_box.sh)"); return; }
            AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(Atlas) is TextureImporter ti)
            {
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 512;
                ti.SaveAndReimport();
            }
            AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(Fbx) is ModelImporter mi)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.globalScale = 1f;
                mi.useFileScale = true;
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
            Material card = Mat(Folder + "/M_rose_box.mat", transparent: false);
            Material film = Mat(Folder + "/M_rose_box_window.mat", transparent: true);

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = new GameObject("PF_rose_box");
            var pivot = new GameObject("pivot");
            GameObject instance = Object.Instantiate(model, pivot.transform);
            Transform Part(string n) => instance.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            Transform base_ = Part("rose_box_base"), tray = Part("rose_box_tray"), lid = Part("rose_box_lid"), window = Part("rose_box_window");
            var roses = instance.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("rose_") && !t.name.StartsWith("rose_box")).OrderBy(t => t.name).ToList();
            if (base_ == null || tray == null || lid == null || roses.Count != AgentDraw.Roses)
            {
                Debug.LogError($"[AgentStreetAssets] the FBX lacks a part: base {base_ != null}, tray {tray != null}, lid {lid != null}, window {window != null}, roses {roses.Count}");
                Object.DestroyImmediate(pivot);
                Object.DestroyImmediate(root);
                return;
            }
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = r.transform == window ? film : card;
                r.shadowCastingMode = r.transform == window ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            // The long side along +z, the middle of the closed box at the root.
            Bounds b = base_.GetComponent<Renderer>().bounds;
            b.Encapsulate(lid.GetComponent<Renderer>().bounds);
            if (b.size.x > b.size.z) pivot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            b = base_.GetComponent<Renderer>().bounds;
            b.Encapsulate(lid.GetComponent<Renderer>().bounds);
            pivot.transform.position = -b.center;

            base_.SetParent(root.transform, true); base_.name = "Base";
            tray.SetParent(root.transform, true); tray.name = "Tray";
            lid.SetParent(root.transform, true); lid.name = "Lid";
            if (window != null) window.name = "Window";
            for (int i = 0; i < roses.Count; i++)
            {
                roses[i].SetParent(root.transform, true);
                roses[i].name = $"Rose_{i + 1:00}";
            }
            Object.DestroyImmediate(pivot);
            base_.gameObject.AddComponent<BoxCollider>();
            lid.gameObject.AddComponent<BoxCollider>();
            foreach (Transform rose in roses) rose.gameObject.AddComponent<BoxCollider>();

            Bounds all = new Bounds(root.transform.position, Vector3.zero);
            int tris = 0;
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                all.Encapsulate(f.GetComponent<Renderer>().bounds);
                if (f.sharedMesh != null) tris += f.sharedMesh.triangles.Length / 3;
            }
            string dir = Path.GetDirectoryName(PrefabPath);
            if (!AssetDatabase.IsValidFolder(dir)) { Directory.CreateDirectory(dir); AssetDatabase.Refresh(); }
            bool hasWindow = window != null;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AgentStreetAssets] {PrefabPath}: saved {ok}, {all.size.x:0.00} x {all.size.y:0.00} x {all.size.z:0.00} m, middle {all.center.ToString("F2")}, {tris} tris, {roses.Count} roses, window {hasWindow}.");
        }

        private static Material Mat(string path, bool transparent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (!transparent)
            {
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Atlas));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.25f);
                mat.SetFloat("_Metallic", 0f);
            }
            else
            {
                mat.SetTexture("_BaseMap", null);
                mat.SetColor("_BaseColor", new Color(0.92f, 0.95f, 0.97f, 0.16f)); // the clear film of the lid
                mat.SetFloat("_Smoothness", 0.9f);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
#endif
