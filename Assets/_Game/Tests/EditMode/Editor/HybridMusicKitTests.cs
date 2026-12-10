using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Audio;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The music of the hybrid fight in W16 (CANON, round 713: T80 J1 b; tools/hybrid_music_import.sh): five WAV files on the 170 BPM grid,
    /// imported as the other music (MusicImport), and each muffled file is one length with its clear file, so the two play in step.
    /// Batch: tools/unity.sh test editmode HybridMusicKitTests.
    /// </summary>
    public class HybridMusicKitTests
    {
        private const int Rate = 48000;

        [Test]
        public void TheHybridFightSetPiece_IsOnThe170BpmGrid_AndEachMuffledFileIsOneLengthWithItsClearFile()
        {
            SetPieceMusic kit = SetPieceMusic.Load(HybridFightMusic.Key, HybridFightMusic.Bpm);
            Assert.IsNotNull(kit, "Resources/Audio/Music/_setpiece/W16: tools/hybrid_music_import.sh");
            double bar = 240.0 / 170.0 * Rate; // 67,764.71 samples
            var bars = new (AudioClip clip, string name, int bars)[]
            {
                (kit.EntryClip, SetPieceMusic.Entry, 8), (kit.EntryMuffledClip, SetPieceMusic.EntryMuffled, 8), (kit.FightLoopClip, SetPieceMusic.FightLoop, 56),
                (kit.FightLoopMuffledClip, SetPieceMusic.FightLoopMuffled, 56), (kit.EndClip, SetPieceMusic.End, 4),
            };
            foreach (var (clip, name, n) in bars)
            {
                Assert.IsNotNull(clip, name);
                Assert.AreEqual(Rate, clip.frequency, name + ": 48 kHz kept");
                Assert.AreEqual(2, clip.channels, name + ": stereo");
                Assert.AreEqual(n * bar, clip.samples, 1.0, $"{name}: {n} bars at 170 BPM");
                Assert.AreEqual(n, kit.Bars(clip), name + ": its bars");
                string path = AssetDatabase.GetAssetPath(clip);
                Assert.IsTrue(path.EndsWith(".wav"), name + ": a WAV source, no MP3");
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(AudioClipLoadType.CompressedInMemory, importer.defaultSampleSettings.loadType, name + ": MusicImport");
                Assert.IsTrue(importer.defaultSampleSettings.preloadAudioData, name + ": loaded with the asset");
            }
            Assert.AreEqual(kit.FightLoopClip.samples, kit.FightLoopMuffledClip.samples, "the muffled loop: one length with the loop");
            Assert.AreEqual(kit.EntryClip.samples, kit.EntryMuffledClip.samples, "the muffled entry: one length with the entry (round 714)");
            Assert.IsNull(kit.ArmourEntryClip, "no armour in W16");
            Assert.IsNull(kit.ArmourLoopClip);
            Assert.IsNull(Resources.Load<AudioClip>(SetPieceMusic.Folder + HybridFightMusic.Key + "/full"), "the full track stays in the renders folder");
            Assert.IsNull(SetPieceMusic.Load("G18", 165.0).FightLoopMuffledClip, "the Dining Hall has no muffled loop");
        }
    }
}
