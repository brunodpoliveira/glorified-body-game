#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The power armour's slap (Bruno, 2026-11-21, round 310: "a powerful back-hand slap that ragdolls lucy", one-liners when it
    /// lands, hints on the death screen). In the AI TEST room with only Armour_C awake. The free arm draws back across the chest in
    /// the telegraph; a slap in reach and in front hurts her (twice the strike, by the difficulty) and throws her as a ragdoll along
    /// the swing; no hit lands while she is down; she stands up and her controls come back; a fatal slap kills her with the push and
    /// the killer id power_armour_slap; the armour says a line of "slap lands" or "slap kills". It reads the
    /// writer's rows of round 311 (Bruno's picks). Batch: tools/unity.sh test playmode SlapTests.
    /// </summary>
    public class SlapTests
    {
        private GameObject lucy;
        private Health health;
        private TankController tank;
        private SoldierBrain armour;
        private EnemyGun arm;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("AiTest");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "AiTest" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            health = lucy.GetComponentInChildren<Health>();
            health.SetInvulnerable(true);
            tank = lucy.GetComponent<TankController>();
            foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (b.name != "Armour_C") b.gameObject.SetActive(false);
            armour = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).First(b => b.name == "Armour_C");
            arm = armour.GetComponent<EnemyGun>();
            BarkBook.Unload(); // the game's copy of the writer's rows (Resources/Barks), with the slap rows of round 311
            Bark.ResetVoices();
            DebugTools.RunTelemetry.OnEvent -= LogEvent;
            DebugTools.RunTelemetry.OnEvent += LogEvent;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DebugTools.RunTelemetry.OnEvent -= LogEvent;
            BarkBook.Unload();
            yield return null;
        }

        private static void LogEvent(string name, string detail)
        {
            if (name.StartsWith("slap") || name.StartsWith("player_") || name == "enemy_melee" || name == "enemy_aim")
                Debug.Log($"[SlapTests] {Time.time:0.00} event {name} {detail}");
        }

        [Test]
        public void ThePowerArmour_Slaps_WithTheSlapsNumbers_AndItsKillerId()
        {
            DummyShooter gun = armour.Gun;
            Assert.IsTrue(DummyShooter.IsArmourId(gun.EnemyId), gun.EnemyId);
            Assert.IsTrue(gun.Slaps, "every power armour kind slaps");
            Assert.AreEqual(DummyShooter.SlapKillerId, gun.MeleeKillerId);
            Assert.AreEqual(DummyShooter.SlapDamage, gun.MeleeDamage, 1e-4f);
            Assert.AreEqual(DummyShooter.SlapRange, gun.MeleeRange, 1e-4f);
            Assert.AreEqual(DummyShooter.SlapReach, gun.MeleeReach, 1e-4f);
            Assert.IsTrue(gun.CanMelee, "the armour may melee");
        }

        [UnityTest]
        public IEnumerator TheSlap_WindsUpTheFreeArm_ThrowsHer_NoHitWhileDown_SheGetsUp_AndHerControlsComeBack()
        {
            DummyShooter gun = armour.Gun;
            yield return StandInFront(1.6f);
            yield return WaitUntil(() => gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee, 10f);
            Assert.AreEqual(DummyShooter.Attack.Melee, gun.CurrentAttack, "close to her, the armour picks the slap");
            float aimStart = Time.time;

            // ARMED (Bruno, 2026-11-21: "he 'arms' the slap as he sets it up to attack"): the forearm across the chest, the hand right of
            // the left shoulder, held through the circle. Then the strike, and the hit on its contact frame.
            health.SetInvulnerable(false);
            health.SetHealth(health.MaxHealth);
            float hp = health.CurrentHealth;
            int strikes = gun.MeleeStrikes;
            Vector3 swingLeft = -armour.transform.right;
            int telegraphFrames = 0, armedFrames = 0, swingFrames = 0;
            float rightmost = float.MinValue, swingAt = -1f, maxArcBeforeHit = 0f;
            while (gun.MeleeStrikes == strikes && Time.time - aimStart < 5f)
            {
                yield return null;
                if (gun.Current == DummyShooter.State.Telegraph && gun.TelegraphProgress > 0.3f)
                {
                    telegraphFrames++;
                    if (arm.SlapArmed) { armedFrames++; rightmost = Mathf.Max(rightmost, arm.SlapHandLocal.x); }
                }
                if (gun.SlapSwinging) { swingFrames++; if (swingAt < 0f) swingAt = Time.time; }
                if (gun.MeleeStrikes == strikes) maxArcBeforeHit = Mathf.Max(maxArcBeforeHit, arm.SlapArcNow);
            }
            yield return null; // the pose of the contact frame
            float arcAfterHit = arm.SlapArcNow;
            Debug.Log($"[SlapTests] armed {armedFrames}/{telegraphFrames} frames of the circle, the hand {rightmost:0.00} m right of the left shoulder; the strike {swingFrames} frames, contact {gun.LastSlapContactDelay:0.000} s after the swing (set {DummyShooter.SlapContactSeconds:0.00}), the arc {maxArcBeforeHit:0.00} before the hit, {arcAfterHit:0.00} after");
            Assert.Greater(telegraphFrames, 3, "the circle ran");
            Assert.AreEqual(telegraphFrames, armedFrames, "the armed pose holds through the circle");
            Assert.Greater(rightmost, 0.1f, "armed: the hand is across the chest");
            Assert.Greater(swingFrames, 0, "the strike played after the circle");
            Assert.That(gun.LastSlapContactDelay, Is.InRange(DummyShooter.SlapContactSeconds - 0.001f, DummyShooter.SlapContactSeconds + 0.06f), "the hit lands on the strike's contact frame");
            Assert.Greater(arcAfterHit, 0.4f, "the hand is at her when the hit lands");
            float timeToHit = Time.time - aimStart;
            Assert.Greater(gun.MeleeStrikes, strikes, "the slap came after the telegraph");
            float expected = DifficultyManager.EnemyDamage(DummyShooter.SlapDamage);
            float dealt = hp - health.CurrentHealth;
            PlayerKnockdown down = lucy.GetComponent<PlayerKnockdown>();
            Debug.Log($"[SlapTests] the slap: {timeToHit:0.00} s from the aim, damage {dealt:0.0} (expected {expected:0.0}), HP {health.CurrentHealth:0}/{health.MaxHealth:0}, push {gun.LastSlapPush.magnitude:0.0} m/s, bones {(down != null ? down.Bones : 0)}");
            Assert.AreEqual(expected, dealt, 0.01f, "the slap's damage, by the difficulty");
            Assert.IsNotNull(down, "the knock-down on her");
            Assert.IsTrue(down.IsDown, "the slap threw her");
            Assert.AreEqual(1, gun.SlapKnockdowns);
            Assert.Greater(down.Bones, 9, "the ragdoll on her bones");
            Assert.IsTrue(health.IsDownGuarded, "the guard while she is down");
            Assert.IsFalse(tank.enabled, "the walk is off while she is down");
            AssertLine(BarkSituation.SlapLands);

            // No hit lands while she is down.
            float before = health.CurrentHealth;
            health.TakeDamage(10f);
            Assert.AreEqual(before, health.CurrentHealth, 1e-4f, "no hit lands while she is down");

            yield return WaitUntil(() => !down.IsDown, 4f);
            Assert.IsFalse(down.IsDown, "she got up");
            Vector3 thrown = Flat(lucy.transform.position - LastSlapStart);
            Debug.Log($"[SlapTests] down {down.LastDownSeconds:0.00} s, the hips thrown {down.LastThrowDistance:0.00} m, the root moved {thrown.magnitude:0.00} m, along the swing {Vector3.Dot(thrown, swingLeft):0.00} m");
            Assert.That(down.LastThrowDistance, Is.InRange(1.5f, 6f), "a throw of a few metres");
            Assert.Greater(Vector3.Dot(thrown, swingLeft), 0.5f, "she flew along the swing, to his left");
            Assert.That(down.LastDownSeconds, Is.InRange(1.3f, 2.6f), "about 1.5 s down");
            Assert.IsTrue(tank.enabled && !tank.MovementLocked, "the walk is back");
            Assert.IsTrue(lucy.GetComponent<CharacterController>().enabled, "the controller is back");
            Assert.IsTrue(lucy.GetComponent<PsychicPowers>().enabled && lucy.GetComponent<LockOnController>().enabled, "the powers and the lock are back");
            Assert.IsTrue(lucy.GetComponentInChildren<Animator>().enabled, "the animator has her body");
            Assert.AreEqual(0, lucy.GetComponentsInChildren<Rigidbody>().Length, "the ragdoll is gone from the standing body");
            Animator animator = lucy.GetComponentInChildren<Animator>();
            float headUp = animator.GetBoneTransform(HumanBodyBones.Head).position.y - lucy.transform.position.y;
            Assert.Greater(headUp, 1.3f, "she stands (the head over 1.3 m)");
            yield return new WaitForSeconds(PlayerKnockdown.GuardAfterSeconds + 0.1f);
            Assert.IsFalse(health.IsDownGuarded, "the guard ends after she stands");
            tank.Teleport(lucy.transform.position + Vector3.back * 6f, 0f); // out of his reach
            yield return null;
            Assert.IsTrue(tank.TryDodge(TankController.DodgeDirection.Back), "her controls answer: a dodge");
        }

        [UnityTest]
        public IEnumerator TheSlap_Misses_WhenSheStepsOutOfReach_InTheWindUp()
        {
            DummyShooter gun = armour.Gun;
            yield return StandInFront(1.6f);
            yield return WaitUntil(() => gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee, 10f);
            Assert.AreEqual(DummyShooter.Attack.Melee, gun.CurrentAttack);
            health.SetInvulnerable(false);
            health.SetHealth(health.MaxHealth);
            int strikes = gun.MeleeStrikes, hits = gun.MeleeHits;
            // She steps back out of the reach.
            Vector3 back = Flat(lucy.transform.position - armour.transform.position).normalized;
            tank.Teleport(armour.transform.position + back * (DummyShooter.SlapReach + 1.2f), lucy.transform.eulerAngles.y);
            yield return WaitUntil(() => gun.MeleeStrikes > strikes, 3f);
            Debug.Log($"[SlapTests] the miss: strikes {gun.MeleeStrikes - strikes}, hits {gun.MeleeHits - hits}, HP {health.CurrentHealth:0}");
            Assert.Greater(gun.MeleeStrikes, strikes, "the slap swung");
            Assert.AreEqual(hits, gun.MeleeHits, "out of reach: no hit");
            Assert.AreEqual(health.MaxHealth, health.CurrentHealth, 1e-4f);
            Assert.IsFalse(PlayerKnockdown.Down(lucy), "no throw");
        }

        [UnityTest]
        public IEnumerator AFatalSlap_KillsHer_WithThePush_AndTheKillerIdIsTheSlap()
        {
            DummyShooter gun = armour.Gun;
            yield return StandInFront(1.6f);
            yield return WaitUntil(() => gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee, 10f);
            Assert.AreEqual(DummyShooter.Attack.Melee, gun.CurrentAttack);
            health.SetSecondWindEnabled(false);
            health.SetInvulnerable(false);
            health.SetHealth(1f); // the 1 HP rule: only a hit at 1 HP kills
            int strikes = gun.MeleeStrikes;
            yield return WaitUntil(() => gun.MeleeStrikes > strikes, 3f);
            PlayerDeathFall fall = lucy.GetComponent<PlayerDeathFall>();
            Debug.Log($"[SlapTests] the fatal slap: dead {health.IsDead}, killer '{DeathMenuUI.LastKillerId}', fall {(fall != null && fall.Fallen)}, push {(fall != null ? fall.LastPush : 0f):0.0} m/s, kills {gun.SlapKills}");
            Assert.IsTrue(health.IsDead, "the slap killed her");
            Assert.AreEqual(DummyShooter.SlapKillerId, DeathMenuUI.LastKillerId, "the killer id of the slap");
            Assert.IsTrue(fall != null && fall.Fallen, "the normal death fall");
            Assert.AreEqual(gun.LastSlapPush.magnitude, fall.LastPush, 0.01f, "the fall takes the slap's push");
            Assert.AreEqual(1, gun.SlapKills);
            Assert.IsFalse(PlayerKnockdown.Down(lucy), "a death, not a knock-down");
            AssertLine(BarkSituation.SlapKills);
            var content = Resources.Load<DeathScreenContent>(DeathMenuUI.ContentResourceName);
            Assert.IsNotNull(content, "the death screen content");
            DeathScreenContent.Entry entry = content.Find(DummyShooter.SlapKillerId);
            Debug.Log($"[SlapTests] the death screen: '{entry.killerId}' hint '{entry.hint}'");
            Assert.AreEqual(DummyShooter.SlapKillerId, entry.killerId, "the slap's own death screen (run Build Death Screen Content)");
            StringAssert.Contains("arm", entry.hint, "the hint teaches the slap");
            string line = DeathMenuUI.PickLine(entry);
            Debug.Log($"[SlapTests] the death line ({DeathMenuUI.LastKillerPersonality}): '{line}', {entry.moreLines.Count} death lines");
            Assert.GreaterOrEqual(entry.moreLines.Count, 6, "the slap's death lines (round 315: run Build Death Screen Content)");
            int at = entry.moreLines.IndexOf(line);
            Assert.GreaterOrEqual(at, 0, "the screen picks one of the writer's death lines");
            Assert.AreEqual(DeathMenuUI.LastKillerPersonality, entry.linePersonalities[at], "the line of the armour's personality");
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>
        /// The Dining Hall's armour (power_armour_guns, round 275: the right hand on the pod gun's pistol grip, the left round its upright
        /// fore grip; Bruno, 2026-11-21: "Yes, test it"). In Armour_C's place, spawned as a room spawns it. The left hand leaves the fore
        /// grip when the slap is armed, the gun neither fires nor shows its laser in the slap, and the hand is back on the fore grip by
        /// the end of the recover.
        /// </summary>
        [UnityTest]
        public IEnumerator TheGunsArmour_TakesItsLeftHandOffTheForeGrip_AndPutsItBack()
        {
            var marker = new GameObject("Armour_Guns");
            marker.SetActive(false);
            marker.transform.SetPositionAndRotation(armour.transform.position, armour.transform.rotation);
            marker.AddComponent<EnemySpawn>().kind = "power_armour_guns";
            armour.gameObject.SetActive(false);
            marker.SetActive(true);
            yield return null;
            GameObject spawned = GameObject.Find("Armour_Guns");
            if (spawned == null) Assert.Ignore("no power_armour_guns prefab (InvectorEnemyFactory.BuildEnemyPrefabs)");
            armour = spawned.GetComponent<SoldierBrain>();
            arm = armour.GetComponent<EnemyGun>();
            DummyShooter gun = armour.Gun;
            Assert.AreEqual(DummyShooter.Weapon.ArmourGuns, gun.WeaponKind);
            Assert.IsTrue(gun.Slaps, "the hall's armour slaps too");
            Assert.IsNotNull(arm.ForeGrip, "the pod gun has a fore grip for the left hand");
            yield return new WaitForSeconds(0.8f);
            float rest = arm.LeftGripGap; // she is far: both hands on the gun
            Assert.That(rest, Is.InRange(0f, 0.05f), "at rest the left hand is on the fore grip");
            yield return StandInFront(1.6f);
            Vector3 rightOnGun = arm.RightHandOnGun;
            float rightDrift = 0f;
            yield return WaitUntil(() => gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee, 10f);
            Assert.AreEqual(DummyShooter.Attack.Melee, gun.CurrentAttack, "close to her, the slap");
            LineRenderer laser = armour.GetComponentsInChildren<LineRenderer>(true).FirstOrDefault(l => l.name == "Laser");
            int rounds = gun.RoundsFired, strikes = gun.MeleeStrikes, laserFrames = 0;
            float armedGap = float.MaxValue;
            while (gun.MeleeStrikes == strikes)
            {
                yield return null;
                if (arm.SlapArmed) armedGap = Mathf.Min(armedGap, arm.LeftGripGap);
                if (laser != null && laser.enabled) laserFrames++;
                rightDrift = Mathf.Max(rightDrift, Vector3.Distance(arm.Model.TransformPoint(rightOnGun), arm.Model.TransformPoint(arm.RightHandOnGun)));
                if (!gun.HoldsSlot && gun.MeleeStrikes == strikes) break;
            }
            Assert.Greater(gun.MeleeStrikes, strikes, "the slap struck");
            float swing = gun.SlapSwingStart, back = -1f;
            const float due = DummyShooter.SlapStrikeSeconds + 0.25f + 0.35f; // the strike, the hold, the recover (EnemyGun)
            while (Time.time - swing < due + 0.5f)
            {
                yield return null;
                if (laser != null && laser.enabled && Time.time - swing < due) laserFrames++;
                if (Time.time - swing < due) rightDrift = Mathf.Max(rightDrift, Vector3.Distance(arm.Model.TransformPoint(rightOnGun), arm.Model.TransformPoint(arm.RightHandOnGun)));
                if (back < 0f && arm.SlapWeight <= 0f && arm.LeftGripGap >= 0f && arm.LeftGripGap < rest + 0.03f) back = Time.time - swing;
            }
            Debug.Log($"[SlapTests] the guns armour: the left wrist {rest:0.000} m from the fore grip at rest, {armedGap:0.00} m when armed, back {back:0.00} s after the strike (due {due:0.00}), laser frames {laserFrames}, rounds in the slap {gun.RoundsFired - rounds}, the right hand {rightDrift:0.000} m off its place on the gun at most");
            Assert.Greater(armedGap, 0.2f, "armed: the left hand is off the fore grip");
            Assert.That(back, Is.InRange(0f, due + 0.15f), "the left hand is back on the fore grip by the end of the recover");
            Assert.AreEqual(0, laserFrames, "no laser in the slap");
            Assert.Less(rightDrift, 0.08f, "the gun stays in the right hand through the slap");
            Assert.AreEqual(rounds, gun.RoundsFired, "no round in the slap");
        }

        private Vector3 LastSlapStart;

        /// <summary>The armour says the writer's row of the situation for his personality (round 311, Bruno's picks).</summary>
        private void AssertLine(string situation)
        {
            BarkVoice voice = BarkVoice.Of(armour.gameObject);
            string shown = armour.GetComponent<Bark>()?.Shown ?? "";
            var rows = BarkBook.RowsFor("armour", voice.Personality, situation).Select(r => r.line).ToList();
            Debug.Log($"[SlapTests] {situation} ({voice.Enemy}/{voice.Personality}): '{shown}'");
            Assert.AreEqual("armour", voice.Enemy);
            Assert.IsNotEmpty(rows, $"the writer's rows for armour / {voice.Personality} / {situation} (run BarkBookSetup.Build)");
            CollectionAssert.Contains(rows, shown, $"the armour's '{situation}' line");
        }

        /// <summary>The armour alerted, standing; she stands the distance in front of him, facing him.</summary>
        private IEnumerator StandInFront(float distance)
        {
            armour.Alert("sight", callOthers: false);
            yield return WaitUntil(() => armour.Alerted && !armour.Gun.HoldsSlot, 10f);
            Vector3 front = Flat(armour.transform.forward).normalized;
            Vector3 at = armour.transform.position + front * distance;
            tank.Teleport(new Vector3(at.x, lucy.transform.position.y, at.z), Quaternion.LookRotation(-front).eulerAngles.y);
            LastSlapStart = Flat(lucy.transform.position);
            yield return null;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
