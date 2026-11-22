#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Round 376: in the heavy armour she walks and runs at x0.7, and the dodge covers x0.6 of the distance with x1.5 of
    /// the recovery (OutfitProfile, TankController). The test puts the outfit on her in the training room, as a locker
    /// would (OutfitChange), and measures the walk, the run and the dodge against the nude outfit.
    /// Batch: tools/unity.sh test playmode HeavyArmourOutfitTests
    /// </summary>
    public class HeavyArmourOutfitTests
    {
        private const string MainMenu = "Main_Menu";
        private const string Room = "TrainingRoom";

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private GameObject player;
        private TankController tank;
        private PsychicStats stats;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(MainMenu);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MainMenu && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;

            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            player = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(player, "player");
            tank = player.GetComponent<TankController>();
            stats = player.GetComponent<PsychicStats>();
            Assert.IsNotNull(tank, "TankController");
            Assert.IsNotNull(stats, "PsychicStats");

            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return Settle();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (pad != null)
            {
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
            }
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            yield return null;
        }

        private OutfitProfile Wear(string id)
        {
            OutfitProfile outfit = OutfitChange.Load(id);
            Assert.IsNotNull(outfit, "Resources/Outfits/outfit_" + id + " (CreatePowerAssets.CreateAll)");
            OutfitChange.Change(player, outfit);
            return outfit;
        }

        [UnityTest]
        public IEnumerator TheSuit_SetsItsSpeeds_AndTheNudeOutfitKeepsLucys()
        {
            Wear("nude");
            yield return null;
            float walk = tank.WalkSpeed, run = tank.RunSpeed, back = tank.BackSpeed, dodge = tank.DodgeDistance, cooldown = tank.DodgeCooldown;
            Assert.AreEqual(1.6f, walk, 1e-4f, "the nude walk (TankController.walkSpeed)");
            Assert.AreEqual(3.6f, run, 1e-4f, "the nude run");
            Assert.AreEqual(2.5f, dodge, 1e-4f, "the nude dodge distance");
            Assert.AreEqual(0.8f, cooldown, 1e-4f, "the nude dodge recovery");

            Wear(HeavyArmourOutfitId);
            yield return null;
            Assert.AreEqual(walk * 0.7f, tank.WalkSpeed, 1e-4f, "the suit walks at x0.7 (round 376)");
            Assert.AreEqual(run * 0.7f, tank.RunSpeed, 1e-4f, "the suit runs at x0.7");
            Assert.AreEqual(back * 0.7f, tank.BackSpeed, 1e-4f, "the suit steps back at x0.7");
            Assert.AreEqual(dodge * 0.6f, tank.DodgeDistance, 1e-4f, "the suit's dodge covers x0.6");
            Assert.AreEqual(cooldown * 1.5f, tank.DodgeCooldown, 1e-4f, "the suit's dodge recovery is x1.5");
            Assert.AreEqual(HeavyArmourOutfitId, LucyModel.Current(player), "she wears the suit's model (the catalog row heavy_armour)");
            Assert.IsNotNull(player.GetComponentInChildren<Animator>(), "the suit's Animator");

            Wear("nude");
            yield return null;
            Assert.AreEqual(walk, tank.WalkSpeed, 1e-4f, "out of the suit: her own walk again");
            Assert.AreEqual(cooldown, tank.DodgeCooldown, 1e-4f, "out of the suit: her own recovery again");
            Assert.AreEqual("lucy_bare", LucyModel.Current(player), "out of the suit: her own model again");
        }

        private const string HeavyArmourOutfitId = "heavy_armour";

        [UnityTest]
        public IEnumerator TheSuit_WalksAndRuns_Slower()
        {
            float nudeWalk = 0f, suitWalk = 0f, nudeRun = 0f, suitRun = 0f;
            Wear("nude");
            yield return Settle();
            yield return Move(false, 1f, d => nudeWalk = d);
            yield return Move(true, 0.6f, d => nudeRun = d);
            Wear(HeavyArmourOutfitId);
            yield return Settle();
            yield return Move(false, 1f, d => suitWalk = d);
            yield return Move(true, 0.6f, d => suitRun = d);
            Debug.Log($"[HeavyArmourOutfitTests] walk 1 s: nude {nudeWalk:0.00} m, suit {suitWalk:0.00} m; run 0.6 s: nude {nudeRun:0.00} m, suit {suitRun:0.00} m");
            Assert.Greater(nudeWalk, 0.8f, "the nude walk moves");
            Assert.AreEqual(0.7f, suitWalk / nudeWalk, 0.08f, $"the suit's walk is x0.7 of hers ({suitWalk:0.00} m against {nudeWalk:0.00} m)");
            Assert.AreEqual(0.7f, suitRun / nudeRun, 0.08f, $"the suit's run is x0.7 of hers ({suitRun:0.00} m against {nudeRun:0.00} m)");
        }

        [UnityTest]
        public IEnumerator TheSuit_DodgesShorter_AndRecoversLater()
        {
            float nudeDodge = 0f, suitDodge = 0f;
            Wear("nude");
            yield return Settle();
            yield return Dodge(d => nudeDodge = d);
            yield return new WaitForSeconds(tank.DodgeCooldown + 0.1f);
            Wear(HeavyArmourOutfitId);
            yield return Settle();
            yield return Dodge(d => suitDodge = d);
            float start = tapTime; // the clock starts at the tap, after the teleport and the settle
            Debug.Log($"[HeavyArmourOutfitTests] dodge back: nude {nudeDodge:0.00} m, suit {suitDodge:0.00} m");
            Assert.Greater(nudeDodge, 1.8f, "the nude dodge (2.5 m)");
            Assert.AreEqual(0.6f, suitDodge / nudeDodge, 0.08f, $"the suit's dodge covers x0.6 ({suitDodge:0.00} m against {nudeDodge:0.00} m)");

            // The recovery: 0.8 s nude, 1.2 s in the suit. At 1.0 s after the dodge the suit is not ready yet.
            yield return new WaitForSeconds(Mathf.Max(0f, 1.0f - (Time.time - start)));
            Assert.IsFalse(tank.DodgeReady, $"1.0 s after the dodge the suit still recovers ({Time.time - start:0.00} s)");
            yield return WaitUntil(() => tank.DodgeReady, 1f);
            float ready = Time.time - start;
            Assert.IsTrue(tank.DodgeReady, "the suit recovers");
            Assert.AreEqual(1.2f, ready, 0.1f, $"the suit's recovery is 1.2 s ({ready:0.00} s)");
        }

        // ── Helpers ───────────────────────────────────────────────────

        private IEnumerator Move(bool run, float seconds, Action<float> done)
        {
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return Settle();
            Vector3 start = player.transform.position, forward = player.transform.forward;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            if (run) pad.SetHeld(InputManager.GameAction.Run, true);
            yield return new WaitForSeconds(seconds);
            pad.ReleaseAll();
            yield return null;
            done(Vector3.Dot(player.transform.position - start, forward));
        }

        private float tapTime;

        private IEnumerator Dodge(Action<float> done)
        {
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return Settle();
            Vector3 start = player.transform.position, forward = player.transform.forward;
            pad.Tap(InputManager.GameAction.Dodge);
            tapTime = Time.time;
            yield return null;
            yield return null;
            Assert.IsTrue(tank.IsDodging, "dodging after the tap");
            yield return WaitUntil(() => !tank.IsDodging, 2f);
            yield return null;
            done(-Vector3.Dot(player.transform.position - start, forward));
        }

        private static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSeconds(0.2f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds)
            {
                yield return null;
            }
        }
    }
}
#endif
