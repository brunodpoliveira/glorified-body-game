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
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The demo in greybox (2026-10-31, Bruno: "create the floor 2 and 1 of the demo in greybox"), one world scene since
    /// 2026-11-02 (Bruno: "i want all the map to be built and loaded up in one go"): the world loads once with every room,
    /// the cameras frame every floor point, the rooms behind the doorways exist, her room changes at a doorway with no
    /// scene load, the far rooms are not drawn, she walks down the stair to floor 1, a RETRY puts her at the doorway of
    /// her room; the story starts in the Hold (H1); the end beat in U1 shows the bulletin and goes back to the menu.
    /// The world: the act 1 level, Act1.unity (Act1World.BuildAll; the Demo scene until 2026-11-21). Batch: tools/unity.sh test playmode DemoTests.
    /// </summary>
    public class DemoTests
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
        private static readonly string[] Rooms = { "H1", "H2", "H2b", "H3", "H3b", "H4", "H5", "HT", "H6", "H7", "H8", "H9", "W2", "W3", "W4", "W5", "W6", "W7", "W8", "W8b", "W9", "W10", "W11", "W12", "W13", "W14", "W15", "W16", "W17", "S1",
            "G1", "G2", "G3", "G4", "G5", "G6", "G7", "G8", "G9", "G9b", "G10", "G11", "G12", "G13", "G13b", "G14", "G15", "G16", "X1", "R1", "R1b", "R2", "R3", "U1", "B1", "B2", "G18", "G19", "G17b", "G17", "G20", "W18", "G21", "U0", "G22", "G23", "G24", "P0", "P1", "P2", "P3", "P4", "P5", "E1", "E5", "E2", "E3", "E4", "T2b", "G25" }; // the floorplan v2 (2026-11-05), the brain sector (2026-11-09), the Dining Hall and the halon room (2026-11-10), the four pace rooms (round 510), the bathrooms G22 and G23 and the clinic G24 (round 610)
        private static readonly string[] MainWay = { "H1", "H2", "H2b", "H3", "H5", "HT", "H6", "H7", "H8", "H9", "W2", "W5", "W7", "W8", "W9", "W11", "W9", "W12", "S1", "G1", "G20", "G2", "G5", "G9", "G5", "U0", "U1" }; // round 510: the gallery G20 between G1 and G2, the dust tunnel U0 between G5 and U1

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_demo_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // The W1 wake is a cutscene now (2026-11-02): a test that ends in it must not leave it to the next test.
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheWorld_LoadsOnce_EveryRoom_ItsCamerasFrameItsFloor_AndItsNeighboursExist()
        {
            yield return LoadWorld();
            Assert.AreEqual(Rooms.Length, GlorifiedBody.Rooms.Room.All.Count, "every room of both floors and the stair in one scene");
            Assert.AreEqual(1, GameObject.FindGameObjectsWithTag("Player").Length, "one Lucy");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<FixedCameraDirector>(FindObjectsSortMode.None).Length, "one camera director");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.type == LightType.Directional), "no sun indoors (Act1Art, the standing pick; the Demo scene had one sun)");
            Assert.AreEqual(0, GlorifiedBody.Enemy.EnemySpawn.Missing, "every figure's prefab is there");
            var failures = new List<string>();
            foreach (string id in Rooms)
            {
                GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of(id);
                if (room == null) { failures.Add(id + ": missing"); continue; }
                if (room.GetComponentsInChildren<FixedCamera>().Length == 0) failures.Add(id + ": no camera");
                foreach (string n in room.neighbours)
                {
                    GlorifiedBody.Rooms.Room other = GlorifiedBody.Rooms.Room.Of(n);
                    if (other == null) failures.Add($"{id}: a doorway to {n}, a room that does not exist");
                    else if (!other.IsNeighbour(id)) failures.Add($"{id}: {n} does not list it back");
                }
            }
            FixedCameraDirector director = UnityEngine.Object.FindFirstObjectByType<FixedCameraDirector>();
            CameraCoverage.Report report = CameraCoverage.Check(director, CameraCoverage.GameRoomNear, false);
            Debug.Log($"[DemoTests] the world: {report.Uncovered.Count} of {report.Total} floor points out of frame");
            if (report.Uncovered.Count > 0) failures.Add(report.ToString()); // no blind spot (Bruno, 2026-10-31)
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator TheMainWay_FromH1_ToU1_ChangesHerRoom_WithNoSceneLoad_AndCullsTheFarRooms()
        {
            yield return LoadWorld();
            int loads = 0;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> count = (scene, mode) => loads++;
            SceneManager.sceneLoaded += count;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            var tank = lucy.GetComponent<TankController>();
            StoryFlags.Raise("hold_tube_out"); // the main way crosses the tube of the Hold after EXTEND
            yield return null;
            try
            {
                foreach (string id in MainWay)
                {
                    GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of(id);
                    tank.Teleport(FloorPoint(room), 0f);
                    yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == id, 3f);
                    Assert.AreEqual(id, GlorifiedBody.Rooms.RoomTracker.CurrentId, "her room");
                    Assert.IsTrue(GlorifiedBody.Rooms.RoomTracker.WasIn(id));
                    yield return null; // the camera cut of the new room
                    yield return null;
                    // Drawn: her room, and the rooms the camera sees (2026-11-07, RoomSight).
                    FixedCamera cam = FixedCameraDirector.Instance.Current;
                    foreach (GlorifiedBody.Rooms.Room other in GlorifiedBody.Rooms.Room.All)
                    {
                        Renderer floor = other.transform.Find("[Room]")?.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.EndsWith("Floor"));
                        if (floor == null) continue;
                        // Round 549: a renderer off for another reason than the room cull is not this check's (a greybox floor an art model
                        // replaces). And the camera's own sight (CameraSight, round 512) hides the parts of a seen room it cannot see: from
                        // Cam_H2_02, H6 is seen but not its floor. The room cull is what this check is about.
                        if (!floor.enabled && !GlorifiedBody.Rooms.RoomTracker.Instance.Culls(floor)) continue;
                        CameraSight sight = cam != null ? cam.GetComponent<CameraSight>() : null;
                        if (CameraSight.Enabled && sight != null && (sight.hidden.Contains(floor) || sight.shadowOnly.Contains(floor))) continue;
                        bool drawn = other == room || (cam != null && cam.sees.Length > 0 ? cam.sees.Contains(other.id) : room.IsNeighbour(other.id));
                        Assert.AreEqual(drawn, floor.enabled, $"in {id}: the floor of {other.id} is {(drawn ? "drawn" : "culled")}");
                    }
                }
            }
            finally { SceneManager.sceneLoaded -= count; }
            Assert.AreEqual(0, loads, "no scene loads between the rooms");
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator TheFireDoors_StandAtTheChokepoints_TheirLeversInTheRooms_TheirLeavesInTheWall()
        {
            // Bruno, 2026-11-03: fire doors "in selected chokepoints"; his pick: W2 to W5, W5 to W7, G2 to G5.
            yield return LoadWorld();
            var names = GlorifiedBody.Interaction.FireDoor.All.Select(d => d.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "FireDoor_G12_G17", "FireDoor_G16_G4", "FireDoor_G17b_G17", "FireDoor_G17b_G9b", "FireDoor_G18_G10", "FireDoor_G2_G5", "FireDoor_G9b_G19", "FireDoor_H2_H2b", "FireDoor_H2b_H3", "FireDoor_H3b_H4", "FireDoor_H7_H8", "FireDoor_H8_H9", "FireDoor_P0_G24", "FireDoor_P1_W16", "FireDoor_W11_W12", "FireDoor_W2_W5", "FireDoor_W5_W7", "FireDoor_W5_W9", "FireDoor_W6_W14" }, names, "the fire doors (the Hold: H2 to the stores the runner's door, the stores to H3 the guard post opens it, the scrub room to H4 the theater's door that shuts behind her, H7 to H8, H8 to H9 the hidden door; W5 to W9: the route switch, §10.5; G19 to G9b: the service exit; G17: the halon door, §10.4; the shortcuts S1 G17 to G12 and S3 W14 to W6, and SC1 to SC4 of round 598; Act1: W11 to W16, the cold room's door with its lever in W11, §10.5c)");
            var failures = new List<string>();
            int solid = LayerMask.GetMask("Default");
            foreach (GlorifiedBody.Interaction.FireDoor door in GlorifiedBody.Interaction.FireDoor.All)
            {
                // Shut at the start: the runner's door and the guard post's door (H2, the stores, H3), the hidden door H8 to H9, the service exit. The others stand open.
                if (door.name == "FireDoor_H2_H2b" || door.name == "FireDoor_H2b_H3" || door.name == "FireDoor_H8_H9" || door.name == "FireDoor_G9b_G19" || door.name == "FireDoor_G12_G17" || door.name == "FireDoor_W6_W14" || door.name == "FireDoor_P0_G24" || Round598Shortcut(door.name)) door.Open("test", instant: true); // the wing door (round 778): shut until the Dining Hall falls
                if (door.Current != GlorifiedBody.Interaction.FireDoor.State.Open) failures.Add(door.name + ": not open at the start");
                var rooms = new HashSet<string>();
                foreach (GlorifiedBody.Interaction.DoorLever lever in door.GetComponentsInChildren<GlorifiedBody.Interaction.DoorLever>())
                {
                    Vector3 front = lever.transform.position + lever.transform.forward * 0.3f;
                    GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.At(new Vector3(front.x, door.transform.position.y + 0.1f, front.z));
                    if (room == null) failures.Add($"{door.name}/{lever.name}: in no room");
                    else rooms.Add(room.id);
                    if (Physics.Linecast(front, lever.transform.position + lever.transform.forward * 0.05f, solid, QueryTriggerInteraction.Ignore)) failures.Add($"{door.name}/{lever.name}: buried");
                }
                int sides = door.name == "FireDoor_P0_G24" || door.name == "FireDoor_G17b_G17" || door.name == "FireDoor_H2_H2b" || door.name == "FireDoor_H2b_H3" || door.name == "FireDoor_H3b_H4" ? 0 : door.name == "FireDoor_W5_W9" || door.name == "FireDoor_G9b_G19" || door.name == "FireDoor_H8_H9" || door.name == "FireDoor_G12_G17" || door.name == "FireDoor_W6_W14" || door.name == "FireDoor_P1_W16" || Round598Shortcut(door.name) ? 1 : 2; // one lever (Act1: the cold room's lever in W11): the route switch (W9 side), the service exit (G19 side), the hidden door (H8 side), the shortcuts (G17 side, W14 side); none: the halon door, the runner's door, the guard post's door, the theater's door
                if (rooms.Count != sides) failures.Add($"{door.name}: its levers in {rooms.Count} rooms ({string.Join(",", rooms)})");
                // The open leaf lies in its wall pocket: a line to it from each side meets the wall.
                Vector3 leafCentre = door.leaf.position + Vector3.up * 1.1f;
                foreach (float side in new[] { -1f, 1f })
                    if (!Physics.Linecast(leafCentre + door.outward * side * 1f, leafCentre, solid, QueryTriggerInteraction.Ignore))
                        failures.Add($"{door.name}: the open leaf shows on the {(side > 0 ? "outer" : "inner")} side");
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        // ── The shortcut doors (2026-11-14, rounds 147 and 148; Bruno: "build them"). Round 598: SC1 to SC4 (Act1Shortcuts) ──

        private static bool Round598Shortcut(string name) => name == "FireDoor_G17b_G9b" || name == "FireDoor_G18_G10" || name == "FireDoor_G16_G4" || name == "FireDoor_W11_W12";

        [UnityTest]
        public IEnumerator TheShortcuts_S1AndS3_ShutAtTheStart_OpenOnlyFromTheFarSide_AndNoKickBreaksThem()
        {
            yield return LoadWorld();
            Interactor hands = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            foreach ((string name, string a, string b, string barRoom, string flag) in new[]
            {
                ("FireDoor_G12_G17", "G25", "G17", "G17", "demo_g17_burned"), // S1: after the halon room, a bar on the G17 side
                ("FireDoor_W6_W14", "W6", "W14", "W14", ""),                   // S3: from the code of the W14 TV to the lockers
                ("FireDoor_G17b_G9b", "G17b", "G9b", "G17b", ""),              // SC1 (round 598): after the halon room, back to the G9 save
                ("FireDoor_G18_G10", "G18", "G10", "G18", ""),                 // SC2: after the Dining Hall, out to G10
                ("FireDoor_G16_G4", "G16", "G4", "G16", ""),                   // SC3: after the gap, into the chapel
                ("FireDoor_W11_W12", "W11", "W12", "W11", ""),                 // SC4: after the cold room, straight to the stairs
            })
            {
                GlorifiedBody.Rooms.Room ra = GlorifiedBody.Rooms.Room.Of(a), rb = GlorifiedBody.Rooms.Room.Of(b);
                Assert.IsTrue(ra.exits.Any(e => e.to == b) && rb.exits.Any(e => e.to == a), $"{name}: a doorway between {a} and {b}");
                var door = GlorifiedBody.Interaction.FireDoor.All.FirstOrDefault(d => d.name == name);
                Assert.IsNotNull(door, name);
                Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Jammed, door.Current, $"{name}: shut at the start");
                Assert.IsFalse(door.canBreak, $"{name}: no kick breaks it");
                var levers = door.GetComponentsInChildren<GlorifiedBody.Interaction.DoorLever>();
                Assert.AreEqual(1, levers.Length, $"{name}: one bar");
                // The bar is the final pull station P40a, not the grey plate and the red stick, and it is unlit as every interactable (2026-12-07).
                Transform station = levers[0].transform.Find("Alarm_Model");
                Assert.IsNotNull(station, $"{name}: the bar is the final pull station");
                Assert.IsFalse(levers[0].transform.Find("Plate").GetComponent<Renderer>().enabled, $"{name}: the placeholder plate is hidden");
                foreach (Renderer r in station.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials)
                        Assert.AreEqual("Universal Render Pipeline/Unlit", m.shader.name, $"{name}: {r.name} ({m.name}) is unlit, as every interactable");
                Vector3 front = levers[0].transform.position + levers[0].transform.forward * 0.3f;
                Assert.AreEqual(barRoom, GlorifiedBody.Rooms.Room.At(new Vector3(front.x, ra.BaseY + 0.1f, front.z))?.id, $"{name}: the bar is on the {barRoom} side");
                if (flag != "")
                {
                    Assert.IsFalse(levers[0].Available, $"{name}: the bar does nothing before {flag} (the horn seals the server room)");
                    StoryFlags.Raise(flag);
                }
                Assert.IsTrue(levers[0].Available, $"{name}: the bar works");
                Assert.AreEqual("opened:" + name, levers[0].Confirm(hands));
                yield return new WaitForSeconds(door.slideSeconds + 0.2f);
                Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Open, door.Current, $"{name}: open");
                Vector3 mid = door.transform.position + Vector3.up * 1.1f;
                bool shut = Physics.Linecast(mid - door.outward * 1f, mid + door.outward * 1f, out RaycastHit block, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
                Assert.IsFalse(shut, $"{name}: the way through is clear ({(shut ? block.collider.name : "")})");
            }
        }

        // ── The halon room (2026-11-10: DEMO_PLAN §10.4, CANON round 39; Bruno: "create the halon room now") ──

        [UnityTest]
        public IEnumerator TheHalonRoom_G17_OffFacilities_TheWallHidesTheCage_TheLogsInTheirRooms()
        {
            yield return LoadWorld();
            GlorifiedBody.Rooms.Room g17 = GlorifiedBody.Rooms.Room.Of("G17"), g17b = GlorifiedBody.Rooms.Room.Of("G17b");
            Assert.IsNotNull(g17, "G17, the server room");
            Assert.IsNotNull(g17b, "G17b, the room beside it, with the lockout cabinet");
            Assert.IsTrue(GlorifiedBody.Rooms.Room.Of("G19").exits.Any(e => e.to == "G17b"), "off the kitchen");
            Assert.IsTrue(g17b.exits.Any(e => e.to == "G17"));

            HalonSystem halon = UnityEngine.Object.FindAnyObjectByType<HalonSystem>();
            Assert.AreEqual(HalonSystem.State.Idle, halon.Current);
            Assert.IsTrue(halon.wall.IsHeavy && !halon.wall.IsProp, "a heavy wall: no lift, and the lock takes it");
            Assert.AreEqual("ARMED", halon.PanelShown);
            Assert.IsFalse(halon.cage.activeInHierarchy, "the cage hides behind the boxes");
            Assert.AreEqual(0, halon.door.GetComponentsInChildren<DoorLever>().Length, "no lever: the horn seals it");

            var pickups = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string RoomOfItem(string id) => pickups.FirstOrDefault(p => p.item != null && p.item.itemId == id)?.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id ?? "none";
            Assert.AreEqual("G17b", RoomOfItem("l15_facilities_memo"));
            Assert.AreEqual("G12", RoomOfItem("l16_counsel_note"));
            Assert.AreEqual("G17", RoomOfItem("l17_health_note"));
            Assert.AreEqual("G17", RoomOfItem("l18_stock_ledger"));
            Assert.AreEqual(4, halon.cage.GetComponentsInChildren<ItemPickup>(true).Count(p => p.item != null && p.item.kind != ItemKind.Log), "one of each power, one second wind (§10.4; Bruno, 2026-11-10)");
        }

        [UnityTest]
        public IEnumerator TheHalon_LockoutFirst_ThePartCircleOnlyFlashes_TheFullOneBurnsTheBoxes_NoHorn()
        {
            (HalonSystem halon, PsychicPowers powers) = default((HalonSystem, PsychicPowers));
            yield return InG17(r => (halon, powers) = r);
            StoryFlags.Raise("halon_lockout");
            powers.FireAt(powers.Selected, 0.5f, halon.wall);
            yield return null;
            Assert.AreEqual(HalonSystem.State.Idle, halon.Current, "a part circle only flashes (the rule of mk_erebus)");
            powers.FireAt(powers.Selected, 1f, halon.wall);
            yield return null;
            Assert.AreEqual(HalonSystem.State.Burning, halon.Current, "a full circle lights the boxes");
            Assert.IsFalse(halon.HornOn, "the lockout: no horn");
            Assert.AreEqual(FireDoor.State.Open, halon.door.Current, "the door stays open");
            Assert.IsTrue(halon.flames.activeInHierarchy, "the fire");
            yield return WaitUntil(() => halon.Current == HalonSystem.State.Burned, HalonSystem.BurnSeconds + 3f);
            Assert.IsFalse(halon.boxes.activeInHierarchy, "the boxes are gone");
            Assert.IsTrue(halon.cage.activeInHierarchy, "the cage shows");
            // She reaches the cage: a free place on the floor in front of its shelf, and every item in its range from there.
            Physics.SyncTransforms();
            Vector3 shelf = halon.cage.transform.parent.Find("Reserve_Cage/Cage_Shelf").position;
            Vector3 stand = new Vector3(shelf.x, GlorifiedBody.Rooms.Room.Of("G17").BaseY, shelf.z + 0.9f);
            Debug.Log($"[DemoTests] halon stand {stand}, shelf {shelf}: in the way {string.Join(", ", Physics.OverlapCapsule(stand + Vector3.up * 0.4f, stand + Vector3.up * 1.4f, 0.3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore).Select(c => PathOf(c.transform) + " " + c.bounds.center))}");
            Assert.IsFalse(Physics.CheckCapsule(stand + Vector3.up * 0.4f, stand + Vector3.up * 1.4f, 0.3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore), "room to stand where the boxes were");
            foreach (ItemPickup item in halon.cage.GetComponentsInChildren<ItemPickup>())
            {
                Vector3 flat = item.transform.position - (stand + Vector3.up * 1f);
                Assert.Less(flat.magnitude, item.range, $"{item.name} within her reach from there");
            }
            Assert.IsTrue(StoryFlags.Has("demo_g17_burned"));
        }

        [UnityTest]
        public IEnumerator TheHalon_TheHornSealsTheDoor_AndAbortOpensIt()
        {
            (HalonSystem halon, PsychicPowers powers) = default((HalonSystem, PsychicPowers));
            yield return InG17(r => (halon, powers) = r);
            powers.FireAt(powers.Selected, 1f, halon.wall);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(HalonSystem.State.Horn, halon.Current);
            Assert.IsTrue(halon.HornOn, "the horn");
            Assert.AreEqual(FireDoor.State.Jammed, halon.door.Current, "the door seals");
            Assert.Greater(halon.SecondsLeft, 27f, "30 s");
            StringAssert.StartsWith("DISCHARGE IN", halon.PanelShown);
            HalonAbort abort = UnityEngine.Object.FindAnyObjectByType<HalonAbort>();
            Assert.AreEqual("halon_abort", abort.Confirm(GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>()));
            Assert.IsFalse(halon.HornOn, "ABORT stops it");
            Assert.AreEqual(FireDoor.State.Open, halon.door.Current, "the door opens");
            yield return WaitUntil(() => halon.Current == HalonSystem.State.Burned, HalonSystem.BurnSeconds + 3f);
            Assert.IsTrue(halon.cage.activeInHierarchy, "the boxes burn, the cage shows");
        }

        [UnityTest]
        public IEnumerator TheHalon_NoAbort_TheHalonComes_AndSheGoesUnder()
        {
            (HalonSystem halon, PsychicPowers powers) = default((HalonSystem, PsychicPowers));
            yield return InG17(r => (halon, powers) = r);
            Health health = powers.GetComponent<Health>();
            health.SetInvulnerable(false);
            health.SetRuntimeInvulnerable(false);
            powers.FireAt(powers.Selected, 1f, halon.wall);
            yield return WaitUntil(() => halon.Current == HalonSystem.State.Discharged, HalonSystem.DischargeSeconds + 3f);
            Assert.AreEqual(HalonSystem.State.Discharged, halon.Current, "30 s, then the halon");
            Assert.IsFalse(halon.flames.activeInHierarchy, "the fire is out");
            yield return WaitUntil(() => health.IsDead, HalonSystem.PassOutSeconds + 3f);
            Assert.IsTrue(health.IsDead, "she passes out: game over (an exception to rule 2)");
            Assert.AreEqual(HalonSystem.KillerId, GlorifiedBody.UI.DeathMenuUI.LastKillerId, "the death screen of the halon");
        }

        /// <summary>The demo after the wake, she in G17 facing the box wall, mk_erebus selected and full.</summary>
        private static IEnumerator InG17(Action<(HalonSystem, PsychicPowers)> found)
        {
            yield return Coda("G17");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            HalonSystem halon = UnityEngine.Object.FindAnyObjectByType<HalonSystem>();
            Vector3 wall = halon.wall.transform.position;
            lucy.GetComponent<TankController>().Teleport(new Vector3(wall.x, GlorifiedBody.Rooms.Room.Of("G17").BaseY, wall.z + 3f), 180f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G17", 3f);
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Fire);
            lucy.GetComponent<PsychicStats>().FillMk(PowerKind.Fire);
            found((halon, powers));
        }

        // ── The Dining Hall (2026-11-10: beat 23b, CANON round 60; the second fireteam, round 62) ──

        [UnityTest]
        public IEnumerator TheDiningHall_G18AndItsKitchen_TheDutyKey_TheLogs_TheServiceExit()
        {
            yield return LoadWorld();
            GlorifiedBody.Rooms.Room g2 = GlorifiedBody.Rooms.Room.Of("G2"), g18 = GlorifiedBody.Rooms.Room.Of("G18"), g19 = GlorifiedBody.Rooms.Room.Of("G19");
            Assert.IsNotNull(g18, "G18, the Dining Hall");
            Assert.IsNotNull(g19, "G19, its kitchen");
            Assert.IsTrue(g2.exits.Any(e => e.to == "G18"), "the glass doors from the concourse");
            Assert.IsTrue(g18.exits.Any(e => e.to == "G19"), "the hall to the kitchen");
            Assert.IsTrue(g19.exits.Any(e => e.to == "G9b"), "the service exit (into the closet of G9: G9 has no free wall)");

            var pickups = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string RoomOfItem(string id) => pickups.FirstOrDefault(p => p.item != null && p.item.itemId == id)?.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id ?? "none";
            Assert.AreEqual("E3", RoomOfItem("duty_key"), "the duty key in the desk safe of the chief (round 778: the hook of the kitchen office is empty)");
            Assert.AreEqual("G9", RoomOfItem("l30_release_card"));
            Assert.AreEqual("G18", RoomOfItem("l31_reservation_book"));
            Assert.AreEqual("G18", RoomOfItem("l32_comment_card"));
            Assert.AreEqual("G19", RoomOfItem("l33_chef_note"));
            Assert.AreEqual("G19", RoomOfItem("l34_key_log"));

            // The service exit: a push bar on the kitchen side only, and no kick breaks it.
            var exit = GlorifiedBody.Interaction.FireDoor.All.First(d => d.name == "FireDoor_G9b_G19");
            Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Jammed, exit.Current, "shut at the start");
            Assert.IsFalse(exit.canBreak, "no kick breaks it");
            var levers = exit.GetComponentsInChildren<GlorifiedBody.Interaction.DoorLever>();
            Assert.AreEqual(1, levers.Length);
            Vector3 front = levers[0].transform.position + levers[0].transform.forward * 0.3f;
            Assert.AreEqual("G19", GlorifiedBody.Rooms.Room.At(new Vector3(front.x, g19.BaseY + 0.1f, front.z))?.id, "the bar is on the kitchen side");
            Interactor hands = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            Assert.AreEqual("opened:FireDoor_G9b_G19", levers[0].Confirm(hands));
        }

        [UnityTest]
        public IEnumerator TheForwardPost_HoldsTheHall_UntilSheTakesTheKey_AndItsTrackPlaysWhileTheySeeHer()
        {
            yield return Coda("G18");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Rooms.Room g18 = GlorifiedBody.Rooms.Room.Of("G18");
            SoldierBrain[] team = GameObject.Find("Hall_Team").GetComponentsInChildren<SoldierBrain>();
            Assert.AreEqual(6, team.Length, "round 122, CANON: six soldiers (the armour waits off the map until three are left)");
            Assert.AreEqual(2, team.Count(b => b.GetComponent<DummyShooter>().WeaponKind == DummyShooter.Weapon.Shotgun), "two shotgunners");
            Assert.AreEqual(2, team.Count(b => b.GetComponent<DummyShooter>().WeaponKind == DummyShooter.Weapon.GrenadeLauncher), "two grenadiers");
            Assert.AreEqual(2, team.Count(b => b.GetComponent<EnemyShield>() != null), "two shields");
            Assert.IsTrue(team.Any(b => b.name == "Ortiz") && team.Any(b => b.name == "Brandt"), "Ortiz and Brandt");
            Assert.IsTrue(team.All(b => b.Leashed && b.LeashRoom == g18), "they hold the hall");

            GlorifiedBody.Audio.RoomScore score = GameObject.Find("Score_G18").GetComponent<GlorifiedBody.Audio.RoomScore>();
            lucy.GetComponent<TankController>().Teleport(g18.transform.position + new Vector3(36.3f, 0f, 3f), 90f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G18", 3f);
            team[0].Alert("test", callOthers: true);
            yield return WaitUntil(() => score.Playing, 3f);
            Assert.IsTrue(score.Playing, "its own track when they see her (§12, round 103)");
            yield return WaitUntil(() => GlorifiedBody.Audio.MusicDirector.Instance.InFight, 2f); // the director takes the score in its next Update
            Assert.IsTrue(GlorifiedBody.Audio.MusicDirector.Instance.InFight);

            // She runs back to the concourse: they stay in the hall, and the track stops.
            lucy.GetComponent<TankController>().Teleport(g18.transform.position + new Vector3(30f, 0f, 3f), 270f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G2", 3f);
            yield return new WaitForSeconds(8f);
            foreach (SoldierBrain b in team)
                Assert.IsTrue(g18.Contains(b.transform.position, 0.3f), $"{b.name} holds the hall: {b.transform.position}");
            Assert.IsFalse(score.Playing, "she left: the room's music again");

            StoryFlags.Raise("demo_duty_key_taken");
            Assert.IsTrue(team.All(b => !b.Leashed), "after the key, they follow her (round 62)");
        }

        // ── The night of 30 December (2026-11-10: beat 19b, L24 to L29, N1, N2, the title card) ──

        [UnityTest]
        public IEnumerator TheOpening_ShowsTheCardRaven_First()
        {
            // DEMO_PLAN §14 item 14 (rounds 104 and 105): "RAVEN, before cutscene 01, the first thing on screen".
            var wake = Resources.Load<CutsceneAsset>("Cutscenes/cutscene_01_the_wake");
            Assert.IsNotNull(wake);
            Assert.AreEqual("cs00_raven", wake.shots[0].still != null ? wake.shots[0].still.name : "", "the first shot is the card");
            Assert.Greater(wake.shots.Length, 1, "then the wake");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheRadioPlaysInG10_TheTreeBlinksInW15_AndTheScanOfTheTreePlaysTheParty()
        {
            yield return Coda("G10");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Rooms.Room g10 = GlorifiedBody.Rooms.Room.Of("G10");
            lucy.GetComponent<TankController>().Teleport(new Vector3(g10.Centre.x, g10.BaseY + 0.05f, g10.Centre.z), 0f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G10", 3f);

            // Two props are named "Radio" (G10, W13): the one in G10 plays.
            Broadcast radio = UnityEngine.Object.FindObjectsByType<Broadcast>(FindObjectsSortMode.None).First(b => b.roomId == "G10");
            yield return WaitUntil(() => radio.Spoken > 0, 3f);
            Assert.IsTrue(radio.Started, "the radio plays when she comes in (N1a)");
            StringAssert.StartsWith("...my door is open", radio.LastText, "mid-sentence");

            // Gene's party is in the break room W15 (CANON, round 399).
            Transform tree = GameObject.Find("Desktop_Tree").transform;
            Assert.AreEqual("W15", tree.GetComponentInParent<GlorifiedBody.Rooms.Room>().id, "the tree is in W15");
            lucy.GetComponent<TankController>().Teleport(new Vector3(tree.position.x + 0.2f, GlorifiedBody.Rooms.Room.Of("W15").BaseY + 0.05f, tree.position.z + 0.95f), 180f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "W15", 3f);

            GlorifiedBody.Rendering.Blink blink = GameObject.Find("Tree_Lights").GetComponent<GlorifiedBody.Rendering.Blink>();
            // Round 549: a change of phase at any frame of the window. The phase at the end can equal the first one: a window of 0.7 s
            // that starts just before a flip of the 0.6 s blink crosses two flips (the night suite: 0, 1 at 9.02 s, 0 again at 9.69 s).
            int first = blink.Phase, flips = 0, last = first, probeFrames = 0;
            for (float t0 = Time.time; Time.time - t0 < blink.seconds + 0.1f && probeFrames < 600; probeFrames++)
            {
                yield return null;
                if (blink.Phase != last) { flips++; last = blink.Phase; }
            }
            Assert.Greater(flips, 0, "the lights blink");

            var logs = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach ((string id, string room) in new[] { ("l25_winter_schedule", "G10"), ("l26_gene_birthday", "W15") })
                Assert.IsTrue(logs.Any(p => p.item != null && p.item.itemId == id && p.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id == room), id + " in " + room);

            PsychicScanner scanner = lucy.GetComponent<PsychicScanner>();
            Assert.AreEqual("Scan_Desktop_Tree", scanner.FindFocus()?.name, "the tree is in her scan");
            Assert.IsTrue(scanner.TryScan(), scanner.LastResult);
            yield return null;
            Assert.AreEqual("07c_the_party", CutscenePlayer.Current, "the one scan that plays a cutscene (C10)");
            Assert.IsTrue(StoryFlags.Has("demo_c10_scanned"));
            CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
        }

        [UnityTest]
        public IEnumerator TheLogsOfTheSeason_L24ToL29_StandInTheirRooms()
        {
            yield return LoadWorld();
            var logs = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var expected = new (string id, string room)[]
            {
                ("l24_colton_thread", "W9"), ("l25_winter_schedule", "G10"), ("l26_gene_birthday", "W15"),
                ("l27_the_25th", "G13"), ("l28_law_flyer", "G11"), ("l29_holiday_roster", "G9"),
            };
            var failures = new List<string>();
            foreach ((string id, string room) in expected)
            {
                ItemPickup log = logs.FirstOrDefault(p => p.item != null && p.item.itemId == id);
                if (log == null) { failures.Add(id + ": none"); continue; }
                string at = log.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id;
                if (at != room) failures.Add($"{id}: in {at}, not {room}");
                if (log.item.kind != ItemKind.Log) failures.Add(id + ": not a log");
                // She can reach it: a floor point of its room within its range, seen from above.
                if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(log.transform.position.x, GlorifiedBody.Rooms.Room.Of(room).BaseY, log.transform.position.z), out _, log.range + 0.3f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    failures.Add(id + ": out of her reach");
                    Debug.Log($"[DemoTests] {id} at {log.transform.position} ({PathOf(log.transform)}), range {log.range}: {Nearest(new Vector3(log.transform.position.x, GlorifiedBody.Rooms.Room.Of(room).BaseY, log.transform.position.z))}");
                }
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        [UnityTest]
        public IEnumerator TheW14Tv_PlaysWhenSheWalksIn_InteractWatchesTheRest_HerTextComesAtTheEnd()
        {
            // 2026-11-11, Bruno: "she is meant to watch the cutscene from where the player started to interact with it and
            // she'll only say this line at the end of the broadcast" (her text was on the table, at any time).
            yield return Coda("W14");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            InWorldScreen tv = UnityEngine.Object.FindObjectsByType<InWorldScreen>(FindObjectsSortMode.None).First(s => s.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id == "W14");
            Assert.IsFalse(tv.IsPlaying, "off before she comes");
            Assert.AreEqual("CABAL", tv.lines[0].speaker);
            StringAssert.Contains("THE TECHNOPURITAN CHURCH", tv.lines[tv.lines.Count - 1].text, "the copyright, last (round 109)");
            // 2026-11-30 (Bruno: "the TV show does not start"): she WALKS in from W2 through its doorway (a teleport into the trigger
            // passed while the trigger stood 1.1 m north of the doorway, out of her way).
            GlorifiedBody.Rooms.Room w14 = GlorifiedBody.Rooms.Room.Of("W14");
            GlorifiedBody.Rooms.Room.Exit door = w14.exits.First(e => e.to == "W2");
            Vector3 mouth = w14.transform.position + door.mouth; // an exit's mouth is in the frame of its room
            Vector3 start = mouth + door.outward * 1.5f;
            start.y = w14.BaseY;
            lucy.GetComponent<TankController>().Teleport(start, Quaternion.LookRotation(-door.outward).eulerAngles.y);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "W2", 3f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            UnityEngine.Object.DontDestroyOnLoad(driver.gameObject);
            driver.pad = pad;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            float walked = Time.realtimeSinceStartup;
            while (!tv.IsPlaying && Time.realtimeSinceStartup - walked < 6f) yield return null;
            float past = Vector3.Dot(lucy.transform.position - mouth, -door.outward); // where she is when the show starts
            // On into the room (her text at the end needs her in the room of the TV).
            while (GlorifiedBody.Rooms.RoomTracker.CurrentId != "W14" && Time.realtimeSinceStartup - walked < 8f) yield return null;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) yield return null;
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return null;
            GameInput.ClearBotSource(pad);
            UnityEngine.Object.Destroy(driver.gameObject);
            Debug.Log($"[DemoTests] the W14 show starts {past:0.00} m past the W2 doorway, in {GlorifiedBody.Rooms.RoomTracker.CurrentId}");
            Assert.IsTrue(tv.IsPlaying, "it plays when she walks in from W2 (round 108)");
            Assert.Less(past, 1.5f, "it starts as she comes through the doorway");
            Assert.AreEqual("W14", GlorifiedBody.Rooms.RoomTracker.CurrentId, "she walked on into the day room");
            Assert.IsNull(GameObject.Find("TV_Table"), "the TV hangs on the wall (2026-11-30): no table");
            Interactor hands = lucy.GetComponent<Interactor>();
            Assert.IsTrue(tv.Available, "the TV takes the key while it plays");
            Assert.AreEqual(InteractKind.Act, tv.KindFor(hands), "no message: the key watches it");

            // Mid-show: the watch view starts at the line that plays now, and only the lines left come.
            int mid = 8;
            tv.Seek(tv.lines[mid].at + 0.3f);
            CutsceneAsset rest = tv.WatchCutscene(tv.Time);
            Assert.AreEqual(tv.lines.Count - mid, rest.shots.Length, "one shot a line left");
            Assert.AreEqual(tv.lines[mid].text, rest.shots[0].text, "from the line that plays now");
            Assert.AreEqual(tv.watchStill, rest.shots[0].still);
            Assert.AreEqual(tv.creditsStill, rest.shots[rest.shots.Length - 1].still, "the credits on their card");
            UnityEngine.Object.Destroy(rest);
            Vector3 stood = lucy.transform.position;
            float from = tv.Time;
            Assert.AreEqual("screen_watch:TV", tv.Confirm(hands));
            Assert.IsTrue(CutscenePlayer.IsPlaying, "a cutscene");
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.AreEqual(0, tv.EndComments, "no text before the end");
            CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 3f);
            yield return null;
            Assert.IsTrue(tv.IsPlaying, "after a skip the show goes on");
            Assert.Greater(tv.Time, from + 1f, "from where the cutscene stopped");
            Assert.Less(tv.Time, tv.Length);
            Assert.Less(Vector3.Distance(stood, lucy.transform.position), 0.05f, "she watched from where she stood");
            Assert.AreEqual(0, tv.EndComments, "still no text");

            // The end, watched: her text shows by itself, once, for its time.
            tv.Seek(tv.Length - 1.5f);
            Assert.AreEqual("screen_watch:TV", tv.Confirm(hands));
            yield return WaitUntil(() => !tv.IsPlaying, 6f);
            Assert.AreEqual(1, tv.Ends, "the show ends with the cutscene");
            Assert.AreEqual(1, tv.EndComments, "her text at the end");
            // Round 146: her text is an audio log in her voice, like the art logs: it goes into her logs and plays.
            GlorifiedBody.Audio.TapePlayer player = GlorifiedBody.Audio.TapePlayer.Instance;
            Assert.AreEqual(1, tv.EndLogPlays, "the audio log plays at the end");
            Assert.IsTrue(player.IsPlaying && player.Tape == tv.endLog, "on the tape player");
            Assert.IsTrue(hands.GetComponent<ItemInventory>().Has(tv.endLog.itemId), "in her logs");
            StringAssert.StartsWith("Aw, man.", tv.endLog.tapeLines[0].text, "her words from N1_news.md (N2)");
            Assert.AreEqual(Interactor.State.Free, hands.Current, "she walks while it plays");

            // After the end the key on the TV plays it again.
            player.Pause(GlorifiedBody.Audio.TapePlayer.PausedByPlayer);
            Assert.IsTrue(tv.Available);
            Assert.AreEqual(InteractKind.Act, tv.KindFor(hands));
            Assert.AreEqual("screen_log:TV", tv.Confirm(hands));
            Assert.AreEqual(2, tv.EndLogPlays);
            Assert.IsTrue(player.IsPlaying, "it plays again");
        }

        [UnityTest]
        public IEnumerator TheRouteSwitch_CodeSilverShutsTheW5ToW9Door_ItsLeverInW9OpensIt_ALoadKeepsItOpen()
        {
            // DEMO_PLAN §10.5, row 3 (CANON, round 43): "The W5 to W9 fire door opens from the W9 side: the ward becomes a ring".
            yield return LoadWorld();
            var door = GlorifiedBody.Interaction.FireDoor.All.First(d => d.name == "FireDoor_W5_W9");
            Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Open, door.Current, "open before code silver");
            var levers = door.GetComponentsInChildren<GlorifiedBody.Interaction.DoorLever>();
            Assert.AreEqual(1, levers.Length, "one lever");
            Vector3 front = levers[0].transform.position + levers[0].transform.forward * 0.3f;
            Assert.AreEqual("W9", GlorifiedBody.Rooms.Room.At(new Vector3(front.x, 0.1f, front.z))?.id, "on the W9 side");

            StoryFlags.Raise(DemoFlags.CodeSilver);
            yield return null;
            Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Jammed, door.Current, "code silver shuts it");
            Interactor hands = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            Assert.AreEqual("opened:FireDoor_W5_W9", levers[0].Confirm(hands), "her lever in W9 opens it");
            Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Open, door.Current);
            StoryFlags.Set(StoryFlags.All.ToList()); // a load sets every flag again
            yield return null;
            Assert.AreEqual(GlorifiedBody.Interaction.FireDoor.State.Open, door.Current, "a load does not shut it again");
        }

        [UnityTest]
        public IEnumerator EveryCrt_StandsBehindItsFace()
        {
            // 2026-11-03: the CRT boxes stood at twice their place (a local position under a parent at the floor point).
            yield return LoadWorld();
            var failures = new List<string>();
            int count = 0;
            foreach (GlorifiedBody.Interaction.InWorldScreen screen in UnityEngine.Object.FindObjectsByType<GlorifiedBody.Interaction.InWorldScreen>(FindObjectsSortMode.None))
                foreach (Transform face in screen.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("CrtFace_")))
                {
                    Transform box = screen.transform.Find(face.name.Replace("CrtFace_", "Crt_"));
                    if (box == null) continue;
                    count++;
                    float gap = Vector3.Distance(box.position, face.position);
                    if (gap > 0.5f) failures.Add($"{screen.name}/{box.name}: {gap:0.0} m from its face");
                }
            Assert.Greater(count, 0, "the demo has CRTs");
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        [UnityTest]
        public IEnumerator TheStair_SheWalksDown_FromW12_ToG1_OnFloorOne()
        {
            // Bruno, 2026-11-02: "a real stair room" between the floors.
            yield return LoadWorld();
            yield return WaitUntil(() => Woke(), 120f); // the wake holds her feet while Stevens talks
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Interaction.LockedDoor door = GlorifiedBody.Rooms.Room.Of("W12").GetComponentsInChildren<GlorifiedBody.Interaction.LockedDoor>().First(d => d.name == "Door_S1");
            Assert.IsNotNull(door, "the stair door is locked (the security card)");
            // 2026-11-03: the leaf stood at twice its doorway's place (a local position under a parent at the doorway).
            Assert.IsTrue(Physics.Linecast(new Vector3(15f, 1.2f, -12.5f), new Vector3(15f, 1.2f, -15.5f), out RaycastHit leafHit, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)
                && leafHit.collider.transform.IsChildOf(door.transform), "the card door's leaf stands in W12's south doorway");
            door.Open();
            yield return new WaitForSeconds(1.5f); // the leaf slides away
            lucy.GetComponent<TankController>().Teleport(new Vector3(15f, 0f, -12f), 180f);
            yield return new WaitForSeconds(0.3f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            UnityEngine.Object.DontDestroyOnLoad(driver.gameObject);
            driver.pad = pad;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            var seen = new List<string>();
            float t0 = Time.realtimeSinceStartup;
            while (GlorifiedBody.Rooms.RoomTracker.CurrentId != "G1" && Time.realtimeSinceStartup - t0 < 20f)
            {
                string here = GlorifiedBody.Rooms.RoomTracker.CurrentId;
                if (seen.Count == 0 || seen[seen.Count - 1] != here) seen.Add(here);
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            GameInput.ClearBotSource(pad);
            UnityEngine.Object.Destroy(driver.gameObject);
            Debug.Log($"[DemoTests] the stair: {string.Join(" > ", seen)} > {GlorifiedBody.Rooms.RoomTracker.CurrentId}, y {lucy.transform.position.y:0.00}");
            Assert.AreEqual("G1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "she walks down into G1: " + string.Join(" > ", seen));
            CollectionAssert.Contains(seen, "S1", "through the stair room");
            Assert.AreEqual(-4f, lucy.transform.position.y, 0.2f, "on floor 1");
        }

        [UnityTest]
        public IEnumerator ARestart_WithNoCheckpoint_StartsTheDemoOver()
        {
            // Bruno, 2026-11-16: "restart from latest checkpoint"; his pick: checkpoints only. The hidden retry point at each room's
            // doorway is gone: with no checkpoint, a restart starts the demo over, the wake and all.
            yield return LoadWorld();
            yield return WaitUntil(() => Woke(), 120f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            var tank = lucy.GetComponent<TankController>();
            tank.Teleport(new Vector3(13f, 0f, 12.5f), 0f); // W2, under W3's door
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "W2", 3f);
            tank.Teleport(new Vector3(13f, 0f, 14.6f), 0f); // into W3
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "W3", 3f);
            Assert.IsFalse(SaveSystem.HasSessionCheckpoint, "no checkpoint yet");
            Assert.IsFalse(GameManager.Instance.RestartFromLatestCheckpoint(), "nothing to load");
            GameManager.Instance.RestartLevel();
            yield return WaitUntil(() => GameManager.Instance.IsPlaying && GlorifiedBody.Rooms.RoomTracker.CurrentId != "W3", 15f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            Assert.AreEqual("H1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "the demo starts over in the cell");
            Assert.IsFalse(Woke(), "the story starts over: the wake plays again");
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ADoorway_ChangesTheRoom_AsSheStepsThrough_InFrame_WithNoLoad()
        {
            // Bruno, 2026-11-02: "a huge gap between all rooms ... at least 3-4 steps blindly down the doorway before it
            // switches room". W4's door to W2: the south wall (z 14), at x 22 (W3's door is a card door since 2026-11-08).
            yield return LoadWorld();
            yield return WaitUntil(() => Woke(), 120f);
            int loads = 0;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> count = (scene, mode) => loads++;
            SceneManager.sceneLoaded += count;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<TankController>().Teleport(new Vector3(22f, 0f, 15.2f), 180f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "W4", 3f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            UnityEngine.Object.DontDestroyOnLoad(driver.gameObject);
            driver.pad = pad;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            float t0 = Time.realtimeSinceStartup;
            Vector3 last = lucy.transform.position;
            bool seen = false;
            while (GlorifiedBody.Rooms.RoomTracker.CurrentId != "W2" && Time.realtimeSinceStartup - t0 < 8f)
            {
                yield return null;
                last = lucy.transform.position;
                Vector3 v = Camera.main.WorldToViewportPoint(last + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight);
                seen = v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            GameInput.ClearBotSource(pad);
            UnityEngine.Object.Destroy(driver.gameObject);
            SceneManager.sceneLoaded -= count;
            Assert.AreEqual("W2", GlorifiedBody.Rooms.RoomTracker.CurrentId, "she walks into W2");
            float past = 14f - last.z;
            Debug.Log($"[DemoTests] the room changes {past:0.00} m past the wall line, in frame: {seen}");
            Assert.LessOrEqual(past, 0.3f, "her room changes at the wall line");
            Assert.IsTrue(seen, "the camera sees her as her room changes");
            Assert.AreEqual(0, loads, "no load, no fade");
        }

        [UnityTest]
        public IEnumerator H1_StartsTheStory_TheFeedLocked_TheShortNearlyFull_StevensWaitsForThePull()
        {
            yield return LoadWorld();
            // The wake is an FMV slot (Bruno, 2026-11-02): the game opens on it (2026-11-04).
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            Assert.AreEqual("01_the_wake", CutscenePlayer.Current, "the wake plays as a cutscene");
            yield return null;
            Assert.IsTrue(Feeding.Locked, "round 18: the feed starts locked");
            PsychicStats stats = GameObject.FindGameObjectWithTag("Player").GetComponent<PsychicStats>();
            Assert.Greater(stats.Short, PsychicStats.MaxShort * 0.8f, "round 8: she starts nearly full on the SHORT");
            // The card RAVEN is the first shot (round 104). Round 647 CANON ("she pulls first", 9e0dfabc): Stevens speaks after she
            // breaks free of the frame, so no line of his shows in cutscene 01 (as Round647Tests).
            bool stevens = false;
            int shot = CutscenePlayer.ShotIndex;
            float t0 = Time.realtimeSinceStartup;
            while (CutscenePlayer.IsPlaying && CutscenePlayer.Current == "01_the_wake" && Time.realtimeSinceStartup - t0 < 10f)
            {
                stevens |= GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "STEVENS");
                shot = Mathf.Max(shot, CutscenePlayer.ShotIndex);
                if (shot >= 1 && Time.realtimeSinceStartup - t0 > 3f) break;
                yield return null;
            }
            Assert.GreaterOrEqual(shot, 1, "the wake goes on past the card RAVEN");
            Assert.IsFalse(stevens, "round 647: no line of Stevens in cutscene 01; he speaks after the pull");
            Assert.IsNotNull(GameObject.Find("L1_Printout"), "the printout on the printer");
            Assert.AreEqual("H9", GameObject.Find("L1_Printout").GetComponentInParent<GlorifiedBody.Rooms.Room>().id, "round 118: the printer of the office H9");
        }

        [UnityTest]
        public IEnumerator U1_TheGrabTearsTheUniformOff_AndSheStandsInTheBrainSector()
        {
            yield return LoadWorld();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            yield return WaitUntil(() => { if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip(); return Woke(); }, 30f); // out of the frame of H1 first
            GlorifiedBody.Interaction.OutfitChange.Change(lucy, GlorifiedBody.Interaction.OutfitChange.Load(GlorifiedBody.Interaction.OutfitChange.GuardId));
            lucy.GetComponent<TankController>().Teleport(GlorifiedBody.Rooms.Room.Of("U1").transform.position + new Vector3(20f, 0f, -30.5f), 180f); // the U1_Crown trigger of DemoPublic (round 510: U1 5 m south)
            // Beat 25 (the demo waits for it, round 52; built 2026-11-09): after the grab, the brain sector B1. The exit lines
            // and the car park come after its death (TheBrainSector_B1_...).
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                return GlorifiedBody.Rooms.RoomTracker.CurrentId == "B1";
            }, 60f);
            Assert.AreEqual("B1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "after the grab: the brain sector");
            Assert.AreEqual(GlorifiedBody.Interaction.OutfitChange.NudeId, lucy.GetComponent<PsychicStats>().Outfit.outfitId, "round 20: the grab tears the uniform off");
            Assert.IsTrue(StoryFlags.Has("demo_crown_gone"), "the Crown is gone");
            yield return WaitUntil(() => GlorifiedBody.Boss.BrainFight.Instance != null && GlorifiedBody.Boss.BrainFight.Instance.Current == GlorifiedBody.Boss.BrainFight.Phase.Fighting, 3f);
            Assert.AreEqual(GlorifiedBody.Boss.BrainFight.Phase.Fighting, GlorifiedBody.Boss.BrainFight.Instance.Current, "the fight begins");
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(UnityEngine.Object.FindFirstObjectByType<GlorifiedBody.UI.PlayerHud>().HpShown, "the Crown's HP row is gone (the brain reads her: SUBJECT)");
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "she walks");
        }

        private static IEnumerator Coda(string roomId, params string[] flags)
        {
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            foreach (string flag in flags) StoryFlags.Raise(flag);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of(roomId);
            Assert.IsNotNull(room, roomId);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheDarkRoom_G9_GoesDark_TheUnitsInOrder_BringTheMonitors_ThenTheLights_AndTheRelease()
        {
            // DEMO_PLAN §10.1 in the demo (2026-11-09; DARK TEST since 2026-11-08).
            yield return Coda("G9");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Rooms.Room g9 = GlorifiedBody.Rooms.Room.Of("G9");
            GlorifiedBody.Rooms.DarkRoom dark = g9.GetComponent<GlorifiedBody.Rooms.DarkRoom>();
            UpsBank bank = UnityEngine.Object.FindFirstObjectByType<UpsBank>();
            FlagSwitch release = GameObject.Find("Release_Switch").GetComponent<FlagSwitch>();
            Assert.IsNotNull(dark, "G9 is a dark room (DemoDark)");
            Assert.IsFalse(dark.IsDark, "lit until she comes in");
            lucy.GetComponent<TankController>().Teleport(g9.Centre, 0f);
            yield return WaitUntil(() => dark.IsDark, 3f);
            Assert.IsTrue(dark.IsDark, "she enters G9: the lights go out");
            Assert.IsTrue(bank.Beeping, "the units beep");
            Assert.AreEqual(0, bank.MonitorsOn, "the monitors go black");
            Interactor her = lucy.GetComponent<Interactor>();
            StringAssert.StartsWith("waiting:", release.Confirm(her), "the release waits for the units");
            Assert.AreEqual(3, bank.units.Length);
            foreach (string label in new[] { "NET", "REC", "ACCESS" }) bank.Press(bank.units.First(u => u.label == label));
            Assert.IsTrue(bank.Done, "NET, REC, ACCESS");
            yield return WaitUntil(() => !dark.IsDark, bank.monitorGap * bank.monitors.Length + bank.lightsBackSeconds + 3f);
            Assert.AreEqual(bank.monitorLights.Length, bank.MonitorsOn, "every monitor light is on");
            Assert.IsFalse(dark.IsDark, "the monitors, then the lights");
            // The second key (beat 23, round 60): the duty key from the kitchen of the Dining Hall.
            Assert.AreEqual("DUTY KEY REQUIRED.", release.TextFor(her), "the console without the key");
            StringAssert.StartsWith("missing:", release.Confirm(her));
            her.Inventory.TryAdd(UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(p => p.name == "Duty_Key").item);
            StringAssert.StartsWith("switch:", release.Confirm(her), "the release works");
            Assert.IsTrue(StoryFlags.Has(release.flag));
        }

        [UnityTest]
        public IEnumerator TheAudioLogs_L19InW9_L20InW11_AndTheEndOfL19NoLongerUnlocksTheFeed()
        {
            // DEMO_PLAN §8 (rounds 44 and 49; 2026-11-09): two spoken logs, the writer's words, placeholder clips.
            yield return Coda("W9");
            ItemPickup l19 = GameObject.Find("L19_Dictaphone")?.GetComponent<ItemPickup>();
            ItemPickup l20 = GameObject.Find("L20_Recorder")?.GetComponent<ItemPickup>();
            Assert.IsNotNull(l19, "the dictaphone in W9");
            Assert.IsNotNull(l20, "the recorder in W11");
            Assert.AreEqual("W9", l19.GetComponentInParent<GlorifiedBody.Rooms.Room>().id);
            Assert.AreEqual("W11", l20.GetComponentInParent<GlorifiedBody.Rooms.Room>().id);
            foreach (ItemPickup p in new[] { l19, l20 })
            {
                Assert.AreEqual(ItemKind.AudioLog, p.item.kind, p.name);
                Assert.IsNotNull(p.item.audioClip, p.name + ": its clip (tools/audio_log_placeholders.py)");
                Assert.Greater(p.item.audioClip.length, p.item.tapeLines.Last().at, p.name + ": the last line inside the clip");
            }
            StringAssert.Contains("Never enter alone", string.Join(" ", l19.item.tapeLines.Select(l => l.text)));

            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                return !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 60f); // the tape runs on game time
            StoryFlags.Raise(Feeding.LockFlag);
            StoryFlags.Drop(Feeding.UnlockFlag);
            Assert.IsTrue(Feeding.Locked, "the feed is locked");
            var tapes = GlorifiedBody.Audio.TapePlayer.Instance;
            GameObject.FindGameObjectWithTag("Player").GetComponent<ItemInventory>().TryAdd(l19.item); // the player stops a tape she does not carry
            tapes.Play(l19.item);
            yield return null;
            tapes.Seek(l19.item.audioClip.length - 0.5f);
            yield return WaitUntil(() => tapes.StoppedBy == GlorifiedBody.Audio.TapePlayer.Ended, 3f);
            Assert.AreEqual(GlorifiedBody.Audio.TapePlayer.Ended, tapes.StoppedBy, "it plays to its end");
            Assert.IsTrue(Feeding.Locked, "round 118: L19 no longer unlocks the feed (the tape L36 of the Hold does)");
        }

        [UnityTest]
        public IEnumerator TheBrainSector_B1_ItsDeathOpensB2_AndB2CutsToTheCarPark()
        {
            yield return Coda("B1", "demo_crown_gone");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            tank.Teleport(GameObject.Find("Entry_B1").transform.position, 0f);
            var fight = GlorifiedBody.Boss.BrainFight.Instance;
            Assert.IsNotNull(fight, "the brain of B1 (DemoBrain)");
            yield return WaitUntil(() => fight.Current == GlorifiedBody.Boss.BrainFight.Phase.Fighting, 3f);
            Assert.AreEqual(GlorifiedBody.Boss.BrainFight.Phase.Fighting, fight.Current, "her first step into the sector");
            if (fight.eye != FixedCameraDirector.Instance.Current)
                Debug.Log($"[DemoTests] B1: she stands at {lucy.transform.position}; the camera {FixedCameraDirector.Instance.Current.name}; the zones there: {string.Join(", ", UnityEngine.Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).Where(z => z.GetComponent<BoxCollider>() != null && z.GetComponent<BoxCollider>().bounds.Contains(lucy.transform.position + Vector3.up * 0.5f)).Select(z => $"{z.name} ({z.fixedCamera?.name}, priority {z.priority})"))}");
            Assert.AreSame(fight.eye, FixedCameraDirector.Instance.Current, "the camera is the brain's eye");
            Assert.IsTrue(fight.exitLeaf.activeSelf, "the way out is shut while it lives");
            fight.trackSpeed = 0f;
            Health body = fight.nodes.Single().Health;
            body.TakeDamage(body.MaxHealth);
            yield return WaitUntil(() => fight.Current == GlorifiedBody.Boss.BrainFight.Phase.Dead, 8f);
            Assert.IsFalse(fight.exitLeaf.activeSelf, "its death opens the builders' door");
            Assert.IsTrue(StoryFlags.Has("demo_brain_dead"));
            GlorifiedBody.Rooms.Room b2 = GlorifiedBody.Rooms.Room.Of("B2");
            tank.Teleport(b2.Centre, 0f);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                return GlorifiedBody.Rooms.RoomTracker.CurrentId == "X1";
            }, 90f);
            Assert.AreEqual("X1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "the exit lines, then the car park");
        }

        [UnityTest]
        public IEnumerator TheCoda_EveryWayIsOpenOnTheFloor()
        {
            // The first layout started her inside a car: no test walked it.
            yield return Coda("X1");
            bool Way(Vector3 from, Vector3 to, string what)
            {
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(from, out UnityEngine.AI.NavMeshHit a, 0.6f, UnityEngine.AI.NavMesh.AllAreas), what + ": the start stands on the floor");
                if (!UnityEngine.AI.NavMesh.SamplePosition(to, out _, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) Debug.Log($"[DemoTests] coda {what}: the end {to}: {Nearest(to)}");
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit b, 1.2f, UnityEngine.AI.NavMesh.AllAreas), what + ": the end stands by the floor");
                var path = new UnityEngine.AI.NavMeshPath();
                return UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            }
            Vector3 x1 = GameObject.Find("Entry_X1").transform.position, r1 = GameObject.Find("Entry_R1").transform.position;
            Assert.IsTrue(Way(x1, GameObject.Find("Glove_Box").transform.position, "X1"), "the way to the glove box");
            Vector3 door = GameObject.Find("Car_Door").transform.position;
            Assert.IsTrue(Way(x1, new Vector3(door.x - 0.8f, x1.y, door.z), "X1"), "the way to where she stands at the door of the car");
            Vector3 toR2 = GlorifiedBody.Rooms.Room.Of("R2").Centre + Vector3.back * 2f;
            Assert.IsTrue(Way(r1, toR2, "R1"), "the way from the shop to the bay");
            Assert.IsFalse(Way(r1, GameObject.Find("Mechanic").transform.position, "R1"), "she cannot walk behind the rail");
            Assert.IsFalse(Way(r1, GameObject.Find("Guard_Booth").transform.position, "R1"), "nor behind the rail of the yard");
        }

        [UnityTest]
        public IEnumerator X1_TheDoorWaitsForTheSunglasses_ThenTheBulletin_ThenTheShop()
        {
            yield return Coda("X1", "demo_crown_gone");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<TankController>().Teleport(GameObject.Find("Entry_X1").transform.position, 45f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "X1", 3f);
            FlagSwitch door = UnityEngine.Object.FindObjectsByType<FlagSwitch>(FindObjectsSortMode.None).First(f => f.name == "Car_Door");
            Assert.IsFalse(door.Available, "no sunglasses: the door waits");
            ItemPickup tin = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None).First(p => p.name == "Tin_Unknown");
            Assert.AreEqual("UNKNOWN CAPSULE", tin.item.ShownName);
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            items.TryAdd(UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None).First(p => p.name == "Sunglasses").item);
            yield return WaitUntil(() => StoryFlags.Has("demo_readout_on"), 3f);
            yield return null;
            Assert.IsTrue(GameObject.Find("PlayerHudCanvas").GetComponent<Canvas>().enabled, "the HUD comes back with the sunglasses");
            Assert.IsTrue(door.Available, "the door opens now");
            StoryFlags.Raise("demo_car_door");
            yield return WaitUntil(() => Bulletin.IsShowing, 15f);
            Assert.IsTrue(Bulletin.IsShowing, "the bulletin");
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "R1", 60f);
            Assert.AreEqual("R1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "the service station");
        }

        [UnityTest]
        public IEnumerator TheCodeRotation_AtCodeSilver_TheCardFails_SheSaysIt_TheKeyOpensW13_AndTheTerminalEnrols()
        {
            // Bruno, 2026-11-16: "the airlock card is the security card; once the code silver gets announced, the code is rotated;
            // ... the card stops working to unlock stuff. and now they need a special key to get into the office to reprogram the
            // security card"; the PA says nothing, "lucy mentions that they must have rotated the security code".
            yield return LoadWorld();
            // The W1 wake stops time: skip each of its cutscenes until the world runs.
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                return Woke() && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 120f);
            Interactor her = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            ItemDefinition card = Resources.Load<ItemDefinition>("Items/item_security_card"), key = Resources.Load<ItemDefinition>("Items/item_office_key");
            Assert.IsNotNull(card, "the security card");
            Assert.IsNotNull(key, "the key of the security post");
            LockedDoor w3 = CardDoor("W2", "Door_W3"), w10 = CardDoor("W9", "Door_W10"), w10Back = CardDoor("W13", "Door_W10"), stairs = CardDoor("W12", "Door_S1"), office = CardDoor("W12", "Door_W13");
            Assert.AreEqual(key.itemId, office.keyItemId, "the post opens with the ward sister's key");
            // The terminal that enrols the card: the W8 door keypad (Act1InductionRoom, round 569) is a CodeTerminal with no card.
            CodeTerminal terminal = UnityEngine.Object.FindObjectsByType<CodeTerminal>(FindObjectsSortMode.None).Single(t => !string.IsNullOrEmpty(t.cardItemId));
            Assert.AreEqual("8675309", terminal.code, "Bruno, 2026-11-08");
            CodeRotation rotation = UnityEngine.Object.FindObjectsByType<CodeRotation>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            Assert.IsFalse(stairs.rotatesOnTry, "code silver rotates the codes, not a try");
            try
            {
                StringAssert.StartsWith("locked:", w3.Confirm(her), "W3 is locked before she has the card");
                her.Inventory.TryAdd(card);
                StringAssert.StartsWith("opened:", w3.Confirm(her), "before code silver the card opens W3");
                yield return new WaitForSeconds(0.2f);
                Assert.IsFalse(StoryFlags.Has(DemoFlags.CodesRotated), "an open door rotates nothing now");

                StoryFlags.Raise(DemoFlags.CodeSilver);
                yield return WaitUntil(() => StoryFlags.Has(DemoFlags.CodesRotated), 2f);
                Assert.IsTrue(StoryFlags.Has(DemoFlags.CodesRotated), "code silver rotates the codes");
                yield return new WaitForSeconds(GlorifiedBody.Audio.Voice.PaDelay + 0.3f);
                Assert.AreEqual(0, rotation.PaSaid, "no PA call");
                Assert.IsFalse(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == GlorifiedBody.Audio.Voice.PaSpeaker), "no PA line");
                Assert.IsTrue(w10.CodeBlocked && w10Back.CodeBlocked && stairs.CodeBlocked, "the card fails at every closed card door");
                Assert.IsTrue(w3.IsOpen, "an open door stays open");

                Assert.AreEqual("rotated:Door_S1", stairs.Shown(her), "the reader refuses the card");
                Assert.IsTrue(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == GlorifiedBody.Subtitles.Speaker.Lucy && l.Text == DemoFlags.CodesNoticedLine), "she says the code rotated");
                Assert.IsTrue(StoryFlags.Has(DemoFlags.CodesNoticed));
                GlorifiedBody.Subtitles.SubtitleService.Hide("object:" + her.gameObject.GetInstanceID());
                stairs.Shown(her);
                w10.Shown(her);
                Assert.IsFalse(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == GlorifiedBody.Subtitles.Speaker.Lucy), "she says it once");

                StringAssert.StartsWith("locked:", office.Confirm(her), "the post needs the key");
                her.Inventory.TryAdd(key);
                StringAssert.StartsWith("opened:", office.Confirm(her), "the key opens the post");
                Assert.IsFalse(terminal.TryCode("5281"), "the old code is wrong");
                Assert.IsTrue(terminal.TryCode("8675309"), "the code on the wall of W14");
                Assert.IsFalse(stairs.CodeBlocked);
                StringAssert.StartsWith("opened:", stairs.Confirm(her), "the enrolled card opens the stairwell");
                StringAssert.StartsWith("opened:", w10.Confirm(her), "and W10");
            }
            finally
            {
                StoryFlags.Drop(DemoFlags.CodeSilver);
                StoryFlags.Drop(DemoFlags.CodesRotated);
                StoryFlags.Drop(DemoFlags.CardEnrolled);
                StoryFlags.Drop(DemoFlags.CodesNoticed);
            }
        }

        [UnityTest]
        public IEnumerator ACardEnrolledBeforeCodeSilver_FailsAfterIt()
        {
            yield return LoadWorld();
            Interactor her = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            her.Inventory.TryAdd(Resources.Load<ItemDefinition>("Items/item_security_card"));
            LockedDoor stairs = CardDoor("W12", "Door_S1");
            // The terminal that enrols the card: the W8 door keypad (Act1InductionRoom, round 569) is a CodeTerminal with no card.
            CodeTerminal terminal = UnityEngine.Object.FindObjectsByType<CodeTerminal>(FindObjectsSortMode.None).Single(t => !string.IsNullOrEmpty(t.cardItemId));
            try
            {
                Assert.IsTrue(terminal.TryCode("8675309"));
                StoryFlags.Raise(DemoFlags.CodeSilver);
                yield return WaitUntil(() => StoryFlags.Has(DemoFlags.CodesRotated), 2f);
                Assert.IsFalse(StoryFlags.Has(DemoFlags.CardEnrolled), "the rotation drops the old enrolment");
                Assert.IsTrue(stairs.CodeBlocked);
                StringAssert.StartsWith("rotated:", stairs.Confirm(her));
                Assert.IsFalse(stairs.IsOpen);
            }
            finally
            {
                StoryFlags.Drop(DemoFlags.CodeSilver);
                StoryFlags.Drop(DemoFlags.CodesRotated);
                StoryFlags.Drop(DemoFlags.CardEnrolled);
                StoryFlags.Drop(DemoFlags.CodesNoticed);
            }
        }

        [UnityTest]
        public IEnumerator EveryProp_HasHerComment_AndTheStructureNone()
        {
            yield return LoadWorld();
            Examinable[] all = UnityEngine.Object.FindObjectsByType<Examinable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Debug.Log($"[DemoTests] {all.Length} props with a comment");
            Assert.Greater(all.Length, 100, "the props of the demo (DemoRoom.Prop)");
            Assert.IsEmpty(all.Where(e => string.IsNullOrWhiteSpace(e.comment)).Select(e => e.name), "no empty comment");
            Assert.IsEmpty(all.Where(e => e.name.StartsWith("Wall") || e.name == "Handrail" || e.name.StartsWith("Stairs")).Select(e => e.name), "no comment on the structure");
        }

        private static LockedDoor CardDoor(string room, string name)
        {
            LockedDoor door = UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)
                .FirstOrDefault(d => d.name == name && d.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id == room);
            Assert.IsNotNull(door, $"{name} in {room}");
            return door;
        }

        [UnityTest]
        public IEnumerator TheArtTexts_AreAudioLogs_TheFirstGivesTheBeat_AFightCutsOneOff_AndItPlaysAgain()
        {
            // Round 138: Lucy's art texts (T13, A1 to A5) are audio logs: the Interact key plays one and it goes into her logs.
            yield return Coda("G3");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            ItemInventory items = lucy.GetComponent<ItemInventory>();
            GlorifiedBody.Audio.TapePlayer player = GlorifiedBody.Audio.TapePlayer.Instance;
            ArtLog palms = GameObject.Find("Art_Palms").GetComponent<ArtLog>(), tree = GameObject.Find("Art_Tree").GetComponent<ArtLog>();
            Assert.IsNotNull(GameObject.Find("Art_Verse"), "A3 in G4");
            Assert.IsNotNull(GameObject.Find("Art_Concourse"), "A4 in G2");
            Assert.IsNotNull(GameObject.Find("Art_Gear_G1"), "A5 in G1");
            tank.Teleport(palms.transform.position + Vector3.back * 1.1f - Vector3.up * palms.transform.position.y + Vector3.up * lucy.transform.position.y, 0f);
            yield return new WaitForSeconds(0.3f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            try
            {
                pad.Tap(InputManager.GameAction.Interact);
                yield return WaitUntil(() => palms.Plays > 0, 2f);
                Assert.AreEqual(1, palms.Plays, "the Interact key on the palms plays A1 (no question)");
                Assert.IsTrue(items.Has("art_a1"), "the log goes into her logs");
                Assert.IsTrue(player.IsPlaying && player.Tape.itemId == "art_a1", "it plays at once");
                Assert.Greater(player.Length, 25f, "the whole text at reading pace");
                yield return new WaitForSeconds(1f);
                // A fight cuts it off; the tape key plays it again from where it stopped.
                float at = player.Position;
                player.Pause(GlorifiedBody.Audio.TapePlayer.PausedByCombat);
                Assert.IsFalse(player.IsPlaying);
                player.Play(player.Tape);
                Assert.IsTrue(player.IsPlaying, "it plays again");
                Assert.AreEqual(at, player.Position, 0.1f, "from where the fight cut it off");
                // The end: the beat, once.
                player.Seek(player.Length - 0.05f);
                yield return WaitUntil(() => !player.IsPlaying, 2f);
                Assert.AreEqual(1, ArtLog.Beats, "the beat after the first log");
                Assert.IsTrue(StoryFlags.Has(ArtLog.FirstHeardFlag));
                tank.Teleport(tree.transform.position + Vector3.back * 1.1f - Vector3.up * tree.transform.position.y + Vector3.up * lucy.transform.position.y, 0f);
                yield return new WaitForSeconds(0.3f);
                pad.Tap(InputManager.GameAction.Interact);
                yield return WaitUntil(() => tree.Plays > 0, 2f);
                Assert.IsTrue(player.IsPlaying && player.Tape.itemId == "art_a2", "the tree plays A2");
                player.Seek(player.Length - 0.05f);
                yield return WaitUntil(() => !player.IsPlaying, 2f);
                Assert.AreEqual(1, ArtLog.Beats, "no second beat");
                Assert.IsTrue(items.Has("art_a1") && items.Has("art_a2"), "both in her logs");
            }
            finally
            {
                GameInput.ClearBotSource(pad);
                UnityEngine.Object.Destroy(driver.gameObject);
                StoryFlags.Drop(ArtLog.FirstHeardFlag);
            }
        }

        // ── The round foyer, the art puzzle, the lift (rounds 147 and 148; Bruno, 2026-11-14) ─────────

        /// <summary>The spoke doors of the foyer from its centre (G2, G13, G7, G10, G6, G9, G8, U1, G12; DemoPublic.FoyerSpokes).</summary>
        private static readonly Vector2[] Spokes =
        {
            new Vector2(0f, 8f), new Vector2(-8f, 4f), new Vector2(-8f, -4f), new Vector2(8f, 4.5f), new Vector2(8f, 1f),
            new Vector2(8f, -4f), new Vector2(-7f, -8f), new Vector2(0f, -8f), new Vector2(7f, -8f),
        };

        [UnityTest]
        public IEnumerator TheFoyer_IsRound_EverySpokeReachesModesty_AndTheEntranceIsShut()
        {
            yield return Coda("G5");
            GlorifiedBody.Rooms.Room g5 = GlorifiedBody.Rooms.Room.Of("G5");
            Vector3 c = g5.Centre;
            Assert.AreEqual("THE FOYER", g5.title);
            Assert.IsNotNull(GameObject.Find("Modesty_Plinth"), "Modesty in the centre");
            Assert.Greater(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name.StartsWith("Foyer_Fill_")), 10, "the corners are solid");
            UnityEngine.AI.NavMesh.SamplePosition(c + new Vector3(0f, 0f, 2.2f), out UnityEngine.AI.NavMeshHit centre, 1f, UnityEngine.AI.NavMesh.AllAreas);
            Assert.IsTrue(centre.hit, "the floor in front of Modesty");
            var blocked = new List<string>();
            foreach (Vector2 sp in Spokes)
            {
                Vector3 door = c + new Vector3(sp.x, 0f, sp.y);
                Vector3 inside = door + (c - door).normalized * 0.7f;
                var path = new UnityEngine.AI.NavMeshPath();
                bool sampled = UnityEngine.AI.NavMesh.SamplePosition(inside, out UnityEngine.AI.NavMeshHit from, 1f, UnityEngine.AI.NavMesh.AllAreas);
                if (!sampled || !UnityEngine.AI.NavMesh.CalculatePath(from.position, centre.position, UnityEngine.AI.NavMesh.AllAreas, path) || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete)
                    blocked.Add($"({sp.x}, {sp.y})");
            }
            Debug.Log($"[DemoTests] the foyer: {blocked.Count} spokes blocked: {string.Join(" ", blocked)}");
            Assert.IsEmpty(blocked, "every spoke door has a way to Modesty");
            Assert.IsNotNull(GlorifiedBody.Rooms.Room.Of("G13b"), "the main entrance");
            Assert.IsNotNull(GameObject.Find("Sign_Lockdown"), "its shutters are down");
        }

        [UnityTest]
        public IEnumerator TheArtPuzzle_TheCarryMovesACopy_TheRightOrderOpensTheLift_ThatRidesUpAndBack()
        {
            yield return Coda("G5");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            lucy.GetComponent<PsychicStats>().RefillAll();
            PlinthPuzzle puzzle = UnityEngine.Object.FindFirstObjectByType<PlinthPuzzle>();
            Assert.IsNotNull(puzzle, "the art puzzle in the foyer");
            Assert.AreEqual(4, puzzle.copies.Length);
            Assert.IsFalse(puzzle.Solved);
            LiftRide down = GameObject.Find("Lift_Button_G5").GetComponent<LiftRide>();
            Interactor hands = lucy.GetComponent<Interactor>();
            Assert.AreEqual(InteractKind.Message, down.KindFor(hands), "the lift is locked before the puzzle");
            Assert.IsTrue(GameObject.Find("Lift_Door") != null && GameObject.Find("Lift_Door").activeInHierarchy, "the lift door is shut");
            Vector3 c = GlorifiedBody.Rooms.Room.Of("G5").Centre;

            // The fight of the foyer first: with an enemy locked, the defend key makes the floor shield, not the carry.
            // The figures of the foyer and of the rooms beside it (a soldier of G2 can be locked through the north doorway).
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (h.gameObject != lucy && !h.transform.IsChildOf(lucy.transform) && Vector3.Distance(h.transform.position, c) < 20f) h.Kill();
            yield return new WaitForSeconds(1.5f);
            // The carry (mk_orzabal and the defend key, as the planters): Puritas leaves base III.
            GameObject puritas = puzzle.copies[0].gameObject;
            Vector3 start = puritas.transform.position;
            Vector3 own = puritas.GetComponentInParent<GlorifiedBody.Rooms.Room>().Centre;
            Vector3 stand = start + new Vector3(own.x - start.x, 0f, own.z - start.z).normalized * 2.2f;
            stand.y = start.y - 0.9f;
            tank.Teleport(stand, Quaternion.LookRotation(new Vector3(start.x - stand.x, 0f, start.z - stand.z)).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            try
            {
                powers.Select(PowerKind.Telekinesis);
                lucy.GetComponent<PsychicStats>().ResetShort(); // the Hold's beat fills SHORT to 90: a full bar makes the press a short
                pad.Tap(InputManager.GameAction.Carry);
                yield return WaitUntil(() => powers.Carrying, 2f);
                LockOnController locks = lucy.GetComponent<LockOnController>();
                Debug.Log($"[DemoTests] the carry: result '{powers.LastResult}', locked '{(locks != null && locks.CurrentTarget != null ? locks.CurrentTarget.name : "none")}', power {powers.Selected.kind}, MK {lucy.GetComponent<PsychicStats>().Mk(PowerKind.Telekinesis):0}, the copy {Vector3.Distance(lucy.transform.position, puritas.transform.position):0.0} m away, she at {lucy.transform.position}, facing {lucy.transform.eulerAngles.y:0}");
                Assert.IsTrue(powers.Carrying, "the carry key lifts the copy");
                Assert.AreEqual(puritas, powers.HeldLift.gameObject, "the copy in front of her");
                yield return new WaitForSeconds(PsychicPowers.CarryRise + 0.1f);
                pad.Look = new Vector2(1f, 0f);
                yield return new WaitForSeconds(0.8f);
                pad.Look = Vector2.zero;
                pad.Tap(InputManager.GameAction.Carry);
                yield return WaitUntil(() => !powers.Carrying, 2f);
                yield return new WaitForSeconds(1.5f);
                Vector3 moved = puritas.transform.position - start;
                moved.y = 0f;
                Debug.Log($"[DemoTests] the carry moved Puritas {moved.magnitude:0.00} m, it rests at {puritas.transform.position.y - GlorifiedBody.Rooms.Room.Of("G5").BaseY:0.00} m");
                Assert.Greater(moved.magnitude, 0.6f, "the carry moved the copy");
            }
            finally
            {
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
                UnityEngine.Object.Destroy(driver.gameObject);
            }

            // A wrong order opens nothing.
            Vector3 Rest(Transform baseT) => baseT.position + Vector3.up * (puzzle.restHeight - 0.015f);
            IEnumerator PlaceAll(int[] order)
            {
                for (int i = 0; i < 4; i++) puzzle.copies[i].GetComponent<MovableProp>().Place(c + new Vector3(-4.5f + i * 3f, 0.9f, 3.6f), Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                for (int i = 0; i < 4; i++) puzzle.copies[order[i]].GetComponent<MovableProp>().Place(Rest(puzzle.bases[i]), Quaternion.identity);
                yield return new WaitForSeconds(1.2f);
            }
            yield return PlaceAll(new[] { 1, 0, 2, 3 });
            Assert.IsFalse(puzzle.Solved, "Tuccia before Puritas: no");
            yield return PlaceAll(new[] { 0, 1, 2, 3 });
            Debug.Log($"[DemoTests] the plinths: {puzzle.Placed} of 4 in place");
            Assert.IsTrue(puzzle.Solved, "the oldest first: Puritas, Tuccia, Modesty, the Veiled Christ");
            Assert.IsFalse(GameObject.Find("Lift_Door") != null && GameObject.Find("Lift_Door").activeInHierarchy, "the lift door opens");
            // The reward of the obligatory puzzle (rounds 583 to 586): the memory 08b plays after the warm tone. Skip it before the ride.
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 10f);
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            yield return new WaitForSeconds(2.5f);

            // The lift rides up to the ward and back down.
            Assert.AreEqual(InteractKind.Act, down.KindFor(hands));
            Assert.AreEqual("lift:Lift_Button_G5", down.Confirm(hands));
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "W2", 3f);
            Assert.AreEqual("W2", GlorifiedBody.Rooms.RoomTracker.CurrentId, "up to the ward");
            LiftRide up = GameObject.Find("Lift_Button_W2").GetComponent<LiftRide>();
            Assert.AreEqual("lift:Lift_Button_W2", up.Confirm(hands));
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G5", 3f);
            Assert.AreEqual("G5", GlorifiedBody.Rooms.RoomTracker.CurrentId, "and back down to the foyer");
            StoryFlags.Drop("demo_g5_plinths");
        }

        /// <summary>The R1 beat up to the choice of round 137 (the news, the attendant's four lines, the prompt).</summary>
        private static string ChoicePrompt()
        {
            var line = GlorifiedBody.Subtitles.SubtitleService.Lines.FirstOrDefault(l => l.Owner == ScriptedSequence.ChoiceOwner);
            return line != null ? line.Text : "";
        }

        private IEnumerator ToTheChoice()
        {
            yield return Coda("R1", "demo_crown_gone", "demo_readout_on");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsFalse(PsychicPowers.EdgarUnlocked, "before the beat");
            lucy.GetComponent<TankController>().Teleport(GameObject.Find("Entry_R1").transform.position + Vector3.forward * 1.6f, 0f);
            yield return WaitUntil(() => StoryFlags.Has("demo_r1_news_done"), 200f);
            yield return WaitUntil(() => ChoicePrompt() != "", 60f);
            Debug.Log("[DemoTests] the coda prompt: " + ChoicePrompt());
            StringAssert.Contains("take his mind", ChoicePrompt(), "the mk_edgar tutorial prompt");
            StringAssert.Contains("back door", ChoicePrompt(), "the other choice");
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "she walks while the prompt waits");
            Assert.IsFalse(PsychicPowers.EdgarUnlocked, "no mk_edgar before the choice");
        }

        [UnityTest]
        [Timeout(360000)] // the news (about 105 s) and the choice (about 27 s) come first: the default 180 s cut the test at 180.1 s (2026-12-06)
        public IEnumerator R1_BranchB_SheLeaves_HeCalls_TheFlagGoesUp_AndMkEdgarStillUnlocks()
        {
            yield return ToTheChoice();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            // The back door: the point of the choice step itself. Round 729 moved the coda rooms away from the hospital, and the point
            // went from plan metres into world metres with them (Act1World.CodaOffset), so the test reads it from the scene.
            ScriptStep choice = UnityEngine.Object.FindObjectsByType<ScriptedSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .SelectMany(s => s.steps).FirstOrDefault(st => st.kind == StepKind.Choice && st.otherFlag == "demo_r1_leave");
            Assert.IsNotNull(choice, "the R1 choice step");
            lucy.GetComponent<TankController>().Teleport(choice.point + Vector3.left * 0.2f, 90f);
            yield return WaitUntil(() => StoryFlags.Has("demo_r1_leave"), 3f);
            Assert.IsTrue(StoryFlags.Has("demo_r1_leave"), "her walk to the back door picks branch B");
            yield return null; // the sequence takes the prompt away on its next frame
            yield return null;
            Assert.AreEqual("", ChoicePrompt(), "the prompt goes after the choice");
            yield return WaitUntil(() => StoryFlags.Has("demo_r1_poster"), 60f);
            Assert.IsFalse(CutscenePlayer.IsPlaying, "no flashback in branch B (OPEN for Bruno)");
            Assert.IsTrue(StoryFlags.Has("coda_attendant_called"), "he called the police");
            Assert.IsTrue(PsychicPowers.EdgarUnlocked, "mk_edgar in both branches: R2 and R3 need it");
            Assert.IsFalse(GameObject.Find("Attendant").GetComponent<IDominable>().IsDominated, "she did not take him");
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "she walks");
            // Round 140: her first mind control, in R2, gives Queen's first line and the flashback.
            GameObject mechanic = GameObject.Find("Mechanic");
            lucy.GetComponent<TankController>().Teleport(mechanic.transform.position + Vector3.back * 3.4f, 0f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "R2", 3f);
            Domination.Take(mechanic.GetComponent<IDominable>(), lucy);
            Assert.IsTrue(StoryFlags.Has(Domination.FirstTakeFlag), "her first take");
            yield return WaitUntil(() => GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "QUEEN"), 5f);
            Assert.IsTrue(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Speaker == "QUEEN" && l.Text.Contains("You will obey")), "Queen's first line at the first take");
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 8f);
            Assert.IsTrue(CutscenePlayer.IsPlaying, "the flashback at the first take");
            CutscenePlayer.Skip();
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
            StoryFlags.Drop("coda_attendant_called");
            StoryFlags.Drop(Domination.FirstTakeFlag);
        }

        [UnityTest]
        [Timeout(360000)] // the news alone takes about 105 s (its wait allows 200 s): the default 180 s cut the test at 180.2 s
        public IEnumerator R1_ThePosterBeat_TheFlashback_UnlocksMkEdgar_AndTheAttendantFollows()
        {
            yield return Coda("R1", "demo_crown_gone", "demo_readout_on");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            Assert.IsFalse(PsychicPowers.EdgarUnlocked, "before the beat");
            lucy.GetComponent<TankController>().Teleport(GameObject.Find("Entry_R1").transform.position + Vector3.forward * 1.6f, 0f);
            // The news on the TV behind the till first (N1b, round 108): the beat waits for its end.
            Broadcast news = GameObject.Find("TV_Till").GetComponent<Broadcast>();
            yield return WaitUntil(() => news.Spoken > 0, 3f);
            Assert.IsTrue(news.Started, "the TV plays when she steps in");
            yield return new WaitForSeconds(3f);
            Assert.IsFalse(CutscenePlayer.IsPlaying, "the poster beat waits for the news");
            lucy.TryGetComponent(out Interactor hands);
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "she walks while it plays (the lockers: hands "
                + (hands != null ? hands.Current + " '" + hands.Text + "'" : "none") + ", down " + (lucy.TryGetComponent(out PlayerKnockdown kd) && kd.IsDown)
                + ", feeding " + (lucy.TryGetComponent(out Feeding fd) && fd.IsFeeding) + ", scan " + (lucy.TryGetComponent(out PsychicScanner sc) && sc.IsViewing)
                + ", charging " + powers.IsCharging + $", at {lucy.transform.position})");
            float r1t = Time.realtimeSinceStartup;
            yield return WaitUntil(() => StoryFlags.Has("demo_r1_news_done"), 200f);
            Debug.Log($"[DemoTests] R1: the news done {StoryFlags.Has("demo_r1_news_done")} after {Time.realtimeSinceStartup - r1t:0.0} s, spoken {news.Spoken}, band {news.Band}");
            Assert.IsTrue(news.Done, "the report ends");
            Assert.AreEqual("low", news.Band, "no kill in this test: the low band");
            StringAssert.StartsWith("Police are asking citizens", news.LastText, "cut off");
            Assert.IsTrue(news.closing.Any(l => l.picture.StartsWith("PLACEHOLDER") && l.picture.Contains("ID photo")), "round 145: her ID photo on the TV (a placeholder until the picture exists)");
            Assert.IsTrue(news.lines.Length >= 6 && news.closing.Length >= 4, "the writer's N1b: the report, then the description");
            // The choice (round 137): the mk_edgar key takes him (branch A).
            r1t = Time.realtimeSinceStartup;
            yield return WaitUntil(() => ChoicePrompt().Contains("take his mind"), 60f);
            Debug.Log($"[DemoTests] R1: the choice after {Time.realtimeSinceStartup - r1t:0.0} s: '{ChoicePrompt()}'");
            Assert.IsFalse(PsychicPowers.EdgarUnlocked, "no mk_edgar before the choice");
            StoryFlags.Raise("demo_r1_take");
            yield return WaitUntil(() => CutscenePlayer.IsPlaying, 40f);
            Assert.IsTrue(CutscenePlayer.IsPlaying, "the flashback");
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 25f);
            yield return WaitUntil(() => PsychicPowers.EdgarUnlocked, 8f);
            Assert.IsTrue(PsychicPowers.EdgarUnlocked, "the flag goes up");
            yield return null;
            GameObject attendant = GameObject.Find("Attendant");
            Assert.IsTrue(attendant.GetComponent<IDominable>().IsDominated, "he is hers, and she did not want it");
            Assert.AreEqual(100f, lucy.GetComponent<PsychicStats>().Mk(PowerKind.Domination), 0.01f, "the first take costs no MK");
            yield return WaitUntil(() => StoryFlags.Has("demo_r1_poster"), 20f);
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "she walks");
            Assert.AreEqual("EDGAR CAPSULE", Resources.Load<ItemDefinition>("Items/item_nalconmind").ShownName);
            Assert.IsFalse(StoryFlags.Has("coda_attendant_called"), "branch A: no call");
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
            StoryFlags.Drop(Domination.FirstTakeFlag);
        }

        [UnityTest]
        public IEnumerator R2_TheMechanicAtFullHp_SentToTheSwitch_OpensTheShutter_AndAKillOnlyBringsASpare()
        {
            yield return Coda("R2", "demo_crown_gone", "demo_readout_on", PsychicPowers.EdgarFlag);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            GameObject mechanic = GameObject.Find("Mechanic"), shutter = GameObject.Find("Shutter");
            Assert.IsNotNull(mechanic);
            Assert.IsTrue(shutter.activeInHierarchy, "the shutter is shut");
            tank.Teleport(mechanic.transform.position + Vector3.back * 3.4f, 0f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "R2", 3f);

            // A kill does not open it: a spare comes out.
            mechanic.GetComponent<Health>().TakeDamage(9999f);
            yield return WaitUntil(() => GameObject.Find("Spare_Mechanic") != null, GlorifiedBody.Story.SpareFigure.WaitSeconds + 3f);
            GameObject spare = GameObject.Find("Spare_Mechanic");
            Assert.IsNotNull(spare, "the spare comes");
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(shutter.activeInHierarchy, "the kill opened nothing");

            powers.Select(PowerKind.Domination);
            tank.Teleport(spare.transform.position + (Vector3.back * 3f), 0f);
            yield return null;
            Assert.IsNull(Domination.Refusal(spare.GetComponent<GlorifiedBody.Combat.LockOnTargetable>(), lucy.transform.position, powers.Selected.range, true), "she can take him");
            Domination.Take(spare.GetComponent<IDominable>(), lucy);
            Assert.IsTrue(Domination.Current.SendToSwitch(lucy.transform.position, powers.Selected.range), "the switch is in reach");
            yield return WaitUntil(() => StoryFlags.Has("demo_r2_shutter"), 15f);
            Assert.IsTrue(StoryFlags.Has("demo_r2_shutter"), $"he reached the switch; he stands at {spare.transform.position}");
            yield return null;
            Assert.IsFalse(shutter.activeInHierarchy, "the shutter opens");
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
        }

        [UnityTest]
        public IEnumerator R3_TheGuardMustBeHurt_SentToTheSwitch_TheBarrierRises_AndTheDemoEnds()
        {
            yield return Coda("R3", "demo_crown_gone", "demo_readout_on", PsychicPowers.EdgarFlag);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            GameObject guard = GameObject.Find("Guard_Booth");
            Assert.IsNotNull(guard);
            tank.Teleport(guard.transform.position + Vector3.back * 3.4f, 0f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "R3", 3f);
            var lockable = guard.GetComponent<GlorifiedBody.Combat.LockOnTargetable>();
            powers.Select(PowerKind.Domination);
            Assert.AreEqual("dom_not_hurt", Domination.Refusal(lockable, lucy.transform.position, powers.Selected.range, true), "unhurt: not weak enough");
            guard.GetComponent<Health>().TakeDamage(5f);
            yield return null;
            Assert.IsNull(Domination.Refusal(lockable, lucy.transform.position, powers.Selected.range, true));
            Domination.Take(guard.GetComponent<IDominable>(), lucy);
            foreach (GlorifiedBody.Interaction.SentSwitch sw in GlorifiedBody.Interaction.SentSwitch.All)
            {
                var route = new UnityEngine.AI.NavMeshPath();
                bool on = UnityEngine.AI.NavMesh.SamplePosition(guard.transform.position, out UnityEngine.AI.NavMeshHit g, 1f, UnityEngine.AI.NavMesh.AllAreas);
                bool got = on && UnityEngine.AI.NavMesh.CalculatePath(g.position, sw.Point, UnityEngine.AI.NavMesh.AllAreas, route);
                Debug.Log($"[DemoTests] R3 switch {PathOf(sw.transform)} at {sw.transform.position}, point {sw.Point}, used {sw.Used}, {Vector3.Distance(lucy.transform.position, sw.transform.position):0.0} m from her (reach {powers.Selected.range} x 2.5); the guard at {guard.transform.position} on the mesh {on}, the route {(got ? route.status.ToString() : "none")}; the point's mesh: {Nearest(sw.Point)}");
            }
            Assert.IsTrue(Domination.Current.SendToSwitch(lucy.transform.position, powers.Selected.range), "the switch is in reach");
            yield return WaitUntil(() => StoryFlags.Has("demo_r3_barrier"), 15f);
            Assert.IsTrue(StoryFlags.Has("demo_r3_barrier"), $"he reached the switch; he stands at {guard.transform.position}");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu", 20f);
            Assert.AreEqual("Main_Menu", SceneManager.GetActiveScene().name, "the title: the demo ends");
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
        }

        [UnityTest]
        public IEnumerator W11_TheWardSister_GivesTheKey_WhenSheAsks()
        {
            // Bruno, 2026-11-02: "the second way to grab cards from civvies is to simply interact/talk with them".
            yield return LoadWorld();
            GameObject sister = GameObject.Find("Ward_Sister");
            Assert.IsNotNull(sister);
            var talk = sister.GetComponent<GlorifiedBody.Interaction.CarrierTalk>();
            var carrier = sister.GetComponent<GlorifiedBody.Interaction.ItemCarrier>();
            Assert.IsNotNull(talk, "the unarmed carrier talks");
            Assert.IsTrue(talk.Available);
            Assert.IsTrue(carrier.ShowsItem, "the key on her belt");
            StringAssert.Contains("ask for the security post key", talk.Hint);

            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Vector3 at = sister.transform.position + sister.transform.forward * 1.1f;
            lucy.GetComponent<TankController>().Teleport(new Vector3(at.x, sister.transform.position.y, at.z), sister.transform.eulerAngles.y + 180f);
            yield return null;
            var hands = lucy.GetComponent<GlorifiedBody.Interaction.Interactor>();
            Assert.AreSame(talk, hands.FindFocus(), "the Interact key reaches her");
            Assert.AreEqual("given:office_key", talk.Confirm(hands));
            Assert.IsTrue(lucy.GetComponent<GlorifiedBody.Interaction.ItemInventory>().Has("office_key"), "the key is hers");
            Assert.IsFalse(sister.GetComponent<Health>().IsDead, "the sister lives");
            yield return null;
            Assert.IsFalse(carrier.ShowsItem, "the key leaves her belt");
            Assert.IsFalse(talk.Available, "once");
            Assert.IsTrue(GlorifiedBody.Subtitles.SubtitleService.Lines.Any(l => l.Text.Contains(GlorifiedBody.Interaction.CarrierTalk.LineGive)), "she says her line");

            // A death now drops nothing: the card is gone from the room.
            sister.GetComponent<Health>().TakeDamage(9999f);
            yield return new WaitForSeconds(GlorifiedBody.Interaction.ItemCarrier.FallSeconds + 0.3f);
            Assert.IsFalse(carrier.Dropped, "no second card beside the body");
        }

        [UnityTest]
        public IEnumerator Start_OpensOnTheWake_NoFrameOfTheGameBeforeIt()
        {
            // Bruno, 2026-11-04: "we see the game screen, then it fades to the cutscene. it needs to start on the curscene
            // right away".
            GameManager.Instance.LoadLevel(World);
            // Round 537: since the loading screen (round 476) the level starts behind it; the wake follows the end of the load.
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && !GlorifiedBody.UI.LoadingScreen.Busy, 60f);
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            Assert.IsFalse(GlorifiedBody.UI.LoadingScreen.Busy, "the load ends");
            int frames = 0;
            float shown = -1f;
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.ShowsPicture && Time.realtimeSinceStartup - t0 < 5f)
            {
                Assert.Greater(GlorifiedBody.UI.ScreenFade.Alpha, 0.99f, $"frame {frames} of the world: the screen stays black until the cutscene shows");
                frames++;
                yield return null;
            }
            shown = Time.realtimeSinceStartup - t0;
            Debug.Log($"[DemoTests] the wake shows after {frames} frames, {shown:0.00} s");
            Assert.IsTrue(CutscenePlayer.ShowsPicture, "the wake shows");
            Assert.AreEqual("01_the_wake", CutscenePlayer.Current);
            Assert.Less(shown, 0.5f, "right away: no breath and no fade before it");
        }

        [UnityTest]
        public IEnumerator H1_IsTheQuietRoom_NoBeatAnywhereInIt_NoLineToTheScientist()
        {
            // Bruno, 2026-11-05 (W1 then, the cell H1 since round 118, CANON: "the very first room, no enemies and no pressure").
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            ScriptedSequence meet = GameObject.Find("H2_Scientist").GetComponent<ScriptedSequence>();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            Assert.AreEqual("H1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "she wakes in H1");
            float toDoor = lucy.transform.position.x - 25f;
            Debug.Log($"[DemoTests] from her start to the doorway: {toDoor:0.0} m");
            Assert.GreaterOrEqual(toDoor, 3.5f, "room to walk before the door (the cell is 6 m, the writer's map v3)");

            yield return WaitUntil(() => UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Any(b => b.name == "Scientist_Knife"), 5f);
            SoldierBrain knife = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).First(b => b.name == "Scientist_Knife");
            Assert.AreEqual("H2", GlorifiedBody.Rooms.Room.At(knife.transform.position + Vector3.up * 0.1f).id, "he stands in the next room");
            int solid = LayerMask.GetMask("Default");
            Vector3 hisChest = knife.transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            int checkedPoints = 0;
            var openLines = new List<string>();
            for (float x = 25.5f; x < 31f; x += 0.5f)
                for (float z = 33.5f; z < 38f; z += 0.5f)
                {
                    Vector3 from = new Vector3(x, GlorifiedBody.Characters.Body.ChestHeight, z);
                    checkedPoints++;
                    if (!Physics.Linecast(from, hisChest, solid, QueryTriggerInteraction.Ignore)) openLines.Add($"({x},{z})");
                }
            if (openLines.Count > 0)
            {
                Vector3 probe = new Vector3(26f, GlorifiedBody.Characters.Body.ChestHeight, 35.5f);
                Debug.Log($"[DemoTests] H1 quiet room: him at {knife.transform.position}; open lines {openLines.Count} of {checkedPoints}: {string.Join(" ", openLines)}; from {probe}, the things on the line: {string.Join(", ", Physics.RaycastAll(probe, hisChest - probe, Vector3.Distance(probe, hisChest), ~0, QueryTriggerInteraction.Ignore).Select(h => PathOf(h.collider.transform) + " layer " + h.collider.gameObject.layer))}");
            }
            Assert.IsEmpty(openLines, $"no line to him from {checkedPoints} points of H1: she cannot lock on or wake him from the quiet room");

            foreach (Vector3 point in new[] { new Vector3(25.6f, 0f, 34f), new Vector3(25.6f, 0f, 37.4f), new Vector3(25.4f, 0f, 35.5f), new Vector3(28f, 0f, 33.6f), new Vector3(30.5f, 0f, 37.4f) })
            {
                tank.Teleport(point, 270f);
                yield return new WaitForSeconds(0.3f);
                Assert.AreEqual("H1", GlorifiedBody.Rooms.RoomTracker.CurrentId, $"at {point}");
                Assert.IsFalse(meet.Running || meet.Done, $"at {point}: no scientist yet");
                Assert.IsFalse(knife.Alerted, $"at {point}: he does not know");
            }
        }

        [UnityTest]
        public IEnumerator EveryExit_ShowsInTheCameraOfTheFloorInFrontOfIt()
        {
            // Bruno, 2026-11-05: "although i get good visuals on the room i also need to see the exits; in some rooms the
            // doors/exits are in a blind spot".
            yield return LoadWorld();
            yield return new WaitForSeconds(0.2f);
            FixedCameraDirector director = UnityEngine.Object.FindAnyObjectByType<FixedCameraDirector>();
            int exits = GlorifiedBody.Rooms.Room.All.Sum(r => r.exits.Length);
            List<string> missing = GlorifiedBody.Automation.CameraCoverage.ExitsOutOfView(director);
            Debug.Log($"[DemoTests] exits: {missing.Count} of {exits} out of view: {string.Join("; ", missing)}");
            Assert.Greater(exits, 40, "the demo's doorways");
            Assert.IsEmpty(missing, "every exit shows in its camera");
        }

        [UnityTest]
        public IEnumerator TheGuardWithTheScan_FightsLikeTheOther_AndCowersOnlyByFear()
        {
            // Bruno, 2026-11-05: "what is the deal with this scannable guard? he won't attack and keeps turning its back on me?"
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            tank.Teleport(new Vector3(1.5f, 0f, 3f), 180f); // W5, in front of the two guards
            SoldierBrain[] all = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None);
            SoldierBrain plain = all.First(b => b.name == "Guard_A");
            SoldierBrain scanned = all.First(b => b.name == "Guard_B");
            Assert.IsNull(plain.GetComponent<GlorifiedBody.Interaction.Scannable>(), "the other guard has no scan");
            Assert.IsNotNull(scanned.GetComponent<GlorifiedBody.Interaction.Scannable>(), "this guard has a scan");
            bool aims = false;
            float t0 = Time.time;
            while (!aims && Time.time - t0 < 25f) { aims = scanned.Gun.HoldsSlot; yield return null; }
            Assert.IsTrue(aims, "with no fear he aims at her, as the other one does");
            Assert.AreEqual(0, scanned.GetComponent<EnemyMorale>().Fear);
            scanned.GetComponent<EnemyMorale>().SeeFeed("test"); // +2: one gruesome sight
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(scanned.Retreating, "one gruesome sight is not enough (the limit of a guard is 3)");
            scanned.GetComponent<EnemyMorale>().SeeFeed("test"); // +2: at the limit
            yield return WaitUntil(() => scanned.Current == SoldierBrain.Phase.Cower, 12f);
            Assert.AreEqual(SoldierBrain.Phase.Cower, scanned.Current, "at the limit he runs and cowers");
            foreach (Vector3 her in new[] { scanned.transform.position + Vector3.forward * 2f, scanned.transform.position + Vector3.right * 1.5f })
            {
                tank.Teleport(her, 180f);
                yield return new WaitForSeconds(1.5f);
                Vector3 toHer = lucy.transform.position - scanned.transform.position;
                toHer.y = 0f;
                float dot = Vector3.Dot(scanned.transform.forward, toHer.normalized);
                Debug.Log($"[DemoTests] the cowering guard: facing dot {dot:0.00} with her at {her}");
                Assert.Less(dot, -0.5f, "he turns his back to her, wherever she stands");
                Assert.IsFalse(scanned.Gun.HoldsSlot, "and he does not aim");
            }
        }

        [UnityTest]
        public IEnumerator AFigureThatCowers_SaysItGaveUp_WhenSheComesNear_OnlyThen()
        {
            // Bruno, 2026-11-05: yes to a clearer sign for a guard who cowers. The lines are the writer's (barks.csv, cower_*).
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            SoldierBrain[] all = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None);
            foreach ((string who, Vector3 start) in new[]
            {
                // W5, the south corridor (z -9 to 11). Bruno, 2026-12-14: "start her farther". The W5 props of T86 gave him a cower spot
                // 4.00 m from the old start (1.5, 0, 3), inside his 4 m line range, so he spoke before the test came near.
                ("Guard_A", new Vector3(1.5f, 0f, 7f)),
                ("Scientist_B", new Vector3(12.5f, 0f, 26f)), // the gallery H7 since the Hold (round 118)
            })
            {
                SoldierBrain figure = all.First(b => b.name == who);
                tank.Teleport(start, 180f);
                yield return new WaitForSeconds(0.2f);
                EnemyMorale morale = figure.GetComponent<EnemyMorale>();
                morale.SeeFeed("test");
                morale.SeeFeed("test");
                yield return WaitUntil(() => figure.Current == SoldierBrain.Phase.Cower, 12f);
                Assert.AreEqual(SoldierBrain.Phase.Cower, figure.Current, who + " cowers");
                // Bruno, 2026-11-05: "cowering figure drop its weapon".
                EnemyGun weapon = figure.GetComponent<EnemyGun>();
                Assert.IsTrue(weapon.Dropped, who + " drops his weapon");
                Assert.IsNull(weapon.Model.parent, who + ": the weapon left his hands");
                yield return new WaitForSeconds(2f);
                Debug.Log($"[DemoTests] {who}: the weapon lies at y {weapon.Model.position.y:0.00}, his root at y {figure.transform.position.y:0.00}, {Vector3.Distance(weapon.Model.position, figure.transform.position):0.00} m from him");
                Assert.Less(Mathf.Abs(weapon.Model.position.y - figure.transform.position.y), 0.4f, who + ": the weapon lies on the floor");
                Vector3 at = figure.transform.position;
                Vector3 far = at + (start - at).normalized * Mathf.Min(6f, Vector3.Distance(start, at));
                bool startFar = Vector3.Distance(far, at) > 4.5f;
                if (startFar) tank.Teleport(far, 180f);
                yield return new WaitForSeconds(0.3f);
                // The writer's "cower" rows of his personality (BarkBook, 2026-11-13): a guard who panics is broken (round 134).
                BarkVoice voice = BarkVoice.Of(figure.gameObject);
                if (who == "Guard_A") Assert.AreEqual(BarkVoice.Broken, voice.Personality, who + ": a guard who panics is broken");
                List<BarkRow> rows = BarkBook.RowsFor(voice.Enemy, voice.Personality, BarkSituation.Cower);
                string[] lines = rows.OrderByDescending(r => r.first).Select(r => r.line).ToArray();
                Assert.IsTrue(rows.Any(r => r.first), who + ": a 'plays first' row for " + voice.Personality);
                int before = Bark.CountOf(figure.gameObject);
                int dropped0 = Bark.Dropped;
                // Round 736: who else speaks while she comes near (the two-voice rule: two voices at most, one of each archetype).
                var heard = new List<string>();
                float heardFrom = Time.time;
                Action<GameObject, string> listen = (speaker, said) => heard.Add($"{Time.time - heardFrom:0.0}s {speaker.name} ({Bark.ArchetypeOf(speaker)})");
                Bark.Spoken += listen;
                if (startFar)
                {
                    yield return new WaitForSeconds(1f);
                    Assert.AreEqual(before, Bark.CountOf(figure.gameObject), who + ": she is far, he says nothing");
                }
                bool couldSpeak = Bark.CanSpeak(figure.gameObject);
                int voices0 = Bark.Speaking;
                tank.Teleport(at + Vector3.forward * 1.5f, 180f);
                yield return new WaitForSeconds(0.5f);
                // His state, for a failure: a cowering figure measures the 4 m to TargetPosition (the team's last sighting while she is hidden).
                string state = $" (phase {figure.Current}, alerted {figure.Alerted}, team {(figure.Team != null ? (figure.Team.HerHidden ? "hidden, last seen " + figure.Team.LastSeen.ToString("F1") : "sees her") : "none")}, "
                    + $"target {figure.TargetPosition:F1}, her {lucy.transform.position:F1}, him {figure.transform.position:F1}, same room {GlorifiedBody.Rooms.Room.Same(figure.transform.position, lucy.transform.position)}, "
                    + $"lines dropped by the two-voice rule since she came {Bark.Dropped - dropped0}, voices now {Bark.Speaking}, his archetype {Bark.ArchetypeOf(figure.gameObject)}, heard: {string.Join(", ", heard)}, when she came: voices {voices0}, he could speak {couldSpeak})";
                Bark.Spoken -= listen;
                Debug.Log("[DemoTests] " + who + " near:" + state);
                Assert.AreEqual(before + 1, Bark.CountOf(figure.gameObject), who + ": she comes near, he speaks" + state);
                Assert.AreEqual(lines[0], figure.GetComponent<Bark>().Shown, who + ": the plainest line first");
                yield return new WaitForSeconds(6.5f);
                Assert.AreEqual(before + 2, Bark.CountOf(figure.gameObject), who + ": another line after the gap");
                Assert.Contains(figure.GetComponent<Bark>().Shown, lines, who + ": from his own list");
                Assert.AreNotEqual(lines[0], figure.GetComponent<Bark>().Shown, who + ": no repeat");
            }
        }

        [UnityTest]
        public IEnumerator TheCoverMap_FindsCover_InTheRooms_WithNoMarks()
        {
            // Bruno, 2026-11-06: "the ai does not take cover because there are no places assigned ... adding them manuially one by
            // one is a non-starter".
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            yield return new WaitForSeconds(0.5f); // the carving of the props
            IReadOnlyList<CoverSpot> spots = CoverMap.Spots;
            var perRoom = spots.GroupBy(c => GlorifiedBody.Rooms.Room.At(c.Position + Vector3.up * 0.1f)?.id ?? "?").OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}");
            Debug.Log($"[DemoTests] cover: {spots.Count} spots in {CoverMap.BuildMilliseconds:0} ms: low {spots.Count(c => c.Low)}, corners {spots.Count(c => !c.Low)}, on a breakable {spots.Count(c => c.Piece != null)}; {string.Join(" ", perRoom)}");
            Assert.Less(CoverMap.BuildMilliseconds, 1500f, "the scan costs little at the first fight");
            Assert.IsTrue(spots.Any(c => c.Low && c.Piece != null), "low cover that breaks (a desk, a cabinet)");
            Assert.IsTrue(spots.Any(c => c.Low && c.Piece == null), "low cover that does not break: a counter");
            GlorifiedBody.Rooms.Room g2 = GlorifiedBody.Rooms.Room.Of("G2");
            Assert.IsTrue(spots.Any(c => !c.Low && g2.Contains(c.Position + Vector3.up * 0.1f)), "a corner in G2: its columns");
            foreach (CoverSpot c in spots.Take(50))
            {
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(c.FirePoint, out _, 0.3f, UnityEngine.AI.NavMesh.AllAreas), "a soldier can stand there");
                Assert.AreEqual(1f, c.Facing.magnitude, 0.01f);
            }
            Assert.IsFalse(spots.Any(c => c.Piece != null && !c.Piece.IsCover), "a door leaf or a low box is no cover");
        }

        [UnityTest]
        public IEnumerator TheProps_BreakByType_AnItemFalls_AndTheWayOpens()
        {
            // Bruno, 2026-11-06: "add some prop types".
            yield return LoadWorld();
            yield return new WaitForSeconds(0.5f);
            Destruction.Breakable[] all = UnityEngine.Object.FindObjectsByType<Destruction.Breakable>(FindObjectsSortMode.None);
            Destruction.Breakable Named(string n) => all.FirstOrDefault(b => b.name == n);
            Assert.IsNull(Named("Planter_0"), "a planter does not break: she moves it (§10.5)");
            Assert.IsNotNull(GameObject.Find("Planter_0").GetComponent<GlorifiedBody.Interaction.MovableProp>(), "a planter she moves");
            Assert.IsNotNull(Named("Desk_A"), "a desk breaks");
            Assert.IsNull(all.FirstOrDefault(b => b.name == "Counter"), "a counter does not");
            Destruction.Breakable bin = all.FirstOrDefault(b => b.name.StartsWith("Box_"));
            Assert.IsNotNull(bin, "a box breaks");
            Assert.IsFalse(bin.IsCover, "a low box is no cover");
            // L7 lies on Desk_A in W10.
            GameObject note = GameObject.Find("L7_Session_Note");
            Assert.IsNotNull(note);
            Destruction.Breakable desk = Named("Desk_A");
            Vector3 middle = desk.Bounds.center;
            middle.y = desk.Bounds.min.y;
            Assert.IsFalse(UnityEngine.AI.NavMesh.SamplePosition(middle, out _, 0.2f, UnityEngine.AI.NavMesh.AllAreas), "she and they walk around the desk");
            desk.Break(desk.Bounds.center, Vector3.forward);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(desk.IsBroken);
            Assert.Less(note.transform.position.y - desk.Bounds.min.y, 0.2f, "the note lies on the floor");
            Assert.IsTrue(note.GetComponent<GlorifiedBody.Interaction.ItemPickup>().Available, "she can still take it");
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(middle, out _, 0.2f, UnityEngine.AI.NavMesh.AllAreas), "the way opens");
        }

        /// <summary>
        /// The filters of SoldierBrain.TryCoverSpot in its order, with its numbers (round 736: the log of a fight with no cover). Each
        /// count is the spots left after that filter. The side is the flank slot of FlankBoard (a flanker looks 50 degrees round it).
        /// </summary>
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static string CoverFilters(SoldierBrain b, Vector3 her)
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            float preferred = (float)typeof(SoldierBrain).GetField("preferredRange", flags).GetValue(b);
            bool back = b.Team != null && b.Team.FallingBack;
            float nearest = Mathf.Max(b.Team == null ? 3f : back ? 7f : 3f, b.Gun.MinAttackDistance + 0.6f);
            float farthest = Mathf.Min(b.Gun.Range, preferred + 4f);
            Vector3? side = null;
            if (b.Style == SoldierBrain.Approach.Flank && FlankBoard.SlotOf(b).HasValue && FlankBoard.Axis.HasValue)
                side = Quaternion.Euler(0f, FlankBoard.SlotOf(b).Value, 0f) * FlankBoard.Axis.Value;
            Vector3 chest = her + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            int usable = 0, height = 0, leaves = 0, ranged = 0, facing = 0, sided = 0, walkable = 0;
            var options = new List<(float cost, CoverSpot spot)>();
            foreach (CoverSpot o in CoverMap.Spots)
            {
                if (!o.Usable || (o.Owner != null && o.Owner != b)) continue;
                usable++;
                Vector3 fire = o.FirePoint;
                if (Mathf.Abs(fire.y - b.transform.position.y) > 1.5f) continue;
                height++;
                if (b.Team != null && Flat(fire - b.transform.position).magnitude < 1.5f) continue;
                leaves++;
                Vector3 away = Flat(fire - her);
                float range = away.magnitude;
                if (range < nearest || range > farthest) continue;
                ranged++;
                if (Vector3.Dot(o.Facing, -away / range) < 0.5f) continue;
                facing++;
                if (side.HasValue && Vector3.Angle(side.Value, away) > 50f) continue;
                sided++;
                float cost = Flat(b.transform.position - fire).magnitude;
                if (cost > 14f) continue;
                walkable++;
                options.Add((cost + (o.Low ? 0f : 3f), o));
            }
            options.Sort((x, y) => x.cost.CompareTo(y.cost));
            int blockers = LayerMask.GetMask("Default");
            int free = 0, tried = 0, line = 0, hide = 0, path = 0, clear = 0;
            foreach ((float cost, CoverSpot o) in options)
            {
                if (!CoverMap.Free(o, b)) continue;
                free++;
                if (++tried > 12) break;
                if (Physics.Linecast(o.FirePoint + Vector3.up * GlorifiedBody.Characters.Body.MuzzleHeight, chest, blockers, QueryTriggerInteraction.Ignore)) continue;
                line++;
                float hideHeight = o.Low ? 0.7f : GlorifiedBody.Characters.Body.ChestHeight;
                if (!Physics.Linecast(o.Position + Vector3.up * hideHeight, chest, blockers, QueryTriggerInteraction.Ignore)) continue;
                hide++;
                var np = new UnityEngine.AI.NavMeshPath();
                if (!UnityEngine.AI.NavMesh.CalculatePath(b.transform.position, o.FirePoint, UnityEngine.AI.NavMesh.AllAreas, np) || np.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                path++;
                bool passes = false;
                for (int i = 0; i + 1 < np.corners.Length && !passes; i++)
                {
                    Vector3 seg = Flat(np.corners[i + 1] - np.corners[i]);
                    float len = seg.magnitude;
                    if (len < 0.01f) continue;
                    Vector3 from = Flat(her - np.corners[i]);
                    float along = Mathf.Clamp(Vector3.Dot(from, seg / len), 0f, len);
                    passes = (from - seg / len * along).sqrMagnitude < 9f;
                }
                if (!passes) clear++;
            }
            return $"range {nearest:0.0} to {farthest:0.0} m (preferred {preferred:0.0}, falling back {back}), side {(side.HasValue ? FlankBoard.SlotOf(b).Value.ToString("0") + " deg" : "any")}; " +
                   $"usable {usable}, height {height}, a bound leaves {leaves}, in range {ranged}, facing her {facing}, on his side {sided}, within 14 m {walkable}; " +
                   $"free {free}, of the 12 tried: a line to fire {line}, hidden {hide}, a full path {path}, a path clear of her by 3 m {clear}";
        }

        [UnityTest]
        public IEnumerator ASoldier_TakesCover_HidesBetweenShots_StandsToFire_AndLeavesWhenSheGetsPast()
        {
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.AddShort(-PsychicStats.MaxShort);
            TankController tank = lucy.GetComponent<TankController>();
            Vector3 g2 = GlorifiedBody.Rooms.Room.Of("G2").transform.position;
            // The six of the Dining Hall stay in the scene: they hear this fight and hold their post (round 130, "Stay at post").
            tank.Teleport(g2 + new Vector3(19f, 0f, 1f), 90f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G2", 3f);
            SoldierBrain[] pairs = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Soldier_Pair")).ToArray();
            Assert.AreEqual(4, pairs.Length, "the fireteam of G2");
            SoldierBrain ducking = null;
            float t0 = Time.time;
            var everCover = new Dictionary<SoldierBrain, string>();
            var everPhases = pairs.ToDictionary(b => b, b => new HashSet<string>());
            while (ducking == null && Time.time - t0 < 40f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                foreach (SoldierBrain b in pairs)
                {
                    everPhases[b].Add(b.Current.ToString());
                    if (b.HeldCover != null && !everCover.ContainsKey(b)) everCover[b] = $"{(b.HeldCover.Low ? "low" : "corner")} at {Time.time - t0:0.0} s";
                }
                ducking = pairs.FirstOrDefault(b => b.Current == SoldierBrain.Phase.Duck && b.GetComponent<GlorifiedBody.Combat.IFrontGuard>() == null);
                if (ducking == null) yield return null;
            }
            foreach (SoldierBrain b in pairs) Debug.Log($"[DemoTests] TryCoverSpot now for {b.name} ({b.Current}, at {Flat(b.transform.position - lucy.transform.position).magnitude:0.0} m from her): " + CoverFilters(b, lucy.transform.position));
            Debug.Log("[DemoTests] the pairs in the wait: " + string.Join("; ", pairs.Select(b => $"{b.name} moves {b.Moves}, phases {string.Join("/", everPhases[b])}, cover {(everCover.TryGetValue(b, out string c) ? c : "never")}, flank slot {FlankBoard.SlotOf(b)?.ToString() ?? "none"}")));
            Debug.Log($"[DemoTests] after {Time.time - t0:0.0} s: " + string.Join("; ", pairs.Select(b => $"{b.name} {b.Current} cover={(b.HeldCover == null ? "none" : (b.HeldCover.Low ? "low " : "corner ") + (b.Cover != null ? b.Cover.name : "solid"))} ducks={b.Ducks}")));
            Debug.Log("[DemoTests] the hall's squad then: " + string.Join("; ", UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => !b.name.StartsWith("Soldier_Pair"))
                .Select(b => $"{b.name} {b.Current} alerted={b.Alerted} postHeld={b.PostHeld} team={(b.Team != null ? b.Team.GetHashCode().ToString() : "none")} room={GlorifiedBody.Rooms.Room.At(b.transform.position + Vector3.up * 0.1f)?.id}"))
                + " | the pairs' team " + string.Join(",", pairs.Select(b => b.Team != null ? b.Team.GetHashCode().ToString() + ":" + b.Team.GetType().Name : "none")));
            if (ducking == null)
            {
                // The red pass of 2026-11-22: which rule of SoldierBrain.TryCoverSpot leaves each soldier with no spot (the same filters, in order).
                Vector3 herChest = lucy.transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
                int blockers = LayerMask.GetMask("Default");
                foreach (SoldierBrain b in pairs)
                {
                    int near = 0, ranged = 0, facing = 0, fireClear = 0, hidden = 0, walk = 0;
                    foreach (CoverSpot o in CoverMap.Spots)
                    {
                        if (!o.Usable) continue;
                        Vector3 fire = o.FirePoint;
                        if (Mathf.Abs(fire.y - b.transform.position.y) > 1.5f) continue;
                        Vector3 flat = fire - b.transform.position;
                        flat.y = 0f;
                        if (flat.magnitude > 14f) continue;
                        near++;
                        Vector3 away = fire - lucy.transform.position;
                        away.y = 0f;
                        float range = away.magnitude;
                        if (range < 2.5f || range > b.Gun.Range) continue;
                        ranged++;
                        if (Vector3.Dot(o.Facing, -away / range) < 0.5f) continue;
                        facing++;
                        if (Physics.Linecast(fire + Vector3.up * GlorifiedBody.Characters.Body.MuzzleHeight, herChest, blockers, QueryTriggerInteraction.Ignore)) continue;
                        fireClear++;
                        float hideHeight = o.Low ? 0.7f : GlorifiedBody.Characters.Body.ChestHeight;
                        if (!Physics.Linecast(o.Position + Vector3.up * hideHeight, herChest, blockers, QueryTriggerInteraction.Ignore)) continue;
                        hidden++;
                        var np = new UnityEngine.AI.NavMeshPath();
                        if (UnityEngine.AI.NavMesh.CalculatePath(b.transform.position, fire, UnityEngine.AI.NavMesh.AllAreas, np) && np.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) walk++;
                    }
                    Debug.Log($"[DemoTests] cover for {b.name} at {b.transform.position} (her {lucy.transform.position}): {CoverMap.Spots.Count} spots, {near} within 14 m, {ranged} in range, {facing} facing her, {fireClear} with a line to fire, {hidden} that hide him, {walk} on a full path; style {b.Style}, team {b.Team != null}, gun range {b.Gun.Range:0.0}");
                    Debug.Log($"[DemoTests] TryCoverSpot for {b.name}: " + CoverFilters(b, lucy.transform.position));
                }
            }
            Assert.IsNotNull(ducking, "a soldier takes cover in the fight, and hides between shots");
            SoldierBrain[] hall = GameObject.Find("Hall_Team").GetComponentsInChildren<SoldierBrain>();
            Assert.AreEqual(6, hall.Length, "the six of the Dining Hall are in the scene");
            Assert.IsTrue(hall.All(b => !b.Alerted), "round 130: the hall's squad holds its post during the fight in G2");
            Assert.Greater(Vector3.Distance(ducking.transform.position, lucy.transform.position), 2.5f, "he stays off her: no charge to cover");
            CoverSpot spot = ducking.HeldCover;
            Assert.IsNotNull(spot);
            LockOnTargetable lockable = ducking.GetComponent<LockOnTargetable>();
            yield return WaitUntil(() => lockable.InCover || ducking.Current != SoldierBrain.Phase.Duck, 4f);
            if (lockable.InCover) Assert.LessOrEqual(Vector3.Distance(Vector3.ProjectOnPlane(ducking.transform.position, Vector3.up), Vector3.ProjectOnPlane(spot.Position, Vector3.up)), 1.25f, "he hides at his spot, not in the open");
            yield return new WaitForSeconds(0.2f);
            Debug.Log($"[DemoTests] {ducking.name} at {ducking.transform.position}, her at {lucy.transform.position}, phase {ducking.Current}, {(spot.Low ? "low" : "corner")} {(spot.Piece != null ? spot.Piece.name : "solid")}, " +
                      $"his spot {spot.Position}, {Vector3.Distance(Vector3.ProjectOnPlane(ducking.transform.position, Vector3.up), Vector3.ProjectOnPlane(spot.Position, Vector3.up)):0.00} m off it, in cover {lockable.InCover}");
            Health health = ducking.GetComponent<Health>();
            float before = health.CurrentHealth;
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            powers.Select(PowerKind.Blast);
            stats.DebugSet(45f, 0f);
            if (ducking.Current == SoldierBrain.Phase.Duck && lockable.InCover)
            {
                powers.FireAt(powers.Selected, 0.5f, lockable, 1f);
                Assert.AreEqual(before, health.CurrentHealth, 0.01f, "her power stops on the cover while he hides");
            }
            int shots = ducking.Gun.ShotsFired;
            t0 = Time.time;
            bool stood = false;
            while (ducking.Gun.ShotsFired == shots && Time.time - t0 < 15f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                stood |= !lockable.InCover;
                yield return null;
            }
            Assert.IsTrue(stood, "he stands");
            Assert.Greater(ducking.Gun.ShotsFired, shots, "and fires");
            Assert.IsFalse(lockable.InCover, "he is open while he fires");
            // She gets past the thing: the spot no longer works, and he leaves it.
            Vector3 past = ducking.transform.position - spot.Facing * 3f;
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(past, out UnityEngine.AI.NavMeshHit on, 2f, UnityEngine.AI.NavMesh.AllAreas));
            tank.Teleport(on.position, 0f);
            t0 = Time.time;
            while (ducking.HeldCover == spot && Time.time - t0 < 10f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                yield return null;
            }
            Assert.AreNotEqual(spot, ducking.HeldCover, "she stands on his side: he leaves that spot");
        }

        private const float MeleeLine = 3f; // m: round 385, SoldierBrain.CoverMinRange and TeamMinRange

        private IEnumerator InG2(System.Action<SoldierBrain[], PsychicStats> ready)
        {
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.AddShort(-PsychicStats.MaxShort);
            lucy.GetComponent<TankController>().Teleport(GlorifiedBody.Rooms.Room.Of("G2").transform.position + new Vector3(16f, 0f, 1f), 90f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G2", 3f);
            ready(UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Soldier_Pair")).ToArray(), stats);
        }

        [UnityTest]
        public IEnumerator TheFireteam_Bounds_OneElementMoves_WhileTheOtherFires()
        {
            // Bruno, 2026-11-05: "they need to be (and look and feel like) an organized team".
            yield return LoadWorld();
            SoldierBrain[] team = null;
            PsychicStats stats = null;
            yield return InG2((t, s) => { team = t; stats = s; });
            Assert.AreEqual(4, team.Length);
            // The trace of 2026-12-15 (the old check, an average of 4.2 m to the nearest soldier, failed in 6 of 31 runs): for each
            // soldier his orders (phase, spot, cover) from the time she comes, the first time he stands inside 3 m of her, and how
            // long he stays there. 18 of those runs had the trace: the 3 that failed had one soldier inside the 3 m line of round 385, the 15 that passed had none.
            GameObject her = GameObject.FindGameObjectWithTag("Player");
            float came = Time.time;
            var trail = new Dictionary<SoldierBrain, List<string>>();
            var lastOrder = new Dictionary<SoldierBrain, (Vector3 spot, SoldierBrain.Phase phase)>();
            var inside = new Dictionary<SoldierBrain, float>();
            var least = new Dictionary<SoldierBrain, float>();
            var crossed = new Dictionary<SoldierBrain, string>();
            var charges = new List<string>();
            FireTeam traced = null;
            // His path: a sample each 0.25 s (the time, x and z, the phase), the last 10 s; the first one inside 3 m keeps the paths of all four.
            var path = new Dictionary<SoldierBrain, List<string>>();
            float nextSample = 0f;
            string paths = null;
            System.Action track = () =>
            {
                bool sample = Time.time >= nextSample;
                if (sample) nextSample = Time.time + 0.25f;
                foreach (SoldierBrain b in team)
                {
                    if (b == null) continue;
                    if (!trail.ContainsKey(b)) { trail[b] = new List<string>(); path[b] = new List<string>(); inside[b] = 0f; least[b] = float.MaxValue; lastOrder[b] = (new Vector3(float.NaN, 0f, 0f), SoldierBrain.Phase.Idle); }
                    float d = Flat(b.transform.position - her.transform.position).magnitude;
                    if (sample)
                    {
                        path[b].Add($"{Time.time - came:0.0}:{b.transform.position.x:0.0},{b.transform.position.z:0.0},{b.Current.ToString()[0]}{(b.Current == SoldierBrain.Phase.Duck ? "u" : "")}");
                        if (path[b].Count > 40) path[b].RemoveAt(0);
                    }
                    if (b.Spot != lastOrder[b].spot || b.Current != lastOrder[b].phase)
                    {
                        lastOrder[b] = (b.Spot, b.Current);
                        // A charge by order: he stands outside the line (0.3 m for the walk of the frame), and his walk goes to a spot inside it.
                        if (b.Current == SoldierBrain.Phase.Move && d >= MeleeLine + 0.3f && Flat(b.Spot - her.transform.position).magnitude < MeleeLine)
                            charges.Add($"{b.name} at {Time.time - came:0.0} s, from {d:0.0} m to a spot {Flat(b.Spot - her.transform.position).magnitude:0.0} m from her");
                        trail[b].Add($"{Time.time - came:0.0} s {b.Current} at {d:0.0} m, spot {Flat(b.Spot - her.transform.position).magnitude:0.0} m" +
                                     (b.HeldCover != null ? $", {(b.HeldCover.Low ? "low" : "corner")} cover, fire point {Flat(b.HeldCover.FirePoint - her.transform.position).magnitude:0.0} m" : "") +
                                     (traced != null ? $", his element {traced.ElementOf(b)}, moving {traced.MovingElement}" : ""));
                    }
                    least[b] = Mathf.Min(least[b], d);
                    if (d >= MeleeLine) continue;
                    inside[b] += Time.deltaTime;
                    if (!crossed.ContainsKey(b)) crossed[b] = $"{Time.time - came:0.0} s, at {b.transform.position}, her at {her.transform.position}";
                    if (paths == null) paths = $"{b.name} came inside 3 m of her at {Time.time - came:0.0} s, his spot {b.Spot.x:0.0},{b.Spot.z:0.0}, her at {her.transform.position.x:0.0},{her.transform.position.z:0.0}; the paths before it: " + string.Join(" | ", team.Where(o => o != null && path.ContainsKey(o)).Select(o => o.name + " (spot " + $"{o.Spot.x:0.0},{o.Spot.z:0.0}" + ") " + string.Join(" ", path[o])));
                }
            };
            yield return WaitUntil(() => { track(); return team.All(b => b.Team != null); }, 8f);
            FireTeam fire = team[0].Team;
            traced = fire;
            Assert.IsNotNull(fire, "they join a team");
            Assert.IsTrue(team.All(b => b.Team == fire), "one team");
            // Others near hear the fight and join (the fireteam of G5).
            for (float wait = Time.time; Time.time - wait < 3f;) { track(); yield return null; }
            team = fire.Members.ToArray();
            Assert.GreaterOrEqual(team.Length, 4);
            Assert.LessOrEqual(Mathf.Abs(team.Count(b => fire.ElementOf(b) == 0) - team.Count(b => fire.ElementOf(b) == 1)), 1, "two even elements");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            int frames = 0, bothMoving = 0, shots0 = 0, shots1 = 0, moves0 = 0, moves1 = 0;
            float nearestSum = 0f;
            int[] startShots = team.Select(b => b.Gun.ShotsFired).ToArray();
            int[] startMoves = team.Select(b => b.Moves).ToArray();
            float t0 = Time.time;
            int swapsAtStart = fire.Swaps;
            while (Time.time - t0 < 30f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                frames++;
                bool e0 = team.Any(b => fire.ElementOf(b) == 0 && b.Current == SoldierBrain.Phase.Move);
                bool e1 = team.Any(b => fire.ElementOf(b) == 1 && b.Current == SoldierBrain.Phase.Move);
                if (e0 && e1) bothMoving++;
                nearestSum += team.Min(b => Vector3.Distance(b.transform.position, lucy.transform.position));
                track();
                yield return null;
            }
            if (paths != null) Debug.Log("[DemoTests] " + paths);
            foreach (SoldierBrain b in team)
                Debug.Log($"[DemoTests] near her, {b.name}: least {least[b]:0.0} m, {inside[b]:0.0} s inside 3 m{(crossed.TryGetValue(b, out string first) ? ", first at " + first : "")}; the count started at {t0 - came:0.0} s; his orders: {string.Join(" > ", trail[b])}");
            for (int i = 0; i < team.Length; i++)
            {
                int el = fire.ElementOf(team[i]);
                if (el == 0) { shots0 += team[i].Gun.ShotsFired - startShots[i]; moves0 += team[i].Moves - startMoves[i]; }
                else { shots1 += team[i].Gun.ShotsFired - startShots[i]; moves1 += team[i].Moves - startMoves[i]; }
            }
            float both = (float)bothMoving / frames, nearest = nearestSum / frames;
            Debug.Log($"[DemoTests] the team in 30 s: {fire.Swaps - swapsAtStart} bounds, both elements moving {both:P0} of the frames, shots {shots0} and {shots1}, moves {moves0} and {moves1}, nearest soldier {nearest:0.0} m on average; {string.Join("; ", team.Select(b => $"{b.name} {(b.HeldCover != null ? (b.HeldCover.Low ? "low" : "corner") : "open")}"))}");
            Assert.GreaterOrEqual(fire.Swaps - swapsAtStart, 3, "the elements take turns");
            Assert.Less(both, 0.35f, "they rarely move at the same time");
            Assert.Greater(moves0, 0, "the first element moves");
            Assert.Greater(moves1, 0, "the second element moves");
            Assert.Greater(shots0 + shots1, 2, "they fire");
            // Bruno, 2026-12-15: "A, test only". Round 385: a soldier inside 3 m of her goes for a melee attack. She stands still here
            // and takes no hurt, so a soldier whose walk ends inside the line (he goes round a teammate, 3 m north of her) stays on
            // her to the end: 3 of 18 runs with the trace. That is the ruling, not a charge. A charge is an order that sends a
            // soldier from outside the line to a spot inside it, and the team gives none.
            Assert.IsEmpty(charges, "no charge: no soldier outside the 3 m line gets a spot inside it");
        }

        /// <summary>
        /// Sweep item 7, flanking by order (DEMO_PLAN §3.4 item 6, §13 item 6; the details PROPOSED): at a bound the team fixes her front
        /// with its holders and orders one flanker of the moving element round to a side of it; his claim on the board is that side, and
        /// he swings toward it.
        /// </summary>
        [UnityTest]
        public IEnumerator TheFireteam_OrdersAFlank_TheHoldersFixHerFront()
        {
            yield return LoadWorld();
            SoldierBrain[] team = null;
            PsychicStats stats = null;
            yield return InG2((t, s) => { team = t; stats = s; });
            yield return WaitUntil(() => team.All(b => b.Team != null), 8f);
            FireTeam fire = team[0].Team;
            Assert.IsNotNull(fire, "they join a team");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            float t0 = Time.time;
            while (fire.FlankOrders == 0 && Time.time - t0 < 30f) { stats.AddShort(-PsychicStats.MaxShort); yield return null; }
            Assert.Greater(fire.FlankOrders, 0, "the team orders a flank at a bound");
            // Each order for 30 s: the man, his side, the front, how far off his side he was, and the least after it.
            var orders = new List<(SoldierBrain who, float side, Vector3 axis, float at, float best)>();
            float Off(SoldierBrain who, Vector3 axis, float side)
            {
                Vector3 d = who.transform.position - lucy.transform.position; d.y = 0f;
                return Mathf.Abs(Mathf.DeltaAngle(Vector3.SignedAngle(axis, d, Vector3.up), side));
            }
            int seen = 0;
            t0 = Time.time;
            while (Time.time - t0 < 30f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                if (fire.FlankOrders > seen && fire.OrderedFlanker != null)
                {
                    seen = fire.FlankOrders;
                    SoldierBrain who = fire.OrderedFlanker;
                    Assert.AreEqual(fire.OrderedSide, FlankBoard.SlotOf(who) ?? 0f, "his claim is the ordered side");
                    Assert.AreEqual(SoldierBrain.Approach.Flank, who.Style, "a flanker takes the order");
                    Vector3 axis = FlankBoard.Axis ?? Vector3.forward;
                    float off = Off(who, axis, fire.OrderedSide);
                    orders.Add((who, fire.OrderedSide, axis, off, off));
                }
                for (int k = 0; k < orders.Count; k++)
                    if (orders[k].who != null && orders[k].who.Current != SoldierBrain.Phase.Dead)
                        orders[k] = (orders[k].who, orders[k].side, orders[k].axis, orders[k].at, Mathf.Min(orders[k].best, Off(orders[k].who, orders[k].axis, orders[k].side)));
                yield return null;
            }
            foreach (var o in orders) Debug.Log($"[DemoTests] the flank order: {o.who.name} to her {(o.side > 0f ? "left" : "right")}, {o.at:0} degrees off his side at the order, {o.best:0} at best after it");
            Assert.IsTrue(orders.Any(o => o.best < o.at - 10f || o.best < 45f), "an ordered flanker swings toward his side");
        }

        /// <summary>A room on the other floor: no soldier finds her there in the time of the test (in G3 and G9 they walked up and saw her, as they should).</summary>
        private static Vector3 HidingPlace() => FloorPoint(GlorifiedBody.Rooms.Room.Of("W6"));

        /// <summary>A floor point 3 m from him with a clear line.</summary>
        private static Vector3 InSight(SoldierBrain soldier)
        {
            Vector3 eye = soldier.transform.position + Vector3.up * 1.3f;
            for (int i = 0; i < 12; i++)
            {
                Vector3 point = soldier.transform.position + Quaternion.Euler(0f, i * 30f, 0f) * soldier.transform.forward * 3f;
                if (!UnityEngine.AI.NavMesh.SamplePosition(point, out UnityEngine.AI.NavMeshHit hit, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (!Physics.Linecast(eye, hit.position + Vector3.up * 1.2f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) return hit.position;
            }
            Assert.Fail("no clear point near " + soldier.name);
            return soldier.transform.position;
        }

        [UnityTest]
        public IEnumerator TheFireteam_SheHides_TheyFireAtThePlace_ThenSearchInPairs_ThenContact()
        {
            // DEMO_PLAN §13.6: suppression and the search in pairs.
            yield return LoadWorld();
            SoldierBrain[] team = null;
            PsychicStats stats = null;
            yield return InG2((t, s) => { team = t; stats = s; });
            yield return WaitUntil(() => team.All(b => b.Team != null), 8f);
            FireTeam fire = team[0].Team;
            yield return new WaitForSeconds(3f);
            team = fire.Members.ToArray();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            Vector3 fight = lucy.transform.position;
            Assert.IsFalse(fire.HerHidden, "they see her");

            // She hides.
            tank.Teleport(HidingPlace(), 0f);
            int[] shots = team.Select(b => b.Gun.SuppressShots).ToArray();
            bool sawPlaceAim = false, sawSlotFree = false;
            float t0 = Time.time;
            yield return WaitUntil(() => fire.HerHidden, 4f);
            Assert.IsTrue(fire.HerHidden, "no line for 1.5 s");
            Assert.Greater(Vector3.Distance(team[0].TargetPosition, lucy.transform.position), 3f, "they know only what they saw: not where she is now");
            while (!fire.Lost && Time.time - t0 < FireTeam.LostAfter + 2f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                foreach (SoldierBrain b in team)
                {
                    if (b.Current == SoldierBrain.Phase.Dead || !b.Gun.Suppressing) continue;
                    sawPlaceAim |= Vector3.Distance(b.Gun.AimPoint, fire.LastSeen) < 4f;
                }
                // An aim at her that began before she hid runs out in the first seconds.
                sawSlotFree |= Time.time - t0 > 4f && ShooterScheduler.ActiveCount == 0 && team.Any(b => b.Gun.Suppressing);
                yield return null;
            }
            int suppressed = 0;
            for (int i = 0; i < team.Length; i++) suppressed += team[i].Gun.SuppressShots - shots[i];
            Debug.Log($"[DemoTests] she hid: {suppressed} shots at the place in {Time.time - t0:0.0} s by {team.Length} soldiers, last seen {fire.LastSeen}, she stands at {lucy.transform.position}");
            Assert.Greater(suppressed, 0, "the holders fire at the place");
            Assert.IsTrue(sawPlaceAim, "the aim lies at the place where they saw her");
            Assert.IsTrue(sawSlotFree, "suppression takes no slot: the slots count the guns on her");
            Assert.IsTrue(fire.Lost, "nobody has seen her for 8 s");

            // The search.
            yield return WaitUntil(() => team.Count(b => b.Current == SoldierBrain.Phase.Search) >= 2, 8f);
            Assert.GreaterOrEqual(team.Count(b => b.Current == SoldierBrain.Phase.Search), 2, "they go into the search");
            Assert.GreaterOrEqual(fire.Route.Count, 2, "the place, then the rooms next to it");
            Assert.Less(Vector3.Distance(fire.Route[0], fire.LastSeen), 3.5f, "the first point: where they lost her");
            int frames = 0, bothWalk = 0, walkOne = 0, bothWithSlot = 0;
            var streak = new Dictionary<SoldierBrain, float>();
            var longest = new Dictionary<SoldierBrain, float>();
            t0 = Time.time;
            while (Time.time - t0 < 25f && fire.Lost)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                foreach (SoldierBrain b in team)
                {
                    SoldierBrain partner = fire.PartnerOf(b);
                    if (partner == null || b.GetInstanceID() > partner.GetInstanceID() || b.Current != SoldierBrain.Phase.Search || partner.Current != SoldierBrain.Phase.Search) continue;
                    frames++;
                    bool both = b.Body.IsMoving && partner.Body.IsMoving;
                    if (both) { bothWalk++; if (b.Gun.HoldsSlot || partner.Gun.HoldsSlot) bothWithSlot++; }
                    else if (b.Body.IsMoving || partner.Body.IsMoving) walkOne++;
                    // The diagnostic (2026-11-10, the flaky run of 2026-11-09): how long both walk at once, pair by pair.
                    streak[b] = both ? (streak.TryGetValue(b, out float run) ? run : 0f) + Time.deltaTime : 0f;
                    longest[b] = Mathf.Max(longest.TryGetValue(b, out float l) ? l : 0f, streak[b]);
                }
                yield return null;
            }
            Debug.Log($"[DemoTests] the search in 25 s: {fire.LegsDone} legs, {fire.Route.Count} points, pair frames {frames}: one walks {walkOne}, both walk {bothWalk} ({bothWithSlot} with a gun slot held); the longest both-walk streak by pair: {string.Join(", ", longest.Select(p => $"{p.Key.name}+{fire.PartnerOf(p.Key)?.name} {p.Value:0.00} s"))}; {string.Join("; ", team.Select(b => $"{b.name} {b.Current} {b.transform.position}"))}");
            Assert.Greater(fire.LegsDone, 1, "the pairs go from point to point");
            Assert.Greater(walkOne, bothWalk * 3, "one walks, and the other covers him");
        }

        [UnityTest]
        public IEnumerator TheFireteam_SeesHerInTheSearch_AndTheFightStartsAgain()
        {
            yield return LoadWorld();
            SoldierBrain[] team = null;
            PsychicStats stats = null;
            yield return InG2((t, s) => { team = t; stats = s; });
            yield return WaitUntil(() => team.All(b => b.Team != null), 8f);
            FireTeam fire = team[0].Team;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            tank.Teleport(HidingPlace(), 0f);
            yield return WaitUntil(() => fire.Lost && team.Count(b => b.Current == SoldierBrain.Phase.Search) >= 2, FireTeam.LostAfter + 6f);
            Assert.IsTrue(fire.Lost);
            SoldierBrain seeker = team.First(b => b.Current == SoldierBrain.Phase.Search);
            tank.Teleport(InSight(seeker), 0f);
            yield return WaitUntil(() => !fire.Lost, 2f);
            Assert.IsFalse(fire.Lost, "a soldier sees her");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, team.Count(b => b.Current == SoldierBrain.Phase.Search), "contact: the search ends");
            int before = team.Sum(b => b.Gun.ShotsFired);
            yield return WaitUntil(() => team.Sum(b => b.Gun.ShotsFired) > before, 8f);
            Assert.Greater(team.Sum(b => b.Gun.ShotsFired), before, "they fire at her again");
            Assert.Less(Vector3.Distance(team[0].TargetPosition, lucy.transform.position), 2f, "they know where she is");
        }

        [UnityTest]
        public IEnumerator AHitFromHer_EndsTheSearch()
        {
            yield return LoadWorld();
            SoldierBrain[] team = null;
            yield return InG2((t, s) => team = t);
            yield return WaitUntil(() => team.All(b => b.Team != null), 8f);
            FireTeam fire = team[0].Team;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<TankController>().Teleport(HidingPlace(), 0f);
            yield return WaitUntil(() => fire.Lost, FireTeam.LostAfter + 3f);
            Assert.IsTrue(fire.Lost);
            team[0].GetComponent<Health>().TakeDamage(1f);
            yield return null;
            Assert.IsFalse(fire.Lost, "a hurt soldier knows where she is");
            Assert.Less(Vector3.Distance(fire.LastSeen, lucy.transform.position), 1f);
        }

        [UnityTest]
        [Ignore("Round 785 (Bruno, 2026-12-18: \"yes, always four at the door\"): the level has no TeamReinforcement now. After sector C is released, four soldiers hold the sector C door (Story/DoorPost). SectorDoorTests checks that.")]
        public IEnumerator TheFourDie_SectorCIsReleased_AndASecondFireteamComes_AfterASilence()
        {
            // Bruno, 2026-11-06: "if the player kills all four soldiers, then spawn in more soldiers".
            yield return LoadWorld();
            SoldierBrain[] team = null;
            yield return InG2((t, s) => team = t);
            Assert.AreEqual(4, team.Length);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Count(b => b.name.StartsWith("Reinforcement_")), "no second team before its time");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<TankController>().Teleport(GlorifiedBody.Rooms.Room.Of("G9").Centre + Vector3.back * 2f, 90f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G9", 3f);
            for (int i = 0; i < 3; i++) team[i].GetComponent<Health>().TakeDamage(9999f);
            StoryFlags.Raise(SectorCReleased);
            float wait = TeamReinforcement.SilenceSeconds * 0.5f;
            yield return new WaitForSeconds(wait);
            Assert.IsFalse(StoryFlags.Has(Reinforced), "one lives: no new soldiers");
            Assert.IsTrue(team[3].Alerted, "Control tells the one who lives");
            float t0 = Time.time;
            team[3].GetComponent<Health>().TakeDamage(9999f);
            yield return new WaitForSeconds(TeamReinforcement.SilenceSeconds - 3f);
            Assert.IsFalse(StoryFlags.Has(Reinforced), "the kill has its silence");
            yield return WaitUntil(() => StoryFlags.Has(Reinforced), 5f);
            Assert.IsTrue(StoryFlags.Has(Reinforced), "all four dead: they come");
            yield return null;
            yield return new WaitForSeconds(0.7f);
            SoldierBrain[] second = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Reinforcement_")).ToArray();
            Assert.AreEqual(4, second.Length, "a fireteam of four (round 32: no pairs)");
            Assert.IsTrue(second.All(b => b.Alerted && b.Team != null), "they know");
            Vector3 her = lucy.transform.position;
            float far = second.Min(b => Vector3.Distance(b.transform.position, her));
            yield return WaitUntil(() => second.Min(b => Vector3.Distance(b.transform.position, her)) < far - 5f, 15f);
            float near = second.Min(b => Vector3.Distance(b.transform.position, her));
            Debug.Log($"[DemoTests] the second team: from {far:0.0} m to {near:0.0} m in {Time.time - t0:0} s after the kill");
            Assert.Less(near, far - 5f, "they come for her");
        }

        [UnityTest]
        public IEnumerator ACrateOnTheRim_SlidesIntoTheGap()
        {
            // 2026-11-08: the gap leaves the crate 5 cm on each side, and a drop near it rested on the rim.
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip(); // the wake stops the world: the physics of the test runs after it
            yield return WaitUntil(() => Woke() && Time.timeScale > 0f, 10f);
            GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of("G16");
            GlorifiedBody.Interaction.PitReturn pit = room.GetComponentInChildren<GlorifiedBody.Interaction.PitReturn>();
            Rigidbody crate = GameObject.Find("Riser_Crate_A").GetComponent<Rigidbody>();
            float floorY = room.transform.position.y;
            // On the east rim, 0.35 m off the centre of the gap, at rest.
            crate.position = new Vector3(pit.transform.position.x + 0.35f, floorY + 0.56f, pit.transform.position.z);
            crate.linearVelocity = Vector3.zero;
            // 2.6 s to settle. 2026-12-06: a crate wedged corner to corner across the gap (43.5 degrees) sat centred, and the guide skipped it.
            yield return new WaitForSeconds(2.6f);
            float top = crate.GetComponent<Collider>().bounds.max.y;
            Debug.Log($"[DemoTests] the rim crate: top {top - floorY:+0.00;-0.00} m from the floor, tilt {Tilt(crate.transform, pit.transform):0.0} deg, guided {pit.Guided}");
            Assert.Greater(pit.Guided, 0, "the pit guides it");
            Assert.AreEqual(floorY, top, 0.1f, "it lies in the gap, level with the floor");
        }

        /// <summary>The tilt of a box against the pit's up, 0 to 45 degrees (a box on any face counts as level).</summary>
        private static float Tilt(Transform box, Transform pit)
        {
            Vector3 up = pit.up;
            float d = Mathf.Max(Mathf.Abs(Vector3.Dot(up, box.right)), Mathf.Abs(Vector3.Dot(up, box.up)), Mathf.Abs(Vector3.Dot(up, box.forward)));
            return Mathf.Acos(Mathf.Clamp01(d)) * Mathf.Rad2Deg;
        }

        [UnityTest]
        public IEnumerator TheGap_SheCannotCross_ACrateFillsIt_ThenSheWalksOver()
        {
            // Bruno, 2026-11-06: "a new room ... that will have a gap that needs to be filled in by a box".
            yield return LoadWorld();
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => Woke(), 10f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            GameObject drive = new GameObject("[Pad]");
            drive.AddComponent<PadCommit>().Pad = pad;
            try
            {
                GameObject lucy = GameObject.FindGameObjectWithTag("Player");
                lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
                TankController tank = lucy.GetComponent<TankController>();
                PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
                GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of("G16");
                Assert.IsNotNull(room, "the riser room");
                Vector3 Plan(float x, float z) => room.transform.position + new Vector3(x, 0f, z);
                GlorifiedBody.Interaction.PitReturn pit = room.GetComponentInChildren<GlorifiedBody.Interaction.PitReturn>();
                GameObject crate = GameObject.Find("Riser_Crate_A");
                Assert.IsNotNull(pit);
                Assert.IsNotNull(crate);

                // No crate: she walks in and comes back out on her side.
                tank.Teleport(Plan(18.4f, 7.5f), 90f);
                yield return new WaitForSeconds(0.3f);
                pad.SetHeld(InputManager.GameAction.Forward, true);
                yield return WaitUntil(() => pit.Returns > 0 || lucy.transform.position.x > Plan(20.8f, 0f).x, 6f);
                pad.SetHeld(InputManager.GameAction.Forward, false);
                Assert.Greater(pit.Returns, 0, "the gap stops her, and she comes back");
                Assert.Less(lucy.transform.position.x, Plan(19.4f, 0f).x, "on her side");
                yield return new WaitForSeconds(0.5f);

                // The crate goes in: she stands facing it, lifts it, the mouse takes it over the gap, the release drops it.
                powers.Select(PowerKind.Telekinesis);
                tank.Teleport(Plan(16.6f, 7.5f), 90f);
                yield return null;
                pad.Tap(InputManager.GameAction.Carry);
                yield return WaitUntil(() => powers.Carrying, 2f);
                Assert.IsTrue(powers.Carrying, "she lifts the crate");
                Assert.AreSame(crate, powers.HeldLift.gameObject);
                yield return new WaitForSeconds(0.4f);
                Camera cam = Camera.main;
                Vector3 over = Plan(20f, 7.5f);
                float t0 = Time.time;
                while (Time.time - t0 < 6f)
                {
                    Vector3 left = over - crate.transform.position;
                    left.y = 0f;
                    if (left.magnitude < 0.05f) break;
                    Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized, away = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                    pad.Look = new Vector2(Mathf.Clamp(Vector3.Dot(left, right) * 3f, -1f, 1f), Mathf.Clamp(Vector3.Dot(left, away) * 3f, -1f, 1f));
                    yield return null;
                }
                pad.Look = Vector2.zero;
                pad.Tap(InputManager.GameAction.Carry);
                yield return new WaitForSeconds(2f);
                float floorY = room.transform.position.y;
                float top = crate.GetComponent<Collider>().bounds.max.y;
                Debug.Log($"[DemoTests] the crate lies at {crate.transform.position}, its top {top - floorY:0.00} m over the floor");
                Assert.AreEqual(floorY, top, 0.1f, "it lies level with the floor");

                // She walks over it.
                int returns = pit.Returns;
                tank.Teleport(Plan(18.4f, 7.5f), 90f);
                yield return new WaitForSeconds(0.3f);
                pad.SetHeld(InputManager.GameAction.Forward, true);
                yield return WaitUntil(() => lucy.transform.position.x > Plan(21f, 0f).x || pit.Returns > returns, 6f);
                pad.SetHeld(InputManager.GameAction.Forward, false);
                Assert.AreEqual(returns, pit.Returns, "no fall");
                Assert.Greater(lucy.transform.position.x, Plan(21f, 0f).x, "she stands on the far side");
                Assert.IsNotNull(GameObject.Find("Capsule_G16_A"), "the capsules wait there");
            }
            finally
            {
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
                UnityEngine.Object.Destroy(drive);
            }
        }

        private sealed class PadCommit : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }

        [UnityTest]
        public IEnumerator TheCapsules_LieOnTheWay_OnTheNavMesh_AtLeastThreeForEachPower()
        {
            yield return LoadWorld();
            var counts = new Dictionary<DrugType, int>();
            HalonSystem halon = UnityEngine.Object.FindAnyObjectByType<HalonSystem>();
            foreach (ItemPickup pickup in UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (pickup.item == null || pickup.item.kind != ItemKind.Drug) continue;
                // The reserve cage of G17 is a reward behind the box wall, not on the way: the halon tests reach it after the fire.
                if (halon != null && pickup.transform.IsChildOf(halon.cage.transform)) continue;
                // The three pills of the rolling stacks of W17 (round 778) are the reward of an optional puzzle: each lies under a shelf
                // that carves the mesh until she rolls it away.
                if (pickup.transform.parent != null && pickup.transform.parent.name == "W17_Stacks") continue;
                counts[pickup.item.drugType] = counts.TryGetValue(pickup.item.drugType, out int n) ? n + 1 : 1;
                Assert.IsNotNull(GlorifiedBody.Rooms.Room.At(pickup.transform.position), pickup.name + " lies in a room");
                Vector3 floor = pickup.transform.position;
                floor.y = GlorifiedBody.Rooms.Room.At(floor).BaseY; // one lies on a cabinet
                if (!UnityEngine.AI.NavMesh.SamplePosition(floor, out _, 1.2f, UnityEngine.AI.NavMesh.AllAreas))
                    Debug.Log($"[DemoTests] {pickup.name} at {pickup.transform.position} ({PathOf(pickup.transform)}): {Nearest(floor)}");
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(floor, out UnityEngine.AI.NavMeshHit hit, 1.2f, UnityEngine.AI.NavMesh.AllAreas), pickup.name + " lies by the floor she walks");
            }
            Debug.Log($"[DemoTests] capsules: {string.Join(", ", counts.Select(c => $"{c.Key} {c.Value}"))}");
            Assert.GreaterOrEqual(counts[DrugType.Nalcon], 3);
            Assert.GreaterOrEqual(counts[DrugType.NalconFire], 3);
            Assert.GreaterOrEqual(counts[DrugType.NalconLift], 3);
        }

        [UnityTest]
        public IEnumerator TheFireteam_Calls_ItsLosses_AndTheLastOneFightsAlone()
        {
            yield return LoadWorld();
            SoldierBrain[] team = null;
            yield return InG2((t, s) => team = t);
            yield return WaitUntil(() => team.All(b => b.Team != null), 8f);
            FireTeam fire = team[0].Team;
            Assert.IsNotNull(fire);
            yield return new WaitForSeconds(3f);
            team = fire.Members.ToArray();
            int Lines() => team.Sum(b => Bark.CountOf(b.gameObject));
            for (int alive = team.Length - 1; alive >= 1; alive--)
            {
                SoldierBrain victim = team.First(b => b.Current != SoldierBrain.Phase.Dead && !b.Retreating);
                Bark.ResetVoices(); // the two-voice rule (2026-11-15) drops a soldier's call while another soldier speaks: this test counts the calls
                int before = Lines();
                victim.GetComponent<Health>().TakeDamage(9999f);
                yield return new WaitForSeconds(0.5f);
                fire.Tick();
                Assert.AreEqual(alive, fire.Alive, "the team counts its dead");
                Assert.Greater(Lines(), before, $"{alive} left: a call");
            }
            SoldierBrain last = team.First(b => b.Current != SoldierBrain.Phase.Dead);
            Assert.IsTrue(fire.MayMove(last), "the last one moves as he must: no turns");
        }

        [UnityTest]
        public IEnumerator TheBulletin_ClosesByItself_WithNoKey()
        {
            // Bruno, 2026-11-05: "it needs to exit after the demo is complete". The card waited for E, and no hint said so.
            yield return Coda("X1", "demo_crown_gone", "demo_readout_on");
            GameObject.FindGameObjectWithTag("Player").GetComponent<TankController>().Teleport(GameObject.Find("Entry_X1").transform.position, 45f);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "X1", 3f);
            StoryFlags.Raise("demo_car_door");
            yield return WaitUntil(() => Bulletin.IsShowing, 15f);
            Assert.IsTrue(Bulletin.IsShowing);
            float t0 = Time.realtimeSinceStartup;
            yield return WaitUntil(() => !Bulletin.IsShowing, 60f); // round 138: about 18 s of typing, then 12 s
            Debug.Log($"[DemoTests] the card closes {Time.realtimeSinceStartup - t0:0.0} s after it shows");
            Assert.IsFalse(Bulletin.IsShowing, "it closes by itself");
        }

        [UnityTest]
        public IEnumerator TheSoldierWithAShield_IsASoldier_HisShieldStopsAFrontPower()
        {
            // Bruno, 2026-11-05: "shield dude also needs to have a soldier variant". The pair of G2 had a guard with a shield.
            yield return LoadWorld();
            SoldierBrain soldier = null;
            yield return WaitUntil(() => (soldier = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Soldier_Pair2_B")) != null, 5f);
            Assert.IsNotNull(soldier);
            Assert.AreEqual(EnemyMorale.Rank.Soldier, soldier.GetComponent<EnemyMorale>().RankOf, "the rank of a soldier: he never runs");
            Assert.AreEqual(SoldierBrain.Approach.Flank, soldier.Style, "he flanks, as soldiers do");
            GlorifiedBody.Combat.IFrontGuard shield = soldier.GetComponent<GlorifiedBody.Combat.IFrontGuard>();
            Assert.IsNotNull(shield, "he has the shield");
            Assert.AreEqual(DummyShooter.Weapon.Pistol, soldier.Gun.WeaponKind, "one hand for the pistol");
            yield return null;
            Vector3 front = soldier.transform.position + soldier.transform.forward * 3f;
            Vector3 back = soldier.transform.position - soldier.transform.forward * 3f;
            Assert.IsTrue(shield.Blocks(front), "a power from his front stops");
            Assert.IsFalse(shield.Blocks(back), "a power from his back goes in");
        }

        [UnityTest]
        public IEnumerator EveryCardDoor_SlidesItsDrawnLeaf_WhenItOpens()
        {
            // Bruno, 2026-11-07: "ward's sister card; door won't appear open but you can go pass throught it".
            yield return LoadWorld();
            var doors = UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(doors, "the card doors of the demo");
            foreach (LockedDoor door in doors)
            {
                Renderer leaf = door.leaf.GetComponent<Renderer>();
                Assert.IsFalse(leaf.isPartOfStaticBatch, $"{door.name}: a static batch draws the leaf at its first place");
                Vector3 before = leaf.bounds.center;
                Vector3 leafBefore = door.leaf.position;
                // Act1 (2026-11-21): the fuse room's door (G16, Act1Trap) stands open at the start and shuts when she takes the fuse:
                // Open does nothing on an open door, so only a shut door is checked.
                if (door.IsOpen) { Debug.Log($"[DemoTests] card door {PathOf(door.transform)}: open at the start, not checked"); continue; }
                door.Open(instant: true);
                Debug.Log($"[DemoTests] card door {PathOf(door.transform)}: leaf {PathOf(door.leaf)} {leafBefore} to {door.leaf.position}, drawn {before} to {leaf.bounds.center}, offset {door.openOffset}, renderer {leaf.GetType().Name} static {door.leaf.gameObject.isStatic}");
                Assert.AreEqual(0f, Vector3.Distance(before + door.openOffset, leaf.bounds.center), 0.01f, $"{door.name}: the drawn leaf slides with the door");
            }
        }

        private static readonly string[] HoldBox = { "H1", "H2", "H2b", "H3", "H3b", "H4", "H5" };

        [UnityTest]
        [Timeout(360000)] // every camera of the level: 173 s at 17:46, then 223 s at a load of about 10 (2026-12-14, T84)
        public IEnumerator TheCull_DrawsOnlyTheRoomsTheCameraSees_AndHers()
        {
            // Bruno, 2026-11-07: "cull rendering to what the player can see; this is easy due to the fixed camera angles".
            yield return LoadWorld();
            var rooms = GlorifiedBody.Rooms.Room.All.ToList();
            var stale = new List<string>();
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
            {
                GlorifiedBody.Rooms.Room own = cam.GetComponentInParent<GlorifiedBody.Rooms.Room>();
                if (own == null) continue;
                IEnumerable<string> scan = GlorifiedBody.Rooms.RoomSight.Scan(cam, own, rooms).Seen.Select(r => r.id);
                // Act1 (Act1World.Resight): the box of the Hold has clear walls (§5.0), so its cameras and the gallery's draw the box,
                // the tube and the landing too.
                if (HoldBox.Contains(own.id) || own.id == "H6" || own.id == "H7" || own.id == "HT") scan = scan.Concat(new[] { own.id }).Concat(HoldBox).Concat(new[] { "HT", "H6", "H7" });
                var now = scan.Distinct().OrderBy(id => id, StringComparer.Ordinal);
                if (cam.sees == null || !now.SequenceEqual(cam.sees)) stale.Add($"{cam.name}: stored [{string.Join(",", cam.sees ?? new string[0])}], now [{string.Join(",", now)}]");
            }
            Assert.IsEmpty(stale, "each camera holds its sight list (DemoWorld.Sight, Act1World.Resight): " + string.Join("\n", stale.Take(5)));

            // Each camera of three rooms on both floors: only its rooms and hers draw.
            TankController tank = GameObject.FindGameObjectWithTag("Player").GetComponent<TankController>();
            foreach (string id in new[] { "W2", "G2", "G5" })
            {
                GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of(id);
                tank.Teleport(FloorPoint(room), 0f);
                yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.Current == room, 2f);
                foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>())
                {
                    FixedCameraDirector.Instance.Override(cam);
                    yield return null;
                    yield return null;
                    var want = new HashSet<string>(cam.sees) { id };
                    CollectionAssert.AreEquivalent(want, GlorifiedBody.Rooms.RoomTracker.Shown, $"{cam.name}: the rooms drawn");
                    foreach (GlorifiedBody.Rooms.Room other in rooms)
                    {
                        Transform floor = other.transform.Find("[Room]/Floor");
                        if (floor == null) continue;
                        Assert.AreEqual(want.Contains(other.id), floor.GetComponent<Renderer>().enabled, $"{cam.name}: the floor of {other.id}");
                    }
                }
            }
            FixedCameraDirector.Instance.Override(null);
            Debug.Log($"[RoomSight] {GlorifiedBody.Rooms.RoomTracker.Instance.CulledCount} renderers off with the last camera");
        }

        [UnityTest]
        public IEnumerator NoCellCamera_HangsOverATallThing()
        {
            // Bruno, 2026-11-14: the filter box of the H1 frame "dissapears depending on view". Cam_H1_04 hung 0.7 m over the
            // 2 m frame and looked down along it: the frame hid the box and her. The same rule as DemoRoom.OverATallThing
            // (editor code): nothing taller than 1.4 m within 0.15 m under a cell camera. The extra cameras (a beat, a
            // foreground) are placed by hand and stay out of the rule.
            yield return LoadWorld();
            const float TallThing = 1.4f;
            int solid = 1 << LayerMask.NameToLayer("Default");
            var cell = new System.Text.RegularExpressions.Regex(@"^Cam_[A-Za-z0-9]+_\d\d$");
            var failures = new List<string>();
            int cameras = 0;
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                if (cam.GetComponentInParent<GlorifiedBody.Rooms.Room>() == null || !cell.IsMatch(cam.name)) continue;
                cameras++;
                Vector3 p = cam.transform.position;
                // A room over the ward (the tops at 52 m, the records floor at 26 m: round 778) counts from its own floor, as in Act1Tests.
                float floor = Mathf.Max(0f, cam.GetComponentInParent<GlorifiedBody.Rooms.Room>().BaseY);
                if (p.y - floor <= TallThing) continue;
                Collider[] under = Physics.OverlapBox(new Vector3(p.x, (p.y + floor + TallThing) * 0.5f, p.z), new Vector3(0.15f, (p.y - floor - TallThing) * 0.5f, 0.15f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
                if (under.Length > 0) failures.Add($"{cam.name} at {p}: over {string.Join(", ", under.Select(c => c.name))}");
            }
            Debug.Log($"[DemoTests] cell cameras {cameras}, over a tall thing {failures.Count}: {string.Join("; ", failures)}");
            Assert.Greater(cameras, 50, "the cell cameras of the demo");
            Assert.IsEmpty(failures, "a cell camera over a tall thing hides what stands next to it");
        }

        [UnityTest]
        public IEnumerator NoCut_FlipsHerScreenDirection_AndNoCameraMoves()
        {
            // Bruno, 2026-11-16: "check the entire demo for 180 violations, and add that as a rule for future camera additions";
            // "no camera moves during normal gameplay"; "the brain eye continues movigin, it's the exception".
            // The rule and the cuts: ScreenDirection. The zones of a flag (a FlagGate) are off at the start and out of the check.
            yield return LoadWorld();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var failures = new List<string>();
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
                if (cam.followPlayerYaw && cam.GetComponentInParent<GlorifiedBody.Rooms.Room>() != null && cam.name != "Cam_B1_eye")
                    failures.Add($"{cam.name} turns to follow her: no camera moves in play (only the brain eye)");
            List<CameraZone> zones = UnityEngine.Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None)
                .Where(z => z.isActiveAndEnabled && z.fixedCamera != null && z.GetComponentInParent<GlorifiedBody.Rooms.Room>() != null).ToList();
            List<ScreenDirection.Cut> cuts = ScreenDirection.Cuts(GlorifiedBody.Rooms.Room.All, zones, solid);
            var flips = new Dictionary<string, (int count, Vector3 at)>();
            foreach (ScreenDirection.Cut cut in cuts)
            {
                FixedCamera a = cut.from.fixedCamera, b = cut.to.fixedCamera;
                if (a.followPlayerYaw || b.followPlayerYaw || !ScreenDirection.Flips(cut)) continue;
                string key = string.CompareOrdinal(a.name, b.name) < 0 ? $"{a.name} | {b.name}" : $"{b.name} | {a.name}";
                flips[key] = flips.TryGetValue(key, out var f) ? (f.count + 1, f.at) : (1, cut.at);
            }
            foreach (var f in flips.OrderBy(f => f.Key))
                failures.Add($"{f.Key}: {f.Value.count} steps flip, at {f.Value.at.x:0.0} {f.Value.at.y:0.0} {f.Value.at.z:0.0}");
            foreach (string f in failures) Debug.Log("[Rule180] " + f);
            Debug.Log($"[Rule180] {zones.Count} zones, {cuts.Count} cut steps, {flips.Count} camera pairs flip");
            Assert.Greater(cuts.Count, 100, "the cuts of the demo");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        [Timeout(360000)] // every camera of the level: 170 s at 14:53, then 210 s and 197 s at a load of 8 to 11 (2026-12-14); the default 180 s cut it
        public IEnumerator NoCamera_SeesAnotherRoom_ExceptThroughADoorway()
        {
            // Bruno, 2026-11-07: "in some areas the walls are not fully built, so i can see through scenarion; ... auto build
            // logic needs to be verified to avoid such gaps".
            yield return LoadWorld();
            var rooms = GlorifiedBody.Rooms.Room.All.ToList();
            var failures = new List<string>();
            // The scan stops a ray at the ceiling: each room must have one over its whole plan, at its height.
            foreach (GlorifiedBody.Rooms.Room room in rooms)
            {
                Transform ceiling = room.transform.Find("[Room]/Ceiling");
                Renderer r = ceiling != null ? ceiling.GetComponent<Renderer>() : null;
                if (r == null) { failures.Add($"{room.id}: no ceiling"); continue; }
                Bounds b = r.bounds;
                Vector3 p = room.transform.position;
                bool covers = b.min.x <= p.x + room.rect.x + 0.01f && b.max.x >= p.x + room.rect.z - 0.01f && b.min.z <= p.z + room.rect.y + 0.01f && b.max.z >= p.z + room.rect.w - 0.01f;
                if (!covers || Mathf.Abs(b.min.y - GlorifiedBody.Rooms.RoomSight.CeilingY(room)) > 0.05f)
                    failures.Add($"{room.id}: the ceiling {b.min} to {b.max} does not cover the plan at {GlorifiedBody.Rooms.RoomSight.CeilingY(room):0.00}");
            }
            int cameras = 0, rays = 0;
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                GlorifiedBody.Rooms.Room own = cam.GetComponentInParent<GlorifiedBody.Rooms.Room>();
                if (own == null) continue;
                cameras++;
                if (cam.transform.position.y > GlorifiedBody.Rooms.RoomSight.CeilingY(own) - 0.05f)
                    failures.Add($"{cam.name} ({own.id}): the camera at {cam.transform.position.y:0.00} is over the ceiling at {GlorifiedBody.Rooms.RoomSight.CeilingY(own):0.00}");
                GlorifiedBody.Rooms.RoomSight.Result sight = GlorifiedBody.Rooms.RoomSight.Scan(cam, own, rooms);
                rays += sight.Rays;
                if (sight.Gaps.Count == 0) continue;
                var where = sight.Gaps.GroupBy(g => g.what).OrderByDescending(g => g.Count()).Take(3)
                    .Select(g => $"{g.Count()} rays to {g.Key}, out at {g.First().exit.x:0.0},{g.First().exit.y:0.0},{g.First().exit.z:0.0}");
                failures.Add($"{cam.name} ({own.id}): {sight.Gaps.Count} of {sight.Rays} rays: {string.Join("; ", where)}");
            }
            foreach (string f in failures) Debug.Log("[RoomSight] gap " + f);
            Debug.Log($"[RoomSight] {cameras} cameras, {rays} rays, {failures.Count} cameras with a gap");
            Assert.Greater(cameras, 40, "the demo cameras");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator TheCarers_LookForABody_AFewTimesASecond_NotEachFrame()
        {
            // 2026-11-07: 33 carers that searched the scene each frame took 7 ms of a demo frame (TheFrame_Profile).
            yield return LoadWorld();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying && GameManager.Instance.IsPlaying, 10f);
            int carers = UnityEngine.Object.FindObjectsByType<CorpseCare>(FindObjectsSortMode.None).Length;
            Assert.Greater(carers, 10, "the demo has its carers");
            int before = CorpseCare.Searches, frames = 0;
            float t0 = Time.time;
            while (Time.time - t0 < 2f) { frames++; yield return null; }
            int searches = CorpseCare.Searches - before;
            float most = carers * (2f * 4f + 2f); // about four searches a second for each carer
            Debug.Log($"[CareSearch] {searches} searches by {carers} carers in {frames} frames");
            Assert.LessOrEqual(searches, most, $"{carers} carers in {frames} frames: at most {most:0} searches");
        }

        /// <summary>
        /// A measurement, not a check (Bruno, 2026-11-07: "it seems to be locked at 30 fps or lower"): the costliest profiler
        /// markers of a demo frame, then the frame with the figures off. It runs only when the filter names it.
        /// </summary>
        [UnityTest, Explicit]
        public IEnumerator TheFrame_Profile()
        {
            yield return LoadWorld();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying && GameManager.Instance.IsPlaying, 10f);
            yield return new WaitForSecondsRealtime(3f);

            var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
            Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
            var recorders = new List<(string name, Unity.Profiling.ProfilerRecorder rec)>();
            foreach (var h in handles)
            {
                var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                recorders.Add((d.Category.Name + "/" + d.Name, Unity.Profiling.ProfilerRecorder.StartNew(d.Category, d.Name, 160)));
            }
            float t0 = Time.realtimeSinceStartup;
            for (int i = 0; i < 150; i++) yield return null;
            float withAll = (Time.realtimeSinceStartup - t0) * 1000f / 150f;
            var rows = new List<(string name, double ms)>();
            foreach (var (name, rec) in recorders)
            {
                long sum = 0;
                int n = rec.Count;
                for (int i = 0; i < n; i++) sum += rec.GetSample(i).Value;
                if (n > 0) rows.Add((name, sum / 1e6 / 150.0));
                rec.Dispose();
            }
            foreach (var (name, ms) in rows.OrderByDescending(r => r.ms).Take(60))
                Debug.Log($"[FrameProfile] {ms,8:0.000} ms  {name}");

            // The cost of each script type on the figures: all of one type off for 90 frames, against the frame with all on.
            var bodies = UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None)
                .Where(h => !h.CompareTag("Player") && h.GetComponentInParent<LockOnTargetable>() != null).Select(h => h.gameObject).ToList();
            var byType = bodies.SelectMany(b => b.GetComponentsInChildren<MonoBehaviour>()).Where(m => m != null && m.enabled)
                .GroupBy(m => m.GetType().Name).ToList();
            IEnumerator Measure(Action<float> result)
            {
                for (int i = 0; i < 20; i++) yield return null;
                float s = Time.realtimeSinceStartup;
                for (int i = 0; i < 90; i++) yield return null;
                result((Time.realtimeSinceStartup - s) * 1000f / 90f);
            }
            float baseMs = 0f;
            yield return Measure(v => baseMs = v);
            var costs = new List<(string type, int count, float saved)>();
            foreach (var group in byType)
            {
                foreach (MonoBehaviour m in group) if (m != null) m.enabled = false;
                float off = 0f;
                yield return Measure(v => off = v);
                foreach (MonoBehaviour m in group) if (m != null) m.enabled = true;
                costs.Add((group.Key, group.Count(), baseMs - off));
            }
            foreach (var (type, count, saved) in costs.OrderByDescending(c => c.saved))
                Debug.Log($"[FrameProfile] type {saved,6:0.00} ms saved  x{count}  {type}");

            int figures = 0;
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
            {
                if (h.CompareTag("Player")) continue;
                if (h.GetComponentInParent<LockOnTargetable>() == null) continue;
                h.gameObject.SetActive(false);
                figures++;
            }
            yield return new WaitForSecondsRealtime(1f);
            t0 = Time.realtimeSinceStartup;
            for (int i = 0; i < 150; i++) yield return null;
            float without = (Time.realtimeSinceStartup - t0) * 1000f / 150f;
            Debug.Log($"[FrameProfile] frame {withAll:0.0} ms with everything, {without:0.0} ms with {figures} figures off, {GlorifiedBody.Rooms.Room.All.Count} rooms");
        }

        [UnityTest]
        public IEnumerator TheLogsL38AndL39_LieInTheirRooms()
        {
            // Round 154, CANON: L38 in the in-tray of the scheduling desk of G13, L39 taped to the wall above the radio of W13.
            yield return LoadWorld();
            foreach ((string name, string room, string item) in new[] { ("L38_Supplier_Notice", "G13", "l38_v1_end_of_support"), ("L39_Facilities_Notice", "W13", "l39_occupancy_sensing") })
            {
                ItemPickup pickup = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.name == name);
                Assert.IsNotNull(pickup, name);
                Assert.AreEqual(room, GlorifiedBody.Rooms.Room.At(pickup.transform.position).id, name + " lies in " + room);
                Assert.AreEqual(item, pickup.item.itemId);
                Debug.Log($"[DemoTests] {name} at {pickup.transform.position} in {room}");
            }
        }

        /// <summary>The scene path of a transform (the diagnostics of the Act1 port, 2026-11-21).</summary>
        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null; q = q.parent) p = q.name + "/" + p;
            return p;
        }

        /// <summary>The nearest NavMesh point within 5 m and its distance (a read-only check).</summary>
        private static string Nearest(Vector3 p) => UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit h, 5f, UnityEngine.AI.NavMesh.AllAreas)
            ? $"the nearest mesh {h.position}, {Vector3.Distance(p, h.position):0.00} m (flat {Vector2.Distance(new Vector2(p.x, p.z), new Vector2(h.position.x, h.position.z)):0.00} m)" : "no mesh within 5 m";

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            // 90 s: on a busy PC the Act1 scene alone took 27 to 36 s to deserialize (2026-12-06), and 30 s cut three tests in one run.
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 90f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the act 1 level is in the build (Act1World.BuildAll)");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.Current != null, 3f);
        }

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private static class DemoFlags
        {
            public const string Released = "sector_c_released";
            public const string CodeSilver = "code_silver"; // DemoWard.CodeSilver
            public const string CodesRotated = "demo_codes_rotated", CardEnrolled = "demo_card_enrolled", CodesNoticed = "demo_codes_noticed"; // DemoWard
            public const string CodesNoticedLine = "They must've rotated it, so... security, then."; // DemoWard, CANON round 589
        }

        private const string SectorCReleased = "sector_c_released"; // DemoPublic.Released (editor code)
        private const string Reinforced = "demo_g5_reinforced";     // DemoPublic.Reinforced

        /// <summary>A floor point of the room clear of its props, nearest its middle.</summary>
        private static Vector3 FloorPoint(GlorifiedBody.Rooms.Room room)
        {
            int solid = LayerMask.GetMask("Default");
            Vector3 c = room.Centre;
            for (float r = 0f; r < 20f; r += 0.5f)
                for (int k = 0; k < 8; k++)
                {
                    Vector3 top = new Vector3(c.x + Mathf.Cos(k * Mathf.PI / 4f) * r, room.BaseY + 2.5f, c.z + Mathf.Sin(k * Mathf.PI / 4f) * r);
                    if (!room.Contains(new Vector3(top.x, room.BaseY, top.z), -0.5f)) continue;
                    if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 10f, solid, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.5f, 0.35f, solid, QueryTriggerInteraction.Ignore)) continue;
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
