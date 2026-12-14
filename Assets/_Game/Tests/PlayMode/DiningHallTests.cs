#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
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
    /// The Dining Hall fight after rounds 121 and 122 (DEMO_PLAN §3.4 item 4, §3.1 item 4, beat 23b): six soldiers in two
    /// sets (a shield, a grenadier, a shotgunner), the power armour out of the lodge door at three left with the squad's
    /// call and its operator's line, the shotgun's cone, the armour's sweep and long burst. Numbers PROPOSED.
    /// Batch: tools/unity.sh test playmode DiningHallTests.
    /// </summary>
    public class DiningHallTests
    {
        private const string World = "Act1"; // the act 1 level (Bruno, 2026-11-21: "make START load Act1 and retire the Demo scene")
        private const string ArmourFlag = "demo_g18_armour";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_dining_tests");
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
            yield return null;
        }

        [UnityTest]
        public IEnumerator AtThreeLeft_TheSquadCalls_AndThePowerArmourStepsOutOfTheLodgeDoor_WithItsGuns()
        {
            yield return InTheHall();
            SoldierBrain[] six = Six();
            Assert.AreEqual(6, six.Length, "six soldiers");
            HeavyArrival arrival = UnityEngine.Object.FindFirstObjectByType<HeavyArrival>();
            Assert.IsNull(Armour(), "no armour before");
            six[0].Alert("test", callOthers: true);
            for (int i = 0; i < 2; i++) six[i].GetComponent<Health>().TakeDamage(9999f);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(arrival.Arrived, "four stand: no armour yet");
            six[2].GetComponent<Health>().TakeDamage(9999f);
            // Round 603: the calls of the two first deaths play before the backup call that brings it (about 9 s).
            yield return WaitUntil(() => Armour() != null, 16f);
            SoldierBrain armour = Armour();
            Assert.IsNotNull(armour, "the power armour comes in");
            Assert.AreEqual(3, arrival.StandingAtCall, "at three left (round 122)");
            Assert.IsTrue(StoryFlags.Has(ArmourFlag));
            DummyShooter guns = armour.GetComponent<DummyShooter>();
            Assert.AreEqual(DummyShooter.Weapon.ArmourGuns, guns.WeaponKind, "the autofire archetype, no grenades and no rockets");
            Assert.AreEqual("power_armour_guns", guns.EnemyId, "its killer id: the death screen power_armour_guns");
            // Sweep item 11: the telegraph laser starts at the pod gun's laser box (its "laser" point), not at the muzzle.
            Assert.IsNotNull(guns.LaserOverride, "the pod gun's laser box");
            Assert.AreEqual("laser", guns.LaserOverride.name);
            Assert.AreEqual(guns.LaserOverride.position, guns.LaserStart, "the laser starts at the laser box");
            Assert.Greater(Vector3.Distance(guns.LaserStart, guns.Muzzle), 0.02f, "the laser box is not the muzzle");
            Debug.Log($"[DiningHallTests] the pod gun: the laser box {guns.LaserStart}, the muzzle {guns.Muzzle}, {Vector3.Distance(guns.LaserStart, guns.Muzzle):0.000} m apart");
            Vector3 door = new Vector3(50f, 0f, 12.9f); // the lodge door (DemoDining.LodgeDoor; the hall is 24 x 13 m since 2026-11-15)
            float fromDoor = Vector3.Distance(Flat(armour.transform.position), Flat(Room.Of("G18").transform.position + door));
            Assert.Less(fromDoor, 2.5f, "it steps out of the lodge door");
            CasualtyCalls calls = arrival.Calls;
            Assert.IsNotNull(calls, "the squad calls its dead (round 603)");
            bool called = calls.BackupSaidAt >= 0f && calls.Log.Any(c => c.call == 3 && six.Skip(3).Any(s => s.name == c.speaker));
            yield return WaitUntil(() => Bark.CountOf(armour.gameObject) > 0, 3f);
            Debug.Log($"[DiningHallTests] the armour: called at {arrival.StandingAtCall} standing, {fromDoor:0.0} m from the lodge door, the call heard {called}, its line '{armour.GetComponent<Bark>().Shown}'");
            Assert.IsTrue(called, "a living soldier calls for it: the backup call (round 603)");
            // A row of his own personality (barks.csv, BarkBook, 2026-11-13).
            BarkVoice voice = BarkVoice.Of(armour.gameObject);
            CollectionAssert.Contains(BarkBook.RowsFor(voice.Enemy, voice.Personality, BarkSituation.ArmourEnter).Select(r => r.line).ToList(),
                armour.GetComponent<Bark>().Shown, "its operator speaks (armour_enter, " + voice.Personality + ")");
            yield return WaitUntil(() => armour.Alerted, 3f);
            Assert.IsTrue(armour.Alerted, "it hunts her");
        }

        /// <summary>
        /// Round 603: the six die one by one. Each death gets its call by call sign (Alpha to Foxtrot) from a man still alive,
        /// in order. The third is the backup call, and the armour comes out after it. The fourth is the double call: soldier 1,
        /// soldier 2, then soldier 1 scolds Larry. The armour's operator calls the sixth.
        /// </summary>
        [UnityTest]
        public IEnumerator OneByOne_TheSquadCallsItsDeadByCallSign_TheBackupCallBringsTheArmour_DeltaGetsTheDoubleCall()
        {
            yield return InTheHall();
            SoldierBrain[] six = Six();
            string[] names = six.Select(s => s.name).ToArray();
            HeavyArrival arrival = UnityEngine.Object.FindFirstObjectByType<HeavyArrival>();
            CasualtyCalls calls = arrival.Calls;
            Assert.IsNotNull(calls, "the squad has casualty calls (Resources/Writer/G18_casualty_calls.txt)");
            Assert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, calls.Calls.Select(c => c.number).ToArray(), "six calls, one for each death");
            Assert.AreEqual(3, calls.Calls.Single(c => c.backup).number, "the third call asks for backup");
            string[] signs = { "alpha", "bravo", "charlie", "delta", "echo", "foxtrot" };
            six[0].Alert("test", callOthers: true);
            float armourAt = -1f;
            for (int i = 0; i < 6; i++)
            {
                int n = i + 1;
                Assert.IsFalse(calls.BackupSaidAt >= 0f && i < 3, "no backup call before the third death");
                if (i < 3) Assert.IsNull(Armour(), $"no armour before the third call (death {n})");
                six[i].GetComponent<Health>().TakeDamage(9999f);
                if (i == 2)
                {
                    yield return WaitUntil(() => calls.BackupSaidAt >= 0f, 8f);
                    Assert.IsFalse(StoryFlags.Has(ArmourFlag), "the armour waits BackupDelay after the backup call starts");
                    yield return WaitUntil(() => Armour() != null, 8f);
                    armourAt = Time.time;
                    Assert.IsNotNull(Armour(), "the armour comes in after the backup call");
                }
                yield return WaitUntil(() => calls.CallsDone >= n, 15f);
                Assert.AreEqual(n, calls.CallsDone, $"call {n} played");
                var said = calls.Log.Where(c => c.call == n).ToList();
                Assert.IsNotEmpty(said, $"call {n} has lines");
                StringAssert.Contains(signs[i], said[0].line.ToLowerInvariant(), $"call {n} names {signs[i]}");
                CollectionAssert.DoesNotContain(names.Take(n).ToArray(), said[0].speaker, $"a man still alive calls {signs[i]}");
                Debug.Log($"[DiningHallTests] call {n}: " + string.Join(" / ", said.Select(c => $"{c.speaker} ({c.who}): {c.line}")));
                if (i == 3)
                {
                    Assert.AreEqual(3, said.Count, "the double call: three lines");
                    Assert.AreEqual(new[] { CasualtyCalls.Soldier1, CasualtyCalls.Soldier2, CasualtyCalls.Soldier1 }, said.Select(c => c.who).ToArray());
                    Assert.AreEqual(said[0].speaker, said[2].speaker, "soldier 1 scolds");
                    Assert.AreNotEqual(said[0].speaker, said[1].speaker, "soldier 2 is another man");
                    StringAssert.Contains("delta", said[1].line.ToLowerInvariant(), "soldier 2 calls delta again");
                    StringAssert.Contains("Larry", said[2].line, "the scold names Larry");
                    Assert.Less(said[1].at - said[0].at, SubtitleSecondsOf(said[0].line), "soldier 2 calls right after him, before his line ends");
                }
                if (i == 5) Assert.AreEqual("Hall_Power_Armour", said[0].speaker, "the operator of the armour calls the last one");
            }
            Assert.AreEqual(Enumerable.Range(1, 6).ToArray(), calls.Log.Select(c => c.call).Distinct().ToArray(), "the calls in the order of the deaths");
            Assert.GreaterOrEqual(armourAt - calls.BackupSaidAt, HeavyArrival.BackupDelay - 0.3f, "the armour comes after the backup call starts");
            Assert.AreEqual(3, arrival.StandingAtCall, "at three left (round 125)");
            Debug.Log($"[DiningHallTests] the backup call at {calls.BackupSaidAt:0.00} s, the armour at {armourAt:0.00} s");
        }

        private static float SubtitleSecondsOf(string line) => Mathf.Max(1.3f, GlorifiedBody.Subtitles.SubtitleService.ReadSeconds(line));

        [UnityTest]
        public IEnumerator TheShotgun_ShowsAShortWideCone_ThenFiresItsPellets()
        {
            yield return InTheHall();
            SoldierBrain[] six = Six();
            SoldierBrain gunner = six.First(s => s.name == "Hall_Shotgun_A");
            foreach (SoldierBrain s in six.Where(s => s != gunner)) s.GetComponent<Health>().TakeDamage(9999f);
            yield return WaitUntil(() => Armour() != null, 16f); // after the queued casualty calls and the backup call (round 603)
            Armour()?.GetComponent<Health>().TakeDamage(9999f); // the armour came at three: out of this test
            DummyShooter gun = gunner.GetComponent<DummyShooter>();
            Assert.AreEqual(DummyShooter.Weapon.Shotgun, gun.WeaponKind);
            Assert.LessOrEqual(gun.Range, 6.01f, "close range only");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            // The five deaths and the armour's around him set him running or knock him down (2026-11-15, the 24 m hall: put 3.5 m in
            // front of him then, she was in his reach 0.5 s later, and he struck instead of firing). She comes when he stands still
            // and is out of his stagger (Phase.Hold).
            UnityEngine.AI.NavMeshAgent agent = gunner.GetComponent<UnityEngine.AI.NavMeshAgent>();
            float speedBefore = agent != null ? agent.velocity.magnitude : 0f;
            SoldierBrain.Phase phaseBefore = gunner.Current;
            // Round 563: also out of Move. In two failed runs he stood still for a moment in Move (0.0 m/s, about to run to his next spot),
            // she came, he ran at her to 1.3 m and struck nine times with his melee: no cone. A shotgunner who closes in and strikes is
            // the game; the test needs him at rest.
            yield return WaitUntil(() => gunner.Current != SoldierBrain.Phase.Hold && gunner.Current != SoldierBrain.Phase.Move
                                         && (agent == null || agent.velocity.magnitude < 0.2f), 15f);
            Debug.Log($"[DiningHallTests] the gunner before she comes: {speedBefore:0.0} m/s, {phaseBefore}, then {(agent != null ? agent.velocity.magnitude : 0f):0.0} m/s, {gunner.Current}");
            lucy.GetComponent<TankController>().Teleport(gunner.transform.position + new Vector3(-3.5f, 0f, 1.5f), 90f); // open floor between the column rows (the 24 m hall, 2026-11-15)
            gunner.Alert("test", callOthers: false);
            bool cone = false, line = false;
            var attacks = new System.Collections.Generic.List<string>();
            // Round 736: he fires in the hall before she comes (the five deaths alert him while she stands at the door), so the counts
            // start here. Before, RoundsFired was already 14 at this point, the wait ended in its first frame, and no telegraph was seen.
            int rounds0 = gun.RoundsFired, shots0 = gun.ShotsFired;
            if (gun.Current != DummyShooter.State.Idle) attacks.Add($"{gun.CurrentAttack} already {gun.Current} when she comes, suppressing {gun.Suppressing}");
            DummyShooter.State last = gun.Current;
            float nextNote = 0f;
            var trail = new System.Collections.Generic.List<string>();
            float t0 = Time.time;
            yield return WaitUntil(() =>
            {
                if (Time.time >= nextNote && trail.Count < 16)
                {
                    nextNote = Time.time + 0.25f;
                    string heading = agent != null && agent.hasPath ? $"dest {Flat(agent.destination - lucy.transform.position).magnitude:0.0} m from her, {agent.velocity.magnitude:0.0} m/s" : "no path";
                    trail.Add($"{Time.time - t0:0.00}s {gunner.Current} at {Flat(gunner.transform.position - lucy.transform.position).magnitude:0.0} m, spot {Flat(gunner.Spot - lucy.transform.position).magnitude:0.0} m, {heading}, reach {gun.HerInReach}");
                }
                if (gun.Current != last && gun.Current == DummyShooter.State.Aiming)
                    attacks.Add($"{gun.CurrentAttack} at {Vector3.Distance(Flat(gunner.transform.position), Flat(lucy.transform.position)):0.0} m, {gunner.Current}, suppressing {gun.Suppressing}");
                last = gun.Current;
                if (gun.Current == DummyShooter.State.Telegraph) { cone |= gun.ConeShown; line |= gun.GetComponentsInChildren<LineRenderer>().Any(l => l.name == "Laser" && l.enabled); }
                return gun.RoundsFired - rounds0 >= DummyShooter.Pellets;
            }, 25f);
            Debug.Log($"[DiningHallTests] the shotgun: cone shown {cone}, laser line shown {line}, pellets {gun.RoundsFired - rounds0} (before she came {rounds0}), attacks {gun.ShotsFired - shots0} (before {shots0}): " + string.Join("; ", attacks) + $"; her at {lucy.transform.position}, he at {gunner.transform.position}; trail: " + string.Join(" | ", trail));
            Assert.IsTrue(cone, "the telegraph is a cone");
            Assert.IsFalse(line, "no laser line for the shotgun");
            Assert.GreaterOrEqual(gun.RoundsFired - rounds0, DummyShooter.Pellets, "seven pellets in one shot");
            Assert.AreEqual(1, gun.ShotsFired - shots0, "one shot");
        }

        [UnityTest]
        public IEnumerator TheArmourGuns_TheLaserSweepsAcrossHer_ThenALongBurstFollowsTheSweep()
        {
            yield return InTheHall();
            SoldierBrain[] six = Six();
            foreach (SoldierBrain s in six) s.GetComponent<Health>().TakeDamage(9999f);
            yield return WaitUntil(() => Armour() != null, 8f); // nobody is left to make the backup call: it comes at once (round 603)
            SoldierBrain armour = Armour();
            Assert.IsNotNull(armour);
            DummyShooter gun = armour.GetComponent<DummyShooter>();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<TankController>().Teleport(Room.Of("G18").transform.position + new Vector3(38.5f, 0f, 8.5f), 90f);
            float span = 0f;
            yield return WaitUntil(() =>
            {
                if (gun.Current == DummyShooter.State.Telegraph || gun.Current == DummyShooter.State.Aiming) span = Mathf.Max(span, gun.LastSweepSpan);
                return gun.RoundsFired >= DummyShooter.SweepRounds;
            }, 30f);
            Debug.Log($"[DiningHallTests] the armour guns: sweep span {span:0.00} m, rounds {gun.RoundsFired}, attacks {gun.ShotsFired}");
            Assert.Greater(span, 1.5f, "the laser sweeps across her before the burst");
            Assert.GreaterOrEqual(gun.RoundsFired, DummyShooter.SweepRounds, "a long burst (12 rounds)");
        }

        // ── Helpers ───────────────────────────────────────────────────

        private static SoldierBrain[] Six() => GameObject.Find("Hall_Team").GetComponentsInChildren<SoldierBrain>().Where(s => s.name != "Hall_Power_Armour").ToArray();

        private static SoldierBrain Armour() => UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).FirstOrDefault(s => s.name == "Hall_Power_Armour");

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>The world, free of the frame, invulnerable, in the Dining Hall with the six spawned.</summary>
        private static IEnumerator InTheHall()
        {
            GameManager.Instance.LoadLevel(World);
            // 90 s, as Act1Tests (round 553): Act1 loads in 35 to 80 s on a busy PC, and the 30 s wait failed two tests with a null.
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 90f);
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
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
