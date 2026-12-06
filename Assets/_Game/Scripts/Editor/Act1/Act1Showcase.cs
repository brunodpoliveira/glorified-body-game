#if UNITY_EDITOR
using System.IO;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Cutscene 08b, the showcase (game/cutscenes/08b_the_showcase.md; rounds 584, 586 to 588): the memory of Modesty, the reward of
    /// the art puzzle. Its asset only: nothing plays it yet, because the obligatory art puzzle of rounds 583 to 586 is not built.
    /// The cutscene is the picked cut of round 588 (T75, 08b_memory_of_modesty_v1.mp4 with the music bed), as VP8 webm at 1280 x 720
    /// (Assets/_Game/Cutscenes/08b_the_showcase.webm: the Linux editor has no H.264). It has no spoken lines, so one video shot
    /// carries it all: the stills, the draft clip of the sheet, the type of shot 6, the sounds and the music.
    /// When the clip is not in, the eight picked stills (cs08b_*.jpg) hold the place, with no sound.
    /// Batch, with the stills of 04b and 07c: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Showcase.MakeCutscenes
    /// </summary>
    public static class Act1Showcase
    {
        public const string CutsceneId = "08b_the_showcase";
        public static string CutscenePath => ScriptTestSetup.CutscenesFolder + "/cutscene_" + CutsceneId + ".asset";
        public static readonly string[] Stills = { "cs08b_s1", "cs08b_s2", "cs08b_s3", "cs08b_s4", "cs08b_s5", "cs08b_s6", "cs08b_s7a", "cs08b_s7b" };

        public static CutsceneAsset Cutscene()
        {
            Directory.CreateDirectory(ScriptTestSetup.CutscenesFolder);
            var asset = AssetDatabase.LoadAssetAtPath<CutsceneAsset>(CutscenePath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CutsceneAsset>();
                AssetDatabase.CreateAsset(asset, CutscenePath);
            }
            asset.cutsceneId = CutsceneId;
            asset.music = null; // the music bed is in the cut
            asset.doneFlag = "";
            var clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(DemoScripts.FmvFolder + "/" + CutsceneId + ".webm");
            if (clip != null) asset.shots = new[] { new CutsceneAsset.Shot { video = clip, seconds = 1f } };
            else
            {
                var shots = new System.Collections.Generic.List<CutsceneAsset.Shot>();
                foreach (string name in Stills)
                    shots.Add(new CutsceneAsset.Shot { still = DemoV2.Still(name), seconds = 4.5f, panFrom = new Vector3(0f, 0f, 1f), panTo = new Vector3(0.02f, 0.01f, 1.05f) });
                asset.shots = shots.ToArray();
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>The cutscene assets with picked art (2026-12-06): 04b (W8), 07c (the scan C10), 08b (no hook yet). The scenes keep
        /// their references: each asset is changed in its place. Cutscene 01 keeps its cards (round 590).</summary>
        public static void MakeCutscenes()
        {
            AssetDatabase.Refresh();
            Imports();
            foreach (CutsceneAsset a in new[] { Act1InductionRoom.Cutscene(), DemoNight.Party(), Cutscene() })
            {
                int stills = 0, videos = 0, lines = 0;
                foreach (CutsceneAsset.Shot s in a.shots)
                {
                    if (s.video != null) videos++;
                    else if (s.still != null && AssetDatabase.GetAssetPath(s.still).EndsWith(".jpg")) stills++;
                    if (!string.IsNullOrEmpty(s.text)) lines++;
                }
                Debug.Log($"[Act1Showcase] {a.cutsceneId}: {a.shots.Length} shots, {stills} picked stills, {videos} videos, {lines} lines");
            }
        }

        /// <summary>The import of the picked stills (cs04b_*, cs07c_*, cs08b_*.jpg): their own 1920 x 1080 (no resize to a power of two,
        /// which made them 2048 x 1024), no mipmaps (a still fills the screen), clamped.</summary>
        public static void Imports()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { DemoScripts.FmvFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileName(path);
                if (!path.EndsWith(".jpg") || !(file.StartsWith("cs04b_") || file.StartsWith("cs07c_") || file.StartsWith("cs08b_"))) continue;
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.npotScale == TextureImporterNPOTScale.None && !ti.mipmapEnabled && ti.wrapMode == TextureWrapMode.Clamp && ti.maxTextureSize == 2048) continue;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                changed++;
            }
            Debug.Log($"[Act1Showcase] imports: {changed} stills set to their own size");
        }
    }
}
#endif
