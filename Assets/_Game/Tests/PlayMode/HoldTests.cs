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
    /// The Hold, map v3 (rounds 118, 119 and 123; DEMO_PLAN §5.0, §6 beats 1 to 5e, §10.6): the restraint, the two
    /// scientists and the cower, the guards who open the door, the booth with two solutions, the tape L36 that unlocks
    /// the feed, the ride on the gurney, EXTEND, the scan C11 and the card on the nurse (round 633), the voice in the airlock (the urge or the
    /// other line), the first feed as cutscene 02b, the gallery, the save room, the hidden door into H9 and W2.
    /// Each test prints its numbers ("[HoldTests]"). The world: the act 1 level, Act1.unity (Act1World.BuildAll; the Demo scene until 2026-11-21). Batch: tools/unity.sh test playmode HoldTests.
    /// </summary>
    public class HoldTests
    {
        private const string World = "Act1"; // the act 1 level (Bruno, 2026-11-21: "make START load Act1 and retire the Demo scene")

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_hold_tests");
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
        public IEnumerator TheRestraint_HoldsHer_EveryMkBarAtZero_TheShortAt90_TwelvePressesFreeHer_TheHoldSeals()
        {
            yield return LoadWorld(invulnerable: true);
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 10f);
            Assert.AreEqual("01_the_wake", CutscenePlayer.Current, "cutscene 01 (version 3) opens the game");
            CutscenePlayer.Skip();
            UprightRestraint frame = UnityEngine.Object.FindFirstObjectByType<UprightRestraint>();
            yield return WaitUntil(() => frame.Holding, 10f);
            GameObject lucy = Her();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            TankController tank = lucy.GetComponent<TankController>();
            Interactor hand = lucy.GetComponent<Interactor>();
            Assert.IsTrue(frame.Holding, "she is in the frame");
            Assert.AreEqual("H1", RoomTracker.CurrentId, "the cell H1");
            foreach (PowerKind k in new[] { PowerKind.Blast, PowerKind.Fire, PowerKind.Telekinesis })
                Assert.AreEqual(0f, stats.Mk(k), 0.01f, $"the drain line: the {k} bar at zero");
            Assert.AreEqual(90f, stats.Short, 3f, "round 119: the SHORT bar almost full (about 90 percent, PROPOSED)");
            Assert.IsTrue(Feeding.Locked, "the feed is locked");
            Assert.AreSame(frame, hand.FindFocus(), "the Interact key reaches the frame");
            Vector3 start = lucy.transform.position;
            for (int i = 1; i < UprightRestraint.PressesNeeded; i++)
            {
                Assert.AreEqual("restraint:" + i, frame.Confirm(hand));
                yield return null;
                Assert.IsTrue(tank.MovementLocked, $"after {i} presses she is still held");
            }
            int strapsLeft = frame.straps.Count(s => s.activeSelf);
            Assert.IsFalse(StoryFlags.Has(DemoFlags.Free), "not free before the last press");
            frame.Confirm(hand);
            yield return WaitUntil(() => StoryFlags.Has("demo_h1_wake"), 3f);
            Debug.Log($"[HoldTests] the restraint: {frame.Presses} presses, straps left before the last {strapsLeft}, MK {stats.Mk(PowerKind.Blast):0}/{stats.Mk(PowerKind.Fire):0}/{stats.Mk(PowerKind.Telekinesis):0}, SHORT {stats.Short:0.0}");
            Assert.AreEqual(UprightRestraint.PressesNeeded, frame.Presses, "12 presses (PROPOSED)");
            Assert.IsTrue(frame.Broken && !frame.Holding, "the frame lets go");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.Free) && StoryFlags.Has(DemoFlags.Lockdown), "free, and the Hold seals");
            Assert.IsFalse(tank.MovementLocked, "she walks");
            Assert.IsFalse(frame.drainLine.activeSelf, "the line is torn out");
            Assert.Less(frame.cage.position.y, 0.5f, "the cage lies on the floor");
            Assert.AreEqual(0f, stats.Mk(PowerKind.Blast), 0.01f, "she starts with empty bars");
            Assert.Less(Vector3.Distance(start, lucy.transform.position), 0.3f, "she stands where the frame held her");
            Assert.IsNotNull(GameObject.Find("Capsule_H1"), "the morning dose on the tray");
            Assert.AreEqual(GameObject.Find("Gate_Lockdown").GetComponentInChildren<Light>(true).gameObject.activeInHierarchy, true, "the red lamps of the airlock");
        }

        [UnityTest]
        public IEnumerator TheTwoScientists_TheFirstTalksAndAttacks_TheSecondRunsOutOfReach_ThenTheGuardsComeIn()
        {
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            FireDoor door = FireDoor.All.First(d => d.name == "FireDoor_H2b_H3");
            FireDoor runnerDoor = FireDoor.All.First(d => d.name == "FireDoor_H2_H2b");
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "the guard post holds the door shut");
            Assert.AreEqual(FireDoor.State.Jammed, runnerDoor.Current, "the stores' door is shut");
            tank.Teleport(new Vector3(24.1f, 0f, 35.5f), 270f);
            yield return WaitUntil(() => CutscenePlayer.Current == "02_the_scientist", 10f);
            Assert.AreEqual("02_the_scientist", CutscenePlayer.Current, "cutscene 02 in H2");
            CutscenePlayer.Skip();
            yield return WaitUntil(() => StoryFlags.Has(DemoFlags.MeetDone), 10f);
            Assert.AreEqual(2, new[] { "Capsule_H2_Erebus", "Capsule_H2_Orzabal" }.Count(n => GameObject.Find(n) != null), "the EREBUS and ORZABAL capsules fell");
            SoldierBrain knife = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).First(b => b.name == "Scientist_Knife");
            CivilianBrain runner = UnityEngine.Object.FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None).First(b => b.name == "Scientist_Runner");
            yield return WaitUntil(() => knife.Alerted, 5f);
            Assert.IsTrue(knife.Alerted, "he attacks after the talk");
            Assert.AreEqual("H2", Room.At(runner.transform.position + Vector3.up * 0.1f).id, "the second scientist is in H2");
            float t0 = Time.time;
            knife.GetComponent<Health>().TakeDamage(9999f);
            yield return WaitUntil(() => runnerDoor.Current == FireDoor.State.Open, 3f);
            Assert.AreEqual(FireDoor.State.Open, runnerDoor.Current, "the stores' door opens at the death (Bruno, 2026-11-15: \"run out of reach\")");
            yield return WaitUntil(() => StoryFlags.Has(DemoFlags.RunnerCowered), 15f);
            float cowered = Time.time - t0;
            Vector3 hideAt = new Vector3(15.75f, 0f, 37.2f);
            float fromHide = Vector3.Distance(Flat(runner.transform.position), hideAt);
            Debug.Log($"[HoldTests] the runner: cowers {cowered:0.0} s after the death, {fromHide:0.00} m from his corner, in {Room.At(runner.transform.position + Vector3.up * 0.1f)?.id}, phase {runner.Current}, last line '{runner.GetComponent<Bark>().Shown}'");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.RunnerCowered), "he runs into the stores and cowers");
            Assert.AreEqual("H2b", Room.At(runner.transform.position + Vector3.up * 0.1f).id, "he cowers in the stores");
            Assert.Less(fromHide, 1.2f, "behind the linen shelf");
            yield return WaitUntil(() => runnerDoor.Current == FireDoor.State.Jammed, 3f);
            Assert.AreEqual(FireDoor.State.Jammed, runnerDoor.Current, "the door shuts behind him");
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "the guard post's door is still shut");
            // No line from H2 to him: the short in H2 does not reach him.
            Vector3 hisChest = runner.transform.position + Vector3.up * 1.2f;
            int open = 0;
            for (float x = 19.5f; x < 25f; x += 0.5f)
                for (float z = 33.5f; z < 38f; z += 0.5f)
                    if (!Physics.Linecast(new Vector3(x, 1f, z), hisChest, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) open++;
            Assert.AreEqual(0, open, "no line from H2 to him");
            Assert.IsTrue(Bark.CountOf(runner.gameObject) >= 1, "he says the writer's lines (h2_runner_*)");
            yield return WaitUntil(() => door.Current == FireDoor.State.Open, 12f);
            float opened = Time.time - t0;
            Assert.AreEqual(FireDoor.State.Open, door.Current, "the guards open the door");
            yield return WaitUntil(() => runnerDoor.Current == FireDoor.State.Open, 3f);
            Assert.AreEqual(FireDoor.State.Open, runnerDoor.Current, "and the stores' door on their way");
            SoldierBrain[] guards = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Guard_H3")).ToArray();
            Assert.AreEqual(2, guards.Length, "two guards (round 118, CANON)");
            yield return WaitUntil(() => guards.All(g => g.Alerted), 5f);
            Debug.Log($"[HoldTests] the door opens {opened:0.0} s after the death; guards alerted {guards.Count(g => g.Alerted)} of 2");
            Assert.IsTrue(guards.All(g => g.Alerted), "they come for her");
            yield return WaitUntil(() => StoryFlags.Has(DemoFlags.GuardsDone), 8f);
            Assert.IsTrue(StoryFlags.Has(DemoFlags.GuardsDone), "the beat ran (the guard's line, then the alert)");
        }

        /// <summary>The card carrier: the nurse of the H4 booth (round 633, CANON). The runner of H2 has no card now.</summary>
        private static IEnumerator Nurse(Action<CarrierTalk> found)
        {
            yield return WaitUntil(() => UnityEngine.Object.FindObjectsByType<CarrierTalk>(FindObjectsSortMode.None).Any(t => t.name == "Nurse_Booth"), 5f);
            CarrierTalk talk = UnityEngine.Object.FindObjectsByType<CarrierTalk>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Nurse_Booth");
            Assert.IsNotNull(talk, "the nurse of the booth carries the card (round 633)");
            Assert.AreEqual("H4", Room.At(talk.transform.position + Vector3.up * 0.1f).id);
            Assert.AreEqual("security_card", talk.GetComponent<ItemCarrier>().Drop.item.itemId);
            Assert.IsNull(talk.GetComponent<AskTalk>(), "no old deny (\"I don't know where it is\")");
            GameObject runner = GameObject.Find("Scientist_Runner");
            Assert.IsTrue(runner == null || (runner.GetComponent<ItemCarrier>() == null && runner.GetComponent<CarrierTalk>() == null && runner.GetComponent<Scannable>() == null),
                "the runner of H2 has no card and no scan C11 (round 633)");
            found(talk);
        }

        /// <summary>Lucy against the booth glass on the Theater side, in front of the nurse, facing her.</summary>
        private static IEnumerator AtTheGlass(GameObject lucy, CarrierTalk talk)
        {
            float radius = lucy.GetComponent<CharacterController>().radius;
            Vector3 at = new Vector3(talk.transform.position.x, 0f, 47.2f - 0.04f - radius - 0.05f); // DemoHold.BoothFront, the pane 0.08 m thick
            lucy.GetComponent<TankController>().Teleport(at, 0f);
            for (int i = 0; i < 3; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator TheCard_TheNurseHasIt_NoAskThroughTheGlass_TheDrapesFireOpensTheBooth_DeniedBeforeTheScan_GivenAfterIt_ItOpensTheAirlock()
        {
            // Round 634 (CANON): no hatch. She gives the card only when the booth door is open: the drapes burn, the alarm opens it.
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            Interactor hand = lucy.GetComponent<Interactor>();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            CarrierTalk talk = null;
            yield return Nurse(t => talk = t);
            // At the glass: the Ask does not reach her.
            yield return AtTheGlass(lucy, talk);
            float gap = Vector3.ProjectOnPlane(talk.Point - lucy.transform.position, Vector3.up).magnitude;
            Interactable focus = hand.FindFocus();
            Scannable scanFocus = lucy.GetComponent<PsychicScanner>().FindFocus();
            Debug.Log($"[HoldTests] at the glass: {gap:0.00} m to her (the reach {CarrierTalk.Reach}), her side {talk.OnHerSide}, the key's focus {(focus != null ? focus.name : "none")}, the scan's focus {(scanFocus != null ? scanFocus.name : "none")}");
            Assert.IsFalse(talk.OnHerSide, "Lucy is on the Theater side of the glass");
            Assert.IsFalse(talk.Available, "no Ask through the closed glass (round 634: no hatch)");
            Assert.AreNotSame(talk, focus, "the key does not reach her through the glass");
            // Round 637 (CANON): the scan C11 reaches her through the closed glass. Only the scan: the flag goes down again after it.
            Assert.AreSame(talk.GetComponent<Scannable>(), scanFocus, "the scan reaches her through the closed glass (round 637)");
            PsychicScanner glassScanner = lucy.GetComponent<PsychicScanner>();
            Assert.IsTrue(glassScanner.TryScan(), "the scan C11 from the Theater side");
            Assert.AreSame(talk.GetComponent<Scannable>(), glassScanner.Viewing, "her own scan, through the glass");
            glassScanner.End("test");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.CardScanned), "the scan through the glass raises the C11 flag");
            Assert.IsFalse(talk.Available, "after the scan too, no Ask through the glass");
            StoryFlags.Drop(DemoFlags.CardScanned); // the rest of the test asks before the scan again, inside the booth
            // The fire on the drapes rings the alarm, and the alarm opens the booth door.
            tank.Teleport(new Vector3(11f, 0f, 44f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "H4", 3f);
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Fire);
            powers.FireAt(powers.Selected, 1f, GameObject.Find("Drapes").GetComponent<LockOnTargetable>());
            yield return null;
            GlassDoor booth = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            Assert.IsTrue(StoryFlags.Has(DemoFlags.Alarm), "the drapes burn: the alarm");
            yield return WaitUntil(() => booth.IsOpen, 3f);
            Assert.IsTrue(booth.IsOpen, "the alarm opens the booth door");
            // In the booth, beside her: she is alive, and the Ask reaches her.
            Vector3 side = talk.transform.position + Vector3.right * 0.9f;
            tank.Teleport(new Vector3(side.x, 0f, side.z), 270f);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(talk.GetComponent<Health>().IsDead, "she is alive");
            Assert.IsTrue(talk.OnHerSide && talk.Available, "in the booth, the Ask reaches her");
            Assert.AreSame(talk, hand.FindFocus(), "the key's focus is the nurse");
            StringAssert.StartsWith("denied:", talk.Confirm(hand), "before the scan C11 she denies it");
            Assert.IsFalse(items.Has("security_card"));
            // The scan C11 on her: the same caption as the reader of the airlock (round 633).
            PsychicScanner scanner = lucy.GetComponent<PsychicScanner>();
            Assert.IsTrue(scanner.TryScan(), "the scan of the card carrier");
            Assert.AreSame(talk.GetComponent<Scannable>(), scanner.Viewing, "her own scan");
            scanner.End("test");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.CardScanned), "the scan C11 raises its flag");
            Scannable reader = GameObject.Find("Scan_C11").GetComponent<Scannable>();
            Assert.AreEqual(reader.caption, talk.GetComponent<Scannable>().caption, "the same scan C11 on her and on the reader");
            StringAssert.StartsWith("PLACEHOLDER (C11, a clip, round 633)", reader.caption);
            StringAssert.StartsWith("given:", talk.Confirm(hand), "after the scan she gives it");
            Assert.IsTrue(items.Has("security_card"), "the card is hers");
            Assert.AreEqual(1, talk.Denials);
            Assert.IsFalse(talk.GetComponent<ItemCarrier>().ShowsItem, "the card leaves her hip");
            LockedDoor airlock = AirlockDoor();
            StringAssert.Contains("security card", airlock.TextFor(hand), "the airlock door needs the security card");
            airlock.Confirm(hand);
            yield return new WaitForSeconds(1.2f);
            Assert.IsTrue(airlock.IsOpen, "the card opens the glass door to the tube");
            Debug.Log($"[HoldTests] the card: no Ask through the glass, the booth open by the drapes fire, 1 denial before the scan, given after it, the airlock open: {airlock.IsOpen}");
        }

        [UnityTest]
        public IEnumerator TheCard_FireOnTheNurse_KillsHer_SheDropsTheCard_ItDoesNotBurn_AndSheTakesItThroughTheOpenDoor()
        {
            // Round 634 (CANON): "most players will kill her, and that is fine".
            yield return LockedInTheTheater();
            GameObject lucy = Her();
            Interactor hand = lucy.GetComponent<Interactor>();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            CarrierTalk talk = null;
            yield return Nurse(t => talk = t);
            Health health = talk.GetComponent<Health>();
            ItemPickup card = talk.GetComponent<ItemCarrier>().Drop;
            Assert.IsFalse(card.gameObject.activeSelf, "the card is hidden while she lives");
            Assert.IsTrue(talk.GetComponent<ItemCarrier>().ShowsItem, "a copy of the card hangs at her hip");
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Fire);
            // Full circles of mk_erebus on her until she dies (one circle is a heat hit and a 4 s burn: a person takes more than one).
            float t0 = Time.time;
            int shots = 0;
            LockOnTargetable target = talk.GetComponentInChildren<LockOnTargetable>();
            while (!health.IsDead && shots < 10)
            {
                powers.FireAt(powers.Selected, 1f, target);
                shots++;
                yield return WaitUntil(() => health.IsDead, 4.5f);
            }
            float died = Time.time - t0;
            Assert.IsTrue(health.IsDead, $"the fire kills her ({shots} full circles, health {health.CurrentHealth})");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.Alarm), "she burns: the alarm");
            GlassDoor booth = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            Assert.IsTrue(booth.IsOpen, "the alarm opens the booth door");
            yield return WaitUntil(() => card != null && card.gameObject.activeSelf, ItemCarrier.FallSeconds + 3f);
            Assert.IsTrue(card != null && card.gameObject.activeSelf, "she drops the card");
            yield return new WaitForSeconds(6f); // the burn ends; the card stays
            Assert.IsTrue(card != null && card.gameObject.activeSelf && !card.Taken, "the card does not burn");
            Vector3 at = card.transform.position;
            Assert.AreEqual("H4", Room.At(at + Vector3.up * 0.1f).id);
            Assert.Greater(at.z, 47.2f, "it lies in the booth, behind the glass line (DemoHold.BoothFront)");
            // She can reach it: her body walks from the Theater through the open booth door (her CharacterController, the walls collide).
            CharacterController body = lucy.GetComponent<CharacterController>();
            lucy.GetComponent<TankController>().Teleport(new Vector3(13.6f, 0f, 46.3f), 0f); // the door's middle, 0.9 m south of the glass line
            for (int i = 0; i < 3; i++) yield return null;
            for (int i = 0; i < 60 && lucy.transform.position.z < 48.0f; i++)
            {
                body.Move(Vector3.forward * 0.05f);
                yield return null;
            }
            Vector3 walked = lucy.transform.position;
            Debug.Log($"[HoldTests] the nurse on fire: dead after {shots} full circles, {died:0.0} s, the card at {at}, she walked through the booth door to {walked}");
            Assert.Greater(walked.z, 47.8f, "she walks into the booth through the open door");
            // She takes it.
            Vector3 near = at + Vector3.right * 0.6f; // east of it, toward the door
            lucy.GetComponent<TankController>().Teleport(new Vector3(near.x, 0f, near.z), Quaternion.LookRotation(Vector3.ProjectOnPlane(at - near, Vector3.up)).eulerAngles.y);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.AreSame(card, hand.FindFocus(), "the key's focus is the card");
            card.Confirm(hand);
            yield return null;
            Assert.IsTrue(items.Has("security_card"), "the card is hers");
        }

        [UnityTest]
        public IEnumerator TheBooth_TwoBlastsCrackTheGlass_AndItHolds()
        {
            // 2026-12-05, Bruno: "remove the glass break solution". The Theater teaches mk_erebus: nothing breaks the booth door.
            yield return Freed();
            GameObject lucy = Her();
            lucy.GetComponent<TankController>().Teleport(new Vector3(11f, 0f, 44f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "H4", 3f);
            GlassDoor door = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            GlorifiedBody.Destruction.GlassPane pane = door.leaf.GetComponent<GlorifiedBody.Destruction.GlassPane>();
            LockOnTargetable target = door.GetComponent<LockOnTargetable>();
            Assert.IsTrue(pane != null && pane.IsInvincible, "the booth door is Invincible glass, as the rest of the Hold");
            Assert.IsTrue(target == null || !target.enabled, "no lock on a door that never breaks");
            // Three full blasts aimed at the glass (the hit the blast gives a pane it meets: GlassPane.Hit, direct).
            Vector3 face = door.leaf.position, toBooth = door.leaf.forward;
            for (int i = 0; i < 3; i++)
            {
                pane.Hit(face + Vector3.right * (0.3f * i - 0.3f), toBooth, 500f, DamageType.PsychicBlast, true);
                yield return null;
            }
            Debug.Log($"[HoldTests] the glass: {pane.Blasts} blasts, {pane.Cracks} cracks, broken {door.IsBroken}, alarm {StoryFlags.Has(DemoFlags.Alarm)}");
            Assert.GreaterOrEqual(pane.Cracks, 1, "the crack shows at the hit (the window helper, rounds 489 to 492)");
            Assert.IsFalse(door.IsBroken || pane.IsBroken, "three full blasts: it holds");
            Assert.IsFalse(StoryFlags.Has(DemoFlags.GlassBroken));
            Assert.IsTrue(door.GetComponent<Collider>().enabled, "the way stays shut");
            Assert.IsFalse(StoryFlags.Has(DemoFlags.Alarm), "no fire alarm");
        }

        [UnityTest]
        public IEnumerator TheBooth_FireOnTheDrapes_StartsTheAlarm_TheDoorOpens_ThenTheTapeUnlocksTheFeed()
        {
            yield return Freed();
            GameObject lucy = Her();
            lucy.GetComponent<TankController>().Teleport(new Vector3(11f, 0f, 44f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "H4", 3f);
            GlassDoor door = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            FireAlarm alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Fire);
            LockOnTargetable drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            powers.FireAt(powers.Selected, 0.6f, drapes);
            yield return null;
            Assert.IsFalse(alarm.Ringing, "a part charge only stuns: no fire, no alarm");
            powers.FireAt(powers.Selected, 1f, drapes);
            yield return null;
            Assert.IsTrue(alarm.Ringing, "a full circle on the drapes starts the alarm");
            Assert.IsTrue(door.IsOpen && !door.IsBroken, "the lock releases: the door opens whole");
            Assert.IsTrue(alarm.lamps.activeSelf && alarm.flames.activeSelf, "the red lamps, the drapes burn");
            // The fire burns on the table (2026-12-05: "the flamable bed"). Before, it burned 4.5 m away, where the gurney stands.
            Transform fire = alarm.flames.transform.Find("Fire");
            Bounds cloth = GameObject.Find("Drapes").GetComponent<Collider>().bounds;
            Vector3 off = Vector3.ProjectOnPlane((fire != null ? fire.position : alarm.flames.transform.position) - cloth.center, Vector3.up);
            Debug.Log($"[HoldTests] the drape fire: {(fire != null ? fire.position : Vector3.zero)}, the drapes at {cloth.center}, {off.magnitude:0.00} m apart");
            Assert.IsNotNull(fire, "the fire effect of the drapes");
            Assert.Less(off.magnitude, 0.3f, "the fire stands over the drapes of the table");
            Assert.AreEqual("THEATER CONTROL. AUTHORIZED STAFF ONLY. DOOR RELEASES ON FIRE ALARM.", door.lockedText, "the sign of DEMO_PLAN §7 (rounds 138 and 142)");
            Assert.AreEqual(2, alarm.paLines.Length, "call F of T5_pa.md");
            yield return WaitUntil(() => alarm.PaSaid >= 1 && GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "PA"), 4f);
            Assert.IsTrue(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "PA" && l.Text.Contains("Fire alarm")), "the PA call under the bell (round 138: \"Attention all personnel. Fire alarm in this area.\")");
            // The nurse is a hider in the booth, and she carries the card (round 633): TheCard_TheNurseHasIt_... asks her.
            Assert.IsNotNull(GameObject.Find("Nurse_Booth").GetComponent<CarrierTalk>(), "the nurse carries the card");
            // The tape L36 on the console.
            Assert.IsTrue(Feeding.Locked, "the feed is locked before the tape");
            lucy.GetComponent<TankController>().Teleport(new Vector3(12.6f, 0f, 47.8f), 0f);
            yield return null;
            FlagSwitch console = GameObject.Find("Console_L36").GetComponent<FlagSwitch>();
            console.Confirm(lucy.GetComponent<Interactor>());
            yield return WaitUntil(() => CutscenePlayer.Current == "l36_incident_tape", 5f);
            Assert.AreEqual("l36_incident_tape", CutscenePlayer.Current, "the tape plays");
            CutscenePlayer.Skip();
            yield return WaitUntil(() => StoryFlags.Has(DemoFlags.TapeDone), 5f);
            Debug.Log($"[HoldTests] the tape: the cutscene played, feed locked after {Feeding.Locked}, L36 in her logs {lucy.GetComponent<ItemInventory>().Has("l36_incident_tape")}");
            Assert.IsFalse(Feeding.Locked, "round 118, CANON: the video log unlocks the feed");
            Assert.IsTrue(StoryFlags.Has(FirstFeed.TapeFlag));
            Assert.IsTrue(lucy.GetComponent<ItemInventory>().Has("l36_incident_tape"), "the tape lies in her logs");
        }

        [UnityTest]
        public IEnumerator TheBooth_TheSwitchReachesTheDrapes_FromEverySpotRoundTheTable_AndFireOnTheLockRingsTheAlarm()
        {
            // Bruno, 2026-12-06 (Cam_H4_01, mk_erebus, at the west side of the table): "I can't switch targets to the bed to set it on
            // fire". The HUD said LOCK none. This test uses the real lock: the switch key (LockOnController.SwitchTarget) at each spot.
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            tank.Teleport(new Vector3(11f, 0f, 44f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "H4", 3f);
            powers.Select(PowerKind.Fire);
            yield return null;
            LockOnTargetable drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            Bounds cloth = drapes.GetComponent<Collider>().bounds;
            Vector3 aim = drapes.GetLockPoint();

            // No collider of another thing holds the lock point (the stock table's box was 1.38 m high round the cloth).
            string[] inside = Physics.OverlapSphere(aim, 0.01f, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => !(c.transform == drapes.transform || c.transform.IsChildOf(drapes.transform))).Select(c => PathOf(c.transform)).ToArray();
            Transform tableModel = GameObject.Find("Surgery_Table_Model")?.transform;
            Debug.Log($"[HoldTests] the drapes: lock point {aim}, cloth {cloth.min} to {cloth.max}; other colliders round the lock point: {(inside.Length == 0 ? "none" : string.Join(", ", inside))}; the table model {(tableModel != null ? tableModel.position + " yaw " + tableModel.eulerAngles.y.ToString("0") : "none")}");
            Assert.IsEmpty(inside, "no other collider holds the lock point of the drapes");

            // The spots: a ring round the table at 0.7 m and 1.6 m from the cloth, Bruno's spot at the west side, and two spots between
            // the table and the booth glass on the west side. Then a 1 m grid over the floor of the theater.
            var ring = new System.Collections.Generic.List<(string name, Vector3 p)>();
            foreach (float d in new[] { 0.7f, 1.6f })
            {
                float x0 = cloth.min.x - d, x1 = cloth.max.x + d, z0 = cloth.min.z - d, z1 = cloth.max.z + d, k = d * 0.75f;
                ring.Add(($"W{d}", new Vector3(x0, 0f, cloth.center.z))); ring.Add(($"E{d}", new Vector3(x1, 0f, cloth.center.z)));
                ring.Add(($"S{d}", new Vector3(cloth.center.x, 0f, z0))); ring.Add(($"N{d}", new Vector3(cloth.center.x, 0f, z1)));
                ring.Add(($"SW{d}", new Vector3(cloth.min.x - k, 0f, cloth.min.z - k))); ring.Add(($"NW{d}", new Vector3(cloth.min.x - k, 0f, cloth.max.z + k)));
                ring.Add(($"SE{d}", new Vector3(cloth.max.x + k, 0f, cloth.min.z - k))); ring.Add(($"NE{d}", new Vector3(cloth.max.x + k, 0f, cloth.max.z + k)));
            }
            ring.Add(("Bruno_W", new Vector3(cloth.min.x - 0.5f, 0f, cloth.center.z + 0.2f)));
            ring.Add(("W_glass_a", new Vector3(cloth.min.x - 0.3f, 0f, cloth.max.z + 1.1f)));
            ring.Add(("W_glass_b", new Vector3(cloth.min.x + 0.4f, 0f, cloth.max.z + 1.4f)));
            var grid = new System.Collections.Generic.List<(string name, Vector3 p)>();
            for (float x = 4.6f; x < 14.5f; x += 1f)
                for (float z = 42.6f; z < 46.8f; z += 1f) grid.Add(($"g{x:0.0},{z:0.0}", new Vector3(x, 0f, z)));

            int ringTried = 0, ringFound = 0, gridTried = 0, gridFound = 0;
            var ringMissed = new System.Collections.Generic.List<string>();
            var tableHides = new System.Collections.Generic.List<string>();
            var gridMissed = new System.Collections.Generic.List<string>();
            foreach ((string name, Vector3 p) in ring.Concat(grid))
            {
                bool isRing = !name.StartsWith("g");
                // A spot she can stand on: her capsule clear of every solid thing (else it is no spot of the room).
                if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, 0.3f, 1, QueryTriggerInteraction.Ignore)) continue;
                Vector3 to = Flat(aim - p);
                tank.Teleport(p, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                yield return null;
                if (RoomTracker.CurrentId != "H4") continue;
                Vector3 feet = lucy.transform.position, chest = feet + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
                string feetHit = FirstHit(feet, aim), chestHit = FirstHit(chest, aim);
                // The switch key, pressed until the cycle comes round: the targets it offers here.
                lockOn.SetTarget(null);
                var offered = new System.Collections.Generic.List<string>();
                for (int i = 0; i < 8 && lockOn.SwitchTarget(); i++)
                {
                    if (offered.Contains(lockOn.TargetName)) break;
                    offered.Add(lockOn.TargetName);
                }
                bool found = offered.Contains(drapes.name);
                string row = $"{name} ({feet.x:0.00}, {feet.z:0.00}): {(found ? "drapes" : "NO DRAPES")}, offered [{string.Join(", ", offered)}], line from the feet {feetHit}, from the chest {chestHit}";
                Debug.Log("[HoldTests] the switch at " + row);
                if (isRing) { ringTried++; if (found) ringFound++; else ringMissed.Add(row); }
                else
                {
                    gridTried++;
                    if (found) gridFound++;
                    else if (feetHit.StartsWith("Surgery_Table") || chestHit.StartsWith("Surgery_Table")) tableHides.Add(row);
                    else gridMissed.Add(row);
                }
            }
            Debug.Log($"[HoldTests] the switch reaches the drapes: ring {ringFound}/{ringTried}, grid {gridFound}/{gridTried} (the table hides them at {tableHides.Count}, something else at {gridMissed.Count}: {string.Join(" | ", gridMissed)})");
            Assert.GreaterOrEqual(ringTried, 16, "most spots of the ring are clear floor in H4");
            Assert.IsEmpty(ringMissed, "the switch offers the drapes from every spot round the table");
            Assert.IsEmpty(tableHides, "the table never hides its own drapes from a spot of the room");
            Assert.GreaterOrEqual(gridFound, gridTried * 0.8f, "the drapes come up from most of the theater floor");

            // Bruno's spot: the switch locks the drapes, the lock holds (the line from her chest, LockOnController.InSight), and a full
            // circle of mk_erebus on the lock rings the alarm (the release path of the attack key, PsychicPowers.Release).
            tank.Teleport(ring.First(s => s.name == "Bruno_W").p, 90f);
            yield return null;
            lockOn.SetTarget(null);
            for (int i = 0; i < 8 && lockOn.CurrentTarget != drapes; i++) if (!lockOn.SwitchTarget()) break;
            Assert.AreSame(drapes, lockOn.CurrentTarget, "the switch locks the drapes at Bruno's spot");
            yield return new WaitForSeconds(LockOnController.LostSightSeconds + 0.5f);
            Assert.AreSame(drapes, lockOn.CurrentTarget, "the lock holds: she sees the drapes");
            FireAlarm alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            Assert.IsFalse(alarm.Ringing);
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.FillMk(PowerKind.Fire);
            bool fired = powers.Release(1f);
            yield return null;
            Debug.Log($"[HoldTests] fire on the lock: fired {fired}, result {powers.LastResult}, the alarm {alarm.Ringing}, cause '{alarm.LastCause}'");
            Assert.IsTrue(fired, "the full circle fires on the drapes: " + powers.LastResult);
            Assert.IsTrue(alarm.Ringing, "fire on the locked drapes rings the alarm");
            Assert.IsTrue(UnityEngine.Object.FindFirstObjectByType<GlassDoor>().IsOpen, "the alarm opens the booth");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheBooth_AfterTheAlarm_TheBurntDrapesAreNoTarget_TheLockDropsThem_AndALoadKeepsThemOut_AndKeepsTheirFire()
        {
            // Bruno, 2026-12-08: after the drapes caught fire, the lock still took them and mk_erebus hit them again. The alarm rings
            // once, and FireAlarm.OwnsFlames keeps her fire from lighting them again, so that circle cost MK for nothing.
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            tank.Teleport(new Vector3(11f, 0f, 44f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "H4", 3f);
            powers.Select(PowerKind.Fire);
            yield return null;
            FireAlarm alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            LockOnTargetable drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            Bounds cloth = drapes.GetComponent<Collider>().bounds;
            Vector3 spot = new Vector3(cloth.min.x - 0.5f, 0f, cloth.center.z + 0.2f); // Bruno's spot at the west side of the table

            // Before the alarm: the drapes are a target, and the switch locks them.
            Assert.IsFalse(alarm.Ringing, "no alarm yet");
            Assert.IsTrue(drapes.Selectable, "before the alarm the drapes are a target");
            tank.Teleport(spot, 90f);
            yield return null;
            lockOn.SetTarget(null);
            for (int i = 0; i < 8 && lockOn.CurrentTarget != drapes; i++) if (!lockOn.SwitchTarget()) break;
            Assert.AreSame(drapes, lockOn.CurrentTarget, "the switch locks the drapes before the alarm");

            // A full circle of mk_erebus on the lock: the drapes burn and the alarm rings.
            stats.FillMk(PowerKind.Fire);
            float mkFull = stats.Mk(PowerKind.Fire);
            bool fired = powers.Release(1f);
            float mkAfterFire = stats.Mk(PowerKind.Fire);
            yield return null;
            yield return null;
            Debug.Log($"[HoldTests] the burnt drapes: fired {fired} ({powers.LastResult}), MK {mkFull:0.0} to {mkAfterFire:0.0}, alarm {alarm.Ringing}, flames {alarm.flames.activeSelf}, drapes selectable {drapes.Selectable}, the lock now {lockOn.TargetName}");
            Assert.IsTrue(fired, "the full circle fires on the drapes: " + powers.LastResult);
            Assert.Less(mkAfterFire, mkFull, "the first circle costs MK");
            Assert.IsTrue(alarm.Ringing, "the alarm rings");
            Assert.IsTrue(alarm.flames.activeSelf && alarm.DrapesBurning, "the drapes burn");
            Assert.IsTrue(StoryFlags.Has(alarm.DrapesFlag), "the drapes flag: the drapes were the cause");
            Assert.IsFalse(drapes.Selectable, "after the alarm the drapes are no target");
            Assert.AreNotSame(drapes, lockOn.CurrentTarget, "the lock drops the burnt drapes");

            // The switch does not offer them, and a lock forced on them drops at the next frame.
            var offered = new System.Collections.Generic.List<string>();
            lockOn.SetTarget(null);
            for (int i = 0; i < 8 && lockOn.SwitchTarget(); i++)
            {
                if (offered.Contains(lockOn.TargetName)) break;
                offered.Add(lockOn.TargetName);
            }
            Debug.Log($"[HoldTests] the switch after the alarm offers [{string.Join(", ", offered)}]");
            Assert.IsFalse(offered.Contains(drapes.name), "the switch does not offer the burnt drapes");
            Assert.IsFalse(lockOn.LockNearest() && lockOn.CurrentTarget == drapes, "the nearest lock does not take them");
            lockOn.SetTarget(drapes);
            yield return null;
            Assert.AreNotSame(drapes, lockOn.CurrentTarget, "a lock on the burnt drapes drops");
            // With no other target in her range, a second circle finds no target and costs no MK.
            if (lockOn.CurrentTarget == null)
            {
                stats.FillMk(PowerKind.Fire);
                float mk = stats.Mk(PowerKind.Fire);
                bool again = powers.Release(1f);
                Debug.Log($"[HoldTests] a second circle: fired {again} ({powers.LastResult}), MK {mk:0.0} to {stats.Mk(PowerKind.Fire):0.0}");
                Assert.IsFalse(again, "no target: the second circle does not fire");
                Assert.AreEqual(mk, stats.Mk(PowerKind.Fire), 0.01f, "the second circle costs no MK");
            }
            else Debug.Log($"[HoldTests] a second circle: skipped, the lock is on {lockOn.TargetName}");

            // Bruno, 2026-12-08 ("Yes, show flames"): a save keeps the fire. Slot 1 while the drapes burn.
            float alarmAt = Time.time;
            Assert.IsTrue(SaveSystem.SaveManual(1, SaveSystem.PoseSpot(lucy.transform.position, 90f)), "the save while they burn");
            // In live play the sprinklers quench the fire after Sprinklers.QuenchSeconds, and it dies 1.6 s later.
            GameObject fire = alarm.flames.GetComponentInChildren<GlorifiedBody.Rendering.FireFx>(true)?.gameObject;
            Assert.IsNotNull(fire, "the fire effect of the drapes");
            yield return WaitUntil(() => !alarm.DrapesBurning, Sprinklers.QuenchSeconds + 6f);
            float liveSeconds = Time.time - alarmAt;
            Debug.Log($"[HoldTests] the live drape fire went out after {liveSeconds:0.0} s (quench {Sprinklers.QuenchSeconds} s): flames {alarm.flames.activeSelf}, out flag {StoryFlags.Has(alarm.DrapesOutFlag)}");
            Assert.IsFalse(alarm.DrapesBurning, "the live fire goes out");
            Assert.IsFalse(alarm.flames.activeSelf, "the flames go when the fire is out");
            Assert.IsTrue(StoryFlags.Has(alarm.DrapesOutFlag), "the out flag");
            Assert.Less(liveSeconds, Sprinklers.QuenchSeconds + 4f);
            // Slot 2 after the fire is out.
            Assert.IsTrue(SaveSystem.SaveManual(2, SaveSystem.PoseSpot(lucy.transform.position, 90f)), "the save after the fire");

            // The load of slot 1: the drapes burn again, stay out of the lock, and the fire goes out as in live play.
            yield return LoadSave(1);
            lucy = Her();
            lockOn = lucy.GetComponent<LockOnController>();
            alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            fire = alarm.flames.GetComponentInChildren<GlorifiedBody.Rendering.FireFx>(true)?.gameObject;
            offered.Clear();
            lockOn.SetTarget(null);
            for (int i = 0; i < 8 && lockOn.SwitchTarget(); i++)
            {
                if (offered.Contains(lockOn.TargetName)) break;
                offered.Add(lockOn.TargetName);
            }
            Debug.Log($"[HoldTests] after the load of slot 1: alarm {alarm.Ringing}, drapes selectable {drapes.Selectable}, flames {alarm.flames.activeSelf}, fire {(fire != null && fire.activeInHierarchy)}, burning {alarm.DrapesBurning}, at {lucy.transform.position}, the switch offers [{string.Join(", ", offered)}]");
            Assert.IsTrue(alarm.Ringing, "the alarm flag is in the save");
            Assert.IsFalse(drapes.Selectable, "after the load the drapes are still no target");
            Assert.IsFalse(offered.Contains(drapes.name), "the switch does not offer them after the load");
            Assert.IsTrue(alarm.flames.activeSelf && fire != null && fire.activeInHierarchy && alarm.DrapesBurning, "after the load the drapes burn");
            lockOn.SetTarget(drapes);
            yield return null;
            Assert.AreNotSame(drapes, lockOn.CurrentTarget, "a lock on them drops after the load");
            float loadedAt = Time.time;
            yield return WaitUntil(() => !alarm.DrapesBurning, Sprinklers.QuenchSeconds + 6f);
            Debug.Log($"[HoldTests] after the load the drape fire went out after {Time.time - loadedAt:0.0} s: flames {alarm.flames.activeSelf}, out flag {StoryFlags.Has(alarm.DrapesOutFlag)}");
            Assert.IsFalse(alarm.DrapesBurning || alarm.flames.activeSelf, "after the load the fire goes out, as in live play");
            Assert.IsTrue(StoryFlags.Has(alarm.DrapesOutFlag));

            // The load of slot 2: the fire was out, so no flames.
            yield return LoadSave(2);
            alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[HoldTests] after the load of slot 2: alarm {alarm.Ringing}, flames {alarm.flames.activeSelf}, burning {alarm.DrapesBurning}, drapes selectable {drapes.Selectable}");
            Assert.IsTrue(alarm.Ringing);
            Assert.IsFalse(alarm.flames.activeSelf || alarm.DrapesBurning, "a save after the fire: no flames after the load");
            Assert.IsFalse(drapes.Selectable, "and the drapes are no target");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheBooth_FireOnTheNurse_RingsTheAlarm_TheDrapesDoNotBurn_NotAfterALoadEither()
        {
            yield return LockedInTheTheater();
            GameObject lucy = Her();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Fire);
            FireAlarm alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            LockOnTargetable drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            LockOnTargetable nurse = GameObject.Find("Nurse_Booth").GetComponentInChildren<LockOnTargetable>();
            Assert.IsTrue(drapes.Selectable, "before the alarm the drapes are a target");
            powers.FireAt(powers.Selected, 1f, nurse);
            yield return WaitUntil(() => alarm.Ringing, 3f);
            yield return null;
            Debug.Log($"[HoldTests] the nurse on fire: alarm {alarm.Ringing}, cause '{alarm.LastCause}', drapes flag {StoryFlags.Has(alarm.DrapesFlag)}, flames {alarm.flames.activeSelf}, drapes selectable {drapes.Selectable}");
            Assert.IsTrue(alarm.Ringing, "fire on the nurse rings the alarm");
            Assert.IsFalse(StoryFlags.Has(alarm.DrapesFlag), "no drapes flag: they were not the cause");
            Assert.IsFalse(alarm.flames.activeSelf, "the drapes do not burn");
            Assert.IsFalse(drapes.Selectable, "the alarm rang: the drapes are no target");
            Assert.IsTrue(SaveSystem.SaveManual(1, SaveSystem.PoseSpot(lucy.transform.position, lucy.transform.eulerAngles.y)), "the save");
            yield return LoadSave(1);
            alarm = UnityEngine.Object.FindFirstObjectByType<FireAlarm>();
            drapes = GameObject.Find("Drapes").GetComponent<LockOnTargetable>();
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[HoldTests] the nurse cause after the load: alarm {alarm.Ringing}, flames {alarm.flames.activeSelf}, burning {alarm.DrapesBurning}, drapes selectable {drapes.Selectable}");
            Assert.IsTrue(alarm.Ringing, "the alarm flag is in the save");
            Assert.IsFalse(alarm.flames.activeSelf || alarm.DrapesBurning, "no drape flames after the load");
            Assert.IsFalse(drapes.Selectable, "the drapes are no target after the load");
        }

        /// <summary>Loads a manual slot and waits until the save is applied in the world. She is invulnerable again.</summary>
        private static IEnumerator LoadSave(int slot)
        {
            int applies = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(slot), "the load of slot " + slot);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying && SaveSystem.Applies > applies, 240f);
            yield return new WaitForSeconds(1f);
            Assert.Greater(SaveSystem.Applies, applies, "the save is applied");
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
        }

        /// <summary>The first solid thing on the line (the Default layer, as the lock), as "name@(point)", or "clear".</summary>
        private static string FirstHit(Vector3 from, Vector3 to) =>
            Physics.Linecast(from, to, out RaycastHit hit, 1, QueryTriggerInteraction.Ignore) ? $"{hit.collider.name}@{hit.point.y:0.00}" : "clear";

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        [UnityTest]
        public IEnumerator StevensNote_IsInHerInventory_WhenTheFrameLetsGo_AndOpensNoMap()
        {
            // Bruno, 2026-11-15: "the note starts in the inventory ... to signal that this game has inventory. like he instructs,
            // the full instruction thing/map is on a printer in a room".
            yield return Freed();
            GameObject lucy = Her();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            yield return WaitUntil(() => items.Has("stevens_note"), 3f);
            Interactor hand = lucy.GetComponent<Interactor>();
            Debug.Log($"[HoldTests] Stevens' note: in the inventory {items.Has("stevens_note")}, the toast '{SaveSystem.LastToast}', the printout {items.Has("demo_plan")}");
            Assert.IsTrue(items.Has("stevens_note"), "the note is in her inventory");
            StringAssert.Contains("inventory", SaveSystem.LastToast, "a toast says so");
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "the toast does not stop her");
            Assert.AreEqual(ItemKind.Log, ItemDefinition.Find("stevens_note").kind, "a log, no map");
            Assert.IsFalse(items.Has("demo_plan"), "the printout is not hers yet");
            Assert.IsFalse(GlorifiedBody.Map.MapKnowledge.HasPlan(items, "demo_2") || GlorifiedBody.Map.MapKnowledge.HasPlan(items, "demo_1"), "the map shows no floor from the note");
            ItemPickup printout = GameObject.Find("L1_Printout").GetComponent<ItemPickup>();
            Assert.AreEqual("H9", printout.GetComponentInParent<Room>().id, "the printout lies on the printer of H9");
        }

        // ── The theater (Bruno, 2026-11-15: "every power has its chance to shine") ──

        private static FireDoor TheaterDoor() => UnityEngine.Object.FindObjectsByType<FireDoor>(FindObjectsSortMode.None)
            .First(d => d.name == "FireDoor_H3b_H4" || d.name == "FireDoor_H4_H3b");

        /// <summary>Into the theater past the lock line: the door shuts and jams behind her.</summary>
        private static IEnumerator LockedInTheTheater()
        {
            yield return Freed();
            Her().GetComponent<TankController>().Teleport(new Vector3(11f, 0f, 43.9f), 0f);
            yield return WaitUntil(() => TheaterDoor().Current == FireDoor.State.Jammed, 4f);
        }

        [UnityTest]
        public IEnumerator TheTheater_LocksBehindHer_NothingBreaksTheDoorOrTheBoothGlass_TheBoothButtonOpensIt()
        {
            yield return LockedInTheTheater();
            FireDoor door = TheaterDoor();
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "the door shuts and jams behind her");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.TheaterLocked));
            Assert.IsFalse(door.canBreak, "an unbreakable door (\"an invincible one, shows that there are those\")");
            GlorifiedBody.Destruction.DoorLeaf leaf = door.GetComponentInChildren<GlorifiedBody.Destruction.DoorLeaf>();
            if (leaf != null) leaf.Damage(1000f, GlorifiedBody.Combat.DamageType.PsychicBlast, leaf.transform.position, Vector3.forward);
            yield return null;
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "her powers do not break it either");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<DoorLever>(FindObjectsSortMode.None).Count(l => l.name.Contains("H3b_H4") || l.name.Contains("H4_H3b")), "no lever");
            // Nothing breaks the booth's glass either (2026-12-05, Bruno: "remove the glass break solution"). The button in the booth
            // still opens the theater's door: the test puts her in the booth (in play the alarm opens both doors first).
            GameObject lucy = Her();
            GlassDoor glass = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            GlorifiedBody.Destruction.GlassPane pane = glass.leaf.GetComponent<GlorifiedBody.Destruction.GlassPane>();
            for (int i = 0; i < 2; i++)
            {
                pane.Hit(glass.leaf.position + Vector3.right * (0.3f * i), glass.leaf.forward, 500f, DamageType.PsychicBlast, true);
                yield return null;
            }
            Debug.Log($"[HoldTests] the blasts on the glass: {pane.Cracks} cracks, broken {glass.IsBroken}");
            Assert.IsFalse(glass.IsBroken, "two blasts do not break the glass");
            lucy.GetComponent<TankController>().Teleport(new Vector3(4.9f, 0f, 48.1f), -30f);
            yield return null;
            FlagSwitch button = GameObject.Find("Theater_Release").GetComponent<FlagSwitch>();
            button.Confirm(lucy.GetComponent<Interactor>());
            yield return WaitUntil(() => door.Current == FireDoor.State.Open, 3f);
            Debug.Log($"[HoldTests] the theater: locked, the glass whole, the button raised {StoryFlags.Has(DemoFlags.TheaterRelease)}, the door {door.Current}");
            Assert.AreEqual(FireDoor.State.Open, door.Current, "the button in the booth opens the theater's door");
        }

        [UnityTest]
        public IEnumerator TheTheater_FireOnTheNurse_RingsTheAlarm_AndOpensBothDoors()
        {
            yield return LockedInTheTheater();
            GameObject lucy = Her();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Fire);
            LockOnTargetable nurse = GameObject.Find("Nurse_Booth").GetComponentInChildren<LockOnTargetable>();
            Assert.IsNotNull(nurse, "the nurse is a target through the glass");
            powers.FireAt(powers.Selected, 1f, nurse);
            yield return WaitUntil(() => TheaterDoor().Current == FireDoor.State.Open, 3f);
            GlassDoor glass = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            Debug.Log($"[HoldTests] the nurse on fire: alarm {StoryFlags.Has(DemoFlags.Alarm)}, the booth open {glass.IsOpen}, the theater's door {TheaterDoor().Current}");
            Assert.IsTrue(StoryFlags.Has(DemoFlags.Alarm), "she burns: the fire alarm");
            Assert.IsTrue(glass.IsOpen, "the booth's door releases");
            Assert.AreEqual(FireDoor.State.Open, TheaterDoor().Current, "the theater's door releases");
        }

        [UnityTest]
        public IEnumerator TheGurney_ThrownAtTheGlass_DoesNotBreakIt_AndStaysWhole()
        {
            // 2026-12-05, Bruno: "remove the glass break solution". Before, the thrown gurney broke the booth door.
            yield return LockedInTheTheater();
            GameObject lucy = Her();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            GameObject gurney = GameObject.Find("Steel_Gurney");
            GlassDoor glass = UnityEngine.Object.FindFirstObjectByType<GlassDoor>();
            lucy.GetComponent<TankController>().Teleport(new Vector3(14.4f, 0f, 43.6f), 270f);
            stats.FillMk(PowerKind.Telekinesis);
            powers.Select(PowerKind.Telekinesis);
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            lockOn.SetTarget(gurney.GetComponent<LockOnTargetable>());
            yield return null;
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return WaitUntil(() => powers.HeldLift != null, 2f);
            pad.SetHeld(InputManager.GameAction.Charge, false);
            GameInput.ClearBotSource(pad);
            UnityEngine.Object.Destroy(driver.gameObject);
            Assert.IsNotNull(powers.HeldLift, "mk_orzabal lifts the gurney");
            yield return new WaitForSeconds(0.5f);
            Vector3 leaf = glass.leaf.position;
            Assert.IsTrue(powers.HeldLift.Launch(leaf, null), "she throws it at the glass");
            yield return new WaitForSeconds(3f);
            Debug.Log($"[HoldTests] the thrown gurney: glass broken {glass.IsBroken}, the gurney at {gurney.transform.position}, active {gurney.activeInHierarchy}");
            Assert.IsFalse(glass.IsBroken, "the gurney does not break the glass door");
            Assert.IsFalse(StoryFlags.Has(DemoFlags.GlassBroken));
            Assert.IsFalse(glass.IsOpen, "and it stays shut");
            Assert.IsTrue(gurney != null && gurney.activeInHierarchy && gurney.GetComponentsInChildren<Renderer>().Length >= 8, "the gurney stays whole");
            Assert.IsNotNull(gurney.GetComponent<Rideable>(), "and she can still ride it");
        }

        [UnityTest, Ignore("2026-11-16: the surf is plain physics now (Bruno: no special treatment; the mouse moves the held thing under her, TankController.PlatformDelta carries her). A test of the new surf waits for a run.")]
        public IEnumerator TheGurney_RidesOutOfTheTheater_ThroughTheScrubRoomAndTheGuardPost_IntoTheAirlock()
        {
            yield return Freed();
            StoryFlags.Raise("demo_h4_locked"); // the lock has a test of its own: here the door stays open
            foreach (string guard in new[] { "Guard_H3_A", "Guard_H3_B" }) GameObject.Find(guard)?.SetActive(false); // the guards lie dead by now
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            Rideable gurney = GameObject.Find("Steel_Gurney").GetComponent<Rideable>();
            tank.Teleport(gurney.transform.position + gurney.transform.right * 0.9f, gurney.transform.eulerAngles.y);
            yield return null;
            Assert.IsTrue(gurney.ClimbOn());
            stats.FillMk(PowerKind.Telekinesis);
            Assert.IsTrue(gurney.StartRide(stats));
            yield return new WaitForSeconds(0.5f);
            // South through the theater's door and the scrub room, west along the guard post, through the airlock to the tube's door.
            foreach (Vector3 point in new[] { new Vector3(12f, 0f, 40f), new Vector3(12f, 0f, 35.5f), new Vector3(8.0f, 0f, 35.5f), new Vector3(5.2f, 0f, 35.5f) })
                yield return Drive(gurney, point, 14f);
            Debug.Log($"[HoldTests] the way out: the gurney at {gurney.transform.position}, in {Room.At(gurney.transform.position + Vector3.up * 0.1f)?.id}, {gurney.Travelled:0.0} m");
            Assert.AreEqual("H5", Room.At(gurney.transform.position + Vector3.up * 0.1f).id, "she rides it from the theater to the airlock");
            Assert.IsTrue(gurney.OnTop(lucy.transform), "on it all the way");
        }

        /// <summary>The glass card door of the airlock H5, to the tube.</summary>
        private static LockedDoor AirlockDoor() =>
            UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None).First(d => d.GetComponentInParent<Room>().id == "H5");

        /// <summary>Steers the ride to the point: the turn keys first, then forward (a test's driver, not the player).</summary>
        private static IEnumerator Drive(Rideable ride, Vector3 point, float seconds)
        {
            GameObject lucy = Her();
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                Vector3 to = point - ride.transform.position;
                to.y = 0f;
                if (to.magnitude < 0.3f) yield break;
                float want = Quaternion.LookRotation(to).eulerAngles.y;
                float delta = Mathf.DeltaAngle(lucy.transform.eulerAngles.y, want);
                float turn = Mathf.Abs(delta) > 2f ? Mathf.Clamp(delta / 20f, -1f, 1f) : 0f;
                float move = Mathf.Abs(delta) < 12f ? 1f : 0f;
                ride.Steer(move, turn, Time.deltaTime);
                yield return null;
            }
        }

        [UnityTest, Ignore("2026-11-16: the surf is plain physics now (Bruno: no special treatment; the mouse moves the held thing under her, TankController.PlatformDelta carries her). A test of the new surf waits for a run.")]
        public IEnumerator TheRide_SheLowersTheGurneyOverTheGap_StepsOn_ItCosts40Mk_ItDoesNotLandOnTheGap_AFallReturnsHer()
        {
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            Interactor hand = lucy.GetComponent<Interactor>();
            Rideable gurney = GameObject.Find("Steel_Gurney").GetComponent<Rideable>(); // the crates of G16 ride too
            Assert.AreEqual("H4", Room.At(gurney.transform.position + Vector3.up * 0.1f).id, "the gurney stands in the theater (Bruno, 2026-11-15)");
            LockOnTargetable lockPoint = gurney.GetComponent<LockOnTargetable>();
            Assert.IsTrue(lockPoint != null && lockPoint.IsProp && lockPoint.IsUnbreakable && !lockPoint.IsHeavy, "mk_orzabal lifts and throws it, and nothing breaks it");
            Assert.IsNull(gurney.GetComponent<GlorifiedBody.Destruction.Breakable>(), "it cannot break");
            // 2026-11-14 (Bruno: "the gurney is invisible"): every piece draws at the gurney, not 36 m away.
            Renderer[] pieces = gurney.GetComponentsInChildren<Renderer>(true);
            Assert.GreaterOrEqual(pieces.Length, 8, "a deck, four legs, wheels, rails, a push bar");
            foreach (Renderer piece in pieces)
                Assert.Less(Vector3.Distance(piece.bounds.center, gurney.transform.position), 1.5f, piece.name + " draws at the gurney");
            // For the gap, the gurney waits in the airlock (the way from the theater has a test of its own).
            gurney.transform.SetPositionAndRotation(new Vector3(6.4f, 0f, 35.5f), Quaternion.Euler(0f, 270f, 0f));
            Physics.SyncTransforms();
            Assert.GreaterOrEqual(GameObject.Find("Pit_Return").GetComponent<PitReturn>().size.x, 12f, "the gap is 12 m (Bruno: \"you can't jump over it\")");
            // A fall into the gap: she is back in the airlock.
            PitReturn pit = GameObject.Find("Pit_Return").GetComponent<PitReturn>(); // the gap of the tube (G16 has one too)
            tank.Teleport(new Vector3(1f, 0.05f, 35.5f), 270f);
            float lowestFall = 9f;
            yield return WaitUntil(() => { lowestFall = Mathf.Min(lowestFall, lucy.transform.position.y); return pit.Returns > 0; }, 6f);
            Debug.Log($"[HoldTests] the fall: lowest y {lowestFall:0.00}, returns {pit.Returns}, tube floor {(GameObject.Find("Tube_Floor") != null)}, at {lucy.transform.position}");
            Assert.AreEqual(1, pit.Returns, "the gap: she falls and is back in the airlock");
            yield return null;
            Assert.AreEqual("H5", Room.At(lucy.transform.position + Vector3.up * 0.1f).id);
            // No key climbs on (Bruno, 2026-11-16: "the interact to go on top of it must go"). She carries it over the gap, lowers it
            // until the deck is level with the floor, and walks onto it: the carry becomes the ride.
            tank.Teleport(gurney.transform.position + gurney.transform.right * 0.9f, gurney.transform.eulerAngles.y - 90f);
            yield return null;
            Assert.AreNotSame(gurney, hand.FindFocus(), "the Interact key does not reach the gurney");
            AirlockDoor().Open(true); // the card's glass door (its own test: TheCard_...)
            gurney.transform.SetPositionAndRotation(new Vector3(2.9f, 0f, 35.5f), Quaternion.Euler(0f, 270f, 0f)); // over the gap, as the mouse brings it
            Physics.SyncTransforms();
            tank.Teleport(new Vector3(4.5f, 0f, 35.5f), 270f); // at the edge, facing the gap
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            powers.Select(PowerKind.Telekinesis);
            stats.FillMk(PowerKind.Telekinesis);
            lucy.GetComponent<LockOnController>().SetTarget(gurney.GetComponent<LockOnTargetable>());
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return WaitUntil(() => powers.Carrying, 2f);
            Assert.IsTrue(powers.Carrying, "the defend key carries it");
            for (int i = 0; i < 90 && gurney.GetComponent<Collider>().bounds.max.y > 0.02f; i++)
            {
                powers.HeldLift.SteerBy(Vector3.zero, -0.05f, 6f); // the wheel down
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
            float deck = gurney.GetComponent<Collider>().bounds.max.y;
            Debug.Log($"[HoldTests] lowered over the gap: the deck at {deck:0.00} m");
            Assert.AreEqual(0f, deck, Rideable.BoardLevel, "over the gap the wheel lowers the deck level with the floor");
            Assert.IsTrue(gurney.CanBoardFrom(lucy.transform), "a step onto it");
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return WaitUntil(() => powers.Riding != null, 2f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            Assert.AreSame(gurney, powers.Riding, "the walk key steps her onto it, and the carry becomes the ride");
            Assert.IsFalse(powers.Carrying);
            Assert.IsTrue(gurney.OnTop(lucy.transform), "she stands on the deck");
            Assert.AreEqual(40f, gurney.LastCost, 0.5f, "a ride costs 40 MK (PROPOSED: a full bar crosses twice)");
            Assert.IsTrue(tank.MovementLocked, "her feet stop: the walk keys steer the gurney");
            // The real keys: forward until she is on the landing. A release over the gap does not land it.
            pad.SetHeld(InputManager.GameAction.Forward, true);
            float t0 = Time.time;
            bool gapRefused = false;
            float lowest = 9f;
            int hidden = 0;
            while (Time.time - t0 < 16f && gurney.transform.position.x > -9.6f)
            {
                yield return null;
                lowest = Mathf.Min(lowest, lucy.transform.position.y);
                if (gurney.transform.position.x < -2f && gurney.GetComponentsInChildren<Renderer>().Any(r => !r.enabled))
                    hidden++; // 2026-11-15: the room cull hid the gurney under her over the gap
                if (!gapRefused && Mathf.Abs(gurney.transform.position.x - 1f) < 0.3f)
                {
                    pad.SetHeld(InputManager.GameAction.Defend, false);
                    yield return null;
                    yield return null;
                    gapRefused = powers.Riding == gurney && gurney.Riding;
                    pad.SetHeld(InputManager.GameAction.Defend, true);
                }
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            float crossing = Time.time - t0;
            Assert.IsTrue(gapRefused, "over the gap the release does not land it: the ride goes on");
            Assert.AreEqual(0, hidden, "the gurney is drawn all the way over the gap");
            Assert.AreEqual("H6", RoomTracker.CurrentId, "she rides into the landing");
            Assert.Greater(lowest, 0.5f, "she stays on the deck all the way");
            pad.SetHeld(InputManager.GameAction.Defend, false);
            yield return WaitUntil(() => powers.Riding == null, 1f);
            Assert.IsFalse(gurney.Riding, "over the landing the release sets it down");
            Assert.IsFalse(tank.MovementLocked, "she can walk");
            Assert.IsTrue(gurney.OnTop(lucy.transform), "she still stands on the deck");
            pad.SetHeld(InputManager.GameAction.Forward, true); // she walks off its end
            yield return new WaitForSeconds(1.2f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            GameInput.ClearBotSource(pad);
            UnityEngine.Object.Destroy(driver.gameObject);
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[HoldTests] the ride: {gurney.Travelled:0.0} m in {crossing:0.0} s, cost {gurney.LastCost:0} MK, bar left {stats.Mk(PowerKind.Telekinesis):0}, lowest foot {lowest:0.00} m, falls before {pit.Returns}");
            Assert.AreEqual(0f, lucy.transform.position.y, 0.15f, "she stands on the floor of the landing");
            Assert.AreEqual("H6", RoomTracker.CurrentId);
            Assert.AreEqual(1, pit.Returns, "no fall on the ride");
        }

        [UnityTest]
        public IEnumerator TheBooth_HerCameraInFrontOfTheGlass_ShowsTheNurseThroughIt()
        {
            yield return Freed();
            GameObject lucy = Her();
            lucy.GetComponent<TankController>().Teleport(new Vector3(9f, 0f, 46.6f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "H4", 3f);
            yield return new WaitForSeconds(1f);
            var director = GlorifiedBody.Cameras.FixedCameraDirector.Instance;
            Assert.AreEqual("Cam_H4_booth", director.Current.name, "in front of the glass, the camera looks into the booth");
            GameObject nurse = GameObject.Find("Nurse_Booth");
            Assert.IsNotNull(nurse, "the nurse is in the booth");
            Camera cam = Camera.main;
            Vector3 chest = nurse.transform.position + Vector3.up * 1.2f;
            Vector3 v = cam.WorldToViewportPoint(chest);
            Debug.Log($"[HoldTests] the booth: the nurse at {nurse.transform.position}, in the frame at {v}");
            Assert.IsTrue(v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f, "the nurse is in the frame");
            foreach (RaycastHit hit in Physics.RaycastAll(cam.transform.position, (chest - cam.transform.position).normalized, Vector3.Distance(cam.transform.position, chest), ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(nurse.transform)) continue;
                Renderer r = hit.collider.GetComponent<Renderer>();
                Assert.IsTrue(r == null || !r.enabled || r.sharedMaterial.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent,
                    $"{hit.collider.name} hides her: it must be glass");
            }
            foreach (string pane in new[] { "Booth_Glass_W", "Booth_Glass_E", "Booth_Door" })
                Assert.GreaterOrEqual(GameObject.Find(pane).GetComponent<Renderer>().sharedMaterial.renderQueue, (int)UnityEngine.Rendering.RenderQueue.Transparent, pane + " is see-through");
        }

        [UnityTest]
        public IEnumerator Extend_BringsTheTubeOut_AndSheWalksBackOverTheGap()
        {
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            PitReturn pit = GameObject.Find("Pit_Return").GetComponent<PitReturn>(); // the gap of the tube (G16 has one too)
            Assert.IsNull(GameObject.Find("Tube_Floor"), "the tube is pulled back: no floor over the gap");
            FlagSwitch extend = GameObject.Find("Extend_Button").GetComponent<FlagSwitch>();
            // Act1 (2026-11-21): the button stands where the level put it (the greybox spot was (-8.9, 33.6)): she stands on the floor
            // of its room, 0.7 m from it, on the first side where her Interact key reaches it.
            Room buttonRoom = Room.At(extend.transform.position + Vector3.down * 0.5f) ?? Room.At(new Vector3(extend.transform.position.x, 0.1f, extend.transform.position.z));
            Assert.IsNotNull(buttonRoom, "the button stands in a room");
            bool reached = false;
            Vector3 stood = Vector3.zero;
            for (int k = 0; k < 8 && !reached; k++)
            {
                Vector3 side = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                Vector3 at = new Vector3(extend.transform.position.x, buttonRoom.BaseY, extend.transform.position.z) + side * 0.7f;
                if (Room.At(at + Vector3.up * 0.1f) != buttonRoom) continue;
                tank.Teleport(at, Quaternion.LookRotation(-side).eulerAngles.y);
                yield return null;
                stood = lucy.transform.position;
                reached = lucy.GetComponent<Interactor>().FindFocus() == extend;
            }
            Debug.Log($"[HoldTests] EXTEND at {extend.transform.position} in {buttonRoom.id}: reached from {stood} {reached}");
            Assert.AreSame(extend, lucy.GetComponent<Interactor>().FindFocus(), "EXTEND in reach on the landing");
            if (Round569Stills.On)
            {
                // Round 573: the tube control P113b, its EXTEND button on the ledge (GB_R569_STILLS=1).
                yield return new WaitForSeconds(0.3f);
                Round569Stills.Game("h6_1_tube_control_game");
                Round569Stills.From(extend.transform.position + new Vector3(1.6f, 0.9f, -2.3f), extend.transform.position + new Vector3(-0.2f, 0.1f, 0.4f), "h6_1_tube_control");
                // Round 574: the guard's desk on the east wall, in the game camera of the south half of the landing (Zone_H6_exit_H7).
                var walker = lucy.GetComponent<TankController>();
                walker.Teleport(new Vector3(-10.9f, 0f, 30.4f), 70f);
                yield return new WaitForSeconds(0.6f);
                Round569Stills.Game("h6_2_guard_desk_game");
                Vector3 back = extend.transform.position - stood; back.y = 0f;
                walker.Teleport(stood, Quaternion.LookRotation(back).eulerAngles.y);
                yield return new WaitForSeconds(0.6f);
                Assert.AreSame(extend, lucy.GetComponent<Interactor>().FindFocus(), "EXTEND still in reach");
            }
            extend.Confirm(lucy.GetComponent<Interactor>());
            yield return null;
            Assert.IsTrue(StoryFlags.Has(DemoFlags.TubeOut));
            Assert.IsNotNull(GameObject.Find("Tube_Floor"), "the tube is out");
            tank.Teleport(new Vector3(1f, 0f, 35.5f), 90f);
            yield return new WaitForSeconds(1f);
            Debug.Log($"[HoldTests] on the tube: y {lucy.transform.position.y:0.00}, room {RoomTracker.CurrentId}, falls {pit.Returns}");
            Assert.AreEqual(0f, lucy.transform.position.y, 0.15f, "she stands on the tube");
            Assert.AreEqual("HT", RoomTracker.CurrentId);
            Assert.AreEqual(0, pit.Returns, "no fall");
        }

        [UnityTest]
        public IEnumerator TheVoice_WithTheFeedLocked_UrgesHer_AndCutscene02bPlaysOnTheNearestBody()
        {
            yield return Freed();
            GameObject lucy = Her();
            Health hp = lucy.GetComponentInChildren<Health>();
            hp.SetInvulnerable(false);
            hp.TakeDamage(hp.MaxHealth * 0.5f);
            hp.SetInvulnerable(true);
            float before = hp.CurrentHealth;
            SoldierBrain knife = null;
            yield return WaitUntil(() => (knife = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Scientist_Knife")) != null, 5f);
            knife.GetComponent<Health>().TakeDamage(9999f);
            Assert.IsTrue(Feeding.Locked);
            lucy.GetComponent<ItemInventory>().TryAdd(ItemDefinition.Find("security_card"));
            lucy.GetComponent<TankController>().Teleport(new Vector3(7.5f, 0f, 37f), 270f);
            var heard = new System.Collections.Generic.HashSet<string>();
            yield return WaitUntil(() => { Listen(heard); return CutscenePlayer.Current == "02b_the_chart"; }, 25f);
            Assert.IsTrue(heard.Contains("KNIGHT: Eat."), "round 123: KNIGHT speaks in the airlock, the urge ends on its last line (" + string.Join(" | ", heard) + ")");
            Assert.IsFalse(heard.Any(h => h.Contains("You've eaten")), "the other line does not play");
            Assert.AreEqual("02b_the_chart", CutscenePlayer.Current, "the urge: cutscene 02b");
            CutscenePlayer.Skip();
            yield return WaitUntil(() => StoryFlags.Has(DemoFlags.VoiceUrge), 5f);
            Debug.Log($"[HoldTests] the urge: HP {before:0} to {hp.CurrentHealth:0} of {hp.MaxHealth:0}, feed locked {Feeding.Locked}, at the body {Vector3.Distance(lucy.transform.position, knife.transform.position):0.0} m");
            Assert.IsFalse(Feeding.Locked, "the feed unlocks");
            Assert.AreEqual(hp.MaxHealth, hp.CurrentHealth, 0.5f, "02b, note 5: she heals to full");
            Assert.IsTrue(StoryFlags.Has(FirstFeed.DoneFlag));
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "she walks on");
        }

        [UnityTest]
        public IEnumerator TheVoice_WithTheFeedUnlocked_SaysTheOtherLine_NoCutscene()
        {
            yield return Freed();
            GameObject lucy = Her();
            StoryFlags.Raise(Feeding.UnlockFlag);
            lucy.GetComponent<ItemInventory>().TryAdd(ItemDefinition.Find("security_card"));
            lucy.GetComponent<TankController>().Teleport(new Vector3(7.5f, 0f, 37f), 270f);
            var heard = new System.Collections.Generic.HashSet<string>();
            yield return WaitUntil(() => { Listen(heard); return StoryFlags.Has(DemoFlags.VoiceFed); }, 25f);
            Debug.Log("[HoldTests] the voice, fed: " + string.Join(" | ", heard));
            Assert.IsTrue(heard.Any(l => l.StartsWith("KNIGHT: You did fine back there")), "the other line plays (round 138)");
            Assert.IsFalse(heard.Any(h => h.Contains("Eat.") && !h.Contains("eaten")), "no urge");
            Assert.IsFalse(StoryFlags.Has(FirstFeed.DoneFlag), "no cutscene 02b");
            Assert.AreNotEqual("02b_the_chart", CutscenePlayer.Current);
        }

        [UnityTest]
        public IEnumerator TheFirstFeed_AfterTheTape_Is02b_AndHealsHerToFull()
        {
            yield return Freed();
            GameObject lucy = Her();
            StoryFlags.Raise(Feeding.UnlockFlag);
            StoryFlags.Raise(FirstFeed.TapeFlag);
            Health hp = lucy.GetComponentInChildren<Health>();
            hp.SetInvulnerable(false);
            hp.TakeDamage(hp.MaxHealth * 0.6f);
            hp.SetInvulnerable(true);
            SoldierBrain knife = null;
            yield return WaitUntil(() => (knife = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Scientist_Knife")) != null, 5f);
            knife.GetComponent<Health>().TakeDamage(9999f);
            yield return new WaitForSeconds(1.5f);
            FeedableBody body = knife.GetComponent<FeedableBody>();
            lucy.GetComponent<TankController>().Teleport(body.Point + Vector3.right * 0.8f, 270f);
            yield return null;
            Assert.IsTrue(lucy.GetComponent<Feeding>().Begin(body), "she feeds");
            yield return WaitUntil(() => CutscenePlayer.Current == "02b_the_chart", 3f);
            Assert.AreEqual("02b_the_chart", CutscenePlayer.Current, "the first feed is cutscene 02b");
            CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            yield return null;
            Debug.Log($"[HoldTests] the first feed: HP {hp.CurrentHealth:0} of {hp.MaxHealth:0}, played {FirstFeed.Played}");
            Assert.AreEqual(hp.MaxHealth, hp.CurrentHealth, 0.5f, "a whole man: full HP");
            Assert.IsTrue(StoryFlags.Has(FirstFeed.DoneFlag), "once");
        }

        [UnityTest]
        public IEnumerator TheGallery_TheSaveRoom_TheHiddenDoorShutsBehindHer_AndTheOfficeOpensIntoW2()
        {
            yield return Freed();
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            SoldierBrain[] arena = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => Room.At(b.transform.position + Vector3.up * 0.1f)?.id == "H7").ToArray();
            Assert.AreEqual(4, arena.Length, "the gallery: three armed scientists and a guard (" + string.Join(",", arena.Select(a => a.name)) + ")");
            Assert.IsNotNull(GameObject.Find("Save_H8"), "the save machine of H8");
            Assert.AreEqual(3, new[] { "Capsule_H8_Warspite", "Capsule_H8_Erebus", "Capsule_H8_Orzabal" }.Count(n => GameObject.Find(n) != null), "one capsule of each power");
            FireDoor hidden = FireDoor.All.First(d => d.name == "FireDoor_H8_H9");
            Assert.AreEqual(FireDoor.State.Jammed, hidden.Current, "the hidden door is shut");
            DoorLever[] levers = hidden.GetComponentsInChildren<DoorLever>();
            Assert.AreEqual(1, levers.Length, "a push bar on the Hold side only");
            Assert.AreEqual("H8", Room.At(levers[0].transform.position + levers[0].transform.forward * 0.3f + Vector3.down * (levers[0].transform.position.y - 0.1f)).id);
            tank.Teleport(new Vector3(4f, 0f, 19.9f), 180f);
            yield return null;
            levers[0].Confirm(lucy.GetComponent<Interactor>());
            yield return WaitUntil(() => hidden.Current == FireDoor.State.Open, 2f);
            Assert.AreEqual(FireDoor.State.Open, hidden.Current, "the push bar opens it");
            tank.Teleport(new Vector3(4f, 0f, 17.5f), 180f);
            yield return WaitUntil(() => hidden.Current == FireDoor.State.Jammed, 4f);
            Debug.Log($"[HoldTests] the hidden door: {hidden.Current} after she walks into {RoomTracker.CurrentId}");
            Assert.AreEqual(FireDoor.State.Jammed, hidden.Current, "it shuts behind her and is a wall again");
            Assert.AreEqual("H9", GameObject.Find("L1_Printout").GetComponentInParent<Room>().id, "Stevens' sheet in the printer of the office");
            tank.Teleport(new Vector3(4f, 0f, 13.2f), 180f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "W2", 3f);
            Assert.AreEqual("W2", RoomTracker.CurrentId, "the office opens into W2");
            Assert.IsTrue(Room.Of("H9").IsNeighbour("W2"));
            Assert.IsNull(Room.Of("W1"), "W1 left the map");
            Assert.IsNull(Room.Of("W1B"), "W1B left the map");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Count(b => Room.At(b.transform.position + Vector3.up * 0.1f)?.id == "W2"), "W2 is a quiet corridor");
        }

        [UnityTest]
        public IEnumerator TheUnionSheet_L37_AndTheLetter_L14_InTheBreakRoomG11()
        {
            // Round 119 (CANON: the union angle; the words of L37 PROPOSED, DEMO_PLAN §8). Not the Hold: the change of the same round.
            yield return Freed();
            GameObject lucy = Her();
            ItemPickup l37 = GameObject.Find("L37_Union_Sheet").GetComponent<ItemPickup>();
            ItemPickup l14 = GameObject.Find("L14_Union_Letter").GetComponent<ItemPickup>();
            Assert.AreEqual("G11", l37.GetComponentInParent<Room>().id);
            Assert.AreEqual("G11", l14.GetComponentInParent<Room>().id);
            StringAssert.Contains("You have the right to ask for a union vote.", l37.item.logText); // the plan's words (DEMO_PLAN §8)
            StringAssert.Contains("HR works for them.", l37.item.logText);
            Assert.AreEqual(ItemKind.Log, l37.item.kind);
            lucy.GetComponent<TankController>().Teleport(l37.transform.position + new Vector3(-0.5f, -1.4f, 0f), 90f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "G11", 3f);
            Interactor hand = lucy.GetComponent<Interactor>();
            Debug.Log($"[HoldTests] L37: in focus {(hand.FindFocus() != null ? hand.FindFocus().name : "none")}, {l37.item.logText.Length} characters");
            Assert.AreSame(l37, hand.FindFocus(), "she can take it from the floor in front of the corkboard");
        }

        [UnityTest]
        public IEnumerator TheMusic_ExplorationSearchCombat_AreOnePiece_AndAChangeKeepsTheBeat()
        {
            // Rounds 119 and 123 (CANON): one composition, three states cut from the same audio. The test loops of T41
            // (tools/music_states_placeholder.sh) stand in. Ambient = exploration, Tension = search, Combat = combat.
            yield return Freed();
            var music = GlorifiedBody.Audio.MusicDirector.Instance;
            GlorifiedBody.Audio.MusicDirector.Hold(GlorifiedBody.Audio.MusicState.Ambient);
            yield return new WaitForSeconds(3f);
            Assert.AreEqual("ambient", music.CurrentClip.name);
            int locksBefore = music.Locks;
            var report = new System.Collections.Generic.List<string>();
            foreach (var state in new[] { GlorifiedBody.Audio.MusicState.Tension, GlorifiedBody.Audio.MusicState.Combat, GlorifiedBody.Audio.MusicState.Ambient })
            {
                AudioClip before = music.CurrentClip;
                int sample = music.CurrentSample;
                float t0 = Time.unscaledTime;
                GlorifiedBody.Audio.MusicDirector.Hold(state);
                // The new state starts on the DSP clock, ScheduleLead ahead (2026-11-14): read it once it sounds.
                yield return new WaitForSecondsRealtime((float)GlorifiedBody.Audio.MusicDirector.ScheduleLead + 0.1f);
                float expected = sample + (Time.unscaledTime - t0) * before.frequency;
                float off = (music.CurrentSample - expected) / before.frequency;
                report.Add($"{before.name}->{music.CurrentClip.name} off {off * 1000f:0} ms");
                Assert.IsTrue(GlorifiedBody.Audio.MusicDirector.SamePiece(before, music.CurrentClip), $"{before.name} and {music.CurrentClip.name}: one piece (the same length)");
                Assert.Less(Mathf.Abs(off), 0.12f, $"{state}: the new state starts where the old one was");
                yield return new WaitForSeconds(2.5f);
            }
            Debug.Log("[HoldTests] the music states: " + string.Join("; ", report) + $"; locks {music.Locks - locksBefore}");
            Assert.AreEqual(3, music.Locks - locksBefore, "every change kept the beat");
            GlorifiedBody.Audio.MusicDirector.Hold(null);
        }

        // ── Helpers ───────────────────────────────────────────────────

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        /// <summary>The flag names of the Hold (DemoHold is editor code: the tests keep their own copy).</summary>
        private static class DemoFlags
        {
            public const string Free = "hold_free", Lockdown = "hold_lockdown", MeetDone = "demo_h2_scientist", RunnerCowered = "hold_h2_cowered";
            public const string GuardsDone = "demo_h3_guards", Alarm = "hold_h4_alarm", GlassBroken = "hold_h4_glass_broken", TapeDone = "demo_h4_tape";
            public const string TubeOut = "hold_tube_out", CardScanned = "hold_c11", VoiceUrge = "demo_h5_voice_urge", VoiceFed = "demo_h5_voice_fed";
            public const string TheaterLocked = "hold_h4_locked", TheaterRelease = "hold_h4_release";
        }

        /// <summary>The subtitle lines on screen now, as "SPEAKER: words", added to the set.</summary>
        private static void Listen(System.Collections.Generic.HashSet<string> heard)
        {
            foreach (var l in GlorifiedBody.Subtitles.SubtitleService.Lines) heard.Add(l.Speaker + ": " + l.Text);
        }

        private static GameObject Her() => GameObject.FindGameObjectWithTag("Player");

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static IEnumerator LoadWorld(bool invulnerable)
        {
            GameManager.Instance.LoadLevel(World);
            // 240 s: the first, cold load of Act1 in a batch run can pass 30 s (2026-12-05: the scene loaded after the old 30 s cap).
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            if (invulnerable) Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
        }

        /// <summary>The world, the wake skipped, the restraint broken (as the last press), the world running.</summary>
        private static IEnumerator Freed()
        {
            yield return LoadWorld(invulnerable: true);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);
            Assert.IsTrue(StoryFlags.Has("demo_h1_wake"), "free");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
