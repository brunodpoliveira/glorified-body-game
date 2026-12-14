using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The bot of the real level's slice (round 276): in Act1.unity it walks Lucy on her own feet (the tank keys, the
    /// NavMesh path) along the main way of floor 2, H1 to H9, W2, W5, W7, W8, W9, W11, W9, W12, then the code loop W13, W10,
    /// W9, W5, W2, W14, and back to W12 and down the stair S1. The beats, the figures and the locks are out of the way (it
    /// proves the layout, not the story): every sequence is marked done, every figure is off, every door is open, the tube
    /// is out. Each leg records its metres, its seconds and the room she reaches. Then the camera tour: every camera of
    /// every room, a 1080p shot with her in its zone, shots/&lt;Id&gt;_&lt;camera&gt;.png. Active only when BotArgs.Bot == "act1".
    /// Batch: tools/unity.sh play Act1 Main_Menu act1 1500
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Act1Playthrough : MonoBehaviour
    {
        /// <summary>The scene it walks: the level of the run (round 295: Act1 the whole level, Act1_Ward the ward slice), else Act1.</summary>
        public static string Scene => !string.IsNullOrEmpty(BotArgs.Level) && BotArgs.Level.StartsWith("Act1") ? BotArgs.Level : "Act1";
        public const int ShotWidth = 1920, ShotHeight = 1080;

        /// <summary>The main way of the slice, then the code loop, then down (DEMO_PLAN §5.0, §5.1; map v3 LOOPS).</summary>
        public static readonly string[] Way =
        {
            "H1", "H2", "H2b", "H3", "H5", "HT", "H6", "H7", "H8", "H9", "W2", "W5", "W7", "W8", "W9", "W11", "W9", "W12",
            "W13", "W10", "W9", "W5", "W2", "W14", "W2", "W5", "W9", "W12", "S1",
            "G1", "G20", "G2", "G5", "G9", "G5", "U0", "U1", // round 295: the whole level goes on down the stair (DemoTests.MainWay); round 510: the gallery G20 and the dust tunnel U0
        };

        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private VirtualPad pad;
        private Transform lucy;
        private TankController tank;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "act1", StringComparison.OrdinalIgnoreCase) || IsWalk;
        /// <summary>The walk mode (round 280): every doorway of the slice crossed, both ways, on her feet, in Act1WalkMode.</summary>
        public static bool IsWalk => string.Equals(BotArgs.Bot, "act1walk", StringComparison.OrdinalIgnoreCase);
        private string[] way = Way;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<Act1Playthrough>() != null) return;
            var go = new GameObject("[Act1Playthrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<Act1Playthrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private IEnumerator Watchdog()
        {
            float limit = BotArgs.TimeoutSeconds;
            while (!finished && Time.unscaledTime - startTime < limit) yield return null;
            if (!finished)
            {
                Record("timeout", false, $"bot did not finish in {limit:0}s");
                Finish();
            }
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[Act1Bot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            string shots = Path.Combine(BotArgs.RunDirOrData, "shots");
            Directory.CreateDirectory(shots);
            if (IsWalk) GlorifiedBody.Story.Act1WalkMode.Requested = true;
            GameManager.Instance.LoadLevel(Scene);
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != Scene || !GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (SceneManager.GetActiveScene().name != Scene || player == null)
            {
                Record("scene", false, $"scene={SceneManager.GetActiveScene().name} lucy={(player != null)}");
                Finish();
                yield break;
            }
            lucy = player.transform;
            tank = player.GetComponent<TankController>();
            player.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            if (IsWalk)
            {
                // The walk mode does it all: no cutscene, no figure, no lock, the tube out, she is free in H1.
                yield return new WaitForSecondsRealtime(2f);
                bool held = FindObjectsByType<UprightRestraint>(FindObjectsSortMode.None).Any(r => r.Holding);
                Record("walk_mode", GlorifiedBody.Story.Act1WalkMode.Active && !GlorifiedBody.Story.CutscenePlayer.IsPlaying && !held && RoomTracker.CurrentId == "H1"
                    && FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None).All(a => a.transform == lucy || a.transform.IsChildOf(lucy)),
                    $"active={GlorifiedBody.Story.Act1WalkMode.Active} figures off={GlorifiedBody.Story.Act1WalkMode.Figures} scripts off={GlorifiedBody.Story.Act1WalkMode.Scripts} doors open={GlorifiedBody.Story.Act1WalkMode.Doors} cutscene={GlorifiedBody.Story.CutscenePlayer.IsPlaying} held={held} room={RoomTracker.CurrentId}");
                way = DoorTour("H1");
                // Round 295: the rooms no doorway reaches from H1 (the brain sector, the car park, the coda: the game travels there by a
                // card or a cutscene) are islands: the bot jumps into each ("@id", a teleport) and tours its doorways from there.
                var reached = new HashSet<string>(way);
                foreach (Room island in Room.All.OrderBy(r => r.id, StringComparer.Ordinal))
                {
                    if (reached.Contains(island.id) || island.id == "HT") continue;
                    string[] more = DoorTour(island.id);
                    way = way.Concat(new[] { "@" + island.id }).Concat(more.Skip(1)).ToArray();
                    foreach (string id in more) reached.Add(id);
                }
                Record("walk_route", true, $"{way.Length - 1} legs: {string.Join(" ", way)}");
            }
            else
            {
                float tw = Time.realtimeSinceStartup;
                while (!GlorifiedBody.Story.CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - tw < 5f) yield return null;
                Record("opens_on_the_wake", GlorifiedBody.Story.CutscenePlayer.Current == "01_the_wake", GlorifiedBody.Story.CutscenePlayer.Current);
                GlorifiedBody.Story.CutscenePlayer.Skip();
                while (GlorifiedBody.Story.CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - tw < 15f) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
                UprightRestraint.FreeAll();
                yield return new WaitForSecondsRealtime(0.5f);
                ClearTheWay();
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Record("world", Room.All.Count > 0 && FixedCameraDirector.Instance != null,
                $"rooms={Room.All.Count} cameras={FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).Length} navmesh={NavMesh.CalculateTriangulation().vertices.Length} vertices");

            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Act1Pad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(driver.gameObject);
            driver.Pad = pad;

            // The walk, leg by leg.
            float metres = 0f, seconds = 0f;
            int legsOk = 0;
            for (int i = 1; i < way.Length; i++)
            {
                string from = way[i - 1].TrimStart('@'), to = way[i];
                if (to.StartsWith("@"))
                {
                    // An island (round 295): a jump into it, not a walk.
                    Room island = Room.Of(to.Substring(1));
                    Vector3 at = island != null ? FreePointIn(island, new Bounds(island.Centre, new Vector3(100f, 10f, 100f))) : lucy.position;
                    if (island != null) tank.Teleport(at, lucy.eulerAngles.y);
                    yield return new WaitForSecondsRealtime(0.5f);
                    bool jumped = island != null && RoomTracker.CurrentId == island.id;
                    if (jumped) legsOk++;
                    Record($"leg_{i:00}_jump_{to.Substring(1)}", jumped, $"a jump to the island {to.Substring(1)}, room {RoomTracker.CurrentId}");
                    continue;
                }
                Room a = Room.Of(from), b = Room.Of(to);
                if (a == null || b == null) { Record($"leg_{i:00}_{from}_{to}", false, "no such room"); continue; }
                if (a.exits.All(e => e.to != to)) { Record($"leg_{i:00}_{from}_{to}", false, "no doorway"); continue; }
                Room.Exit door = a.exits.First(e => e.to == to);
                Vector3 mouth = a.transform.position + door.mouth;
                Vector3 goal = Inside(b, mouth, door.outward);
                Vector3 start = lucy.position;
                float legT0 = Time.realtimeSinceStartup, walked = 0f;
                Vector3 last = start;
                bool straight = from == "HT" || to == "HT"; // the tube is out of the NavMesh: no figure follows her across
                List<Vector3> route = straight
                    ? new List<Vector3> { a.transform.position + door.mouth - door.outward * 0.6f, mouth + door.outward * 0.6f, goal }
                    : Route(start, mouth, door.outward, goal);
                if (route == null && !straight)
                {
                    // A loose thing stands in the way of the goal (the riser crates of G16, round 295): a goal just past the doorway.
                    goal = Floor(mouth + door.outward * 0.8f);
                    route = Route(start, mouth, door.outward, goal);
                }
                if (route == null) { Record($"leg_{i:00}_{from}_{to}", false, $"no NavMesh path from {start} to {goal}"); continue; }
                foreach (Vector3 corner in route)
                {
                    float limit = 6f + BotSteering.PlanarDistance(lucy.position, corner) / Mathf.Max(1f, tank.RunSpeed) * 3f;
                    float c0 = Time.realtimeSinceStartup;
                    var hand = new HandKeys(pad);
                    int turning = 0;
                    while (Time.realtimeSinceStartup - c0 < limit && BotSteering.PlanarDistance(lucy.position, corner) > 0.45f)
                    {
                        Vector3 to3 = corner - lucy.position; to3.y = 0f;
                        Vector3 fwd = lucy.forward; fwd.y = 0f;
                        float signed = Vector3.SignedAngle(fwd, to3, Vector3.up);
                        if (turning == 0 && Mathf.Abs(signed) > 8f) turning = signed < 0f ? -1 : 1;
                        if (turning != 0 && (Mathf.Abs(signed) <= 2f || Mathf.Sign(signed) != turning)) turning = 0;
                        hand.Set(InputManager.GameAction.TurnLeft, turning < 0);
                        hand.Set(InputManager.GameAction.TurnRight, turning > 0);
                        // No orbit round a near corner: close to it she walks only when she faces it, and runs only far from it.
                        float dist = BotSteering.PlanarDistance(lucy.position, corner);
                        bool ahead = Mathf.Abs(signed) < (dist < 2f ? 15f : 45f);
                        hand.Set(InputManager.GameAction.Forward, ahead);
                        hand.Set(InputManager.GameAction.Run, ahead && dist > 3f && Mathf.Abs(signed) < 12f);
                        yield return null;
                        walked += BotSteering.PlanarDistance(last, lucy.position);
                        last = lucy.position;
                    }
                    hand.Release();
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(0.2f);
                float legT = Time.realtimeSinceStartup - legT0;
                // The goal on the NavMesh (the route's last corner): a goal point inside a prop moves to the nearest floor.
                Vector3 end = route.Count > 0 ? route[route.Count - 1] : goal;
                bool there = RoomTracker.CurrentId == to && BotSteering.PlanarDistance(lucy.position, end) < 1.0f;
                metres += walked;
                seconds += legT;
                if (there) legsOk++;
                Record($"leg_{i:00}_{from}_{to}", there, $"{walked:0.0} m in {legT:0.0} s, room {RoomTracker.CurrentId}, {BotSteering.PlanarDistance(lucy.position, end):0.00} m from the goal");
                if (!there)
                {
                    var near = new List<string>();
                    foreach (Collider col in Physics.OverlapSphere(lucy.position + Vector3.up * 0.6f, 0.9f, ~0, QueryTriggerInteraction.Ignore))
                        if (!col.transform.IsChildOf(lucy)) near.Add($"{col.name}({LayerMask.LayerToName(col.gameObject.layer)})");
                    Debug.LogWarning($"[Act1Bot] stuck on {from} to {to}: at {lucy.position}, the route {string.Join(" ", route.Select(c => c.ToString("F1")))}, near: {string.Join(", ", near)}");
                    ShotRenderer.Render(Camera.main, Path.Combine(shots, $"stuck_{i:00}_{from}_{to}.png"), ShotWidth, ShotHeight, useTargetTexture: true);
                    // Not there: put her at the goal, so the next leg tests its own doorway.
                    tank.Teleport(goal, lucy.eulerAngles.y);
                    yield return new WaitForSecondsRealtime(0.3f);
                }
            }
            Record("the_walk", legsOk == way.Length - 1, $"{legsOk} of {way.Length - 1} legs on foot, {metres:0} m, {seconds:0} s, {way.Select(w => w.TrimStart('@')).Distinct().Count()} rooms");
            if (IsWalk)
            {
                pad.ReleaseAll();
                GameInput.SetBotSource(null);
                // The review aids (round 281): the label and the Insert key's save, called as the key does.
                var review = FindFirstObjectByType<GlorifiedBody.Story.Act1WalkReview>();
                string saved = review != null ? review.Save() : null;
                yield return new WaitForSecondsRealtime(1f);
                Record("review_shot", saved != null && File.Exists(saved), saved ?? "no review object");
                // Round 286: every camera with her beside the main prop it frames (the true sizes against her 1.70 m), then
                // Bruno's 12 review frames of 2026-11-20 (round 290) again, at his place and camera.
                yield return TrueSizeTour(Path.Combine(shots, "true_size"));
                yield return ReviewAgain(Path.Combine(shots, "review_now"));
                yield return FocusTour(Path.Combine(shots, "focus"));
                yield return TrembleStudy(Path.Combine(shots, "tremble"));
                Finish();
                yield break;
            }
            pad.ReleaseAll();
            GameInput.SetBotSource(null);

            // The camera tour: her in each camera's zone, the camera's frame.
            FixedCameraDirector director = FixedCameraDirector.Instance;
            int shotCount = 0;
            foreach (Room room in Room.All.OrderBy(r => r.id, StringComparer.Ordinal))
            {
                foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.cameraName, StringComparer.Ordinal))
                {
                    CameraZone zone = room.GetComponentsInChildren<CameraZone>(true).FirstOrDefault(z => z.fixedCamera == cam);
                    Vector3 at = zone != null ? FreePointIn(room, zone.GetComponent<BoxCollider>().bounds) : FreePointIn(room, new Bounds(room.Centre, new Vector3(100f, 10f, 100f)));
                    tank.Teleport(at, YawToward(at, cam.transform.position));
                    yield return null;
                    director.Override(cam);
                    yield return null;
                    yield return null;
                    string id = room.id;
                    string tag = cam.cameraName.StartsWith("Cam_" + id + "_") ? cam.cameraName.Substring(("Cam_" + id + "_").Length) : cam.cameraName;
                    bool saved = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"{id}_{tag}.png"), ShotWidth, ShotHeight, useTargetTexture: true);
                    if (saved) shotCount++;
                    else Record($"shot_{cam.cameraName}", false, "not saved");
                }
            }
            director.Override(null);
            Record("camera_tour", shotCount > 0, $"{shotCount} shots");
            Finish();
        }

        /// <summary>Bruno's walk frames of round 290 (review/notes.log, 2026-11-20): the file, the camera, her place and her facing.</summary>
        private static readonly (string file, string cam, float x, float y, float z, float yaw)[] Review290 =
        {
            ("H6_Cam_H6_00_20261120-002538.png", "Cam_H6_00", -10.61f, 0.08f, 33.35f, 167f),
            ("H7_Cam_H7_02_20261120-002548.png", "Cam_H7_02", 7.36f, 0.08f, 26.49f, 78f),
            ("H9_Cam_H9_01_20261120-002614.png", "Cam_H9_01", 4.89f, 0.08f, 17.43f, 187f),
            ("W14_Cam_W14_00_20261120-002633.png", "Cam_W14_00", -6.94f, 0.08f, 13.01f, 238f),
            ("W5_Cam_W5_02_20261120-002656.png", "Cam_W5_02", 1.57f, 0.08f, 6.72f, 84f),
            ("W4_Cam_W4_01_20261120-002732.png", "Cam_W4_01", 20.60f, 0.08f, 16.98f, 269f),
            ("W4_Cam_W4_00_20261120-002737.png", "Cam_W4_00", 22.95f, 0.08f, 17.76f, 37f),
            ("W4_Cam_W4_00_20261120-002741.png", "Cam_W4_00", 24.11f, 0.08f, 15.46f, 340f),
            ("W15_Cam_W15_01_20261120-002753.png", "Cam_W15_01", 31.12f, 0.08f, 12.89f, 81f),
            ("W7_Cam_W7_01_20261120-002819.png", "Cam_W7_01", 8.42f, 0.08f, 0.68f, 214f),
            ("W11_Cam_W11_01_20261120-002856.png", "Cam_W11_01", 9.95f, 0.08f, -17.25f, 339f),
            ("W17_Cam_W17_00_20261120-002859.png", "Cam_W17_00", 10.94f, 0.08f, -19.06f, 181f),
        };

        /// <summary>Bruno's review frames again (rounds 286, 290): her at his place and facing, his camera, the frame now.</summary>
        private IEnumerator ReviewAgain(string dir)
        {
            Directory.CreateDirectory(dir);
            FixedCameraDirector director = FixedCameraDirector.Instance;
            var cams = FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).ToDictionary(c => c.cameraName, c => c);
            int saved = 0;
            var missing = new List<string>();
            foreach (var pose in Review290)
            {
                if (!cams.TryGetValue(pose.cam, out FixedCamera cam)) { missing.Add(pose.cam); continue; }
                tank.Teleport(new Vector3(pose.x, pose.y, pose.z), pose.yaw);
                yield return null;
                director.Override(cam);
                yield return null;
                yield return new WaitForSecondsRealtime(0.25f);
                if (ShotRenderer.Render(Camera.main, Path.Combine(dir, pose.file), ShotWidth, ShotHeight, useTargetTexture: true)) saved++;
            }
            director.Override(null);
            Record("review_again", saved == Review290.Length, $"{saved} of {Review290.Length} of Bruno's review frames again" + (missing.Count > 0 ? ", no camera " + string.Join(" ", missing) : ""));
        }

        /// <summary>
        /// The true-size tour (round 286, Bruno: "put lucy or a npc next to them"): for every camera of every room, the largest prop it
        /// frames, and her on the floor beside it on the camera's side, facing the camera; a 1080p shot. index.tsv lists the props.
        /// </summary>
        private IEnumerator TrueSizeTour(string dir)
        {
            Directory.CreateDirectory(dir);
            FixedCameraDirector director = FixedCameraDirector.Instance;
            var index = new StringBuilder("camera\troom\tprop\tprop size (m)\ther place\n");
            int shotCount = 0, beside = 0;
            foreach (Room room in Room.All.OrderBy(r => r.id, StringComparer.Ordinal))
            {
                foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true).OrderBy(c => c.cameraName, StringComparer.Ordinal))
                {
                    Camera view = Camera.main;
                    (Transform prop, Bounds b) = MainProp(room, cam, view);
                    Vector3 at = prop != null ? Beside(room, cam, view, b) : Vector3.positiveInfinity;
                    if (float.IsInfinity(at.x))
                    {
                        CameraZone zone = room.GetComponentsInChildren<CameraZone>(true).FirstOrDefault(z => z.fixedCamera == cam);
                        at = zone != null ? FreePointIn(room, zone.GetComponent<BoxCollider>().bounds) : FreePointIn(room, new Bounds(room.Centre, new Vector3(100f, 10f, 100f)));
                    }
                    else beside++;
                    tank.Teleport(at, YawToward(at, cam.transform.position));
                    yield return null;
                    director.Override(cam);
                    yield return null;
                    yield return new WaitForSecondsRealtime(0.15f);
                    string tag = cam.cameraName.StartsWith("Cam_" + room.id + "_") ? cam.cameraName.Substring(("Cam_" + room.id + "_").Length) : cam.cameraName;
                    if (ShotRenderer.Render(Camera.main, Path.Combine(dir, $"{room.id}_{tag}.png"), ShotWidth, ShotHeight, useTargetTexture: true)) shotCount++;
                    index.Append($"{cam.cameraName}\t{room.id}\t{(prop != null ? prop.name : "-")}\t{(prop != null ? $"{b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00}" : "-")}\t{at.x:0.00} {at.y:0.00} {at.z:0.00}\n");
                }
            }
            director.Override(null);
            File.WriteAllText(Path.Combine(dir, "index.tsv"), index.ToString());
            Record("true_size_tour", shotCount > 0, $"{shotCount} shots, {beside} with her beside a prop");
        }

        /// <summary>
        /// The round 290 checks (Bruno's walk of 2026-11-20): her beside one named prop, in the frame of one camera. The shot name,
        /// the room, the camera and the prop (the first child of the room's props whose name starts with it).
        /// </summary>
        private static readonly (string shot, string room, string cam, string prop)[] Focus =
        {
            ("W5_gurney_Cam_W5_02", "W5", "Cam_W5_02", "Gurney"),
            ("W14_roof_low_view", "W14", "free:-1.2,1.3,9.7>-6,5.6,12.6", "Low_Table"), // not a game camera: the roof, which no game camera sees
            // Round 294: W14 grew; the supports stand close against the walls, a foam pad on each foot. Views at her eye height (1.6 m).
            ("W14_view_1_6m_east", "W14", "free:-0.8,1.6,13>-8,2.2,12.5", "Low_Table"),
            ("W14_view_1_6m_west", "W14", "free:-13.2,1.6,10>-4,2.4,15", "Low_Table"),
            ("W7_dummy_Cam_W7_00", "W7", "Cam_W7_00", "Padded_Dummy_Model"),
            ("W7_dummy_Cam_W7_01", "W7", "Cam_W7_01", "Look_Dummy_0"),
            ("W14_table_Cam_W14_00", "W14", "Cam_W14_00", "Low_Table"),
            ("W14_table_Cam_W14_01", "W14", "Cam_W14_01", "Low_Table"),
            ("H6_console_Cam_H6_00", "H6", "Cam_H6_00", "Tube_Console_Model"),
            ("W4_mirror_Cam_W4_00", "W4", "Cam_W4_00", "Mirror"),
            ("W4_mirror_Cam_W4_01", "W4", "Cam_W4_01", "Mirror"),
            ("H9_office_Cam_H9_00", "H9", "Cam_H9_00", "Desk"),
            ("H9_office_Cam_H9_01", "H9", "Cam_H9_01", "Look_File_Cabinet_A"),
            ("H7_window_Cam_H7_00", "H7", "Cam_H7_00", "Console_Row_Model"),
            ("H7_window_Cam_H7_02", "H7", "Cam_H7_02", "Console_Row_Model"),
            ("W15_kitchen_Cam_W15_00", "W15", "Cam_W15_00", "Table"),
            ("W15_kitchen_Cam_W15_01", "W15", "Cam_W15_01", "Counter"),
            // Round 294: the round cold room. The machine from low inside the room (not a game camera), the pods, the statue, the valve.
            ("W16_machine_low_view", "W16", "free:5.2,0.6,-21.4>1,2.2,-24", "Cryo_Machine"),
            ("W16_machine_Cam_W16_00", "W16", "Cam_W16_00", "Cryo_Machine"),
            ("W16_pods_Cam_W16_02", "W16", "Cam_W16_02", "Look_Cryo_Pod_1"),
            ("W16_pods_Cam_W16_03", "W16", "Cam_W16_03", "Look_Cryo_Pod_2"),
            ("W16_pod_close_view", "W16", "free:-2.29,1.6,-22.54>-4.66,1.3,-21.48", "Look_Cryo_Pod_2"),
            ("W16_valve_Cam_W16_04", "W16", "Cam_W16_04", "Vent_Valve"),
            ("W16_statue_Cam_W16_07", "W16", "Cam_W16_07", "Statue_Copy"),
            // The hybrid (round 294, Bruno: "import the hybrid model into Unity and put it in"): in the hatch bay of the machine, her
            // beside it on the apron (the spot after @), and a game camera.
            ("W16_hybrid_close_view", "W16", "free:3.23,1.5,-20.44>1.64,1.2,-23.23@2.98,0,-22.56", "Cryo_Machine"),
            ("W16_hybrid_Cam_W16_00", "W16", "Cam_W16_00", "Cryo_Machine"),
            ("H8_cot_Cam_H8_00", "H8", "Cam_H8_00", "Look_Cot_Frame"),
            ("W11_panel_Cam_W11_01", "W11", "Cam_W11_01", "Look_Fire_Door_Panel"),
            ("HT_tube_side", "HT", "Cam_HT_side", "Tube_Round"),
        };

        private IEnumerator FocusTour(string dir)
        {
            Directory.CreateDirectory(dir);
            FixedCameraDirector director = FixedCameraDirector.Instance;
            var cams = FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(c => c.cameraName).ToDictionary(g => g.Key, g => g.First());
            int saved = 0;
            var missing = new List<string>();
            foreach (var f in Focus)
            {
                Room room = Room.Of(f.room);
                // The room shows only in a camera that sees it (the cull): cut to that camera first, then look for the prop.
                FixedCamera show = cams.TryGetValue(f.cam, out FixedCamera c0) ? c0 : room != null ? room.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault() : null;
                if (show != null) { director.Override(show); yield return null; yield return null; }
                Transform props = room != null ? room.transform.Find("[Props]") : null;
                // The first thing of that name that shows (a greybox box hides behind its model: "Gurney" shows as "Gurney_Model").
                Transform prop = props != null ? props.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith(f.prop) && Shown(t, out bool seen).size.y > 0.05f && seen) : null;
                if (f.cam.StartsWith("free:"))
                {
                    // A check view from a pose (eye > target), rendered by a camera made for it, her by the prop.
                    string spec = f.cam.Substring(5), herAt = null;
                    if (spec.Contains("@")) { herAt = spec.Substring(spec.IndexOf('@') + 1); spec = spec.Substring(0, spec.IndexOf('@')); }
                    string[] ends = spec.Split('>');
                    Vector3 V(string t) { string[] n = t.Split(','); return new Vector3(float.Parse(n[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(n[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(n[2], System.Globalization.CultureInfo.InvariantCulture)); }
                    Vector3 eye = V(ends[0]), target = V(ends[1]);
                    if (herAt != null) { Vector3 her = V(herAt); tank.Teleport(her, YawToward(her, eye)); } // her own spot (the hybrid view)
                    else if (prop != null) { Bounds pb = Shown(prop, out _); Vector3 near = FreePointIn(room, new Bounds(pb.center, pb.size + new Vector3(2f, 0f, 2f))); tank.Teleport(near, YawToward(near, eye)); }
                    yield return null;
                    var free = new GameObject("Focus_Camera").AddComponent<Camera>();
                    free.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                    free.fieldOfView = 70f;
                    free.nearClipPlane = 0.05f;
                    yield return null;
                    if (ShotRenderer.Render(free, Path.Combine(dir, f.shot + ".png"), ShotWidth, ShotHeight, useTargetTexture: true)) saved++;
                    Destroy(free.gameObject);
                    continue;
                }
                if (!cams.TryGetValue(f.cam, out FixedCamera cam)) { missing.Add(f.shot + " (no camera)"); continue; }
                if (prop == null) { missing.Add(f.shot + " (no prop)"); continue; }
                Bounds b = Shown(prop, out bool any);
                Vector3 at = Beside(room, cam, Camera.main, b);
                if (float.IsInfinity(at.x)) at = FreePointIn(room, new Bounds(b.center, b.size + new Vector3(3f, 0f, 3f)));
                tank.Teleport(at, YawToward(at, cam.transform.position));
                yield return null;
                director.Override(cam);
                yield return null;
                yield return new WaitForSecondsRealtime(0.25f);
                if (ShotRenderer.Render(Camera.main, Path.Combine(dir, f.shot + ".png"), ShotWidth, ShotHeight, useTargetTexture: true)) saved++;
            }
            director.Override(null);
            Record("focus_tour", saved > 0, $"{saved} of {Focus.Length} round 290 shots" + (missing.Count > 0 ? ", not found: " + string.Join(" ", missing) : ""));
        }

        /// <summary>
        /// The study of round 294 (PROPOSED): she trembles in the cold room when naked, not in the uniform (Player/ColdTremble). Her on
        /// the walkway of W16, a close camera on her chest and arms; 45 frames at 30 a second naked, then in the uniform, to
        /// shots/tremble/. The record: the largest turn the tremble gives a bone in each outfit (degrees).
        /// </summary>
        private IEnumerator TrembleStudy(string dir)
        {
            Directory.CreateDirectory(dir);
            Room room = Room.Of("W16");
            GameObject lucy = tank != null ? tank.gameObject : null;
            PsychicStats stats = lucy != null ? lucy.GetComponent<PsychicStats>() : null;
            ColdTremble tremble = lucy != null ? lucy.GetComponent<ColdTremble>() : null;
            if (room == null || stats == null || tremble == null) { Record("tremble_study", false, "no W16, no stats or no ColdTremble on her"); yield break; }
            Vector3 at = new Vector3(3.45f, 0f, -21.94f); // the walkway of W16, between the hatch and the entry
            Vector3 eye = at + new Vector3(-1.6f, 1.45f, -1.2f);
            tank.Teleport(at, YawToward(at, eye));
            var cam = new GameObject("Tremble_Camera").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at + Vector3.up * 1.25f - eye));
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.05f;
            var peak = new Dictionary<string, float>();
            foreach (string outfit in new[] { OutfitChange.NudeId, OutfitChange.GuardId })
            {
                if (stats.Outfit == null || stats.Outfit.outfitId != outfit) OutfitChange.Change(lucy, OutfitChange.Load(outfit));
                tank.Teleport(at, YawToward(at, eye));
                yield return new WaitForSecondsRealtime(2.5f); // the tremble fades in over about a second
                float max = 0f;
                for (int i = 0; i < 45; i++)
                {
                    max = Mathf.Max(max, tremble.LastDegrees);
                    ShotRenderer.Render(cam, Path.Combine(dir, $"tremble_{outfit}_{i:000}.png"), 960, 540, useTargetTexture: true);
                    yield return new WaitForSecondsRealtime(1f / 30f);
                }
                peak[outfit] = max;
                Debug.Log($"[Act1Playthrough] tremble in W16, {outfit}: the largest turn of a bone {max:0.00} degrees, weight {tremble.Weight:0.00}, room {RoomTracker.CurrentId}");
            }
            if (stats.Outfit != null && stats.Outfit.outfitId != OutfitChange.NudeId) OutfitChange.Change(lucy, OutfitChange.Load(OutfitChange.NudeId));
            Destroy(cam.gameObject);
            Record("tremble_study", peak[OutfitChange.NudeId] > 0.3f && peak[OutfitChange.GuardId] < 0.01f,
                $"naked {peak[OutfitChange.NudeId]:0.00} degrees at the most, uniform {peak[OutfitChange.GuardId]:0.00} (ColdTremble.Enabled {ColdTremble.Enabled})");
        }

        /// <summary>The bounds of what shows of a prop (its enabled, active renderers).</summary>
        private static Bounds Shown(Transform t, out bool any)
        {
            any = false;
            var b = new Bounds();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>The largest prop of the room that the camera frames (a model, a built thing, a dressing prop; no sign).</summary>
        private static (Transform, Bounds) MainProp(Room room, FixedCamera cam, Camera view)
        {
            Transform props = room.transform.Find("[Props]");
            if (props == null || view == null) return (null, default);
            Transform best = null;
            Bounds bestB = default;
            float bestV = 0f;
            foreach (Transform t in props)
            {
                if (t.name.StartsWith("Sign") || t.name.StartsWith("Tread") || t.name.Contains("Window") || t.name.Contains("Mat")) continue;
                Bounds b = Shown(t, out bool any);
                if (!any || b.size.y < 0.3f || b.size.y > 3f || b.size.x * b.size.z > 12f) continue;
                Vector3 v = WorldToViewport(cam, view, b.center);
                if (v.z < 0.5f || v.z > 14f || v.x < 0.08f || v.x > 0.92f || v.y < 0.08f || v.y > 0.92f) continue;
                float vol = b.size.x * b.size.y * b.size.z;
                if (vol > bestV) { bestV = vol; best = t; bestB = b; }
            }
            return (best, bestB);
        }

        private static Vector3 WorldToViewport(FixedCamera cam, Camera view, Vector3 p)
        {
            // The camera's own pose (the director moves the main camera there on a cut): project from it.
            Transform c = cam.transform;
            Vector3 local = c.InverseTransformPoint(p);
            if (local.z <= 0.01f) return new Vector3(-1f, -1f, local.z);
            float fov = cam.fieldOfView, aspect = (float)ShotWidth / ShotHeight;
            float h = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return new Vector3(0.5f + local.x / (local.z * h * aspect) * 0.5f, 0.5f + local.y / (local.z * h) * 0.5f, local.z);
        }

        /// <summary>A free floor point beside the prop, 0.45 m off one of its sides, in frame and seen by the camera; the camera's side first.</summary>
        private Vector3 Beside(Room room, FixedCamera cam, Camera view, Bounds b)
        {
            Vector3 c = b.center;
            var points = new List<Vector3>
            {
                new Vector3(b.max.x + 0.45f, room.BaseY, c.z), new Vector3(b.min.x - 0.45f, room.BaseY, c.z),
                new Vector3(c.x, room.BaseY, b.max.z + 0.45f), new Vector3(c.x, room.BaseY, b.min.z - 0.45f),
                new Vector3(b.max.x + 0.45f, room.BaseY, b.max.z + 0.45f), new Vector3(b.min.x - 0.45f, room.BaseY, b.min.z - 0.45f),
                new Vector3(b.max.x + 0.45f, room.BaseY, b.min.z - 0.45f), new Vector3(b.min.x - 0.45f, room.BaseY, b.max.z + 0.45f),
            };
            Vector3 eye = cam.transform.position;
            foreach (Vector3 p in points.OrderBy(p => Vector3.Distance(new Vector3(p.x, eye.y, p.z), eye)))
            {
                if (!room.Contains(p, -0.35f)) continue;
                Vector3 f = Floor(p);
                if (Mathf.Abs(f.y - room.BaseY) > 0.3f && room.id != "S1") continue;
                if (!Free(f)) continue;
                Vector3 chest = f + Vector3.up * 1.0f, head = f + Vector3.up * 1.6f, feet = f + Vector3.up * 0.1f;
                Vector3 vc = WorldToViewport(cam, view, chest), vh = WorldToViewport(cam, view, head), vf = WorldToViewport(cam, view, feet);
                if (vc.z < 0.5f || vc.x < 0.06f || vc.x > 0.94f || vh.y > 0.97f || vf.y < 0.03f || vc.y < 0.05f) continue;
                if (Physics.Linecast(eye, chest, out RaycastHit hit, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(lucy)) continue;
                return f;
            }
            return Vector3.positiveInfinity;
        }

        /// <summary>
        /// Every doorway of the slice, both ways: a depth-first tour of the rooms by their exits from a start room. Each doorway is
        /// crossed out and back once (the way back proves it both ways). A room reached by two doorways is entered by each.
        /// </summary>
        private static string[] DoorTour(string start)
        {
            var route = new List<string> { start };
            var used = new HashSet<string>();
            void Visit(string id)
            {
                Room room = Room.Of(id);
                if (room == null) return;
                foreach (Room.Exit e in room.exits.OrderBy(e => e.to, StringComparer.Ordinal))
                {
                    if (string.IsNullOrEmpty(e.to) || Room.Of(e.to) == null) continue;
                    string key = string.CompareOrdinal(id, e.to) < 0 ? id + "|" + e.to : e.to + "|" + id;
                    if (!used.Add(key)) continue;
                    route.Add(e.to);
                    Visit(e.to);
                    route.Add(id);
                }
            }
            Visit(start);
            return route.ToArray();
        }

        /// <summary>Out of the way of a layout walk: the beats done, the figures off, every door open, the tube out.</summary>
        private void ClearTheWay()
        {
            int beats = 0, figures = 0, doors = 0;
            foreach (GlorifiedBody.Story.ScriptedSequence seq in FindObjectsByType<GlorifiedBody.Story.ScriptedSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(seq.doneFlag) && !StoryFlags.Has(seq.doneFlag)) { StoryFlags.Raise(seq.doneFlag); beats++; }
            foreach (string flag in new[] { "hold_tube_out", "hold_airlock_open", "hold_h2_runner_out", "hold_h3_open", "hold_h4_release", "sector_c_released" }) StoryFlags.Raise(flag); // sector_c_released: the sheet of sector C goes (Gate_Sheeting)
            foreach (string flag in GlorifiedBody.Story.Act1WalkMode.GateFlags) StoryFlags.Raise(flag); // the W8 disc and the W9 door, the G18 breaker, the end of the H7 flight, the U0 to U1 steel door (as the walk mode)
            // The flight of H7 (round 570) jams FireDoor_H7_H8 again on hold_h7_flight_shut when she walks in: it stops before the doors open.
            int flights = 0;
            foreach (GlorifiedBody.Story.RoomFlight f in FindObjectsByType<GlorifiedBody.Story.RoomFlight>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (f.enabled) flights++; f.enabled = false; }
            foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
                if (agent.transform != lucy && !agent.transform.IsChildOf(lucy)) { agent.gameObject.SetActive(false); figures++; }
            foreach (FireDoor d in FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) { d.Open("bot", true); doors++; }
            foreach (LockedDoor d in FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) { d.Open(true); doors++; }
            foreach (GlassDoor d in FindObjectsByType<GlassDoor>(FindObjectsSortMode.None)) { d.Open(true); doors++; }
            Physics.SyncTransforms();
            Record("clear_the_way", true, $"{beats} beats marked done, {figures} figures off, {flights} flights off, {doors} doors open");
        }

        /// <summary>The corners of the NavMesh path to the doorway, through it, and on to the goal.</summary>
        private static List<Vector3> Route(Vector3 start, Vector3 mouth, Vector3 outward, Vector3 goal)
        {
            var list = new List<Vector3>();
            Vector3 before = mouth - outward * 0.7f, after = mouth + outward * 0.7f;
            foreach ((Vector3 a, Vector3 b) in new[] { (start, before), (after, goal) })
            {
                if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1.5f, NavMesh.AllAreas)) return null;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return null;
                list.AddRange(path.corners.Skip(1));
                if (b == before) list.Add(after);
            }
            return list;
        }

        /// <summary>A point in the room past the doorway: 2.5 m in, or less in a small room, clear of the props.</summary>
        private static Vector3 Inside(Room room, Vector3 mouth, Vector3 outward)
        {
            for (float d = 2.5f; d >= 0.8f; d -= 0.3f)
            {
                Vector3 p = mouth + outward * d;
                if (room.id == "S1") p = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, 0f, room.rect.y + 1.2f) + Vector3.up * -4f;
                if (room.id != "S1" && Mathf.Abs(Floor(p).y - room.BaseY) > 0.3f) continue; // on a prop (round 286: the H4 exam table, 1.39 m with its back rest), not the floor
                if (Free(p)) return Floor(p);
            }
            return Floor(mouth + outward * 1.2f);
        }

        private static Vector3 Floor(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 8f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) ? hit.point : p;

        private static bool Free(Vector3 p)
        {
            Vector3 f = Floor(p);
            return !Physics.CheckCapsule(f + Vector3.up * 0.4f, f + Vector3.up * 1.5f, 0.35f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
        }

        private static Vector3 FreePointIn(Room room, Bounds area)
        {
            Vector3 c = new Vector3(area.center.x, room.BaseY, area.center.z);
            float reach = Mathf.Max(area.extents.x, area.extents.z);
            for (float r = 0f; r <= reach; r += 0.4f)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    Vector3 p = new Vector3(c.x + Mathf.Cos(a) * r, room.BaseY, c.z + Mathf.Sin(a) * r);
                    if (!area.Contains(new Vector3(p.x, area.center.y, p.z)) || !room.Contains(p, -0.4f)) continue;
                    Vector3 f = Floor(p);
                    if (f.y > room.BaseY + 0.3f && room.id != "S1") continue;
                    if (Free(f)) return f;
                }
            return Floor(c);
        }

        private static float YawToward(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from; d.y = 0f;
            return d.sqrMagnitude < 0.01f ? 0f : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>Held keys with a short release gap, as the tutorial drive's hand.</summary>
        private sealed class HandKeys
        {
            private readonly VirtualPad pad;
            private readonly HashSet<InputManager.GameAction> held = new HashSet<InputManager.GameAction>();
            private static readonly Dictionary<InputManager.GameAction, float> releasedAt = new Dictionary<InputManager.GameAction, float>();
            /// <summary>A key pressed again within the double-tap window is a dodge (TankController): it waits this long.</summary>
            private const float ReleaseHold = 0.45f;
            public HandKeys(VirtualPad pad) { this.pad = pad; }
            public void Set(InputManager.GameAction action, bool wanted)
            {
                if (held.Contains(action) == wanted) return;
                if (wanted && releasedAt.TryGetValue(action, out float t) && Time.realtimeSinceStartup - t < ReleaseHold) return;
                if (wanted) held.Add(action);
                else { held.Remove(action); releasedAt[action] = Time.realtimeSinceStartup; }
                pad.SetHeld(action, wanted);
            }
            public void Release()
            {
                foreach (InputManager.GameAction a in held) releasedAt[a] = Time.realtimeSinceStartup;
                held.Clear();
                pad.ReleaseAll();
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"act1\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDirOrData;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            Debug.Log($"[Act1Bot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("act1_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
