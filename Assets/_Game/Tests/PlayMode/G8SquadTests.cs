using System.Collections;
using System.IO;
using System.Linq;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Round 598 (Bruno: "4 soldiers in G8"): at her first visit to G8 the flag goes up, four soldiers appear in the break room G11 and come
    /// into G8 for her. Prints "[G8Squad]". Batch: tools/unity.sh test playmode G8SquadTests
    /// </summary>
    public class G8SquadTests
    {
        private const string Flag = "g8_squad"; // Act1Round598.SquadFlag

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            StoryFlags.Drop(Flag);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_g8_squad_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return HoldSoftlockTests.WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            StoryFlags.Drop(Flag);
            SaveSystem.Folder = null;
        }

        [UnityTest]
        public IEnumerator HerFirstVisitToG8_BringsFourSoldiersFromG11()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake();
            Room g8 = Room.Of("G8"), g11 = Room.Of("G11");
            VisitSquad watch = Object.FindObjectsByType<VisitSquad>(FindObjectsSortMode.None).Single();
            Assert.IsFalse(StoryFlags.Has(Flag), "no squad before her visit");
            Assert.AreEqual(0, watch.group.GetComponentsInChildren<SoldierBrain>().Length, "no soldiers yet");
            GameObject her = GameObject.FindWithTag("Player");
            TankController tank = her.GetComponent<TankController>() ?? her.GetComponentInChildren<TankController>();
            Vector3 at = g8.Centre + new Vector3(1.5f, 0f, 1.2f);
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) at = hit.position;
            tank.Teleport(at, 270f); // facing west, to the door of G11
            yield return HoldSoftlockTests.WaitUntil(() => StoryFlags.Has(Flag), 5f);
            Assert.IsTrue(StoryFlags.Has(Flag), "her first visit raises the flag");
            float t0 = Time.time;
            yield return HoldSoftlockTests.WaitUntil(() => watch.Told >= 4, 20f);
            SoldierBrain[] four = watch.group.GetComponentsInChildren<SoldierBrain>();
            Assert.AreEqual(4, four.Length, "four soldiers");
            Assert.AreEqual(4, watch.Told, "each one is told where she is");
            Assert.IsTrue(four.All(b => g11.Contains(b.transform.position, 0.5f) || g8.Contains(b.transform.position, 0.5f)), "they appear in G11");
            yield return HoldSoftlockTests.WaitUntil(() => four.Any(b => b != null && g8.Contains(b.transform.position)), 25f);
            int inside = four.Count(b => b != null && g8.Contains(b.transform.position));
            Debug.Log($"[G8Squad] the flag at her visit; 4 soldiers told {Time.time - t0:0.0} s later; {inside} in G8 by {Time.time - t0:0.0} s");
            Assert.Greater(inside, 0, "they come into G8");
        }
    }
}
