#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>The dev flag (2026-10-31, rank 16): a release build hides the test rooms of the main menu; dev shows them. START loads the demo.</summary>
    public class PlayerBuildFlagTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameBuild.Force = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AReleaseBuild_HidesTheTestRooms()
        {
            GameBuild.Force = false;
            yield return Menu();
            GameObject column = Find("TestColumn");
            Assert.IsTrue(column == null || !column.activeInHierarchy, "no test rooms in a release");
            Assert.IsFalse(GameBuild.Dev);
        }

        [UnityTest]
        public IEnumerator ADevBuild_ShowsThem()
        {
            GameBuild.Force = true;
            yield return Menu();
            GameObject column = Find("TestColumn");
            Assert.IsNotNull(column);
            Assert.IsTrue(column.activeInHierarchy, "the test rooms in a dev build");
        }

        [UnityTest]
        public IEnumerator Start_LoadsAct1_AndAReleaseHasNoTrainingRoom()
        {
            GameBuild.Force = false;
            // T46 (round 173): with a save the first symbol is CONTINUE, so this menu reads an empty save folder.
            string saves = GlorifiedBody.Saving.SaveSystem.Folder;
            GlorifiedBody.Saving.SaveSystem.Folder = System.IO.Path.Combine(Application.temporaryCachePath, "saves_none_" + Guid.NewGuid().ToString("N"));
            try { yield return Menu(); }
            finally { GlorifiedBody.Saving.SaveSystem.Folder = saves; }
            // Bruno, 2026-11-02: "remove the training room, or set it to dev only".
            Assert.IsNull(Button("TRAINING ROOM"), "no training room in a release menu");
            UnityEngine.UI.Button start = Button("START");
            Assert.IsNotNull(start, "START in a release menu");
            start.onClick.Invoke();
            yield return null;
            // Round 174: a new game plays the intro first (the stripes), then loads.
            GlorifiedBody.UI.MainMenuUI menu = UnityEngine.Object.FindFirstObjectByType<GlorifiedBody.UI.MainMenuUI>();
            Assert.IsTrue(menu != null && menu.IntroRunning, "START plays the new-game intro");
            Assert.AreEqual("Main_Menu", SceneManager.GetActiveScene().name, "the intro plays before the load");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Act1" || !GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            Assert.AreEqual("Act1", SceneManager.GetActiveScene().name, "START: the act 1 level (Bruno, 2026-11-21)");
        }

        [UnityTest]
        public IEnumerator ADevBuild_TrainingRoom_LoadsTheTrainingRoom_FromTheTestColumn()
        {
            GameBuild.Force = true;
            yield return Menu();
            UnityEngine.UI.Button button = Button("TRAINING ROOM");
            Assert.IsNotNull(button, "TRAINING ROOM in a dev menu");
            Assert.AreEqual("TestColumn", button.transform.parent.name, "with the test rooms");
            button.onClick.Invoke();
            // Round 553: a test room opens the practice beach first; READY, then the key.
            float t0 = Time.realtimeSinceStartup;
            while (!GlorifiedBody.Story.PracticeBeach.Ready && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            Assert.IsTrue(GlorifiedBody.Story.PracticeBeach.Ready, "the practice beach shows READY");
            Assert.AreEqual(GlorifiedBody.Story.PracticeBeach.SceneName, SceneManager.GetActiveScene().name, "the beach plays while the room reads");
            GlorifiedBody.Story.PracticeBeach.Continue();
            t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "TrainingRoom" || !GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            Assert.AreEqual("TrainingRoom", SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator TheDebugStatusLine_ShowsOnlyInDev()
        {
            foreach (bool dev in new[] { false, true })
            {
                GameBuild.Force = dev;
                yield return Menu();
                GameManager.Instance.LoadGameplay();
                float t0 = Time.realtimeSinceStartup;
                while ((SceneManager.GetActiveScene().name != "TrainingRoom" || !GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
                yield return null;
                yield return null;
                GameObject line = Find("DebugStatusCanvas");
                Assert.IsNotNull(line, "the status line exists in the training room");
                Assert.AreEqual(dev, line.activeInHierarchy, dev ? "a dev build shows it" : "a release hides it (the web build showed it, 2026-10-31)");
            }
        }

        private static IEnumerator Menu()
        {
            SceneManager.LoadScene("Main_Menu");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Main_Menu" || GameManager.Instance == null || !GameManager.Instance.IsInMenu) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>The active button with this label, or null.</summary>
        private static UnityEngine.UI.Button Button(string label)
        {
            foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                UnityEngine.UI.Text text = b.GetComponentInChildren<UnityEngine.UI.Text>();
                if (text != null && text.text == label && b.gameObject.activeInHierarchy) return b;
            }
            return null;
        }

        private static GameObject Find(string name)
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
            return null;
        }
    }
}
#endif
