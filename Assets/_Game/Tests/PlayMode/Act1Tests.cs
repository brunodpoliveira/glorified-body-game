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
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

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
            "W2", "W3", "W4", "W5", "W6", "W7", "W8", "W9", "W10", "W11", "W12", "W13", "W14", "W15", "W16", "W17", "S1",
            // Round 295 (CANON: "act1 dot unity to point towards the whole level"): floor 1, sector C, the brain, the car park, the coda.
            "G1", "G2", "G3", "G4", "G5", "G6", "G7", "G8", "G9", "G9b", "G10", "G11", "G12", "G13", "G13b", "G14", "G15", "G16",
            "G17", "G17b", "G18", "G19", "U1", "B1", "B2", "X1", "R1", "R2", "R3" };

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
                if (p.y <= TallThing) continue;
                Collider[] under = Physics.OverlapBox(new Vector3(p.x, (p.y + TallThing) * 0.5f, p.z), new Vector3(0.15f, (p.y - TallThing) * 0.5f, 0.15f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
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

        /// <summary>
        /// The frame rule (round 300, Bruno: "Yes, all rooms"): for every camera of every room on both floors no near wall, wall top or prop
        /// fills a large part of the frame (CameraCoverage.FrameFill: a solid nearer than 2 m that is not the room's floor, or a solid in
        /// front of the near plane: under a fifth of the frame, PROPOSED). The brain's eye turns (CANON) and is skipped.
        /// </summary>
        [UnityTest]
        public IEnumerator TheFrameRule_NoNearWallFillsAnyFrame()
        {
            yield return LoadWorld();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var failures = new List<string>();
            int n = 0;
            float worst = 0f;
            foreach (FixedCamera cam in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                GlorifiedBody.Rooms.Room own = cam.GetComponentInParent<GlorifiedBody.Rooms.Room>();
                if (own == null || cam.followPlayerYaw) continue;
                n++;
                float floorY = own.id == "S1" ? float.NaN : own.BaseY; // the stair: its ramp and landing are floor at any height
                float fill = CameraCoverage.FrameFill(cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid, CameraCoverage.WallNear, floorY);
                worst = Mathf.Max(worst, fill);
                if (fill >= 0.2f) failures.Add($"{cam.name} ({own.id}): a near wall fills {fill:P0} of the frame");
            }
            Debug.Log($"[Act1Tests] the frame rule: {n} cameras, the worst fill {worst:P0}, {failures.Count} fail");
            Assert.Greater(n, 200, "the cameras of the whole level");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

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
            Debug.Log($"[Act1Trap] {awake} of {trap.sleepers.Length} sleepers awake, the hybrid {(trap.hybrid.IsAwake ? "awake" : "asleep")}");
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
            GlorifiedBody.Rooms.Room.Exit door = w16.exits.First(e => e.to == "W11");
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
        /// Round 297 (CANON): after the softlock (the gurney lost in the gap before EXTEND) the guards drag her back to the frame of H1;
        /// PROPOSED by the writer: strapped in a hurry, a few presses free her. The gurney is back where it started (the Theater).
        /// </summary>
        [UnityTest]
        public IEnumerator TheSoftlock_PutsHerBackInTheFrameOfH1_AFewPressesFreeHer()
        {
            yield return LoadWorld();
            yield return PastTheWake();
            LostProp lost = UnityEngine.Object.FindFirstObjectByType<LostProp>();
            Assert.IsNotNull(lost, "the gurney's softlock");
            Assert.IsNotNull(lost.restrapIn, "the frame of H1");
            UprightRestraint frame = lost.restrapIn;
            Vector3 start = lost.transform.position;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Rooms.Room h5 = GlorifiedBody.Rooms.Room.Of("H5");
            lucy.GetComponent<GlorifiedBody.Player.TankController>().Teleport(h5.Centre, 0f);
            yield return new WaitForSeconds(0.3f);
            Rigidbody body = lost.GetComponent<Rigidbody>();
            Vector3 drop = lost.transform.position + Vector3.down * 6f;
            if (body != null) { body.position = drop; body.linearVelocity = Vector3.zero; }
            lost.transform.position = drop;
            float t0 = Time.realtimeSinceStartup;
            while (lost.Returns == 0 && Time.realtimeSinceStartup - t0 < 20f)
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, lost.Returns, "the softlock played");
            Assert.AreEqual("H1", GlorifiedBody.Rooms.RoomTracker.CurrentId, "she wakes in H1");
            Assert.IsTrue(frame.Holding, "strapped in the frame");
            Assert.Less(Vector3.Distance(lost.transform.position, start), 0.2f, "the gurney is back where it started");
            Assert.AreEqual("H4", GlorifiedBody.Rooms.Room.At(lost.transform.position + Vector3.up * 0.1f).id, "the gurney is back in the Theater");
            int presses = 0;
            while (frame.Holding && presses < 20) { frame.Confirm(null); presses++; }
            Debug.Log($"[Act1Tests] the softlock: {presses} presses free her");
            Assert.IsFalse(frame.Holding, "the presses free her");
            Assert.LessOrEqual(presses, 5, "a few presses (strapped in a hurry)");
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
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 30f);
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
