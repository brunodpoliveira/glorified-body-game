#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// mk_sargon, the controlled short (CANON, rounds 320, 322 and 324), in the SARGON TEST room (SargonTestSetup.BuildSargonTest):
    /// it starts with every MK bar empty and costs HP, not MK; its numbers are the short's; with it the SHORT bar is gone and no
    /// short starts by itself; without the flag the short is as before; it does nothing to a boss.
    /// Batch: tools/unity.sh test playmode SargonTests
    /// </summary>
    public class SargonTests
    {
        private const string Room = "SargonTest";

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private GameObject lucy;
        private Health herHealth;
        private PsychicStats stats;
        private PsychicPowers powers;
        private ShortController shortController;
        private TankController tank;
        private PlayerHud hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            StoryFlags.Set(new string[0]);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 20f);
            yield return null;
            Assert.AreEqual(Room, SceneManager.GetActiveScene().name, "SargonTestSetup.BuildSargonTest");
            lucy = GameObject.FindGameObjectWithTag("Player");
            herHealth = lucy.GetComponentInChildren<Health>();
            stats = lucy.GetComponent<PsychicStats>();
            powers = lucy.GetComponent<PsychicPowers>();
            shortController = lucy.GetComponent<ShortController>();
            tank = lucy.GetComponent<TankController>();
            hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            yield return WaitUntil(() => PsychicPowers.SargonUnlocked && powers.Selected.kind == PowerKind.Sargon, 2f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            if (shortController != null) shortController.End(byDrug: false);
            StoryFlags.Drop(PsychicPowers.SargonFlag); // the flags never leak into the next test class
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
            yield return null;
        }

        private static float[] Bars(PsychicStats s) => new[] { PowerKind.Blast, PowerKind.Fire, PowerKind.Telekinesis, PowerKind.Domination }.Select(s.Mk).ToArray();

        private static Health Figure(string name)
        {
            GameObject spawn = GameObject.Find(name);
            Assert.IsNotNull(spawn, name);
            Health h = spawn.GetComponentInChildren<Health>();
            Assert.IsNotNull(h, name + " has its figure");
            return h;
        }

        [UnityTest]
        public IEnumerator TheRoom_UnlocksSargon_EmptiesTheBars_AndTheHudShowsItsYellowSymbol_AndNoShortBar()
        {
            Assert.IsTrue(PsychicPowers.SargonUnlocked, "the room raises mk_sargon_unlocked");
            Assert.AreEqual(PowerKind.Sargon, powers.Selected.kind, "mk_sargon is selected");
            Assert.IsTrue(Bars(stats).All(b => b <= 0.001f), "every MK bar is empty");
            Assert.IsNotNull(hud, "the HUD");
            yield return null;
            Assert.AreEqual(PowerKind.Sargon, hud.SelectedSymbol, "the bright symbol is mk_sargon's");
            Assert.IsNotNull(Resources.Load<Texture2D>(PlayerHud.PowerIconFolder + "sargon"), "UI_power_sargon in Resources/UI/Hud");
            Assert.IsFalse(hud.ShortBarShown, "no SHORT bar with mk_sargon (round 322)");
            Assert.IsFalse(hud.MkBarShown, "no MK bar: mk_sargon costs HP");
            Assert.IsTrue(PsychicPowers.EdgarUnlocked, "she has mk_edgar by act 2 (act 1's coda)");
            Assert.AreEqual(0f, stats.Mk(PowerKind.Domination), 0.001f, "its bar empty too");
            Assert.AreEqual(5, hud.PowerSymbolsShown, "1 2 3 4 5");
            Assert.IsFalse(hud.LowNalconWarning, "no LOW MK warning for a power with no bar");
            Assert.AreEqual(KeyCode.Alpha5, InputManager.Instance.GetKey(InputManager.GameAction.PowerSargon), "key 5");
            powers.Select(PowerKind.Blast);
            pad.Tap(InputManager.GameAction.PowerSargon);
            yield return null;
            yield return null;
            Assert.AreEqual(PowerKind.Sargon, powers.Selected.kind, "key 5 selects it");
            Debug.Log($"[SargonTests] the HUD: {hud.PowerSymbolsShown} symbols, the bright one {hud.SelectedSymbol}, SHORT bar shown {hud.ShortBarShown}");
        }

        [UnityTest]
        public IEnumerator Sargon_StartsWithEveryBarEmpty_ByAFullCircle_CostsHp_NotMk_AndHasTheShortsNumbers()
        {
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard")); // 150 HP: half of it is not her death
            yield return null;
            stats.EmptyMk();
            float hpMax = herHealth.MaxHealth;
            Assert.AreEqual(hpMax, herHealth.CurrentHealth, 0.01f);
            Health soldier = Figure("Soldier_A");
            float soldierHp = soldier.CurrentHealth;

            // The charge pose shows while the circle fills (round 320); a full circle starts it.
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(powers.Selected.fullChargeTime * 0.5f);
            Assert.Greater(powers.Charge, 0.2f, "the circle fills with every bar empty");
            Assert.AreEqual(1f, lucy.GetComponent<PowerArm>().Weight, 0.05f, "the charge pose while it fills");
            Assert.IsFalse(shortController.IsActive, "not before the full circle");
            float t0 = Time.time;
            while (!shortController.IsActive && Time.time - t0 < powers.Selected.fullChargeTime + 1f) yield return null;
            pad.ReleaseAll();
            Assert.IsTrue(shortController.IsActive, "the full circle starts the short");
            Assert.AreEqual("sargon", powers.LastResult);
            Debug.Log($"[SargonTests] the full circle after {Time.time - t0 + powers.Selected.fullChargeTime * 0.5f:0.00} s (fullChargeTime {powers.Selected.fullChargeTime})");

            yield return new WaitForSeconds(shortController.Duration + 0.6f);
            Assert.IsFalse(shortController.IsActive, "it ends by itself");
            float lost = hpMax - herHealth.CurrentHealth;
            Debug.Log($"[SargonTests] mk_sargon: HP {hpMax:0} -> {herHealth.CurrentHealth:0} (lost {lost:0}, {lost / hpMax:P0}); shocks {shortController.ShocksFired} of {shortController.ShockDamage:0.0}; Soldier_A {soldierHp:0} -> {soldier.CurrentHealth:0}; bars {string.Join(",", Bars(stats).Select(b => b.ToString("0")))}; SHORT {stats.Short:0}");
            Assert.IsTrue(Bars(stats).All(b => b <= 0.001f), "no MK spent: the bars stay empty");
            Assert.AreEqual(0f, stats.Short, 0.001f, "the SHORT bar stays at 0");
            // The numbers of the short as built (ShortController, round 320: "the same stats as the short as is right now").
            Assert.AreEqual(10f, shortController.Duration, 0.01f, "10 s");
            Assert.AreEqual(480f / 25f, shortController.ShockDamage, 0.01f, "19.2 a shock, 480 in all");
            Assert.AreEqual(hpMax * 0.5f, lost, hpMax * 0.12f, "about half her HP");
            Assert.Less(soldier.CurrentHealth, soldierHp, "the shocks hurt the figures in reach");
        }

        [UnityTest]
        public IEnumerator Sargon_APartCircle_Fizzles_AtNoCost_AndTheDefendPressCancels()
        {
            float hp0 = herHealth.CurrentHealth;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return WaitUntil(() => powers.Charge >= 0.4f, 3f);
            Debug.Log($"[SargonTests] the part circle: {powers.Charge:0.00}");
            Assert.Greater(powers.Charge, 0.39f, "the circle fills");
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return WaitUntil(() => powers.Charge <= 0f, 1f);
            yield return null;
            Assert.IsFalse(shortController.IsActive, "a part circle starts nothing");
            Assert.AreEqual("fizzle", powers.LastResult);
            Assert.AreEqual(hp0, herHealth.CurrentHealth, 0.01f, "no HP");
            yield return new WaitForSeconds(0.2f);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return WaitUntil(() => powers.Charge >= 0.4f, 3f);
            Assert.Greater(powers.Charge, 0.39f, "the circle fills again");
            pad.Tap(InputManager.GameAction.Defend);
            yield return null;
            yield return null;
            Assert.AreEqual("cancel", powers.LastResult, "the defend press cancels it");
            Assert.AreEqual(0f, powers.Charge, 0.001f);
            Assert.IsFalse(shortController.IsActive);
        }

        [UnityTest]
        public IEnumerator WithSargon_TheShortBarNeverRises_AndNoShortStartsByItself()
        {
            herHealth.SetInvulnerable(false);
            stats.AddShort(PsychicStats.MaxShort);
            Assert.AreEqual(0f, stats.Short, 0.001f, "nothing fills it");
            herHealth.TakeDamage(10f);
            stats.NotifyKill("test");
            Assert.AreEqual(0f, stats.Short, 0.001f, "damage taken and a kill do not fill it");
            stats.FillMk(PowerKind.Blast);
            powers.Select(PowerKind.Blast);
            Health guard = Figure("Guard_B");
            powers.FireAt(powers.Selected, 1f, guard.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>());
            stats.TrySpendMk(PowerKind.Blast, 50f);
            Assert.AreEqual(0f, stats.Short, 0.001f, "spent MK does not fill it");
            pad.Tap(InputManager.GameAction.Charge);
            yield return null;
            yield return null;
            Assert.IsFalse(shortController.IsActive, "no short starts by itself");
            yield return null;
            Assert.IsFalse(hud.ShortBarShown, "and the HUD has no SHORT bar");
            Assert.IsFalse(hud.HighShortWarning);
        }

        [UnityTest]
        public IEnumerator WithoutTheFlag_TheDemoShort_IsAsBefore_AndKey5DoesNothing()
        {
            StoryFlags.Drop(PsychicPowers.SargonFlag);
            StoryFlags.Drop(PsychicPowers.EdgarFlag); // the demo before the coda: no mk_edgar either
            powers.Select(PowerKind.Blast);
            yield return null;
            pad.Tap(InputManager.GameAction.PowerSargon);
            yield return null;
            yield return null;
            Assert.AreEqual(PowerKind.Blast, powers.Selected.kind, "key 5 does nothing before the flag");
            powers.Select(PowerKind.Sargon);
            Assert.AreEqual(PowerKind.Blast, powers.Selected.kind, "it cannot be selected");
            Assert.IsTrue(hud.ShortBarShown, "the SHORT bar is back");
            Assert.AreEqual(3, hud.PowerSymbolsShown, "three symbols: no mk_edgar, no mk_sargon");
            stats.FillMk(PowerKind.Blast);
            stats.ResetShort();
            stats.TrySpendMk(PowerKind.Blast, 20f);
            Assert.AreEqual(20f * PsychicStats.ShortPerMkPoint, stats.Short, 0.01f, "the spend fills the SHORT bar as before");
            stats.AddShort(PsychicStats.MaxShort);
            Assert.IsTrue(stats.IsShortFull);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return null;
            yield return null;
            Assert.IsTrue(shortController.IsActive, "a full bar: the attack press starts the short");
            Assert.AreEqual("short", powers.LastResult);
            pad.ReleaseAll();
            shortController.End(byDrug: false);
        }

        [UnityTest]
        public IEnumerator Sargon_DoesNothingToABoss()
        {
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            Health boss = Figure("Boss_D");
            tank.Teleport(SargonBossSide(), 90f);
            yield return new WaitForSeconds(0.3f);
            float bossHp = boss.CurrentHealth;
            Assert.Less(Vector3.Distance(lucy.transform.position, boss.transform.position), 6f, "the boss stand-in is in the short's reach");
            Assert.IsTrue(powers.StartSargon(), "mk_sargon starts");
            yield return new WaitForSeconds(ShortController.StartFreeze + 4f);
            Debug.Log($"[SargonTests] the boss stand-in: HP {bossHp:0} -> {boss.CurrentHealth:0}; shocks {shortController.ShocksFired}, victim {(shortController.Victim != null ? shortController.Victim.name : "none")}");
            Assert.Greater(shortController.ShocksFired, 0, "the shocks fly");
            Assert.IsNull(shortController.Victim, "the boss is never a victim");
            Assert.AreEqual(bossHp, boss.CurrentHealth, 0.01f, "no damage to the boss");
        }

        /// <summary>Her HP set to a value (a hit with no hit bus: the damage path, then nothing else).</summary>
        private void SetHp(float hp)
        {
            herHealth.SetInvulnerable(false);
            if (herHealth.CurrentHealth > hp) herHealth.TakeDamage(herHealth.CurrentHealth - hp);
            else herHealth.Heal(hp - herHealth.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator Sargon_AtOrUnderTheLine_IsRefused_AndCostsNothing()
        {
            // CANON, round 339: "Refuse at low HP". The line: the drain of one whole short.
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            float line = shortController.FullSelfDrain;
            Debug.Log($"[SargonTests] the line: {line:0.0} HP of {herHealth.MaxHealth:0} ({shortController.ShocksInAShort} shocks)");
            Assert.AreEqual(herHealth.MaxHealth * 0.5f * 26f / 25f, line, 0.5f, "26 shocks of a 25th of half her HP");
            foreach (float hp in new[] { line, line - 20f })
            {
                SetHp(hp);
                yield return null;
                float hp0 = herHealth.CurrentHealth;
                int pains = shortController.StartPains;
                // The key held: the circle does not start.
                pad.SetHeld(InputManager.GameAction.Charge, true);
                yield return new WaitForSeconds(powers.Selected.fullChargeTime + 0.3f);
                Assert.AreEqual("hp_too_low", powers.LastResult, $"at {hp0:0} HP: refused");
                Assert.AreEqual(0f, powers.Charge, 0.001f, "no circle");
                yield return null;
                Assert.AreEqual("HP TOO LOW", PlayerHud.Notice(powers.LastResult, 0f), "the HUD says so");
                pad.ReleaseAll();
                yield return null;
                yield return null;
                // The release path too (a circle that filled while she lost HP).
                Assert.IsFalse(powers.StartSargon(), "a full circle at low HP starts nothing");
                Assert.AreEqual("hp_too_low", powers.LastResult);
                Assert.IsFalse(shortController.IsActive, "no short");
                Assert.AreEqual(pains, shortController.StartPains, "no freeze, no pain");
                Assert.AreEqual(1f, Time.timeScale, 0.001f, "the world runs");
                Assert.AreEqual(hp0, herHealth.CurrentHealth, 0.01f, "no HP");
                Debug.Log($"[SargonTests] at {hp0:0.0} HP: refused, HP {herHealth.CurrentHealth:0.0}");
                yield return new WaitForSeconds(0.2f);
            }
        }

        [UnityTest]
        public IEnumerator Sargon_JustOverTheLine_Starts_AndSheEndsAlive()
        {
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            float line = shortController.FullSelfDrain;
            SetHp(line + 1f);
            yield return null;
            float hp0 = herHealth.CurrentHealth;
            Assert.IsTrue(powers.StartSargon(), $"at {hp0:0.0} HP (line {line:0.0}) it starts");
            yield return new WaitForSeconds(shortController.Duration + 0.8f);
            Debug.Log($"[SargonTests] just over the line: HP {hp0:0.0} -> {herHealth.CurrentHealth:0.0}, shocks {shortController.ShocksFired}, dead {herHealth.IsDead}");
            Assert.IsFalse(shortController.IsActive, "it ends");
            Assert.IsFalse(herHealth.IsDead, "she lives");
            Assert.GreaterOrEqual(herHealth.CurrentHealth, 0.99f, "at 1 HP or more");
            Assert.IsTrue(herHealth.IsSecondWindAvailable || !herHealth.IsSecondWindEnabled, "the second wind is not spent on it");
        }

        [UnityTest]
        public IEnumerator Sargon_AHitDuringIt_TheDrainStillStopsAt1Hp()
        {
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            Assert.IsTrue(powers.StartSargon());
            yield return new WaitForSecondsRealtime(ShortController.StartFreeze + 0.5f);
            SetHp(12f); // an enemy's hits take most of her HP during the short
            yield return new WaitForSeconds(shortController.Duration);
            Debug.Log($"[SargonTests] a hit during it: HP 12 -> {herHealth.CurrentHealth:0.0}, dead {herHealth.IsDead}");
            Assert.IsFalse(herHealth.IsDead, "the drain does not kill her");
            Assert.AreEqual(1f, herHealth.CurrentHealth, 0.01f, "it stops at 1 HP");
        }

        private static Vector3 SargonBossSide() => new Vector3(6f, 0f, -2.5f); // SargonTestSetup.BossSide (an editor class)

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }
    }
}
#endif
