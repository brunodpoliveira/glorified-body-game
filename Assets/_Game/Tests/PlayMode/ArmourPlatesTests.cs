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
    /// Round 377: the heavy armour gives HP (250, the nude 100 plus 150 of plates), its 21 welded plates fall as she loses
    /// those HP, the plate nearest the hit falls first, and at the nude HP the suit is gone and she keeps the HP she has.
    /// In the suit she does not flinch, and the slap of the power armour does not throw her (round 320).
    /// Batch: tools/unity.sh test playmode ArmourPlatesTests
    /// </summary>
    public class ArmourPlatesTests
    {
        private const string MainMenu = "Main_Menu";
        private const string Room = "TrainingRoom";
        private const string Suit = "heavy_armour";

        private GameObject player;
        private PsychicStats stats;
        private Health health;
        private float nudeMax;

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
            stats = player.GetComponent<PsychicStats>();
            health = player.GetComponent<Health>() ?? player.GetComponentInChildren<Health>();
            Assert.IsNotNull(stats, "PsychicStats");
            Assert.IsNotNull(health, "Health");
            player.GetComponent<TankController>().Teleport(new Vector3(0f, 1f, 0f), 0f);
            OutfitChange.Change(player, OutfitChange.Load("nude"));
            yield return null;
            health.SetHealth(health.MaxHealth);
            nudeMax = health.MaxHealth;
            yield return new WaitForSeconds(0.3f);
        }

        private ArmourPlates PutOnTheSuit()
        {
            OutfitProfile suit = OutfitChange.Load(Suit);
            Assert.IsNotNull(suit, "Resources/Outfits/outfit_heavy_armour (CreatePowerAssets.CreateAll)");
            OutfitChange.Change(player, suit);
            ArmourPlates armour = player.GetComponent<ArmourPlates>();
            Assert.IsNotNull(armour, "the suit starts its plates (PsychicStats.SetOutfit -> ArmourPlates.Wear)");
            Assert.IsTrue(armour.Active, "the plates are on");
            return armour;
        }

        /// <summary>A hit on her at the point, as a shot gives it: the damage first, then the hit event (EnemyProjectile).</summary>
        private void Hit(float damage, Vector3 point)
        {
            health.TakeDamage(damage);
            HitEventBus.Raise(new HitInfo
            {
                Attacker = null, Victim = player, HitPoint = point, HitNormal = (point - player.transform.position).normalized,
                DamageAmount = damage, DamageType = DamageType.EnemyProjectile, WasFatal = health.IsDead
            });
        }

        [UnityTest]
        public IEnumerator TheSuit_GivesHp_HeldByItsPlates()
        {
            ArmourPlates armour = PutOnTheSuit();
            yield return null;
            Debug.Log($"[ArmourPlatesTests] nude {nudeMax:0} HP, suit {health.CurrentHealth:0}/{health.MaxHealth:0} HP, {armour.Total} plates of {armour.PlateHp:0.00} HP, floor {armour.FloorHp:0}");
            Assert.AreEqual(nudeMax * 2.5f, health.MaxHealth, 1.5f, "the suit's HP bar: 250 against the nude 100 (round 377)");
            Assert.AreEqual(health.MaxHealth, health.CurrentHealth, 0.01f, "a fresh suit is full");
            Assert.AreEqual(21, armour.Total, "the 21 slabs of the suit are its plates");
            Assert.AreEqual(nudeMax, armour.FloorHp, 1.5f, "the floor is her HP under the suit");
            Assert.AreEqual(health.MaxHealth - armour.FloorHp, armour.PlateHp * armour.Total, 0.01f, "the plates hold the HP above the floor");
            Assert.AreEqual(LucyModel.Current(player), Suit, "she wears the suit's model");
        }

        [UnityTest]
        public IEnumerator AHit_KnocksOffThePlatesItsDamageTakes_TheNearestFirst()
        {
            ArmourPlates armour = PutOnTheSuit();
            yield return null;
            Vector3 front = player.transform.position + player.transform.forward * 0.8f + Vector3.up * 1.7f;
            float damage = armour.PlateHp * 3.5f; // three and a half plates: three fall, the fourth holds what is left of it
            Hit(damage, front);
            yield return null;
            yield return null;
            Assert.AreEqual(3, armour.Fallen, $"{damage:0.0} HP knock off 3 plates of {armour.PlateHp:0.00} HP");
            Assert.AreEqual(armour.Total - 3, armour.Remaining);
            Assert.AreEqual(3, armour.FallenPlates.Count, "three plates in the world");
            GameObject first = armour.FallenPlates[0];
            Assert.IsNotNull(first.GetComponent<Rigidbody>(), "a fallen plate is a physics body");
            Assert.IsNotNull(first.GetComponent<Collider>(), "a fallen plate has a collider");
            float startY = first.transform.position.y;
            Debug.Log($"[ArmourPlatesTests] the first plate off a hit on her front: {first.name} at {first.transform.position}");
            StringAssert.Contains("slab_", first.name, "a slab of the suit");
            Assert.Less(Vector3.Distance(first.transform.position, front), 1.0f, "the plate nearest the hit falls first (a front plate)");

            Hit(armour.PlateHp * 0.6f, front); // past the rest of the fourth plate's share
            yield return null;
            yield return null;
            Assert.AreEqual(4, armour.Fallen, "the fourth plate falls when its share is gone");

            yield return new WaitForSeconds(1.5f);
            Assert.Less(first.transform.position.y, startY - 0.3f, "the plate fell toward the floor");
            Assert.AreEqual(Suit, stats.Outfit.outfitId, "with plates left, she still wears the suit");
        }

        [UnityTest]
        public IEnumerator AtTheFloor_TheSuitIsGone_AndSheKeepsHerHp()
        {
            ArmourPlates armour = PutOnTheSuit();
            yield return null;
            float floor = armour.FloorHp;
            Hit(health.MaxHealth - floor + 10f, player.transform.position + Vector3.up * 1.2f + player.transform.forward);
            float left = health.CurrentHealth;
            yield return null;
            yield return null;
            Debug.Log($"[ArmourPlatesTests] the suit gone at {left:0} HP: outfit {stats.Outfit.outfitId}, {health.CurrentHealth:0}/{health.MaxHealth:0} HP");
            Assert.AreEqual(21, armour.FallenPlates.Count, "every plate fell");
            Assert.IsFalse(armour.Active, "no plates left");
            Assert.AreEqual("nude", stats.Outfit.outfitId, "at zero plates the suit is gone (round 355)");
            Assert.AreEqual(nudeMax, health.MaxHealth, 0.01f, "the nude HP bar again");
            Assert.AreEqual(left, health.CurrentHealth, 0.01f, "she keeps the HP she has");
            Assert.AreEqual("lucy_bare", LucyModel.Current(player), "her own model again");
            Assert.IsFalse(health.IsDead);
        }

        [UnityTest]
        public IEnumerator InTheSuit_SheDoesNotFlinch_AndTheSlapDoesNotThrowHer()
        {
            LucyAnimator anim = player.GetComponent<LucyAnimator>();
            Assert.IsNotNull(anim, "LucyAnimator");
            yield return new WaitForSeconds(0.2f);
            Vector3 chest = player.transform.position + Vector3.up * 1.2f + player.transform.forward;
            int before = anim.Hits;
            Hit(5f, chest);
            yield return null;
            bool nudeFlinches = anim.Hits > before;

            PutOnTheSuit();
            yield return new WaitForSeconds(0.6f); // the new model's Animator, and past the flinch gap
            before = anim.Hits;
            Hit(5f, chest);
            yield return null;
            Assert.AreEqual(before, anim.Hits, "no flinch in the suit (round 320)");
            Assert.IsNull(PlayerKnockdown.Begin(player, player.transform.forward * -4f + Vector3.up, chest), "the slap does not throw the suit");
            Assert.IsFalse(PlayerKnockdown.Down(player), "she stays on her feet");
            Debug.Log($"[ArmourPlatesTests] the nude flinch: {nudeFlinches} (a reference: the nude model's controller has the Hit trigger)");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
