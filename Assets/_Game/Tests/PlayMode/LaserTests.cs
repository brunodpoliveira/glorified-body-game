#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Spectacle;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The Guard laser stream (rounds 406, 407, 408, 445, 446) in LASER TEST (LaserTestSetup.BuildLaserTest). The soldier's
    /// brain is off and his body held: only his gun runs, on his spot (as HumanShieldTests). Batch:
    /// tools/unity.sh test playmode LaserTests.
    /// </summary>
    public class LaserTests
    {
        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private GameObject lucy;
        private Health her;
        private DummyShooter gun;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_laser_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("LaserTest");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "LaserTest" && GameManager.Instance.IsPlaying, 20f);
            yield return new WaitForSeconds(0.5f);
            DifficultyManager.Instance?.SetPreset(150);
            lucy = GameObject.FindGameObjectWithTag("Player");
            her = lucy.GetComponentInChildren<Health>();
            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            UnityEngine.Object.DontDestroyOnLoad(driver.gameObject);
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            GameObject soldier = GameObject.Find("Guard_Laser");
            Assert.IsNotNull(soldier, "the laser soldier (LaserTestSetup)");
            gun = soldier.GetComponent<DummyShooter>();
            SoldierBrain brain = soldier.GetComponent<SoldierBrain>();
            brain.enabled = false;
            brain.Body?.Suspend(true);
            NavMeshAgent agent = soldier.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
            gun.RequireLineOfSight = false;
            gun.HoldFire = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            SaveSystem.Folder = null;
            DifficultyManager.Instance?.SetPreset(DifficultyManager.DefaultPreset);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheStream_AimsAsEveryGun_HitsInTheFrameItStarts_AndLastsFiveSeconds()
        {
            Assert.AreEqual(DummyShooter.Attack.Stream, DummyShooter.RangedAttackOf(DummyShooter.Weapon.Laser), "the laser fires a stream");
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Aiming, 10f);
            float aimed = Time.time;
            float hp = her.CurrentHealth;
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Firing, 6f);
            float total = Time.time - aimed;
            LaserStream stream = gun.Stream;
            Assert.IsNotNull(stream, "a stream");
            Assert.AreEqual(DifficultyManager.Instance.AttackSeconds, total, 0.12f, "the laser line and the circle take the time of every gun (DEMO_PLAN §6 item 1)");
            Assert.AreEqual(0f, stream.FirstHitDelay, "a hitscan: the first hit in the frame the stream starts");
            Assert.Less(her.CurrentHealth, hp, "she lost HP at once");
            Assert.AreEqual(LaserStream.Hit.Her, stream.LastHit);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None).Length, "no projectile");
            int frames = 0;
            while (stream.Running && frames < 2000)
            {
                if (her.CurrentHealth < 30f) her.SetHealth(her.MaxHealth);
                Assert.AreEqual(DummyShooter.State.Firing, gun.Current, "one stream, no bolts: he fires all through it");
                frames++;
                yield return null;
            }
            Assert.AreEqual(LaserStream.Seconds, stream.Elapsed, 0.1f, "5 s for every laser weapon (round 446)");
            Assert.AreEqual(5f, LaserStream.Seconds);
            Assert.GreaterOrEqual(stream.HitsOnHer, 40, "a tick each 0.1 s while she stands in it");
        }

        [UnityTest]
        public IEnumerator TheSound_PowerUpOnce_ThenTheHum_ThatFadesOutAtTheEnd()
        {
            Assert.IsTrue(GlorifiedBody.Audio.Sfx.Has(LaserStream.StartSfx), "the power-up clip (Resources/Audio/Sfx/laser_start)");
            Assert.IsTrue(GlorifiedBody.Audio.Sfx.Has(LaserStream.HumSfx), "the hum clip (Resources/Audio/Sfx/laser_stream)");
            // Bruno's T71 picks: v1b (the hum and the power-up), burn_a (every burn loop), deflect_b. No placeholder plays.
            foreach (string key in new[] { LaserStream.HumSfx, LaserStream.StartSfx, LaserStream.BurnSfx, GlorifiedBody.Audio.Sfx.BurnLoop, LaserDeflect.DeflectSfx })
            {
                AudioClip[] clips = GlorifiedBody.Audio.Sfx.Clips(key);
                Assert.Greater(clips.Length, 0, $"a clip for {key}");
                foreach (AudioClip clip in clips) StringAssert.Contains("_t71_", clip.name, $"only the T71 pick in {key}");
            }
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Firing, 12f);
            LaserStream stream = gun.Stream;
            Assert.IsNotNull(stream, "a stream");
            float began = Time.time;
            Assert.AreEqual(1, stream.StartsPlayed, "the power-up plays once when the stream starts");
            yield return new WaitForSeconds(LaserStream.HumInAt * 0.6f);
            if (her.CurrentHealth < 30f) her.SetHealth(her.MaxHealth);
            Assert.AreEqual(0f, stream.HumLevel, 0.001f, "no hum under the power-up");
            yield return new WaitForSeconds(LaserStream.HumInAt + LaserStream.HumInSeconds + 0.1f - (Time.time - began));
            Assert.IsTrue(stream.HumPlaying, "the hum after the power-up");
            Assert.AreEqual(1f, stream.HumLevel, 0.001f, "the hum at its full level");
            Assert.AreEqual(1, stream.StartsPlayed, "still one power-up");
            stream.Stop();
            float stopped = Time.time;
            yield return new WaitForSeconds(LaserStream.HumOutSeconds * 0.4f);
            Assert.IsTrue(stream.HumPlaying, "the hum fades, no hard stop");
            Assert.Less(stream.HumLevel, 1f, "the hum goes down");
            Assert.Greater(stream.HumLevel, 0f, "the hum is not off at once");
            yield return new WaitForSeconds(LaserStream.HumOutSeconds + 0.1f - (Time.time - stopped));
            Assert.IsFalse(stream.HumPlaying, "the hum is off after its fade");
        }

        [UnityTest]
        public IEnumerator TheFire_UsesTheShockwaveRadius_ThingsInsideBurn_ThingsOutsideDoNot()
        {
            gun.enabled = false;
            Assert.AreEqual(WaveSides.SideRadius, LaserFire.Radius, "the radius of the mk_warspite shockwave (Bruno, 2026-11-26: the side wave)");
            GameObject near = GameObject.Find("Crate_1"), far = GameObject.Find("Crate_3");
            far.transform.position = new Vector3(6.2f, far.transform.position.y, far.transform.position.z); // 6.2 m off the line
            Physics.SyncTransforms();
            Vector3 from = new Vector3(0f, 1.3f, 5f), to = new Vector3(0f, 1.3f, -2.5f);
            int before = LaserFire.Ignited;
            for (int i = 0; i < 12; i++)
            {
                LaserFire.Heat(from, to, 0f, 0.1f);
                yield return null;
            }
            Assert.IsTrue(ThingFire.IsBurning(near), $"the crate {Mathf.Abs(near.transform.position.x):0.0} m off the line burns");
            Assert.IsFalse(ThingFire.IsBurning(far), "the crate out of the radius does not");
            Assert.AreEqual(0f, LaserFire.HeatOf(far), "it took no heat");
            Assert.Greater(LaserFire.Ignited, before);
            Breakable table = GameObject.Find("Table_East").GetComponent<Breakable>();
            Assert.IsTrue(table == null || ThingFire.IsBurning(table.gameObject), "the wooden table in the radius burns too");
        }

        [UnityTest]
        public IEnumerator TheDome_BendsTheStream_ToTheSides_NeverBack_AndSheTakesNoHit()
        {
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            pad.Tap(InputManager.GameAction.PowerTelekinesis);
            yield return null;
            yield return null;
            stats.FillMk(PowerKind.Telekinesis);
            float mk0 = stats.Mk(PowerKind.Telekinesis);
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire < Parry.Window + 0.2f, 12f);
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Firing, 3f);
            LaserStream stream = gun.Stream;
            LaserDeflect dome = lucy.GetComponent<LaserDeflect>();
            Assert.IsNotNull(dome, "PsychicPowers gives her the deflect");
            Assert.IsTrue(dome.Up, "the dome rises in the frame the stream starts");
            Assert.AreEqual(0, stream.HitsOnHer, "the first tick met the dome, not her");
            float hp = her.CurrentHealth;
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(LaserStream.Hit.Dome, stream.LastHit);
            Assert.AreEqual(hp, her.CurrentHealth, 0.001f, "no damage while it bends");
            Vector3 toShooter = (stream.Origin - stream.EndPoint).normalized;
            Assert.Less(Vector3.Dot(stream.LastStrandOutA, toShooter), 0f, "strand A leads away from the shooter");
            Assert.Less(Vector3.Dot(stream.LastStrandOutB, toShooter), 0f, "strand B leads away from the shooter");
            Vector3 side = stream.LastStrandOutA - Vector3.Project(stream.LastStrandOutA, toShooter);
            Assert.Greater(side.magnitude, 0.5f, "it flies off to the side");
            Assert.Less(stats.Mk(PowerKind.Telekinesis), mk0 - LaserDeflect.RaiseCost + 0.01f, "the raise cost the MK of a catch");
            yield return WaitUntil(() => !stream.Running, 5f);
            Assert.Less(stream.WorstStrandToShooter, 0f, "never back to the shooter, in any frame");
            Assert.AreEqual(0, stream.StrandHitsOnShooter);
            Assert.AreEqual(0, stream.HitsOnHer, "no hit on her in the whole stream");
            Assert.Greater(dome.Slid, 0.3f, "her feet slide back");
            pad.SetHeld(InputManager.GameAction.Defend, false);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(dome.Up, "it falls at the release");
        }

        [UnityTest]
        public IEnumerator WithNoMk_OrWithoutOrzabal_TheStreamReachesHer()
        {
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            // mk_warspite selected: the defend key does not bend a stream.
            pad.Tap(InputManager.GameAction.PowerBlast);
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire < Parry.Window + 0.2f, 12f);
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Firing, 3f);
            yield return new WaitForSeconds(0.3f);
            LaserStream stream = gun.Stream;
            LaserDeflect dome = LaserDeflect.Of(lucy);
            Assert.IsFalse(dome.Up, "no dome without mk_orzabal");
            Assert.AreEqual(1, Parry.Of(lucy).Misses, "a press before the parry window is a miss, and mk_warspite has no defend action");
            Assert.Greater(stream.HitsOnHer, 0, "the stream reaches her");
            pad.SetHeld(InputManager.GameAction.Defend, false);
            yield return WaitUntil(() => !stream.Running, 6f);
            her.SetHealth(her.MaxHealth);

            // mk_orzabal with an empty bar: no dome, the HUD says why.
            pad.Tap(InputManager.GameAction.PowerTelekinesis);
            yield return null;
            yield return null;
            stats.DebugSetMk(PowerKind.Telekinesis, 0f);
            int hits = stream.HitsOnHer;
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire < Parry.Window + 0.2f, 12f);
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Firing, 3f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(dome.Up, "no MK, no dome");
            Assert.Greater(stream.HitsOnHer, hits, "the stream reaches her");
            Assert.AreEqual("no_nalcon", lucy.GetComponent<PsychicPowers>().LastResult);
            pad.SetHeld(InputManager.GameAction.Defend, false);
        }

        [UnityTest]
        public IEnumerator TheParry_ATimedPress_WithAnyPower_BendsTheWholeStream_ForNoMk()
        {
            // Bruno, 2026-12-02: a timed press is a parry with any power, for no MK; the laser refracts where it goes now.
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            pad.Tap(InputManager.GameAction.PowerBlast);
            yield return null;
            yield return null;
            float mkBlast = stats.Mk(PowerKind.Blast), mkLift = stats.Mk(PowerKind.Telekinesis);
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire <= Parry.Window - 0.05f, 12f);
            Assert.AreEqual(DummyShooter.State.Telegraph, gun.Current, "the press comes before the stream");
            pad.Tap(InputManager.GameAction.Defend); // one frame: no key is held through the stream
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Firing, 3f);
            LaserStream stream = gun.Stream;
            LaserDeflect dome = LaserDeflect.Of(lucy);
            Assert.IsTrue(dome.Up && dome.Parried, "the parried dome rises in the frame the stream starts");
            Assert.AreEqual("parry_laser", lucy.GetComponent<PsychicPowers>().LastResult);
            Assert.AreEqual(0, stream.HitsOnHer, "the first tick met the dome");
            float hp = her.CurrentHealth;
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(dome.Up, "it stays up with the key up");
            Assert.AreEqual(LaserStream.Hit.Dome, stream.LastHit);
            Assert.AreEqual(hp, her.CurrentHealth, 0.001f, "no damage while it bends");
            Vector3 toShooter = (stream.Origin - stream.EndPoint).normalized;
            Assert.Less(Vector3.Dot(stream.LastStrandOutA, toShooter), 0f, "strand A leads away from the shooter");
            Assert.Less(Vector3.Dot(stream.LastStrandOutB, toShooter), 0f, "strand B leads away from the shooter");
            yield return WaitUntil(() => !stream.Running, 5f);
            Assert.AreEqual(0, stream.HitsOnHer, "no hit on her in the whole stream");
            Assert.Less(stream.WorstStrandToShooter, 0f, "never back to the shooter, in any frame");
            Assert.AreEqual(0f, dome.Slid, 0.001f, "a parry keeps her feet: no slide");
            Assert.GreaterOrEqual(stats.Mk(PowerKind.Blast), mkBlast - 0.001f, "the parry is free");
            Assert.GreaterOrEqual(stats.Mk(PowerKind.Telekinesis), mkLift - 0.001f, "the parry is free, on every bar");
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(dome.Up, "it falls when the stream ends");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
