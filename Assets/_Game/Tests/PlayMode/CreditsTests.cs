#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The credits pages (Bruno, 2026-11-17): STAFF, MODELS, REFERENCES, AI, TOOLS, from Resources/Credits
    /// (tools/credits_build.py). Batch: tools/unity.sh test playmode CreditsTests.
    /// </summary>
    public class CreditsTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            float end = Time.realtimeSinceStartup + 10f;
            while (!(SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu)
                   && Time.realtimeSinceStartup < end)
                yield return null;
            yield return null;
        }

        private static CreditsUI Open()
        {
            var credits = UnityEngine.Object.FindFirstObjectByType<CreditsUI>();
            Assert.IsNotNull(credits, "CreditsUI on the main menu");
            credits.Show();
            return credits;
        }

        [UnityTest]
        public IEnumerator TheCredits_HaveFivePages_InOrder_AndEachHasWords()
        {
            CreditsUI credits = Open();
            yield return null;
            Assert.AreEqual(5, credits.PageCount);
            string[] names = { "STAFF", "MODELS", "REFERENCES", "AI", "TOOLS" };
            for (int i = 0; i < names.Length; i++)
            {
                credits.ShowPage(i);
                yield return null;
                Assert.AreEqual(names[i], credits.PageName);
                StringAssert.DoesNotContain("# MISSING", credits.PageText, names[i] + ": run tools/credits_build.py");
                Assert.Greater(credits.PageText.Length, 40, names[i] + " has words");
            }
            credits.Hide();
        }

        [UnityTest]
        public IEnumerator TheStaffPage_ThanksSketchfabAndLusso_AndNamesNoOneFromWarspite()
        {
            CreditsUI credits = Open();
            credits.ShowPage(0);
            yield return null;
            StringAssert.DoesNotContain("Terry", credits.PageText, "a leftover of Warspite (Bruno, 2026-11-17)");
            StringAssert.Contains("Sketchfab", credits.PageText);
            StringAssert.Contains("Lusso", credits.PageText);
            credits.Hide();
        }

        [UnityTest]
        public IEnumerator TheModelsPage_CreditsEveryArtistOfTheProps()
        {
            CreditsUI credits = Open();
            credits.ShowPage(1);
            yield return null;
            var md = System.IO.File.ReadAllText("Assets/_Game/Art/Shared/Props/CREDITS.md");
            foreach (string line in md.Split('\n'))
            {
                string[] cells = line.Trim().Trim('|').Split('|');
                if (cells.Length < 5 || !cells[0].Contains("SM_Shared_")) continue;
                string author = cells[2].Trim();
                int open = author.IndexOf('['), close = author.IndexOf(']');
                if (open >= 0 && close > open) author = author.Substring(open + 1, close - open - 1);
                StringAssert.Contains(author, credits.PageText, "the models page credits " + author);
            }
            credits.Turn(1);
            Assert.AreEqual("REFERENCES", credits.PageName, "D turns to the next page");
            credits.Turn(-2);
            Assert.AreEqual("STAFF", credits.PageName, "A turns back");
            credits.Hide();
        }
    }
}
#endif
