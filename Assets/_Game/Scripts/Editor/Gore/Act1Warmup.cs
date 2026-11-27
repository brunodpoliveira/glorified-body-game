#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GlorifiedBody.Gore.Warmup;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Gore
{
    /// <summary>
    /// The warm-up of the room levels (round 476, the first-sight hitch: 5 to 30 ms of shader and GPU program creation in the frame the
    /// soldiers first see her, and a draw of every new mesh and material pair). The fight bot records the shader variants that the editor
    /// uses (GB_FIGHT_RECORD=1: the fights, the waves, then every camera of the level) to SVC_Act1. BuildSet then writes WarmupSet_Act1:
    /// that collection, every prefab of Resources/Enemies and every weapon prefab. FirstUseWarmup runs it when a room level loads.
    /// Batch: tools/unity.sh play Act1 Main_Menu fight 2400 (GB_FIGHT_RECORD=1), then tools/unity.sh exec GlorifiedBody.Editor.Gore.Act1Warmup.BuildSet
    /// </summary>
    public static class Act1Warmup
    {
        public const string CollectionPath = "Assets/_Game/Prefabs/Gore/Warmup/SVC_Act1.shadervariants";
        public const string SetPath = "Assets/_Game/Prefabs/Gore/Resources/Warmup/WarmupSet_Act1.asset";

        private static MethodInfo Util(string name) => typeof(ShaderUtil).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>Clears the editor's record of the shader variants in use (the bot calls it by reflection at the start of a play run).</summary>
        public static void RecordBegin() => Util("ClearCurrentShaderVariantCollection")?.Invoke(null, null);

        /// <summary>Saves the variants in use since RecordBegin to SVC_Act1. Returns a line for the log.</summary>
        public static string RecordSave()
        {
            MethodInfo save = Util("SaveCurrentShaderVariantCollection");
            if (save == null) return "no ShaderUtil.SaveCurrentShaderVariantCollection";
            save.Invoke(null, new object[] { CollectionPath });
            AssetDatabase.ImportAsset(CollectionPath);
            var c = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(CollectionPath);
            return c != null ? $"{CollectionPath}: {c.shaderCount} shaders, {c.variantCount} variants" : "the collection did not save";
        }

        public static void BuildSet()
        {
            var c = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(CollectionPath);
            var prefabs = new List<GameObject>();
            foreach (string folder in new[] { "Assets/_Game/Resources/Enemies", "Assets/_Game/Art/Shared/Weapons" })
                prefabs.AddRange(AssetDatabase.FindAssets("t:Prefab", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                    .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null));
            var set = AssetDatabase.LoadAssetAtPath<WarmupSet>(SetPath);
            if (set == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SetPath));
                set = ScriptableObject.CreateInstance<WarmupSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.collections = c != null ? new[] { c } : new ShaderVariantCollection[0];
            set.drawPrefabs = prefabs.ToArray();
            set.drawOffscreen = false; // round 476: the off-screen draw of 30 prefabs added 4.6 s to each load for little gain; the variants stay
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Act1Warmup] {SetPath}: {(c != null ? $"{c.shaderCount} shaders, {c.variantCount} variants" : "no collection")}, {prefabs.Count} prefabs");
        }
    }
}
#endif
