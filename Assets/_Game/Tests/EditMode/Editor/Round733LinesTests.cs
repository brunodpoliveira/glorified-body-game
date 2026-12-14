using System.IO;
using System.Linq;
using GlorifiedBody.Editor;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Enemy;
using GlorifiedBody.Story;
using GlorifiedBody.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Round 733 (the lines of round 732, CANON): the two guards of the W2 post say their own rows ("W2 post: ..." in game/barks.csv) for
    /// every personality, and the other guards keep the plain rows; a guard who kills her after beat 14 has the writer's death screen
    /// "guard_lethal" with its death lines (DeathScreenSetup copies the CSV); the W9 fireteam's CONTROL line is the W9 row of T5_pa.md.
    /// </summary>
    public class Round733LinesTests
    {
        private static readonly string[] Situations =
        {
            BarkSituation.SpotsLucy, BarkSituation.HoldsThePost, BarkSituation.Fires, BarkSituation.Hit, BarkSituation.PartnerDown,
        };

        private static string WriterBarks()
        {
            if (!File.Exists(BarkBookSetup.WriterFile)) Assert.Ignore("no writer file " + BarkBookSetup.WriterFile);
            return File.ReadAllText(BarkBookSetup.WriterFile);
        }

        private static BarkVoice Voice(string personality, string prefix)
        {
            var voice = new GameObject("R733BarkFigure").AddComponent<BarkVoice>();
            voice.Init("guard", personality, true);
            voice.SituationPrefix = prefix;
            return voice;
        }

        [TearDown]
        public void Unload() => BarkBook.Unload();

        [Test]
        public void TheW2PostGuards_SayTheirOwnRows_AndTheOtherGuardsThePlainRows()
        {
            BarkBook.LoadText(WriterBarks(), "test");
            string prefix = BarkSituation.W2PostPrefix;
            Assert.IsTrue(BarkBook.IsAsked("guard", prefix + BarkSituation.Idle), "the idle talk is asked");
            int checkedLines = 0;
            foreach (string personality in BarkBook.PersonalitiesOf("guard"))
            {
                BarkVoice post = Voice(personality, prefix), plain = Voice(personality, "");
                try
                {
                    foreach (string situation in Situations)
                    {
                        Assert.IsTrue(BarkBook.IsAsked("guard", prefix + situation), situation + " is asked for the post");
                        var own = BarkBook.RowsFor("guard", personality, prefix + situation).Select(r => r.line).ToList();
                        Assert.IsNotEmpty(own, $"guard / {personality} / {prefix}{situation}");
                        string said = post.Next(situation);
                        CollectionAssert.Contains(own, said, $"the post guard ({personality}) says the W2 row of {situation}");
                        checkedLines++;
                        string other = plain.Next(situation);
                        if (other != null) CollectionAssert.DoesNotContain(own, other, $"a plain guard ({personality}) never says the W2 row of {situation}");
                    }
                    // The situations a post has no row of its own for keep the plain rows (the CPR, the shock).
                    Assert.AreEqual(BarkBook.Has("guard", personality, BarkSituation.Cpr), post.Next(BarkSituation.Cpr) != null, "the CPR of the plain rows");
                    string idle = post.Next(BarkSituation.Idle);
                    StringAssert.Contains(PostBarks.TwoVoices, idle, "an idle row is two voices");
                    Assert.IsNull(plain.Next(BarkSituation.Idle), "a plain guard has no idle talk");
                }
                finally
                {
                    Object.DestroyImmediate(post.gameObject);
                    Object.DestroyImmediate(plain.gameObject);
                }
            }
            Debug.Log($"[Round733] W2 post barks: {checkedLines} situation lines checked for {BarkBook.PersonalitiesOf("guard").Length} personalities");
        }

        [Test]
        public void TheLethalGuard_HasTheWritersDeathScreen_AndItsLines()
        {
            var content = AssetDatabase.LoadAssetAtPath<DeathScreenContent>(MenuLoopSetup.DeathContentPath);
            Assert.IsNotNull(content);
            DeathScreenContent.Entry row = content.Exact(ResponseTeam.LethalGuardId);
            Assert.IsNotNull(row, "the row guard_lethal is in the content: run DeathScreenSetup.Build");
            StringAssert.Contains("you were supposed to go the other way", row.voiceText, "the CANON voice line (round 733)");
            StringAssert.DoesNotContain("back to bed", row.voiceText);
            Assert.AreEqual(content.Exact("guard").hint, row.hint, "the hint is the guard's");
            Assert.GreaterOrEqual(row.moreLines.Count, 4, "the four death lines of death_lines.csv beside the voice line (the setup does not copy the voice line twice)");
            Assert.IsTrue(row.lineWhens.Contains("after a short"), "one line after a short");
            Assert.AreSame(row, content.Find("guard_lethal_pistol"), "a lethal pistol kill finds it");
            Assert.AreSame(row, content.Find("guard_lethal_baton"), "a lethal baton kill finds it");
            Assert.AreNotSame(row, content.Find("guard_pistol"), "a guard before beat 14 keeps back to bed");
            Debug.Log($"[Round733] guard_lethal: {row.voiceText} ({row.moreLines.Count} death lines)");
        }

        [Test]
        public void TheW9Fireteam_ControlLine_IsTheW9RowOfT5()
        {
            string line = Act1Round732.ControlLine();
            Assert.AreEqual("Control. All teams, containment has failed. Lethal force is recommended. Ward team, hold your floor.", line);
        }
    }
}
