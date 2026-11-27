#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Characters
{
    /// <summary>
    /// The render weight of the figures and the guns (round 476, Bruno: "look into the figures ... take a look into lucy as well not just
    /// the enemies; and the guns generated (laser rifle and the metal storm the power armor carries); i'll assume the ones imported are
    /// optimized already, but you can double-check that"). Lucy (the Player of Act1), every prefab of Resources/Enemies and every weapon
    /// prefab: for each renderer the mesh (vertices, triangles, sub-meshes), the materials and their shaders, the textures (size, format,
    /// mips), the shadow mode, and for a skinned mesh the bones, the quality and the blend shapes. Writes runs/figure_audit.tsv (one row a
    /// renderer) and runs/figure_audit_summary.tsv (one row an object).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Characters.FigureAudit.Run
    /// </summary>
    public static class FigureAudit
    {
        public static void Run()
        {
            var rows = new StringBuilder("object\trenderer\ttype\tmesh\tverts\ttris\tsubmeshes\tmaterials\tshaders\tshadows\tbones\tquality\tblendshapes\toffscreen\ttextures\n");
            var sums = new StringBuilder("object\tkind\trenderers\tskinned\ttris\tmaterials\tunique_materials\ttextures\ttexture_mb\tmax_texture\tbones\tshadow_casters\n");

            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Act1/Act1.unity", OpenSceneMode.Single);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy != null) Audit("Lucy", "player", lucy, rows, sums);
            else Debug.LogWarning("[FigureAudit] no Player in Act1");

            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Resources/Enemies" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
                Audit(Path.GetFileNameWithoutExtension(path), "enemy", AssetDatabase.LoadAssetAtPath<GameObject>(path), rows, sums);
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Art/Shared/Weapons" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
                Audit(Path.GetFileNameWithoutExtension(path), "weapon", AssetDatabase.LoadAssetAtPath<GameObject>(path), rows, sums);

            Directory.CreateDirectory("runs");
            File.WriteAllText("runs/figure_audit.tsv", rows.ToString());
            File.WriteAllText("runs/figure_audit_summary.tsv", sums.ToString());
            Debug.Log("[FigureAudit] done: runs/figure_audit.tsv, runs/figure_audit_summary.tsv\n" + sums);
        }

        private static void Audit(string name, string kind, GameObject root, StringBuilder rows, StringBuilder sums)
        {
            if (root == null) return;
            int renderers = 0, skinned = 0, materials = 0, bones = 0, casters = 0;
            long tris = 0;
            var uniqueMats = new HashSet<Material>();
            var textures = new HashSet<Texture>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                long t = 0;
                if (mesh != null) for (int s = 0; s < mesh.subMeshCount; s++) t += mesh.GetIndexCount(s) / 3;
                renderers++;
                tris += t;
                Material[] mats = r.sharedMaterials;
                materials += mats.Length;
                if (r.shadowCastingMode != ShadowCastingMode.Off) casters++;
                var texs = new List<string>();
                foreach (Material m in mats)
                {
                    if (m == null) continue;
                    uniqueMats.Add(m);
                    foreach (int id in m.GetTexturePropertyNameIDs())
                    {
                        Texture tex = m.GetTexture(id);
                        if (tex == null) continue;
                        if (textures.Add(tex)) texs.Add($"{tex.name}:{tex.width}x{tex.height}:{(tex is Texture2D t2 ? t2.format.ToString() : tex.GetType().Name)}:{(tex.mipmapCount > 1 ? "mips" : "nomips")}");
                    }
                }
                string b = "", q = "", bs = "", off = "";
                if (r is SkinnedMeshRenderer sk)
                {
                    skinned++;
                    bones += sk.bones != null ? sk.bones.Length : 0;
                    b = (sk.bones != null ? sk.bones.Length : 0).ToString();
                    q = sk.quality.ToString();
                    bs = mesh != null ? mesh.blendShapeCount.ToString() : "0";
                    off = sk.updateWhenOffscreen ? "yes" : "no";
                }
                rows.Append(name).Append('\t').Append(PathOf(r.transform, root.transform)).Append('\t').Append(r.GetType().Name).Append('\t')
                    .Append(mesh != null ? mesh.name : "-").Append('\t').Append(mesh != null ? mesh.vertexCount : 0).Append('\t').Append(t).Append('\t')
                    .Append(mesh != null ? mesh.subMeshCount : 0).Append('\t').Append(mats.Length).Append('\t')
                    .Append(string.Join(",", mats.Where(m => m != null).Select(m => m.shader.name).Distinct())).Append('\t')
                    .Append(r.shadowCastingMode).Append('\t').Append(b).Append('\t').Append(q).Append('\t').Append(bs).Append('\t').Append(off).Append('\t')
                    .Append(string.Join(" ", texs)).Append('\n');
            }
            long bytes = textures.Sum(tex => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex));
            int maxTex = textures.Count > 0 ? textures.Max(tex => Mathf.Max(tex.width, tex.height)) : 0;
            sums.Append(name).Append('\t').Append(kind).Append('\t').Append(renderers).Append('\t').Append(skinned).Append('\t').Append(tris).Append('\t')
                .Append(materials).Append('\t').Append(uniqueMats.Count).Append('\t').Append(textures.Count).Append('\t')
                .Append((bytes / (1024f * 1024f)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t').Append(maxTex).Append('\t')
                .Append(bones).Append('\t').Append(casters).Append('\n');
        }

        private static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (Transform x = t; x != null && x != root; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return parts.Count == 0 ? root.name : string.Join("/", parts);
        }
    }
}
#endif
