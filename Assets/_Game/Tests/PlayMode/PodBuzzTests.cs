#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The sound of the armour pod gun (T57, round 274 item 7: "a high electric buzz"). The buzz starts with the first round
    /// of the long burst and stops after the last round. Only the ArmourGuns weapon gets it. The sources are read, not heard:
    /// audio can be off in batch mode. EnemyGun plays no rifle shot for ArmourGuns: its shot set is null (EnemyGun.OnFired).
    /// Rockets and lobbed rounds keep their own sets. Batch: tools/unity.sh test playmode PodBuzzTests.
    /// </summary>
    public class PodBuzzTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_pod_buzz_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            DifficultyManager.Instance?.SetPreset(DifficultyManager.DefaultPreset);
            yield return null;
        }

        [Test]
        public void TheBuzzClip_IsTheRFabBurstTake_AShotOfAboutOneSecond()
        {
            AudioClip[] clips = Sfx.Clips(PodBuzz.Key);
            Debug.Log("[PodBuzzTests] pod_buzz clips: " + string.Join(", ", clips.Select(c => $"{c.name} {c.length:0.00} s {c.channels} ch")));
            Assert.AreEqual(1, clips.Length, "one clip in Resources/Audio/Sfx/pod_buzz/");
            Assert.AreEqual("pod_buzz_rfab_burst_1", clips[0].name);
            Assert.AreEqual(1, clips[0].channels, "mono");
            Assert.That(clips[0].length, Is.InRange(0.9f, 1.2f), "the burst take (1.0 s, round 299)");
            ShotEffects fx = ShotEffects.Load();
            Assert.IsFalse(fx.rifleFireClips.Contains(clips[0]), "the buzz is not one of the rifle shots");
        }

        [UnityTest]
        public IEnumerator ThePodGun_BuzzesThroughItsBurst_AndStopsAfterTheLastRound()
        {
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            Health her = player.GetComponentInChildren<Health>();
            her.SetInvulnerable(true);
            DummyShooter pod = GameObject.Find("Dummy_A").GetComponent<DummyShooter>();
            GameObject dummyB = GameObject.Find("Dummy_B");
            DummyShooter rifle = dummyB.GetComponent<DummyShooter>() ?? dummyB.AddComponent<DummyShooter>(); // the room's second dummy has no gun (DummyShooterTests adds one too)
            pod.enabled = false;
            rifle.enabled = false;
            DifficultyManager.Instance.SetPreset(150);
            player.GetComponent<TankController>().Teleport(new Vector3(0f, 1f, 0f), 0f);

            pod.WeaponKind = DummyShooter.Weapon.ArmourGuns;
            rifle.WeaponKind = DummyShooter.Weapon.Rifle;
            AudioHost.Equip(pod.GetComponent<Health>());
            AudioHost.Equip(rifle.GetComponent<Health>());
            PodBuzz buzz = pod.GetComponent<PodBuzz>();
            Assert.IsNotNull(buzz, "AudioHost.Equip gives the pod gun its buzz");
            Assert.IsNull(rifle.GetComponent<PodBuzz>(), "a rifle has no buzz");
            AudioHost.Equip(pod.GetComponent<Health>());
            Assert.AreEqual(1, pod.GetComponents<PodBuzz>().Length, "one buzz only, after a second Equip");

            yield return new WaitForSecondsRealtime(0.5f);
            int counted0 = GameAudio.PlayedCount(PodBuzz.Key);
            pod.enabled = true;
            yield return WaitUntil(() => pod.Current == DummyShooter.State.Telegraph, 6f);
            Assert.AreEqual(DummyShooter.State.Telegraph, pod.Current, "the sweep telegraph");
            Assert.IsFalse(buzz.Playing, "no buzz in the aim and the telegraph");

            yield return WaitUntil(() => pod.Current == DummyShooter.State.Firing, 5f);
            Assert.AreEqual(DummyShooter.State.Firing, pod.Current, "the long burst");
            Assert.IsTrue(buzz.Playing, "the buzz plays in the burst");
            AudioSource src = buzz.Source;
            Assert.AreEqual("pod_buzz_rfab_burst_1", src.clip.name, "the RFab buzz, not a rifle shot");
            Assert.IsFalse(src.loop, "one shot for the burst, no loop (round 299)");
            Assert.AreEqual(1f, src.spatialBlend, "a 3D sound");
            Assert.AreEqual(GameAudio.LoudMinDistance, src.minDistance, 0.001f, "the full-volume radius of a gun (8 m)");
            Assert.AreEqual(PodBuzz.BaseVolume * GameAudio.Volume(SoundChannel.Sfx), src.volume, 0.001f, "the Sfx channel volume");
            EnemyGun gun = pod.GetComponent<EnemyGun>();
            if (gun != null && gun.Muzzle != null) Assert.IsTrue(src.transform.IsChildOf(gun.Muzzle), "the buzz rides on the muzzle");

            int roundsAtStart = pod.RoundsFired;
            bool playedAll = true;
            float t0 = Time.time;
            while (pod.Current == DummyShooter.State.Firing && Time.time - t0 < 3f)
            {
                playedAll &= buzz.Playing;
                yield return null;
            }
            float burstSeconds = Time.time - t0;
            int rounds = pod.RoundsFired - roundsAtStart + 1;
            Assert.IsTrue(playedAll, "the buzz never drops inside the burst");
            yield return new WaitForSeconds(PodBuzz.Tail + PodBuzz.Fade + 0.15f);
            bool stopped = !buzz.Playing;
            Debug.Log($"[PodBuzzTests] pod burst: {rounds} rounds in {burstSeconds:0.00} s, buzz rounds {buzz.Rounds}, bursts {buzz.Bursts}, " +
                      $"pod_buzz plays {GameAudio.PlayedCount(PodBuzz.Key) - counted0}, stopped {PodBuzz.Tail + PodBuzz.Fade + 0.15f:0.00} s after: {stopped}, " +
                      $"clip {src.clip.name} {src.clip.length:0.00} s, minDistance {src.minDistance} m, volume {src.volume:0.00}");
            Assert.AreEqual(DummyShooter.SweepRounds, buzz.Rounds, "the buzz hears all 12 rounds");
            Assert.AreEqual(1, buzz.Bursts, "one buzz for one burst, not one a round");
            Assert.AreEqual(1, GameAudio.PlayedCount(PodBuzz.Key) - counted0, "one pod_buzz play");
            Assert.IsTrue(stopped, "the buzz stops after the burst");
            Assert.AreEqual(PodBuzz.BaseVolume * GameAudio.Volume(SoundChannel.Sfx), src.volume, 0.001f, "the volume is back for the next burst");
        }

        [UnityTest]
        public IEnumerator TheDiningHallArmour_HasTheBuzz_AndItPlaysInItsBurst()
        {
            GameManager.Instance.LoadLevel("Act1"); // the act 1 level (Bruno, 2026-11-21: "make START load Act1 and retire the Demo scene")
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 30f);
            yield return null;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);
            Room g18 = Room.Of("G18");
            lucy.GetComponent<TankController>().Teleport(g18.transform.position + new Vector3(36.3f, 0f, 3f), 90f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G18" && Six().Length == 6, 5f);
            Assert.AreEqual(6, Six().Length, "the six spawned");
            foreach (SoldierBrain s in Six()) s.GetComponent<Health>().TakeDamage(9999f);
            yield return WaitUntil(() => Armour() != null, 5f);
            SoldierBrain armour = Armour();
            Assert.IsNotNull(armour, "the power armour comes in");
            DummyShooter gun = armour.GetComponent<DummyShooter>();
            Assert.AreEqual(DummyShooter.Weapon.ArmourGuns, gun.WeaponKind);
            PodBuzz buzz = armour.GetComponent<PodBuzz>();
            Assert.IsNotNull(buzz, "the spawn gives the armour its buzz (EnemySpawn, AudioHost.Equip)");
            Assert.IsTrue(Six().All(s => s.GetComponent<PodBuzz>() == null), "no soldier of the squad buzzes");
            lucy.GetComponent<TankController>().Teleport(g18.transform.position + new Vector3(38.5f, 0f, 8.5f), 90f);
            bool heard = false;
            yield return WaitUntil(() =>
            {
                if (gun.Current == DummyShooter.State.Firing && buzz.Playing) heard = true;
                return gun.RoundsFired >= DummyShooter.SweepRounds;
            }, 30f);
            yield return new WaitForSeconds(PodBuzz.Tail + PodBuzz.Fade + 0.15f);
            Debug.Log($"[PodBuzzTests] the hall armour: rounds {gun.RoundsFired}, buzz rounds {buzz.Rounds}, bursts {buzz.Bursts}, heard in the burst {heard}, playing after {buzz.Playing} ({gun.Current})");
            Assert.GreaterOrEqual(gun.RoundsFired, DummyShooter.SweepRounds, "a long burst");
            Assert.IsTrue(heard, "the buzz plays in the armour's burst");
            Assert.GreaterOrEqual(buzz.Rounds, DummyShooter.SweepRounds, "the buzz hears the rounds");
            if (gun.Current != DummyShooter.State.Firing) Assert.IsFalse(buzz.Playing, "it stops after the burst");
        }

        private static SoldierBrain[] Six() => GameObject.Find("Hall_Team").GetComponentsInChildren<SoldierBrain>().Where(s => s.name != "Hall_Power_Armour").ToArray();

        private static SoldierBrain Armour() => UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).FirstOrDefault(s => s.name == "Hall_Power_Armour");

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
