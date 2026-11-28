#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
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
            yield return WaitUntil(() => d.Made.Count >= 2, 8f);
            Debug.Log($"[FiremanTests] the firemen came to G8 after {d.Away("G8"):0.0} s away; visits {FiremanDirector.Visits}");
            Assert.AreEqual(2, d.Made.Count, "two firemen");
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
            Assert.AreEqual(2, d.Made.Count);
            FiremanBrain a = d.Made[0], b = d.Made[1];
            yield return new WaitForSeconds(9f);
            Debug.Log($"[FiremanTests] after 9 s: A {a.Current} sprays {a.Sprays}, B {b.Current} sprays {b.Sprays}");
            Assert.Greater(a.Sprays + b.Sprays, 0, "they spray their extinguishers");
            Assert.IsFalse(a.Provoked || b.Provoked);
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
            Assert.IsTrue(a.Provoked && b.Provoked, "both react");
            Assert.AreEqual(FiremanBrain.State.Fight, b.Current);
            Assert.AreEqual(FiremanBrain.State.Run, a.Current);
            yield return new WaitForSeconds(5f);
            Debug.Log($"[FiremanTests] provoked: A {a.Current}, B {b.Current} canisters {b.Canisters}");
            Assert.Greater(b.Canisters, 0, "B fires CO2");
            Still("fight");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
