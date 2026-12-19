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
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The rain and the sirens by room (rounds 791 and 792, OutsideMix): the levels of a room's row, the change as a fade with no
    /// jump, the gate of the sirens, silence in a room with no row, a missing clip, the single sounds, and the table of the game.
    /// The tests give the mixer their own rooms, table and clips and drive its steps (Tick): no level loads.
    /// Batch: tools/unity.sh test playmode 'OutsideMixTests|OutsideMixLevelTests'.
    /// </summary>
    public class OutsideMixTests
    {
        private const string Low = "mix_test_floor_low", Up = "mix_test_floor_up";
        private OutsideMix mix;
        private OutsideMixTable table;
        private Room hall, bridge, ward, bare;
        private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Main_Menu" || OutsideMix.Instance == null) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            yield return null;
            mix = OutsideMix.Instance;
            Assert.IsNotNull(mix, "the mixer starts with the game");
            mix.manual = true;
            table = ScriptableObject.CreateInstance<OutsideMixTable>();
            table.fadeSeconds = 2f;
            table.sirenFloors = new List<string> { Low };
            table.singleGap = new Vector2(30f, 90f);
            table.rows = new List<OutsideMixTable.Row>
            {
                new OutsideMixTable.Row { room = "mix_test_hall", rainGlass = 0.4f, rainWall = 0f, sirens = 1f },
                new OutsideMixTable.Row { room = "mix_test_bridge", rainGlass = 1f, rainWall = 0f, sirens = 0.35f },
                new OutsideMixTable.Row { room = "mix_test_ward", rainGlass = 0.3f, rainWall = 0.2f, sirens = 0.25f },
            };
            made.Add(table);
            hall = MakeRoom("mix_test_hall", Low);
            bridge = MakeRoom("mix_test_bridge", Low);
            ward = MakeRoom("mix_test_ward", Up);
            bare = MakeRoom("mix_test_bare", Low);
            foreach (string key in OutsideMix.Keys)
            {
                AudioClip clip = AudioClip.Create("mix_test_" + key, 4410, 1, 44100, false); // 0.1 s of silence
                made.Add(clip);
                mix.Give(key, clip);
            }
            mix.Enter(null);
            mix.Use(table);
            mix.Tick(10f, 0f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (mix != null)
            {
                foreach (string key in OutsideMix.Keys) mix.Give(key, null);
                mix.Enter(null);
                mix.Use(null);
                mix.Tick(10f, 0f);
                mix.manual = false;
            }
            foreach (UnityEngine.Object o in made) if (o != null) UnityEngine.Object.Destroy(o is Room r ? (UnityEngine.Object)r.gameObject : o);
            made.Clear();
            yield return null;
        }

        private Room MakeRoom(string id, string floor)
        {
            var obj = new GameObject("[" + id + "]");
            obj.SetActive(false); // the room enters the list of rooms with its id
            Room r = obj.AddComponent<Room>();
            r.id = id;
            r.floor = floor;
            obj.SetActive(true);
            made.Add(r);
            return r;
        }

        private float Rain => mix.Level(OutsideMix.RainGlass);
        private float Wall => mix.Level(OutsideMix.RainWall);
        private float Sirens => mix.Level(OutsideMix.Sirens);

        [UnityTest]
        public IEnumerator TheLevels_AreTheRowOfHerRoom()
        {
            mix.Enter(hall);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(0.4f, Rain, 0.001f, "the hall: the rain on its glass roof");
            Assert.AreEqual(0f, Wall, 0.001f);
            Assert.AreEqual(1f, Sirens, 0.001f, "the hall: the sirens at 100 %");
            mix.Enter(bridge);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(1f, Rain, 0.001f, "the bridge: the rain at 100 %");
            Assert.AreEqual(0.35f, Sirens, 0.001f, "the bridge: the sirens are far");
            mix.Enter(ward);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(0.3f, Rain, 0.001f);
            Assert.AreEqual(0.2f, Wall, 0.001f, "the third layer has its own level");
            Debug.Log($"[OutsideMixTests] levels: hall 0.40/0/1.00, bridge 1.00/0/0.35, ward {Rain:0.00}/{Wall:0.00}/{Sirens:0.00}");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AChangeOfRoom_IsAFade_WithNoJump()
        {
            mix.Enter(hall);
            Assert.AreEqual(0f, Sirens, 0.0001f, "the level does not jump at the door");
            Assert.AreEqual(1f, mix.Target(OutsideMix.Sirens), 0.0001f, "it has a new level to go to");
            // Twenty steps of 0.1 s: each step moves a twentieth of the way, never more, never back.
            float last = 0f, biggest = 0f;
            for (int i = 1; i <= 20; i++)
            {
                mix.Tick(0.1f, 0f);
                Assert.GreaterOrEqual(Sirens, last, "it only rises");
                biggest = Mathf.Max(biggest, Sirens - last);
                if (i == 5) Assert.AreEqual(0.25f, Sirens, 0.01f, "a quarter of the way after 0.5 s of 2 s");
                if (i == 10) Assert.AreEqual(0.2f, Rain, 0.01f, "the rain is half way to 0.40 after 1 s: both layers take the same 2 s");
                last = Sirens;
            }
            Assert.AreEqual(1f, Sirens, 0.001f, "there after 2 s");
            Assert.LessOrEqual(biggest, 0.0501f, "no step larger than a twentieth");
            // Down again, and a second change in the middle of the fade goes on from where the level is.
            mix.Enter(bridge);
            mix.Tick(1f, 0f);
            Assert.AreEqual(0.675f, Sirens, 0.01f, "half way from 1.00 to 0.35 after 1 s");
            Assert.AreEqual(0.7f, Rain, 0.01f, "half way from 0.40 to 1.00");
            float mid = Sirens;
            mix.Enter(bare);
            Assert.AreEqual(mid, Sirens, 0.0001f, "no jump at the second door");
            mix.Tick(1f, 0f);
            Assert.AreEqual(mid * 0.5f, Sirens, 0.01f, "half way to silence after 1 s");
            mix.Tick(1.01f, 0f);
            Assert.AreEqual(0f, Sirens, 0.001f);
            Assert.AreEqual(0f, Rain, 0.001f);
            Debug.Log($"[OutsideMixTests] fade: the largest step of 0.1 s moved {biggest:0.000}; the fade takes {table.fadeSeconds:0.0} s of real time");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheSirens_WaitForFloorOne()
        {
            Assert.IsFalse(mix.SirensOpen, "shut at the start");
            mix.Enter(ward);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(0f, Sirens, 0.0001f, "the ward has a siren level, but she was never on floor 1");
            Assert.AreEqual(0.3f, Rain, 0.001f, "the rain does not wait");
            Assert.IsFalse(mix.SirensOpen);
            mix.Enter(hall);
            Assert.IsTrue(mix.SirensOpen, "her first room of floor 1 opens the sirens");
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(1f, Sirens, 0.001f);
            mix.Enter(ward);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(0.25f, Sirens, 0.001f, "back in the ward: its siren level now");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ARoomWithNoRow_IsSilent_AndTheSourcesFollowTheLevels()
        {
            mix.Enter(hall);
            mix.Tick(1f, 0f);
            AudioSource rain = mix.Source(OutsideMix.RainGlass), sirens = mix.Source(OutsideMix.Sirens);
            Assert.IsNotNull(rain, "the rain layer has a source of its own");
            Assert.IsNotNull(sirens, "the siren layer has a source of its own");
            Assert.AreNotSame(rain, sirens, "two files, two sources");
            Assert.IsNull(mix.Source(OutsideMix.RainWall), "a layer at 0 makes no source");
            Assert.IsTrue(rain.loop && sirens.loop, "loops");
            Assert.AreEqual(0f, sirens.spatialBlend, 0.0001f, "2D");
            float sfx = GameAudio.Volume(SoundChannel.Sfx);
            Assert.AreEqual(0.5f * table.sirensVolume * sfx, sirens.volume, 0.01f, "the source is at the level, times the layer's volume, times the SFX slider");
            Assert.AreEqual(0.2f * table.rainGlassVolume * sfx, rain.volume, 0.01f);
            mix.Enter(bare);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(0f, Rain + Wall + Sirens, 0.0001f, "a room with no row: every layer at 0");
            Assert.AreEqual(0f, rain.volume, 0.0001f);
            Assert.AreEqual(0f, sirens.volume, 0.0001f);
            mix.Enter(hall);
            mix.Tick(2.01f, 0f);
            mix.Enter(null);
            mix.Tick(2.01f, 0f);
            Assert.AreEqual(0f, Rain + Wall + Sirens, 0.0001f, "in no room: every layer at 0");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AMissingClip_IsNoError()
        {
            foreach (string key in OutsideMix.Keys) mix.Give(key, null); // the event's own file, if there is one
            mix.Enter(hall);
            Assert.DoesNotThrow(() => mix.Tick(2.01f, 0f));
            Assert.AreEqual(1f, Sirens, 0.001f, "the level moves with or without a file");
            foreach (string key in OutsideMix.Keys)
                if (!Sfx.Has(key)) Assert.IsNull(mix.Source(key), key + ": no file, no source");
            Debug.Log("[OutsideMixTests] files now: " + string.Join(", ", OutsideMix.Keys.Select(k => $"{k} {(Sfx.Has(k) ? "yes" : "no")}")));
            yield return null; // a frame: an error or an exception in the log fails the test
        }

        [UnityTest]
        public IEnumerator TheSingleSounds_PlayOnlyWhereALayerSounds()
        {
            mix.Enter(bare);
            mix.Tick(2.01f, 0f);
            for (int i = 0; i < 100; i++) mix.Tick(0f, 10f);
            Assert.AreEqual(0, mix.Singles, "no single sound in a room with no row (1000 s)");
            mix.Enter(hall);
            mix.Tick(2.01f, 0f);
            var kinds = new HashSet<string>();
            for (int i = 0; i < 100; i++)
            {
                int before = mix.Singles;
                mix.Tick(0f, 10f);
                if (mix.Singles > before) kinds.Add(mix.LastSingle);
            }
            Assert.GreaterOrEqual(mix.Singles, 9, "1000 s in the hall: a single sound each 30 to 90 s");
            Assert.LessOrEqual(mix.Singles, 34);
            CollectionAssert.IsSubsetOf(kinds, new[] { OutsideMix.SirenBurst, OutsideMix.AmbulanceFar, OutsideMix.ThunderFar });
            Debug.Log($"[OutsideMixTests] singles: {mix.Singles} in 1000 s of game time ({string.Join(", ", kinds)})");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheTableOfTheGame_HasTheSirensAtTheEntrance_AndTheRainOnTheBridge()
        {
            OutsideMixTable game = Resources.Load<OutsideMixTable>(OutsideMixTable.ResourcePath);
            Assert.IsNotNull(game, "Resources/Audio/outside_mix.asset (OutsideMixSetup.Build)");
            Assert.AreEqual(game.rows.Count, game.rows.Select(r => r.room).Distinct().Count(), "one row a room");
            OutsideMixTable.Row hallRow = game.Find("G13b"), bridgeRow = game.Find("E2");
            Assert.IsNotNull(hallRow, "the entrance hall has a row");
            Assert.IsNotNull(bridgeRow, "the sky bridge has a row");
            // CANON (round 791): the sirens are louder at the entrance, the rain is louder on the sky bridge.
            foreach (OutsideMixTable.Row r in game.rows)
            {
                if (r != hallRow) Assert.Less(r.sirens, hallRow.sirens, r.room + ": the sirens are loudest at the entrance");
                if (r != bridgeRow) Assert.Less(Mathf.Max(r.rainGlass, r.rainWall), bridgeRow.rainGlass, r.room + ": the rain is loudest on the bridge");
            }
            foreach (string top in new[] { "E1", "E3", "E4", "E5", "G12" }) Assert.IsNotNull(game.Find(top), top + ": a tower top has a row");
            Assert.Greater(game.fadeSeconds, 0.5f, "a fade, not a cut");
            CollectionAssert.Contains(game.sirenFloors, "demo_1", "floor 1 opens the sirens");
            CollectionAssert.DoesNotContain(game.sirenFloors, "demo_2", "the ward floor does not");
            Debug.Log("[OutsideMixTests] the table: " + string.Join("; ", game.rows.Select(r => $"{r.room} {r.rainGlass:0.00}/{r.rainWall:0.00}/{r.sirens:0.00}")));
            yield return null;
        }
    }

    /// <summary>The mixer in the level: her room in Act1.unity sets the levels (RoomTracker.OnChanged), with the table of the game.</summary>
    public class OutsideMixLevelTests
    {
        private const string World = "Act1", WakeDone = "demo_h1_wake";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_outside_mix_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator InTheLevel_HerRoomSetsTheLevels()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            GameObject her = GameObject.FindGameObjectWithTag("Player");
            her.GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has(WakeDone) && !CutscenePlayer.IsPlaying && Time.timeScale > 0f && RoomTracker.Current != null;
            }, 20f);
            OutsideMix mix = OutsideMix.Instance;
            Assert.IsNotNull(mix);
            Assert.IsNotNull(mix.Table, "the table of the game");
            OutsideMixTable game = mix.Table;
            TankController tank = her.GetComponent<TankController>();
            // The six T91 sounds of round 794 are in the game: one file for each key, mono.
            foreach (string key in new[] { OutsideMix.RainGlass, OutsideMix.RainWall, OutsideMix.Sirens, OutsideMix.SirenBurst, OutsideMix.AmbulanceFar, OutsideMix.ThunderFar })
            {
                AudioClip[] clips = Sfx.Clips(key);
                Assert.AreEqual(1, clips.Length, key + ": one file in Resources/Audio/Sfx/" + key);
                Assert.AreEqual(1, clips[0].channels, key + ": mono");
                StringAssert.StartsWith(key + "_rfab_", clips[0].name, key);
            }
            Assert.IsNull(mix.Source(OutsideMix.Sirens), "no siren source in the Hold: the layer never sounded");
            // The Hold, floor 2: no row, and the sirens are shut.
            Assert.AreEqual("demo_2", RoomTracker.Current.floor, "she starts on the ward floor");
            Assert.IsFalse(mix.SirensOpen, "no sirens before floor 1");
            Assert.AreEqual(0f, mix.Target(OutsideMix.Sirens), 0.0001f);
            // The ward counter W9 has a window on the yard: rain, and still no sirens.
            yield return Go(tank, "W9");
            Assert.AreEqual(game.Find("W9").rainGlass, mix.Target(OutsideMix.RainGlass), 0.0001f, "W9: the rain on its window");
            Assert.AreEqual(0f, mix.Target(OutsideMix.Sirens), 0.0001f, "W9: the sirens wait for floor 1");
            // The entrance hall: the sirens at 100 %, by a fade.
            yield return Go(tank, "G13b");
            Assert.IsTrue(mix.SirensOpen, "floor 1 opens the sirens");
            Assert.AreEqual(1f, mix.Target(OutsideMix.Sirens), 0.0001f, "the entrance hall: the sirens at 100 %");
            Assert.Less(mix.Level(OutsideMix.Sirens), 0.5f, "the level does not jump at the door");
            yield return new WaitForSecondsRealtime(game.fadeSeconds + 0.5f);
            Assert.AreEqual(1f, mix.Level(OutsideMix.Sirens), 0.001f, "there after the fade");
            foreach (string key in new[] { OutsideMix.Sirens, OutsideMix.RainGlass })
            {
                AudioSource source = mix.Source(key);
                Assert.IsNotNull(source, "the entrance hall, " + key + ": its loop has a source");
                Assert.IsTrue(source.isPlaying && source.loop, key + " plays as a loop");
                Assert.AreEqual(0f, source.spatialBlend, 0.0001f, key + " is a layer of the place, not a point in the room");
                StringAssert.StartsWith(key + "_rfab_", source.clip.name, key);
            }
            Assert.IsNull(mix.Source(OutsideMix.RainWall), "the wall rain did not sound yet: no source");
            // The sky bridge: the rain at 100 %.
            yield return Go(tank, "E2");
            Assert.AreEqual(1f, mix.Target(OutsideMix.RainGlass), 0.0001f, "the sky bridge: the rain at 100 %");
            Assert.AreEqual(game.Find("E2").sirens, mix.Target(OutsideMix.Sirens), 0.0001f);
            yield return new WaitForSecondsRealtime(game.fadeSeconds + 0.5f);
            Assert.Greater(mix.Source(OutsideMix.RainGlass).volume, mix.Source(OutsideMix.Sirens).volume, "on the bridge the rain is louder than the sirens");
            // The open offices: no window, no row.
            yield return Go(tank, "G25");
            Assert.IsNull(game.Find("G25"));
            foreach (string key in OutsideMix.Keys) Assert.AreEqual(0f, mix.Target(key), 0.0001f, "G25, " + key);
            // W9 again: its siren level now.
            yield return Go(tank, "W9");
            Assert.AreEqual(game.Find("W9").sirens, mix.Target(OutsideMix.Sirens), 0.0001f, "W9 after floor 1: its sirens");
        }

        private static IEnumerator Go(TankController tank, string roomId)
        {
            Room room = Room.Of(roomId);
            Assert.IsNotNull(room, roomId);
            Vector3 c = room.Centre;
            UnityEngine.AI.NavMeshHit hit = default;
            bool on = UnityEngine.AI.NavMesh.SamplePosition(new Vector3(c.x, room.BaseY, c.z), out hit, 4f, UnityEngine.AI.NavMesh.AllAreas);
            tank.Teleport(on ? hit.position : new Vector3(c.x, room.BaseY + 0.05f, c.z), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == roomId, 5f);
            Assert.AreEqual(roomId, RoomTracker.CurrentId, "she is in " + roomId);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
