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
using GlorifiedBody.Audio;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The game-over music (Bruno, 2026-12-01, round 556: "on game over screen music continues playting and through the
    /// loading screen as well"). The rule: the death screen is silent except the sting, and the loading screen after a
    /// death is silent until the level's own music starts in play. In Act1: a death in the Dining Hall set piece (G18),
    /// then "Restart from latest checkpoint"; a death in a plain fight (combat state), then "Restart from the beginning";
    /// a death with no fight. Each step measures every music source of the director (its level = the volume, which has
    /// the Music slider in it; a source counts only while it plays and the listener hears it) and the room tone.
    /// Batch: tools/unity.sh test playmode GameOverMusicTests.
    /// </summary>
    public class GameOverMusicTests
    {
        private const string World = "Act1";
        /// <summary>A source this quiet or less is silent.</summary>
        private const float Silent = 0.01f;
        /// <summary>The game-over screen: measured for this long (the screen reloads by itself at DeathMenuUI.MinSeconds).</summary>
        private const float ScreenSeconds = 4.5f;
        /// <summary>The music may fade out for this long after the game-over screen opens; then it is silent.</summary>
        private const float DeathFade = 1f;

        private GameObject lucy;
        private Health health;
        /// <summary>The faults of a test: each step measures to its end, the test fails at its end with all of them.</summary>
        private readonly List<string> faults = new List<string>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            faults.Clear();
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_gameover_music_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            SaveSystem.NewGame();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            MusicDirector.Hold(null);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator DeathInTheDiningHallSetPiece_TheScreenAndTheCheckpointLoadAreSilent()
        {
            yield return Act1();
            // A checkpoint where she stands now (the box of a CheckpointPoint saves the same way, with its own spot id).
            Assert.IsTrue(SaveSystem.SaveCheckpoint(SaveSystem.PoseSpot(lucy.transform.position, lucy.transform.eulerAngles.y)), "a checkpoint");

            Room g18 = Room.Of("G18");
            lucy.GetComponent<GlorifiedBody.Player.TankController>().Teleport(g18.transform.position + new Vector3(36.3f, 0f, 3f), 90f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G18" && Squad().Length >= 6, 10f);
            SoldierBrain[] squad = Squad();
            Assert.GreaterOrEqual(squad.Length, 6, "the squad spawned");
            squad[0].Alert("test", callOthers: true);
            MusicDirector music = MusicDirector.Instance;
            yield return WaitUntil(() => music.SetPieceActive && music.State == MusicState.Score && music.CurrentClip != null
                                         && (music.CurrentClip.name == SetPieceMusic.Entry || music.CurrentClip.name == SetPieceMusic.FightLoop)
                                         && music.CurrentVolume > 0.1f, 15f);
            Assert.IsTrue(music.SetPieceActive, "the set piece plays");
            Assert.Greater(Level(out string before), 0.1f, "the set piece sounds before the death: " + before);
            Debug.Log($"[GameOverMusicTests] set piece before the death: {before}, slider {GameAudio.Volume(SoundChannel.Music):0.00}");

            yield return Death("set piece");
            int applied = SaveSystem.Applies;
            yield return Restart("set piece, checkpoint", DeathMenuUI.CheckpointLine);
            Assert.Greater(SaveSystem.Applies, applied, "the checkpoint was applied");
            // The level's own music starts in play.
            yield return WaitUntil(() => music.State != MusicState.Silent && music.CurrentVolume > 0.05f, 15f);
            Debug.Log($"[GameOverMusicTests] set piece, in play again: state {music.State}, clip {(music.CurrentClip != null ? music.CurrentClip.name : "none")}, level {music.CurrentVolume:0.00}, room {RoomTracker.CurrentId}");
            Assert.AreNotEqual(MusicState.Silent, music.State, "the level's music starts in play");
            Assert.IsFalse(music.SetPieceActive, "no set piece after the load");
            Assert.IsEmpty(faults, string.Join("; ", faults));
        }

        [UnityTest]
        public IEnumerator DeathInAFight_TheScreenAndTheLoadFromTheBeginningAreSilent()
        {
            yield return Act1();
            MusicDirector music = MusicDirector.Instance;
            // A fight as a hit makes it (MusicDirector.Threat: the same path as a hit of hers or on her), no hold.
            yield return WaitUntil(() =>
            {
                MusicDirector.Threat();
                return music.State == MusicState.Combat && !music.Crossfading && music.CurrentVolume > 0.1f;
            }, 15f);
            Assert.AreEqual(MusicState.Combat, music.State, "the combat state");
            Assert.Greater(Level(out string before), 0.1f, "the combat track sounds before the death: " + before);
            Debug.Log($"[GameOverMusicTests] fight before the death: {before}");

            yield return Death("fight");
            yield return Restart("fight, beginning", DeathMenuUI.BeginningLine);
            yield return WaitUntil(() => music.State != MusicState.Silent && music.CurrentVolume > 0.05f, 10f);
            Debug.Log($"[GameOverMusicTests] fight, in play again: state {music.State}, clip {(music.CurrentClip != null ? music.CurrentClip.name : "none")}, level {music.CurrentVolume:0.00}, game {GameManager.Instance.CurrentState}");
            Assert.IsEmpty(faults, string.Join("; ", faults));
        }

        [UnityTest]
        public IEnumerator DeathWithNoFight_TheScreenIsSilent()
        {
            yield return Act1();
            MusicDirector music = MusicDirector.Instance;
            yield return WaitUntil(() => music.State != MusicState.Silent && !music.Crossfading && music.CurrentVolume > 0.05f, 15f);
            Debug.Log($"[GameOverMusicTests] no fight before the death: state {music.State}, {Describe()}");
            yield return Death("no fight");
            Assert.IsEmpty(faults, string.Join("; ", faults));
        }

        // ── Steps ─────────────────────────────────────────────────────

        /// <summary>She dies; the game-over screen is measured for ScreenSeconds. After the death fade every music source is silent.</summary>
        private IEnumerator Death(string label)
        {
            health.SetInvulnerable(false);
            health.SetSecondWindEnabled(false);
            health.Kill();
            yield return WaitUntil(() => GameManager.Instance.IsGameOver, 10f);
            Assert.IsTrue(GameManager.Instance.IsGameOver, "she died");
            var samples = new List<Sample>();
            yield return Measure(samples, () => GameManager.Instance.IsGameOver, ScreenSeconds);
            float fade = DeathFade;
            float early = samples.Where(s => s.T < fade).Select(s => s.Music).DefaultIfEmpty(0f).Max();
            float late = samples.Where(s => s.T >= fade).Select(s => s.Music).DefaultIfEmpty(0f).Max();
            Debug.Log($"[GameOverMusicTests] {label}, game-over screen: {samples.Count} frames over {samples.LastOrDefault().T:0.00} s; music max {early:0.000} before {fade:0.0} s, {late:0.000} after; " +
                      $"room tone max {samples.Select(s => s.Tone).DefaultIfEmpty(0f).Max():0.000}; music state {MusicDirector.Instance.State}; timeline: {Timeline(samples)}");
            if (late >= Silent) faults.Add($"{label}: the game-over screen is not silent after {fade} s (the sting only): {late:0.000}");
        }

        /// <summary>The first line of the death menu; the loading screen is measured until play starts. Every music source is silent.</summary>
        private IEnumerator Restart(string label, string expectedLine)
        {
            DeathMenuUI screen = UnityEngine.Object.FindFirstObjectByType<DeathMenuUI>();
            Assert.IsNotNull(screen, "the death screen");
            Assert.AreEqual(expectedLine, screen.MenuLines[0], "the first line of the menu");
            if (GameManager.Instance.IsGameOver) screen.PickFirstLine();
            yield return WaitUntil(() => !GameManager.Instance.IsGameOver, 5f);
            var samples = new List<Sample>();
            // Until the level runs: in play, or in its opening cutscene (a restart from the beginning).
            yield return Measure(samples, () => !(InLevel() && !LoadingScreen.Busy && SceneManager.GetActiveScene().name == World), 240f);
            float max = samples.Select(s => s.Music).DefaultIfEmpty(0f).Max();
            Debug.Log($"[GameOverMusicTests] {label}, loading screen: {samples.Count} frames over {samples.LastOrDefault().T:0.00} s; music max {max:0.000}; " +
                      $"room tone max {samples.Select(s => s.Tone).DefaultIfEmpty(0f).Max():0.000}; timeline: {Timeline(samples)}");
            Assert.IsTrue(InLevel(), "the level runs again: " + GameManager.Instance.CurrentState);
            if (max >= Silent) faults.Add($"{label}: the loading screen after a death is not silent: {max:0.000}");
            yield return Freed();
        }

        // ── Measure ───────────────────────────────────────────────────

        private struct Sample
        {
            public float T, Music, Tone;
            public string What;
            public string State;
        }

        private static IEnumerator Measure(List<Sample> into, Func<bool> keepOn, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            var last = new Dictionary<AudioSource, int>();
            while (keepOn() && Time.realtimeSinceStartup - t0 < seconds)
            {
                float music = Level(out string what, last);
                MusicDirector md = MusicDirector.Instance;
                into.Add(new Sample
                {
                    T = Time.realtimeSinceStartup - t0, Music = music, Tone = ToneLevel(), What = what,
                    State = $"{(GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "-")}/{(md != null ? md.State.ToString() : "-")}",
                });
                yield return null;
            }
        }

        /// <summary>
        /// The loudest music source the listener hears now (its volume: the director sets it with the Music slider in it). With last
        /// (the play position of each source a frame before), a source counts only when its position moves: a source after a
        /// scheduled stop, or one scheduled for later, keeps isPlaying true but does not move. Batch Unity has no audio output, so
        /// GetOutputData reads 0 for every source and cannot tell.
        /// </summary>
        private static float Level(out string what, Dictionary<AudioSource, int> last = null)
        {
            MusicDirector md = MusicDirector.Instance;
            float max = 0f;
            var parts = new List<string>();
            if (md != null)
                foreach (AudioSource s in md.GetComponentsInChildren<AudioSource>(true))
                {
                    if (s.gameObject == md.gameObject || s.clip == null || !s.isPlaying) continue; // the room tone and the UI sit on the host itself
                    int at = s.timeSamples;
                    bool moves = last == null || !last.TryGetValue(s, out int before) || before != at;
                    if (last != null) last[s] = at;
                    float v = !AudioListener.pause || s.ignoreListenerPause ? s.volume : 0f;
                    if (!moves)
                    {
                        if (v > 0.001f) parts.Add($"{s.name}:{s.clip.name}:{v:0.000} (still)");
                        continue;
                    }
                    if (v > 0.001f) parts.Add($"{s.name}:{s.clip.name}:{v:0.000}");
                    max = Mathf.Max(max, v);
                }
            // Any other long clip that plays and is heard (a music source the director does not own).
            foreach (AudioSource s in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (s.clip == null || !s.isPlaying || s.clip.length < 20f) continue;
                if (md != null && (s.transform.IsChildOf(md.transform) || s.clip == md.RoomToneClip)) continue;
                float v = !AudioListener.pause || s.ignoreListenerPause ? s.volume : 0f;
                if (v > 0.001f) parts.Add($"other {s.name}:{s.clip.name}:{v:0.000}");
                max = Mathf.Max(max, v);
            }
            what = parts.Count > 0 ? string.Join(" ", parts) : "silent";
            return max;
        }

        private static float ToneLevel()
        {
            MusicDirector md = MusicDirector.Instance;
            if (md == null || md.RoomToneClip == null) return 0f;
            foreach (AudioSource s in md.GetComponents<AudioSource>())
                if (s.clip == md.RoomToneClip && s.isPlaying) return !AudioListener.pause || s.ignoreListenerPause ? s.volume : 0f;
            return 0f;
        }

        private static string Describe() { Level(out string what); return what; }

        /// <summary>One line each half second: the time, the game and music state, the level, the sources.</summary>
        private static string Timeline(List<Sample> samples)
        {
            var lines = new List<string>();
            float next = 0f;
            foreach (Sample s in samples)
            {
                if (s.T < next) continue;
                next = s.T + 0.5f;
                lines.Add($"{s.T:0.0}s {s.State} {s.Music:0.000} [{s.What}] tone {s.Tone:0.000}");
            }
            return string.Join(" | ", lines);
        }

        // ── Helpers ───────────────────────────────────────────────────

        private static bool InLevel() => GameManager.Instance.IsPlaying || GameManager.Instance.IsCutscene;

        private static SoldierBrain[] Squad()
        {
            GameObject team = GameObject.Find("Hall_Team");
            return team != null ? team.GetComponentsInChildren<SoldierBrain>().Where(s => s.name != "Hall_Power_Armour").ToArray() : new SoldierBrain[0];
        }

        /// <summary>Act1 from the menu, past the wake, free, invulnerable.</summary>
        private IEnumerator Act1()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying && !LoadingScreen.Busy, 240f);
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "Act1 loaded");
            yield return Freed();
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f && GameManager.Instance.IsPlaying;
            }, 20f);
        }

        private IEnumerator Freed()
        {
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(lucy, "she is in the level");
            health = lucy.GetComponentInChildren<Health>();
            health.SetInvulnerable(true);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
