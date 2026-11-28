using System.IO;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The writer's game/examine.csv in the game for the comments the game adds in play (GunComment: the row Dropped_Gun on a gun
    /// that falls or lies in a dead hand). The room builders read the writer's file directly (DemoRoom.ExamineLine); a thing made
    /// in play reads this copy, Resources/Lines/examine.csv (a player build has no access to the writers' folder). Run it after the
    /// writer changes the file: tools/unity.sh exec GlorifiedBody.Editor.ExamineLinesSetup.Build. Act1World.BuildAll runs it too.
    /// </summary>
    public static class ExamineLinesSetup
    {
        public const string ResourceFile = "Assets/_Game/Resources/" + GunComment.ResourcePath + ".csv";
        public static string WriterFile => Path.GetFullPath(DemoScripts.WriterGame + "/examine.csv");

        public static void Build()
        {
            if (!File.Exists(WriterFile))
            {
                Debug.LogWarning("[ExamineLinesSetup] no writer file " + WriterFile + ": the game keeps " + ResourceFile);
                return;
            }
            string text = File.ReadAllText(WriterFile);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ResourceFile)));
            bool same = File.Exists(ResourceFile) && File.ReadAllText(ResourceFile) == text;
            if (!same) File.WriteAllText(ResourceFile, text);
            AssetDatabase.ImportAsset(ResourceFile);
            Debug.Log($"[ExamineLinesSetup] {WriterFile} {(same ? "(no change)" : "copied")} to {ResourceFile}");
        }
    }
}
