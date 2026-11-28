using System.IO;
using GlorifiedBody.Editor;
using NUnit.Framework;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The copy of the writer's game/examine.csv that the game reads in play (Resources/Lines/examine.csv: the gun comment, rounds 483
    /// to 485 and 508) is the writer's file. A change by the writer needs ExamineLinesSetup.Build (Act1World.BuildAll runs it).
    /// Batch: tools/unity.sh test editmode ExamineLinesTests
    /// </summary>
    public class ExamineLinesTests
    {
        [Test]
        public void TheGameCopy_IsTheWritersFile_AndHasTheGunRow()
        {
            Assert.IsTrue(File.Exists(ExamineLinesSetup.ResourceFile), "the copy exists: " + ExamineLinesSetup.ResourceFile);
            string copy = File.ReadAllText(ExamineLinesSetup.ResourceFile);
            if (File.Exists(ExamineLinesSetup.WriterFile))
                Assert.AreEqual(File.ReadAllText(ExamineLinesSetup.WriterFile), copy, "the copy is the writer's file (run ExamineLinesSetup.Build)");
            bool row = false;
            foreach (var r in GlorifiedBody.Interaction.GunComment.ReadCsv(copy))
                if (r.Count >= 2 && r[0].Trim() == GlorifiedBody.Interaction.GunComment.Row && r[1].Trim().Length > 0) row = true;
            Assert.IsTrue(row, "the row " + GlorifiedBody.Interaction.GunComment.Row + " has a line");
        }
    }
}
