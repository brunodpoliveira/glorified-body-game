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
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The floorplan v2 (2026-11-05, DEMO_PLAN.md §3.4, the writer's map): the twelve new rooms stand in the world with
    /// the doors of the map, a camera each, their name on a sign, and a NavMesh way in; the main way's rooms did not
    /// move; the fixtures of round 30 work (the microwave, the coffee machine, the toilet, the faucet); the head card
    /// of the conference room plays the flashback of cutscene 07b once and raises the flag, the SHORT bar rises a
    /// tenth, the other cards read their name; the voices of U1 say "Encore." when the flag is up.
    /// Batch: tools/unity.sh test playmode FloorplanV2Tests.
    /// </summary>
    public class FloorplanV2Tests
    {

        /// <summary>The wake is done: since the Hold (2026-11-13) she starts in the frame, so the test frees her as the last press would.</summary>
        private static bool Woke()
        {
            // The frame empties every MK bar (round 119); these tests were written for full bars: they get them back once.
            bool held = UnityEngine.Object.FindObjectsByType<GlorifiedBody.Interaction.UprightRestraint>(FindObjectsSortMode.None).Any(r => r.Holding);
            GlorifiedBody.Interaction.UprightRestraint.FreeAll();
            if (held)
            {
                var stats = GameObject.FindGameObjectWithTag("Player")?.GetComponent<GlorifiedBody.Player.PsychicStats>();
                if (stats != null) foreach (GlorifiedBody.Player.PowerKind k in new[] { GlorifiedBody.Player.PowerKind.Blast, GlorifiedBody.Player.PowerKind.Fire, GlorifiedBody.Player.PowerKind.Telekinesis, GlorifiedBody.Player.PowerKind.Domination }) stats.FillMk(k);
            }
            return GlorifiedBody.Saving.StoryFlags.Has("demo_h1_wake");
        }
        private const string World = "Act1"; // the act 1 level (Bruno, 2026-11-21: "make START load Act1 and retire the Demo scene")
        private const string CardFlag = "demo_g12_card";
        private const string FlashbackId = "07b_the_conference_room";

        /// <summary>The rooms behind the doors of each room, as the map draws them. W13's second door is W10 (the built ward has no wall of W8 by W12). Its third door is the drug store W18 (round 510).</summary>
        private static readonly (string id, string[] doors)[] Map =
        {
            ("W13", new[] { "W12", "W10", "W18" }), ("W14", new[] { "W2", "W6" }), ("W15", new[] { "W2" }), ("W16", new[] { "P1" }), ("W17", new[] { "W11" }),
            ("G9b", new[] { "G9", "G19", "G17b" }), // G19's service exit opens into G9b: G9 has no free wall (2026-11-10, the Dining Hall); the shortcut SC1 from G17b (round 598) ("G10", new[] { "G2", "G5" }), ("G11", new[] { "G8", "G15" }), ("G12", new[] { "G5" }), ("G13", new[] { "G2", "G7" }),
            ("G14", new[] { "U1" }), ("G15", new[] { "G11" }), ("G6", new[] { "G5" }), ("G8", new[] { "G5", "G11" }),
        };
        private static readonly string[] NewRooms = { "W13", "W14", "W15", "W16", "W17", "G9b", "G10", "G11", "G12", "G13", "G14", "G15" };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_v2_tests");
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
        public IEnumerator TheTwelveRooms_StandOnTheMap_WithTheirDoors_ACameraEach_TheirSign_AndAWayIn_TheMainWayUnmoved()
        {
            yield return LoadWorld();
            // Act1 (2026-11-21): the doors of the level shut at the start (the W12 to W13 door, the cold room's fire door of §10.5c);
            // the way in is the NavMesh through the open doorway, as Act1Tests.EveryDoorway_HasANavMeshPath opens them.
            foreach (FireDoor d in UnityEngine.Object.FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) d.Open("test", true);
            foreach (LockedDoor d in UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) d.Open(true);
            foreach (GlassDoor d in UnityEngine.Object.FindObjectsByType<GlassDoor>(FindObjectsSortMode.None)) d.Open(true);
            for (int i = 0; i < 10; i++) yield return null; // the carving follows the leaves
            var failures = new List<string>();
            foreach ((string id, string[] doors) in Map)
            {
                Room room = Room.Of(id);
                if (room == null) { failures.Add(id + ": missing"); continue; }
                var expected = new HashSet<string>(doors);
                var actual = new HashSet<string>(room.neighbours);
                if (!expected.SetEquals(actual)) failures.Add($"{id}: doors to {string.Join(",", actual)}, the map says {string.Join(",", expected)}");
                foreach (string other in doors)
                {
                    Room next = Room.Of(other);
                    if (next == null) failures.Add($"{id}: {other} does not exist");
                    else if (!next.IsNeighbour(id)) failures.Add($"{id}: {other} does not list it back");
                }
                if (room.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>().Length == 0) failures.Add(id + ": no camera");
                if (room.transform.Find("[Props]/Sign_Name") == null) failures.Add(id + ": no sign with its name");
                // A way in for the chasers: the NavMesh runs through the doorway from the room behind it (the mesh under a free floor point of each).
                if (!UnityEngine.AI.NavMesh.SamplePosition(FloorPoint(room), out UnityEngine.AI.NavMeshHit here, 1f, UnityEngine.AI.NavMesh.AllAreas)) { failures.Add(id + ": no NavMesh under its floor"); continue; }
                if (!UnityEngine.AI.NavMesh.SamplePosition(FloorPoint(Room.Of(doors[0])), out UnityEngine.AI.NavMeshHit there, 1f, UnityEngine.AI.NavMesh.AllAreas)) { failures.Add(doors[0] + ": no NavMesh under its floor"); continue; }
                var path = new UnityEngine.AI.NavMeshPath();
                // Act1 (2026-11-21): the doorway point (1.2 m inside, as Act1Tests.EveryDoorway_HasANavMeshPath) and the reach of the room's
                // floor from it go to the log, so a failure shows where the mesh stops.
                Vector3 inside = here.position;
                foreach (Room.Exit e in room.exits)
                    if (e.to == doors[0] && UnityEngine.AI.NavMesh.SamplePosition(room.transform.position + e.mouth - e.outward * 1.2f, out UnityEngine.AI.NavMeshHit door, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) { inside = door.position; break; }
                bool middle = UnityEngine.AI.NavMesh.CalculatePath(there.position, here.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                Debug.Log($"[FloorplanV2Tests] {id}: the path from {doors[0]} {there.position} to the point nearest its middle {here.position}: {path.status}, its end {(path.corners.Length > 0 ? path.corners[path.corners.Length - 1].ToString() : "none")}; the doorway point {inside}");
                if (!middle)
                {
                    Debug.Log($"[FloorplanV2Tests] {id}: {Reach(room, inside)}");
                    failures.Add($"{id}: no NavMesh way in from {doors[0]} ({path.status})");
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
            // The main way did not move (Bruno: "the main way does not change").
            foreach ((string id, Vector4 rect) in new[]
            {
                ("H1", new Vector4(25, 33, 31, 38)), // 4 m east since 2026-11-15 (H2b, Bruno) ("H9", new Vector4(1, 14, 7, 19)), ("W2", new Vector4(0, 11, 24, 14)), ("W5", new Vector4(0, -9, 3, 11)), ("W9", new Vector4(3, -10, 17, -2)),
                ("W11", new Vector4(3, -18, 13, -10)), ("W12", new Vector4(13, -14, 17, -10)), ("G1", new Vector4(0, 0, 5, 5)), ("G2", new Vector4(10, 0, 35, 6)), // round 510: the concourse gave its west 5 m to the gallery G20
                ("G5", new Vector4(12, -16, 28, 0)), ("G9", new Vector4(28, -16, 34, -9)), ("U1", new Vector4(14, -33, 26, -21)), // round 510: 5 m south, the dust tunnel U0 between it and G5
            })
                Assert.AreEqual(rect, Room.Of(id).rect, id + " stands where it stood");
            Assert.AreEqual(80, Room.All.Count, "the patient wing P0 to P5, the tops E1, E5, G12, E2, E3 and E4 and the records floor T2b (round 778: 13 rooms; the old conference room is the open offices G25), the computer room W8b (rounds 569 to 572), the forecourt R1b (2026-12-07), the bathrooms G22 and G23 and the clinic G24 (round 610), the four pace rooms G20, W18, G21 and U0 (round 510), the main entrance G13b (2026-11-14), the Hold (H1 to H9, H2b and H3b of 2026-11-15, and the tube HT, map v3, 2026-11-13) in place of W1 and W1B, 38 more rooms, the stair, the brain sector B1 with its door B2 (2026-11-09), the Dining Hall G18 and its kitchen G19, the halon room G17 and G17b (2026-11-10)");
        }

        [UnityTest]
        public IEnumerator G12_TheHeadCard_PlaysTheFlashbackOnce_TheShortRises_ThenItReadsItsName_TheOthersReadTheirs()
        {
            yield return LoadWorld();
            yield return SkipTheWake();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Room g12 = Room.Of("G12");
            NameCard head = g12.transform.Find("[Props]/Card_Head").GetComponent<NameCard>();
            Assert.IsNotNull(head.flashback, "the head card carries the flashback");
            Assert.AreEqual(FlashbackId, head.flashback.cutsceneId);
            Assert.AreEqual(9, head.flashback.shots.Length, "F0 to F5 as black and text cards");
            float seconds = head.flashback.shots.Sum(s => s.seconds);
            Assert.That(seconds, Is.InRange(12f, 15f), "twelve to fifteen seconds");
            Assert.IsNotNull(head.flashback.shots[0].sound, "F0: gravel under tyres, a car door");
            Assert.IsTrue(head.flashback.shots.Where(s => !string.IsNullOrEmpty(s.text)).All(s => s.speaker == ""), "the French lines carry no speaker name");
            CollectionAssert.AreEqual(new[] { "Encore.", "Un. Deux. Trois.", "Elle ne pleure pas.", "Pas elle. L'autre." }, head.flashback.shots.Where(s => !string.IsNullOrEmpty(s.text)).Select(s => s.text).ToArray());

            StandBefore(lucy, g12, head.Point);
            yield return null;
            var hands = lucy.GetComponent<Interactor>();
            Assert.AreSame(head, hands.FindFocus(), "the Interact key reaches the head card");
            Assert.AreEqual(InteractKind.Act, head.KindFor(hands), "the first press plays");
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.DebugSet(stats.Nalcon, 50f);
            float before = stats.Short;
            int played = CutscenePlayer.Played;
            Assert.AreEqual("card:flashback", head.Confirm(hands));
            Assert.IsTrue(StoryFlags.Has(CardFlag), "the flag goes up at the first press");
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 5f);
            Assert.AreEqual(FlashbackId, CutscenePlayer.Current, "the flashback plays");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsNotNull(GameAudio.LastClip, "a sound");
            Assert.AreEqual("cs07b_f0", GameAudio.LastClip.name, "the gravel runs under the black");
            CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 8f);
            yield return null;
            yield return null;
            Assert.That(stats.Short - before, Is.InRange(9f, 10.01f), "the SHORT bar rises a tenth (PROPOSED)");
            Assert.AreEqual(played + 1, CutscenePlayer.Played);
            Assert.AreEqual(InteractKind.Message, head.KindFor(hands), "the second press shows the card only");
            Assert.AreEqual("DE HOMEM-CRISTO", head.TextFor(hands));
            Assert.AreEqual("card:DE HOMEM-CRISTO", head.Confirm(hands));
            Assert.AreEqual(played + 1, CutscenePlayer.Played, "no second flashback");
            NameCard colton = g12.transform.Find("[Props]/Card_Colton").GetComponent<NameCard>();
            Assert.AreEqual(InteractKind.Message, colton.KindFor(hands));
            Assert.AreEqual("COLTON", colton.TextFor(hands), "the other cards read as one line each");
            Assert.AreEqual(NameCard.FaceDown, g12.transform.Find("[Props]/Card_Down_A").GetComponent<NameCard>().TextFor(hands));
            Assert.IsTrue(Room.Of("U1").transform.Find("[Story]/Gate_Encore").GetComponent<FlagGate>().Showing, "the voices of U1 hear the flag");
        }

        [UnityTest]
        public IEnumerator TheFixtures_TheMicrowaveDings_TheCoffeeFills_TheToiletFlushesAndTheHiderAnswersOnce_TheFaucetRunsUntilSheLeaves()
        {
            yield return LoadWorld();
            yield return SkipTheWake();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            var hands = lucy.GetComponent<Interactor>();
            Assert.AreEqual(17, UnityEngine.Object.FindObjectsByType<Fixture>(FindObjectsSortMode.None).Length, "W4 3 (the shower tap of round 399), W6 2, W15 3, G6 2, G10 2, G11 3, G15 2: 17 fixtures");

            // The microwave of W15: the light while it runs, then the ding.
            Fixture microwave = Of("W15", Fixture.Kind.Microwave);
            StandBefore(lucy, Room.Of("W15"), microwave);
            yield return null;
            Assert.AreSame(microwave, hands.FindFocus(), "the Interact key reaches the microwave");
            microwave.runSeconds = 1.5f;
            // The dings so far: another test of the run may have run a microwave (Act1PlayFixesTests, round 553); Dings is static.
            int dings = Fixture.Dings, dingSounds = GameAudio.PlayedCount(Fixture.DingKey);
            Assert.AreEqual("fixture:microwave", microwave.Confirm(hands));
            Assert.IsTrue(microwave.Running && microwave.shown.activeSelf, "the light is on");
            Assert.IsTrue(GameAudio.PlayedCount(Fixture.HumKey) > 0, "the hum");
            Assert.AreEqual("fixture:busy:" + microwave.name, microwave.Confirm(hands), "a second press waits");
            yield return new WaitForSeconds(2.2f);
            Assert.IsFalse(microwave.Running, "it stops after its seconds");
            Assert.IsFalse(microwave.shown.activeSelf, "the light is off");
            Assert.AreEqual(dings + 1, Fixture.Dings, "it dings");
            Assert.AreEqual(dingSounds + 1, GameAudio.PlayedCount(Fixture.DingKey));

            // The coffee machine of G11: the cup fills, she drinks, nothing changes.
            Fixture coffee = Of("G11", Fixture.Kind.Coffee);
            StandBefore(lucy, Room.Of("G11"), coffee);
            yield return null;
            Assert.AreSame(coffee, hands.FindFocus(), "the Interact key reaches the coffee machine");
            float empty = coffee.moving.localScale.y;
            Health health = lucy.GetComponentInChildren<Health>();
            float hp = health.CurrentHealth;
            Assert.AreEqual("fixture:coffee", coffee.Confirm(hands));
            yield return new WaitForSeconds(2f);
            Assert.Greater(coffee.moving.localScale.y, empty + 0.02f, "the coffee rises in the cup");
            yield return WaitUntil(() => !coffee.Running, Fixture.FillSeconds + Fixture.DrinkSeconds + 3f);
            Assert.IsFalse(coffee.Running);
            Assert.AreEqual(empty, coffee.moving.localScale.y, 0.001f, "the cup is empty again");
            Assert.AreEqual(hp, health.CurrentHealth, "nothing changes (L9: ORAL INTAKE: NONE)");

            // The toilet of G6: the flush, and the hider answers it once. The hider whispers on its own every 7 s: the answer comes within a second of the flush.
            Fixture toilet = Of("G6", Fixture.Kind.Toilet);
            CivilianBrain hider = Room.Of("G6").GetComponentInChildren<CivilianBrain>();
            Assert.IsTrue(hider != null && hider.Hides, "the clerk hides in G6");
            StandBefore(lucy, Room.Of("G6"), toilet);
            yield return new WaitForSeconds(1.2f);
            Assert.AreSame(toilet, hands.FindFocus(), "the Interact key reaches the toilet");
            int said = Bark.CountOf(hider.gameObject);
            Assert.AreEqual("fixture:toilet", toilet.Confirm(hands));
            Assert.IsTrue(GameAudio.PlayedCount(Fixture.FlushKey) > 0, "the flush");
            yield return WaitUntil(() => Bark.CountOf(hider.gameObject) > said, 1.5f);
            Assert.AreEqual(said + 1, Bark.CountOf(hider.gameObject), "the hider answers");
            Assert.AreEqual("Occupied.", hider.GetComponent<Bark>().Shown);
            Assert.IsTrue(toilet.Answered);
            yield return WaitUntil(() => !toilet.Running, Fixture.FlushSeconds + 1f);
            said = Bark.CountOf(hider.gameObject);
            toilet.Confirm(hands);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(said, Bark.CountOf(hider.gameObject), "the hider answers once");

            // The faucet of G15: it runs until she leaves the room.
            Fixture faucet = Of("G15", Fixture.Kind.Faucet);
            StandBefore(lucy, Room.Of("G15"), faucet);
            yield return null;
            Assert.AreSame(faucet, hands.FindFocus(), "the Interact key reaches the faucet");
            Assert.AreEqual("fixture:faucet_on", faucet.Confirm(hands));
            Assert.IsTrue(faucet.Running && faucet.shown.activeSelf, "the water runs");
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(faucet.Running, "it keeps running while she is in the room");
            Assert.AreEqual("fixture:faucet_off", faucet.Confirm(hands), "a second press turns it off");
            Assert.AreEqual("fixture:faucet_on", faucet.Confirm(hands));
            lucy.GetComponent<TankController>().Teleport(FloorPoint(Room.Of("G11")), 0f);
            yield return WaitUntil(() => !faucet.Running, 2f);
            Assert.IsFalse(faucet.Running, "she left the room: it stops");
            Assert.IsFalse(faucet.shown.activeSelf);
        }

        [UnityTest]
        public IEnumerator U1_TheVoices_SayEncore_OnlyWhenSheReadTheCard()
        {
            yield return LoadWorld();
            yield return SkipTheWake();
            FlagGate gate = Room.Of("U1").transform.Find("[Story]/Gate_Encore").GetComponent<FlagGate>();
            Assert.IsFalse(gate.Showing, "the flag is down: the line waits off");
            Assert.IsFalse(gate.transform.Find("Trigger_U1_Encore").gameObject.activeSelf, "its trigger is off");
            StoryFlags.Raise(CardFlag);
            yield return null;
            Assert.IsTrue(gate.Showing && gate.transform.Find("Trigger_U1_Encore").gameObject.activeSelf, "the flag is up: the line is in the voices");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<TankController>().Teleport(Room.Of("U1").transform.position + new Vector3(20f, 0f, -30.5f), 180f); // the trigger of DemoPublic (round 510: U1 5 m south)
            yield return WaitUntil(() => SubtitleService.Lines.Any(l => l.Text == "Encore."), 15f);
            Assert.IsTrue(SubtitleService.Lines.Any(l => l.Text == "Encore."), "\"Encore.\" among the voices of the night");
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "X1", 60f);
        }

        // ── Helpers ───────────────────────────────────────────────────

        private static Fixture Of(string roomId, Fixture.Kind kind) => Room.Of(roomId).GetComponentsInChildren<Fixture>().First(f => f.kind == kind);

        /// <summary>Lucy 0.9 m in front of the fixture (its forward is the way it faces), looking at it.</summary>
        private static void StandBefore(GameObject lucy, Room room, Fixture fixture)
        {
            Vector3 at = fixture.transform.position + fixture.transform.forward * 0.9f;
            at.y = room.BaseY;
            float yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(fixture.Point - at, Vector3.up)).eulerAngles.y;
            lucy.GetComponent<TankController>().Teleport(at, yaw);
        }

        /// <summary>
        /// Lucy 1.3 m from the head card, facing it. Round 778: the room is on tower 1 with a quarter turn, the table runs north to
        /// south and its head is the north end. She stands north-west of that end, between the head chair and the first side chair.
        /// </summary>
        private static void StandBefore(GameObject lucy, Room room, Vector3 point)
        {
            Vector3 at = point + new Vector3(-0.9f, 0f, 0.9f);
            at.y = room.BaseY;
            float yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(point - at, Vector3.up)).eulerAngles.y;
            lucy.GetComponent<TankController>().Teleport(at, yaw);
        }

        private static IEnumerator SkipTheWake()
        {
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke() && !CutscenePlayer.IsPlaying, 10f);
            yield return null;
        }

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 30f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the act 1 level is in the build (Act1World.BuildAll)");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
        }

        /// <summary>The floor points of the room (0.5 m apart, on the mesh) and how many a path from the point reaches (a read-only check).</summary>
        private static string Reach(Room room, Vector3 from)
        {
            int onMesh = 0, reached = 0;
            var unreached = new List<string>();
            for (float x = room.rect.x + 0.25f; x < room.rect.z; x += 0.5f)
                for (float z = room.rect.y + 0.25f; z < room.rect.w; z += 0.5f)
                {
                    Vector3 p = room.transform.position + new Vector3(x, 0f, z);
                    if (!UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 0.2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    onMesh++;
                    var path = new UnityEngine.AI.NavMeshPath();
                    if (UnityEngine.AI.NavMesh.CalculatePath(from, hit.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) reached++;
                    else if (unreached.Count < 12) unreached.Add($"({p.x:0.0},{p.z:0.0})");
                }
            return $"{onMesh} floor points on the mesh, {reached} reached from the doorway; not reached: {string.Join(" ", unreached)}";
        }

        /// <summary>A floor point of the room clear of its props, nearest its middle.</summary>
        private static Vector3 FloorPoint(Room room)
        {
            int solid = LayerMask.GetMask("Default");
            Vector3 c = room.Centre;
            for (float r = 0f; r < 20f; r += 0.5f)
                for (int k = 0; k < 8; k++)
                {
                    Vector3 top = new Vector3(c.x + Mathf.Cos(k * Mathf.PI / 4f) * r, room.BaseY + 2.5f, c.z + Mathf.Sin(k * Mathf.PI / 4f) * r);
                    if (!room.Contains(new Vector3(top.x, room.BaseY, top.z), -0.5f)) continue;
                    if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 10f, solid, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.point.y > room.BaseY + 0.3f) continue; // the top of a desk or a table is no floor
                    if (Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.5f, 0.35f, solid, QueryTriggerInteraction.Ignore)) continue;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(hit.point, out _, 0.3f, UnityEngine.AI.NavMesh.AllAreas)) continue; // Act1: a prop with no collider carves the mesh
                    return hit.point;
                }
            return c;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
