#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The practice beach of a load (round 533). A save of the training room, then LOAD with the beach: the beach plays while the
    /// room reads (one camera, four walls, four dummies, her bars full, no pause), a dummy that dies comes back, her Blast reaches a
    /// dummy, READY waits for the key, and the key leaves to the saved room with the save applied.
    /// Batch: tools/unity.sh test playmode PracticeBeachTests.
    /// </summary>
    public class PracticeBeachTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_practice_beach_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 15f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Never leave the beach waiting: its level blocks every other scene load until it starts.
            if (LoadingScreen.Practicing)
            {
                yield return WaitUntil(() => PracticeBeach.Ready, 60f);
                PracticeBeach.Continue();
                yield return WaitUntil(() => !LoadingScreen.Busy && !LoadingScreen.Practicing, 60f);
            }
            SaveSystem.Folder = null;
        }

        [UnityTest]
        public IEnumerator Load_OpensTheBeach_ThePlayerPractises_TheKeyLeavesToTheSave()
        {
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId), "saved in slot 1");
            int applied = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(1, practice: true), "the load starts");

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == PracticeBeach.SceneName && GameManager.Instance.IsPlaying, 20f);
            Assert.AreEqual(PracticeBeach.SceneName, SceneManager.GetActiveScene().name, "the beach first");
            Assert.IsTrue(LoadingScreen.Practicing, "the level reads behind the beach");
            Assert.IsTrue(GameManager.Instance.IsPlaying, "she plays on the beach");
            yield return new WaitForSeconds(0.6f);

            // One camera, the walls, four dummies, her bars full, no pause.
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).Length, "one camera");
            Assert.AreEqual(4, GameObject.Find("[Walls]").GetComponentsInChildren<BoxCollider>().Length, "four walls");
            Health[] dummies = UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).Where(h => h.name.StartsWith("Dummy_")).ToArray();
            Assert.AreEqual(4, dummies.Length, "four dummies");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.AreEqual(Vector3.zero.x, lucy.transform.position.x, 0.5f, "she stands in the middle");
            GameManager.Instance.Pause();
            Assert.IsTrue(GameManager.Instance.IsPlaying, "no pause on the beach");

            // Her Blast reaches a dummy; a dummy that dies comes back.
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Blast);
            Health b = dummies.First(h => h.name == "Dummy_B");
            float before = b.CurrentHealth;
            powers.FireAt(powers.Selected, 1f, b.GetComponent<LockOnTargetable>());
            yield return new WaitForSeconds(0.8f);
            Debug.Log($"[PracticeBeachTests] the Blast: Dummy_B {before:0} to {(b != null ? b.CurrentHealth : -1f):0}, result {powers.LastResult}");
            Assert.IsTrue(b == null || b.CurrentHealth < before || b.IsDead, "the Blast hurts the dummy");
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(PsychicStats.MaxNalcon, stats.Mk(PowerKind.Blast), 0.01f, "practice costs nothing: the bar is full again");

            int returns = PracticeDummy.Returns;
            Health a = UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).First(h => h.name == "Dummy_A" && !h.IsDead);
            a.Kill();
            yield return new WaitForSeconds(PracticeDummy.BackAfter + 1f);
            Assert.GreaterOrEqual(PracticeDummy.Returns, returns + 1, "the dead dummy comes back (the Blast's dummy may come back too)");
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).Any(h => h.name == "Dummy_A" && !h.IsDead), "a new Dummy_A stands");

            // READY, then the key: the saved room, with the save.
            yield return WaitUntil(() => PracticeBeach.Ready, 60f);
            Assert.IsTrue(PracticeBeach.Ready, "the level is read: READY");
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(PracticeBeach.SceneName, SceneManager.GetActiveScene().name, "she stays until the key");
            PracticeBeach.Continue();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying && !LoadingScreen.Busy, 60f);
            Assert.AreEqual("TrainingRoom", SceneManager.GetActiveScene().name, "the saved room");
            Assert.IsFalse(LoadingScreen.Practicing);
            yield return WaitUntil(() => SaveSystem.Applies > applied, 5f);
            Assert.Greater(SaveSystem.Applies, applied, "the save applied in its room");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
