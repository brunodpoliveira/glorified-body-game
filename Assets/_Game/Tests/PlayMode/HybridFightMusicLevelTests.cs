#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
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
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The music of the hybrid fight in the real level (CANON, rounds 675 and 713): the trap of W16 gets its HybridFightMusic at the load
    /// (no scene edit), which finds the hybrid and the fire door W11-W16. Lucy in W16 when the trap springs: her wake starts the W16 set
    /// piece; the fight loop; Lucy in W11 with the door open: clear; the lever jams it: muffled; Lucy goes on to W12: it stops and the
    /// room's music comes back; she comes back into W11 with the door still jammed: it starts again, muffled (round 714). The training room tests (HybridFightMusicTests) cover the numbers of each rule.
    /// Batch: tools/unity.sh test playmode HybridFightMusicLevelTests.
    /// </summary>
    public class HybridFightMusicLevelTests
    {
        private GameObject lucy;
        private TankController tank;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            HybridFightMusic.RoomOverride = null;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_hybrid_music_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 30f);
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 480f); // the Act1 load: 30 s, over 240 s on a busy PC (round 673)
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(lucy, "Lucy: the Act1 load ended in time");
            tank = lucy.GetComponent<TankController>();
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            MusicDirector.Hold(null);
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
        }

        private IEnumerator GoTo(Vector3 floor, float settle = 0.8f)
        {
            tank.Teleport(floor + Vector3.up * 0.05f, 0f);
            yield return new WaitForSeconds(settle);
        }

        /// <summary>A floor point this far from the door's mouth, on the side of the room.</summary>
        private static Vector3 Beside(FireDoor door, string roomId, float metres)
        {
            Room r = Room.Of(roomId);
            Vector3 mouth = door.transform.position, dir = door.outward.normalized;
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 p = mouth + dir * sign * metres;
                p.y = r.BaseY;
                if (Room.At(p + Vector3.up * 0.1f) == r) return p;
            }
            Vector3 c = r.Centre;
            Vector3 toward = new Vector3(c.x - mouth.x, 0f, c.z - mouth.z).normalized;
            Vector3 q = mouth + toward * metres;
            q.y = r.BaseY;
            return q;
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator InW16_TheWakeStartsIt_TheJammedDoorMuffles_AndLeavingW11StopsIt()
        {
            MusicDirector music = MusicDirector.Instance;
            ColdTrap trap = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Assert.IsNotNull(trap, "the trap of W16");
            Sleeper hybrid = trap.hybrid;
            Assert.IsNotNull(hybrid, "the hybrid");
            Assert.IsFalse(hybrid.IsAwake, "asleep at the start");
            HybridFightMusic rig = trap.GetComponent<HybridFightMusic>();
            Assert.IsNotNull(rig, "the trap got its music at the load");
            yield return null;
            Assert.IsNotNull(rig.Kit, "the W16 files");
            Assert.AreSame(hybrid, rig.hybrid, "it watches the hybrid");
            Assert.IsNotNull(rig.door, "the fire door W11-W16");
            Assert.Contains(rig.door.name, HybridFightMusic.DoorNames, "the door between W11 and W16: " + rig.door.name);
            FireDoor door = rig.door;
            Assert.AreEqual(FireDoor.State.Open, door.Current, "the door stands open at the start");

            // Lucy in W16, the trap springs, the hybrid wakes.
            yield return GoTo(Beside(door, "W16", 2.5f));
            Assert.AreEqual("W16", RoomTracker.CurrentId, "Lucy is in W16");
            Assert.IsFalse(music.SetPieceActive, "no set piece before the wake");
            trap.Spring();
            yield return WaitUntil(() => hybrid.IsAwake, trap.hybridAt + 3f);
            Assert.IsTrue(hybrid.IsAwake, "she wakes");
            yield return null;
            yield return null;
            Assert.AreEqual(HybridFightMusic.Phase.Playing, rig.Current, "her wake starts it");
            Assert.AreEqual(HybridFightMusic.Key, music.SetPieceKey);
            Assert.AreEqual(MusicState.Score, music.State, "it holds the music");
            double fight = music.SetPieceLog[1].At;
            yield return WaitUntilDsp(fight + 0.3);
            Assert.AreEqual(SetPieceMusic.FightLoop, music.CurrentClip.name, "the fight loop");
            Assert.AreEqual(MusicState.Score, music.State, "the fight does not take the music back");

            // W11, the door open: clear.
            yield return GoTo(Beside(door, "W11", 1.8f));
            Assert.AreEqual("W11", RoomTracker.CurrentId, "Lucy is in W11");
            Assert.IsTrue(music.SetPieceActive, "W11 keeps it");
            Assert.IsFalse(rig.Muffled, "the door is open");
            // The lever jams it: muffled.
            Assert.IsTrue(door.Jam("test", instant: true), "the door jams");
            yield return new WaitForSeconds(0.1f);
            yield return WaitUntil(() => music.SetPieceMuffleLevel > 0.9999f, 3f); // the crossfade runs on frame time
            yield return null;
            Assert.IsTrue(rig.Muffled, "behind the jammed door");
            Assert.AreEqual(1f, music.SetPieceMuffleLevel, 1e-4f);
            AudioSource clear = Playing(music, SetPieceMusic.FightLoop), muffled = Playing(music, SetPieceMusic.FightLoopMuffled);
            Assert.IsNotNull(clear);
            Assert.IsNotNull(muffled);
            Assert.Greater(muffled.volume, 0f, "the muffled loop sounds");
            Assert.AreEqual(0f, clear.volume, 1e-4f, "the clear loop is silent");
            Assert.Less(Math.Abs(clear.timeSamples - muffled.timeSamples), 0.05 * 48000, "in step");

            // W12: she left W11, it stops.
            Room w12 = Room.Of("W12");
            Assert.IsNotNull(w12, "W12");
            Vector3 c = w12.Centre;
            yield return GoTo(new Vector3(c.x, w12.BaseY, c.z));
            Assert.AreEqual("W12", RoomTracker.CurrentId, "Lucy is in W12");
            Assert.IsFalse(music.SetPieceActive, "it stops when she leaves W11");
            Assert.AreEqual("left", rig.EndedBy);
            yield return new WaitForSeconds(MusicDirector.FadeSeconds + 0.5f);
            foreach (Transform child in music.transform)
            {
                AudioSource s = child.GetComponent<AudioSource>();
                if (s == null || !s.isPlaying || s.clip == null) continue;
                Assert.IsFalse(new[] { SetPieceMusic.Entry, SetPieceMusic.FightLoop, SetPieceMusic.FightLoopMuffled, SetPieceMusic.End }.Contains(s.clip.name), s.clip.name + " still plays");
            }
            Assert.IsNotNull(music.CurrentClip, "the room's music again");
            string after = $"{music.State} from {music.TrackFrom} ({music.CurrentClip.name})";

            // Round 714: she comes back into W11, the door still jammed: it starts again from the entry, muffled.
            yield return GoTo(Beside(door, "W11", 1.8f));
            Assert.AreEqual("W11", RoomTracker.CurrentId, "Lucy is back in W11");
            Assert.IsFalse(hybrid.GetComponent<Health>().IsDead, "the hybrid lives");
            Assert.AreEqual(HybridFightMusic.Phase.Playing, rig.Current, "her return starts it again");
            Assert.AreEqual(2, rig.Starts);
            Assert.AreEqual(HybridFightMusic.Key, music.SetPieceKey);
            Assert.AreEqual(SetPieceMusic.Entry, music.SetPieceLog[0].Name, "from the entry");
            Assert.IsTrue(rig.Muffled, "behind the jammed door");
            Assert.AreEqual(1f, music.SetPieceMuffleLevel, 1e-4f, "it starts muffled");
            Debug.Log($"[HybridFightMusicLevelTests] the door {door.name}; after W12: {after}; back in W11: {music.CurrentClip.name}, muffle {music.SetPieceMuffleLevel:0.00}, {rig.Starts} starts");
        }

        private static AudioSource Playing(MusicDirector music, string clip) =>
            music.GetComponentsInChildren<AudioSource>().FirstOrDefault(s => s.isPlaying && s.clip != null && s.clip.name == clip);

        private static IEnumerator WaitUntilDsp(double dsp)
        {
            float t0 = Time.realtimeSinceStartup;
            while (AudioSettings.dspTime < dsp && Time.realtimeSinceStartup - t0 < 60f) yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
