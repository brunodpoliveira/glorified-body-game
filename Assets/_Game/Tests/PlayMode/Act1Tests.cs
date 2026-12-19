#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The real level's first slice (round 276): Scenes/Act1/Act1.unity, floor 2 stretched by the layout table. The same
    /// rules as the greybox: every room with its cameras and its neighbours, no blind spot (the coverage rule), no cut that
    /// flips her screen direction (the 180 rule), no camera that sees another room except through a doorway, no cell camera
    /// over a tall thing, and a NavMesh path on every leg of the main way and the code loop. The rooms are their layout size.
    /// The scene: Act1World.BuildAll. Batch: tools/unity.sh test playmode Act1Tests.
    /// </summary>
    public class Act1Tests
    {
        private const string World = "Act1";
        private static readonly string[] Rooms = { "H1", "H2", "H2b", "H3", "H3b", "H4", "H5", "HT", "H6", "H7", "H8", "H9",
            "W2", "W3", "W4", "W5", "W6", "W7", "W8", "W8b", "W9", "W10", "W11", "W12", "W13", "W14", "W15", "W16", "W17", "S1",
            // Round 295 (CANON: "act1 dot unity to point towards the whole level"): floor 1, sector C, the brain, the car park, the coda.
            "G1", "G2", "G3", "G4", "G5", "G6", "G7", "G8", "G9", "G9b", "G10", "G11", "G12", "G13", "G13b", "G14", "G15", "G16",
            "G17", "G17b", "G18", "G19", "U1", "B1", "B2", "X1", "R1", "R1b", "R2", "R3", // R1b: the forecourt (2026-12-07)
            "G20", "W18", "G21", "U0", // the four pace rooms (round 510)
            "G22", "G23", "G24",
            "P0", "P1", "P2", "P3", "P4", "P5", "E1", "E5", "E2", "E3", "E4", "T2b", "G25" }; // round 778: the patient wing, the tops of the towers, the records floor, the open offices (the old conference room) // round 610: the two bathrooms off G18 and the clinic off G13b

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_act1_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            GlorifiedBody.UI.SoftlockHintCard.Close();
            HoldSoftlockTests.Pad.Stop();
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheSlice_LoadsOnce_EveryRoom_ItsCamerasFrameItsFloor_AndItsNeighboursExist()
        {
            yield return LoadWorld();
            Assert.AreEqual(Rooms.Length, GlorifiedBody.Rooms.Room.All.Count, "every room of the whole level (round 295)");
            Assert.AreEqual(1, GameObject.FindGameObjectsWithTag("Player").Length, "one Lucy");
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
            Debug.Log($"[Act1Tests] coverage: {report.Uncovered.Count} of {report.Total} floor points out of frame, {UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).Length} cameras");
            if (report.Uncovered.Count > 0) failures.Add(report.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator NoCut_FlipsHerScreenDirection()
        {
            yield return LoadWorld();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var failures = new List<string>();
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
                if (cam.followPlayerYaw && cam.GetComponentInParent<GlorifiedBody.Rooms.Room>() != null && cam.name != "Cam_B1_eye") // the brain's eye turns (CANON, as DemoTests)
                    failures.Add($"{cam.name} turns to follow her: no camera moves in play");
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
            foreach (string f in failures) Debug.Log("[Act1Rule180] " + f);
            Debug.Log($"[Act1Rule180] {zones.Count} zones, {cuts.Count} cut steps, {flips.Count} camera pairs flip");
            Assert.Greater(cuts.Count, 50, "the cuts of the slice");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        [Timeout(360000)] // every camera of the level: 170 s at 14:53, then 210 s and 197 s at a load of 8 to 11 (2026-12-14); the default 180 s cut it
        public IEnumerator NoCamera_SeesAnotherRoom_ExceptThroughADoorway()
        {
            yield return LoadWorld();
            var rooms = GlorifiedBody.Rooms.Room.All.ToList();
            var failures = new List<string>();
            int cameras = 0, rays = 0;
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                GlorifiedBody.Rooms.Room own = cam.GetComponentInParent<GlorifiedBody.Rooms.Room>();
                if (own == null) continue;
                cameras++;
                if (cam.transform.position.y > GlorifiedBody.Rooms.RoomSight.CeilingY(own) - 0.05f)
                    failures.Add($"{cam.name} ({own.id}): the camera at {cam.transform.position.y:0.00} is over the ceiling");
                GlorifiedBody.Rooms.RoomSight.Result sight = GlorifiedBody.Rooms.RoomSight.Scan(cam, own, rooms);
                rays += sight.Rays;
                if (sight.Gaps.Count == 0) continue;
                var where = sight.Gaps.GroupBy(g => g.what).OrderByDescending(g => g.Count()).Take(3)
                    .Select(g => $"{g.Count()} rays to {g.Key}, out at {g.First().exit.x:0.0},{g.First().exit.y:0.0},{g.First().exit.z:0.0}");
                failures.Add($"{cam.name} ({own.id}): {sight.Gaps.Count} of {sight.Rays} rays: {string.Join("; ", where)}");
            }
            foreach (string f in failures) Debug.Log("[Act1Sight] gap " + f);
            Debug.Log($"[Act1Sight] {cameras} cameras, {rays} rays, {failures.Count} cameras with a gap");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator NoCellCamera_HangsOverATallThing()
        {
            yield return LoadWorld();
            const float TallThing = 1.4f;
            int solid = 1 << LayerMask.NameToLayer("Default");
            var cell = new System.Text.RegularExpressions.Regex(@"^Cam_[A-Za-z0-9]+_\d\d$");
            var failures = new List<string>();
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                if (cam.GetComponentInParent<GlorifiedBody.Rooms.Room>() == null || !cell.IsMatch(cam.name)) continue;
                Vector3 p = cam.transform.position;
                // The heights are world heights from 0, the floor of the ward. A room over it (the tops of the towers at 52 m, the records
                // floor at 26 m: round 778) counts from its own floor, or its floor slab is "a tall thing" under every camera. The rooms
                // under the ward (floor 1 at -4 m) keep the old count: their cameras hang under 1.4 m, so this test skips them (an old gap).
                float floor = Mathf.Max(0f, cam.GetComponentInParent<GlorifiedBody.Rooms.Room>().BaseY);
                if (p.y - floor <= TallThing) continue;
                Collider[] under = Physics.OverlapBox(new Vector3(p.x, (p.y + floor + TallThing) * 0.5f, p.z), new Vector3(0.15f, (p.y - floor - TallThing) * 0.5f, 0.15f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
                under = under.Where(c => c.GetComponentInParent<GlassDoor>() == null && c.GetComponentInParent<FireDoor>() == null).ToArray(); // a door leaf moves (round 295: the booth door slid open under H4's lens)
                if (under.Length > 0) failures.Add($"{cam.name} at {p}: over {string.Join(", ", under.Select(c => c.name))}");
            }
            Assert.IsEmpty(failures, "a cell camera over a tall thing hides what stands next to it");
        }

        /// <summary>The main way and the code loop: a NavMesh path from each room to the next through their doorway, every door open (the tube excepted: it is out of the NavMesh on purpose).</summary>
        [UnityTest]
        public IEnumerator TheMainWay_AndTheCodeLoop_HaveANavMeshPath_OnEveryLeg()
        {
            yield return LoadWorld();
            foreach (FireDoor d in UnityEngine.Object.FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) d.Open("test", true);
            foreach (LockedDoor d in UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) d.Open(true);
            foreach (GlassDoor d in UnityEngine.Object.FindObjectsByType<GlassDoor>(FindObjectsSortMode.None)) d.Open(true);
            StoryFlags.Raise("sector_c_released"); // the sheeted door G5 to U1 (DemoPublic.Released, round 295)
            StoryFlags.Raise("w8_w9_released"); // the keypad door W8 to W9 (Act1InductionRoom, round 569)
            StoryFlags.Raise("demo_g5_plinths"); // the steel door U0 to U1 of the art puzzle (Act1ArtPuzzleLock, rounds 583 to 586: DemoPublic.PlinthsFlag)
            for (int i = 0; i < 10; i++) yield return null; // the carving follows the leaves
            var failures = new List<string>();
            float total = 0f;
            for (int i = 1; i < Act1Playthrough.Way.Length; i++)
            {
                string from = Act1Playthrough.Way[i - 1], to = Act1Playthrough.Way[i];
                if (from == "HT" || to == "HT") continue;
                GlorifiedBody.Rooms.Room a = GlorifiedBody.Rooms.Room.Of(from), b = GlorifiedBody.Rooms.Room.Of(to);
                if (a.exits.All(e => e.to != to)) { failures.Add($"{from} has no doorway to {to}"); continue; }
                GlorifiedBody.Rooms.Room.Exit door = a.exits.First(e => e.to == to);
                Vector3 mouth = a.transform.position + door.mouth;
                Vector3 p = mouth - door.outward * 1.2f, q = mouth + door.outward * 1.2f;
                if (to == "S1") q = b.transform.position + new Vector3((b.rect.x + b.rect.z) * 0.5f, -4f, b.rect.y + 1.2f);
                if (from == "S1") p = a.transform.position + new Vector3((a.rect.x + a.rect.z) * 0.5f, -4f, a.rect.y + 1.2f); // the foot of the stair (round 295)
                if (!NavMesh.SamplePosition(p, out NavMeshHit hp, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(q, out NavMeshHit hq, 1.5f, NavMesh.AllAreas))
                { failures.Add($"{from} to {to}: no NavMesh at the doorway {mouth}"); continue; }
                var path = new NavMeshPath();
                bool ok = NavMesh.CalculatePath(hp.position, hq.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                float length = 0f;
                for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                if (!ok || length > (to == "S1" ? 16f : 12f)) failures.Add($"{from} to {to}: {path.status}, {length:0.0} m through the doorway at {mouth}");
                // The rooms themselves: from the doorway in to the middle of the next room's floor.
                if (to != "S1" && NavMesh.SamplePosition(b.Centre, out NavMeshHit hc, 4f, NavMesh.AllAreas))
                {
                    var inner = new NavMeshPath();
                    if (!NavMesh.CalculatePath(hq.position, hc.position, NavMesh.AllAreas, inner) || inner.status != NavMeshPathStatus.PathComplete)
                        failures.Add($"{to}: no path from the doorway from {from} to its middle");
                }
                total += length;
            }
            Debug.Log($"[Act1Tests] the main way and the code loop: {Act1Playthrough.Way.Length - 1} legs, {failures.Count} failures");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// Every doorway of the whole level has a NavMesh path through it, every door open (sweep 2026-11-20: R2 to R3 had none, a stale
        /// bake). Not checked: the tube HT (out of the NavMesh on purpose) and G2 to G16 (the riser crates block it by design: the gap).
        /// </summary>
        [UnityTest]
        public IEnumerator EveryDoorway_HasANavMeshPath()
        {
            yield return LoadWorld();
            foreach (FireDoor d in UnityEngine.Object.FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) d.Open("test", true);
            foreach (LockedDoor d in UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) d.Open(true);
            foreach (GlassDoor d in UnityEngine.Object.FindObjectsByType<GlassDoor>(FindObjectsSortMode.None)) d.Open(true);
            foreach (FlagGate g in UnityEngine.Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(g.flag) && !g.showWhenRaised) StoryFlags.Raise(g.flag); // a gate that opens: the shutter of R2, the barrier of R3
            StoryFlags.Raise("sector_c_released"); // the sheeted door G5 to U1
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Exit_Leaf" && t.GetComponentInParent<GlorifiedBody.Rooms.Room>() != null) t.gameObject.SetActive(false); // the wall of B1 tears open at the brain's death (as Act1WalkMode)
            for (int i = 0; i < 10; i++) yield return null; // the carving follows the leaves
            var skip = new HashSet<string> { "G2|G16", "G16|G2" };
            var failures = new List<string>();
            int legs = 0;
            foreach (GlorifiedBody.Rooms.Room a in GlorifiedBody.Rooms.Room.All)
                foreach (GlorifiedBody.Rooms.Room.Exit door in a.exits)
                {
                    if (a.id == "HT" || door.to == "HT" || a.id == "S1" || door.to == "S1" || skip.Contains(a.id + "|" + door.to)) continue;
                    if (GlorifiedBody.Rooms.Room.Of(door.to) == null) continue;
                    legs++;
                    Vector3 mouth = a.transform.position + door.mouth;
                    Vector3 p = mouth - door.outward * 1.2f, q = mouth + door.outward * 1.2f;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hp, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(q, out NavMeshHit hq, 1.5f, NavMesh.AllAreas))
                    { failures.Add($"{a.id} to {door.to}: no NavMesh at the doorway {mouth}"); continue; }
                    var path = new NavMeshPath();
                    if (!NavMesh.CalculatePath(hp.position, hq.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                        failures.Add($"{a.id} to {door.to}: {path.status} through the doorway at {mouth}");
                }
            Debug.Log($"[Act1Tests] every doorway: {legs} legs, {failures.Count} failures");
            Assert.Greater(legs, 100, "the doorways of the whole level");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // The frame rule (round 300) is an edit mode test since step 4: Act1FrameRuleTests (the sight proxies need the meshes of the scene
        // file; in play a static batch hides them).

        /// <summary>
        /// The lens clearance (round 300, step 1): every room camera stands at least CameraCoverage.LensClearance (0.35 m) from any solid,
        /// and no solid stands in front of its near plane (CameraCoverage.NearCut). A door leaf does not count: it moves in play.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryLens_StandsClearOfEverySolid()
        {
            yield return LoadWorld();
            int mask = GlorifiedBody.Rooms.RoomSight.SolidMask();
            bool Leaf(Collider c) => c.GetComponentInParent<GlassDoor>() != null || c.GetComponentInParent<FireDoor>() != null;
            var failures = new List<string>();
            int n = 0;
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                GlorifiedBody.Rooms.Room own = cam.GetComponentInParent<GlorifiedBody.Rooms.Room>();
                if (own == null || cam.followPlayerYaw) continue;
                n++;
                Transform t = cam.transform;
                string[] near = Physics.OverlapSphere(t.position, CameraCoverage.LensClearance, mask, QueryTriggerInteraction.Ignore).Where(c => !Leaf(c)).Select(c => c.name).ToArray();
                int cut = CameraCoverage.NearCut(t.position, t.rotation, cam.fieldOfView, mask, null, Leaf);
                if (near.Length > 0 || cut > 0) failures.Add($"{cam.name} ({own.id}): {near.Length} solids within {CameraCoverage.LensClearance} m ({string.Join(", ", near.Take(3))}), {cut} rays cut by the near plane");
            }
            Debug.Log($"[Act1Tests] the lens clearance: {n} cameras, {failures.Count} fail");
            Assert.Greater(n, 200, "the cameras of the whole level");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>The near clip plane (Bruno, round 302: "Yes, to 0.1 m"): the game camera of Act1.unity, in the scene file and in play.</summary>
        [UnityTest]
        public IEnumerator TheGameCamera_HasANearClipOf10cm()
        {
            yield return LoadWorld();
            var cams = GameObject.FindGameObjectsWithTag("MainCamera").Select(g => g.GetComponent<Camera>()).Where(c => c != null).ToList();
            Assert.Greater(cams.Count, 0, "a game camera");
            foreach (Camera c in cams)
            {
                Debug.Log($"[Act1Tests] {c.name}: near clip {c.nearClipPlane:0.000} m, far {c.farClipPlane:0} m");
                Assert.AreEqual(0.1f, c.nearClipPlane, 0.0001f, c.name + ": the near clip plane");
            }
            Assert.AreEqual(0.1f, FixedCamera.NearClip, 0.0001f);
            Assert.AreEqual(FixedCamera.NearClip, GlorifiedBody.Rooms.RoomSight.NearClip, 0.0001f, "the sight check uses the game's near plane");
            // The scene file itself (a rebuild keeps it): the camera of Act1.unity before the director sets it.
            string scene = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "_Game/Scenes/Act1/Act1.unity"));
            var planes = System.Text.RegularExpressions.Regex.Matches(scene, @"near clip plane: ([0-9.]+)").Cast<System.Text.RegularExpressions.Match>().Select(m => float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.Greater(planes.Count, 0, "a camera in Act1.unity");
            Assert.IsTrue(planes.All(v => Mathf.Abs(v - 0.1f) < 0.0001f), "every camera of Act1.unity: " + string.Join(", ", planes));
        }

        /// <summary>The layout table: the rooms of the slice are 1.5 times the greybox, the corridors 4 m, the tube 2.4 m.</summary>
        [UnityTest]
        public IEnumerator TheRooms_AreTheirLayoutSize()
        {
            yield return LoadWorld();
            var failures = new List<string>();
            void Size(string id, float w, float d)
            {
                GlorifiedBody.Rooms.Room r = GlorifiedBody.Rooms.Room.Of(id);
                float rw = r.rect.z - r.rect.x, rd = r.rect.w - r.rect.y;
                Debug.Log($"[Act1Tests] {id}: {rw:0.00} x {rd:0.00} m");
                if (Mathf.Abs(rw - w) > 0.05f || Mathf.Abs(rd - d) > 0.05f) failures.Add($"{id}: {rw:0.00} x {rd:0.00} m, not {w} x {d}");
            }
            // Round 285: the greybox sizes (the table at 1.0).
            Size("H1", 6f, 5f);
            Size("H4", 11f, 7f);
            Size("HT", 12f, 2.4f);     // the gap 12 m
            Size("W2", 24f, 3f);
            Size("W5", 3f, 20f);
            Size("W9", 14f, 8f);
            Size("W16", 14f, 13f);    // round 290: the cold room v2 grew (Act1Layout.Grow)
            Size("H9", 8.5f, 5f);     // round 290: the office is larger; round 294: it gives 3 m to W14
            Size("W14", 14f, 8f);     // round 294: the day room grows
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// Round 294 (CANON): the cold room W16 is round, with the machine at its centre and a patient in each pod round the wall. The
        /// corners of the rect behind the round wall are solid (she cannot stand there); the walkway round the machine is free.
        /// </summary>
        [UnityTest]
        public IEnumerator TheColdRoom_IsRound_TheMachineAtItsCentre_APatientInEachPod()
        {
            yield return LoadWorld();
            GlorifiedBody.Rooms.Room w16 = GlorifiedBody.Rooms.Room.Of("W16");
            Assert.IsNotNull(w16, "W16");
            Transform props = w16.transform.Find("[Props]");
            Transform machine = props.Find("Cryo_Machine");
            Assert.IsNotNull(machine, "the machine");
            Assert.IsNotNull(machine.Find("Hatch"), "the hatch the hybrid comes out of");
            var pods = props.Cast<Transform>().Where(t => t.name.StartsWith("Look_Cryo_Pod_")).ToList();
            int patients = pods.Count(p => p.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0);
            Debug.Log($"[Act1Tests] W16: {pods.Count} pods, {patients} with a patient, the machine at {machine.position}");
            Assert.GreaterOrEqual(pods.Count, 8, "the pods round the wall");
            Assert.AreEqual(pods.Count, patients, "a patient in each pod");
            int solid = 1 << LayerMask.NameToLayer("Default");
            Vector3 c = machine.position;
            var failures = new List<string>();
            Vector3 o = w16.transform.position;
            foreach (Vector3 corner in new[] { new Vector3(w16.rect.x + 0.6f, 0f, w16.rect.y + 0.6f), new Vector3(w16.rect.z - 0.6f, 0f, w16.rect.y + 0.6f), new Vector3(w16.rect.x + 0.6f, 0f, w16.rect.w - 0.6f) })
                if (!Physics.CheckBox(o + corner + Vector3.up, new Vector3(0.1f, 0.5f, 0.1f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) failures.Add($"the corner {o + corner} is not solid");
            int free = 0;
            for (int a = 0; a < 360; a += 15)
            {
                Vector3 p = c + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)) * 3.5f;
                if (!Physics.CheckBox(p + Vector3.up, new Vector3(0.25f, 0.5f, 0.25f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) free++;
                else failures.Add($"the walkway at {a} degrees is blocked");
            }
            Debug.Log($"[Act1Tests] W16: {free} of 24 walkway points free");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>
        /// Sweep item 2 (DEMO_PLAN §10.5c): the copy leaves its cart, the trap springs: the blast in the doorway, the sleepers and the
        /// hybrid wake and walk; the vent valve stops the blast. One power (a hit of 25) kills a sleeper.
        /// </summary>
        [UnityTest]
        public IEnumerator TheColdTrap_Springs_TheSleepersWake_TheValveStopsTheBlast()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            ColdTrap trap = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Assert.IsNotNull(trap, "the trap of W16");
            Assert.IsNotNull(trap.copy, "the copy on the cart");
            Assert.Greater(trap.sleepers.Length, 5, "the sleepers of the pods");
            Assert.IsNotNull(trap.hybrid, "the hybrid");
            yield return new WaitForSeconds(ColdTrap.SettleSeconds + 0.5f); // the copy settles on its cart
            Debug.Log($"[Act1Trap] the copy at {trap.copy.position}, sprung {trap.Sprung}");
            Assert.IsFalse(trap.Sprung, "not sprung at the start");
            trap.copy.position += Vector3.up * 0.8f; // she lifts it off the cart
            yield return WaitUntil(() => trap.Sprung, 2f);
            Assert.IsTrue(trap.Sprung && trap.Blowing && trap.blast.activeSelf, "the blast blows in the doorway");
            yield return WaitUntil(() => trap.sleepers.All(x => x.IsAwake) && trap.hybrid.IsAwake, 12f);
            int awake = trap.sleepers.Count(x => x.IsAwake);
            Debug.Log($"[Act1Trap] {awake} of {trap.sleepers.Length} sleepers awake, the hybrid {(trap.hybrid.IsAwake ? "awake" : "asleep")}; time scale {Time.timeScale}, game {(GameManager.Instance.IsPlaying ? "playing" : "not playing")}, cutscene {CutscenePlayer.IsPlaying}, the trap {(trap.isActiveAndEnabled ? "on" : "off")}");
            Assert.AreEqual(trap.sleepers.Length, awake, "every sleeper breaks out");
            Assert.IsTrue(trap.hybrid.IsAwake, "the hybrid comes out of the machine");
            yield return new WaitForSeconds(1.5f);
            Sleeper first = trap.sleepers[0];
            Vector3 p0 = first.transform.position;
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[Act1Trap] a sleeper walked {Vector3.Distance(p0, first.transform.position):0.00} m in 1.5 s");
            Health h = first.GetComponent<Health>();
            h.TakeDamage(25f);
            Assert.IsTrue(h.IsDead, "one power kills a sleeper");
            StoryFlags.Raise(ColdTrap.ValveFlag);
            yield return WaitUntil(() => !trap.Blowing, 2f);
            Assert.IsFalse(trap.Blowing || trap.blast.activeSelf, "the valve stops the blast");
        }

        /// <summary>
        /// The sweep of 2026-11-20 (the faults of the trap): the copy stays on its cart in the first seconds (it slid off to the floor),
        /// and each sleeper leaves its pod niche and walks at her (one walked 0.13 m in 1.5 s).
        /// </summary>
        [UnityTest]
        public IEnumerator TheColdTrap_TheCopyStaysOnItsCart_EverySleeperWalksAtHer()
        {
            yield return LoadWorld();
            // The first seconds after the load: the copy stays where the build put it (it was pushed off its cart at the load).
            ColdTrap early = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Assert.IsNotNull(early, "the trap of W16");
            early.copy.gameObject.AddComponent<ContactLog>();
            Vector3 atLoad = early.copy.position;
            yield return new WaitForSeconds(3f);
            Debug.Log($"[Act1Trap] the copy at the load {atLoad.ToString("F3")}, 3 s later {early.copy.position.ToString("F3")}");
            Assert.Less(Vector3.Distance(atLoad, early.copy.position), 0.03f, "the copy stays on its cart after the load");
            yield return PastTheWake();
            ColdTrap trap = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Assert.IsNotNull(trap, "the trap of W16");
            GlorifiedBody.Rooms.Room w16 = GlorifiedBody.Rooms.Room.Of("W16");
            GlorifiedBody.Rooms.Room.Exit door = w16.exits.First(e => e.to == "P1");
            Vector3 her = w16.transform.position + door.mouth - door.outward * 1.6f;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponent<GlorifiedBody.Player.TankController>().Teleport(her, 0f);
            Vector3 c0 = trap.copy.position;
            foreach (Collider c in Physics.OverlapBox(trap.copy.position + Vector3.down * 0.35f, new Vector3(0.36f, 0.56f, 0.36f)))
                if (c.transform != trap.copy && !c.isTrigger) Debug.Log($"[Act1Trap] the copy touches {c.name} ({c.GetType().Name}, layer {LayerMask.LayerToName(c.gameObject.layer)})");
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSeconds(0.5f);
                Debug.Log($"[Act1Trap] the copy at {(i + 1) * 0.5f:0.0} s: {trap.copy.position.ToString("F3")} (moved {Vector3.Distance(c0, trap.copy.position):0.000} m)");
            }
            Vector3 drift = trap.copy.position - c0;
            Assert.IsFalse(trap.Sprung, "the copy on its cart does not spring the trap");
            Assert.Less(new Vector2(drift.x, drift.z).magnitude, 0.05f, "the copy stays on its cart (no slide)");
            Assert.Greater(drift.y, -0.05f, "the copy stays on its cart (no fall)");
            trap.Spring();
            yield return WaitUntil(() => trap.sleepers.All(x => x.IsAwake), 12f);
            yield return new WaitForSeconds(0.5f);
            var before = trap.sleepers.ToDictionary(x => x, x => x.transform.position);
            yield return new WaitForSeconds(2f);
            var stuck = new List<string>();
            foreach (Sleeper x in trap.sleepers)
            {
                if (x == null || !x.isActiveAndEnabled) continue;
                NavMeshAgent agent = x.GetComponent<NavMeshAgent>();
                float walked = Vector3.Distance(before[x], x.transform.position), left = Vector3.Distance(x.transform.position, lucy.transform.position);
                Debug.Log($"[Act1Trap] {x.name}: walked {walked:0.00} m in 2 s, {left:0.0} m from her, on the NavMesh {agent.isOnNavMesh}, path {(agent.isOnNavMesh ? agent.pathStatus.ToString() : "-")}");
                if (!agent.isOnNavMesh || agent.pathStatus != NavMeshPathStatus.PathComplete || (walked < 0.5f && left > 2.5f)) stuck.Add($"{x.name} walked {walked:0.00} m, {left:0.0} m from her ({(agent.isOnNavMesh ? agent.pathStatus.ToString() : "off the NavMesh")})");
            }
            Assert.IsEmpty(stuck, string.Join("\n", stuck));
        }

        /// <summary>
        /// Sweep item 5, the building's hand (DEMO_PLAN §11, CANON round 58, the details PROPOSED): she lingers in a room of the main way
        /// and a light flickers over the door to the next room of the way; she turns into a side room and the vents swell; she lingers
        /// there and the room goes cold (its lamps turn blue), and it warms when she leaves. Nothing blocks her. Short timings for the test.
        /// </summary>
        [UnityTest]
        public IEnumerator TheBuildingsHand_FlickersOverTheWay_SwellsAtTheWrongTurn_ChillsASideRoom()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            float onWay = BuildingHand.LingerOnWay, inSide = BuildingHand.LingerInSide;
            BuildingHand.LingerOnWay = 1f;
            BuildingHand.LingerInSide = 1f;
            try
            {
                // A room of the way with a side room next to it and a room of the way she has not seen.
                GlorifiedBody.Rooms.Room a = null;
                GlorifiedBody.Rooms.Room.Exit side = default;
                foreach (GlorifiedBody.Rooms.Room r in GlorifiedBody.Rooms.Room.All.OrderBy(r => r.id, StringComparer.Ordinal))
                {
                    if (!BuildingHand.OnTheWay(r.id) || r.id == "HT" || r.id == "S1" || r.id == "H1") continue;
                    var sides = r.exits.Where(e => !BuildingHand.OnTheWay(e.to) && e.to != "HT" && GlorifiedBody.Rooms.Room.Of(e.to) != null && GlorifiedBody.Rooms.Room.Of(e.to).GetComponentsInChildren<Light>().Length > 0).ToList();
                    if (sides.Count == 0 || !r.exits.Any(e => BuildingHand.OnTheWay(e.to) && e.to != "HT" && !GlorifiedBody.Rooms.RoomTracker.WasIn(e.to))) continue;
                    a = r; side = sides[0];
                    break;
                }
                Assert.IsNotNull(a, "a room of the way with a side room");
                GlorifiedBody.Rooms.Room b = GlorifiedBody.Rooms.Room.Of(side.to);
                GlorifiedBody.Player.TankController tank = GameObject.FindGameObjectWithTag("Player").GetComponent<GlorifiedBody.Player.TankController>();
                Vector3 inA = a.transform.position + side.mouth - side.outward * 1.4f;
                int flickers = BuildingHand.Flickers, swells = BuildingHand.Swells;
                tank.Teleport(inA, 0f);
                yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == a.id, 2f);
                yield return WaitUntil(() => BuildingHand.Flickers > flickers, 3f);
                Debug.Log($"[Act1Tests] the building's hand: in {a.id}, the light over the door to {BuildingHand.LastDoorTo}");
                Assert.AreEqual(flickers + 1, BuildingHand.Flickers, "a light flickers over a door of " + a.id);
                Assert.IsTrue(BuildingHand.OnTheWay(BuildingHand.LastDoorTo) && !GlorifiedBody.Rooms.RoomTracker.WasIn(BuildingHand.LastDoorTo), "the door to the next room of the way");
                GlorifiedBody.Rooms.Room.Exit back = b.exits.First(e => e.to == a.id);
                tank.Teleport(b.transform.position + back.mouth - back.outward * 1.4f, 0f);
                yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == b.id, 2f);
                Assert.AreEqual(swells + 1, BuildingHand.Swells, "the vents swell at the wrong turn into " + b.id);
                yield return WaitUntil(() => BuildingHand.ColdRoom == b.id, 3f);
                yield return new WaitForSeconds(4.2f);
                float chill = BuildingHand.ChillOf(b);
                Debug.Log($"[Act1Tests] the building's hand: {b.id} goes cold, its lamps {chill:P0} of the way to the cold blue");
                Assert.AreEqual(b.id, BuildingHand.ColdRoom, "the side room goes cold");
                Assert.Greater(chill, 0.3f, "its lamps turn a cold blue");
                Assert.IsFalse(tank.MovementLocked, "nothing holds her");
                tank.Teleport(inA, 0f);
                yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == a.id, 2f);
                yield return null;
                Assert.AreEqual("", BuildingHand.ColdRoom, "the room warms when she leaves");
            }
            finally
            {
                BuildingHand.LingerOnWay = onWay;
                BuildingHand.LingerInSide = inSide;
            }
        }

        /// <summary>Sweep item 3: the copies wait in their rooms; the fuse shuts the riser room's door, the breaker opens it.</summary>
        [UnityTest]
        public IEnumerator TheFetch_TheCopiesWaitInTheirRooms_TheFuseRoomLocksAndTheBreakerOpens()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            foreach ((string copy, string room) in new[] { ("Copy_Tuccia", "G4"), ("Copy_Puritas", "G12"), ("Copy_Veiled_Christ", "G3"), ("Copy_Modesty", "W16") })
            {
                GameObject c = GameObject.Find(copy);
                Assert.IsNotNull(c, copy);
                Assert.AreEqual(room, c.GetComponentInParent<GlorifiedBody.Rooms.Room>().id, copy + " waits in its room");
            }
            FuseLock fl = UnityEngine.Object.FindFirstObjectByType<FuseLock>();
            Assert.IsNotNull(fl, "the fuse room");
            Assert.IsTrue(fl.door.IsOpen && !fl.Shut, "the door stands open");
            ItemInventory inv = GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<ItemInventory>();
            Assert.IsTrue(inv.TryAdd(ItemDefinition.Find("fuse")), "she takes the fuse");
            yield return WaitUntil(() => fl.Shut, 2f);
            Assert.IsTrue(fl.Shut && !fl.door.IsOpen, "the door shuts on her");
            StoryFlags.Raise("g16_breaker_on");
            yield return WaitUntil(() => fl.door.IsOpen, 2f);
            Assert.IsTrue(fl.door.IsOpen, "the breaker gives the lock power");
        }

        /// <summary>
        /// The softlock of the Hold (DEMO_PLAN §10.6 item 2; rounds 296, 297, 303, 307, 313, 314, 316 and 319): the gurney falls into the
        /// gap before EXTEND. No death and no death screen: cutscene 02c, the rewind, and she is back in the airlock H5 (not in the
        /// frame of H1, round 303) with the gurney by her at the edge of the gap, the glass door open, the world as it was at the fall
        /// (the dead stay dead, the Theater stays solved, the voice and 02b do not play again), her mk_orzabal bar filled up to 40 MK
        /// (a bar above it stays). The hint card shows after the first softlock only, and Interact closes it. HoldSoftlockTests has the
        /// rest (the checkpoint, the low-MK lift, the Theater, the sign).
        /// </summary>
        [UnityTest]
        public IEnumerator TheSoftlock_TheGurneyFallsIntoTheGap_02c_SheAndTheGurneyBackInTheAirlock_TheWorldKept_TheCardOnce()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            HoldSoftlock softlock = HoldSoftlockTests.Gurney();
            LostProp lost = softlock.GetComponent<LostProp>();
            Assert.IsNotNull(lost, "the gurney's fall check");
            yield return HoldSoftlockTests.Prepare(softlock);
            HoldSoftlockTests.OpenTheDoor(softlock);
            StoryFlags.Raise(HoldSoftlockTests.TheaterRelease); // the Theater solved before the fall
            yield return new WaitForSeconds(0.3f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            Health health = lucy.GetComponentInChildren<Health>();
            int deadBefore = HoldSoftlockTests.DeadInH3();
            int played = CutscenePlayer.Played, softlocks = HoldSoftlock.Softlocks, cards = SoftlockHintCard.Shown;
            bool gameOver = false, died = false;
            var cutscenes = new HashSet<string>();
            IEnumerator Watch(Func<bool> until, float seconds)
            {
                float t0 = Time.realtimeSinceStartup;
                while (!until() && Time.realtimeSinceStartup - t0 < seconds)
                {
                    gameOver |= GameManager.Instance.IsGameOver;
                    died |= health.IsDead;
                    if (CutscenePlayer.IsPlaying) cutscenes.Add(CutscenePlayer.Current);
                    yield return null;
                }
            }
            IEnumerator Fall()
            {
                Rigidbody body = lost.GetComponent<Rigidbody>();
                Vector3 drop = GlorifiedBody.Rooms.Room.Of("HT").Centre + Vector3.down * 6f;
                if (body != null) { body.position = drop; body.linearVelocity = Vector3.zero; }
                lost.transform.position = drop;
                yield return Watch(() => CutscenePlayer.IsPlaying, 6f);
                yield return Watch(() => CutscenePlayer.ShotIndex >= 1, 6f);
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                yield return Watch(() => !CutscenePlayer.IsPlaying, 5f);
                yield return Watch(() => SoftlockHintCard.IsShown || !softlock.Busy, 3f);
            }

            // The first fall, with 25 MK.
            stats.DebugSetMk(PowerKind.Telekinesis, 25f);
            yield return Fall();
            bool card = SoftlockHintCard.IsShown;
            string words = SoftlockHintCard.Text;
            bool held = GameManager.Instance.IsReading && Time.timeScale == 0f;
            GlorifiedBody.Rooms.Room h5 = GlorifiedBody.Rooms.Room.Of("H5");
            float gapEdge = h5.transform.position.x + h5.rect.x; // the west wall of the airlock: the doorway onto the gap
            float toHer = HoldSoftlockTests.Flat(lost.transform.position, lucy.transform.position), toEdge = lost.GetComponent<Collider>().bounds.min.x - gapEdge;
            List<string> cuts = HoldSoftlockTests.Overlaps(lost.gameObject);
            Debug.Log($"[Act1Tests] the softlock: cutscenes {string.Join(",", cutscenes)}, she is in {GlorifiedBody.Rooms.RoomTracker.CurrentId}, the gurney in {HoldSoftlockTests.RoomOf(lost.transform.position)} " +
                      $"{toHer:0.00} m from her and {toEdge:0.00} m from the edge of the gap, it cuts [{string.Join(",", cuts)}], the door open {softlock.door.IsOpen}, the bar {stats.Mk(PowerKind.Telekinesis):0.0}, " +
                      $"the dead of H3 {deadBefore} then {HoldSoftlockTests.DeadInH3()}, the card {card} (the world held {held}), game over {gameOver}, died {died}");
            Assert.AreEqual(softlocks + 1, HoldSoftlock.Softlocks, "the softlock played");
            Assert.AreEqual(HoldSoftlock.Cause.Fall, HoldSoftlock.LastCause);
            Assert.AreEqual(1, lost.Returns, "the gurney came back");
            CollectionAssert.AreEquivalent(new[] { "02c_the_softlock" }, cutscenes, "cutscene 02c, and no other (no 02b again)");
            Assert.AreEqual(played + 1, CutscenePlayer.Played, "one cutscene");
            Assert.IsFalse(gameOver, "no death screen");
            Assert.IsFalse(died, "she does not die");
            Assert.AreEqual("H5", GlorifiedBody.Rooms.RoomTracker.CurrentId, "she is back in the airlock (round 307), not in H1");
            Assert.IsFalse(UnityEngine.Object.FindObjectsByType<UprightRestraint>(FindObjectsSortMode.None).Any(r => r.Holding), "no frame holds her (round 303)");
            Assert.AreEqual("H5", HoldSoftlockTests.RoomOf(lost.transform.position), "the gurney is in the airlock");
            Assert.Less(toHer, 2.0f, "the gurney stands by her");
            Assert.That(toEdge, Is.InRange(-0.05f, 1.5f), "at the edge of the gap");
            Assert.IsEmpty(cuts, "the gurney stands free on the tile");
            Assert.IsTrue(softlock.door.IsOpen && StoryFlags.Has(HoldSoftlockTests.AirlockOpen), "the glass door stays open");
            Assert.AreEqual(40f, stats.Mk(PowerKind.Telekinesis), 0.01f, "round 313: the bar filled up to 40 MK");
            Assert.AreEqual(deadBefore, HoldSoftlockTests.DeadInH3(), "round 314: the dead stay dead");
            Assert.Greater(deadBefore, 0, "the guards of H3 were dead before the fall");
            Assert.IsTrue(StoryFlags.Has(HoldSoftlockTests.TheaterRelease) && StoryFlags.Has(HoldSoftlockTests.VoiceHeard), "the Theater stays solved, the voice stays heard");
            Assert.IsTrue(card, "the first softlock shows the hint card");
            Assert.AreEqual(HoldSoftlockTests.Card, words, "round 319: the words of the card");
            Assert.IsTrue(held, "the world waits under the card");
            yield return HoldSoftlockTests.CloseTheCard();
            Assert.IsFalse(SoftlockHintCard.IsShown, "Interact closes it");
            Assert.IsTrue(GameManager.Instance.IsPlaying, "play goes on");

            // The second fall, with 70 MK: no card, and the bar stays as it is.
            stats.DebugSetMk(PowerKind.Telekinesis, 70f);
            yield return Fall();
            yield return Watch(() => !softlock.Busy, 3f);
            Debug.Log($"[Act1Tests] the second softlock: the card {SoftlockHintCard.IsShown} ({SoftlockHintCard.Shown - cards} shown in all), the bar {stats.Mk(PowerKind.Telekinesis):0.0}, she is in {GlorifiedBody.Rooms.RoomTracker.CurrentId}, game over {gameOver}");
            Assert.AreEqual(softlocks + 2, HoldSoftlock.Softlocks, "the second softlock played");
            Assert.AreEqual(2, lost.Returns);
            Assert.AreEqual(cards + 1, SoftlockHintCard.Shown, "later softlocks show no text");
            Assert.IsFalse(SoftlockHintCard.IsShown);
            Assert.AreEqual(70f, stats.Mk(PowerKind.Telekinesis), 0.01f, "a bar above 40 MK stays as it is");
            Assert.AreEqual("H5", GlorifiedBody.Rooms.RoomTracker.CurrentId);
            Assert.IsFalse(gameOver || died, "no death screen, no death");
        }

        /// <summary>Logs what a body touches (the diagnosis of the copy that slid off its cart).</summary>
        private sealed class ContactLog : MonoBehaviour
        {
            private void OnCollisionEnter(Collision c) => Debug.Log($"[Act1Trap] the copy touches {c.collider.name} (on {c.collider.transform.parent?.name}), impulse {c.impulse.ToString("F2")}");
        }

        /// <summary>The wake (cutscene 01 and the frame) at the load: skipped and freed, as the act1 bot does, so the world's time runs.</summary>
        private static IEnumerator PastTheWake()
        {
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
        }

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            // 90 s: the scene (47 MB) took 53 s to load on a busy PC (round 553; 15 to 17 s when the PC is free).
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 90f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the slice is in the build (Act1World.BuildAll)");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.Current != null, 3f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
