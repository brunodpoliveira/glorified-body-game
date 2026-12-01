#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The god cheat (Bruno, 2026-12-01, round 557: "i'll need some invincibility cheat for debugging"). Shift+F4 (DebugKillKey):
    /// no hit lands on her, the second wind stays unused, the status line shows GOD. Off again, damage works. F4 still kills her.
    /// </summary>
    public class GodCheatTests
    {
        private const string MainMenu = "Main_Menu";
        private const string Room = "TrainingRoom";

        private GameObject player;
        private TankController tank;
        private Health health;
        private DummyShooter shooter;
        private DebugKillKey keys;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Health.PlayerGod = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(MainMenu);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MainMenu && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            player = GameObject.FindGameObjectWithTag("Player");
            tank = player.GetComponent<TankController>();
            health = player.GetComponentInChildren<Health>();
            keys = UnityEngine.Object.FindFirstObjectByType<DebugKillKey>();
            Assert.IsNotNull(keys, "DebugKillKey sits on [GameplaySystems]");
            shooter = GameObject.Find("Dummy_A").GetComponent<DummyShooter>();
            Assert.IsNotNull(shooter, "Dummy_A shoots");
            shooter.enabled = false;
            DifficultyManager.Instance.SetPreset(150);
            player.GetComponent<PsychicStats>().SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard")); // no HP regen in the way
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Health.PlayerGod = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator God_BlocksTheShotsAndDirectDamage_OffAgainDamageWorks_AndF4StillKills()
        {
            float max = health.MaxHealth;
            health.SetHealth(max);
            health.SetSecondWindEnabled(true);
            Assert.IsTrue(health.IsSecondWindAvailable, "the second wind is ready before the test");

            // ON: the dummy's shots and a direct hit leave her HP full.
            Assert.IsTrue(keys.ToggleGod(), "Shift+F4 turns the cheat on");
            Assert.IsTrue(health.IsGod && health.IsInvulnerable, "her Health reads god and invulnerable");
            shooter.enabled = true;
            yield return WaitUntil(() => shooter.ShotsFired >= 2, 12f);
            Assert.GreaterOrEqual(shooter.ShotsFired, 2, "the dummy fired two shots at her");
            yield return new WaitForSeconds(0.8f); // the second bullet's flight
            Debug.Log($"[GodCheatTests] god on: shots={shooter.ShotsFired} hp={health.CurrentHealth:0.0}/{max:0.0}");
            Assert.AreEqual(max, health.CurrentHealth, 0.001f, "no shot took HP with the cheat on");

            health.TakeDamage(35f);
            health.TakeDamage(max * 10f);
            Debug.Log($"[GodCheatTests] god on, direct 35 and {max * 10f:0}: hp={health.CurrentHealth:0.0} dead={health.IsDead} secondWind={health.IsSecondWindAvailable}");
            Assert.AreEqual(max, health.CurrentHealth, 0.001f, "a direct hit takes no HP with the cheat on");
            Assert.IsFalse(health.IsDead, "a lethal hit does not kill her");
            Assert.IsTrue(health.IsSecondWindAvailable, "the second wind is not used");

            // OFF: the next shot and a direct hit take HP again.
            Assert.IsFalse(keys.ToggleGod(), "Shift+F4 turns the cheat off");
            Assert.IsFalse(health.IsGod, "her Health no longer reads god");
            yield return WaitUntil(() => health.CurrentHealth < max, 12f);
            float afterShot = health.CurrentHealth;
            Debug.Log($"[GodCheatTests] god off: shots={shooter.ShotsFired} hp={afterShot:0.0}/{max:0.0}");
            Assert.Less(afterShot, max, "a shot takes HP with the cheat off");
            shooter.enabled = false;
            yield return new WaitForSeconds(0.6f); // past the 1 HP rule's guard, if a shot put her there
            float before = health.CurrentHealth;
            health.TakeDamage(1f);
            Assert.Less(health.CurrentHealth, before, "a direct hit takes HP with the cheat off");

            // F4 kills her with the cheat on.
            Assert.IsTrue(keys.ToggleGod(), "on again");
            Assert.IsTrue(keys.KillHer(), "F4 kills her");
            Debug.Log($"[GodCheatTests] F4 with god on: dead={health.IsDead} hp={health.CurrentHealth:0.0}");
            Assert.IsTrue(health.IsDead, "F4 kills her with the cheat on");
        }

        [UnityTest]
        public IEnumerator God_ShowsOnTheStatusLine()
        {
            DebugStatusLine line = UnityEngine.Object.FindFirstObjectByType<DebugStatusLine>();
            Assert.IsNotNull(line, "the status line exists");
            UnityEngine.UI.Text text = line.GetComponentInChildren<UnityEngine.UI.Text>(true);
            Assert.IsNotNull(text, "the status line has its text");
            yield return null;
            Assert.IsFalse(text.text.StartsWith("GOD"), "no GOD with the cheat off");
            keys.ToggleGod();
            yield return null;
            yield return null;
            Assert.IsTrue(text.text.StartsWith("GOD"), $"GOD on the line with the cheat on: '{text.text}'");
            keys.ToggleGod();
            yield return null;
            yield return null;
            Assert.IsFalse(text.text.StartsWith("GOD"), "GOD goes with the cheat off");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
