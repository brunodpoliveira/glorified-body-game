#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Sweep item 6 (round 123, PROPOSED in DEMO_PLAN §12): the first time she hears "Ghost", she stops for a beat and turns her head
    /// to the speaker. Once a game. Batch: tools/unity.sh test playmode GhostNameTests.
    /// </summary>
    public class GhostNameTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_ghost_name_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [Test]
        public void TheGhostLines_NameHer_TheOthersDoNot()
        {
            Assert.IsTrue(GhostName.NamesGhost("Ghost, sweetheart. Where's Lucy? Can I talk to Lucy?"));
            Assert.IsTrue(GhostName.NamesGhost("It's all right, Ghost. You did your job."));
            Assert.IsFalse(GhostName.NamesGhost("We're closed. Hey. Lady, we're closed."));
            Assert.IsFalse(GhostName.NamesGhost("The ghostly lights."), "the word only");
        }

        [UnityTest]
        public IEnumerator TheFirstGhost_StopsHer_AndTurnsHerHead_ToTheSpeaker_OnceAGame()
        {
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            StoryFlags.Drop(GhostName.HeardFlag);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            tank.Teleport(new Vector3(0f, 0f, 0f), 0f);
            yield return null;
            var nurse = new GameObject("Test_Nurse");
            nurse.transform.position = lucy.transform.position + lucy.transform.right * 3f + lucy.transform.forward * 1f; // to her right
            int before = GhostName.Reactions;
            Bark.SayForced(nurse, "Ghost, sweetheart. Where's Lucy? Can I talk to Lucy?", 2.6f);
            GhostName g = lucy.GetComponent<GhostName>();
            Assert.IsNotNull(g, "the name reaches her");
            Assert.AreEqual(before + 1, GhostName.Reactions, "she reacts once");
            Assert.IsTrue(tank.MovementLocked && g.Stopped, "she stops for a beat");
            Assert.IsTrue(StoryFlags.Has(GhostName.HeardFlag), "the flag in the save");
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[GhostNameTests] the head turns {g.HeadYaw:0} degrees to the speaker on her right");
            Assert.Greater(g.HeadYaw, 30f, "her head turns to the speaker (to her right)");
            yield return new WaitForSeconds(GhostName.StopSeconds);
            Assert.IsFalse(g.Stopped || tank.MovementLocked, "she walks again after the beat");
            yield return new WaitForSeconds(1.2f);
            Assert.Less(Mathf.Abs(g.HeadYaw), 1f, "the head comes back");
            Bark.SayForced(nurse, "It's all right, Ghost. You did your job. You can go now.", 2.6f);
            Assert.AreEqual(before + 1, GhostName.Reactions, "only the first time");
            Assert.IsFalse(tank.MovementLocked, "the second line does not stop her");
            UnityEngine.Object.Destroy(nurse);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
