#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Spectacle
{
    /// <summary>
    /// The heavy gun reports (Resources/Spectacle/Heavy, tools/spectacle_sfx.sh) keep their own level: the import's
    /// Normalize (on by default) raised their -3 dBFS peak to about -1.4 dBFS in the game (SpectacleTests, 2026-11-25), so
    /// Bruno's "make all shots a tad lower" did not reach the game. A heavy clip imports with Normalize off and as PCM.
    /// </summary>
    public sealed class SpectacleAudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Spectacle/Heavy/")) return;
            // PCM, not Vorbis: the lossy import of a limited clip rang over its peak (0.71 in the file, 0.85 in the game).
            var audio = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = audio.defaultSampleSettings;
            if (settings.compressionFormat != AudioCompressionFormat.PCM)
            {
                settings.compressionFormat = AudioCompressionFormat.PCM;
                audio.defaultSampleSettings = settings;
            }
            var so = new SerializedObject(assetImporter);
            SerializedProperty normalize = so.FindProperty("normalize");
            if (normalize == null || !normalize.boolValue) return;
            normalize.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
