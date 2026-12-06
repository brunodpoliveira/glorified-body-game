#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Systems;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The flight of the scientists from the gallery H7 in the real level (rounds 569 and 570, Act1GalleryFlight, RoomFlight): when she
    /// comes in from the landing, the unarmed scientists run through the fire door to H8, the door shuts behind them, they are gone when
    /// she is not in H8, and they do not come back. The armed three and the shield guard stay in H7 and fight. Her lever opens the door
    /// (no softlock), and a save in H8 loads with them gone. Prints "[GalleryFlightTests]" with the numbers.
    /// Batch: tools/unity.sh test playmode GalleryFlightTests
    /// </summary>
    public class GalleryFlightTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_flight_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return HoldSoftlockTests.WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
        }

        private static GameObject Her() => GameObject.FindWithTag("Player");
        private static string RoomOf(Vector3 p) { Room r = Room.At(p + Vector3.up * 0.1f); return r != null ? r.id : "-"; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheScientists_RunToH8_TheDoorShuts_TheFightStays_NoSoftlock_SaveKeepsThemGone()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake();
            RoomFlight flight = Object.FindObjectsByType<RoomFlight>(FindObjectsSortMode.None).FirstOrDefault(f => f.roomId == "H7");
            Assert.IsNotNull(flight, "H7 has its flight (Act1GalleryFlight.Patch)");
            CivilianBrain[] runners = flight.Runners().ToArray();
            Assert.That(runners.Length, Is.InRange(3, 5), "three to five unarmed scientists (round 569, PROPOSED)");
            foreach (CivilianBrain b in runners) Assert.AreEqual("H7", RoomOf(b.transform.position), b.name + " stands in H7 before she comes");
            SoldierBrain[] fighters = Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(s => RoomOf(s.transform.position) == "H7").ToArray();
            Assert.AreEqual(4, fighters.Length, "the three armed scientists and the shield guard");
            FireDoor door = flight.door;
            Assert.IsNotNull(door, "the fire door H7 to H8");
            Assert.AreEqual(FireDoor.State.Open, door.Current, "the door stands open before the flight");

            // She comes in from the landing H6 (the west end of the north wall).
            Vector3 eye = new Vector3(-3.5f, 2.5f, 28.6f), door23 = new Vector3(3.2f, 0.9f, 23.4f);
            var tank = Her().GetComponent<TankController>();
            tank.Teleport(new Vector3(-10f, 0f, 27.6f), 90f);
            yield return HoldSoftlockTests.WaitUntil(() => RoomTracker.CurrentId == "H7", 5f);
            yield return new WaitForSeconds(0.25f); // the room's draw and the cut of the camera follow her a few frames later
            Round569Stills.From(eye, new Vector3(1f, 0.9f, 26.5f), "h7_1_before"); // the room is drawn once she is in it
            Round569Stills.Game("h7_1_before_game");
            // Round 572: a close look at the consoles P113b of the row, from the floor in front of its two middle cabinets.
            Transform[] row = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Console_Row_Model")).OrderBy(t => t.position.x).ToArray();
            if (row.Length >= 2)
            {
                Vector3 mid = (row[row.Length / 2 - 1].position + row[row.Length / 2].position) * 0.5f;
                Round569Stills.From(mid + new Vector3(0.9f, 1.65f, -2.7f), mid + new Vector3(0f, 1.0f, 0f), "h7_0_consoles_close", 55f);
            }
            float t0 = Time.time;
            yield return HoldSoftlockTests.WaitUntil(() => flight.Current != RoomFlight.Phase.Waiting, 3f);
            Assert.AreEqual(runners.Length, flight.Ran, "every scientist runs");
            float[] outAt = new float[runners.Length];
            float nearest = 99f;
            bool shot = false;
            while (flight.Current != RoomFlight.Phase.Done && Time.time - t0 < 40f)
            {
                for (int i = 0; i < runners.Length; i++)
                {
                    if (!runners[i].gameObject.activeSelf) continue;
                    nearest = Mathf.Min(nearest, Vector3.Distance(runners[i].transform.position, Her().transform.position));
                    if (outAt[i] == 0f && RoomOf(runners[i].transform.position) == "H8") outAt[i] = Time.time - t0;
                }
                if (!shot && Time.time - t0 > 1.1f)
                {
                    shot = true;
                    Round569Stills.From(eye, door23, "h7_2_flight");
                    Round569Stills.Game("h7_2_flight_game");
                }
                yield return null;
            }
            float done = Time.time - t0;
            Debug.Log($"[GalleryFlightTests] {runners.Length} ran; in H8 at {string.Join(", ", outAt.Select(x => x.ToString("0.0")))} s; the flight done at {done:0.0} s; " +
                      $"{flight.Gone} gone; the door {door.Current}; the nearest a runner came to her {nearest:0.0} m");
            foreach (CivilianBrain b in runners)
            {
                var ag = b.GetComponent<UnityEngine.AI.NavMeshAgent>();
                Debug.Log($"[GalleryFlightTests] {b.name}: active {b.gameObject.activeSelf}, at {b.transform.position.x:0.00},{b.transform.position.z:0.00} ({RoomOf(b.transform.position)}), {b.Current}, " +
                          (ag != null ? $"agent on {ag.isOnNavMesh}, path {ag.pathStatus}, dest {ag.destination.x:0.0},{ag.destination.z:0.0}, vel {ag.velocity.magnitude:0.0}" : "no agent"));
            }
            if (door.Current == FireDoor.State.Open)
                foreach (Collider c in Physics.OverlapBox(door.transform.position + Vector3.up * 1.1f, new Vector3(door.width * 0.5f, 1f, 0.3f), Quaternion.LookRotation(door.outward, Vector3.up), LayerMask.GetMask("Player", "Enemy", "BodyPart"), QueryTriggerInteraction.Ignore))
                    Debug.Log($"[GalleryFlightTests] in the doorway: {c.name} ({LayerMask.LayerToName(c.gameObject.layer)}) of {(c.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null ? c.GetComponentInParent<UnityEngine.AI.NavMeshAgent>().name : c.transform.parent != null ? c.transform.parent.name : "-")} at {c.transform.position}");
            Assert.AreEqual(RoomFlight.Phase.Done, flight.Current, "the flight ends (the door shut, they are gone)");
            Assert.IsTrue(outAt.All(x => x > 0f && x < 14f), "each one is through the door in time");
            Assert.AreEqual(runners.Length, flight.Gone, "all of them went on from H8");
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "the door shut behind them");
            Assert.IsTrue(StoryFlags.Has(Act1FlightFlags.Gone), "the flag of the flight");
            Assert.IsTrue(runners.All(b => !b.gameObject.activeSelf), "none of them is in the level now");

            // The fight stays: the four are in H7, alive, and on her when she steps out into the gallery.
            tank.Teleport(new Vector3(-3f, 0f, 25.5f), 90f);
            yield return HoldSoftlockTests.WaitUntil(() => fighters.Any(s => s != null && s.Alerted), 8f);
            int inH7 = fighters.Count(s => s != null && s.isActiveAndEnabled && RoomOf(s.transform.position) == "H7" && !s.GetComponent<Health>().IsDead);
            int alerted = fighters.Count(s => s != null && s.Alerted);
            Debug.Log($"[GalleryFlightTests] the fight: {inH7} of 4 in H7, {alerted} alerted");
            Round569Stills.From(eye, door23, "h7_3_shut_fight");
            Round569Stills.Game("h7_3_shut_fight_game");
            Assert.AreEqual(4, inH7, "the armed ones stay in H7");
            Assert.Greater(alerted, 0, "the fight goes on");

            // They do not come back.
            yield return new WaitForSeconds(5f);
            Assert.IsTrue(runners.All(b => !b.gameObject.activeSelf), "no scientist comes back");

            // No softlock: her lever opens the door; H8 and its save machine are there.
            foreach (SoldierBrain s in fighters) s.GetComponent<Health>().TakeDamage(9999f);
            yield return new WaitForSeconds(1f);
            Vector3 h7Side = door.transform.position + Vector3.forward * 0.8f;
            DoorLever lever = Object.FindObjectsByType<DoorLever>(FindObjectsSortMode.None)
                .Where(l => l.door == door).OrderBy(l => Vector3.Distance(l.transform.position, h7Side)).FirstOrDefault();
            Assert.IsNotNull(lever, "a lever on the door");
            Assert.AreEqual("H7", RoomOf(new Vector3(lever.transform.position.x, 0f, 24.0f)), "a lever on her side");
            Assert.IsTrue(lever.Available, "the lever works");
            tank.Teleport(new Vector3(lever.transform.position.x, 0f, 24.0f), 180f);
            yield return null;
            lever.Confirm(Her().GetComponent<Interactor>());
            yield return HoldSoftlockTests.WaitUntil(() => door.Current == FireDoor.State.Open, 5f);
            Assert.AreEqual(FireDoor.State.Open, door.Current, "her lever opens the door");
            tank.Teleport(new Vector3(4f, 0f, 21.5f), 180f);
            yield return HoldSoftlockTests.WaitUntil(() => RoomTracker.CurrentId == "H8", 5f);
            Assert.AreEqual("H8", RoomTracker.CurrentId);
            Assert.IsTrue(runners.All(b => !b.gameObject.activeSelf), "nobody in the save room");

            // A save in H8, then the load: they stay gone, and the door she opened stays open.
            Assert.IsTrue(SaveSystem.SaveManual(1, SaveSystem.PoseSpot(Her().transform.position, 180f)), "the save");
            int applies = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(1));
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying && SaveSystem.Applies > applies, 240f);
            yield return new WaitForSeconds(1f);
            RoomFlight after = Object.FindObjectsByType<RoomFlight>(FindObjectsSortMode.None).First(f => f.roomId == "H7");
            CivilianBrain[] back = Object.FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Scientist_Flee_")).ToArray();
            Debug.Log($"[GalleryFlightTests] after the load: the flight {after.Current}, {back.Length} runners active, the door {after.door.Current}, she in {RoomTracker.CurrentId}");
            Assert.AreEqual(RoomFlight.Phase.Done, after.Current);
            Assert.AreEqual(0, back.Length, "no runner after the load");
            Assert.AreEqual(FireDoor.State.Open, after.door.Current, "the door she opened stays open");
        }
    }

    /// <summary>The flag names of the flight (the test keeps its own copy).</summary>
    internal static class Act1FlightFlags
    {
        public const string Gone = "hold_h7_fled";
    }
}
#endif
