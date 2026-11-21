#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// A lift of mk_orzabal refused for low MK plays no lift sound, and the HUD says "NOT ENOUGH MK". Two ways to refuse:
    /// the bar under the lift's own cost (PsychicPowers), and a TelekinesisLift.Refusals check (the softlock of the Hold:
    /// a bar that pays the lift but not the ride). Each test prints its numbers ("[LiftRefusalTests]").
    /// Batch: tools/unity.sh test playmode LiftRefusalTests.
    /// </summary>
    public class LiftRefusalTests
    {
        private GameObject player;
        private LockOnController lockOn;
        private PsychicStats stats;
        private PsychicPowers powers;
        private LockOnTargetable dummyB;
        private Func<GameObject, GameObject, bool> refusal;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            player = GameObject.FindGameObjectWithTag("Player");
            lockOn = player.GetComponent<LockOnController>();
            stats = player.GetComponent<PsychicStats>();
            powers = player.GetComponent<PsychicPowers>();
            dummyB = GameObject.Find("Dummy_B").GetComponent<LockOnTargetable>();
            player.GetComponent<TankController>().Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return new WaitForSeconds(0.5f);
            stats.RegenPaused = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (refusal != null) TelekinesisLift.Refusals.Remove(refusal);
            refusal = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheBarUnderTheLiftCost_NoLiftSound_TheHudSaysNotEnoughMk()
        {
            yield return Refused(5f);
        }

        [UnityTest]
        public IEnumerator ARefusalsCheck_NoLiftSound_TheHudSaysNotEnoughMk()
        {
            // As HoldSoftlock.Refuse does: the check gives back what the lift spent, and the thing stays on the floor.
            float bar = 30f;
            refusal = (victim, by) =>
            {
                if (victim != dummyB.gameObject) return false;
                stats.DebugSetMk(PowerKind.Telekinesis, bar);
                return true;
            };
            TelekinesisLift.Refusals.Add(refusal);
            yield return Refused(bar);
        }

        private IEnumerator Refused(float bar)
        {
            powers.Select(PowerKind.Telekinesis);
            lockOn.SetTarget(dummyB);
            stats.DebugSetMk(PowerKind.Telekinesis, bar);
            yield return null;
            int lifts = GameAudio.PlayedCount(Sfx.Lift), refuses = GameAudio.PlayedCount(Sfx.Refuse);
            bool released = powers.Release(1f);
            yield return null;
            yield return null;
            PlayerHud hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            string notice = hud != null ? hud.NoticeShown : "(no HUD)";
            int liftSounds = GameAudio.PlayedCount(Sfx.Lift) - lifts, refuseSounds = GameAudio.PlayedCount(Sfx.Refuse) - refuses;
            Debug.Log($"[LiftRefusalTests] {bar:0} MK (lift cost {PsychicPowers.LiftCost:0}): release {released}, result '{powers.LastResult}', " +
                      $"lift sounds {liftSounds}, refuse sounds {refuseSounds}, HUD '{notice}', held {powers.HeldLift != null}, " +
                      $"floats {dummyB.GetComponent<TelekinesisLift>() != null && dummyB.GetComponent<TelekinesisLift>().IsLifted}, the bar {stats.Mk(PowerKind.Telekinesis):0.0}");
            Assert.IsFalse(released, "no lift");
            Assert.IsNull(powers.HeldLift, "nothing in the air");
            Assert.AreEqual(0, liftSounds, "no lift sound");
            Assert.AreEqual(1, refuseSounds, "the refuse sound");
            Assert.AreEqual("NOT ENOUGH MK", notice, "the HUD says why");
            Assert.AreEqual(bar, stats.Mk(PowerKind.Telekinesis), 0.01f, "the refused lift costs nothing");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
