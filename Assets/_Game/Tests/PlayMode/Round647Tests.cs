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
    /// Rounds 647, 648 and 656 in Act1.unity (Act1Round647): the wake in the new order (the tableau of the Theater through the clear walls,
    /// then the pull, then the frame alarm and Stevens' speech, take C, as subtitles with no voice), the whiteboard L4 with the transfer
    /// time, the mother's dry bay in the car park X1, and the empty chair of G9. Each test prints its numbers ("[Round647Tests]").
    /// Batch: tools/unity.sh test playmode GlorifiedBody.Tests.PlayMode.Round647Tests.
    /// </summary>
    public class Round647Tests
    {
        private const string World = "Act1";
        private const string Tableau = "hold_h1_tableau", Free = "hold_free", StevensDone = "demo_h1_stevens", Forced = "hold_free_forced";
        private const string TakeC = "../../glorified/dialogue/takes/cutscene_01_the_wake/202612082320_take_2.md";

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
        public IEnumerator TheWake_TheTableauFirst_ThenThePull_ThenTheAlarmAndStevens_TakeC_AsSubtitlesWithNoVoice()
        {
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 10f);
            Assert.AreEqual("01_the_wake", CutscenePlayer.Current, "the opening is cutscene 01");
            CutsceneAsset opening = Resources.Load<CutsceneAsset>("Cutscenes/cutscene_01_the_wake");
            Assert.IsTrue(opening.shots.All(s => string.IsNullOrEmpty(s.text)), "round 647: cutscene 01 has no line of his (it ends on S8, no voice)");
            CutscenePlayer.Skip();
            UprightRestraint frame = UnityEngine.Object.FindFirstObjectByType<UprightRestraint>();
            yield return WaitUntil(() => frame.Holding, 10f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Interactor hand = lucy.GetComponent<Interactor>();
            TankController tank = lucy.GetComponent<TankController>();

            // (a) The tableau: the nurse figure walks in the Theater, seen from the camera of the tableau; the pull waits.
            WakeTableau tableau = WakeTableau.Instance;
            Assert.IsNotNull(tableau, "the tableau is in the cell");
            yield return WaitUntil(() => tableau.Figure != null, 5f);
            Assert.IsNotNull(tableau.Figure, "the nurse of the tableau");
            Assert.IsFalse(frame.Ready, "the pull waits for the tableau");
            Assert.AreNotSame(frame, hand.FindFocus(), "no Interact prompt on the frame during the tableau");
            Assert.AreEqual("Cam_H1_tableau", FixedCameraDirector.Instance.CurrentName, "the view of the tableau");
            Room h4 = Room.Of("H4");
            Camera cam = Camera.main;
            int seen = 0, frames = 0;
            float nearest = float.MaxValue;
            Vector3 table = GameObject.Find("Tableau_Tray") != null ? GameObject.Find("Tableau_Tray").transform.position : h4.Centre;
            var boothNurse = GameObject.FindObjectsByType<GlorifiedBody.Enemy.CivilianBrain>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Nurse_Booth");
            Assert.IsNotNull(boothNurse, "the booth nurse of round 633");
            Vector3 boothAt = boothNurse.transform.position;
            bool boothHidden = boothNurse.GetComponentsInChildren<Renderer>().All(r => r.forceRenderingOff);
            float t0 = Time.realtimeSinceStartup, clipMax = 0f;
            while (!StoryFlags.Has(Tableau) && Time.realtimeSinceStartup - t0 < 60f)
            {
                if (tableau.clipboard != null)
                    foreach (Renderer r in tableau.clipboard.GetComponentsInChildren<Renderer>()) clipMax = Mathf.Max(clipMax, r.bounds.size.magnitude);
                if (tableau.Figure != null)
                {
                    frames++;
                    Vector3 v = cam.WorldToViewportPoint(tableau.Figure.transform.position + Vector3.up * 1.2f);
                    if (v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f && h4.Contains(tableau.Figure.transform.position, 0.2f)) seen++;
                    nearest = Mathf.Min(nearest, Vector3.Distance(Flat(tableau.Figure.transform.position), Flat(table)));
                }
                yield return null;
            }
            float tableauSeconds = Time.realtimeSinceStartup - t0;
            Debug.Log($"[Round647Tests] the tableau: {tableauSeconds:0.0} s, acts {string.Join(",", tableau.Done)}, the figure in the frame and in H4 {seen} of {frames} frames, nearest the tray {nearest:0.00} m, the booth nurse hidden {boothHidden}");
            Debug.Log($"[Round647Tests] the clipboard: at most {clipMax:0.00} m across, in her hand and on the table");
            Assert.IsTrue(StoryFlags.Has(Tableau), "the tableau ends");
            Assert.Less(clipMax, 0.7f, "the clipboard keeps its size in her hand (no wall over the view)");
            CollectionAssert.IsSubsetOf(new[] { "door_open", "tray", "arm0", "arm1", "clipboard", "door_close" }, tableau.Done, "she lays out the tray, sets the arms, checks the clipboard, goes back");
            Assert.Greater(seen, frames / 2, "the nurse is in the frame of the view and in the Theater for most of it");
            Assert.Less(nearest, 1.2f, "she works at the tray");
            Assert.IsTrue(boothHidden, "the booth nurse is hidden while the figure walks");
            Assert.IsNull(tableau.Figure, "the figure is gone at the end");
            Assert.IsTrue(boothNurse.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff), "the booth nurse shows again");
            Assert.Less(Vector3.Distance(boothAt, boothNurse.transform.position), 0.05f, "the booth nurse never moved (rounds 633 to 640)");
            Assert.IsNotNull(boothNurse.GetComponent<CarrierTalk>(), "she still carries the card");
            Assert.IsTrue(GameObject.Find("Tableau_Tray").activeInHierarchy, "the tray stays out, the lights on");
            yield return null;
            Assert.AreNotEqual("Cam_H1_tableau", FixedCameraDirector.Instance.CurrentName, "the room's camera again");

            // (b) The pull.
            Assert.IsTrue(frame.Ready, "the pull opens");
            Assert.AreSame(frame, hand.FindFocus(), "the Interact key reaches the frame");
            Assert.IsFalse(StoryFlags.Has(StevensDone), "he has not spoken before the pull");
            Assert.IsFalse(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "STEVENS"), "no line of his before the pull");
            for (int i = 0; i < UprightRestraint.PressesNeeded; i++) { frame.Confirm(hand); yield return null; }
            Assert.IsTrue(StoryFlags.Has(Free), "free");
            Assert.IsFalse(StoryFlags.Has(Forced), "freed by the presses, not by force");
            float freeAt = Time.realtimeSinceStartup;

            // (c) The frame alarm, then Stevens on the speaker while she stands free in the cell.
            var heard = new List<string>();
            float firstLine = -1f;
            bool lockedDuring = true, inCell = true;
            t0 = Time.realtimeSinceStartup;
            while (!StoryFlags.Has(StevensDone) && Time.realtimeSinceStartup - t0 < 60f)
            {
                foreach (var l in GlorifiedBody.Subtitles.SubtitleService.Lines.Where(l => l.Speaker == "STEVENS"))
                    if (!heard.Contains(l.Text))
                    {
                        heard.Add(l.Text);
                        if (firstLine < 0f) firstLine = Time.realtimeSinceStartup - freeAt;
                        lockedDuring &= tank.MovementLocked; // at the start of each line (FreeHer ends the beat a frame before its flag)
                    }
                if (heard.Count > 0) inCell &= RoomTracker.CurrentId == "H1";
                yield return null;
            }
            Debug.Log($"[Round647Tests] Stevens: first line {firstLine:0.0} s after the break, {heard.Count} lines, her feet held {lockedDuring}, in H1 {inCell}:\n  " + string.Join("\n  ", heard));
            Assert.IsTrue(StoryFlags.Has(StevensDone), "his speech ends");
            Assert.GreaterOrEqual(firstLine, 1.5f, "the frame alarm first (2 s), then his voice");
            Assert.AreEqual(4, heard.Count, "take C has four lines");
            StringAssert.StartsWith("Lucy. Lucy, okay, I saw it", heard[0], "take C, line 1");
            StringAssert.StartsWith("I can't walk you there, Lucy", heard[3], "take C, line 4");
            if (File.Exists(TakeC))
            {
                string take = File.ReadAllText(TakeC);
                foreach (string line in heard) StringAssert.Contains(line, take, "every line is take C, whole");
            }
            Assert.IsTrue(lockedDuring && inCell, "she stands in the cell while he speaks");
            for (int i = 0; i < 4; i++) Assert.IsNull(Voice.Clip($"cs01c_{i:00}"), "no voice for take C yet (round 592)");
            for (int i = 0; i < 4; i++) Assert.IsNull(Voice.Clip($"cs01_{i:00}"), "no old voice of round 138 either");
            Assert.IsFalse(tank.MovementLocked, "she walks after the speech");
        }

        [UnityTest]
        public IEnumerator FreedAtOnce_ByATestOrABot_NoTableauWait_NoSpeech_TheNurseInHerBooth()
        {
            yield return LoadWorld();
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying;
            }, 20f);
            Assert.IsTrue(StoryFlags.Has("demo_h1_wake"), "free at once");
            yield return new WaitForSeconds(4f);
            TankController tank = GameObject.FindGameObjectWithTag("Player").GetComponent<TankController>();
            Debug.Log($"[Round647Tests] forced: tableau {StoryFlags.Has(Tableau)}, forced {StoryFlags.Has(Forced)}, speech done {StoryFlags.Has(StevensDone)}, feet held {tank.MovementLocked}, camera {FixedCameraDirector.Instance.CurrentName}");
            Assert.IsTrue(StoryFlags.Has(Tableau), "the tableau ends in its last state");
            Assert.IsNull(WakeTableau.Instance.Figure, "no figure");
            Assert.IsFalse(tank.MovementLocked, "no speech holds her");
            Assert.IsFalse(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "STEVENS"), "no line of his");
            Assert.AreNotEqual("Cam_H1_tableau", FixedCameraDirector.Instance.CurrentName);
            var boothNurse = GameObject.FindObjectsByType<GlorifiedBody.Enemy.CivilianBrain>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Nurse_Booth");
            Assert.IsNotNull(boothNurse);
            Assert.IsTrue(boothNurse.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff), "the booth nurse shows");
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
