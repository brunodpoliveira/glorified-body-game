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
using GlorifiedBody.Destruction;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The fire, the sprinklers and the ward door of W3 (2026-11-27) in the real level, in the puzzle mode (no enemies).
    /// Her full circle of mk_erebus sets a burnable thing alight, fire spreads in the paper room G8, and the pull stations strobe.
    /// Batch: tools/unity.sh test playmode WardDoorFireTests.
    /// </summary>
    public class WardDoorFireTests
    {
        private GameObject lucy;
        private TankController tank;
        private PsychicPowers powers;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_ward_fire_tests");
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
            powers = lucy.GetComponent<PsychicPowers>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
        }

        private IEnumerator GoTo(Vector3 floor, float yaw)
        {
            tank.Teleport(floor + Vector3.up * 0.05f, yaw);
            yield return new WaitForSeconds(0.4f);
        }

        private static string RoomOf(Vector3 p) => Room.At(p + Vector3.up * 0.1f)?.id ?? "-";

        [UnityTest]
        public IEnumerator HerFire_OnABurnableThing_LightsIt_AndTheSprinklersStart()
        {
            // A prop she can lock on that burns, in a room with sprinklers.
            LockOnTargetable target = UnityEngine.Object.FindObjectsByType<LockOnTargetable>(FindObjectsSortMode.None)
                .Where(t => t.IsProp && LaserFire.Burnable(t.gameObject) && !FireAlarm.OwnsFlames(t.gameObject) && Sprinklers.Of(RoomOf(t.transform.position)) != null)
                .OrderBy(t => RoomOf(t.transform.position) == "G8" ? 0 : 1).FirstOrDefault();
            Assert.IsNotNull(target, "a burnable prop in a room with sprinklers");
            string roomId = RoomOf(target.transform.position);
            Room room = Room.Of(roomId);
            Vector3 at = target.transform.position;
            Vector3 stand = at + (room.Centre - at).normalized * 1.8f;
            stand.y = room.BaseY;
            Vector3 look = at - stand;
            yield return GoTo(stand, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
            powers.Select(PowerKind.Fire);
            int before = ThingFire.Burning;
            powers.FireAt(powers.Selected, 1f, target, 1f);
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[WardDoorFireTests] her fire on {target.name} in {roomId}: fires {before} to {ThingFire.Burning}, result {powers.LastResult}");
            Assert.IsTrue(ThingFire.IsBurning(target.gameObject) || (target.GetComponentInParent<Breakable>() is Breakable b && ThingFire.IsBurning(b.gameObject)), "the thing burns");
            Assert.IsTrue(Sprinklers.Of(roomId).Running, "the fire starts the sprinklers of its room");
            Assert.Greater(FireFx.Live.Count, 0, "the flames are in the live list");
        }

        [UnityTest]
        public IEnumerator HerFire_OnAPerson_StartsTheSprinklers_AndAStunDoesNot()
        {
            // Bruno (2026-11-27): "check if erebus triggers sprinklers". The power itself, on a person, in W9 and then in W11.
            foreach ((string roomId, float charge, bool wanted) in new[] { ("W11", 0.5f, false), ("W9", 1f, true) })
            {
                Room room = Room.Of(roomId);
                Sprinklers water = Sprinklers.Of(roomId);
                Assert.IsNotNull(water, roomId + " has sprinklers");
                yield return GoTo(room.Centre, 0f);
                var person = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                person.name = "Test_Person_" + roomId;
                person.transform.position = room.Centre + new Vector3(0f, 1f, 1.4f);
                person.AddComponent<Health>();
                person.AddComponent<LockOnTargetable>();
                Physics.SyncTransforms();
                powers.Select(PowerKind.Fire);
                powers.FireAt(powers.Selected, charge, person.GetComponent<LockOnTargetable>(), 1f);
                yield return new WaitForSeconds(0.6f);
                bool burns = person.GetComponent<BurningStatus>() is BurningStatus b && b.IsBurning;
                Debug.Log($"[WardDoorFireTests] mk_erebus at {charge:0.0} on a person in {roomId}: burns {burns}, the water runs {water.Running}, result {powers.LastResult}");
                Assert.AreEqual(wanted, burns, wanted ? "a full circle sets a person on fire" : "a part charge only stuns");
                Assert.AreEqual(wanted, water.Running, wanted ? "and starts the sprinklers of the room" : "and starts no water");
                water.Stop();
                UnityEngine.Object.Destroy(person);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator FireSpreads_InThePaperRoom_G8()
        {
            Room g8 = Room.Of("G8");
            Assert.IsNotNull(g8, "G8");
            var burnable = Breakable.All.Where(b => b != null && !b.IsBroken && LaserFire.Burns(b.Material) && g8.Contains(b.Bounds.center, 0.2f)).ToList();
            Debug.Log($"[WardDoorFireTests] G8 burnable breakables: {burnable.Count} ({string.Join(", ", burnable.Take(12).Select(b => b.name))})");
            var greebles = Greeble.All.Where(g => g != null && g8.Contains(g.transform.position, 0.2f)).ToList();
            Debug.Log($"[WardDoorFireTests] G8 things on the tables: {greebles.Count} (the room has no paper to burn: a finding for Bruno)");
            // Two boxes of files, 0.8 m apart, in the middle of G8 (the room as built has no paper; the test makes its own).
            GameObject Box(string n, Vector3 at)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = n;
                b.transform.position = at;
                b.transform.localScale = new Vector3(0.4f, 0.3f, 0.3f);
                b.AddComponent<LockOnTargetable>().SetProp(true);
                return b;
            }
            Vector3 c = g8.Centre + Vector3.up * 0.15f;
            GameObject boxA = Box("Test_Files_A", c), boxB = Box("Test_Files_B", c + new Vector3(0.8f, 0f, 0f));
            Physics.SyncTransforms();
            Assert.IsTrue(LaserFire.Burnable(boxA), "a prop box burns");
            Sprinklers water = Sprinklers.Of("G8");
            yield return GoTo(g8.Centre, 0f);
            ThingFire fire = ThingFire.Start(boxA, boxA.GetComponent<Collider>().bounds);
            Assert.IsNotNull(fire);
            yield return new WaitForSeconds(5f);
            Debug.Log($"[WardDoorFireTests] G8 spread from {boxA.name}: {(fire != null ? fire.Spread : -1)}, B burns {ThingFire.IsBurning(boxB)}, the water runs {water != null && water.Running}");
            Assert.IsTrue(ThingFire.IsBurning(boxB), "the fire walks to the box beside it");

            // The same fire outside a paper room does not spread.
            Room w9 = Room.Of("W9");
            Vector3 d = w9.Centre + Vector3.up * 0.15f;
            GameObject boxC = Box("Test_Files_C", d), boxD = Box("Test_Files_D", d + new Vector3(0.8f, 0f, 0f));
            Physics.SyncTransforms();
            ThingFire other = ThingFire.Start(boxC, boxC.GetComponent<Collider>().bounds);
            Assert.IsNotNull(other);
            yield return new WaitForSeconds(3.5f);
            Assert.IsFalse(ThingFire.IsBurning(boxD), "no spread in W9");
            foreach (GameObject x in new[] { boxA, boxB, boxC, boxD }) UnityEngine.Object.Destroy(x);
        }

        [UnityTest]
        public IEnumerator TheSprinklers_FlashTheStrobesOfThePullStations()
        {
            Sprinklers s = Room.All.Select(r => Sprinklers.Of(r.id)).FirstOrDefault(x => x != null && x.GetComponentInParent<Room>().GetComponentsInChildren<DoorLever>(true).Any(l => l.transform.Find("Alarm_Model") != null));
            Assert.IsNotNull(s, "a room with sprinklers and a pull station");
            yield return GoTo(s.GetComponentInParent<Room>().Centre, 0f);
            s.Run("test");
            Assert.Greater(s.strobes.Length, 0, "a strobe on each pull station");
            bool seenOn = false, seenOff = false;
            float t0 = Time.time;
            while (Time.time - t0 < 2.2f)
            {
                bool on = s.strobes.Any(x => x != null && x.activeSelf);
                seenOn |= on;
                seenOff |= !on;
                yield return null;
            }
            Assert.IsTrue(seenOn && seenOff, "the strobes flash");
            s.Stop();
            yield return null;
            Assert.IsFalse(s.strobes.Any(x => x != null && x.activeSelf), "off when the water stops");
        }

        private static string Still(string name)
        {
            string path = Path.Combine(BotArgs.RunDirOrData, "shots", "ward_door_" + name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool ok = ShotRenderer.Render(Camera.main, path, 1280, 720, true);
            Debug.Log($"[WardDoorFireTests] still {name}: {path} ({ok})");
            return path;
        }

        [UnityTest]
        public IEnumerator TheWardDoor_ShowsTheWardOnce_ThenLucySaysHerLine()
        {
            WardDoor door = UnityEngine.Object.FindObjectsByType<WardDoor>(FindObjectsSortMode.None).FirstOrDefault();
            Assert.IsNotNull(door, "the ward door of W3");
            Room w3 = door.GetComponentInParent<Room>();
            Assert.AreEqual("W3", w3 != null ? w3.id : "-", "in W3");
            Assert.IsFalse(door.Seen);
            Assert.IsNotEmpty(door.line, "her line from game/lines/W3_ward_door.md");
            Assert.IsFalse(door.beyond.activeSelf, "the ward beyond is off until the shot");
            Vector3 stand = new Vector3(door.Point.x, w3.BaseY, door.Point.z - 0.3f);
            yield return GoTo(stand, 0f);
            yield return new WaitForSeconds(0.6f);
            // The wall stays solid: she never walks through the door.
            Assert.IsTrue(Physics.Raycast(new Vector3(door.Point.x, w3.BaseY + 1f, door.Point.z), Vector3.forward, out RaycastHit wallHit, 1.2f, ~0, QueryTriggerInteraction.Ignore), "a collider closes the doorway");
            Debug.Log($"[WardDoorFireTests] the doorway is closed by {wallHit.collider.name}");
            Interactor who = lucy.GetComponent<Interactor>();
            Still("0_room");
            Assert.AreEqual("ward_shot:" + door.name, door.Confirm(who));
            Assert.IsTrue(GameManager.Instance.IsCutscene, "the world stops");
            yield return new WaitForSecondsRealtime(WardDoor.OpenSeconds * 0.85f);
            Still("1_open");
            yield return WaitUntil(() => door.InShot, 3f);
            Assert.IsTrue(door.InShot, "the camera cuts to the ward beyond");
            Assert.IsTrue(door.beyond.activeSelf);
            yield return new WaitForSecondsRealtime(1.2f);
            Still("2_beyond_a");
            yield return new WaitForSecondsRealtime(3.2f);
            Still("3_beyond_b");
            yield return WaitUntil(() => !door.Playing, 12f);
            Assert.IsFalse(door.Playing);
            Assert.IsTrue(door.Seen, "the flag is up");
            Assert.IsTrue(GameManager.Instance.IsPlaying, "play goes on");
            Assert.IsFalse(door.beyond.activeSelf, "the ward beyond is off again");
            Assert.Less(Quaternion.Angle(door.leftHinge.localRotation, Quaternion.identity), 1f, "the leaves are shut");
            yield return new WaitForSeconds(0.5f);
            Still("4_closed");
            Assert.AreEqual("ward_line:" + door.name, door.Confirm(who));
            yield return null;
            Assert.IsTrue(SubtitleService.Lines.Any(l => l.Text != null && l.Text.Contains("beds")), "her line shows");
            Assert.AreEqual(1, door.Shots, "the shot plays once");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
