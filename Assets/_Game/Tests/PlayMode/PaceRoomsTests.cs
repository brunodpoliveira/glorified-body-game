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
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The four rooms for the pace (Bruno, 2026-11-27, "All four rooms"): the gallery G20, the drug store W18, the loading dock G21, the dust
    /// tunnel U0. In the real level, in the puzzle mode (no enemies). Each room stands where the plan says, its doors lead where they should
    /// (a NavMesh path through each), and a still from each room. Batch: tools/unity.sh test playmode PaceRoomsTests.
    /// </summary>
    public class PaceRoomsTests
    {
        private GameObject lucy;
        private TankController tank;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_pace_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            Act1PuzzleMode.Requested = true;
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 40f);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            tank = lucy.GetComponent<TankController>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
        }

        private static Vector3 Floor(Room r) => new Vector3(r.Centre.x, r.BaseY, r.Centre.z);

        private static bool NavPath(Room a, Room b, out float length)
        {
            length = 0f;
            if (!NavMesh.SamplePosition(Floor(a), out NavMeshHit ha, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(Floor(b), out NavMeshHit hb, 2f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return true;
        }

        private static string Still(string name)
        {
            string path = System.IO.Path.Combine(BotArgs.RunDirOrData, "shots", "pace_" + name + ".png");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            bool ok = ShotRenderer.Render(Camera.main, path, 1280, 720, true);
            Debug.Log($"[PaceRoomsTests] still {name}: {path} ({ok})");
            return path;
        }

        [UnityTest]
        public IEnumerator TheFourRooms_StandWhereThePlanSays_AndTheirDoorsLeadOn()
        {
            foreach (string id in new[] { "G20", "W18", "G21", "U0", "G2", "U1" })
            {
                Room r = Room.Of(id);
                Assert.IsNotNull(r, id + " is in the level");
                Debug.Log($"[PaceRoomsTests] {id}: rect {r.rect}, base {r.BaseY:0.0}, exits {r.exits.Length}");
            }
            Assert.AreEqual(10f, Room.Of("G2").rect.x, 0.05f, "the concourse starts at x 10 (it gave its west 5 m to the gallery)");
            Assert.AreEqual(-21f, Room.Of("U1").rect.w, 0.05f, "sector C moved 5 m south");
            // The steel door U0 to U1 of the art puzzle (Act1ArtPuzzleLock, rounds 583 to 586) stays shut until the copies stand in
            // order (demo_g5_plinths, DemoPublic.PlinthsFlag): the flag opens it for the path check, and the carve follows the leaf.
            StoryFlags.Raise("demo_g5_plinths");
            for (int i = 0; i < 10; i++) yield return null;
            foreach ((string a, string b) in new[] { ("G1", "G20"), ("G20", "G2"), ("G20", "G18"), ("G18", "G21"), ("U0", "U1"), ("G20", "G13b") })
            {
                Assert.IsTrue(NavPath(Room.Of(a), Room.Of(b), out float m), $"a path from {a} to {b}");
                Debug.Log($"[PaceRoomsTests] path {a} to {b}: {m:0.0} m");
            }
            // Round 549 (the walk bot found no NavMesh path from G20 into the main entrance: the G13b glass box filled the room): the way
            // is through the south door of the gallery, about 9 m, not round by the concourse and the foyer (over 25 m).
            Assert.IsTrue(NavPath(Room.Of("G20"), Room.Of("G13b"), out float direct), "a path from the gallery into the main entrance");
            Assert.Less(direct, 14f, "the gallery to the main entrance through its own south door");
            // The drug store: the security post key, the same key as the post W13.
            LockedDoor w18 = Room.Of("W18").GetComponentsInChildren<LockedDoor>(true).FirstOrDefault() ?? Room.Of("W13").GetComponentsInChildren<LockedDoor>(true).FirstOrDefault(d => d.name.Contains("W18"));
            LockedDoor post = UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d.GetComponentInParent<Room>()?.id == "W12" && d.keyItemId == w18?.keyItemId);
            Assert.IsNotNull(w18, "a locked leaf on the drug store");
            Assert.IsNotNull(post, "the post W13 opens with the same key");
            Assert.IsFalse(w18.IsOpen, "shut at the start");
            Assert.IsFalse(NavPath(Room.Of("W13"), Room.Of("W18"), out _), "no way in while it is shut");
            w18.Open(true);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(NavPath(Room.Of("W13"), Room.Of("W18"), out _), "the way in when the key opens it");
            Assert.AreEqual(2, Room.Of("W18").GetComponentsInChildren<ItemPickup>(true).Length, "two capsules");
            Assert.AreEqual(2, Room.Of("G21").GetComponentsInChildren<ItemPickup>(true).Length, "two capsules on the dock");
            // A still in each room, from the camera the director picks for her there.
            foreach (string id in new[] { "G20", "W18", "G21", "U0" })
            {
                Room r = Room.Of(id);
                tank.Teleport(Floor(r) + Vector3.up * 0.05f, 0f);
                yield return new WaitForSeconds(1.2f);
                Still(id);
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
