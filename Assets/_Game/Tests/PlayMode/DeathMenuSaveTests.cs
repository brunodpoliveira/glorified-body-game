#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The save rule and the death menu of rounds 317 to 319 (DEMO_PLAN §3.6 and §1 item 5). Only a checkpoint point
    /// writes the checkpoint slot (slot 0): a manual save and a load never touch it. After a death the menu offers
    /// "Restart from latest checkpoint" (or "Restart from the beginning"), "Restart from a save" (the three save slots,
    /// RESTART FROM A SAVE; dimmed with "(no saves yet)"), and "Main Menu". A new game clears the checkpoint slot. In the
    /// training room; the files go to a test folder. Batch: tools/unity.sh test playmode DeathMenuSaveTests.
    /// </summary>
    public class DeathMenuSaveTests
    {
        private GameObject lucy;
        private Health health;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_death_menu_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return Room();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (SaveMenuUI.Instance != null && SaveMenuUI.Instance.IsOpen) SaveMenuUI.Instance.Close();
            // A new-game intro must not reach its level load: the menu scene again stops it.
            MainMenuUI main = UnityEngine.Object.FindFirstObjectByType<MainMenuUI>();
            if (main != null && main.IntroRunning)
            {
                SceneManager.LoadScene("Main_Menu");
                yield return null;
            }
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AManualSave_AndALoad_LeaveTheCheckpointSlotAlone()
        {
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsNotNull(point, "the training room has a save machine");

            // No checkpoint yet: a manual save does not make one.
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId), "saved in slot 1");
            Assert.IsFalse(SaveSystem.Exists(SaveSystem.CheckpointSlot), "slot 0 is not written by a manual save");
            Assert.IsFalse(SaveSystem.HasSessionCheckpoint, "a manual save is not a checkpoint of this game");

            // A checkpoint, then a manual save and a load: slot 0 keeps its bytes.
            health.SetHealth(61f);
            Assert.IsTrue(SaveSystem.SaveCheckpoint(point.SpotId), "a checkpoint");
            string before = File.ReadAllText(SaveSystem.PathOf(SaveSystem.CheckpointSlot));
            DateTime at = File.GetLastWriteTimeUtc(SaveSystem.PathOf(SaveSystem.CheckpointSlot));
            yield return new WaitForSecondsRealtime(1.1f); // a new write would get a new time
            health.SetHealth(33f);
            Assert.IsTrue(SaveSystem.SaveManual(2, point.SpotId), "saved in slot 2");
            Assert.AreEqual(before, File.ReadAllText(SaveSystem.PathOf(SaveSystem.CheckpointSlot)), "the manual save leaves slot 0 as it was");
            Assert.AreEqual(at, File.GetLastWriteTimeUtc(SaveSystem.PathOf(SaveSystem.CheckpointSlot)), "slot 0 is not written again");

            int applied = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(2), "the load of slot 2 starts");
            yield return WaitUntil(() => SaveSystem.Applies > applied, 10f);
            yield return Room();
            Assert.AreEqual(33f, health.CurrentHealth, 0.5f, "the HP of slot 2");
            Assert.AreEqual(before, File.ReadAllText(SaveSystem.PathOf(SaveSystem.CheckpointSlot)), "the load leaves slot 0 as it was");
            Assert.AreEqual(at, File.GetLastWriteTimeUtc(SaveSystem.PathOf(SaveSystem.CheckpointSlot)), "the load does not write slot 0");
            Assert.IsTrue(SaveSystem.CheckpointAvailable, "the checkpoint of the same game stays the death's checkpoint");
            Assert.AreEqual(61f, SaveSystem.Read(SaveSystem.CheckpointSlot).player.health, 0.5f, "the checkpoint has the HP of the checkpoint");
            Debug.Log($"[DeathMenuSaveTests] manual: slot 0 unchanged after a save and a load (written {at:HH:mm:ss.fff}), checkpoint hp {SaveSystem.Read(0).player.health}, slot 2 hp {health.CurrentHealth}");
        }

        [UnityTest]
        public IEnumerator ACheckpoint_WritesSlotZero_AndOnlySlotZero()
        {
            Assert.IsFalse(SaveSystem.Exists(SaveSystem.CheckpointSlot));
            Assert.IsTrue(SaveSystem.SaveCheckpoint("Checkpoint_Training"), "the checkpoint saves");
            Assert.IsTrue(SaveSystem.Exists(SaveSystem.CheckpointSlot), "slot 0 is written");
            Assert.AreEqual("Checkpoint_Training", SaveSystem.Read(SaveSystem.CheckpointSlot).spot);
            for (int slot = 1; slot <= SaveSystem.ManualSlots; slot++)
                Assert.IsFalse(SaveSystem.Exists(slot), $"slot {slot} is not written by a checkpoint");
            Assert.IsTrue(SaveSystem.CheckpointAvailable, "a death can restart there");
            Debug.Log("[DeathMenuSaveTests] checkpoint: slot 0 written, slots 1 to 3 empty");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheDeathMenu_ShowsTheThreeChoices_AndTheSlotList_ThenRestartsFromThePickedSlot()
        {
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsTrue(SaveSystem.SaveCheckpoint(point.SpotId), "a checkpoint");
            health.SetHealth(42f);
            Assert.IsTrue(SaveSystem.SaveManual(2, point.SpotId), "a save in slot 2");

            DeathMenuUI screen = null;
            yield return Die(s => screen = s);
            Assert.AreEqual("Restart from the latest checkpoint or from a save, or return to the menu.", DeathMenuUI.Subtitle, "the line under the title (§3.6)");
            CollectionAssert.AreEqual(new[] { "Restart from latest checkpoint", "Restart from a save", "Main Menu" }, screen.MenuLines, "the three choices (§3.6)");
            Assert.AreEqual("RESTART FROM LATEST CHECKPOINT", screen.LineShown(0), "the line on screen, Arkham style");
            Assert.AreEqual("RESTART FROM A SAVE", screen.LineShown(1));
            Assert.AreEqual("MAIN MENU", screen.LineShown(2));
            Assert.IsTrue(screen.SaveLinePickable, "a slot holds a save: the player can pick the line");

            screen.OpenSlotList();
            yield return null;
            SaveMenuUI list = SaveMenuUI.Instance;
            Assert.IsTrue(screen.SlotListOpen, "the slot list opens");
            Assert.AreEqual("RESTART FROM A SAVE", list.TitleShown, "its title (§3.6)");
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, list.Slots, "the three save slots only, no checkpoint");
            Assert.AreEqual("SLOT 1   - EMPTY -", list.RowText(0), "an empty slot");
            StringAssert.StartsWith("SLOT 2   TrainingRoom   ", list.RowText(1), "a used slot reads as in LOAD GAME");
            Assert.AreEqual("SLOT 3   - EMPTY -", list.RowText(2));
            Debug.Log($"[DeathMenuSaveTests] the list: '{list.RowText(0)}' | '{list.RowText(1)}' | '{list.RowText(2)}'");

            list.Choose(0); // an empty slot
            yield return null;
            Assert.IsTrue(screen.SlotListOpen, "an empty slot cannot be picked");
            Assert.AreEqual(-1, screen.RestartedFromSlot);

            list.Close(); // Back
            yield return null;
            Assert.IsFalse(screen.SlotListOpen, "Back closes the list");
            Assert.IsTrue(screen.MenuOpen, "Back returns to the death menu");
            Assert.IsTrue(GameManager.Instance.IsGameOver, "still the death screen");

            screen.OpenSlotList();
            yield return null;
            int applied = SaveSystem.Applies;
            string checkpoint = File.ReadAllText(SaveSystem.PathOf(SaveSystem.CheckpointSlot));
            list.Choose(1); // slot 2
            Assert.AreEqual(2, screen.RestartedFromSlot, "the restart from slot 2");
            yield return WaitUntil(() => SaveSystem.Applies > applied, 10f);
            yield return Room();
            Assert.AreEqual(42f, health.CurrentHealth, 0.5f, "the HP of slot 2, not of the checkpoint");
            Assert.AreEqual(checkpoint, File.ReadAllText(SaveSystem.PathOf(SaveSystem.CheckpointSlot)), "the restart from a save leaves slot 0 alone");
            Debug.Log($"[DeathMenuSaveTests] restarted from slot 2: hp {health.CurrentHealth}");
        }

        [UnityTest]
        public IEnumerator TheDeathMenu_WithNoSaves_ReadsNoSavesYet_AndTheBeginning()
        {
            DeathMenuUI screen = null;
            yield return Die(s => screen = s);
            CollectionAssert.AreEqual(new[] { "Restart from the beginning", "Restart from a save (no saves yet)", "Main Menu" }, screen.MenuLines, "no checkpoint and no save (§3.6)");
            Assert.AreEqual("RESTART FROM A SAVE (NO SAVES YET)", screen.LineShown(1));
            Assert.IsFalse(screen.SaveLinePickable, "the player cannot pick it");
            screen.OpenSlotList();
            yield return null;
            Assert.IsFalse(screen.SlotListOpen, "no slot list opens");
            Debug.Log($"[DeathMenuSaveTests] no saves: {string.Join(" | ", screen.MenuLines)}");
        }

        /// <summary>Round 375: after a load of a slot of another game and a death before the first checkpoint, "Restart
        /// from the beginning" starts the level clean, with none of the loaded save's story flags.</summary>
        [UnityTest]
        public IEnumerator ALoadOfASlotOfAnotherGame_DoesNotUseTheCheckpoint_AndTheBeginningIsClean()
        {
            const string flag = "test_flag_of_the_loaded_save";
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            StoryFlags.Raise(flag);
            health.SetHealth(27f);
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId), "a save of the old game, with a story flag");
            StoryFlags.Drop(flag);
            SaveSystem.NewGame();
            Assert.IsTrue(SaveSystem.SaveCheckpoint(point.SpotId), "a checkpoint of the new game");
            Assert.AreNotEqual(SaveSystem.Read(1).game, SaveSystem.Read(SaveSystem.CheckpointSlot).game, "two games");
            int applied = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(1));
            yield return WaitUntil(() => SaveSystem.Applies > applied, 10f);
            yield return Room();
            Assert.IsTrue(StoryFlags.Has(flag), "the load gives back the save's flag");
            Assert.IsFalse(SaveSystem.CheckpointAvailable, "a death never restarts into another playthrough");
            Assert.IsTrue(SaveSystem.LoadedThisGame);

            DeathMenuUI screen = null;
            yield return Die(s => screen = s);
            Assert.AreEqual("Restart from the beginning", screen.MenuLines[0], "no checkpoint of this game");
            float played = SaveSystem.PlaySeconds;
            applied = SaveSystem.Applies;
            screen.PickFirstLine();
            yield return WaitUntil(() => !GameManager.Instance.IsGameOver, 5f);
            yield return Room();
            yield return null;
            Debug.Log($"[DeathMenuSaveTests] clean beginning: flag {StoryFlags.Has(flag)}, hp {health.CurrentHealth}, play {SaveSystem.PlaySeconds:0.0}s (was {played:0.0}s), applies {SaveSystem.Applies - applied}, flags [{string.Join(",", StoryFlags.All)}]");
            Assert.AreEqual("TrainingRoom", SceneManager.GetActiveScene().name, "the same level");
            Assert.IsFalse(StoryFlags.Has(flag), "none of the loaded save's story flags");
            Assert.AreEqual(applied, SaveSystem.Applies, "no save is applied: the level as a new game starts it");
            Assert.Greater(health.CurrentHealth, 27.5f, "not the HP of the loaded save");
            Assert.Less(SaveSystem.PlaySeconds, 5f, "the play time starts again");
            Assert.IsFalse(SaveSystem.LoadedThisGame, "a new game now");
            Assert.IsTrue(SaveSystem.Exists(SaveSystem.CheckpointSlot), "the checkpoint file of the other game stays");
            Assert.IsFalse(SaveSystem.CheckpointAvailable, "and it is still not of this game");
        }

        [UnityTest]
        public IEnumerator ANewGame_ClearsTheCheckpointSlot_AndKeepsTheSaves()
        {
            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsTrue(SaveSystem.SaveCheckpoint(point.SpotId));
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId));
            GameManager.Instance.LoadMainMenu();
            yield return WaitUntil(() => GameManager.Instance.IsInMenu && UnityEngine.Object.FindFirstObjectByType<MainMenuUI>() != null, 10f);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(SaveSystem.Exists(SaveSystem.CheckpointSlot), "the menu alone keeps the file (CONTINUE)");
            MainMenuUI main = UnityEngine.Object.FindFirstObjectByType<MainMenuUI>();
            // START, as the button does it (batch runs do not ask about the tutorial).
            MethodInfo start = typeof(MainMenuUI).GetMethod("OnStartClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(start, "MainMenuUI.OnStartClicked");
            start.Invoke(main, null);
            Assert.IsTrue(main.IntroRunning, "the new game starts");
            Assert.IsFalse(SaveSystem.Exists(SaveSystem.CheckpointSlot), "a new game clears the checkpoint slot (round 319)");
            Assert.IsFalse(SaveSystem.HasSessionCheckpoint);
            Assert.IsTrue(SaveSystem.Exists(1), "the save slots stay");
            Debug.Log("[DeathMenuSaveTests] new game: slot 0 cleared, slot 1 kept");
            // Round 532: the level loads from START, behind the intro. The test stops it: the level starts, then the menu loads.
            GlorifiedBody.UI.LoadingScreen.AbortNewGame();
            yield return WaitUntil(() => !GlorifiedBody.UI.LoadingScreen.Busy && SceneManager.GetActiveScene().name == "Main_Menu"
                && GameManager.Instance.IsInMenu, 90f);
            Assert.AreEqual("Main_Menu", SceneManager.GetActiveScene().name, "back in the menu");
        }

        // ── Helpers ───────────────────────────────────────────────────

        private IEnumerator Die(Action<DeathMenuUI> found)
        {
            health.SetInvulnerable(false);
            health.SetSecondWindEnabled(false);
            health.Kill();
            yield return WaitUntil(() => GameManager.Instance.IsGameOver, 5f);
            Assert.IsTrue(GameManager.Instance.IsGameOver, "she died");
            yield return null;
            yield return null;
            DeathMenuUI screen = UnityEngine.Object.FindFirstObjectByType<DeathMenuUI>();
            Assert.IsNotNull(screen, "the death screen");
            found(screen);
        }

        private IEnumerator Room()
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            health = lucy.GetComponentInChildren<Health>();
            health.SetInvulnerable(true); // the shooting dummy must not change her HP between the steps
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
