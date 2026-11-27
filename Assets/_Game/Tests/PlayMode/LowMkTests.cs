#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Low MK (Bruno, 2026-11-23: "if there is not enough mk, then the power shouldn't even trigger in the first place. that is
    /// especially an issue with orzabal; you can flot an enemy and not have enough to slam or throw him, yet you still charge up
    /// and then nothing happens"). The circle fills only as far as her MK can pay, and it fires there. With MK for less than the
    /// least circle, no circle starts: the HUD says NOT ENOUGH MK, and nothing is spent. In the training room.
    /// Batch: tools/unity.sh test playmode LowMkTests
    /// </summary>
    public class LowMkTests
    {
        private const string Room = "TrainingRoom";

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private TankController tank;
        private LockOnController lockOn;
        private PsychicStats stats;
        private PsychicPowers powers;
        private LockOnTargetable dummyA, dummyB;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            tank = player.GetComponent<TankController>();
            lockOn = player.GetComponent<LockOnController>();
            stats = player.GetComponent<PsychicStats>();
            powers = player.GetComponent<PsychicPowers>();
            dummyA = GameObject.Find("Dummy_A").GetComponent<LockOnTargetable>();
            dummyB = GameObject.Find("Dummy_B").GetComponent<LockOnTargetable>();
            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSeconds(0.2f);
            yield return WaitUntil(() => lockOn.HasTarget, 1.5f);
            stats.RegenPaused = true; // no regen to move the bar during a test
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            yield return null;
        }

        /// <summary>The MK the circle of the selected power costs at a charge (the difficulty scales it).</summary>
        private float Cost(float charge) => PsychicStats.CostOf(powers.Selected.nalconCost * charge);

        [UnityTest]
        public IEnumerator Blast_UnderTheLeastCircle_NoCircleStarts_AndNothingIsSpent()
        {
            powers.Select(PowerKind.Blast);
            float mk = Cost(powers.Selected.minCharge) * 0.5f;
            stats.DebugSetMk(PowerKind.Blast, mk);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(0.5f);
            float charge = powers.Charge;
            Debug.Log($"[LowMkTests] the blast with {mk:0.0} MK (the least circle {Cost(powers.Selected.minCharge):0.0}): charge {charge:0.00}, result {powers.LastResult}");
            Assert.AreEqual(0f, charge, 0.001f, "no circle");
            Assert.AreEqual("no_nalcon", powers.LastResult, "refused at the press");
            Assert.AreEqual("NOT ENOUGH MK", PlayerHud.Notice(powers.LastResult, 0f));
            pad.ReleaseAll();
            yield return null;
            yield return null;
            Assert.AreEqual(mk, stats.Mk(PowerKind.Blast), 0.01f, "nothing spent");
        }

        [UnityTest]
        public IEnumerator Blast_WithHalfTheCost_TheCircleStopsAtHalf_AndFiresThere()
        {
            powers.Select(PowerKind.Blast);
            float mk = Cost(1f) * 0.5f;
            stats.DebugSetMk(PowerKind.Blast, mk);
            Health target = dummyA.GetComponent<Health>() ?? dummyA.GetComponentInParent<Health>();
            float hp0 = target.CurrentHealth;
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            float t0 = Time.time;
            while (stats.Mk(PowerKind.Blast) > 0.01f && Time.time - t0 < powers.Selected.fullChargeTime + 0.5f) yield return null;
            float took = Time.time - t0;
            pad.ReleaseAll();
            yield return null;
            Debug.Log($"[LowMkTests] the blast with {mk:0.0} MK (a full circle {Cost(1f):0.0}): fired after {took:0.00} s, result {powers.LastResult}, MK left {stats.Mk(PowerKind.Blast):0.0}, dummy {hp0:0} -> {target.CurrentHealth:0}");
            Assert.AreNotEqual("no_nalcon", powers.LastResult, "it fires");
            Assert.AreEqual(0f, stats.Mk(PowerKind.Blast), 0.05f, "it spends what she has");
            Assert.Less(took, powers.Selected.fullChargeTime * 0.75f, "at half the circle, not at the full one");
            Assert.Less(target.CurrentHealth, hp0, "the half blast hurts");
        }

        private IEnumerator Float(LockOnTargetable who)
        {
            powers.Select(PowerKind.Telekinesis);
            PowerDefinition tk = powers.Selected;
            powers.FireAt(tk, 1f, who);
            yield return new WaitForSeconds(tk.liftSeconds + 0.3f);
            Assert.IsNotNull(powers.HeldLift, "she holds it in the air");
            pad.ReleaseAll();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Orzabal_AFloater_WithMkForHalfASlam_ThrowsItAtHalf()
        {
            yield return Float(dummyB);
            float mk = Cost(1f) * 0.5f;
            stats.DebugSetMk(PowerKind.Telekinesis, mk);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            float t0 = Time.time;
            while (powers.HeldLift != null && Time.time - t0 < powers.Selected.fullChargeTime + 0.5f) yield return null;
            float took = Time.time - t0;
            pad.ReleaseAll();
            yield return null;
            Debug.Log($"[LowMkTests] the floater with {mk:0.0} MK (a slam {Cost(1f):0.0}): after {took:0.00} s, result {powers.LastResult}, held {powers.HeldLift != null}, MK left {stats.Mk(PowerKind.Telekinesis):0.0}");
            Assert.IsNull(powers.HeldLift, "it leaves her hold");
            StringAssert.StartsWith("launch", powers.LastResult, "a throw, at the charge she can pay");
            Assert.AreEqual(0f, stats.Mk(PowerKind.Telekinesis), 0.05f, "it spends what she has");
            Assert.Less(took, powers.Selected.fullChargeTime * 0.75f, "at half the circle");
        }

        [UnityTest]
        public IEnumerator Orzabal_AFloater_WithMkUnderTheLeastThrow_NoCircle_ItStaysUp()
        {
            yield return Float(dummyB);
            float mk = Cost(powers.Selected.minCharge) * 0.5f;
            stats.DebugSetMk(PowerKind.Telekinesis, mk);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(powers.Selected.fullChargeTime * 0.4f); // mid-way: the old circle stood at 0.4 here
            Debug.Log($"[LowMkTests] the floater with {mk:0.0} MK (the least throw {Cost(powers.Selected.minCharge):0.0}): charge {powers.Charge:0.00}, result {powers.LastResult}, held {powers.HeldLift != null}");
            Assert.AreEqual(0f, powers.Charge, 0.001f, "no circle");
            Assert.AreEqual("no_nalcon", powers.LastResult);
            Assert.IsNotNull(powers.HeldLift, "it stays in the air");
            pad.ReleaseAll();
            yield return null;
            Assert.AreEqual(mk, stats.Mk(PowerKind.Telekinesis), 0.01f, "nothing spent");
        }

        [UnityTest]
        public IEnumerator Orzabal_TheFloorShield_WithoutItsMk_NoCircle()
        {
            powers.Select(PowerKind.Telekinesis);
            float mk = Cost(1f) * 0.5f;
            stats.DebugSetMk(PowerKind.Telekinesis, mk);
            lockOn.SetTarget(null);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return new WaitForSeconds(PsychicPowers.ShieldHoldDelay + 0.5f);
            Debug.Log($"[LowMkTests] the shield with {mk:0.0} MK (a slab {Cost(1f):0.0}): shield charge {powers.ShieldCharge:0.00}, result {powers.LastResult}");
            Assert.AreEqual(0f, powers.ShieldCharge, 0.001f, "no circle");
            Assert.AreEqual("no_nalcon", powers.LastResult);
            pad.ReleaseAll();
            yield return null;
            Assert.AreEqual(mk, stats.Mk(PowerKind.Telekinesis), 0.01f, "nothing spent");
        }

        [UnityTest]
        public IEnumerator Blast_WithAFullBar_TheCircleIsAsBefore()
        {
            powers.Select(PowerKind.Blast);
            stats.DebugSetMk(PowerKind.Blast, Cost(1f) * 1.2f); // under half the bar too, so no boost (the boost doubles the speed)
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(powers.Selected.fullChargeTime * 0.6f);
            float charge = powers.Charge;
            Debug.Log($"[LowMkTests] the blast with a full circle's MK: charge {charge:0.00} at 60 % of the time, boosted {powers.IsBoosted}");
            Assert.AreEqual(powers.IsBoosted ? 1f : 0.6f, charge, 0.1f, "the circle fills as before");
            pad.ReleaseAll();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }
    }
}
#endif
