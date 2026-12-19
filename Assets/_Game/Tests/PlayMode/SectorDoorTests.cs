#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// Round 785 in Act1.unity (Bruno: "yes, always four at the door"): at the release of sector C, four soldiers hold the four spots
    /// of G5_Sector_C_Hold. The living men of the first fireteam of G2 take their spots, and a new man takes the spot of each dead
    /// one. Nobody appears in her view. She stands at the release switch of the security office G9, as in the game: both cameras of
    /// that room draw the foyer. Each test prints its numbers ("[SectorDoorTests]").
    /// Batch: tools/unity.sh test playmode GlorifiedBody.Tests.PlayMode.SectorDoorTests.
    /// </summary>
    public class SectorDoorTests
    {
        private const string World = "Act1", WakeDone = "demo_h1_wake", Released = "sector_c_released";
        private const string SpotFlag = "act1_g5_spot_", GrenadierFlag = "act1_g5_grenadier";
        private static readonly string[] FirstTeam = { "Soldier_Pair1_A", "Soldier_Pair1_B", "Soldier_Pair2_A", "Soldier_Pair2_B" };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_sector_door_tests");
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
        public IEnumerator TwoOfTheFirstFourLive_TwoNewMenCome_AndFourHoldTheDoor()
        {
            yield return AtTheSwitch();
            DoorPost hold = Hold();
            Kill(hold, 0, 2);
            yield return Release(hold, 2);
            Assert.AreEqual(2, hold.Moved, "the two living men of the first team went to their spots");
            Assert.AreEqual(2, hold.Called, "two new men");
            AssertFourAtTheSpots(hold, newMen: 2);
            Assert.IsTrue(StoryFlags.Has(SpotFlag + "0" + DoorPost.NewGrenadier), "the first new man (spot 0) carries the grenade launcher");
            Assert.IsTrue(StoryFlags.Has(SpotFlag + "2" + DoorPost.New), "the second new man (spot 2) is the plain man of his spot");
            Assert.IsTrue(StoryFlags.Has(SpotFlag + "1" + DoorPost.Held) && StoryFlags.Has(SpotFlag + "3" + DoorPost.Held), "the living men hold spots 1 and 3");
            Debug.Log($"[SectorDoorTests] two live: moved {hold.Moved}, new {hold.Called}, waits {hold.Waits}");
        }

        [UnityTest]
        public IEnumerator TheFirstFourAreDead_FourNewMenCome_OneWithTheGrenadeLauncher_AndTheyFightWhenSheComesIn()
        {
            yield return AtTheSwitch();
            DoorPost hold = Hold();
            Kill(hold, 0, 1, 2, 3);
            TriggerSpawn radio = Room.Of("G2").transform.Find("[Story]/G2_Reinforcements_Radio").GetComponent<TriggerSpawn>();
            Assert.AreEqual(0, radio.RadioCount, "no CONTROL repeat before the new men");
            yield return Release(hold, 4);
            Assert.AreEqual(0, hold.Moved);
            Assert.AreEqual(4, hold.Called, "four new men");
            SoldierBrain[] four = AssertFourAtTheSpots(hold, newMen: 4);
            Assert.IsTrue(four.All(b => !b.Alerted), "they hold the post: none hunts her");
            yield return WaitUntil(() => radio.RadioCount > 0, 3f);
            Assert.AreEqual(1, radio.RadioCount, "the CONTROL repeat of round 735 plays when the new men stand at the door");

            // She walks into the foyer: the post fights.
            Room g5 = Room.Of("G5");
            Her().GetComponent<TankController>().Teleport(hold.spots[0] + new Vector3(0f, 0.05f, 3.5f), 180f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G5", 3f);
            yield return WaitUntil(() => four.Any(b => b.Alerted), 10f);
            Assert.IsTrue(four.Any(b => b.Alerted), "a man of the post fights when she is in the foyer");
            Assert.IsTrue(four.All(b => g5.Contains(b.transform.position)), "and every one is in the foyer");
            Debug.Log($"[SectorDoorTests] four dead: new {hold.Called}, the radio {radio.RadioCount}, alerted {four.Count(b => b.Alerted)}");
        }

        [UnityTest]
        public IEnumerator AllFourLive_NoNewManComes_AndTheHuntFromG2IsGone()
        {
            yield return AtTheSwitch();
            DoorPost hold = Hold();
            Room g2 = Room.Of("G2");
            Assert.IsNull(g2.transform.Find("[Story]/Team_Reinforcement"), "no TeamReinforcement in this level (round 785)");
            Assert.IsNull(g2.transform.Find("[Figures]/Group_Reinforcements"), "no reinforcement group in G2");
            yield return Release(hold, 0);
            Assert.AreEqual(4, hold.Moved, "the four of the first team went to their spots");
            Assert.AreEqual(0, hold.Called, "no new man");
            AssertFourAtTheSpots(hold, newMen: 0);
            Assert.IsFalse(StoryFlags.Has(GrenadierFlag), "no grenade launcher: no new man came");
            Assert.IsFalse(StoryFlags.Has("demo_g5_reinforced"), "the flag of the old hunt never goes up");
            Debug.Log($"[SectorDoorTests] all live: moved {hold.Moved}, new {hold.Called}, waits {hold.Waits}");
        }

        [UnityTest]
        public IEnumerator NobodyComesWhileSheIsInTheFoyer_TheyComeWhenSheLeaves()
        {
            yield return AtTheSwitch();
            DoorPost hold = Hold();
            Kill(hold, 0, 1, 2, 3);
            Vector3 atTheSwitch = Her().transform.position;
            Room g5 = Room.Of("G5");
            Her().GetComponent<TankController>().Teleport(new Vector3(g5.Centre.x, g5.BaseY + 0.05f, g5.Centre.z + 4f), 180f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G5", 3f);
            StoryFlags.Raise(Released);
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(0, NewMen().Length, "no man appears while she is in the foyer");
            Assert.AreEqual(0, hold.Called);
            Assert.Greater(hold.Waits, 0, "the post waits");
            Her().GetComponent<TankController>().Teleport(atTheSwitch, 270f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G9", 3f);
            yield return Watch(hold, 4);
            Assert.AreEqual(4, hold.Called, "four new men when she is out of the foyer");
            AssertFourAtTheSpots(hold, newMen: 4);
            Debug.Log($"[SectorDoorTests] in the foyer: waits {hold.Waits}, then new {hold.Called}");
        }

        // ── Helpers ─────────────────────────────────────────────────

        private static GameObject Her() => GameObject.FindGameObjectWithTag("Player");
        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private static DoorPost Hold()
        {
            DoorPost hold = UnityEngine.Object.FindObjectsByType<DoorPost>(FindObjectsSortMode.None).FirstOrDefault(d => d.name == "G5_Sector_C_Hold");
            Assert.IsNotNull(hold, "the post of the sector C door");
            Assert.AreEqual(4, hold.spots.Length, "four spots");
            Assert.AreEqual("G5", hold.post.id);
            Assert.IsTrue(hold.spots.All(s => hold.post.Contains(s)), "the spots are in the foyer");
            CollectionAssert.AreEqual(FirstTeam, hold.names);
            Assert.AreEqual(0, NewMen().Length, "no new man before the release");
            return hold;
        }

        /// <summary>The living new men (a marker that still waits under its gate is not one).</summary>
        private static SoldierBrain[] NewMen()
        {
            Transform men = Room.Of("G5").transform.Find("[Figures]/G5_Door_Men");
            Assert.IsNotNull(men, "the group of the new men");
            return men.GetComponentsInChildren<SoldierBrain>();
        }

        private static void Kill(DoorPost hold, params int[] spots)
        {
            foreach (int i in spots)
            {
                Transform t = hold.figures.Find(hold.names[i]);
                Assert.IsNotNull(t, hold.names[i]);
                t.GetComponent<Health>().Kill();
            }
        }

        /// <summary>She stands at the release switch of G9, free, with the first team alive in G2.</summary>
        private static IEnumerator AtTheSwitch()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has(WakeDone) && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);
            Assert.IsTrue(StoryFlags.Has(WakeDone), "free");
            Room g2 = Room.Of("G2"), g9 = Room.Of("G9");
            yield return WaitUntil(() => FirstTeam.All(n => g2.transform.Find("[Figures]/" + n) != null && g2.transform.Find("[Figures]/" + n).GetComponent<Health>() != null), 10f);
            // The armed men of the foyer itself are not the subject: they are dead, as in the game at this beat.
            foreach (SoldierBrain own in Room.Of("G5").GetComponentsInChildren<SoldierBrain>()) own.GetComponent<Health>().Kill();
            FlagSwitch release = UnityEngine.Object.FindObjectsByType<FlagSwitch>(FindObjectsSortMode.None).FirstOrDefault(s => s.name == "Release_Switch");
            Assert.IsNotNull(release, "the release switch of G9");
            Vector3 at = release.transform.position;
            at += (new Vector3(g9.Centre.x, at.y, g9.Centre.z) - at).normalized * 0.9f; // a step from the switch, into the room
            at.y = g9.BaseY + 0.05f;
            Her().GetComponent<TankController>().Teleport(at, 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G9", 3f);
            Assert.AreEqual("G9", RoomTracker.CurrentId, "she is in the security office");
            yield return new WaitForSeconds(0.5f); // the camera of her place
            Assert.IsTrue(RoomTracker.IsDrawn(Room.Of("G5")), "the camera of the security office draws the foyer: the room rule alone lets nobody come");
        }

        private static IEnumerator Release(DoorPost hold, int newMen)
        {
            Assert.IsFalse(StoryFlags.Has(Released));
            StoryFlags.Raise(Released);
            yield return Watch(hold, newMen);
        }

        /// <summary>Until the post is full: at the frame a new man appears, she is not in the foyer and the game camera has no line to him.</summary>
        private static IEnumerator Watch(DoorPost hold, int newMen)
        {
            var known = new HashSet<SoldierBrain>(NewMen());
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 15f && !(hold.Done && NewMen().Length >= newMen))
            {
                foreach (SoldierBrain man in NewMen())
                {
                    if (!known.Add(man)) continue;
                    Assert.AreNotEqual("G5", RoomTracker.CurrentId, $"{man.name} appears while she is in the foyer");
                    Assert.IsFalse(DoorPost.InView(Camera.main, man.transform.position), $"{man.name} appears in her view (camera {Camera.main.name})");
                }
                yield return null;
            }
            Assert.IsTrue(hold.Done, $"the post is full within 15 s (moved {hold.Moved}, new {hold.Called}, waits {hold.Waits})");
        }

        /// <summary>Exactly one living soldier at each spot, the count of new men, one grenade launcher when a new man came, every one on the leash of the foyer.</summary>
        private static SoldierBrain[] AssertFourAtTheSpots(DoorPost hold, int newMen)
        {
            SoldierBrain[] fresh = NewMen();
            Assert.AreEqual(newMen, fresh.Length, "the count of the new men");
            SoldierBrain[] first = hold.names.Select(n => hold.figures.Find(n).GetComponent<SoldierBrain>()).Where(b => !b.GetComponent<Health>().IsDead).ToArray();
            SoldierBrain[] all = first.Concat(fresh).ToArray();
            Assert.AreEqual(4, all.Length, "always four at the door");
            for (int i = 0; i < hold.spots.Length; i++)
            {
                SoldierBrain[] here = all.Where(b => Flat(b.transform.position, hold.spots[i]) < 0.9f).ToArray();
                Assert.AreEqual(1, here.Length, $"one living soldier at spot {i} ({string.Join(", ", all.Select(b => $"{b.name} {Flat(b.transform.position, hold.spots[i]):0.0} m"))})");
            }
            foreach (SoldierBrain b in all)
            {
                Assert.IsFalse(b.GetComponent<Health>().IsDead, b.name);
                Assert.IsTrue(b.Leashed, b.name + " holds a post");
                Assert.AreEqual("G5", b.LeashRoom.id, b.name + " holds the foyer");
            }
            int launchers = fresh.Count(b => b.GetComponentInChildren<DummyShooter>().EnemyId == "soldier_grenades");
            Assert.AreEqual(newMen > 0 ? 1 : 0, launchers, "one grenade launcher when one new man or more came");
            Assert.IsTrue(fresh.All(b => b.name.StartsWith("G5_Door_")), "the new men have no names of their own");
            return all;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
