#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The materials of the final effects (round 399): Resources/Effects/Fx, from the textures of tools/fx/flame_flipbook.py. URP
    /// Particles/Unlit, transparent. Act1World.BuildAll calls it; batch: tools/unity.sh exec GlorifiedBody.Editor.FxAssets.Build.
    /// </summary>
    public static class FxAssets
    {
        public const string Folder = "Assets/_Game/Resources/Effects/Fx";

        [MenuItem("GlorifiedBody/Build the effect materials", priority = 60)]
        public static void Build()
        {
            foreach (string png in Directory.GetFiles(Folder, "T_Fx_*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(png.Replace('\\', '/'));
                if (importer == null) continue;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.textureCompression = png.Contains("flame") || png.Contains("puff") ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            Make("flame", additive: false, flip: true, new Color(1.5f, 1.4f, 1.3f, 1f)); // blended, over one: it reads on white tile too
            Make("dot", additive: true, flip: false, new Color(2f, 2f, 2f, 1f));
            Make("puff", additive: false, flip: false, Color.white);
            Make("streak", additive: false, flip: false, Color.white);
            Make("arc_core", additive: false, flip: false, new Color(2.2f, 2.3f, 2.5f, 1f));
            Make("arc_halo", additive: true, flip: false, new Color(1.2f, 1.3f, 1.8f, 1f));
            AssetDatabase.SaveAssets();
            Debug.Log("[FxAssets] the effect materials are built");
        }

        private static void Make(string id, bool additive, bool flip, Color colour)
        {
            string path = $"{Folder}/M_Fx_{id}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            // The flame is a sheet of 8 x 8 frames: its file is T_Fx_flame_8x8.png (without it the flames drew as white squares, 2026-11-26).
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/T_Fx_{id}.png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/T_Fx_{id}_8x8.png");
            if (texture == null) Debug.LogError($"[FxAssets] no texture for {id} in {Folder}");
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.SetFloat("_FlipbookBlending", flip ? 1f : 0f);
            if (flip) m.EnableKeyword("_FLIPBOOKBLENDING_ON"); else m.DisableKeyword("_FLIPBOOKBLENDING_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + (additive ? 10 : 0);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m);
        }
    }
}
#endif
