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
    /// mk_sargon, the controlled short (CANON, rounds 320, 322 and 324; Bruno, 2026-11-23: the bolts), in the SARGON TEST room
    /// (SargonTestSetup.BuildSargonTest): the press fires a bolt at once and the held key keeps the pace of the short; each bolt is
    /// one shock of the short, at the lock; no freeze; it costs HP, not MK; with it the SHORT bar is gone and no short starts by
    /// itself; without the flag the short is as before; it hurts the power armour and does nothing to a boss.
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
        public IEnumerator Sargon_ThePressFiresABoltAtOnce_TheHeldKeyKeepsThePaceOfTheShort_AndTheReleaseStopsIt()
        {
            // Bruno, 2026-11-23: "an instant but controlled lighting bolt that continues in the same rythmic pace as the normal
            // uncontrolled short as the player holds the attack button".
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard")); // 150 HP
            yield return null;
            stats.EmptyMk();
            herHealth.SetInvulnerable(false);
            float hp0 = herHealth.CurrentHealth;
            Health soldier = Figure("Soldier_A");
            float soldierHp = soldier.CurrentHealth;
            int pains = shortController.StartPains, screams = shortController.Screams;

            var times = new System.Collections.Generic.List<float>();
            int seen = shortController.Bolts, start = seen;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            float t0 = Time.time;
            int frames = 0;
            while (shortController.Bolts == seen && frames < 3) { frames++; yield return null; }
            Assert.Greater(shortController.Bolts, seen, $"the press fires a bolt at once (within {frames} frames)");
            Assert.AreEqual("sargon", powers.LastResult);
            Assert.AreEqual(0f, powers.Charge, 0.001f, "no circle");
            Assert.IsFalse(shortController.IsActive, "the short does not run");
            Assert.AreEqual(pains, shortController.StartPains, "no freeze, no pain");
            Assert.AreEqual(screams, shortController.Screams, "no scream");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "the world runs");
            Assert.IsTrue(powers.SargonFiring);
            times.Add(Time.time);
            seen = shortController.Bolts;
            while (Time.time - t0 < 2.1f)
            {
                yield return null;
                if (shortController.Bolts != seen) { seen = shortController.Bolts; times.Add(Time.time); }
            }
            Assert.AreEqual(1f, lucy.GetComponent<PowerArm>().Weight, 0.05f, "the charge pose while the bolts go");
            Assert.IsTrue(tank.MovementLocked, "she stands while she fires");
            pad.ReleaseAll();
            yield return null;
            yield return null;
            int atRelease = shortController.Bolts;
            Assert.IsFalse(powers.SargonFiring, "the release stops it");
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(atRelease, shortController.Bolts, "no bolt after the release");

            float gap = shortController.ShockInterval;
            var gaps = times.Zip(times.Skip(1), (a, b) => b - a).ToArray();
            float lost = hp0 - herHealth.CurrentHealth;
            Debug.Log($"[SargonTests] the held key: {times.Count} bolts in 2.1 s, gaps {string.Join(" ", gaps.Select(g => g.ToString("0.000")))} (the short: {gap:0.00}); HP {hp0:0} -> {herHealth.CurrentHealth:0}; Soldier_A {soldierHp:0} -> {soldier.CurrentHealth:0}");
            Assert.AreEqual(Mathf.FloorToInt(2.1f / gap) + 1, times.Count, 1, "a bolt at the press, then one each 0.4 s");
            foreach (float g in gaps) Assert.AreEqual(gap, g, 0.05f, "the pace of the short's shocks");
            Assert.AreEqual((atRelease - start) * shortController.SelfPerShock, lost, 0.5f, "the HP of one shock of the short for each bolt");
            Assert.AreEqual(480f / 25f, shortController.ShockDamage, 0.01f, "19.2 a bolt, the short's shock");
            Assert.Less(soldier.CurrentHealth, soldierHp, "the bolts hurt the figure in reach");
            Assert.IsTrue(Bars(stats).All(b => b <= 0.001f), "no MK spent");
            Assert.AreEqual(0f, stats.Short, 0.001f, "the SHORT bar stays at 0");
        }

        [UnityTest]
        public IEnumerator Sargon_TheBoltGoesToTheLock_NotToTheNearest()
        {
            Health soldier = Figure("Soldier_A"), guard = Figure("Guard_B");
            float dS = Vector3.Distance(lucy.transform.position, soldier.transform.position), dG = Vector3.Distance(lucy.transform.position, guard.transform.position);
            Assert.Less(dS, dG, "Soldier_A is the nearer one");
            var lockOn = lucy.GetComponent<LockOnController>();
            lockOn.SetTarget(guard.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>() ?? guard.GetComponentInChildren<GlorifiedBody.Combat.LockOnTargetable>());
            yield return null;
            float soldierHp = soldier.CurrentHealth, guardHp = guard.CurrentHealth;
            Assert.IsTrue(powers.StartSargon(), "a bolt");
            yield return null;
            Debug.Log($"[SargonTests] the lock: Soldier_A {dS:0.0} m, Guard_B {dG:0.0} m (locked); the bolt hit {(shortController.LastBoltVictim != null ? shortController.LastBoltVictim.name : "none")}");
            Assert.AreEqual(guard, shortController.LastBoltVictim, "the locked one");
            Assert.Less(guard.CurrentHealth, guardHp);
            Assert.AreEqual(soldierHp, soldier.CurrentHealth, 0.01f, "not the nearest");
        }

        [UnityTest]
        public IEnumerator Sargon_HasNoCircle_ADefendPressDuringItStartsNothing()
        {
            herHealth.SetInvulnerable(false);
            float hp0 = herHealth.CurrentHealth;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0f, powers.Charge, 0.001f, "the held key fills no circle");
            Assert.AreNotEqual("fizzle", powers.LastResult);
            pad.Tap(InputManager.GameAction.Defend);
            yield return null;
            yield return null;
            Assert.IsFalse(shortController.IsActive, "no short");
            pad.ReleaseAll();
            yield return null;
            Assert.Less(herHealth.CurrentHealth, hp0, "the bolts cost HP");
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

        private GlorifiedBody.Combat.LockOnTargetable LockArmour(Health armour)
        {
            var target = armour.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>() ?? armour.GetComponentInChildren<GlorifiedBody.Combat.LockOnTargetable>();
            lucy.GetComponent<LockOnController>().SetTarget(target);
            return target;
        }

        [UnityTest]
        public IEnumerator Sargon_HurtsThePowerArmour_AsTheShortDoesInTheGame()
        {
            // Bruno, 2026-11-23: "in the real game, the short does damage power armor; just bosses that don't get damaged by it".
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            Health armour = Figure("Armour_D");
            tank.Teleport(SargonArmourSide(), 90f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(LockArmour(armour).IsShockImmune, "the power armour is not a boss");
            Assert.Less(Vector3.Distance(lucy.transform.position, armour.transform.position), 6f, "in reach");
            herHealth.SetInvulnerable(false);
            float hp0 = herHealth.CurrentHealth, armourHp = armour.CurrentHealth;
            int bolts = shortController.Bolts;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(1.5f);
            pad.ReleaseAll();
            int fired = shortController.Bolts - bolts;
            Debug.Log($"[SargonTests] the power armour: HP {armourHp:0} -> {armour.CurrentHealth:0}; her HP {hp0:0} -> {herHealth.CurrentHealth:0}; bolts {fired}, victim {(shortController.LastBoltVictim != null ? shortController.LastBoltVictim.name : "none")}");
            Assert.Greater(fired, 2, "the bolts fly");
            Assert.AreEqual(armour, shortController.LastBoltVictim, "at the armour");
            Assert.Less(armour.CurrentHealth, armourHp, "the bolts hurt it");
            Assert.AreEqual(fired * shortController.SelfPerShock, hp0 - herHealth.CurrentHealth, 0.01f, "her HP for each bolt");
        }

        [UnityTest]
        public IEnumerator Sargon_DoesNothingToABoss_AndCostsNoHp()
        {
            // The boss rule (the short passes a boss): the armour made a boss here, in code.
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            Health boss = Figure("Armour_D");
            tank.Teleport(SargonArmourSide(), 90f);
            yield return new WaitForSeconds(0.3f);
            LockArmour(boss).SetShockImmune(true);
            float bossHp = boss.CurrentHealth;
            Assert.Less(Vector3.Distance(lucy.transform.position, boss.transform.position), 6f, "the boss is in reach");
            herHealth.SetInvulnerable(false);
            float hp0 = herHealth.CurrentHealth;
            int bolts = shortController.Bolts;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(powers.SargonFiring, "the key held keeps the pose");
            string result = powers.LastResult;
            float notice = Time.time - powers.LastResultTime;
            pad.ReleaseAll();
            int fired = shortController.Bolts - bolts;
            Debug.Log($"[SargonTests] the boss stand-in: HP {bossHp:0} -> {boss.CurrentHealth:0}; her HP {hp0:0} -> {herHealth.CurrentHealth:0}; bolts {fired}; result {result}");
            Assert.AreNotEqual(boss, shortController.LastBoltVictim, "the boss is never a victim, locked or not");
            Assert.AreEqual(bossHp, boss.CurrentHealth, 0.01f, "no damage to the boss");
            // Bruno, 2026-11-23: "not firing on power armor enemy, but still consuming hp anyway?". A bolt costs HP only when it fires.
            Assert.AreEqual(fired * shortController.SelfPerShock, hp0 - herHealth.CurrentHealth, 0.01f, "HP only for a bolt that fired");
            if (fired == 0)
            {
                Assert.AreEqual("sargon_boss", result, "nothing to hit: refused");
                Assert.AreEqual(hp0, herHealth.CurrentHealth, 0.01f, "and no HP");
                Assert.AreEqual("IT RESISTS", PlayerHud.Notice(result, 0f), "the HUD says so");
            }
        }

        /// <summary>Her HP set to a value (a hit with no hit bus: the damage path, then nothing else).</summary>
        private void SetHp(float hp)
        {
            herHealth.SetInvulnerable(false);
            if (herHealth.CurrentHealth > hp) herHealth.TakeDamage(herHealth.CurrentHealth - hp);
            else herHealth.Heal(hp - herHealth.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator Sargon_WithNothingInReach_DoesNotFire_AndCostsNoHp()
        {
            // She stands in the empty south-east corner, the lock on Soldier_A out of reach.
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            herHealth.SetInvulnerable(false);
            var lockOn = lucy.GetComponent<LockOnController>();
            Health soldier = Figure("Soldier_A");
            tank.Teleport(new Vector3(3f, 0f, -7f), 0f); // 9 m or more from every figure
            yield return new WaitForSeconds(0.3f);
            lockOn.SetTarget(soldier.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>() ?? soldier.GetComponentInChildren<GlorifiedBody.Combat.LockOnTargetable>());
            string why = shortController.BoltRefusal(lockOn.CurrentTarget);
            Debug.Log($"[SargonTests] nothing in reach: lock {lockOn.TargetName} at {Vector3.Distance(lucy.transform.position, soldier.transform.position):0.0} m, refusal {why ?? "none (something to hit)"}");
            if (why == null) Assert.Inconclusive("a lamp, a thing or a figure is in reach of this spot");
            float hp0 = herHealth.CurrentHealth;
            int bolts = shortController.Bolts;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(why, powers.LastResult, "refused, with the reason");
            Assert.AreEqual(bolts, shortController.Bolts, "no bolt");
            Assert.AreEqual(hp0, herHealth.CurrentHealth, 0.01f, "no HP");
            Assert.IsTrue(powers.SargonFiring, "the key held keeps the pose");
            // The figure comes into reach while the key is held: the bolts start at once.
            tank.Teleport(soldier.transform.position + new Vector3(0f, 0f, -3f), 0f);
            yield return new WaitForSeconds(0.3f);
            pad.ReleaseAll();
            Assert.Greater(shortController.Bolts, bolts, "in reach: it fires");
            Assert.Less(herHealth.CurrentHealth, hp0, "and costs HP");
        }

        [UnityTest]
        public IEnumerator Sargon_AtOrUnderTheLine_IsRefused_AndCostsNothing()
        {
            // CANON, round 339: "Refuse at low HP". CANON, round 390: the line is one bolt's HP plus her last 1 HP.
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            float line = shortController.SelfPerShock + 1f;
            Debug.Log($"[SargonTests] the line: {line:0.0} HP of {herHealth.MaxHealth:0}");
            Assert.AreEqual(herHealth.MaxHealth * 0.5f / 25f + 1f, line, 0.01f, "a 25th of half her HP, plus 1");
            foreach (float hp in new[] { line, 2f })
            {
                SetHp(hp);
                yield return null;
                float hp0 = herHealth.CurrentHealth;
                int bolts = shortController.Bolts;
                pad.SetHeld(InputManager.GameAction.Charge, true);
                yield return new WaitForSeconds(0.6f);
                Assert.AreEqual("hp_too_low", powers.LastResult, $"at {hp0:0.0} HP: refused");
                Assert.AreEqual(bolts, shortController.Bolts, "no bolt");
                Assert.AreEqual(0f, powers.Charge, 0.001f, "no circle");
                Assert.AreEqual("HP TOO LOW", PlayerHud.Notice(powers.LastResult, 0f), "the HUD says so");
                pad.ReleaseAll();
                yield return null;
                yield return null;
                Assert.IsFalse(powers.StartSargon(), "a press at low HP fires nothing");
                Assert.AreEqual("hp_too_low", powers.LastResult);
                Assert.IsFalse(shortController.IsActive, "no short");
                Assert.AreEqual(hp0, herHealth.CurrentHealth, 0.01f, "no HP");
                yield return new WaitForSeconds(0.2f);
            }
        }

        [UnityTest]
        public IEnumerator Sargon_TheHeldKey_StopsAtTheLine_AndSheLives()
        {
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            float line = shortController.SelfPerShock + 1f;
            SetHp(20f);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return new WaitForSeconds(4f); // more bolts than 20 HP can pay for
            Debug.Log($"[SargonTests] the held key from 20 HP: {herHealth.CurrentHealth:0.0} HP left (line {line:0.0}), result {powers.LastResult}, firing {powers.SargonFiring}");
            Assert.AreEqual("hp_too_low", powers.LastResult, "the bolts stop at the line");
            Assert.IsFalse(powers.SargonFiring);
            Assert.IsFalse(herHealth.IsDead, "she lives");
            Assert.LessOrEqual(herHealth.CurrentHealth, line + 0.01f);
            Assert.Greater(herHealth.CurrentHealth, 1f - 0.01f, "at 1 HP or more");
            Assert.IsTrue(herHealth.IsSecondWindAvailable || !herHealth.IsSecondWindEnabled, "the second wind is not spent on it");
            pad.ReleaseAll();
            yield return null;

            // Just over the line: one bolt, and it leaves her alive.
            SetHp(line + 0.5f);
            yield return null;
            Assert.IsTrue(powers.StartSargon(), "just over the line it fires");
            Assert.GreaterOrEqual(herHealth.CurrentHealth, 0.99f, "never under 1 HP");
        }

        private static Vector3 SargonArmourSide() => new Vector3(6f, 0f, -2.5f); // SargonTestSetup.BossSide (an editor class)

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }
    }
}
#endif
