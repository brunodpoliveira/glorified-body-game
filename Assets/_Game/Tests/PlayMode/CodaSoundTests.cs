#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using GlorifiedBody.Audio;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The coda sounds of round 303 (Bruno: "rain 1, shutter 2, wind, f4_mix_1 but remove the last second"): the rain bed of
    /// X1 and the wind bed of R3 (RoomLoop: 2D, in while she is in the room, out when she leaves), the R2 shutter when its
    /// flag opens it and the R3 barrier (round 308) when it rises (FlagGate.sound, not at a load), and the F4 sound of flashback 07b, cut to 2.4 s. Two rooms and a gate
    /// made in the test scene: the sources are read, not heard (audio can be off in batch mode).
    /// Batch: tools/unity.sh test playmode CodaSoundTests.
    /// </summary>
    public class CodaSoundTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            StoryFlags.Drop("test_r303_shutter");
        }

        private static Room MakeRoom(Transform parent, string id, Vector3 at)
        {
            var go = new GameObject("Room_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            Room room = go.AddComponent<Room>();
            room.id = id;
            room.rect = new Vector4(0f, 0f, 6f, 6f);
            return room;
        }

        [UnityTest]
        public IEnumerator TheRainAndTheWind_FadeInInTheirRoom_AndOutWhenSheLeaves()
        {
            root = new GameObject("CodaSoundTest");
            root.AddComponent<RoomTracker>();
            Room x1 = MakeRoom(root.transform, "TX1", new Vector3(500f, 0f, 500f));
            Room r3 = MakeRoom(root.transform, "TR3", new Vector3(520f, 0f, 500f));
            Room other = MakeRoom(root.transform, "TOUT", new Vector3(540f, 0f, 500f));
            RoomLoop Bed(Room room, string key)
            {
                var bed = new GameObject("Sound_" + key);
                bed.SetActive(false);
                bed.transform.SetParent(room.transform, false);
                RoomLoop loop = bed.AddComponent<RoomLoop>();
                loop.key = key;
                loop.volume = 0.6f;
                bed.SetActive(true);
                return loop;
            }
            RoomLoop rain = Bed(x1, Sfx.X1Rain), wind = Bed(r3, Sfx.R3Wind);
            RoomTracker.Instance.Enter(other);
            yield return null;
            foreach (RoomLoop loop in new[] { rain, wind })
            {
                Assert.IsNotNull(loop.Source, loop.key + ": the clip loads");
                Assert.IsTrue(loop.Source.loop, loop.key + ": a loop");
                Assert.AreEqual(0f, loop.Source.spatialBlend, loop.key + ": 2D, it fills the room");
                Assert.AreEqual(loop.key + "_rfab_1", loop.Source.clip.name, loop.key + ": the round 303 pick");
            }
            Assert.AreEqual(0f, rain.Level, 1e-3, "outside X1: silent");

            RoomTracker.Instance.Enter(x1);
            yield return new WaitForSeconds(rain.fadeSeconds + 0.3f);
            Debug.Log($"[CodaSoundTests] in X1: rain level {rain.Level:F2}, volume {rain.Source.volume:F2}; wind level {wind.Level:F2}");
            Assert.AreEqual(1f, rain.Level, 1e-3, "in X1: the rain is full");
            Assert.AreEqual(0.6f * GameAudio.Volume(SoundChannel.Sfx), rain.Source.volume, 1e-3, "at its volume on the SFX channel");
            Assert.AreEqual(0f, wind.Level, 1e-3, "no wind in X1");

            RoomTracker.Instance.Enter(r3);
            yield return new WaitForSeconds(rain.fadeSeconds * 0.5f);
            Assert.Greater(rain.Level, 0.05f, "the rain fades out, not cut");
            Assert.Less(rain.Level, 0.95f, "the rain fades out");
            yield return new WaitForSeconds(rain.fadeSeconds * 0.5f + 0.3f);
            Debug.Log($"[CodaSoundTests] in R3: rain level {rain.Level:F2}; wind level {wind.Level:F2}, volume {wind.Source.volume:F2}");
            Assert.AreEqual(0f, rain.Level, 1e-3, "in R3: no rain");
            Assert.AreEqual(1f, wind.Level, 1e-3, "in R3: the wind is full");
        }

        [UnityTest]
        public IEnumerator TheShutter_SoundsWhenItsFlagOpensIt_ButNotAtALoad() => Gate(Sfx.ShutterRoll, "shutter_roll_rfab_2", 2.82f);

        /// <summary>Round 308 (Bruno: "r3 barrier 4"): the R3 barrier rises with the barrier take 4.</summary>
        [UnityTest]
        public IEnumerator TheBarrier_SoundsWhenItsFlagRaisesIt_ButNotAtALoad() => Gate(Sfx.BarrierLift, "barrier_lift_rfab_4", 3.00f);

        private IEnumerator Gate(string key, string clipName, float seconds)
        {
            const string flag = "test_r303_shutter";
            StoryFlags.Drop(flag);
            root = new GameObject("Gate_Shutter");
            root.SetActive(false);
            FlagGate gate = root.AddComponent<FlagGate>();
            gate.flag = flag;
            gate.showWhenRaised = false;
            gate.sound = key;
            GameObject shutter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shutter.name = "Shutter";
            shutter.transform.SetParent(root.transform, false);
            shutter.transform.position = new Vector3(600f, 1.3f, 600f);
            root.SetActive(true);
            yield return null;
            Assert.IsTrue(shutter.activeSelf, "shut");
            Assert.IsTrue(Sfx.Has(key), key + ": the event has its clip");
            Assert.AreEqual(clipName, Sfx.First(key).name, key + ": Bruno's pick");
            Assert.AreEqual(seconds, Sfx.First(key).length, 0.03f, key + ": its length");
            Assert.AreEqual(1, Sfx.First(key).channels, key + ": mono");
            int before = GameAudio.PlayedCount(key);

            StoryFlags.Raise(flag);
            yield return null;
            Assert.IsFalse(shutter.activeSelf, "the flag opens it");
            Assert.AreEqual(1, gate.Sounded, "one sound as it opens");
            Assert.AreEqual(before + 1, GameAudio.PlayedCount(key), key + " played");
            Assert.AreEqual(Sfx.First(key), GameAudio.LastClip);
            Assert.Less(Vector3.Distance(GameAudio.LastSource.transform.position, shutter.GetComponent<Renderer>().bounds.center), 0.01f, "at the shutter");

            // A load puts the flags back at once: no sound.
            StoryFlags.Set(new string[0]);
            yield return null;
            Assert.IsTrue(shutter.activeSelf, "the load shuts it again");
            StoryFlags.Set(new[] { flag });
            yield return null;
            Assert.IsFalse(shutter.activeSelf);
            Assert.AreEqual(1, gate.Sounded, "no sound at a load");
            Debug.Log($"[CodaSoundTests] {key}: {gate.Sounded} sound, clip {Sfx.First(key).name} {Sfx.First(key).length:F2} s");
        }

        [UnityTest]
        public IEnumerator TheFlashbackF4_PlaysTheMixWithItsLastSecondCut()
        {
            yield return null;
            var cutscene = Resources.Load<CutsceneAsset>("Cutscenes/cutscene_07b_the_conference_room");
            Assert.IsNotNull(cutscene, "the 07b flashback");
            AudioClip count = cutscene.shots.Select(s => s.sound).FirstOrDefault(c => c != null && c.name == "cs07b_f4");
            Assert.IsNotNull(count, "the F4 shot plays cs07b_f4");
            Debug.Log($"[CodaSoundTests] cs07b_f4: {count.length:F2} s, {count.channels} channel(s), {count.frequency} Hz");
            Assert.AreEqual(2.4f, count.length, 0.03f, "the mix of three ticks and the blow with the last second removed (3.4 s to 2.4 s)");
            Assert.AreEqual(1, count.channels, "mono");
        }
    }
}
#endif
