#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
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
    /// The guard of round 557 (Bruno, 2026-12-01: "the animations after they fire make the soldiers twist and turn around themselves").
    /// Act 1, the god cheat on, Lucy in G2 (the fireteam) and in G18 (the Dining Hall squad), the game clock fixed at 30 fps (the
    /// vendor turn was worst at a low frame rate). SpinMeter measures each soldier each frame; in the second after each of his shots:
    /// no yaw rate over SpinMeter.RateLimit, no turn over GuardTurn in half a second, no chest twist over SpinMeter.TwistLimit, fewer
    /// than SpinMeter.FlipLimit reversals in a second. Before the fix (the spin bot, 159 shots): 51 shots had a fault in the next
    /// second, up to 2,929 deg/s, 137 degrees of chest twist and 12 reversals in a second.
    /// Batch: tools/unity.sh test playmode SoldierSpinTests.
    /// </summary>
    public class SoldierSpinTests
    {
        /// <summary>A combat about-face (InvectorEnemyBody.MaxTurnRate 300 deg/s) turns about 130 degrees in 0.5 s; the old snap turned 180 in 0.1 s.</summary>
        public const float GuardTurn = 160f;
        private const float AfterShot = 1f;
        private const float Seconds = 25f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Health.PlayerGod = false;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_spin_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureFramerate = 0;
            Health.PlayerGod = false;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AfterAShot_NoSoldierSpins_InG2AndG18()
        {
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 60f);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 30f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Health.PlayerGod = true;
            TankController tank = lucy.GetComponent<TankController>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            var host = new GameObject("[SpinGuard]");
            SpinMeter meter = SpinMeter.Attach(host, false);
            meter.AfterShotWindow = AfterShot;
            Time.captureFramerate = 30;
            int shots = 0;
            string report = "";
            foreach ((string id, Vector3 at) in new[] { ("G2", new Vector3(16f, 0f, 1f)), ("G18", new Vector3(36.3f, 0f, 3f)) })
            {
                Room room = Room.Of(id);
                Assert.IsNotNull(room, id);
                Vector3 start = room.transform.position + at;
                tank.Teleport(start, 90f);
                yield return WaitUntil(() => RoomTracker.CurrentId == id, 5f);
                meter.Clear();
                foreach (SoldierBrain b in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => !b.Body.IsDead && Room.At(b.transform.position) == room))
                {
                    meter.Add(b);
                    if (!b.Alerted) b.Alert("spin guard", callOthers: true);
                }
                Assert.Greater(meter.watches.Count, 0, $"soldiers in {id}");
                int[] before = meter.watches.Select(w => w.brain.Gun != null ? w.brain.Gun.ShotsFired : 0).ToArray();
                float t0 = Time.time;
                // She stands at a second spot half way, so they move and turn.
                Vector3 second = NavMesh.SamplePosition(start + new Vector3(-3f, 0f, 1.5f), out NavMeshHit hit, 1f, NavMesh.AllAreas) ? hit.position : start;
                bool moved = false;
                while (Time.time - t0 < Seconds)
                {
                    stats.AddShort(-PsychicStats.MaxShort);
                    if (!moved && Time.time - t0 > Seconds * 0.5f) { tank.Teleport(second, 150f); moved = true; }
                    yield return null;
                }
                int roomShots = meter.watches.Select((w, i) => (w.brain.Gun != null ? w.brain.Gun.ShotsFired : 0) - before[i]).Sum();
                shots += roomShots;
                report += $"{id} ({roomShots} shots): {meter.Summary()}";
                foreach (SpinMeter.Watch w in meter.watches)
                {
                    Assert.LessOrEqual(w.maxRate, SpinMeter.RateLimit, $"{id} {w.name}: the yaw rate after a shot");
                    Assert.LessOrEqual(w.maxTurn, GuardTurn, $"{id} {w.name}: the turn in {SpinMeter.TurnWindow} s after a shot");
                    Assert.LessOrEqual(w.maxTwist, SpinMeter.TwistLimit, $"{id} {w.name}: the chest twist after a shot");
                    Assert.Less(w.maxFlips, SpinMeter.FlipLimit, $"{id} {w.name}: the reversals in a second after a shot");
                }
            }
            Debug.Log($"[SoldierSpinTests] {shots} shots; the second after each: {report}");
            Assert.GreaterOrEqual(shots, 10, "they fired: the guard has shots to measure");
            UnityEngine.Object.Destroy(host);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
