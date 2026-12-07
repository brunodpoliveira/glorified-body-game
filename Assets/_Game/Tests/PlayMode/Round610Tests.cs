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
    /// Round 610 (Bruno, 2026-12-07): the two bathrooms off the Dining Hall (G22 gentlemen, G23 ladies), the clinic G24 off the main
    /// entrance, and the double slides from the main entrance G13b to the landing G1. In the real level, in the puzzle mode (no enemies):
    /// each room stands where the plan says, a NavMesh path goes through each new doorway, the slides open for her and shut behind her,
    /// the two marked spots are there, and a still from each room. Batch: tools/unity.sh test playmode Round610Tests.
    /// </summary>
    public class Round610Tests
    {
        private GameObject lucy;
        private TankController tank;
        private VirtualPad pad;
        private PadDriver driver;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_r610_tests");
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
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.Pad = pad;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (pad != null) GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
        }

        /// <summary>A world point on the floor of a room from its plan frame.</summary>
        private static Vector3 At(string id, float x, float z) { Room r = Room.Of(id); return new Vector3(r.transform.position.x + x, r.BaseY, r.transform.position.z + z); }

        private static bool NavPath(Vector3 a, Vector3 b, out float length)
        {
            length = 0f;
            if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1.5f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return true;
        }

        private static void Still(string name)
        {
            string path = Path.Combine(BotArgs.RunDirOrData, "shots", "r610_" + name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool ok = ShotRenderer.Render(Camera.main, path, 1280, 720, true);
            Debug.Log($"[Round610Tests] still {name}: {path} ({ok})");
        }

        [UnityTest]
        public IEnumerator TheNewRooms_StandWhereThePlanSays_AndEachDoorwayLeadsIn()
        {
            foreach ((string id, Vector4 rect) in new[] { ("G22", new Vector4(38f, 13f, 43.4f, 18.5f)), ("G23", new Vector4(43.4f, 13f, 48.8f, 18.5f)), ("G24", new Vector4(-4f, 0f, 0f, 6f)) })
            {
                Room r = Room.Of(id);
                Assert.IsNotNull(r, id + " is in the level");
                Assert.Less((r.rect - rect).magnitude, 0.05f, id + " at its plan");
                Debug.Log($"[Round610Tests] {id} {r.title}: rect {r.rect}, exits {string.Join(", ", r.exits.Select(e => e.to))}");
            }
            Assert.IsTrue(Room.Of("G22").exits.Any(e => e.to == "G18") && Room.Of("G18").exits.Any(e => e.to == "G22"), "G18 and G22 lead into each other");
            Assert.IsTrue(Room.Of("G23").exits.Any(e => e.to == "G18") && Room.Of("G18").exits.Any(e => e.to == "G23"), "G18 and G23 lead into each other");
            Assert.IsTrue(Room.Of("G24").exits.Any(e => e.to == "G13b") && Room.Of("G13b").exits.Any(e => e.to == "G24"), "G13b and G24 lead into each other");
            Assert.IsTrue(Room.Of("G1").exits.Any(e => e.to == "G13b") && Room.Of("G13b").exits.Any(e => e.to == "G1"), "G13b and G1 lead into each other (the slides)");

            // The routes, each through its own doorway (a short path: not round by another room).
            foreach ((string name, string a, float ax, float az, string b, float bx, float bz, float most) in new[]
            {
                ("the hall to the gentlemen's room", "G18", 43.5f, 10.0f, "G22", 40.8f, 15.0f, 10f),
                ("the hall to the ladies' room", "G18", 47.0f, 10.0f, "G23", 46.0f, 15.0f, 8f),
                ("the aisle to the clinic", "G13b", 8.0f, -4.0f, "G24", -1.2f, 2.0f, 16f), // round the seat rows: 13.9 m (G24 has one door)
                ("the street door to the slides and the landing", "G13b", -3.2f, -4.5f, "G1", 2.5f, 2.5f, 12f),
                ("the slides to the landing", "G13b", 3.0f, -2.0f, "G1", 3.0f, 2.0f, 5f),
            })
            {
                Assert.IsTrue(NavPath(At(a, ax, az), At(b, bx, bz), out float m), "a path: " + name);
                Debug.Log($"[Round610Tests] path {name}: {m:0.0} m");
                Assert.Less(m, most, name + " goes through its own doorway");
            }

            // The marked spots (Bruno puts the document and the resources there later).
            Transform lore = Room.Of("G23").transform.Find("[Story]/Spot_LoreDocument_G23"), res = Room.Of("G22").transform.Find("[Story]/Spot_Resources_G22");
            Assert.IsNotNull(lore, "the document spot in the ladies' room");
            Assert.IsNotNull(res, "the resources spot in the gentlemen's room");

            // The slides: shut with no one there, open for her, shut again after she goes.
            AutoSlidingDoor slides = Room.Of("G13b").GetComponentsInChildren<AutoSlidingDoor>(true).FirstOrDefault();
            Assert.IsNotNull(slides, "the slides of the main entrance");
            tank.Teleport(At("G13b", 6.5f, -6.0f) + Vector3.up * 0.05f, 0f);
            yield return new WaitForSeconds(2.5f);
            Assert.Less(slides.Openness, 0.05f, "the slides are shut with no one near");
            tank.Teleport(At("G13b", 3.0f, -1.6f) + Vector3.up * 0.05f, 0f);
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(slides.Openness, 0.95f, "the slides open for her");
            Still("G13b_slides_open");
            // She walks through the open slides into the landing (the tank controls, forward).
            Vector3 before = lucy.transform.position;
            tank.Teleport(At("G13b", 3.0f, -1.2f) + Vector3.up * 0.05f, 0f);
            yield return new WaitForSeconds(0.3f);
            float t0 = Time.time;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            while (Time.time - t0 < 3f && lucy.transform.position.z < Room.Of("G1").transform.position.z + 1.0f) yield return null;
            pad.SetHeld(InputManager.GameAction.Forward, false);
            Debug.Log($"[Round610Tests] the walk through the slides: from {before:F2} to {lucy.transform.position:F2}");
            Assert.Greater(lucy.transform.position.z, Room.Of("G1").transform.position.z + 0.5f, "she walks through the slides into the landing");
            tank.Teleport(At("G1", 2.5f, 4.2f) + Vector3.up * 0.05f, 180f);
            yield return new WaitForSeconds(3.5f);
            Assert.Less(slides.Openness, 0.05f, "the slides shut behind her");

            // A still in each new room and in the dressed entrance hall.
            foreach ((string id, float x, float z) in new[] { ("G22", 40.7f, 14.2f), ("G23", 46.1f, 14.2f), ("G24", -2.0f, 1.2f), ("G13b", 5.5f, -7.5f), ("G1", 2.5f, 2.5f) })
            {
                tank.Teleport(At(id, x, z) + Vector3.up * 0.05f, 0f);
                yield return new WaitForSeconds(1.2f);
                Still(id);
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }
    }
}
#endif
