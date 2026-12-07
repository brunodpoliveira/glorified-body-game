using System.IO;
using GlorifiedBody.Editor.Demo;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The casualty calls of the Dining Hall squad in the game (round 603): game/lines/G18_casualty_calls.md is copied to
    /// Resources/Writer/G18_casualty_calls.txt, which Enemy.CasualtyCalls reads (a player build has no access to the
    /// writers' folder). Run it after the writer changes the file: tools/unity.sh exec GlorifiedBody.Editor.CasualtyCallsSetup.Build
    /// BulletinSetup.Build runs it too (Act1World.BuildAll).
    /// </summary>
    public static class CasualtyCallsSetup
    {
        public const string ResourceFile = "Assets/_Game/Resources/Writer/G18_casualty_calls.txt";
        public static string WriterFile => Path.GetFullPath(DemoScripts.WriterGame + "/lines/G18_casualty_calls.md");

        public static void Build()
        {
            if (!File.Exists(WriterFile))
            {
                Debug.LogWarning("[CasualtyCallsSetup] no writer file " + WriterFile + ": the game keeps " + ResourceFile);
                return;
            }
            string text = File.ReadAllText(WriterFile);
            Directory.CreateDirectory(Path.GetDirectoryName(ResourceFile));
            bool same = File.Exists(ResourceFile) && File.ReadAllText(ResourceFile) == text;
            if (!same) File.WriteAllText(ResourceFile, text);
            AssetDatabase.ImportAsset(ResourceFile);
            Debug.Log($"[CasualtyCallsSetup] {WriterFile} {(same ? "(no change)" : "copied")} to {ResourceFile}: {GlorifiedBody.Enemy.CasualtyCalls.Parse(text).Count} calls");
        }
    }
}
