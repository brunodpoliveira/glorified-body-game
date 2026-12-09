#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using GlorifiedBody.Audio;
using GlorifiedBody.Automation;
using GlorifiedBody.Boss;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The challenge mode (round 378, DEMO_PLAN §13b): the menu steps (map, outfit, loadout, START), the mode on Act1 (every power, no
    /// SHORT, every door open, no save), each outfit with its slots and its loadout, the clock (it starts at her first move and
    /// stops at the end), a kill, the waves, the end at the last kill, the result on disk and the best result kept. The music of a
    /// run is the guitar track (rounds 662, 666 and 681), in every room of the map, the Dining Hall set piece aside.
    /// The scene: Act1 (Act1World.BuildAll). Batch: tools/unity.sh test playmode ChallengeTests.
    /// </summary>
    public class ChallengeTests
    {
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_challenge_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            ChallengeMode.Requested = false;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (pad != null) { pad.ReleaseAll(); GameInput.ClearBotSource(pad); pad = null; }
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            ChallengeMode.Requested = false;
            ChallengeMode.ReturnToMenu = false;
            Time.timeScale = 1f;
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheMenuSteps_ThenTheRun_EveryPowerUnlocked_NoShort_EveryDoorOpen_NoSave_TheGuardOutfitAndItsLoadout()
        {
            // The main menu: CHALLENGE on the row, then the map, the outfit and the loadout.
            Button entry = ButtonWithLabel("CHALLENGE");
            Assert.IsNotNull(entry, "CHALLENGE on the main menu row");
            entry.onClick.Invoke();
            yield return null;
            ChallengeMenuUI screens = UnityEngine.Object.FindFirstObjectByType<MainMenuUI>().ChallengeMenu;
            Assert.IsTrue(screens.IsVisible && screens.Current == ChallengeMenuUI.Step.Map, "the map step first");
            screens.PickMap(ChallengeMode.MapId);
            Assert.AreEqual(ChallengeMenuUI.Step.Outfit, screens.Current);
            screens.PickOutfit("guard");
            Assert.AreEqual(ChallengeMenuUI.Step.Loadout, screens.Current);
            Assert.AreEqual(8, screens.Slots, "the guard: 8 slots");
            Assert.AreEqual(8, screens.Setup.Total, "the default loadout fills the slots");
            Assert.IsFalse(screens.Change(DrugType.Nalcon, 1), "no more than the slots");
            Assert.IsTrue(screens.Change(DrugType.NalconMind, -1));
            Assert.IsTrue(screens.Change(DrugType.Nalcon, 1));
            Assert.IsFalse(screens.Change(DrugType.NalconMind, -1), "no count under 0");
            int[] picked = (int[])screens.Setup.loadout.Clone();
            // Back to the map and forward again: the same outfit keeps its loadout.
            screens.Back();
            screens.Back();
            Assert.AreEqual(ChallengeMenuUI.Step.Map, screens.Current);
            screens.PickMap(ChallengeMode.MapId);
            screens.PickOutfit("guard");
            CollectionAssert.AreEqual(picked, screens.Setup.loadout, "the loadout stays");
            Debug.Log($"[ChallengeTests] the pick: guard, '{screens.Setup.Words()}'");
            screens.StartRun();

            ChallengeRun run = null;
            yield return LoadRun(r => run = r);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            DrugInventory drugs = lucy.GetComponent<DrugInventory>();
            Health health = lucy.GetComponentInChildren<Health>();
            Assert.IsTrue(ChallengeMode.Active, "the mode is on");
            Assert.AreEqual("guard", run.Setup.outfit);
            Assert.AreEqual("guard", stats.Outfit.outfitId, "she wears the guard uniform");
            Assert.AreEqual(8, items.Capacity, "the guard: 8 slots");
            foreach (DrugType t in ChallengeMode.LoadoutTypes) Assert.AreEqual(picked[(int)t], drugs.Count(t), $"the loadout: {t}");
            Assert.AreEqual(0, drugs.Count(DrugType.Red), "no SHORT capsule");
            Assert.AreEqual(8, items.UsedSlots, "the slots full");
            Assert.AreEqual(health.MaxHealth, health.CurrentHealth, 0.01f, "her HP full");

            // Every power.
            Assert.IsTrue(PsychicPowers.EdgarUnlocked && PsychicPowers.SargonUnlocked && PsychicPowers.EstateUnlocked, "mk_edgar, mk_sargon, mk_estate unlocked");
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            foreach (PowerKind kind in new[] { PowerKind.Domination, PowerKind.Sargon, PowerKind.Estate })
            {
                int index = Enumerable.Range(0, powers.Powers.Count).FirstOrDefault(i => powers.Powers[i].kind == kind);
                powers.Select(index);
                Assert.AreEqual(kind, powers.Selected.kind, $"{kind} can be selected");
            }
            powers.Select(0);
            Assert.AreEqual(PsychicStats.MaxNalcon, stats.Mk(PowerKind.Blast), 0.01f, "the bars full");

            // No SHORT.
            Assert.IsTrue(PsychicStats.NoShort);
            stats.AddShort(60f);
            stats.NotifyKill("soldier_rifle");
            Assert.AreEqual(0f, stats.Short, 0.001f, "the SHORT bar stays at 0");

            // Every door open, no script, no cutscene, no save.
            int locked = 0, glass = 0, fire = 0;
            foreach (LockedDoor d in UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) { Assert.IsTrue(d.IsOpen, $"{d.name} open"); locked++; }
            foreach (GlassDoor d in UnityEngine.Object.FindObjectsByType<GlassDoor>(FindObjectsSortMode.None)) { Assert.IsTrue(d.IsOpen || d.IsBroken, $"{d.name} open"); glass++; }
            foreach (FireDoor d in UnityEngine.Object.FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) { Assert.AreNotEqual(FireDoor.State.Jammed, d.Current, $"{d.name} not jammed"); fire++; }
            Debug.Log($"[ChallengeTests] doors: {locked} locked doors, {glass} glass doors, {fire} fire doors open ({ChallengeMode.Doors} in the mode); scripts off {ChallengeMode.Scripts}; save machines off {ChallengeMode.SaveMachines}; held figures awake {ChallengeMode.HeldReleased}; map rooms {ChallengeMode.MapRooms.Count}, island figures off {ChallengeMode.IslandFigures}");
            Assert.Greater(locked + glass + fire, 0, "the level has doors");
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<ScriptedSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(s => !s.enabled), "no story beat");
            Assert.IsFalse(CutscenePlayer.IsPlaying, "no cutscene");
            Assert.IsFalse(UnityEngine.Object.FindObjectsByType<UprightRestraint>(FindObjectsSortMode.None).Any(r => r.Holding), "she is free");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<SavePoint>(FindObjectsSortMode.None).Length, "no save machine");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<CheckpointPoint>(FindObjectsSortMode.None).Length, "no checkpoint");
            Assert.IsFalse(SaveSystem.SaveCheckpoint("challenge"), "no checkpoint save");
            Assert.IsFalse(SaveSystem.SaveManual(1, "challenge"), "no manual save");
            Assert.IsFalse(SaveSystem.Exists(SaveSystem.CheckpointSlot) || SaveSystem.Exists(1), "no save file");
            Assert.IsTrue(ChallengeMode.MapRooms.Contains("H1") && ChallengeMode.MapRooms.Contains("G2") && ChallengeMode.MapRooms.Contains("G18"), "the Hold, the main hall and the Dining Hall are in the map");

            // The guitar track (rounds 662, 666 and 681): every act 1 key of the map plays _guitar in a run, and it plays now.
            MusicDirector music = MusicDirector.Instance;
            Assert.AreEqual(MusicDirector.GuitarKey, music.MusicKey, $"the run plays the guitar (her room key {music.RoomKey})");
            foreach (string key in MusicDirector.AfterHallKeys)
                Assert.AreEqual(MusicDirector.GuitarKey, MusicDirector.TrackKey(key, "G2"), $"the key {key} in a run");
            yield return WaitUntil(() => music.TrackFrom == MusicDirector.GuitarKey && music.CurrentClip != null, MusicDirector.FadeSeconds + 5f);
            Assert.AreEqual(MusicDirector.GuitarKey, music.TrackFrom, $"the guitar sounds ({music.State}, {(music.CurrentClip != null ? music.CurrentClip.name : "no clip")})");
            Assert.IsFalse(music.CurrentIsPlaceholder);
            Assert.AreEqual(2.0, music.CurrentBarSeconds, 1e-12, "on its own 120 BPM grid");

            // The pause menu: RETRY and QUIT.
            GameManager.Instance.Pause();
            yield return null;
            yield return null;
            Assert.IsNotNull(ButtonWithLabel("RETRY"), "RETRY in the pause menu");
            Assert.IsNotNull(ButtonWithLabel("QUIT"), "QUIT in the pause menu");
            GameManager.Instance.Resume();
        }

        [UnityTest]
        public IEnumerator EachOutfit_ItsSlotsAndLoadout_TheClockStartsAtHerFirstMove_StopsAtHerDeath_AndRetryStartsAgain()
        {
            Assert.AreEqual(4, ChallengeMode.Slots("nude"), "bare: 4 slots");
            Assert.AreEqual(8, ChallengeMode.Slots("guard"), "guard: 8 slots");
            Assert.AreEqual(14, ChallengeMode.Slots("heavy_armour"), "heavy armour: 14 slots (a lot more than the guard)");

            ChallengeMode.Chosen = ChallengeMode.Setup.For("nude");
            ChallengeMode.Requested = true;
            GameManager.Instance.LoadLevel(ChallengeMode.Scene);
            ChallengeRun run = null;
            yield return LoadRun(r => run = r);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.AreEqual("nude", lucy.GetComponent<PsychicStats>().Outfit.outfitId);
            Assert.AreEqual(4, lucy.GetComponent<ItemInventory>().Capacity, "bare: 4 slots");
            Assert.AreEqual(4, lucy.GetComponent<DrugInventory>().Total, "bare: the default loadout of 4");

            // The clock waits, then starts at her first move.
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(run.Started, "no move, no clock");
            Assert.AreEqual(0f, run.Seconds, "the clock at 0");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            pad.SetHeld(InputManager.GameAction.Forward, true); // the W key
            yield return WaitUntil(() => run.Started, 4f);
            Assert.IsTrue(run.Started, "her first move starts the clock");
            yield return new WaitForSeconds(0.6f);
            pad.ReleaseAll();
            Assert.Greater(run.Seconds, 0.3f, "the clock runs");
            Debug.Log($"[ChallengeTests] the clock after the move: {run.Seconds:0.00} s");

            // Her death ends the run: the clock stops, the result is on disk, the result screen and not the death screen.
            Health health = lucy.GetComponentInChildren<Health>();
            health.SetInvulnerable(false);
            health.Kill();
            yield return WaitUntil(() => run.Finished, 2f);
            Assert.IsTrue(run.Finished && !run.Cleared, "her death ends the run");
            float stopped = run.Seconds;
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(stopped, run.Seconds, 0.0001f, "the clock stopped");
            ChallengeResult best = ChallengeRecords.Best(ChallengeMode.MapId, "nude");
            Assert.IsNotNull(best, "the result is on disk");
            Assert.IsFalse(best.cleared);
            Assert.AreEqual(stopped, best.seconds, 0.001f);
            yield return WaitUntil(() => GameManager.Instance.IsGameOver, 10f);
            ChallengeResultUI result = UnityEngine.Object.FindFirstObjectByType<ChallengeResultUI>();
            yield return WaitUntil(() => result != null && result.IsVisible, 3f);
            Assert.IsTrue(result != null && result.IsVisible, "the result screen");
            GameObject death = GameObject.Find("DeathMenuUICanvas");
            Assert.IsTrue(death == null || !death.activeInHierarchy, "no death screen in the mode");
            Debug.Log($"[ChallengeTests] the result at her death: {result.Value("TIME")}, kills {result.Value("KILLS")}, grade {result.Value("GRADE")}");

            // RETRY with the heavy armour: a new run, 14 slots, the clock at 0.
            ChallengeRun.Restart(ChallengeMode.Setup.For("heavy_armour"));
            ChallengeRun again = null;
            yield return LoadRun(r => again = r, previous: run);
            lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.AreEqual("heavy_armour", lucy.GetComponent<PsychicStats>().Outfit.outfitId, "she wears the heavy armour");
            Assert.AreEqual(14, lucy.GetComponent<ItemInventory>().Capacity, "heavy armour: 14 slots");
            Assert.AreEqual(14, lucy.GetComponent<DrugInventory>().Total, "heavy armour: the default loadout of 14");
            Assert.IsFalse(again.Started || again.Finished, "a new run");
            Assert.AreEqual(0, again.Kills);
            Assert.AreEqual(0f, again.Seconds);
            Assert.IsTrue(PsychicPowers.SargonUnlocked && PsychicStats.NoShort, "the mode again after the retry");
        }

        [UnityTest]
        public IEnumerator AKillCounts_TheWavesCome_TheLastKillEndsTheRun_TheResultIsSaved_AndTheBestIsKept()
        {
            ChallengeMode.Chosen = ChallengeMode.Setup.For("guard");
            ChallengeMode.Requested = true;
            GameManager.Instance.LoadLevel(ChallengeMode.Scene);
            ChallengeRun run = null;
            yield return LoadRun(r => run = r);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Health health = lucy.GetComponentInChildren<Health>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();

            // The damage and the MK count.
            float hurt = run.DamageTaken;
            health.TakeDamage(10f);
            Assert.AreEqual(10f, run.DamageTaken - hurt, 0.01f, "the damage taken counts");
            float mk = run.MkUsed;
            Assert.IsTrue(stats.TrySpendMk(PowerKind.Blast, 20f));
            Assert.AreEqual(PsychicStats.CostOf(20f), run.MkUsed - mk, 0.01f, "the MK used counts");
            health.SetInvulnerable(true);

            run.StartClock();
            yield return new WaitForSeconds(0.6f);
            int posts = run.Alive;
            Debug.Log($"[ChallengeTests] the enemies at their posts: {posts}, still to come {run.Coming}");
            Assert.Greater(posts, 5, "the enemies of act 1 at their posts");

            // A kill counts.
            DummyShooter first = UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)
                .Where(g => !g.GetComponent<Health>().IsDead)
                .OrderBy(g => Vector3.Distance(g.transform.position, lucy.transform.position)).First();
            first.GetComponent<Health>().Kill();
            yield return null;
            yield return null;
            Assert.AreEqual(1, run.Kills, $"the kill of {first.name} counts");
            Assert.AreEqual(posts - 1, run.Alive);

            // The waves of the response team.
            for (int i = 0; i < ChallengeRun.WaveCount; i++)
            {
                int before = run.WavesCalled;
                run.CallWave();
                yield return WaitUntil(() => run.WavesCalled > before, 5f);
                Assert.AreEqual(before + 1, run.WavesCalled, $"wave {before + 1} comes");
            }
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[ChallengeTests] after the waves: {run.Alive} alive, {run.Enemies} enemies");
            Assert.GreaterOrEqual(run.Alive, posts - 1 + ChallengeRun.WaveCount * ChallengeRun.WaveKinds.Length, "the waves are in the level");
            Assert.IsFalse(run.Finished, "the run goes on");

            // Every enemy down: the run ends at the last kill, cleared.
            float t0 = Time.realtimeSinceStartup;
            while (!run.Finished && Time.realtimeSinceStartup - t0 < 40f)
            {
                foreach (DummyShooter gun in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None))
                {
                    Health h = gun.GetComponent<Health>();
                    if (!h.IsDead) h.Kill();
                }
                foreach (BrainNode node in UnityEngine.Object.FindObjectsByType<BrainNode>(FindObjectsSortMode.None)) if (!node.IsDead) node.Health.Kill();
                yield return new WaitForSeconds(0.3f);
            }
            Debug.Log($"[ChallengeTests] the end: {ChallengeRecords.Clock(run.Seconds)}, kills {run.Kills}/{run.Enemies}, damage {run.DamageTaken:0}, MK {run.MkUsed:0}, grade {run.Result?.grade}");
            Assert.IsTrue(run.Finished && run.Cleared, "the last kill ends the run");
            Assert.AreEqual(0, run.Alive);
            Assert.AreEqual(run.Enemies, run.Kills, "every enemy counted");
            float stopped = run.Seconds;
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(stopped, run.Seconds, 0.0001f, "the clock stopped at the end");
            yield return WaitUntil(() => GameManager.Instance.IsLevelComplete, 5f);
            ChallengeResultUI result = UnityEngine.Object.FindFirstObjectByType<ChallengeResultUI>();
            yield return WaitUntil(() => result != null && result.IsVisible, 3f);
            Assert.IsTrue(result != null && result.IsVisible, "the result screen");
            Assert.AreEqual($"{run.Kills} / {run.Enemies}", result.Value("KILLS"));
            Assert.AreEqual("NEW BEST", result.Value("BEST"));

            // The result on disk, and the best kept.
            Assert.IsTrue(File.Exists(ChallengeRecords.PathOf), "the file beside the saves");
            ChallengeResult best = ChallengeRecords.Best(ChallengeMode.MapId, "guard");
            Assert.IsTrue(best != null && best.cleared);
            Assert.AreEqual(stopped, best.seconds, 0.001f);
            Assert.AreEqual(run.Kills, best.kills);
            Assert.AreEqual(run.DamageTaken, best.damage, 0.01f);
            var slower = new ChallengeResult { map = ChallengeMode.MapId, outfit = "guard", seconds = best.seconds + 100f, kills = best.kills, enemies = best.enemies, cleared = true, maxHp = 150f };
            Assert.IsFalse(ChallengeRecords.Submit(slower), "a slower clear is not the best");
            var down = new ChallengeResult { map = ChallengeMode.MapId, outfit = "guard", seconds = 1f, kills = 1, enemies = best.enemies, cleared = false, maxHp = 150f };
            Assert.IsFalse(ChallengeRecords.Submit(down), "a death is not better than a clear");
            Assert.AreEqual(best.seconds, ChallengeRecords.Best(ChallengeMode.MapId, "guard").seconds, 0.001f, "the best stays");
            var faster = new ChallengeResult { map = ChallengeMode.MapId, outfit = "guard", seconds = Mathf.Max(0.5f, best.seconds - 0.25f), kills = best.kills, enemies = best.enemies, cleared = true, maxHp = 150f };
            Assert.IsTrue(ChallengeRecords.Submit(faster), "a faster clear is the new best");
            Assert.AreEqual(faster.seconds, ChallengeRecords.Best(ChallengeMode.MapId, "guard").seconds, 0.001f);
            Assert.IsNull(ChallengeRecords.Best(ChallengeMode.MapId, "nude"), "one best for each outfit");
            Assert.AreEqual(4, ChallengeRecords.Runs, "every run counted");

            // The grade (PROPOSED): by the par time of the map (20 minutes) and the damage.
            ChallengeResult G(bool clear, float s, float dmg, int kills = 10) => new ChallengeResult { map = ChallengeMode.MapId, cleared = clear, seconds = s, damage = dmg, maxHp = 100f, kills = kills, enemies = 10 };
            Assert.AreEqual("S", ChallengeRecords.Grade(G(true, 600f, 50f)));
            Assert.AreEqual("A", ChallengeRecords.Grade(G(true, 600f, 150f)));
            Assert.AreEqual("A", ChallengeRecords.Grade(G(true, 1100f, 0f)));
            Assert.AreEqual("B", ChallengeRecords.Grade(G(true, 1700f, 0f)));
            Assert.AreEqual("C", ChallengeRecords.Grade(G(true, 2000f, 0f)));
            Assert.AreEqual("D", ChallengeRecords.Grade(G(false, 100f, 0f, 6)));
            Assert.AreEqual("E", ChallengeRecords.Grade(G(false, 100f, 0f, 2)));
        }

        // ── Helpers ────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Waits for Act1 in the mode and its run ready (the outfit and the loadout on her).</summary>
        private static IEnumerator LoadRun(Action<ChallengeRun> found, ChallengeRun previous = null)
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == ChallengeMode.Scene && GameManager.Instance.IsPlaying
                && ChallengeRun.Instance != null && ChallengeRun.Instance != previous && ChallengeRun.Instance.Ready, 90f);
            Assert.AreEqual(ChallengeMode.Scene, SceneManager.GetActiveScene().name, "Act1 loads (Act1World.BuildAll)");
            Assert.IsNotNull(ChallengeRun.Instance, "the run");
            Assert.IsTrue(ChallengeRun.Instance.Ready, "the outfit and the loadout on her");
            found(ChallengeRun.Instance);
        }

        private static Button ButtonWithLabel(string label)
        {
            foreach (Button b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && b.GetComponentsInChildren<Text>(true).Any(t => t.text == label)) return b;
            return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
