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
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The softlock of the Hold in the real level (DEMO_PLAN §10.6 item 2; rounds 296, 297, 303, 307, 313, 314, 316, 317 and 319):
    /// the checkpoint of the airlock H5 when the card opens the glass door (the checkpoint slot only), the low-MK lift in H5 (a warning
    /// while a capsule is left, the softlock when none is), the lift in the Theater that never starts it, the floor sign and the
    /// 12 m gap, cutscene 02c with its rewind. The fall into the gap: Act1Tests.TheSoftlock_ (it uses the helpers here). Each test
    /// prints its numbers ("[HoldSoftlockTests]"). The scene: Act1World.BuildAll. Batch: tools/unity.sh test playmode HoldSoftlockTests.
    /// </summary>
    public class HoldSoftlockTests
    {
        private const string World = "Act1";
        // The words, as Bruno approved them (DEMO_PLAN §7 and §10.6; rounds 314 and 319). The tests keep their own copy.
        public const string SignBig = "CAUTION: 100ft DROP";
        public const string SignSmall = "PLEASE WAIT UNTIL TUNNEL IS FULLY EXTENDED AND LOCKED BEFORE PROCEEDING";
        public const string Card =
            "Things and people you need to complete the level can be lost or killed for good.\n" +
            "When that happens, only a save or a checkpoint made before the loss brings them back.\n" +
            "Save when you can, and avoid overwriting saves. Use what you carry wisely.";
        public const string AirlockOpen = "hold_airlock_open", TubeOut = "hold_tube_out", VoiceHeard = "hold_voice", FeedUnlocked = "feed_unlocked";
        public const string TheaterRelease = "hold_h4_release";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_softlock_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SoftlockHintCard.Close();
            Pad.Stop();
            SaveSystem.Folder = null;
            yield return null;
        }

        /// <summary>Round 307 (the room), PROPOSED moment: the card opens the glass door, the checkpoint saves, only its slot; a load of it puts the gurney by her.</summary>
        [UnityTest]
        public IEnumerator TheCheckpoint_SavesWhenTheCardOpensTheGlassDoor_OnlyTheCheckpointSlot_ALoadPutsTheGurneyByHer()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            HoldSoftlock softlock = Gurney();
            yield return Prepare(softlock);
            for (int slot = 0; slot <= SaveSystem.ManualSlots; slot++) Assert.IsFalse(SaveSystem.Exists(slot), $"slot {slot} is empty at the start");
            string opened = OpenTheDoor(softlock);
            yield return WaitUntil(() => SaveSystem.Exists(SaveSystem.CheckpointSlot), 3f);
            SaveData data = SaveSystem.Read(SaveSystem.CheckpointSlot);
            Debug.Log($"[HoldSoftlockTests] the card: {opened}; the checkpoint: {(data != null ? data.spot : "none")}; the manual slots: {string.Join(",", Enumerable.Range(1, SaveSystem.ManualSlots).Select(s => SaveSystem.Exists(s) ? "saved" : "empty"))}");
            StringAssert.StartsWith("opened:", opened, "the card opens the glass door");
            Assert.IsTrue(softlock.door.IsOpen && StoryFlags.Has(AirlockOpen), "the glass door is open");
            Assert.IsNotNull(data, "the checkpoint saved when the door opened");
            Assert.AreEqual("Checkpoint_H5_Airlock", data.spot, "the softlock checkpoint of H5");
            for (int slot = 1; slot <= SaveSystem.ManualSlots; slot++) Assert.IsFalse(SaveSystem.Exists(slot), $"round 317: slot {slot} stays empty");

            // A load of it (a death later): she stands at the spot, the gurney by her in H5, the door open.
            Assert.IsTrue(SaveSystem.Load(SaveSystem.CheckpointSlot), "the checkpoint loads");
            int applies = SaveSystem.Applies;
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying && SaveSystem.Applies > applies, 40f);
            yield return new WaitForSeconds(0.5f);
            softlock = Gurney();
            GameObject her = Her();
            float herOff = Flat(her.transform.position, softlock.herSpot.position), gurneyOff = Flat(softlock.transform.position, softlock.gurneySpot.position);
            Debug.Log($"[HoldSoftlockTests] after the load: she is {herOff:0.00} m from her spot, the gurney {gurneyOff:0.00} m from its spot, the door open {softlock.door.IsOpen}");
            Assert.Less(herOff, 0.3f, "she starts at the airlock spot");
            Assert.Less(gurneyOff, 0.3f, "the gurney stands by her");
            Assert.AreEqual("H5", RoomOf(softlock.transform.position), "the gurney is in the airlock");
            Assert.IsTrue(softlock.door.IsOpen, "the door stays open after the load");
        }

        /// <summary>Rounds 313 and 314: a low-MK lift in H5 warns while a capsule is left; with none, the gurney shakes and 02c plays; the next lift works.</summary>
        [UnityTest]
        public IEnumerator TheLowMkLift_InTheAirlock_WarnsWhileACapsuleIsLeft_ThenTheSoftlock_ThenTheNextLiftWorks()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            HoldSoftlock softlock = Gurney();
            yield return Prepare(softlock);
            OpenTheDoor(softlock);
            yield return new WaitForSeconds(0.3f);
            GameObject her = Her();
            PsychicStats stats = her.GetComponent<PsychicStats>();
            PsychicPowers powers = her.GetComponent<PsychicPowers>();
            DrugInventory drugs = her.GetComponent<DrugInventory>();
            int softlocks = HoldSoftlock.Softlocks, warnings = HoldSoftlock.Warnings, played = CutscenePlayer.Played;
            float floorY = softlock.transform.position.y;
            Assert.IsNotNull(softlock.spareCapsule, "the spare ORZABAL capsule of H5");
            drugs.DebugSet(DrugType.NalconLift, 0);

            // 1. 30 MK, none carried, the spare capsule still on the shelf: the warning only.
            stats.DebugSetMk(PowerKind.Telekinesis, 30f);
            yield return Lift(softlock);
            yield return new WaitForSeconds(0.4f);
            Debug.Log($"[HoldSoftlockTests] 30 MK, the spare capsule there: warnings +{HoldSoftlock.Warnings - warnings}, softlocks +{HoldSoftlock.Softlocks - softlocks}, the bar {stats.Mk(PowerKind.Telekinesis):0.0}, held {powers.HeldLift != null}");
            Assert.AreEqual(warnings + 1, HoldSoftlock.Warnings, "the bar warning");
            Assert.AreEqual(softlocks, HoldSoftlock.Softlocks, "no softlock while the spare capsule waits");
            Assert.IsNull(powers.HeldLift, "the gurney does not rise");
            Assert.AreEqual(30f, stats.Mk(PowerKind.Telekinesis), 0.01f, "the refused lift costs nothing");
            Assert.IsFalse(CutscenePlayer.IsPlaying, "no cutscene");
            yield return new WaitForSeconds(1f);

            // 2. The spare capsule taken, one carried, 5 MK (under the lift's own cost): still the warning only.
            softlock.spareCapsule.MarkTaken();
            softlock.spareCapsule.gameObject.SetActive(false);
            drugs.DebugSet(DrugType.NalconLift, 1);
            stats.DebugSetMk(PowerKind.Telekinesis, 5f);
            yield return Lift(softlock);
            yield return new WaitForSeconds(0.4f);
            Debug.Log($"[HoldSoftlockTests] 5 MK, one capsule carried: warnings +{HoldSoftlock.Warnings - warnings}, softlocks +{HoldSoftlock.Softlocks - softlocks}, the result {powers.LastResult}");
            Assert.AreEqual(warnings + 2, HoldSoftlock.Warnings, "the bar warning again");
            Assert.AreEqual(softlocks, HoldSoftlock.Softlocks, "no softlock while she carries a capsule");
            Assert.IsNull(powers.HeldLift, "the gurney does not rise");
            yield return new WaitForSeconds(1f);

            // 3. None carried, the spare taken, 30 MK: the gurney shakes about 2 s, then 02c and the restore.
            drugs.DebugSet(DrugType.NalconLift, 0);
            stats.DebugSetMk(PowerKind.Telekinesis, 30f);
            float t0 = Time.time;
            yield return Lift(softlock);
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 5f);
            float toCut = Time.time - t0;
            string current = CutscenePlayer.Current;
            yield return SkipAfterTheRestore(softlock);
            yield return WaitUntil(() => SoftlockHintCard.IsShown, 4f);
            bool card = SoftlockHintCard.IsShown;
            yield return CloseTheCard();
            Debug.Log($"[HoldSoftlockTests] the low-MK softlock: {toCut:0.00} s from the lift to the cut (the shake {HoldSoftlock.LastShakeSeconds:0.00} s, it rose {HoldSoftlock.LastShakeRise:0.000} m), cutscene {current}, the cause {HoldSoftlock.LastCause}, the card {card}, the bar {stats.Mk(PowerKind.Telekinesis):0.0}");
            Assert.AreEqual(softlocks + 1, HoldSoftlock.Softlocks, "the softlock");
            Assert.AreEqual(HoldSoftlock.Cause.LowMk, HoldSoftlock.LastCause);
            Assert.AreEqual("02c_the_softlock", current, "cutscene 02c");
            Assert.AreEqual(played + 1, CutscenePlayer.Played, "one cutscene only");
            Assert.That(HoldSoftlock.LastShakeSeconds, Is.InRange(1.8f, 2.4f), "the gurney shakes about 2 s (PROPOSED)");
            Assert.Less(HoldSoftlock.LastShakeRise, 0.02f, "it does not rise");
            Assert.That(toCut, Is.InRange(1.8f, 3.2f), "then the cut to 02c");
            Assert.IsTrue(card, "the first softlock shows the card");
            Assert.AreEqual(40f, stats.Mk(PowerKind.Telekinesis), 0.01f, "round 313: the bar filled up to 40 MK");
            Assert.AreEqual("H5", RoomOf(her.transform.position), "she is in the airlock");
            Assert.Less(Flat(softlock.transform.position, softlock.gurneySpot.position), 0.3f, "the gurney by her");
            Assert.AreEqual(floorY, softlock.transform.position.y, 0.05f, "the gurney on the tile");

            // 4. It cannot loop: with the 40 MK of the restore the next lift works.
            yield return Lift(softlock);
            yield return WaitUntil(() => powers.HeldLift != null, 2f);
            Debug.Log($"[HoldSoftlockTests] the lift after the restore: held {powers.HeldLift != null}, the bar {stats.Mk(PowerKind.Telekinesis):0.0}, softlocks +{HoldSoftlock.Softlocks - softlocks}");
            Assert.IsNotNull(powers.HeldLift, "the next lift works");
            Assert.AreEqual(softlocks + 1, HoldSoftlock.Softlocks, "no second softlock");
        }

        /// <summary>Round 314, the second limit: a lift in the Theater never starts the softlock, whatever the bar and the capsules.</summary>
        [UnityTest]
        public IEnumerator TheLowMkLift_InTheTheater_LiftsTheGurney_NoSoftlock()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            HoldSoftlock softlock = Gurney();
            yield return Prepare(softlock, toAirlock: false);
            StoryFlags.Raise(AirlockOpen); // even with the glass door open
            softlock.spareCapsule.MarkTaken();
            softlock.spareCapsule.gameObject.SetActive(false);
            GameObject her = Her();
            her.GetComponent<DrugInventory>().DebugSet(DrugType.NalconLift, 0);
            Assert.AreEqual("H4", RoomOf(softlock.transform.position), "the gurney starts in the Theater");
            Vector3 spot = FreeSpotNear(softlock.transform.position, "H4");
            her.GetComponent<TankController>().Teleport(spot, Quaternion.LookRotation(Vector3.ProjectOnPlane(softlock.transform.position - spot, Vector3.up)).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            PsychicStats stats = her.GetComponent<PsychicStats>();
            PsychicPowers powers = her.GetComponent<PsychicPowers>();
            stats.DebugSetMk(PowerKind.Telekinesis, 20f);
            int softlocks = HoldSoftlock.Softlocks, warnings = HoldSoftlock.Warnings;
            yield return Lift(softlock);
            yield return WaitUntil(() => powers.HeldLift != null, 2f);
            Debug.Log($"[HoldSoftlockTests] the Theater lift with 20 MK: held {powers.HeldLift != null}, she is in {RoomOf(her.transform.position)}, softlocks +{HoldSoftlock.Softlocks - softlocks}, warnings +{HoldSoftlock.Warnings - warnings}, the bar {stats.Mk(PowerKind.Telekinesis):0.0}");
            Assert.AreEqual("H4", RoomOf(her.transform.position));
            Assert.IsNotNull(powers.HeldLift, "the gurney rises in the Theater");
            Assert.AreEqual(softlocks, HoldSoftlock.Softlocks, "no softlock");
            Assert.AreEqual(warnings, HoldSoftlock.Warnings, "no warning");
            Assert.IsFalse(CutscenePlayer.IsPlaying, "no cutscene");
        }

        /// <summary>Round 314 (the words), round 316 (the gap stays 12 m), round 307 (02c ends as a rewind), round 303 (no H1 frame).</summary>
        [UnityTest]
        public IEnumerator TheFloorSign_TheGap_AndCutscene02c_AreAsRuled()
        {
            yield return LoadWorld();
            GlorifiedBody.Rooms.Room h5 = GlorifiedBody.Rooms.Room.Of("H5"), ht = GlorifiedBody.Rooms.Room.Of("HT");
            Transform sign = h5.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sign_Gap");
            Assert.IsNotNull(sign, "the floor sign at the gap");
            // T59 (round 348): the floor sign is a decal with its words in the texture; SignWords holds them (an older scene: the legacy Text).
            GlorifiedBody.Rooms.SignWords info = sign.GetComponent<GlorifiedBody.Rooms.SignWords>();
            List<string> words = info != null ? info.Lines.ToList() : sign.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).ToList();
            float gap = ht.rect.z - ht.rect.x;
            Debug.Log($"[HoldSoftlockTests] the floor sign: {string.Join(" | ", words)}; the gap {gap:0.00} m");
            CollectionAssert.AreEquivalent(new[] { SignBig, SignSmall }, words, "round 314: the two lines of the sign, word for word");
            Assert.AreEqual(12f, gap, 0.01f, "round 316: the gap stays 12 m");

            CutsceneAsset cs = Resources.Load<CutsceneAsset>("Cutscenes/cutscene_02c_the_softlock");
            Assert.IsNotNull(cs, "cutscene 02c");
            Assert.IsNull(Resources.Load<CutsceneAsset>("Cutscenes/cutscene_hold_gurney_lost"), "the PLACEHOLDER card is gone");
            HoldSoftlock softlock = Gurney();
            Assert.AreSame(cs, softlock.cutscene, "the gurney plays 02c");
            var shots = cs.shots.ToList();
            int nurse = shots.FindIndex(s => s.speaker == "NURSE");
            List<CutsceneAsset.Shot> rewind = shots.Skip(nurse + 1).ToList();
            Debug.Log($"[HoldSoftlockTests] 02c: {shots.Count} shots, {shots.Sum(s => s.seconds):0.0} s, the nurse at shot {nurse}: \"{(nurse >= 0 ? shots[nurse].text : "")}\", the rewind {rewind.Count} shots of {(rewind.Count > 0 ? rewind.Max(s => s.seconds) : 0f):0.00} s at most");
            Assert.AreEqual(8, shots.Count(s => s.text.StartsWith("S") && s.seconds >= 1f), "the stills S1 to S8, one card each");
            Assert.GreaterOrEqual(nurse, 8, "the night nurse after the stills");
            Assert.AreEqual("Hold her still. Somebody worked their last night tonight.", shots[nurse].text, "round 298, take 8");
            Assert.AreEqual(8, rewind.Count, "the rewind runs the eight stills back");
            Assert.IsTrue(rewind.All(s => s.seconds < 0.5f), "fast: a fraction of a second each");
            Assert.That(shots.Sum(s => s.seconds), Is.InRange(18f, 32f), "20 to 30 s (the writer's direction)");
            Assert.IsNull(typeof(LostProp).GetField("restrapIn"), "round 303: no restore in the H1 frame");
            Assert.IsNotNull(softlock.herSpot);
            Assert.IsNotNull(softlock.gurneySpot);
            Assert.IsNotNull(softlock.door);
            Assert.IsNotNull(softlock.spareCapsule);
            Assert.AreEqual("H5", RoomOf(softlock.herSpot.position), "her restore spot is in the airlock");
            Assert.AreEqual("H5", RoomOf(softlock.gurneySpot.position), "the gurney's spot is in the airlock");
        }

        // ── Helpers (Act1Tests.TheSoftlock_ uses them too) ────────────

        public static GameObject Her() => GameObject.FindGameObjectWithTag("Player");

        public static HoldSoftlock Gurney()
        {
            GameObject g = GameObject.Find("Steel_Gurney");
            Assert.IsNotNull(g, "the steel gurney");
            HoldSoftlock s = g.GetComponent<HoldSoftlock>();
            Assert.IsNotNull(s, "the gurney's softlock");
            return s;
        }

        public static string RoomOf(Vector3 p) => GlorifiedBody.Rooms.Room.At(p + Vector3.up * 0.1f)?.id ?? "none";

        public static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        /// <summary>
        /// The airlock ready for the ride: the guards of H3 dead (the world that must stay), the voice heard (it does not start here), the
        /// card in her hand, she at the airlock spot with mk_orzabal, the gurney by her.
        /// </summary>
        public static IEnumerator Prepare(HoldSoftlock softlock, bool toAirlock = true)
        {
            GameObject her = Her();
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (!h.CompareTag("Player") && h.GetComponentInParent<TankController>() == null && RoomOf(h.transform.position) == "H3" && !h.IsDead) h.Kill();
            StoryFlags.Raise(FeedUnlocked);
            StoryFlags.Raise(VoiceHeard);
            Assert.IsTrue(her.GetComponent<ItemInventory>().TryAdd(ItemDefinition.Find("security_card")), "she has the security card");
            her.GetComponent<PsychicPowers>().Select(PowerKind.Telekinesis);
            // The SHORT bar empty: the frame leaves it near full, and a full bar turns the lift press into the short (design §2.8).
            her.GetComponent<PsychicStats>().DebugSetShort(0f);
            if (toAirlock)
            {
                her.GetComponent<TankController>().Teleport(softlock.herSpot.position, softlock.herSpot.eulerAngles.y);
                softlock.PlaceGurney();
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>The card in the reader of the glass door (the Interact key's confirm).</summary>
        public static string OpenTheDoor(HoldSoftlock softlock) => softlock.door.Confirm(Her().GetComponent<Interactor>());

        public static int DeadInH3() => UnityEngine.Object.FindObjectsByType<Health>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Count(h => h.IsDead && !h.CompareTag("Player") && RoomOf(h.transform.position) == "H3");

        /// <summary>The lift press of mk_orzabal on the gurney (the virtual pad).</summary>
        public static IEnumerator Lift(HoldSoftlock softlock)
        {
            GameObject her = Her();
            LockOnController lockOn = her.GetComponent<LockOnController>();
            PsychicPowers powers = her.GetComponent<PsychicPowers>();
            LockOnTargetable target = softlock.GetComponent<LockOnTargetable>();
            lockOn.SetTarget(target);
            yield return null;
            string before = lockOn.TargetName;
            float resultAt = powers.LastResultTime;
            Pad.Start();
            Pad.pad.SetHeld(InputManager.GameAction.Charge, true);
            for (int i = 0; i < 3; i++) { lockOn.SetTarget(target); yield return null; }
            Pad.pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return null;
            yield return null;
            Pad.Stop();
            Debug.Log($"[HoldSoftlockTests] the lift press: the lock {before} then {lockOn.TargetName}, the result '{powers.LastResult}' (new {powers.LastResultTime > resultAt}), " +
                      $"the power {powers.Selected?.kind}, range {powers.Selected?.range:0.0}, {Vector3.Distance(her.transform.position, target.GetLockPoint()):0.00} m, the SHORT {her.GetComponent<PsychicStats>().Short:0}, held {powers.HeldLift != null}, state {GameManager.Instance.CurrentState}");
        }

        /// <summary>The cutscene plays until the restore is done (she and the gurney in the airlock), then it is skipped.</summary>
        public static IEnumerator SkipAfterTheRestore(HoldSoftlock softlock)
        {
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 1, 6f);
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            yield return null;
        }

        public static IEnumerator CloseTheCard()
        {
            yield return new WaitForSecondsRealtime(SoftlockHintCard.GuardSeconds + 0.1f);
            Pad.Start();
            Pad.pad.Tap(InputManager.GameAction.Interact);
            yield return WaitUntil(() => !SoftlockHintCard.IsShown, 2f);
            Pad.Stop();
            yield return null;
        }

        /// <summary>A floor point near the thing in the room with room for her (no solid in her capsule).</summary>
        public static Vector3 FreeSpotNear(Vector3 thing, string room)
        {
            int solid = LayerMask.GetMask("Default");
            foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, new Vector3(1f, 0f, 1f).normalized, new Vector3(-1f, 0f, 1f).normalized, new Vector3(1f, 0f, -1f).normalized, new Vector3(-1f, 0f, -1f).normalized })
                foreach (float r in new[] { 1.3f, 1.7f })
                {
                    Vector3 p = new Vector3(thing.x, 0f, thing.z) + d * r;
                    if (RoomOf(p) != room) continue;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.32f, solid, QueryTriggerInteraction.Ignore)) continue;
                    return p;
                }
            Assert.Fail("no free floor near " + thing);
            return thing;
        }

        /// <summary>The solids the thing's collider cuts at rest (the floor under it does not count).</summary>
        public static List<string> Overlaps(GameObject thing)
        {
            Collider own = thing.GetComponent<Collider>();
            Bounds b = own.bounds;
            Vector3 half = b.extents - new Vector3(0.03f, 0.05f, 0.03f);
            var hits = new List<string>();
            foreach (Collider c in Physics.OverlapBox(b.center + Vector3.up * 0.05f, half, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (c.transform.root != thing.transform.root && !c.transform.IsChildOf(thing.transform) && !c.CompareTag("Player") && c.GetComponentInParent<TankController>() == null) hits.Add(c.name);
            return hits;
        }

        public static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f); // the loading screen's preloads take 30 s, and up to 140 s on a busy PC (2026-12-04)
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the level is in the build (Act1World.BuildAll)");
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.Current != null, 3f);
        }

        /// <summary>The wake (cutscene 01 and the frame) at the load: skipped and freed, so the world's time runs.</summary>
        public static IEnumerator PastTheWake()
        {
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
        }

        public static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }

        /// <summary>The virtual pad as the game's input, driven before every script in the frame.</summary>
        public static class Pad
        {
            public static VirtualPad pad;
            private static GameObject driver;

            public static void Start()
            {
                if (pad != null) return;
                pad = new VirtualPad();
                GameInput.SetBotSource(pad);
                driver = new GameObject("[SoftlockPad]");
                driver.AddComponent<PadDriver>().pad = pad;
            }

            public static void Stop()
            {
                if (pad == null) return;
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
                if (driver != null) UnityEngine.Object.Destroy(driver);
                pad = null;
                driver = null;
            }
        }

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }
    }
}
#endif
