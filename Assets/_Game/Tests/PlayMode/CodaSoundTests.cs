#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Audio;
using GlorifiedBody.Systems;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The coda sounds of round 303 (Bruno: "rain 1, shutter 2, wind, f4_mix_1 but remove the last second"): the rain bed of
    /// X1 and the wind bed of R3 (RoomLoop: 2D, in while she is in the room, out when she leaves), the R2 shutter when its
    /// flag opens it and the R3 barrier (round 308) when it rises (FlagGate.sound, not at a load), the F4 sound of flashback 07b, cut to 2.4 s,
    /// and (round 309) the car that answers in X1 and the coda music. Two rooms and a gate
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
            StoryFlags.Drop("test_r309_car_door");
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

        /// <summary>Round 309 (Bruno: "chirp 1"): her car answers every 4 s while she is in X1, from the car, loud (8 m at full),
        /// until she gets in.</summary>
        [UnityTest]
        public IEnumerator TheCar_ChirpsEveryFourSeconds_InX1_UntilSheGetsIn()
        {
            const string flag = "test_r309_car_door";
            StoryFlags.Drop(flag);
            root = new GameObject("CodaChirpTest");
            root.AddComponent<RoomTracker>();
            Room x1 = MakeRoom(root.transform, "TX1", new Vector3(500f, 0f, 500f));
            Room other = MakeRoom(root.transform, "TOUT", new Vector3(540f, 0f, 500f));
            var car = new GameObject("Sound_Car_Chirp");
            car.SetActive(false);
            car.transform.SetParent(x1.transform, false);
            car.transform.position = new Vector3(504f, 0.9f, 503f);
            CarChirp chirp = car.AddComponent<CarChirp>();
            chirp.stopFlag = flag;
            car.SetActive(true);
            RoomTracker.Instance.Enter(other);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0, chirp.Chirps, "outside X1: quiet");
            Assert.IsTrue(Sfx.Has(Sfx.CarChirp));
            AudioClip clip = Sfx.First(Sfx.CarChirp);
            Assert.AreEqual("car_chirp_rfab_1", clip.name, "Bruno's pick");
            Assert.AreEqual(1.55f, clip.length, 0.03f, "the two beeps, the silence cut");
            Assert.AreEqual(1, clip.channels, "mono");

            int before = GameAudio.PlayedCount(Sfx.CarChirp);
            RoomTracker.Instance.Enter(x1);
            yield return new WaitForSeconds(chirp.firstAfterSeconds + 0.3f);
            Assert.AreEqual(1, chirp.Chirps, "she comes in: the car answers");
            Assert.AreEqual(before + 1, GameAudio.PlayedCount(Sfx.CarChirp));
            AudioSource source = chirp.LastSource;
            Assert.IsNotNull(source);
            Assert.AreEqual(1f, source.spatialBlend, "3D: she can hear where it is");
            Assert.AreEqual(GameAudio.LoudMinDistance, source.minDistance, 1e-3, "full within 8 m: it carries across the car park");
            Assert.Less(Vector3.Distance(source.transform.position, car.transform.position), 0.01f, "from the car");
            float minDistance = source.minDistance; // the one-shot source goes when its clip ends
            yield return new WaitForSeconds(chirp.everySeconds);
            Assert.AreEqual(2, chirp.Chirps, "again 4 s later");

            StoryFlags.Raise(flag);
            yield return new WaitForSeconds(chirp.everySeconds + 0.5f);
            Debug.Log($"[CodaSoundTests] car chirp: {chirp.Chirps} chirps, clip {clip.name} {clip.length:F2} s, min distance {minDistance:F1} m");
            Assert.AreEqual(2, chirp.Chirps, "she gets in: it stops");
        }

        /// <summary>Round 309 (Bruno: "lyria a"): the coda rooms play the stripped-down guitar, with its fade out.</summary>
        [UnityTest]
        public IEnumerator TheCodaMusic_IsTheStrippedDownGuitar_WithItsFadeOut()
        {
            var clip = Resources.Load<AudioClip>(MusicDirector.Folder + "coda/ambient");
            Assert.IsNotNull(clip, "Music/coda/ambient");
            Assert.AreEqual(74.24f, clip.length, 0.05f, "the whole take");
            Assert.AreEqual(2, clip.channels, "stereo");
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "the samples");
            float Rms(float from, float to)
            {
                int a = (int)(from * clip.frequency) * clip.channels, b = Mathf.Min(data.Length, (int)(to * clip.frequency) * clip.channels);
                double sum = 0;
                for (int i = a; i < b; i++) sum += data[i] * data[i];
                return 20f * Mathf.Log10(Mathf.Sqrt((float)(sum / Mathf.Max(1, b - a))) + 1e-9f);
            }
            float body = Rms(10f, 60f), end = Rms(clip.length - 2f, clip.length);
            Debug.Log($"[CodaSoundTests] coda music: {clip.length:F2} s, body {body:F1} dB, last 2 s {end:F1} dB");
            Assert.Less(end, body - 20f, "it ends with its fade out");

            // In the game: a room with the coda key plays it.
            SceneManager.LoadScene("Main_Menu");
            yield return Wait(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return Wait(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            root = new GameObject("CodaMusicTest");
            root.AddComponent<RoomMusic>().Key = "coda";
            MusicDirector music = MusicDirector.Instance;
            Assert.IsNotNull(music);
            music.EnterRoom(SceneManager.GetActiveScene());
            yield return Wait(() => music.State == MusicState.Ambient && music.CurrentClip == clip && !music.Crossfading, 8f);
            Assert.AreEqual("coda", music.RoomKey);
            Assert.AreEqual(clip, music.CurrentClip, "the coda key plays the guitar");
            Assert.IsFalse(music.CurrentIsPlaceholder);
        }

        private static IEnumerator Wait(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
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
