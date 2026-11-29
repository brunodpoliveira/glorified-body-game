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
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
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
    /// The firemen (Bruno, RULINGS round 526): the limits of FiremanDirector and the ways of FiremanBrain, in the real level, in the
    /// puzzle mode (no enemies). Batch: tools/unity.sh test playmode FiremanTests.
    /// </summary>
    public class FiremanTests
    {
        private GameObject lucy;
        private TankController tank;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_fireman_tests");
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
            FiremanDirector.DelaySeconds = 210f;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
        }

        private IEnumerator GoTo(Room r, Vector3 offset)
        {
            tank.Teleport(new Vector3(r.Centre.x, r.BaseY, r.Centre.z) + offset + Vector3.up * 0.05f, 0f);
            yield return new WaitForSeconds(0.5f);
        }

        private static void Still(string name)
        {
            string path = Path.Combine(BotArgs.RunDirOrData, "shots", "fireman_" + name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool ok = ShotRenderer.Render(Camera.main, path, 1280, 720, true);
            Debug.Log($"[FiremanTests] still {name}: {path} ({ok})");
        }

        [UnityTest]
        public IEnumerator TheFiremen_ComeAfterFourEnemyDeathsWithABurn_AwayFromTheRoom_ThreeTimesAtMost()
        {
            FiremanDirector d = FiremanDirector.Instance;
            Assert.IsNotNull(d, "the director runs in Act1");
            Assert.IsNotNull(Resources.Load<GameObject>("Enemies/fireman"), "the fireman prefab");
            FiremanDirector.DelaySeconds = 3f;
            Room g8 = Room.Of("G8"), w9 = Room.Of("W9");
            yield return GoTo(g8, Vector3.zero);
            for (int i = 0; i < 3; i++) FiremanDirector.Record("G8", burned: false);
            Assert.IsFalse(FiremanDirector.Due("G8"), "3 deaths and no burn: not yet");
            FiremanDirector.Record("G8", burned: true);
            Assert.AreEqual(4, FiremanDirector.Kills("G8"));
            Assert.IsTrue(FiremanDirector.Due("G8"), "4 deaths and a burn");
            // Rule 3: the timer freezes while she is in the room.
            yield return new WaitForSeconds(1.5f);
            Assert.Less(d.Away("G8"), 0.1f, "frozen while she is in G8");
            Assert.AreEqual(0, d.Made.Count);
            // Away (floor 2, where G8 is not drawn): the timer runs, then they come.
            yield return GoTo(w9, Vector3.zero);
            yield return WaitUntil(() => d.Made.Count >= 3, 8f);
            Debug.Log($"[FiremanTests] the firemen came to G8 after {d.Away("G8"):0.0} s away; visits {FiremanDirector.Visits}");
            Assert.AreEqual(3, d.Made.Count, "three firemen, one of each type (round 531)");
            Assert.IsTrue(FiremanDirector.Came("G8"));
            Assert.IsTrue(d.Made.All(b => g8.Contains(b.transform.position, 0.5f)), "in G8");
            Assert.IsTrue(d.Made.All(b => b.GetComponent<EnemyMorale>().RankOf == EnemyMorale.Rank.UnarmedCivilian), "unarmed civilians (the exp)");
            // Rule 2: three visits at most.
            foreach (string room in new[] { "G6", "G7", "G11" })
            {
                for (int i = 0; i < 4; i++) FiremanDirector.Record(room, burned: i == 0);
            }
            Assert.IsTrue(FiremanDirector.Due("G6"));
            d.Spawn("G6", raise: true);
            d.Spawn("G7", raise: true);
            Assert.AreEqual(3, FiremanDirector.Visits);
            Assert.IsFalse(FiremanDirector.Due("G11"), "a fourth room never gets them");
            d.Spawn("G11", raise: true);
            Assert.AreEqual(3, FiremanDirector.Visits);
            Assert.IsFalse(FiremanDirector.Came("G11"));
        }

        [UnityTest]
        public IEnumerator TheFiremen_Work_NoticeHer_ThenRunAndFightWhenAttacked()
        {
            FiremanDirector d = FiremanDirector.Instance;
            Room g8 = Room.Of("G8");
            yield return GoTo(Room.Of("W9"), Vector3.zero);
            d.Spawn("G8", raise: true);
            Assert.AreEqual(3, d.Made.Count);
            // Round 531: A the axe, B the gas launcher, C the extinguisher.
            FiremanBrain a = d.Made[0], b = d.Made[1], c = d.Made[2];
            Assert.AreEqual(FiremanBrain.Axe, a.role);
            Assert.AreEqual(FiremanBrain.Launcher, b.role);
            Assert.AreEqual(FiremanBrain.Extinguisher, c.role);
            yield return new WaitForSeconds(9f);
            Debug.Log($"[FiremanTests] after 9 s: A {a.Current}, B {b.Current}, C {c.Current} sprays {c.Sprays}");
            Assert.Greater(c.Sprays, 0, "C sprays his extinguisher");
            Assert.AreEqual(0, a.Sprays + b.Sprays, "only C sprays");
            // One tool each.
            Transform ext = c.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Extinguisher");
            Assert.IsNotNull(ext, "C has the extinguisher");
            Assert.IsTrue(ext.gameObject.activeInHierarchy);
            Assert.IsFalse(a.GetComponentsInChildren<Transform>(true).First(t => t.name == "Extinguisher").gameObject.activeInHierarchy, "A has no extinguisher");
            Assert.IsTrue(b.LauncherOut, "B carries the launcher at work");
            Assert.IsFalse(a.LauncherOut || c.LauncherOut);
            Bounds eb = new Bounds(ext.position, Vector3.zero);
            foreach (Renderer r in ext.GetComponentsInChildren<Renderer>()) eb.Encapsulate(r.bounds);
            float tall = Mathf.Max(eb.size.x, eb.size.y, eb.size.z);
            Debug.Log($"[FiremanTests] the extinguisher: {tall:0.00} m");
            Assert.That(tall, Is.InRange(0.25f, 0.9f), "the extinguisher at its own size");

            // A: the fire axe W10a across his chest in both fists (after the CPR, if a body is in the room).
            yield return WaitUntil(() => a.Current != FiremanBrain.State.Care, 12f);
            yield return null;
            AxeHold axe = a.AxeCarry;
            Assert.IsNotNull(axe, "A carries the axe with AxeHold");
            Assert.IsTrue(axe.Axe.gameObject.activeInHierarchy && axe.Holding);
            Bounds ab = new Bounds(axe.Axe.position, Vector3.zero);
            foreach (Renderer r in axe.Axe.GetComponentsInChildren<Renderer>()) ab.Encapsulate(r.bounds);
            float axeLength = Mathf.Max(ab.size.x, ab.size.y, ab.size.z);
            Debug.Log($"[FiremanTests] the axe of A: {axeLength:0.00} m, left miss {axe.LeftMiss:0.000} m, fists {axe.RightGrip.FistGap:0.000} / {axe.LeftGrip.FistGap:0.000} m, wrists {axe.RightGrip.WristBend:0} / {axe.LeftGrip.WristBend:0} deg");
            Assert.That(axeLength, Is.InRange(0.7f, 1.1f), "the axe at its own size (0.9 m)");
            Assert.Less(axe.LeftMiss, 0.1f, "the left fist on the handle");
            Assert.Less(axe.RightGrip.FistGap, 0.06f);
            Assert.Less(axe.LeftGrip.FistGap, 0.06f);
            Assert.LessOrEqual(axe.RightGrip.WristBend, HandGrip.MaxWristBend + 2f, "a natural right wrist on the axe");
            Assert.LessOrEqual(axe.LeftGrip.WristBend, HandGrip.MaxWristBend + 2f, "a natural left wrist on the axe");
            Debug.Log($"[FiremanTests] the axe fists along the handle: right {axe.RightGrip.AlignError:0} deg, left {axe.LeftGrip.AlignError:0} deg");
            Assert.Less(axe.RightGrip.AlignError, 25f, "the right fist round the axe handle, not across it");
            Assert.Less(axe.LeftGrip.AlignError, 25f, "the left fist round the axe handle, not across it");
            Hands(a, "axe_hands", g8);

            // B: the launcher carried in his right fist at his side (the left arm free).
            Debug.Log($"[FiremanTests] B's carry: roll {b.LauncherRoll:0.0} deg, right fist along the grip {b.LauncherRightGrip.AlignError:0} deg, gap {b.LauncherRightGrip.FistGap:0.000} m, wrist {b.LauncherRightGrip.WristBend:0} deg");
            Assert.Less(b.LauncherRightGrip.AlignError, 25f, "the right fist along the pistol grip in the carry");
            Assert.Less(b.LauncherRightGrip.FistGap, 0.06f, "the right hand closed on the grip in the carry");
            Assert.LessOrEqual(b.LauncherRightGrip.WristBend, HandGrip.MaxWristBend + 2f, "a natural wrist in the carry");
            Hands(b, "launcher_carry", g8);

            // C: the bottle in the left fist, the hose to the nozzle in the right fist.
            yield return WaitUntil(() => c.Spraying, 8f);
            ExtinguisherHold hold = c.Hold;
            Assert.IsNotNull(hold, "C holds his extinguisher with ExtinguisherHold");
            yield return null;
            Debug.Log($"[FiremanTests] the hold of C: holding {hold.Holding}, spraying {c.Spraying}, left miss {hold.LeftMiss:0.000} m, right miss {hold.RightMiss:0.000} m, hose {hold.Hose.enabled}");
            Assert.IsTrue(hold.Holding && hold.Hose.enabled, "the hose from the bottle to the nozzle");
            Assert.Less(hold.LeftMiss, 0.08f, "the left fist on the bottle's handle");
            Assert.Less(hold.RightMiss, 0.08f, "the right fist on the nozzle");
            Debug.Log($"[FiremanTests] the fists of C: left gap {hold.LeftGrip.FistGap:0.000} m, right gap {hold.RightGrip.FistGap:0.000} m; wrists {hold.LeftWrist:0} / {hold.RightWrist:0} deg");
            Assert.LessOrEqual(hold.LeftWrist, HandGrip.MaxWristBend + 2f, "a natural left wrist");
            Assert.LessOrEqual(hold.RightWrist, HandGrip.MaxWristBend + 2f, "a natural right wrist");
            Assert.Less(hold.LeftGrip.FistGap, 0.06f, "the left hand closed on the handle");
            Assert.Less(hold.RightGrip.FistGap, 0.06f, "the right hand closed on the nozzle");
            Debug.Log($"[FiremanTests] C's right fist along the nozzle: {hold.RightGrip.AlignError:0} deg");
            Assert.Less(hold.RightGrip.AlignError, 25f, "the right fist round the nozzle grip, not across it");
            float palmIn = Vector3.Dot(hold.RightGrip.Palm, -c.transform.right);
            Debug.Log($"[FiremanTests] C's nozzle palm toward his body: {palmIn:0.00} (1 = straight in, -1 = out); B's grip palm to the gun's left: {Vector3.Dot(b.LauncherRightGrip.Palm, -b.LauncherGun.right):0.00}");
            Assert.Greater(palmIn, 0.2f, "the nozzle palm faces in, not inverted (Bruno, 2026-11-28)");
            Assert.Greater(Vector3.Dot(b.LauncherRightGrip.Palm, -b.LauncherGun.right), 0.2f, "the launcher grip palm faces the gun's left side, not inverted");
            Transform sprayFx = c.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Extinguisher_Spray");
            Assert.IsNotNull(sprayFx);
            Assert.AreEqual(hold.Tip, sprayFx.parent, "the spray leaves from the tip of the nozzle");
            float sprayDown = Vector3.Angle(sprayFx.forward, Vector3.down);
            Debug.Log($"[FiremanTests] the spray points {sprayDown:0} deg from straight down");
            Assert.Less(sprayDown, 85f, "the spray goes down to the spot, not up");
            Hands(c, "work_hands", g8);
            Close(c, "work", g8);
            Assert.IsFalse(a.Provoked || b.Provoked || c.Provoked);
            Assert.AreEqual(0f, a.ArmLayerWeight + c.ArmLayerWeight, 0.01f, "at work A and C have no pistol layers");
            Assert.AreEqual(0f, b.ArmLayerWeight, 0.01f, "B carries the launcher at his side, no aim layers at work");
            // The scientists and the nurses: the arms down too (UnarmedArms, Bruno 2026-11-28).
            foreach (CivilianBrain cv in UnityEngine.Object.FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None))
            {
                UnarmedArms ua = cv.GetComponent<UnarmedArms>();
                Assert.IsNotNull(ua, $"{cv.name} has UnarmedArms");
                Assert.AreEqual(0f, ua.Weight, 0.01f, $"{cv.name}: the arms down");
            }
            Debug.Log($"[FiremanTests] civilians with the arms down: {UnityEngine.Object.FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None).Length}");
            // She comes near B: he notices her, neutral.
            Vector3 near = b.transform.position - b.transform.forward * 2f;
            tank.Teleport(new Vector3(near.x, g8.BaseY + 0.05f, near.z), b.transform.eulerAngles.y);
            yield return WaitUntil(() => b.Notices > 0, 4f);
            Debug.Log($"[FiremanTests] near B: notices {b.Notices}, state {b.Current}");
            Assert.Greater(b.Notices, 0, "he notices her up close");
            Assert.IsFalse(b.Provoked, "neutral: not hostile");
            yield return new WaitForSeconds(0.4f);
            Still("notice");
            // She attacks B: A runs, B fights with CO2 canisters.
            HitEventBus.Raise(new HitInfo { Attacker = lucy, Victim = b.gameObject, HitTransform = b.transform, HitPoint = b.transform.position + Vector3.up, DamageAmount = 1f, DamageType = DamageType.PsychicBlast });
            yield return null;
            Assert.IsTrue(a.Provoked && b.Provoked && c.Provoked, "all three react");
            Assert.AreEqual(FiremanBrain.State.Fight, b.Current);
            Assert.AreEqual(FiremanBrain.State.Run, a.Current);
            Assert.AreEqual(FiremanBrain.State.Run, c.Current);
            yield return new WaitForSeconds(5f);
            Debug.Log($"[FiremanTests] provoked: A {a.Current}, B {b.Current} canisters {b.Canisters}, C {c.Current}");
            Assert.Greater(b.Canisters, 0, "B fires CO2");
            Assert.IsTrue(b.LauncherOut, "B holds the gas soldier's launcher");
            Assert.IsFalse(a.LauncherOut || c.LauncherOut, "A and C run with no launcher");
            Assert.AreEqual(1f, b.ArmLayerWeight, 0.01f, "B aims with the gas soldier's launcher set");
            Debug.Log($"[FiremanTests] B's hands on the launcher: left miss {b.LauncherHandMiss:0.000} m, roll {b.LauncherRoll:0.0} deg, fists {b.LauncherRightGrip.FistGap:0.000} / {b.LauncherLeftGrip.FistGap:0.000} m");
            Assert.Less(b.LauncherHandMiss, 0.08f, "the left fist on the fore-grip");
            Assert.Less(b.LauncherRoll, 15f, "the launcher upright, not on its side");
            Assert.Less(b.LauncherRightGrip.FistGap, 0.06f, "the right hand closed on the grip");
            Debug.Log($"[FiremanTests] the wrists on the launcher: right {b.LauncherRightGrip.WristBend:0} deg, left {b.LauncherLeftGrip.WristBend:0} deg");
            Assert.LessOrEqual(b.LauncherRightGrip.WristBend, HandGrip.MaxWristBend + 2f, "a natural right wrist on the launcher");
            Assert.LessOrEqual(b.LauncherLeftGrip.WristBend, HandGrip.MaxWristBend + 2f, "a natural left wrist on the launcher");
            Debug.Log($"[FiremanTests] B's fists along the grips in the aim: right {b.LauncherRightGrip.AlignError:0} deg, left {b.LauncherLeftGrip.AlignError:0} deg");
            Assert.Less(b.LauncherRightGrip.AlignError, 25f, "the right fist along the pistol grip in the aim");
            Assert.Less(b.LauncherLeftGrip.AlignError, 25f, "the left fist along the fore-grip in the aim");
            Hands(b, "launcher_hands", g8);
            Assert.AreEqual(0f, a.ArmLayerWeight, 0.01f, "A runs with his arms free");
            // The launcher keeps the soldier's size (Bruno, 2026-11-28: "that grenade launcher is HUGE"): the gas gun is under 1 m long.
            Bounds size = new Bounds(b.transform.Find("Launcher").position, Vector3.zero);
            foreach (Renderer r in b.transform.Find("Launcher").GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) size.Encapsulate(r.bounds);
            float length = Mathf.Max(size.size.x, size.size.y, size.size.z);
            Debug.Log($"[FiremanTests] the launcher is {length:0.00} m long");
            Assert.That(length, Is.InRange(0.4f, 1.1f), "the launcher at the soldier's size");
            Still("fight");
            Close(b, "launcher", g8);
        }

        /// <summary>
        /// A still of his hands: a test camera about 1 m away at hip height, at the first spot inside the room with a clear line to his
        /// hands. The other figures are hidden for this one frame, so no one stands between the camera and his hands.
        /// </summary>
        private static void Hands(FiremanBrain f, string name, Room room)
        {
            var cam = new GameObject("Test_Cam").AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            Vector3 look = f.transform.position + Vector3.up * 1.0f + f.transform.forward * 0.2f;
            Vector3 eye = look + f.transform.forward * 1.1f + Vector3.up * 0.2f;
            foreach (float d in new[] { 1.1f, 0.9f, 1.4f })
            {
                bool found = false;
                foreach (Vector3 dir in new[] { f.transform.forward + f.transform.right * 0.5f, f.transform.forward - f.transform.right * 0.5f, f.transform.forward, f.transform.right, -f.transform.right })
                {
                    Vector3 e = look + dir.normalized * d + Vector3.up * 0.2f;
                    if (room.Contains(e, 0.3f) && !Physics.Linecast(e, look, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) { eye = e; found = true; break; }
                }
                if (found) break;
            }
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var hidden = new List<Renderer>();
            foreach (Animator other in UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                if (other.transform == f.transform || other.transform.IsChildOf(f.transform)) continue;
                if (other.GetComponentInParent<FiremanBrain>() == f) continue;
                if (other.isHuman)
                    foreach (Renderer r in other.GetComponentsInChildren<Renderer>())
                        if (r.enabled) { r.enabled = false; hidden.Add(r); }
            }
            string path = Path.Combine(BotArgs.RunDirOrData, "shots", "fireman_" + name + ".png");
            Debug.Log($"[FiremanTests] still {name}: {path} ({ShotRenderer.Render(cam, path, 1280, 720, true)})");
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
            UnityEngine.Object.Destroy(cam.gameObject);
        }

        /// <summary>A close still of one fireman: a test camera 2.5 m in front of him, a little to his right, at chest height.</summary>
        private static void Close(FiremanBrain f, string name, Room room)
        {
            var cam = new GameObject("Test_Cam").AddComponent<Camera>();
            cam.fieldOfView = 50f;
            // The first eye inside the room (in front of him, then at his sides, then behind), nearer when the room is small.
            Vector3 eye = f.transform.position + Vector3.up * 1.5f + f.transform.forward * 2.5f;
            bool found = false;
            foreach (float d in new[] { 2.5f, 1.8f, 1.2f })
            {
                foreach (Vector3 dir in new[] { f.transform.forward, f.transform.forward + f.transform.right * 0.4f, f.transform.forward - f.transform.right * 0.4f, f.transform.right, -f.transform.right, -f.transform.forward })
                {
                    Vector3 e = f.transform.position + Vector3.up * 1.5f + dir.normalized * d;
                    // Inside the room, with a clear line to his chest (no shelf, no wall, no other figure).
                    if (room.Contains(e, 0.3f) && !Physics.Linecast(e, f.transform.position + Vector3.up * 1.1f, LayerMask.GetMask("Default", "Player"), QueryTriggerInteraction.Ignore)) { eye = e; found = true; break; }
                }
                if (found) break;
            }
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(f.transform.position + Vector3.up * 1.1f - eye));
            string path = Path.Combine(BotArgs.RunDirOrData, "shots", "fireman_" + name + ".png");
            Debug.Log($"[FiremanTests] still {name}: {path} ({ShotRenderer.Render(cam, path, 1280, 720, true)}), clear eye {found}");
            UnityEngine.Object.Destroy(cam.gameObject);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
