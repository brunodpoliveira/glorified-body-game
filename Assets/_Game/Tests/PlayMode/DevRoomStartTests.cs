#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The ACT 1: DINING HALL button of the test rooms (DevRoomStart, round 553). Bruno, 2026-11-30: the button gave a warning and
    /// left Lucy in the Hold. A cold editor load of Act1 took 77 s, and the dev start gave up at 60 s. Now: the practice beach first,
    /// READY, the key, then she stands in the Dining Hall G18, at the point of the button, with the figures of other rooms parked.
    /// Batch: tools/unity.sh test playmode DevRoomStartTests (an Act1 load: about 2 to 4 minutes).
    /// </summary>
    public class DevRoomStartTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Never leave the beach waiting: its level blocks every other scene load until it starts.
            if (LoadingScreen.Practicing)
            {
                yield return WaitUntil(() => PracticeBeach.Ready, 300f);
                PracticeBeach.Continue();
                yield return WaitUntil(() => !LoadingScreen.Busy && !LoadingScreen.Practicing, 300f);
            }
            GameObject start = GameObject.Find("[DevRoomStart]");
            if (start != null) UnityEngine.Object.Destroy(start);
        }

        [UnityTest]
        public IEnumerator TheDiningHallButton_OpensTheBeach_ThenPutsHerInG18()
        {
            LogAssert.ignoreFailingMessages = false;
            var main = UnityEngine.Object.FindFirstObjectByType<MainMenuUI>();
            Assert.IsNotNull(main, "the main menu");
            var click = typeof(MainMenuUI).GetMethod("OnDiningHallClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(click, "MainMenuUI.OnDiningHallClicked");
            click.Invoke(main, null);

            yield return WaitUntil(() => LoadingScreen.Practicing, 60f);
            Assert.IsTrue(LoadingScreen.Practicing, "the practice beach opens");
            Assert.AreEqual(PracticeBeach.SceneName, SceneManager.GetActiveScene().name, "the beach plays while Act1 reads");
            // The player stays on the beach as long as they want: the dev start must not give up meanwhile.
            yield return WaitUntil(() => PracticeBeach.Ready, 300f);
            Assert.IsTrue(PracticeBeach.Ready, "READY when Act1 is read");
            yield return new WaitForSecondsRealtime(2f);
            Assert.IsNotNull(GameObject.Find("[DevRoomStart]"), "the dev start waits for the key");
            PracticeBeach.Continue();

            GameObject lucy = null;
            GlorifiedBody.Rooms.Room g18 = null;
            yield return WaitUntil(() =>
            {
                if (SceneManager.GetActiveScene().name != DevRoomStart.World || !GameManager.Instance.IsPlaying) return false;
                lucy = GameObject.FindGameObjectWithTag("Player");
                g18 = GlorifiedBody.Rooms.Room.Of("G18");
                return lucy != null && g18 != null && GlorifiedBody.Rooms.Room.At(lucy.transform.position) == g18;
            }, 300f);
            Assert.AreEqual(DevRoomStart.World, SceneManager.GetActiveScene().name, "Act1 plays");
            Assert.IsNotNull(lucy, "Lucy");
            Assert.IsNotNull(g18, "the room G18");
            Assert.AreEqual(g18, GlorifiedBody.Rooms.Room.At(lucy.transform.position), $"she stands in G18, not in the Hold (at {lucy.transform.position})");
            Vector3 point = g18.transform.position + new Vector3(36.3f, 0f, 3f);
            Vector3 d = lucy.transform.position - point;
            d.y = 0f;
            Assert.Less(d.magnitude, 1.5f, $"at the point of the button ({point}), she is at {lucy.transform.position}");
            Debug.Log($"[DevRoomStartTests] she starts in G18 at {lucy.transform.position}");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
