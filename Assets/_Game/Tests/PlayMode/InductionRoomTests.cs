#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Cameras;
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
    /// The induction suite W8 and the computer room W8b in the real level (rounds 569 to 572, Act1InductionRoom, ProgramSlot, the door
    /// keypad): the chair is dead with no program and has no scan; the door to W9 holds her and the NavMesh; she walks into W8b and takes
    /// the disc (a key item: no slot, no drop); a save and a load in W8 keep it; the chair takes the disc and keeps it; the scan of the
    /// running chair plays cutscene 04b, each time; a wrong code costs nothing; the right code opens the door to W9 and the way is
    /// complete; a save and a load keep all of it. Prints "[InductionRoomTests]" with the numbers.
    /// Batch: tools/unity.sh test playmode InductionRoomTests
    /// </summary>
    public class InductionRoomTests
    {
        private const string DiscFlag = "w8_disc_in", DoorFlag = "w8_w9_released", DiscId = "program_disc", Cutscene = "cs04b";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_induction_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HoldSoftlockTests.Pad.Stop();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return HoldSoftlockTests.WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
        }

        private static GameObject Her() => GameObject.FindWithTag("Player");
        private static TankController Tank => Her().GetComponent<TankController>();
        private static Interactor Hand => Her().GetComponent<Interactor>();
        private static Vector3 W8(float x, float y, float z) => Room.Of("W8").transform.position + new Vector3(x, y, z); // the plan frame

        private static IEnumerator Walk(float seconds, System.Func<bool> until)
        {
            HoldSoftlockTests.Pad.Start();
            HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, true);
            float t0 = Time.time;
            while (Time.time - t0 < seconds && (until == null || !until())) yield return null;
            HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return null;
            HoldSoftlockTests.Pad.Stop();
        }

        /// <summary>The straight line from a to b on the NavMesh is cut (a carve or an edge between).</summary>
        private static bool Cut(Vector3 a, Vector3 b)
        {
            if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1.5f, NavMesh.AllAreas)) return true;
            return NavMesh.Raycast(ha.position, hb.position, out NavMeshHit _, NavMesh.AllAreas);
        }

        private static NavMeshPathStatus Way(Vector3 a, Vector3 b)
        {
            if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1.5f, NavMesh.AllAreas)) return NavMeshPathStatus.PathInvalid;
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            return path.status;
        }

        private static IEnumerator Reload(int slot, float yaw)
        {
            Assert.IsTrue(SaveSystem.SaveManual(slot, SaveSystem.PoseSpot(Her().transform.position, yaw)), "the save");
            int applies = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(slot));
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying && SaveSystem.Applies > applies, 240f);
            yield return new WaitForSeconds(1f);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
        }

        /// <summary>
        /// A still of the game camera from a point in the zone of a named camera (GB_R569_STILLS=1), as HoldTests does for the H6 desk.
        /// She stands at the point; the log names the camera that took the frame.
        /// </summary>
        private static IEnumerator StillUnder(string cam, Vector3 at, float yaw, string name)
        {
            if (!Round569Stills.On) yield break;
            CameraZone zone = Object.FindObjectsByType<CameraZone>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(z => z.fixedCamera != null && z.fixedCamera.name == cam);
            Tank.Teleport(at, yaw);
            yield return HoldSoftlockTests.WaitUntil(() => FixedCameraDirector.Instance != null && FixedCameraDirector.Instance.Current != null && FixedCameraDirector.Instance.Current.name == cam, 3f);
            yield return new WaitForSeconds(0.6f);
            string now = FixedCameraDirector.Instance != null && FixedCameraDirector.Instance.Current != null ? FixedCameraDirector.Instance.Current.name : "-";
            Debug.Log($"[InductionRoomTests] still {name}: she at {Her().transform.position}, in the zone of {cam} {(zone != null && zone.Contains(at + Vector3.up))}, the game camera {now}");
            Round569Stills.Game(name);
        }

        private static ProgramSlot Slot() => Object.FindFirstObjectByType<ProgramSlot>(FindObjectsInactive.Include);
        private static Scannable ChairScan() => Object.FindObjectsByType<Scannable>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s.name == "Scan_Chair");
        private static CodeTerminal Keypad() => Object.FindObjectsByType<CodeTerminal>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.enrolledFlag == DoorFlag);
        private static GameObject Leaf() => Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(g => g.flag == DoorFlag).transform.GetChild(0).gameObject;
        private static ItemPickup DiscPickup() => Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.item != null && p.item.itemId == DiscId);
        private static bool HasDisc => Hand.Inventory.Has(DiscId);

        [UnityTest, Timeout(1200000)]
        public IEnumerator TheChair_NeedsTheDisc_PlaysTheScanMovie_AndItsCodeOpensW9()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake();
            Room w8b = Room.Of("W8b");
            Assert.IsNotNull(w8b, "the computer room W8b (Act1InductionRoom.Patch)");
            ProgramSlot slot = Slot();
            Assert.IsNotNull(slot, "the program slot of the chair");
            Assert.IsNotNull(Keypad(), "the keypad of the door to W9");
            ItemPickup pickup = DiscPickup();
            Assert.IsNotNull(pickup, "the program disc");
            Assert.AreEqual("W8b", pickup.GetComponentInParent<Room>(true).id, "the disc lies in W8b");
            Assert.AreEqual(ItemKind.Key, pickup.item.kind, "a key item: no slot, no drop, it cannot be lost");

            // The figures of W7 to W9 (the hider of W8) stay out of this test: it checks the room, not a fight.
            int off = 0;
            foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
            {
                if (h.transform.root == Her().transform.root) continue;
                Room at = Room.At(h.transform.position + Vector3.up * 0.1f);
                if (at != null && (at.id == "W7" || at.id == "W8" || at.id == "W8b" || at.id == "W9")) { h.gameObject.SetActive(false); off++; }
            }
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            Debug.Log($"[InductionRoomTests] {off} figures of W7 to W9 off for the test");

            // 1. The chair is dead: no program, no scan; the door to W9 holds her and the NavMesh.
            Tank.Teleport(W8(15.0f, 0f, 2.2f), 270f);
            yield return HoldSoftlockTests.WaitUntil(() => RoomTracker.CurrentId == "W8", 5f);
            yield return new WaitForSeconds(0.5f);
            PsychicScanner scanner = Her().GetComponent<PsychicScanner>();
            Interactable focus = Hand.FindFocus();
            Debug.Log($"[InductionRoomTests] the dead chair: focus {(focus ? focus.name : "-")} says '{slot.TextFor(Hand)}', kind {slot.KindFor(Hand)}, the scan there {ChairScan().gameObject.activeInHierarchy}, scan focus {(scanner.FindFocus() ? scanner.FindFocus().name : "-")}");
            Assert.AreEqual(slot, focus, "the chair is her focus");
            Assert.AreEqual("NO PROGRAM.", slot.TextFor(Hand));
            Assert.AreEqual(InteractKind.Message, slot.KindFor(Hand));
            Assert.IsFalse(ChairScan().gameObject.activeInHierarchy, "no scan of the dead chair");
            Assert.AreNotEqual(ChairScan(), scanner.FindFocus());
            // The straight line through the doorway: the leaf's carve cuts it (a path can still go round by other doors, as the fire
            // door W5 to W9, so the path status is not the check).
            NavMeshPathStatus shut = Way(W8(14f, 0f, 0.3f), W8(14f, 0f, -3.5f));
            bool cut = Cut(W8(14f, 0f, 0.3f), W8(14f, 0f, -3.5f));
            Debug.Log($"[InductionRoomTests] the shut door: the straight line through it cut {cut}, a path W8 to W9 {shut}");
            Assert.IsTrue(cut, "the door to W9 holds the NavMesh");
            Tank.Teleport(W8(14f, 0f, -1.0f), 180f);
            yield return Walk(2.5f, null);
            float stop = Her().transform.position.z - W8(0f, 0f, 0f).z;
            Assert.Greater(stop, -2.0f, "the door to W9 holds her");
            // The stills of the room (round 569): the chair, the gantry and both consoles, from the south side; and her way to W8b, east of the gantry.
            yield return StillUnder("Cam_W8_00", W8(12.2f, 0f, 0.9f), 45f, "w8_1_dead_chair_game");
            yield return StillUnder("Cam_W8_02", W8(15.7f, 0f, 2.6f), 0f, "w8_1b_way_to_w8b_game");

            // 2. Into W8b on her own feet, and the disc.
            Tank.Teleport(W8(16f, 0f, 3.9f), 0f);
            yield return null;
            yield return Walk(5f, () => RoomTracker.CurrentId == "W8b" && Her().transform.position.z > W8(0f, 0f, 6.4f).z);
            Assert.AreEqual("W8b", RoomTracker.CurrentId, "she walks into the computer room");
            Assert.AreEqual(NavMeshPathStatus.PathComplete, Way(W8(14f, 0f, 1f), W8(15f, 0f, 7f)), "a figure walks W8 to W8b too");
            // The still of W8b with the disc on the desk, before she stands at the desk (there she hides it).
            yield return StillUnder("Cam_W8b_00", W8(15.9f, 0f, 6.0f), 20f, "w8_2_disc_game");
            Vector3 d = pickup.transform.position;
            Tank.Teleport(new Vector3(d.x, W8(0f, 0f, 0f).y, d.z - 0.9f), 0f);
            yield return new WaitForSeconds(0.4f);
            Interactable onDesk = Hand.FindFocus();
            Debug.Log($"[InductionRoomTests] W8b: the disc at {d}, her focus {(onDesk ? onDesk.name : "-")}, the game camera {(FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.CurrentName : "-")}");
            Round569Stills.Game("w8_2b_at_desk_game");
            Assert.AreEqual(pickup, onDesk, "the disc is her focus at the desk");
            pickup.Confirm(Hand);
            yield return null;
            Assert.IsTrue(HasDisc, "she has the disc");
            Assert.IsTrue(pickup.Taken);

            // 3. A save and a load in W8 with the disc: she keeps it, the desk stays empty.
            Tank.Teleport(W8(15.0f, 0f, 2.2f), 270f);
            yield return HoldSoftlockTests.WaitUntil(() => RoomTracker.CurrentId == "W8", 5f);
            yield return Reload(1, 270f);
            slot = Slot();
            pickup = DiscPickup();
            Debug.Log($"[InductionRoomTests] after the load in W8: she in {RoomTracker.CurrentId}, the disc {HasDisc}, the desk's disc {(pickup != null && pickup.isActiveAndEnabled ? "there" : "gone")}, the chair loaded {slot.Loaded}");
            Assert.IsTrue(HasDisc, "the disc after the load");
            Assert.IsFalse(pickup != null && pickup.isActiveAndEnabled && !pickup.Taken, "no second disc on the desk");
            Assert.IsFalse(slot.Loaded);

            // 4. The disc into the chair: it stays there; the scan comes on and plays 04b, each time.
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(slot, Hand.FindFocus());
            Assert.AreEqual(InteractKind.Ask, slot.KindFor(Hand), "the chair asks for the disc");
            string asked = slot.TextFor(Hand);
            Assert.AreEqual("loaded:" + slot.name, slot.Confirm(Hand));
            yield return null;
            Assert.IsTrue(StoryFlags.Has(DiscFlag));
            Assert.IsFalse(HasDisc, "the disc stays in the chair");
            Assert.AreEqual("SESSION READY.", slot.TextFor(Hand));
            Assert.AreNotEqual(InteractKind.Ask, slot.KindFor(Hand), "no second load");
            yield return new WaitForSeconds(0.5f);
            scanner = Her().GetComponent<PsychicScanner>(); // the load made her again
            Scannable scan = ChairScan();
            Assert.IsTrue(scan.gameObject.activeInHierarchy, "the running chair has its scan");
            Assert.AreEqual(Cutscene, scan.cutscene != null ? scan.cutscene.cutsceneId : "", "the scan is 04b");
            int shots = scan.cutscene.shots.Length;
            string s11 = scan.cutscene.shots[10].still != null ? scan.cutscene.shots[10].still.name : "-";
            for (int i = 1; i <= 2; i++)
            {
                Assert.AreEqual(scan, scanner.FindFocus(), "the chair's scan is in her focus, time " + i);
                Assert.IsTrue(scanner.TryScan(), scanner.LastResult);
                yield return null;
                Assert.AreEqual(Cutscene, CutscenePlayer.Current, "the scan plays 04b, time " + i);
                yield return new WaitForSeconds(1f);
                CutscenePlayer.Skip();
                yield return HoldSoftlockTests.WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
                yield return new WaitForSeconds(0.5f);
            }
            yield return StillUnder("Cam_W8_00", W8(12.2f, 0f, 0.9f), 45f, "w8_3_running_chair_game");
            Debug.Log($"[InductionRoomTests] the disc in: '{asked}', then '{slot.TextFor(Hand)}'; 04b has {shots} shots, S11 {s11}; it played 2 of 2 scans");

            // 5. The keypad: a wrong code costs nothing; the right code opens the door to W9.
            CodeTerminal pad = Keypad();
            Tank.Teleport(new Vector3(pad.transform.position.x - 0.3f, W8(0f, 0f, 0f).y, pad.transform.position.z + 0.9f), 180f);
            yield return new WaitForSeconds(0.4f);
            Interactable atPad = Hand.FindFocus();
            Assert.AreEqual(pad, atPad, "the keypad is her focus by the door");
            Assert.AreEqual(InteractKind.Act, pad.KindFor(Hand), "the keypad takes a code with no card");
            Assert.AreEqual("ENTER DOOR CODE.", pad.TextFor(Hand));
            if (Round569Stills.On)
            {
                Debug.Log($"[InductionRoomTests] still w8_4_keypad_door_game: she at {Her().transform.position}, the game camera {(FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.CurrentName : "-")}");
                Round569Stills.Game("w8_4_keypad_door_game");
            }
            Health health = Her().GetComponentInChildren<Health>();
            float hp = health.CurrentHealth;
            Assert.IsFalse(pad.TryCode("0000"));
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(StoryFlags.Has(DoorFlag), "a wrong code opens nothing");
            Assert.IsTrue(Leaf().activeInHierarchy, "the door stays shut");
            Assert.AreEqual(hp, health.CurrentHealth, "a wrong code costs nothing");
            Assert.IsTrue(pad.TryCode(pad.code));
            yield return HoldSoftlockTests.WaitUntil(() => !Leaf().activeInHierarchy, 5f);
            Assert.IsFalse(Leaf().activeInHierarchy, "the right code opens the door");
            Assert.AreEqual("DOOR RELEASED.", pad.TextFor(Hand));
            yield return new WaitForSeconds(0.5f);
            NavMeshPathStatus open = Way(W8(14f, 0f, 0.3f), W8(14f, 0f, -3.5f));
            Tank.Teleport(W8(14f, 0f, -0.6f), 180f);
            yield return null;
            Round569Stills.Game("w8_3_door_open_game");
            yield return Walk(4f, () => RoomTracker.CurrentId == "W9");
            Debug.Log($"[InductionRoomTests] the keypad: {pad.Tries} codes, the wrong one cost {hp - health.CurrentHealth:0} HP; the NavMesh W8 to W9 {open}; she in {RoomTracker.CurrentId}");
            Assert.AreEqual(NavMeshPathStatus.PathComplete, open, "the way W8 to W9 is open");
            Assert.IsFalse(Cut(W8(14f, 0f, 0.3f), W8(14f, 0f, -3.5f)), "the straight way through the doorway is open");
            Assert.AreEqual("W9", RoomTracker.CurrentId, "she walks into W9");

            // 6. A save and a load after: the chair runs, the disc stays in it, the door stays open.
            Tank.Teleport(W8(15.0f, 0f, 2.2f), 270f);
            yield return HoldSoftlockTests.WaitUntil(() => RoomTracker.CurrentId == "W8", 5f);
            yield return Reload(2, 270f);
            Debug.Log($"[InductionRoomTests] after the second load: the chair '{Slot().TextFor(Hand)}', the scan {ChairScan().gameObject.activeInHierarchy}, the door open {!Leaf().activeInHierarchy}, the disc in her hand {HasDisc}");
            Assert.IsTrue(Slot().Loaded && ChairScan().gameObject.activeInHierarchy, "the chair still runs");
            Assert.IsFalse(HasDisc, "the disc is still in the chair");
            Assert.IsFalse(Leaf().activeInHierarchy, "the door stays open");
        }
    }
}
#endif
