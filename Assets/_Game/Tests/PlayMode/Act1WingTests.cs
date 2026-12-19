#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Boss;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The act 1 expansion in Act1.unity (round 778, Act1Wing): the wing door behind the fall of the Dining Hall, the palm of the
    /// executive at the lift T1, the desk safe and the DUTY KEY in the suite, the lift T2, the spawns after the key, the posts of the
    /// optional rooms, the grabbers of the dust tunnel, the rolling shelves of the store, and the logs and scans at their places.
    /// Each test prints its numbers ("[Act1WingTests]").
    /// Batch: tools/unity.sh test playmode GlorifiedBody.Tests.PlayMode.Act1WingTests.
    /// </summary>
    public class Act1WingTests
    {
        private const string World = "Act1", WakeDone = "demo_h1_wake";
        private const string HallFallen = "act1_g18_fallen", WingOpen = "act1_wing_open", T1Open = "act1_t1_palm", SafeOpen = "act1_e3_safe_open";
        private const string KeyTaken = "demo_duty_key_taken", HallTeam = "act1_g13b_team", BridgeGuards = "act1_e2_guards";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_act1_wing_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (SafeKeypadUI.IsOpen) SafeKeypadUI.Instance.Close();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheWingDoor_StaysShutUntilTheHallFalls_ThenFourSoldiersSweepTheWing()
        {
            yield return Freed();
            FireDoor door = All<FireDoor>().FirstOrDefault(d => d.name == "FireDoor_P0_G24");
            Assert.IsNotNull(door, "the wing door");
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "it is shut at the start");
            Assert.IsFalse(door.canBreak, "nothing breaks it");
            Assert.IsNotNull(Figure("P0_Door_Nurse"), "the nurse behind the glass");
            Transform team = Named("P1_Wing_Team");
            Assert.IsNotNull(team, "the group of the wing team");
            Assert.IsFalse(team.Cast<Transform>().Any(t => t.gameObject.activeInHierarchy), "no soldier in the wing before the hall falls (a FlagGate hides its children)");

            // The squad of the Dining Hall: the six, then the armour that steps out at three standing. All dead: the hall has fallen.
            SquadFallen fallen = All<SquadFallen>().FirstOrDefault(s => s.name == "G18_Squad_Fallen");
            Assert.IsNotNull(fallen, "the watcher of the squad");
            Assert.IsNotNull(fallen.squad, "its squad");
            Assert.IsFalse(StoryFlags.Has(HallFallen));
            int killed = 0;
            float until = Time.realtimeSinceStartup + 40f;
            while (!StoryFlags.Has(HallFallen) && Time.realtimeSinceStartup < until)
            {
                foreach (Health h in fallen.squad.GetComponentsInChildren<Health>())
                    if (!h.IsDead) { h.Kill(); killed++; }
                yield return new WaitForSeconds(0.5f);
            }
            Assert.IsTrue(StoryFlags.Has(HallFallen), $"the hall falls when the squad is dead ({killed} killed, {fallen.Standing} standing)");
            Assert.GreaterOrEqual(killed, 7, "the six and the armour");

            yield return WaitUntil(() => StoryFlags.Has(WingOpen) && door.Current == FireDoor.State.Open, 5f);
            Assert.IsTrue(StoryFlags.Has(WingOpen), "the trigger of the wing");
            Assert.AreEqual(FireDoor.State.Open, door.Current, "the wing door opens");
            yield return WaitUntil(() => team.GetComponentsInChildren<Health>().Length == 4, 10f);
            Health[] four = team.GetComponentsInChildren<Health>();
            Assert.AreEqual(4, four.Length, "a fireteam of four in the wing");
            foreach (Health h in four)
            {
                Room at = Room.At(h.transform.position + Vector3.up * 0.1f);
                Assert.IsNotNull(at, h.name + " stands in a room");
                StringAssert.StartsWith("P", at.id, h.name + " stands in the wing");
                Assert.IsTrue(NavMesh.SamplePosition(h.transform.position, out _, 0.6f, NavMesh.AllAreas), h.name + " stands on the NavMesh");
            }
            yield return WaitUntil(() => Figure("P0_Door_Nurse") == null, 5f);
            Assert.IsNull(Figure("P0_Door_Nurse"), "the nurse left the door");
            Debug.Log($"[Act1WingTests] the wing door: {killed} of the squad killed, the door {door.Current}, the team: {string.Join(", ", four.Select(h => h.name + " in " + Room.At(h.transform.position + Vector3.up * 0.1f).id))}");
        }

        [UnityTest]
        public IEnumerator ThePalm_TheBedBringsTheExecutiveToTheReader_AliveOrDead_AndTheLiftOpens()
        {
            yield return Freed();
            GameObject bed = GameObject.Find("P4_Bed");
            Assert.IsNotNull(bed, "the bed");
            BedRider rider = bed.GetComponent<BedRider>();
            PalmReader palm = All<PalmReader>().FirstOrDefault();
            Assert.IsNotNull(palm, "the palm reader");
            LiftRide up = All<LiftRide>().First(l => l.requiredFlag == T1Open);
            GameObject lucy = Her();
            Interactor hand = lucy.GetComponent<Interactor>();
            StringAssert.StartsWith("lift_locked:", up.Confirm(hand), "the lift T1 is shut before the palm");
            Assert.AreEqual("P4", Room.At(bed.transform.position + Vector3.up * 0.2f).id, "the bed stands in the private room");
            yield return WaitUntil(() => rider.Carries, 5f);
            Assert.IsTrue(rider.Carries, "the executive is on the bed");
            Health man = rider.Person.GetComponentInChildren<Health>();
            Assert.IsFalse(StoryFlags.Has(T1Open));
            Assert.IsTrue(rider.Person.GetComponentsInChildren<LockOnTargetable>().All(t => t.IsHeavy), "mk_orzabal does not lift him off the bed");

            // Dead: the body stays on the bed (the palm works alive or dead).
            man.Kill();
            yield return new WaitForSeconds(3f);
            Vector3 seat = bed.transform.TransformPoint(rider.seat);
            Assert.Less(Flat(Hips(rider.Person).position, seat), 0.5f, "the dead body lies on the bed");

            // The bed in front of the lift door (her carry with mk_orzabal: the test moves it).
            Vector3 atDoor = new Vector3(palm.transform.position.x - 1.0f, bed.transform.position.y, palm.transform.position.z + 0.4f);
            Rigidbody body = bed.GetComponent<Rigidbody>();
            if (body != null) { body.position = atDoor; body.linearVelocity = Vector3.zero; }
            bed.transform.position = atDoor;
            Physics.SyncTransforms();
            yield return WaitUntil(() => StoryFlags.Has(T1Open), 3f);
            seat = bed.transform.TransformPoint(rider.seat);
            float off = Flat(Hips(rider.Person).position, seat);
            Assert.Less(off, 0.5f, "the body came with the bed");
            Assert.IsTrue(StoryFlags.Has(T1Open), "his palm opens the lift");
            Assert.AreEqual(1, palm.Reads);
            yield return null;
            Assert.IsFalse(Named("T1_Door").gameObject.activeInHierarchy, "the door of the car is open");
            Debug.Log($"[Act1WingTests] the palm: the bed at {atDoor:F1}, the body {off:0.00} m from its place on the bed, {T1Open} up");
        }

        [UnityTest]
        public IEnumerator TheLiftT1_CarriesHerAndWhatStandsInItsCar_ToTheTopAndBack()
        {
            yield return Freed();
            StoryFlags.Raise(T1Open);
            yield return null;
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            Interactor hand = lucy.GetComponent<Interactor>();
            LiftRide up = All<LiftRide>().First(l => l.requiredFlag == T1Open);
            LiftRide down = All<LiftRide>().First(l => l.destination == up.car.name);
            // Up.
            tank.Teleport(up.car.position, 270f);
            yield return new WaitForSeconds(0.5f);
            StringAssert.StartsWith("lift:", up.Confirm(hand));
            yield return WaitUntil(() => RoomTracker.CurrentId == "E1", 6f);
            Assert.AreEqual("E1", RoomTracker.CurrentId, "she is in the executive reception");
            yield return new WaitForSeconds(1.5f);
            // Down, with the small Puritas in the car.
            GameObject copy = GameObject.Find("Copy_Puritas");
            Assert.IsNotNull(copy, "the copy of Puritas in the conference room");
            Assert.AreEqual("G12", copy.GetComponentInParent<Room>().id);
            Vector3 inCar = down.car.position + down.car.right * 0.6f + Vector3.up * 0.4f;
            Rigidbody rb = copy.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = inCar; rb.linearVelocity = Vector3.zero; }
            copy.transform.position = inCar;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.6f);
            int before = down.Carried;
            StringAssert.StartsWith("lift:", down.Confirm(hand));
            yield return WaitUntil(() => RoomTracker.CurrentId == "G13b", 6f);
            Assert.AreEqual("G13b", RoomTracker.CurrentId, "she is back in the main entrance");
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(before + 1, down.Carried, "the lift carried one thing");
            Assert.Less(Flat(copy.transform.position, up.car.position), 1.3f, "the copy stands in the car on floor 1");
            Assert.Less(Mathf.Abs(copy.transform.position.y - up.car.position.y), 1.5f, "at the floor of the hall");
            Debug.Log($"[Act1WingTests] the lift T1: up to E1, down with the copy, which stands {Flat(copy.transform.position, up.car.position):0.00} m from the middle of the car");
        }

        [UnityTest]
        public IEnumerator TheSafe_AWrongCodeBuzzes_TheCodeOpensIt_TheKeyWakesT2AndBringsTheSpawns()
        {
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            Interactor hand = lucy.GetComponent<Interactor>();
            DeskSafe safe = All<DeskSafe>().FirstOrDefault();
            Assert.IsNotNull(safe, "the desk safe");
            // Round 783 (Bruno: "yes, digits on the keys, scan too dim to read"): a digit on each key, no digit plate.
            Assert.IsNull(Named("E3_Safe_Digits"), "no digit plate on the safe");
            for (int n = 1; n <= 9; n++) Assert.IsNotNull(Named($"Key_{n}_Digit"), $"the key {n} carries its digit");
            ItemPickup key = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(p => p.item != null && p.item.itemId == "duty_key");
            Assert.AreEqual("E3", key.GetComponentInParent<Room>(true).id, "the DUTY KEY is in the suite of the chief");
            Assert.IsFalse(key.gameObject.activeInHierarchy, "behind the door of the safe");
            LiftRide t2Up = All<LiftRide>().First(l => l.requiredFlag == KeyTaken && l.GetComponentInParent<Room>().id == "G13b");
            LiftRide t2Down = All<LiftRide>().First(l => l.requiredFlag == KeyTaken && l.GetComponentInParent<Room>().id == "E3");
            StringAssert.StartsWith("lift_locked:", t2Up.Confirm(hand), "T2 is out of service before the key");

            tank.Teleport(safe.Point + Vector3.forward * 1.0f - Vector3.up * (safe.Point.y - Room.Of("E3").BaseY), 180f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "E3", 5f);
            Assert.AreEqual("E3", RoomTracker.CurrentId, "she stands in the suite");
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(safe, hand.FindFocus(), "the Interact key reaches the safe");
            Assert.IsTrue(SafeKeypadUI.Open(safe), "the keypad opens");
            SafeKeypadUI pad = SafeKeypadUI.Instance;
            // A wrong code: the digits of the mirror as she sees them (9, 1, 6, 7).
            foreach (int digit in new[] { 9, 1, 6, 7 }) Assert.IsFalse(pad.Press(digit - 1));
            Assert.AreEqual(1, safe.Tries);
            Assert.IsFalse(StoryFlags.Has(SafeOpen), "a wrong code opens nothing");
            Assert.IsTrue(SafeKeypadUI.IsOpen, "no lockout: the keypad stays");
            StringAssert.Contains("buzz", pad.Message);
            // The code, flipped left to right: 7, 3, 4, 9.
            bool opened = false;
            foreach (int digit in new[] { 7, 3, 4, 9 }) opened = pad.Press(digit - 1);
            Assert.IsTrue(opened, "7349 opens the safe");
            Assert.IsTrue(StoryFlags.Has(SafeOpen));
            yield return WaitUntil(() => !SafeKeypadUI.IsOpen && key.gameObject.activeInHierarchy, 4f);
            Assert.IsFalse(SafeKeypadUI.IsOpen, "the keypad closes by itself");
            Assert.IsTrue(key.gameObject.activeInHierarchy, "the key shows in the open safe");
            Assert.IsFalse(safe.gameObject.activeInHierarchy, "the door of the safe is gone");
            ItemPickup note = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "L56_Chief_Note");
            Assert.IsNotNull(note, "the chief's note L56 is in the safe");

            // She stands at the door of the bridge when the key's flag comes up. The camera there draws the bridge (its sight list), so
            // the gate of the guards waits (FlagGate.waitUnseen). At the safe no camera draws the bridge, and they stand at once, unseen.
            Vector3 suite = lucy.transform.position;
            Room e3 = Room.Of("E3"), e2 = Room.Of("E2");
            Room.Exit toBridge = e3.exits.First(e => e.to == "E2");
            Vector3 atDoor = e3.transform.position + toBridge.mouth - toBridge.outward * 0.7f;
            tank.Teleport(new Vector3(atDoor.x, e3.BaseY + 0.05f, atDoor.z), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "E3" && RoomTracker.IsDrawn(e2), 3f);
            Assert.IsTrue(RoomTracker.IsDrawn(e2), "the camera at the door of the bridge draws the bridge");

            // She takes the key: its flag, T2 awake at both ends, the soldiers in the hall, the guards on the bridge.
            Assert.IsTrue(hand.Inventory.TryAdd(key.item));
            yield return WaitUntil(() => StoryFlags.Has(KeyTaken), 3f);
            Assert.IsTrue(StoryFlags.Has(KeyTaken), "the beat of the suite raises the key's flag");
            yield return WaitUntil(() => StoryFlags.Has(HallTeam) && StoryFlags.Has(BridgeGuards), 3f);
            Assert.IsTrue(StoryFlags.Has(HallTeam), "the fireteam of the main entrance");
            Assert.IsTrue(StoryFlags.Has(BridgeGuards), "the guards of the sky bridge");
            Transform hall = Named("G13b_Key_Team"), bridge = Named("E2_Key_Guards");
            yield return WaitUntil(() => hall.GetComponentsInChildren<Health>().Length == 4, 10f);
            Assert.AreEqual(4, hall.GetComponentsInChildren<Health>().Length, "four soldiers between the lift doors");
            // The camera draws the bridge, so its gate waits: the guards stand there when she steps onto it.
            Assert.AreEqual(0, bridge.GetComponentsInChildren<Health>().Length, "no guard pops up in her sight");
            tank.Teleport(new Vector3(e2.Centre.x, e2.BaseY + 0.05f, e2.Centre.z - 9f), 0f);
            yield return WaitUntil(() => bridge.GetComponentsInChildren<Health>().Length == 2, 10f);
            Assert.AreEqual(2, bridge.GetComponentsInChildren<Health>().Length, "two guards on the bridge");
            foreach (Health h in bridge.GetComponentsInChildren<Health>()) h.GetComponent<SoldierBrain>().enabled = false;
            foreach (Health h in hall.GetComponentsInChildren<Health>()) Assert.AreEqual("G13b", Room.At(h.transform.position + Vector3.up * 0.1f).id, h.name);
            foreach (Health h in bridge.GetComponentsInChildren<Health>()) Assert.AreEqual("E2", Room.At(h.transform.position + Vector3.up * 0.1f).id, h.name);
            foreach (Health h in hall.GetComponentsInChildren<Health>()) h.GetComponent<SoldierBrain>().enabled = false; // the ride down is the test, not the fight
            tank.Teleport(suite, 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "E3", 3f);
            StringAssert.StartsWith("lift:", t2Down.Confirm(hand), "T2 goes down from the suite");
            yield return WaitUntil(() => RoomTracker.CurrentId == "G13b", 6f);
            Assert.AreEqual("G13b", RoomTracker.CurrentId, "T2 lands in the main entrance");
            yield return new WaitForSeconds(1.2f);
            StringAssert.StartsWith("lift:", t2Up.Confirm(hand), "and it goes up again: a two-way shortcut");
            yield return WaitUntil(() => RoomTracker.CurrentId == "E3", 6f);
            Assert.AreEqual("E3", RoomTracker.CurrentId);
            Debug.Log($"[Act1WingTests] the safe: {safe.Tries} tries, the key's flag, {hall.GetComponentsInChildren<Health>().Length} soldiers in G13b, {bridge.GetComponentsInChildren<Health>().Length} guards in E2, T2 both ways");
        }

        [UnityTest]
        public IEnumerator TheOptionalRooms_ThreeArmoursInE4_FourGuardsInT2b_HoldTheirPosts_AndTheFireStairJoinsThem()
        {
            yield return Freed();
            GameObject lucy = Her();
            Interactor hand = lucy.GetComponent<Interactor>();
            TankController tank = lucy.GetComponent<TankController>();
            Health[] armours = All<Health>().Where(h => h.name.StartsWith("E4_Armour_")).ToArray();
            Health[] guards = All<Health>().Where(h => h.name.StartsWith("T2b_Guard_")).ToArray();
            Assert.AreEqual(3, armours.Length, "three power armours in the executive rooms");
            Assert.AreEqual(4, guards.Length, "four guards on the records floor");
            foreach (Health h in armours) Assert.AreEqual("E4", Room.At(h.transform.position + Vector3.up * 0.1f).id, h.name);
            foreach (Health h in guards) Assert.AreEqual("T2b", Room.At(h.transform.position + Vector3.up * 0.1f).id, h.name);
            foreach (Health h in armours.Concat(guards))
            {
                Assert.IsTrue(h.GetComponent<LockOnTargetable>() != null, h.name + " is a target");
                Assert.IsTrue(NavMesh.SamplePosition(h.transform.position, out _, 0.8f, NavMesh.AllAreas), h.name + " stands on the NavMesh");
                h.GetComponent<SoldierBrain>().enabled = false;
            }
            Assert.IsTrue(armours[0].GetComponentsInChildren<Scannable>(true).Concat(armours[1].GetComponentsInChildren<Scannable>(true)).Concat(armours[2].GetComponentsInChildren<Scannable>(true)).Any(s => s.raiseFlag == "act1_c16"), "the scan C16 is on an armour");
            // The fire stair: the suite to the records floor and back.
            LiftRide stairDown = All<LiftRide>().First(l => l.name == "E3_Stair_Door"), stairUp = All<LiftRide>().First(l => l.name == "T2b_Stair_Door");
            tank.Teleport(stairDown.transform.position + Vector3.forward * 1.0f - Vector3.up * 1.05f, 180f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "E3", 5f);
            StringAssert.StartsWith("lift:", stairDown.Confirm(hand));
            yield return WaitUntil(() => RoomTracker.CurrentId == "T2b", 6f);
            Assert.AreEqual("T2b", RoomTracker.CurrentId, "the fire stair goes down to the records floor");
            yield return new WaitForSeconds(1.2f);
            StringAssert.StartsWith("lift:", stairUp.Confirm(hand));
            yield return WaitUntil(() => RoomTracker.CurrentId == "E3", 6f);
            Assert.AreEqual("E3", RoomTracker.CurrentId, "and up again");
            Debug.Log($"[Act1WingTests] the posts: {armours.Length} armours in E4, {guards.Length} guards in T2b, the fire stair both ways");
        }

        [UnityTest]
        public IEnumerator TheDustTunnel_TwoGrabbersReachForHer()
        {
            yield return Freed();
            TunnelGrabbers grabbers = All<TunnelGrabbers>().FirstOrDefault();
            Assert.IsNotNull(grabbers, "the grabbers of U0");
            Assert.AreEqual(2, grabbers.mouths.Length, "two mouths");
            Assert.AreEqual(0, grabbers.Sent, "none while she is somewhere else");
            Room u0 = Room.Of("U0");
            Her().GetComponent<TankController>().Teleport(new Vector3(u0.Centre.x, u0.BaseY, u0.Centre.z), 0f);
            yield return WaitUntil(() => grabbers.Sent >= 2, grabbers.first + grabbers.every + 6f);
            Assert.GreaterOrEqual(grabbers.Sent, 2, "both mouths send a grabber");
            Assert.AreEqual("U0", RoomTracker.CurrentId);
            yield return WaitUntil(() => grabbers.Holds >= 1, 6f);
            Debug.Log($"[Act1WingTests] the dust tunnel: {grabbers.Sent} grabbers sent, {grabbers.Holds} holds on her (she stood still)");
            Assert.GreaterOrEqual(grabbers.Holds, 1, "a grabber takes her when she stands still");
        }

        [UnityTest]
        public IEnumerator TheStore_TheRollingShelvesOpenOneAisleAtATime_OverThreePills()
        {
            yield return Freed();
            RailShelf[] shelves = All<RailShelf>().OrderBy(s => s.name).ToArray();
            Assert.AreEqual(3, shelves.Length, "three rolling shelves");
            RailShelf a = shelves[0], b = shelves[1], c = shelves[2];
            yield return null;
            Assert.AreEqual("W17", Room.At(a.transform.position + Vector3.up * 0.2f).id, "they stand in the store");
            float gap = a.Length - 2f * a.width;
            Assert.Greater(gap, 1.0f, "one free aisle");
            // The south and the middle shelf cannot move: the next shelf is in the way. Only the north shelf has room.
            Assert.AreEqual(a.Place, a.MoveTo(a.Length), 0.01f, "the south shelf is blocked");
            Assert.AreEqual(b.Place, b.MoveTo(b.Length), 0.01f, "the middle shelf is blocked");
            ItemPickup[] pills = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None).Where(p => p.name.StartsWith("W17_Stack_")).ToArray();
            Assert.AreEqual(3, pills.Length, "three pills under the shelves");
            bool Covered(ItemPickup p) => shelves.Any(s => s.GetComponent<Collider>().bounds.Contains(p.transform.position));
            Assert.IsTrue(pills.All(Covered), "every pill lies under a shelf at the start");
            Assert.AreEqual(c.Length, c.MoveTo(c.Length), 0.01f, "the north shelf rolls into the free aisle");
            Physics.SyncTransforms();
            // Each move opens the aisle over one pill (the shelf that moved covers the pill before it again: she takes each pill in its turn).
            ItemPickup Pill(string name) => pills.First(p => p.name == name);
            Assert.IsFalse(Covered(Pill("W17_Stack_Capsule")), "the MK capsule is free");
            Assert.AreEqual(1, pills.Count(p => !Covered(p)), "only that pill");
            Assert.Greater(b.MoveTo(b.Length), b.width, "now the middle shelf rolls");
            Physics.SyncTransforms();
            Assert.IsFalse(Covered(Pill("W17_Stack_Short")), "the SHORT capsule is free");
            Assert.Greater(a.MoveTo(a.Length), 0.5f, "and then the south shelf");
            Physics.SyncTransforms();
            Assert.IsFalse(Covered(Pill("W17_Stack_Second_Wind")), "the second wind pill is free");
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Mathf.Abs(a.transform.position.y - b.transform.position.y), 0.01f, "the shelves stay on the rail");
            Assert.IsTrue(shelves.All(s => s.GetComponent<LockOnTargetable>().IsProp), "mk_orzabal reaches a shelf");
            Debug.Log($"[Act1WingTests] the store: the aisle {gap:0.00} m, the shelves at {a.Place:0.00}, {b.Place:0.00}, {c.Place:0.00} m on the rail, 3 pills free");
        }

        [UnityTest]
        public IEnumerator TheWords_EveryNewLogAndScanIsAtItsPlace_AndTheAudioLogsShowTheirBrief()
        {
            yield return Freed();
            var pickups = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            (string id, string room)[] logs =
            {
                ("l50", "P5"), ("l51", "P2"), ("l52", "P3"), ("l53", "P4"), ("l54", "E1"), ("l55", "E5"), ("l56", "E3"), ("l57", "T2b"), ("l58", "E4"),
                ("l59", "G12"), ("l60", "G24"), ("l61", "P0"), ("l62", "G13b"), ("l63", "P5"), ("l64", "G12"), ("l65", "E3"), ("l66", "T2b"), ("l67", "P5"),
            };
            foreach ((string id, string room) in logs)
            {
                ItemPickup p = pickups.FirstOrDefault(x => x.item != null && x.item.itemId.StartsWith(id + "_"));
                Assert.IsNotNull(p, id + " has a pickup");
                Assert.AreEqual(room, p.GetComponentInParent<Room>(true).id, id + " lies in its room");
                Assert.Greater(p.item.logText.Length, 20, id + " has its words");
            }
            foreach (string audio in new[] { "l63", "l64", "l65", "l66" })
                StringAssert.StartsWith("PLACEHOLDER", pickups.First(x => x.item != null && x.item.itemId.StartsWith(audio + "_")).item.logText, audio + " shows its brief (round 775)");
            ItemPickup l34 = pickups.First(x => x.item != null && x.item.itemId == "l34_key_log");
            Assert.AreEqual("G19", l34.GetComponentInParent<Room>(true).id, "the key log stays by the empty hook");
            Scannable[] scans = UnityEngine.Object.FindObjectsByType<Scannable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            (string flag, string room)[] where = { ("act1_c14", "E3"), ("act1_c15", "T2b"), ("act1_c16", "E4"), ("act1_c17", "P4") };
            foreach ((string flag, string room) in where)
            {
                Scannable s = scans.FirstOrDefault(x => x.raiseFlag == flag);
                Assert.IsNotNull(s, "the scan of " + flag);
                Assert.AreEqual(room, Room.At(s.transform.position).id, flag + " is in its room");
                Assert.Greater(s.caption.Length, 20, flag + " has its card");
            }
            Scannable mirror = scans.First(x => x.raiseFlag == "act1_c14");
            Assert.IsFalse(mirror.caption.Contains("7349"), "the scan of the mirror never shows the code");
            StringAssert.Contains("too dim", mirror.caption, "the scan is too dim to read the digits (round 783)");
            foreach (string id in new[] { "P0", "P1", "P2", "P3", "P4", "P5", "W16", "E1", "E5", "G12", "E2", "E3", "E4", "T2b", "G25" })
            {
                Room r = Room.Of(id);
                Assert.IsNotNull(r, id + " is a room");
                Assert.Greater(r.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>(true).Length, 0, id + " has a fixed camera");
            }
            Assert.AreEqual("OPEN OFFICES", Room.Of("G25").title);
            Assert.IsTrue(Room.Of("P1").exits.Any(e => e.to == "W16"), "the cold room is at the end of the wing");
            Debug.Log($"[Act1WingTests] the words: {logs.Length} logs and {where.Length} scans at their places");
        }

        // ── Helpers ─────────────────────────────────────────────────

        private static GameObject Her() => GameObject.FindGameObjectWithTag("Player");
        private static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        /// <summary>A living figure by name (a marker that still waits is not one).</summary>
        private static Health Figure(string name) => All<Health>().FirstOrDefault(h => h.name == name && h.gameObject.activeInHierarchy);

        private static Transform Named(string name) =>
            UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == name);

        private static Transform Hips(Transform person)
        {
            EnemyRagdoll ragdoll = person.GetComponentInChildren<EnemyRagdoll>();
            if (ragdoll != null && ragdoll.Hips != null) return ragdoll.Hips;
            Animator animator = person.GetComponentInChildren<Animator>();
            return animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : person;
        }

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
        }

        private static IEnumerator Freed()
        {
            yield return LoadWorld();
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has(WakeDone) && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);
            Assert.IsTrue(StoryFlags.Has(WakeDone), "free");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
