#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using GlorifiedBody.Audio;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Map;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The HUD hide rule and the map lock (Bruno, rounds 231 and 254). The readout hides 10 s after the last reason to show:
    /// combat (the music in Combat or Tension), a bar at its warning level (HP 25 % or less, MK 25 % or less, SHORT 75 % or
    /// more), a bar change from an item, a power, damage, a feed or a level up. The SHORT bar that falls by itself does not
    /// show it. The map does not open in combat, an open map closes, and the HUD says "NO MAP IN COMBAT".
    /// In the training room, every dummy off. The game clock runs at 4x, so 10 s of game take 2.5 s.
    /// Batch: tools/unity.sh test playmode HudTests.
    /// </summary>
    public class HudTests
    {
        private const string MainMenu = "Main_Menu";
        private const string Room = "TrainingRoom";
        private const float Fast = 4f;

        private GameObject player;
        private Health health;
        private PsychicStats stats;
        private DrugInventory drugs;
        private PlayerHud hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            CombatState.Override = null;
            SceneManager.LoadScene(MainMenu);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MainMenu && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            player = GameObject.FindGameObjectWithTag("Player");
            health = player.GetComponentInChildren<Health>();
            stats = player.GetComponent<PsychicStats>();
            drugs = player.GetComponent<DrugInventory>();
            hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            Assert.IsNotNull(hud, "the HUD exists");
            yield return new WaitForSecondsRealtime(0.3f);
            stats.RefillAll(); // HP and every MK bar full, SHORT 0: no warning
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            CombatState.Override = null;
            MusicDirector.Hold(null);
            Time.timeScale = 1f;
            if (MapScreen.Instance != null && MapScreen.Instance.IsOpen) MapScreen.Instance.Close();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Readout_ShowsAtStart_AndHides_TenSecondsOutOfCombat()
        {
            CombatState.Override = false;
            hud.Wake();
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "the readout is on after a reason to show");
            Time.timeScale = Fast;
            yield return new WaitForSeconds(PlayerHud.HideSeconds - 1.5f);
            Assert.IsTrue(hud.ReadoutShown, $"still on before {PlayerHud.HideSeconds} s (reason {hud.ShowReason})");
            yield return new WaitForSeconds(2.5f);
            Assert.IsFalse(hud.ReadoutShown, $"it hides after {PlayerHud.HideSeconds} s with no reason (reason {hud.ShowReason})");
            yield return new WaitForSecondsRealtime(PlayerHud.FadeSeconds + 0.1f);
            Assert.AreEqual(0f, hud.ReadoutAlpha, 0.001f, "it fades out");
            Assert.IsTrue(hud.Canvas.enabled, "only the readout hides: the canvas (the charge circle, the telegraph) stays on");
        }

        [UnityTest]
        public IEnumerator Readout_Stays_WhileABarIsAtItsWarningLevel()
        {
            CombatState.Override = false;
            stats.RegenPaused = true; // SHORT holds its value
            Time.timeScale = Fast;

            health.TakeDamage(health.CurrentHealth - health.MaxHealth * 0.2f); // HP 20 %
            yield return new WaitForSeconds(PlayerHud.HideSeconds + 2f);
            Assert.IsTrue(hud.ReadoutShown, "low HP keeps it on");
            Assert.AreEqual("low_hp", hud.ShowReason);
            health.ReviveToFull();

            stats.DebugSetMk(stats.Selected, 20f); // MK 20 %
            yield return new WaitForSeconds(PlayerHud.HideSeconds + 2f);
            Assert.IsTrue(hud.ReadoutShown, "low MK keeps it on");
            Assert.AreEqual("low_mk", hud.ShowReason);
            stats.DebugSetMk(stats.Selected, 100f);

            stats.DebugSetShort(80f); // SHORT 80 %
            yield return new WaitForSeconds(PlayerHud.HideSeconds + 2f);
            Assert.IsTrue(hud.ReadoutShown, "high SHORT keeps it on");
            Assert.AreEqual("high_short", hud.ShowReason);
            stats.DebugSetShort(70f); // under the level: the drop is a change, then the 10 s run

            yield return new WaitForSeconds(PlayerHud.HideSeconds + 1f);
            Assert.IsFalse(hud.ReadoutShown, $"every bar is safe: it hides (reason {hud.ShowReason})");
        }

        [UnityTest]
        public IEnumerator Readout_ComesBack_OnAPill_APower_Damage_ALevel()
        {
            CombatState.Override = false;
            stats.RegenPaused = true;
            stats.DebugSetMk(stats.Selected, 60f);
            yield return null;

            // A recharge: a capsule fills the MK bar.
            hud.Sleep();
            yield return null;
            Assert.IsFalse(hud.ReadoutShown, "hidden");
            stats.DebugSetMk(stats.Selected, 90f);
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "an MK refill shows it");
            Assert.AreEqual("mk", hud.ShowReason);

            // An item used: one drug leaves the inventory (the second wind pill has no bar).
            drugs.DebugSet(DrugType.DFelon, 1);
            yield return null;
            hud.Sleep();
            yield return null;
            Assert.IsTrue(drugs.TryUse(DrugType.DFelon, out _), "she takes the pill");
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "a pill shows it");
            Assert.AreEqual("item", hud.ShowReason);

            // A power use: the MK bar falls and SHORT rises.
            hud.Sleep();
            yield return null;
            stats.DebugSetMk(stats.Selected, 75f);
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "a power use shows it");

            // Damage.
            hud.Sleep();
            yield return null;
            health.TakeDamage(5f);
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "damage shows it");
            Assert.AreEqual("hp", hud.ShowReason);

            // A feed: HP rises.
            hud.Sleep();
            yield return null;
            health.Heal(5f);
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "a feed shows it");

            // A power switch.
            hud.Sleep();
            yield return null;
            PsychicPowers powers = player.GetComponent<PsychicPowers>();
            powers.Select(stats.Selected == PowerKind.Blast ? PowerKind.Fire : PowerKind.Blast);
            yield return null;
            Assert.IsTrue(hud.ReadoutShown, "a power switch shows it");
            Assert.AreEqual("power", hud.ShowReason);
        }

        [UnityTest]
        public IEnumerator Readout_StaysHidden_WhileShortFallsByItself()
        {
            CombatState.Override = false;
            Assert.Greater(stats.Outfit.shortDecayPerSecond, 0f, "the bare body: SHORT falls by itself");
            stats.DebugSetShort(50f);
            yield return null;
            hud.Sleep();
            yield return null;
            float before = stats.Short;
            Time.timeScale = Fast;
            yield return new WaitForSeconds(3f);
            Assert.Less(stats.Short, before - 1f, "the bar fell");
            Assert.IsFalse(hud.ReadoutShown, $"the fall by itself does not show it (reason {hud.ShowReason})");
        }

        [UnityTest]
        public IEnumerator Readout_Shows_InCombat_AndWhenHunted_TheMusicDecides()
        {
            Assert.IsNotNull(MusicDirector.Instance, "the music director runs in the game");
            MusicDirector.Hold(MusicState.Ambient); // a hit of an earlier test can hold Combat for 8 s
            yield return null;
            hud.Sleep();
            yield return null;
            Assert.IsFalse(CombatState.Now, "Ambient is no combat");
            Assert.IsFalse(hud.ReadoutShown);

            MusicDirector.Hold(MusicState.Combat);
            yield return null;
            yield return null;
            Assert.IsTrue(CombatState.Now, "the music in Combat is combat");
            Assert.IsTrue(hud.ReadoutShown, "combat shows the readout");
            Assert.AreEqual("combat", hud.ShowReason);

            MusicDirector.Hold(MusicState.Tension);
            yield return null;
            yield return null;
            Assert.IsTrue(CombatState.Now, "the music in Tension (hunted) counts too (round 254: \"Combat or hunted\")");
            Time.timeScale = Fast;
            yield return new WaitForSeconds(PlayerHud.HideSeconds + 1f);
            Assert.IsTrue(hud.ReadoutShown, "it stays on while she is hunted");

            MusicDirector.Hold(MusicState.Ambient);
            yield return null;
            yield return null;
            Assert.IsFalse(CombatState.Now, "Ambient is no combat");
            yield return new WaitForSeconds(PlayerHud.HideSeconds + 1f);
            Assert.IsFalse(hud.ReadoutShown, "out of combat it hides again");
        }

        [UnityTest]
        public IEnumerator Map_DoesNotOpen_InCombat_AndCloses_WhenCombatStarts()
        {
            MapScreen map = MapScreen.Instance;
            Assert.IsNotNull(map, "the map runs in the game");
            int refusals0 = map.CombatRefusals;

            // Out of combat the map opens.
            MusicDirector.Hold(MusicState.Ambient);
            yield return null;
            Assert.IsTrue(map.Open(), "the map opens out of combat");
            yield return null;
            Assert.IsTrue(map.IsShowing, "it shows");

            // Combat starts: the open map closes, and the HUD says why.
            MusicDirector.Hold(MusicState.Combat);
            yield return null;
            yield return null;
            Assert.IsFalse(map.IsOpen, "the map closes when combat starts");
            Assert.AreEqual(refusals0 + 1, map.CombatRefusals);
            Assert.AreEqual(PlayerHud.NoMapInCombat, hud.NoticeShown, "the HUD says so");

            // In combat it does not open.
            Assert.IsFalse(map.Open(), "no map in combat");
            yield return null;
            Assert.IsFalse(map.IsShowing);
            Assert.AreEqual(refusals0 + 2, map.CombatRefusals);

            // Hunted counts too (the same rule as the HUD).
            MusicDirector.Hold(MusicState.Tension);
            yield return null;
            Assert.IsFalse(map.Open(), "no map while she is hunted");

            // The notice goes after its time.
            yield return new WaitForSeconds(PlayerHud.NoticeSeconds + 0.3f);
            Assert.AreEqual("", hud.NoticeShown, "the notice goes");

            // The fight ends: the map opens again.
            MusicDirector.Hold(MusicState.Ambient);
            yield return null;
            Assert.IsTrue(map.Open(), "after the fight the map opens");
            map.Close();
        }

        [UnityTest]
        public IEnumerator PowerSymbols_PlatesBehindTheWords_NoBlink()
        {
            CombatState.Override = false;
            stats.RegenPaused = true;
            PsychicPowers powers = player.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Blast);
            yield return null;
            yield return null;
            // Round 257: a square symbol for each power, in its colour; the selected one is bright.
            Assert.GreaterOrEqual(hud.PowerSymbolsShown, 3, "a symbol for each power she has");
            Assert.AreEqual(PowerKind.Blast, hud.SelectedSymbol);
            foreach (RawImage icon in hud.transform.Find("PlayerHudCanvas/Readout/Powers").GetComponentsInChildren<RawImage>())
                Assert.IsNotNull(icon.texture, $"{icon.transform.parent.name} has its symbol file");
            Assert.IsNull(hud.transform.Find("PlayerHudCanvas/Readout/Power"), "no power names in the list");
            powers.Select(PowerKind.Fire);
            yield return null;
            Assert.AreEqual(PowerKind.Fire, hud.SelectedSymbol, "the bright symbol follows the switch");

            // A plate behind the words.
            Assert.IsNotNull(hud.transform.Find("PlayerHudCanvas/Readout/Bars/HPPlate"), "the HP label has a plate");
            Assert.Greater(hud.PlatesShown, 6, "the labels and the numbers have plates");

            // No blink: the warning words and the SHORT banner stay on, frame after frame.
            health.TakeDamage(health.CurrentHealth - health.MaxHealth * 0.2f);
            stats.DebugSet(20f, 80f);
            yield return null;
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                Assert.IsTrue(hud.WarningWordsShown, "the LOW and HIGH words do not blink");
                yield return null;
            }
            health.ReviveToFull();
            stats.DebugSet(100f, 100f);
            powers.Select(PowerKind.Blast);
            yield return null;
            ShortController shortController = player.GetComponent<ShortController>();
            shortController.Begin();
            yield return null;
            Assert.IsTrue(shortController.IsActive, "the short runs");
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                StringAssert.StartsWith("SHORT", hud.ShortBannerShown, "the SHORT countdown does not blink");
                yield return null;
            }
            shortController.End(byDrug: false);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }
    }
}
#endif
