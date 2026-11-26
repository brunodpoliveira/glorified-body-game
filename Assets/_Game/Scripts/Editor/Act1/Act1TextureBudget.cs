#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The texture memory of the level (2026-11-26, the frame-rate test of round 449). The whole level loads at once, and with mip streaming
    /// off every texture stayed at full size in video memory: 1477 MB of a 2 GB card, and the frames went about 4x slower (G5 with SMAA:
    /// 75 to 90 ms; with the textures one mip lower, 21 ms). The importers of the surfaces, the stock props, the statues and the B1 room now
    /// stream (their own code). This turns streaming on for every other game texture with mipmaps, and compresses the two light panel
    /// textures that loaded uncompressed. Round 305: fixed cameras, low requirements, compress freely.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1TextureBudget.Apply
    /// </summary>
    public static class Act1TextureBudget
    {
        private static readonly string[] Skip = { "/UI/", "/Fonts/", "/Editor/", "/Gizmos/", "/Plugins/" };

        public static void Apply()
        {
            int on = 0, packed = 0, seen = 0;
            var changed = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                seen++;
                if (Skip.Any(s => path.Contains(s)) || ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI || !ti.mipmapEnabled) continue;
                bool dirty = false;
                if (!ti.streamingMipmaps) { ti.streamingMipmaps = true; on++; dirty = true; }
                if (ti.textureCompression == TextureImporterCompression.Uncompressed && path.StartsWith("Assets/_Game/Rendering/Textures/"))
                {
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    if (ti.maxTextureSize > 1024) ti.maxTextureSize = 1024;
                    packed++;
                    dirty = true;
                }
                if (dirty) changed.Add(path);
            }
            AssetDatabase.StartAssetEditing();
            try { foreach (string path in changed) ((TextureImporter)AssetImporter.GetAtPath(path)).SaveAndReimport(); }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log($"[Act1TextureBudget] {seen} textures looked at: streaming turned on for {on}, {packed} compressed; {changed.Count} imported again");
            Report();
        }

        /// <summary>The textures by size as imported (the largest 25), and the share that streams.</summary>
        public static void Report()
        {
            long all = 0, streamed = 0;
            var rows = new List<(long size, string path)>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (t == null) continue;
                long size = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
                all += size;
                if (t.streamingMipmaps) streamed += size;
                rows.Add((size, $"{path} [{t.width}x{t.height} {t.format} stream {t.streamingMipmaps}]"));
            }
            Debug.Log($"[Act1TextureBudget] game textures {all / 1048576f:0} MB, streamed {streamed / 1048576f:0} MB ({(all > 0 ? 100f * streamed / all : 0):0} %)");
            foreach ((long size, string path) in rows.OrderByDescending(r => r.size).Take(25)) Debug.Log($"[Act1TextureBudget]   {size / 1048576f,6:0.0} MB {path}");
        }
    }
}
#endif
