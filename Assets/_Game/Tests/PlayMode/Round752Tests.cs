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
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Enemy;
using GlorifiedBody.Story;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Round 752 in Act1.unity (Act1Round752): the wake with no tableau (the pull at once, the cell quiet after the break), her back on
    /// the backboard and three straps round her body, and Stevens' speech in the guard post H3 when both guards are dead, as an audio
    /// log (subtitles over play, her feet free), his note at its end. Each test prints its numbers ("[Round752Tests]").
    /// Batch: tools/unity.sh test playmode GlorifiedBody.Tests.PlayMode.Round752Tests.
    /// </summary>
    public class Round752Tests
    {
        private const string World = "Act1";
        private const string Free = "hold_free", WakeDone = "demo_h1_wake", StevensDone = "demo_h3_stevens", Note = "stevens_note";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_round752_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HoldSoftlockTests.Pad.Stop();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheWake_NoTableau_ThePullAtOnce_TheStrapsGiveOneByOne_TheCellQuietAfterTheBreak()
        {
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 10f);
            Assert.AreEqual("01_the_wake", CutscenePlayer.Current, "the opening is cutscene 01");
            CutscenePlayer.Skip();
            UprightRestraint frame = UnityEngine.Object.FindFirstObjectByType<UprightRestraint>();
            yield return WaitUntil(() => frame.Holding, 10f);
            yield return null;
            GameObject lucy = Her();
            Interactor hand = lucy.GetComponent<Interactor>();
            TankController tank = lucy.GetComponent<TankController>();

            // (a) No tableau: the pull is open at once, the frame camera holds the view, nobody walks in the Theater.
            Assert.IsTrue(frame.Ready, "the pull is open at once (round 752)");
            Assert.AreSame(frame, hand.FindFocus(), "the Interact key reaches the frame at once");
            Assert.IsNull(GameObject.Find("H1_Tableau"), "no tableau in the cell");
            Assert.IsNull(GameObject.Find("Tableau_Nurse"), "no nurse figure");
            Assert.AreEqual("Cam_H1_frame", FixedCameraDirector.Instance.CurrentName, "the frame camera");
            var boothNurse = UnityEngine.Object.FindObjectsByType<GlorifiedBody.Enemy.CivilianBrain>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Nurse_Booth");
            Assert.IsNotNull(boothNurse, "the booth nurse of round 633");
            Vector3 boothAt = boothNurse.transform.position;
            Room h4 = Room.Of("H4");
            Assert.IsTrue(h4.Contains(boothAt, 0.1f), "she is in H4 from the start");
            Assert.IsTrue(boothNurse.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff), "she shows");
            GameObject tray = GameObject.Find("Theater_Tray_Laid"), clip = GameObject.Find("Theater_Clipboard"), font = GameObject.Find("Font_Machine");
            Assert.IsNotNull(tray, "the tray laid out (the end state of the old tableau)");
            Assert.IsNotNull(clip, "the clipboard on the table");
            Assert.IsNotNull(font != null ? font.transform.Find("Set_r752") : null, "the Font set");
            Assert.IsNull(GameObject.Find("Tableau_Tray"), "no prop of the old tableau");
            // The frame camera frames her: the top of her head and her feet in the picture.
            Camera cam = Camera.main;
            Animator anim = lucy.GetComponentsInChildren<Animator>().First(a => a.isHuman);
            Vector3 head = cam.WorldToViewportPoint(anim.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.3f), feet = cam.WorldToViewportPoint(lucy.transform.position);
            Debug.Log($"[Round752Tests] the frame camera: her head top at {head.x:0.00},{head.y:0.00}, her feet at {feet.x:0.00},{feet.y:0.00} of the picture");
            Assert.IsTrue(In(head) && In(feet), "the frame camera shows her whole");

            // (b) The pull: the straps give one by one (the wrists, the chest, the hips).
            var left = new List<int>();
            for (int i = 1; i <= UprightRestraint.PressesNeeded; i++)
            {
                frame.Confirm(hand);
                yield return null;
                if (i % 4 == 0) left.Add(frame.straps.Count(s => s != null && s.activeInHierarchy));
            }
            Debug.Log($"[Round752Tests] straps showing after 4, 8, 12 presses: {string.Join(", ", left)}; the booth nurse moved {Vector3.Distance(boothAt, boothNurse.transform.position):0.000} m");
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, left, "one strap gives at each third of the pull");
            Assert.IsTrue(StoryFlags.Has(Free), "free");
            Assert.Less(Vector3.Distance(boothAt, boothNurse.transform.position), 0.05f, "the booth nurse never moved");

            // (c) After the break: the frame alarm, then a quiet cell. No line of his, her feet free.
            float t0 = Time.realtimeSinceStartup;
            bool heard = false, lockedLate = false;
            while (Time.realtimeSinceStartup - t0 < 8f)
            {
                heard |= SubtitleService.Lines.Any(l => l.Speaker == "STEVENS");
                if (Time.realtimeSinceStartup - t0 > 0.5f) lockedLate |= tank.MovementLocked;
                yield return null;
            }
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            Debug.Log($"[Round752Tests] 8 s after the break: a line of his {heard}, her feet held {lockedLate}, his note {items.Has(Note)}, speech done {StoryFlags.Has(StevensDone)}");
            Assert.IsFalse(heard, "no line of his in the cell");
            Assert.IsFalse(lockedLate, "her feet are free after the break");
            Assert.IsFalse(items.Has(Note), "his note comes with his speech in H3, not at the wake");
            Assert.IsFalse(StoryFlags.Has(StevensDone));
        }

        [UnityTest]
        public IEnumerator TheFrame_HerBackOnTheBoard_ThreeStrapsRoundHerBody_NotRoundTheSteel()
        {
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 10f);
            CutscenePlayer.Skip();
            UprightRestraint frame = UnityEngine.Object.FindFirstObjectByType<UprightRestraint>();
            yield return WaitUntil(() => frame.Holding, 10f);
            yield return new WaitForSeconds(1.5f); // the idle settles
            GameObject lucy = Her();
            Vector3 at = lucy.transform.position;
            Vector3 b = -lucy.transform.forward; b.y = 0f; b.Normalize();
            Vector3 s = Vector3.Cross(Vector3.up, b).normalized;
            float A(Vector3 p) => Vector3.Dot(p - at, b);
            float C(Vector3 p) => Vector3.Dot(p - at, s);

            // Her skin now (the skinned meshes baked).
            var body = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in lucy.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh();
                smr.BakeMesh(m, true);
                Matrix4x4 w = smr.transform.localToWorldMatrix;
                body.AddRange(m.vertices.Select(v => w.MultiplyPoint3x4(v)));
                UnityEngine.Object.Destroy(m);
            }
            Assert.Greater(body.Count, 1000, "her skin");

            // The board behind her: the median of the nearest frame point in bands of 5 cm (as Act1Round752 measures it).
            Transform model = frame.transform.Find("Restraint_Model/Restraint_Frame_Model");
            Assert.IsNotNull(model, "the frame model");
            MeshFilter mf = model.GetComponentInChildren<MeshFilter>();
            Assert.IsTrue(mf.sharedMesh.isReadable, "the frame mesh of round 752 is readable");
            List<Vector3> fw = mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)).ToList();
            var bands = new List<float>();
            for (float y = 0.45f; y < 1.3f; y += 0.05f)
            {
                var row = fw.Where(p => Mathf.Abs(p.y - y) < 0.025f && Mathf.Abs(C(p)) < 0.15f).Select(A).ToList();
                if (row.Count > 0) bands.Add(row.Min());
            }
            bands.Sort();
            float board = bands[bands.Count / 2];
            float back = body.Where(p => p.y > 0.55f && p.y < 1.40f).Max(A);
            float shoulders = body.Where(p => p.y > 1.2f && p.y < 1.4f).Max(A);
            List<Vector3> headHits = fw.Where(p => p.y > 1.33f && Mathf.Abs(C(p)) < 0.3f && body.Any(q => q.y > 1.33f && (q - p).sqrMagnitude < 0.006f * 0.006f)).ToList();
            int inHead = headHits.Count;
            foreach (Vector3 p in headHits) Debug.Log($"[Round752Tests] frame point at her: y {p.y - at.y:0.000} back {A(p):0.000} across {C(p):0.000}");
            Debug.Log($"[Round752Tests] her root at {at:F3} (the hold placed her by {frame.PlacedBy:0.000} m); the board {board:0.000} m behind her root, her back {back:0.000} (gap {board - back:0.000} m), her shoulders {shoulders:0.000} (gap {board - shoulders:0.000} m), frame points in her head {inHead}");
            Assert.LessOrEqual(board - back, 0.01f, "her back is on the backboard (round 752: \"taut to the back of the equipment\")");
            Assert.GreaterOrEqual(board - back, -0.015f, "and not through it");
            Assert.AreEqual(0, inHead, "the head pads are clear of her head");
            Assert.Less(Vector3.Distance(at, frame.herPlace), 0.005f, "she stays at her place in the frame while it holds her");

            // The straps: three bands round her body at the wrists, the chest and the hips.
            Assert.AreEqual(3, frame.straps.Length, "three straps");
            CollectionAssert.AreEqual(new[] { "Strap_Body_Wrists", "Strap_Body_Chest", "Strap_Body_Hips" }, frame.straps.Select(g => g.name).ToArray(), "in the order they give");
            Animator anim = lucy.GetComponentsInChildren<Animator>().First(a => a.isHuman);
            var report = new List<string>();
            foreach (GameObject strap in frame.straps)
            {
                Assert.IsTrue(strap.activeInHierarchy, $"{strap.name} holds her");
                MeshFilter smf = strap.GetComponent<MeshFilter>();
                Assert.IsTrue(smf.sharedMesh.isReadable);
                List<Vector3> sv = smf.sharedMesh.vertices.Select(v => smf.transform.TransformPoint(v)).ToList();
                float lo = sv.Min(p => p.y), hi = sv.Max(p => p.y);
                var slice = body.Where(p => p.y >= lo && p.y <= hi).ToList();
                Assert.Greater(slice.Count, 20, $"{strap.name}: her body at its height");
                float sFront = sv.Min(A), bFront = slice.Min(A), sBack = sv.Max(A);
                float sMinC = sv.Min(C), sMaxC = sv.Max(C), bMinC = slice.Min(C), bMaxC = slice.Max(C);
                // Every body point of the band's height is inside the band's outline (the band is convex: the hull of its points by height).
                List<Vector2> outline = Hull(sv.Select(p => new Vector2(A(p), C(p))).ToList());
                int outside = slice.Count(p => !Inside(outline, new Vector2(A(p), C(p))));
                Color colour = strap.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor");
                report.Add($"{strap.name} y {lo:0.000}..{hi:0.000}: front {bFront - sFront:0.000} m before her skin, across {sMinC:0.000}..{sMaxC:0.000} (her {bMinC:0.000}..{bMaxC:0.000}), into the board {sBack - board:0.000} m, body points outside {outside} of {slice.Count}, colour {colour.grayscale:0.00}");
                Assert.Less(sFront, bFront, $"{strap.name} lies over her front");
                // Her hands sway about 7 cm in the idle and the wrist strap fits the widest sway: at one moment it can stand off up to about 4 cm.
                float slack = strap.name.EndsWith("Wrists") ? 0.045f : 0.03f;
                Assert.Less(bFront - sFront, slack, $"{strap.name} is taut (close on her front)");
                Assert.LessOrEqual(sMinC, bMinC, $"{strap.name} goes round her one side");
                Assert.GreaterOrEqual(sMaxC, bMaxC, $"{strap.name} goes round her other side");
                Assert.GreaterOrEqual(sBack, board, $"{strap.name} goes into the backboard");
                Assert.LessOrEqual(outside, slice.Count / 100, $"{strap.name}: her body is inside the band");
                Assert.Less(colour.grayscale, 0.2f, $"{strap.name}: dark leather");
                Assert.IsNotNull(strap.transform.Find("Buckle"), $"{strap.name} has a buckle");
            }
            float hands = (anim.GetBoneTransform(HumanBodyBones.LeftHand).position.y + anim.GetBoneTransform(HumanBodyBones.RightHand).position.y) * 0.5f;
            Debug.Log($"[Round752Tests] her hands at {hands:0.000} m (the idle: she has no held pose); the straps:\n  " + string.Join("\n  ", report));
            Bounds wrists = frame.straps[0].GetComponent<Renderer>().bounds;
            // The hand bone is at the heel of her hand; the wrist is a few cm above it (Act1Round752 puts the band 6 cm up).
            float up = wrists.center.y - hands;
            Debug.Log($"[Round752Tests] the wrist strap {up:0.000} m above her hand bones");
            Assert.IsTrue(up > 0.02f && up < 0.10f, "the wrist strap is at her wrists, just above the hand bones");
            int t54 = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.enabled && r.gameObject.activeInHierarchy && r.name.StartsWith("SM_Shared_restraint_strap"));
            Assert.AreEqual(0, t54, "the T54 straps on the steel are gone");
        }

        [UnityTest]
        public IEnumerator Stevens_InH3_WhenBothGuardsDie_AsAnAudioLog_SheKeepsControl_HisNoteAtTheEnd() => Speech(false);

        /// <summary>A bark that still shows when his first line is due: the line waits for it to end, then for 0.5 s of quiet.</summary>
        [UnityTest]
        public IEnumerator Stevens_WaitsForClearAir_NoOtherLineOverHis_NoBarkStartsOverHim() => Speech(true);

        private IEnumerator Speech(bool testBark)
        {
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            ScriptedSequence beat = UnityEngine.Object.FindObjectsByType<ScriptedSequence>(FindObjectsSortMode.None).FirstOrDefault(q => q.name == "H3_Stevens");
            Assert.IsNotNull(beat, "his speech is a beat of H3");
            Assert.AreEqual("H3", beat.GetComponentInParent<Room>().id);
            Assert.IsNull(UnityEngine.Object.FindObjectsByType<ScriptedSequence>(FindObjectsSortMode.None).FirstOrDefault(q => q.name == "H1_Stevens"), "no speech in the cell");
            yield return new WaitForSeconds(3f);
            Assert.IsFalse(SubtitleService.Lines.Any(l => l.Speaker == "STEVENS"), "no line of his before the guards die");

            tank.Teleport(new Vector3(13.8f, 0f, 35.5f), 270f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual("H3", RoomTracker.CurrentId, "the guard post");
            Health[] guards = UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None).Where(h => h.name.StartsWith("Guard_H3")).ToArray();
            Assert.AreEqual(2, guards.Length, "two guards");
            List<string> saidBefore0 = LinesOf(guards[0].gameObject);
            guards[0].TakeDamage(9999f);
            // Round 752: the killing blow made the dying guard say a "hit" line over Stevens; and his death stops any line he started alive.
            Assert.AreEqual(0, LinesOf(guards[0].gameObject).Count, "a dead guard's lines stop at his death: " + string.Join(" | ", SubtitleService.Lines.Select(SubtitleService.Format)));
            yield return new WaitForSeconds(3f);
            Assert.IsFalse(SubtitleService.Lines.Any(l => l.Speaker == "STEVENS"), "one guard lives: no line of his");
            Assert.IsFalse(items.Has(Note));

            List<string> saidBefore1 = LinesOf(guards[1].gameObject);
            guards[1].TakeDamage(9999f);
            List<string> saidAfter1 = LinesOf(guards[1].gameObject);
            Debug.Log($"[Round752Tests] the second guard: on screen before his death [{string.Join(" | ", saidBefore1)}], after it [{string.Join(" | ", saidAfter1)}]; the first guard before his [{string.Join(" | ", saidBefore0)}]");
            Assert.AreEqual(0, saidAfter1.Count, "a dead guard's lines stop at his death (his \"partner down\" too)");
            float deadAt = Time.realtimeSinceStartup;
            float deadGame = Time.time; // the sequence waits in game time: a frame hitch makes real time run ahead of it
            // A bark that still shows when his first line is due: his line waits for it, then for clear air.
            var barker = new GameObject("Test_Barker");
            barker.transform.position = lucy.transform.position + Vector3.up;
            float barkEnds = -1f;
            if (testBark)
            {
                Assert.IsTrue(Bark.Say(barker, "A test bark, long enough that it still shows when his first line is due.", 3f), "the test bark plays");
                barkEnds = SubtitleService.Lines.Last().Until - deadGame;
            }
            bool barkOverHim = false;
            int overlap = 0;
            string overlapText = "";
            HoldSoftlockTests.Pad.Start();
            // She walks a small circle in the post (tank controls: forward and turn left held).
            HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, true);
            HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.TurnLeft, true);
            var lines = new List<(string text, float at)>();
            bool locked = false;
            float walked = 0f;
            Vector3 last = lucy.transform.position;
            while (!StoryFlags.Has(StevensDone) && Time.realtimeSinceStartup - deadAt < 90f)
            {
                foreach (SubtitleService.Line l in SubtitleService.Lines.Where(l => l.Speaker == "STEVENS"))
                    if (!lines.Any(x => x.text == l.Text))
                    {
                        lines.Add((l.Text, Time.time - deadGame));
                        barkOverHim |= Bark.Say(barker, $"A test bark over his line {lines.Count}.", 2f); // the hush drops it
                    }
                if (SubtitleService.Lines.Any(l => l.Speaker == "STEVENS" && l.Until > Time.time) && SubtitleService.Lines.Any(l => l.Speaker != "STEVENS" && l.Until > Time.time))
                {
                    overlap++;
                    overlapText = string.Join(" | ", SubtitleService.Lines.Select(SubtitleService.Format));
                }
                locked |= tank.MovementLocked;
                walked += Vector3.Distance(Flat(last), Flat(lucy.transform.position));
                last = lucy.transform.position;
                yield return null;
            }
            HoldSoftlockTests.Pad.Stop();
            UnityEngine.Object.Destroy(barker);
            Debug.Log($"[Round752Tests] clear air ({(testBark ? "a test bark at the death" : "no test bark")}): the test bark ends {barkEnds:0.00} s after the second guard died, his first line at {(lines.Count > 0 ? lines[0].at : -1f):0.00} s; "
                + $"frames with another line over his {overlap}{(overlap > 0 ? " (" + overlapText + ")" : "")}; a bark started over his lines {barkOverHim}; barks hushed {Bark.Hushed}");
            float squelch = lines.Count == 4 ? lines[3].at - lines[2].at - ScriptedSequence.LineSeconds("", lines[2].text) - ScriptedSequence.LineGap : -1f;
            Debug.Log($"[Round752Tests] Stevens in H3: {lines.Count} lines at {string.Join(", ", lines.Select(x => x.at.ToString("0.0")))} s after the second guard died; the pause before the last {squelch:0.00} s; "
                + $"her feet held {locked}; she walked {walked:0.0} m; the note {items.Has(Note)}, the toast '{SaveSystem.LastToast}':\n  " + string.Join("\n  ", lines.Select(x => x.text)));
            Assert.IsTrue(StoryFlags.Has(StevensDone), "his speech ends");
            Assert.AreEqual(4, lines.Count, "take C has four lines");
            StringAssert.StartsWith("Lucy. Lucy, okay, I saw it", lines[0].text, "take C, line 1");
            StringAssert.StartsWith("I can't walk you there, Lucy", lines[3].text, "take C, line 4");
            Assert.GreaterOrEqual(lines[0].at, 0.8f, "a beat after the last guard falls");
            if (testBark)
            {
                Assert.GreaterOrEqual(lines[0].at, barkEnds + ScriptedSequence.ClearAirGap - 0.05f, "his first line waits for the bark to end, and for clear air");
                Assert.Less(lines[0].at, barkEnds + ScriptedSequence.ClearAirGap + 1f, "then at once");
            }
            else
            {
                // The 1.2 s beat after the last body falls; the 0.5 s of quiet counts from the cut at his death, so it adds nothing here.
                Assert.Less(lines[0].at, 1.2f + ScriptedSequence.ClearAirGap + 0.2f, "then at once: the dead guard's line no longer holds his back");
            }
            Assert.AreEqual(0, overlap, "no other subtitle shows while a line of his shows");
            Assert.IsFalse(barkOverHim, "no bark starts over his lines");
            Assert.AreEqual(0.6f, squelch, 0.15f, "the radio squelch: 0.6 s before his last line");
            Assert.IsFalse(locked, "her feet never stop: it plays as an audio log");
            Assert.Greater(walked, 2f, "she walks while he speaks");
            Assert.IsTrue(items.Has(Note), "his note at the end of the speech");
            StringAssert.Contains("inventory", SaveSystem.LastToast);
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>The lines of this figure on screen now, each with its end time (a new line of the same words is a new entry).</summary>
        private static List<string> LinesOf(GameObject who) =>
            SubtitleService.Lines.Where(l => l.Owner == "object:" + who.GetInstanceID()).Select(l => $"{l.Text} @{l.Until:0.000}").ToList();

        private static bool In(Vector3 v) => v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;

        private static List<Vector2> Hull(List<Vector2> pts)
        {
            var p = pts.Distinct().OrderBy(q => q.x).ThenBy(q => q.y).ToList();
            if (p.Count < 3) return p;
            float Cross(Vector2 o, Vector2 a, Vector2 c) => (a.x - o.x) * (c.y - o.y) - (a.y - o.y) * (c.x - o.x);
            var h = new Vector2[p.Count * 2];
            int k = 0;
            for (int i = 0; i < p.Count; i++) { while (k >= 2 && Cross(h[k - 2], h[k - 1], p[i]) <= 0f) k--; h[k++] = p[i]; }
            for (int i = p.Count - 2, t = k + 1; i >= 0; i--) { while (k >= t && Cross(h[k - 2], h[k - 1], p[i]) <= 0f) k--; h[k++] = p[i]; }
            return h.Take(k - 1).ToList();
        }

        /// <summary>Inside a counter-clockwise convex outline (or on it, 1 mm).</summary>
        private static bool Inside(List<Vector2> hull, Vector2 q)
        {
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], c = hull[(i + 1) % hull.Count];
                Vector2 e = (c - a).normalized;
                if (e.x * (q.y - a.y) - e.y * (q.x - a.x) < -0.001f) return false;
            }
            return true;
        }

        private static GameObject Her() => GameObject.FindGameObjectWithTag("Player");
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
        }

        private static IEnumerator Freed()
        {
            yield return LoadWorld();
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has(WakeDone) && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);
            Assert.IsTrue(StoryFlags.Has(WakeDone), "free");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
