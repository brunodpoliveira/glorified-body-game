#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Audio;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The music of the hybrid fight in W16 (CANON, round 713: T80 J1 b; the play rules of round 675, DEMO_PLAN §10.5c item 10), in the
    /// training room with the W16 files, a stand-in hybrid (a Sleeper) and a stand-in fire door. Her room comes from
    /// HybridFightMusic.RoomOverride. The four rules:
    /// 1. Her wake starts the entry at once (it opens on a hit), then the fight loop on the entry's last bar line (8 bars at 170 BPM).
    /// 2. It holds the music while she lives: the violin (and the act 1 track) stop, a threat does not bring the combat state.
    /// 3. Lucy in W11 behind the jammed door: the muffled loop plays in step with the loop; the door opens: clear again.
    /// 4. Her death: the end on the next bar line, the normal music on its last bar line, and never again. Lucy leaves W11: it fades out.
    /// 5. Round 714: Lucy comes back into W16 or W11 while the hybrid lives: it starts again from the entry; into W11 behind the jammed
    ///    door, muffled. Not while it plays.
    /// The real level: HybridFightMusicLevelTests. Batch: tools/unity.sh test playmode HybridFightMusicTests.
    /// </summary>
    public class HybridFightMusicTests
    {
        private const double OneSample = 1.0 / 48000.0;
        private const double ReadSlack = 0.08;
        private static double Bar170 => 240.0 / 170.0;
        private static readonly string[] HybridClips = { SetPieceMusic.Entry, SetPieceMusic.EntryMuffled, SetPieceMusic.FightLoop, SetPieceMusic.FightLoopMuffled, SetPieceMusic.End };

        private string room = HybridFightMusic.RoomId;
        private Sleeper hybrid;
        private FireDoor door;
        private HybridFightMusic rig;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<Health>().SetInvulnerable(true);
            StoryFlags.Drop(MusicDirector.HallWonFlag);
            room = HybridFightMusic.RoomId;
            HybridFightMusic.RoomOverride = () => room;

            // The stand-ins, far under the floor: the hybrid (no NavMesh there: it wakes and stands) and the fire door.
            var h = new GameObject("Test_Hybrid");
            h.transform.position = new Vector3(0f, -200f, 0f);
            h.AddComponent<Health>();
            hybrid = h.AddComponent<Sleeper>();
            var d = new GameObject(HybridFightMusic.DoorNames[0]);
            d.transform.position = new Vector3(0f, -220f, 0f);
            door = d.AddComponent<FireDoor>();
            rig = new GameObject("Test_Hybrid_Music").AddComponent<HybridFightMusic>();
            rig.hybrid = hybrid;
            rig.door = door;

            double dsp0 = AudioSettings.dspTime;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Greater(AudioSettings.dspTime, dsp0, "the audio clock runs");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HybridFightMusic.RoomOverride = null;
            MusicDirector.Hold(null);
            StoryFlags.Drop(MusicDirector.HallWonFlag);
            yield return null;
        }

        /// <summary>The wake (the stand-in has no NavMesh: its agent logs that it is off the mesh, which is expected here).</summary>
        private void Wake()
        {
            LogAssert.ignoreFailingMessages = true;
            hybrid.Wake();
        }

        [UnityTest]
        public IEnumerator Rules1And2_TheWakeStartsTheEntryAtOnce_TheLoopOnItsBarLine_AndItHoldsOverTheViolinAndTheCombatState()
        {
            MusicDirector music = MusicDirector.Instance;
            SetPieceMusic kit = rig.Kit;
            Assert.IsNotNull(kit, "Resources/Audio/Music/_setpiece/W16: tools/hybrid_music_import.sh");
            Assert.IsTrue(kit.StartNow, "the W16 entry starts at once");

            // The violin plays in its combat state (act 1 after the Dining Hall fight, round 681).
            RoomMusic[] keys = UnityEngine.Object.FindObjectsByType<RoomMusic>(FindObjectsSortMode.None);
            if (keys.Length == 0) keys = new[] { new GameObject("[Music]").AddComponent<RoomMusic>() };
            foreach (RoomMusic k in keys) k.Key = "public";
            StoryFlags.Raise(MusicDirector.HallWonFlag);
            music.EnterRoom(SceneManager.GetActiveScene());
            for (float t = 0f; t < MusicDirector.FadeSeconds + 0.5f; t += Time.unscaledDeltaTime) { MusicDirector.Threat(); yield return null; }
            Assert.AreEqual(MusicState.Combat, music.State);
            Assert.AreEqual(MusicDirector.ViolinKey, music.TrackFrom, "the violin plays before the wake");
            AudioClip violin = music.CurrentClip;

            // Asleep: nothing.
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(HybridFightMusic.Phase.Waiting, rig.Current, "no music before the wake");
            Assert.IsFalse(music.SetPieceActive);

            double asked = AudioSettings.dspTime;
            Wake();
            yield return null;
            yield return null;
            Assert.AreEqual(HybridFightMusic.Phase.Playing, rig.Current);
            Assert.AreEqual(HybridFightMusic.Key, music.SetPieceKey, "the W16 set piece");
            Assert.AreEqual(MusicState.Score, music.State);
            Assert.AreEqual(2, music.SetPieceLog.Count, string.Join(", ", music.SetPieceLog));
            double entry = music.SetPieceLog[0].At, fight = music.SetPieceLog[1].At;
            Assert.AreEqual(SetPieceMusic.Entry, music.SetPieceLog[0].Name);
            Assert.AreEqual(SetPieceMusic.FightLoop, music.SetPieceLog[1].Name);
            Assert.That(entry - asked, Is.InRange(MusicDirector.ScheduleLead - 1e-6, MusicDirector.ScheduleLead + 0.15), "the entry at once (the schedule lead), not on a violin bar line");
            Assert.AreEqual(8 * Bar170, fight - entry, OneSample, "the fight loop on the last bar line of the 8-bar entry");

            yield return WaitUntilDsp(entry + 0.5, () => MusicDirector.Threat());
            Assert.AreEqual(SetPieceMusic.Entry, music.CurrentClip.name);
            AssertPlaysFrom(music, entry, "the entry");
            Assert.AreEqual(MusicState.Score, music.State, "a threat does not bring the combat state back");
            AssertOnlyHybridPlays(music, "in the entry");
            Assert.IsFalse(music.GetComponentsInChildren<AudioSource>().Any(s => s.isPlaying && s.clip == violin), "the violin stopped");

            yield return WaitUntilDsp(fight + 0.3, () => MusicDirector.Threat());
            Assert.AreEqual(SetPieceMusic.FightLoop, music.CurrentClip.name);
            AssertPlaysFrom(music, fight, "the fight loop");
            AudioSource clear = Playing(music, SetPieceMusic.FightLoop), muffled = Playing(music, SetPieceMusic.FightLoopMuffled);
            Assert.IsNotNull(muffled, "the muffled twin runs with the loop");
            Assert.AreEqual(0f, muffled.volume, 1e-4f, "silent while she is in W16");
            Assert.Greater(clear.volume, 0f, "the loop sounds");
            AssertInStep(clear, muffled, "the twin");
            Assert.AreEqual(MusicState.Score, music.State, "the set piece holds the music in the fight");
            AssertOnlyHybridPlays(music, "in the fight loop");
            Debug.Log($"[HybridFightMusicTests] rules 1 and 2: the entry {entry - asked:0.000} s after the wake, the loop +{(fight - entry) / Bar170:0.000000} bars; the violin stopped, the state {music.State}");
        }

        [UnityTest]
        public IEnumerator Rule3_BehindTheJammedDoor_TheLoopPlaysMuffledInStep_AndClearWhenTheDoorOpens()
        {
            MusicDirector music = MusicDirector.Instance;
            Wake();
            yield return null;
            yield return null;
            double fight = music.SetPieceLog[1].At;
            yield return WaitUntilDsp(fight + 0.3);
            AudioSource clear = Playing(music, SetPieceMusic.FightLoop), muffled = Playing(music, SetPieceMusic.FightLoopMuffled);
            Assert.IsNotNull(clear);
            Assert.IsNotNull(muffled);

            room = HybridFightMusic.CorridorId; // W11, the door open: she can follow, the music stays clear
            yield return Settle(MusicDirector.Instance, 0f);
            Assert.IsFalse(rig.Muffled, "the door is open");
            Assert.AreEqual(0f, music.SetPieceMuffleLevel, 1e-4f);

            Assert.IsTrue(door.Jam("test", instant: true), "the lever jams the door");
            yield return Settle(MusicDirector.Instance, 1f);
            Assert.IsTrue(rig.Muffled, "W11 behind the jammed door");
            Assert.AreEqual(1f, music.SetPieceMuffleLevel, 1e-4f);
            Assert.AreEqual(0f, clear.volume, 1e-4f, "the clear loop is silent");
            Assert.Greater(muffled.volume, 0f, "the muffled loop sounds");
            Assert.IsTrue(clear.isPlaying && muffled.isPlaying, "both run");
            AssertInStep(clear, muffled, "muffled");
            double heard = (double)muffled.timeSamples / muffled.clip.frequency, expected = AudioSettings.dspTime - fight;
            Assert.AreEqual(expected, heard, ReadSlack, "the muffled loop plays from the loop's own start");
            Assert.AreEqual(MusicState.Score, music.State);

            door.Open("test", instant: true);
            yield return Settle(MusicDirector.Instance, 0f);
            Assert.IsFalse(rig.Muffled, "the door opens: clear");
            Assert.AreEqual(0f, music.SetPieceMuffleLevel, 1e-4f);
            Assert.AreEqual(0f, muffled.volume, 1e-4f);
            Assert.Greater(clear.volume, 0f);
            AssertInStep(clear, muffled, "clear again");

            // Jammed again, and Lucy leaves W11: the muffled loop fades out (rule 4, muffled).
            door.Jam("test", instant: true);
            yield return Settle(MusicDirector.Instance, 1f);
            Assert.IsTrue(rig.Muffled);
            room = "W12";
            yield return null;
            yield return null;
            Assert.IsFalse(music.SetPieceActive, "she left W11: it stops");
            Assert.AreEqual("left", rig.EndedBy);
            Assert.IsNotNull(Playing(music, SetPieceMusic.FightLoopMuffled), "the muffled loop fades out");
            Assert.IsNull(Playing(music, SetPieceMusic.FightLoop), "the clear loop is gone");
            yield return new WaitForSecondsRealtime(MusicDirector.FadeSeconds + 0.5f);
            AssertNoHybridPlays(music, "after the fade");
            Debug.Log($"[HybridFightMusicTests] rule 3: muffled and clear in step; left W11 muffled, faded out");
        }

        [UnityTest]
        public IEnumerator Rule4_HerDeath_PlaysTheEndOnTheNextBarLine_ThenTheNormalMusicOnItsLastBarLine()
        {
            MusicDirector music = MusicDirector.Instance;
            SetPieceMusic kit = rig.Kit;
            Wake();
            yield return null;
            yield return null;
            double fight = music.SetPieceLog[1].At;
            yield return WaitUntilDsp(fight + 0.3);
            Assert.AreEqual(SetPieceMusic.FightLoop, music.CurrentClip.name);

            double asked = AudioSettings.dspTime;
            hybrid.GetComponent<Health>().Kill();
            yield return null;
            yield return null;
            Assert.AreEqual("death", rig.EndedBy);
            Assert.AreEqual(3, music.SetPieceLog.Count, string.Join(", ", music.SetPieceLog));
            double end = music.SetPieceLog[2].At;
            Assert.AreEqual(SetPieceMusic.End, music.SetPieceLog[2].Name);
            AssertOnLoopGrid(end, fight, kit.FightLoopClip.samples, 48000, Bar170, "the end on a bar line of the fight loop");
            Assert.Less(end - asked, Bar170 + MusicDirector.ScheduleLead + 0.15, "the next bar line");
            Assert.AreEqual(4 * Bar170, music.SetPieceDoneAt - end, OneSample, "the end: 4 bars");
            yield return WaitUntilDsp(end + 0.3);
            Assert.AreEqual(SetPieceMusic.End, music.CurrentClip.name);
            AssertPlaysFrom(music, end, "the end");
            Assert.IsNull(Playing(music, SetPieceMusic.FightLoop), "the loop stopped on the bar line");
            Assert.IsNull(Playing(music, SetPieceMusic.FightLoopMuffled), "the twin stopped on the bar line");

            double done = music.SetPieceDoneAt;
            yield return WaitUntilDsp(done + 0.4);
            Assert.IsFalse(music.SetPieceActive, "the set piece is over");
            Assert.AreNotEqual(MusicState.Score, music.State, "the room decides again");
            Assert.IsNotNull(music.CurrentClip, "the normal music plays");
            Assert.AreEqual(done, music.CurrentStartAt, 1e-9, "on the last bar line of the end");
            AssertPlaysFrom(music, done, "the normal music after the end");
            AssertNoHybridPlays(music, "after the end");
            CollectionAssert.AreEqual(new[] { "entry", "fight_loop", "end" }, music.SetPieceLog.Select(s => s.Name).ToArray());
            room = "W12"; // she leaves and comes back after the death: no new start (round 714)
            yield return new WaitForSecondsRealtime(0.3f);
            room = HybridFightMusic.RoomId;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(music.SetPieceActive, "never after her death");
            Assert.AreEqual(1, rig.Starts);
            Debug.Log($"[HybridFightMusicTests] rule 4, death: the end {end - asked:0.000} s after the kill, on a loop bar line; the {music.CurrentClip.name} state at +4 bars");
        }

        [UnityTest]
        public IEnumerator Rule4_LucyLeavesW11_ItFadesOut_AndTheRoomsMusicComesBack()
        {
            MusicDirector music = MusicDirector.Instance;
            Wake();
            yield return null;
            yield return null;
            double entry = music.SetPieceLog[0].At;
            yield return WaitUntilDsp(entry + 0.5);
            room = HybridFightMusic.CorridorId;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(music.SetPieceActive, "W11 is still the fight's corridor");
            Assert.AreEqual(SetPieceMusic.Entry, music.CurrentClip.name);

            room = "W12";
            yield return null;
            yield return null;
            Assert.IsFalse(music.SetPieceActive, "she left W11: it stops");
            Assert.AreNotEqual(MusicState.Score, music.State, "the room decides again");
            Assert.AreEqual("left", rig.EndedBy);
            Assert.IsNotNull(Playing(music, SetPieceMusic.Entry), "the entry fades out, no cut");
            yield return new WaitForSecondsRealtime(MusicDirector.FadeSeconds + 0.5f);
            AssertNoHybridPlays(music, "after the fade");
            Assert.IsNotNull(music.CurrentClip, "the room's music");
            Debug.Log($"[HybridFightMusicTests] rule 4, she left: faded out, the {music.CurrentClip.name} state after");
        }

        [UnityTest]
        public IEnumerator Rule5_SheComesBack_ItStartsAgainFromTheEntry_TheLoopOnItsBarLine_AndNotWhileItPlays()
        {
            MusicDirector music = MusicDirector.Instance;
            Wake();
            yield return null;
            yield return null;
            double first = music.SetPieceLog[0].At;
            yield return WaitUntilDsp(first + 0.5);
            // W16 and W11 are one place for the music: no new start while it plays.
            int sets = music.SetPieces;
            room = HybridFightMusic.CorridorId;
            yield return new WaitForSecondsRealtime(0.3f);
            room = HybridFightMusic.RoomId;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(sets, music.SetPieces, "no new start while it plays");
            Assert.AreEqual(1, rig.Starts);

            room = "W12";
            yield return new WaitForSecondsRealtime(MusicDirector.FadeSeconds + 0.5f);
            Assert.IsFalse(music.SetPieceActive, "she left: it stopped");
            Assert.AreEqual(HybridFightMusic.Phase.Away, rig.Current);
            AssertNoHybridPlays(music, "while she is away");

            double asked = AudioSettings.dspTime;
            room = HybridFightMusic.RoomId; // back in W16, she still lives
            yield return null;
            yield return null;
            Assert.AreEqual(HybridFightMusic.Phase.Playing, rig.Current, "her return starts it again");
            Assert.AreEqual(2, rig.Starts);
            Assert.AreEqual(sets + 1, music.SetPieces);
            Assert.AreEqual(HybridFightMusic.Key, music.SetPieceKey);
            Assert.AreEqual(MusicState.Score, music.State, "it holds the music again");
            CollectionAssert.AreEqual(new[] { SetPieceMusic.Entry, SetPieceMusic.FightLoop }, music.SetPieceLog.Select(s => s.Name).ToArray(), "from the entry");
            double entry = music.SetPieceLog[0].At, fight = music.SetPieceLog[1].At;
            Assert.That(entry - asked, Is.InRange(MusicDirector.ScheduleLead - 1e-6, MusicDirector.ScheduleLead + 0.15), "the entry at once");
            Assert.AreEqual(8 * Bar170, fight - entry, OneSample, "the fight loop on the entry's last bar line");
            Assert.AreEqual(0f, music.SetPieceMuffleLevel, 1e-4f, "W16: clear");
            yield return WaitUntilDsp(entry + 0.3);
            Assert.AreEqual(SetPieceMusic.Entry, music.CurrentClip.name);
            AssertPlaysFrom(music, entry, "the entry again");
            yield return WaitUntilDsp(fight + 0.3);
            Assert.AreEqual(SetPieceMusic.FightLoop, music.CurrentClip.name);
            AssertPlaysFrom(music, fight, "the fight loop again");
            AssertOnlyHybridPlays(music, "after the return");
            Debug.Log($"[HybridFightMusicTests] rule 5, she came back: the entry {entry - asked:0.000} s after, the loop +{(fight - entry) / Bar170:0.000000} bars, {rig.Starts} starts");
        }

        [UnityTest]
        public IEnumerator Rule5_SheComesBackIntoW11BehindTheJammedDoor_ItStartsMuffled()
        {
            MusicDirector music = MusicDirector.Instance;
            Wake();
            yield return null;
            yield return null;
            yield return WaitUntilDsp(music.SetPieceLog[0].At + 0.3);
            room = "W12";
            yield return new WaitForSecondsRealtime(MusicDirector.FadeSeconds + 0.5f);
            Assert.IsFalse(music.SetPieceActive, "she left: it stopped");
            Assert.IsTrue(door.Jam("test", instant: true), "the door jams");

            room = HybridFightMusic.CorridorId;
            yield return null;
            yield return null;
            Assert.AreEqual(HybridFightMusic.Phase.Playing, rig.Current, "her return starts it again");
            Assert.IsTrue(rig.Muffled, "behind the jammed door");
            Assert.AreEqual(1f, music.SetPieceMuffleLevel, 1e-4f, "it starts muffled, no fade in from clear");
            double entry = music.SetPieceLog[0].At, fight = music.SetPieceLog[1].At;
            Assert.AreEqual(SetPieceMusic.Entry, music.SetPieceLog[0].Name);
            yield return WaitUntilDsp(entry + 0.3);
            AudioSource clear = Playing(music, SetPieceMusic.Entry), muffled = Playing(music, SetPieceMusic.EntryMuffled);
            Assert.IsNotNull(clear, "the entry runs");
            Assert.IsNotNull(muffled, "the muffled entry runs with it");
            Assert.AreEqual(0f, clear.volume, 1e-4f, "the clear entry is silent");
            Assert.Greater(muffled.volume, 0f, "the muffled entry sounds");
            AssertInStep(clear, muffled, "the muffled entry");
            Assert.AreEqual(AudioSettings.dspTime - entry, (double)muffled.timeSamples / muffled.clip.frequency, ReadSlack, "the muffled entry plays from the entry's start");

            yield return WaitUntilDsp(fight + 0.3);
            AudioSource loop = Playing(music, SetPieceMusic.FightLoop), loopMuffled = Playing(music, SetPieceMusic.FightLoopMuffled);
            Assert.IsNotNull(loop);
            Assert.IsNotNull(loopMuffled);
            Assert.AreEqual(0f, loop.volume, 1e-4f, "the loop: muffled too");
            Assert.Greater(loopMuffled.volume, 0f);
            AssertInStep(loop, loopMuffled, "the muffled loop");

            door.Open("test", instant: true); // the door opens: clear
            yield return Settle(music, 0f);
            Assert.IsFalse(rig.Muffled);
            Assert.Greater(loop.volume, 0f);
            Debug.Log($"[HybridFightMusicTests] rule 5, back into W11 behind the jammed door: muffled from the entry, the loop muffled at +{(fight - entry) / Bar170:0.000000} bars");
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>The muffle reaches its level (the crossfade runs on frame time: a long frame must not fail the test). 3 s at most.</summary>
        private static IEnumerator Settle(MusicDirector music, float level)
        {
            yield return new WaitForSecondsRealtime(0.1f);
            yield return WaitUntil(() => Mathf.Abs(music.SetPieceMuffleLevel - level) < 1e-4f, 3f);
            yield return null;
        }

        private static AudioSource Playing(MusicDirector music, string clip) =>
            music.GetComponentsInChildren<AudioSource>().FirstOrDefault(s => s.isPlaying && s.clip != null && s.clip.name == clip);

        private static void AssertOnlyHybridPlays(MusicDirector music, string when)
        {
            foreach (Transform child in music.transform)
            {
                AudioSource s = child.GetComponent<AudioSource>();
                if (s == null || !s.isPlaying || s.clip == null) continue;
                Assert.IsTrue(HybridClips.Contains(s.clip.name), $"{when}: {s.clip.name} plays");
            }
        }

        private static void AssertNoHybridPlays(MusicDirector music, string when)
        {
            foreach (Transform child in music.transform)
            {
                AudioSource s = child.GetComponent<AudioSource>();
                if (s == null || !s.isPlaying || s.clip == null) continue;
                Assert.IsFalse(HybridClips.Contains(s.clip.name), $"{when}: {s.clip.name} still plays");
            }
        }

        private static void AssertInStep(AudioSource a, AudioSource b, string what)
        {
            int off = Math.Abs(a.timeSamples - b.timeSamples);
            Assert.Less(off, 0.05 * 48000, $"{what}: the two loops are {off} samples apart");
        }

        private static void AssertOnLoopGrid(double t, double anchor, int loopSamples, int rate, double bar, string what)
        {
            double loopSec = (double)loopSamples / rate;
            double inPass = (t - anchor) % loopSec;
            double bars = inPass / bar;
            double off = Math.Abs(bars - Math.Round(bars)) * bar;
            bool passEnd = loopSec - inPass < OneSample;
            Assert.IsTrue(off < OneSample || passEnd, $"{what}: {off * 48000.0:0.00} samples off");
        }

        private static void AssertPlaysFrom(MusicDirector music, double startedAt, string what)
        {
            double heard = (double)music.CurrentSample / music.CurrentClip.frequency;
            double expected = AudioSettings.dspTime - startedAt;
            Assert.AreEqual(expected, heard, ReadSlack, $"{what}: plays from its bar line");
        }

        private static IEnumerator WaitUntilDsp(double dsp, Action each = null)
        {
            float t0 = Time.realtimeSinceStartup;
            while (AudioSettings.dspTime < dsp && Time.realtimeSinceStartup - t0 < 60f) { each?.Invoke(); yield return null; }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
