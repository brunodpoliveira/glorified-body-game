#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The T71 laser sounds (Resources/Audio/Sfx/laser_*/..._t71_*.wav, our own sounds shaped from RFab takes): PCM, not
    /// Vorbis, so the folded seam of a loop stays clean and the power-up meets the loop at the same level. Normalize stays
    /// on, as for every other sound effect; LaserStream sets the volumes from the peaks (StartVolume, HumVolume).
    /// </summary>
    public sealed class T71AudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/Audio/Sfx/") || !path.Contains("_t71_")) return;
            var audio = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = audio.defaultSampleSettings;
            if (settings.compressionFormat == AudioCompressionFormat.PCM && settings.loadType == AudioClipLoadType.DecompressOnLoad) return;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            audio.defaultSampleSettings = settings;
        }
    }
}
#endif
