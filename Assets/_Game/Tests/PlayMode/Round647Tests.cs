#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Audio;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using TMPro;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Rounds 647 and 656 in Act1.unity (Act1Round647): the whiteboard L4 with the transfer time, the mother's dry bay in the car park X1,
    /// and the empty chair of G9. Each test prints its numbers ("[Round647Tests]"). Round 752 cut the tableau of the wake and moved
    /// Stevens' speech to H3: those tests are in Round752Tests.
    /// Batch: tools/unity.sh test playmode GlorifiedBody.Tests.PlayMode.Round647Tests.
    /// </summary>
    public class Round647Tests
    {
        private const string World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_round647_tests");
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
        public IEnumerator TheBoard_TheBay_TheChair_AsBuilt()
        {
            yield return LoadWorld();
            yield return WaitUntil(() => { if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip(); UprightRestraint.FreeAll(); return StoryFlags.Has("demo_h1_wake"); }, 20f);

            // L4: the transfer time, on the item and on the board.
            ItemDefinition l4 = ItemDefinition.Find("l4_whiteboard");
            Assert.IsNotNull(l4);
            StringAssert.Contains("SCHEDULED, 31 DEC, 06:00.", l4.logText, "round 647: the transfer time");
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(l4.logText, "[a-z]"), "no note of the writer on the board");
            GameObject board = GameObject.Find("Look_L4_Words");
            Assert.IsNotNull(board, "the board of W11");
            string onBoard = string.Join(" ", board.GetComponentsInChildren<TextMeshPro>(true).Select(t => t.text));
            StringAssert.Contains("SCHEDULED, 31 DEC, 06:00.", onBoard);
            StringAssert.Contains("NOT YET NAMED", onBoard, "the column is whole");

            // X1: the bay, its sign, the dry patch, and the way to the Corvo (to where she stands at its door, as DemoTests).
            Room x1 = Room.Of("X1");
            GameObject bay = GameObject.Find("Family_Bay");
            Assert.IsNotNull(bay, "the mother's bay");
            Assert.IsTrue(x1.Contains(bay.transform.position, 0.1f), "in X1");
            string sign = string.Join(" ", bay.GetComponentsInParent<Transform>(true)[0].root.GetComponentsInChildren<SignWords>(true).Where(s => s.name == "Sign_Family_Bay").Select(s => s.words));
            StringAssert.Contains("FAMILY OBSERVATION", sign);
            StringAssert.Contains("DE HOMEM-CRISTO", sign);
            Transform dry = bay.transform.Find("Bay_Dry");
            Assert.IsNotNull(dry, "the dry asphalt");
            Assert.IsTrue(bay.GetComponentsInChildren<Collider>(true).All(c => !c.enabled || c.isTrigger), "no collider of the bay on the walk");
            Bounds bb = new Bounds(dry.GetComponent<Renderer>().bounds.center, dry.GetComponent<Renderer>().bounds.size);
            Vector3 entry = GameObject.Find("Entry_X1") != null ? GameObject.Find("Entry_X1").transform.position : x1.Centre;
            GameObject corvo = GameObject.Find("Car_Door");
            Assert.IsNotNull(corvo, "the Corvo's door");
            var path = new NavMeshPath();
            bool found = NavMesh.SamplePosition(entry, out NavMeshHit a, 1.5f, NavMesh.AllAreas) & NavMesh.SamplePosition(new Vector3(corvo.transform.position.x - 0.8f, entry.y, corvo.transform.position.z), out NavMeshHit b, 1.2f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
            Debug.Log($"[Round647Tests] X1: the bay at {bay.transform.position:F2}, dry {bb.size.x:0.00} x {bb.size.z:0.00} m, sign '{sign}', the way to the Corvo {path.status} {Length(path):0.0} m");
            Assert.IsTrue(found && path.status == NavMeshPathStatus.PathComplete, "the way to the Corvo is open");
            foreach (Renderer r in GameObject.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.name.Contains("Car") && x1.Contains(r.bounds.center, 0f) && !r.transform.IsChildOf(bay.transform))
                    Assert.IsFalse(Overlap2D(r.bounds, bb, 0.15f), $"the bay is empty: {r.name} stands in it");

            // G9: the empty chair, the microphone, the half sandwich, the cell on a monitor.
            Room g9 = Room.Of("G9");
            GameObject mic = GameObject.Find("Desk_Mic");
            GameObject sandwich = GameObject.Find("Half_Sandwich");
            Assert.IsNotNull(mic, "the desk microphone");
            Assert.IsNotNull(sandwich, "the half sandwich");
            Assert.IsTrue(g9.Contains(mic.transform.position, 0.1f) && g9.Contains(sandwich.transform.position, 0.1f), "both in G9");
            Transform head = mic.transform.Find("Mic_Head");
            Transform chair = g9.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Security_Chair"));
            Assert.IsNotNull(head); Assert.IsNotNull(chair);
            Vector3 aim = head.up, toChair = (chair.position + Vector3.up * 1.1f - head.position).normalized;
            float angle = Vector3.Angle(Flat(aim), Flat(toChair));
            bool nobody = !GameObject.FindObjectsByType<Health>(FindObjectsSortMode.None).Any(h => !h.CompareTag("Player") && Vector3.Distance(Flat(h.transform.position), Flat(chair.position)) < 0.8f);
            Renderer feed = g9.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.sharedMaterial != null && r.sharedMaterial.name == "M_G9_cell_feed");
            Debug.Log($"[Round647Tests] G9: the mic head {Vector3.Distance(head.position, chair.position):0.00} m from the chair, aimed {angle:0} degrees off it; nobody in the chair {nobody}; the cell feed on {(feed != null ? feed.name : "none")}");
            Assert.Less(angle, 35f, "the microphone still bends toward the chair");
            Assert.IsTrue(nobody, "the chair is empty");
            Assert.IsNotNull(feed, "one monitor shows the empty cell");
            Assert.AreEqual("T_G9_cell_feed", feed.sharedMaterial.GetTexture("_BaseMap")?.name);
        }

        private static float Length(NavMeshPath p)
        {
            float d = 0f;
            for (int i = 1; i < p.corners.Length; i++) d += Vector3.Distance(p.corners[i - 1], p.corners[i]);
            return d;
        }

        private static bool Overlap2D(Bounds a, Bounds b, float margin) =>
            a.min.x < b.max.x - margin && a.max.x > b.min.x + margin && a.min.z < b.max.z - margin && a.max.z > b.min.z + margin;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
