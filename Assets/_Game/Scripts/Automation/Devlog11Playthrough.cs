using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Gore;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The three clips of devlog 11 (2026-12-16; the script devlog/ep11/long_v1.md, its "CLIP TO RECORD" notes). Bot-only: no game
    /// code and no scene file changes.
    ///   hud   TrainingRoom: a fight with the HUD on (a shot at her, her blast, nobody dies), she walks away from it, the HUD stays
    ///         PlayerHud.HideSeconds after the last reason, then it fades (hud_hides_raw, cut later to hud_hides_10s).
    ///   rack  Act1 in the walk mode, W8b: a fixed bot camera near the server rack, the LED bars scroll, no figure (server_rack_raw).
    ///   walk  Act1 in the walk mode (no figures, every door open), the game cameras, no HUD: walk_a W2 east, walk_b W2 west end (the
    ///         game camera Cam_W2_02), walk_c W5, walk_d W7 beside a training dummy, walk_e W15 and back to W2. The pieces are cut
    ///         later to act1_rooms_walk. The doorway from W2 to W14 has no door leaf, and the cameras Cam_W2_add0, Cam_W2_00 and
    ///         Cam_W2_01 look into W14 (the wall code), so no piece uses them.
    /// The walk again in parts: south (walk_c), gym (walk_d), kitchen (walk_e). One Act1 load takes about 5 GB, so walk and rack share one load: devlog11_walk+rack. The hud clip: devlog11_hud.
    /// tools/unity.sh record TrainingRoom Main_Menu devlog11_hud 900; tools/unity.sh record Act1 Main_Menu devlog11_walk+rack 2400.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Devlog11Playthrough : MonoBehaviour
    {
        [Serializable]
        private class Step
        {
            public string name;
            public bool ok;
            public string detail;
            public float t;
        }

        private const string Prefix = "devlog11";

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private VirtualPad pad;
        private Camera botCam;
        private GameObject lucy;
        private TankController tank;

        public static bool IsRequested => BotArgs.Bot != null && BotArgs.Bot.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<Devlog11Playthrough>() != null) return;
            var go = new GameObject("[Devlog11Playthrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<Devlog11Playthrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private void Update() => pad?.Commit();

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
            string line = $"[Devlog11Bot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_devlog11_bot"); // no save of the bot reaches the player's saves
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            string[] clips = BotArgs.Bot.Substring(Prefix.Length).TrimStart('_').ToLowerInvariant().Split('+');
            Debug.Log($"[Devlog11Bot] clips {string.Join(", ", clips)}, record {FrameRecorder.Enabled}");
            var cam = new GameObject("[Devlog11Camera]");
            DontDestroyOnLoad(cam);
            botCam = cam.AddComponent<Camera>();
            botCam.enabled = false; // only the recorder renders it
            foreach (string clip in clips)
            {
                switch (clip)
                {
                    case "hud": yield return HudHides(); break;
                    case "rack": yield return Rack(); break;
                    case "walk": yield return RoomsWalk(); break;
                    case "south": yield return Load("Act1", true); yield return SouthWalk(); break;
                    case "gym": yield return Load("Act1", true); yield return GymWalk(); break;
                    case "kitchen": yield return Load("Act1", true); yield return KitchenWalk(); break;
                    default: Record(clip, false, "no such clip"); break;
                }
                yield return EndClip();
            }
            Finish();
        }

        // ── The load, the clip ────────────────────────────────────────

        private IEnumerator Load(string room, bool walkMode)
        {
            if (SceneManager.GetActiveScene().name == room && lucy != null) yield break; // one load for the Act1 clips
            pad?.ReleaseAll();
            float t0 = BotClock.Now;
            while (!(GameManager.Instance != null && GameManager.Instance.IsInMenu) && BotClock.Now - t0 < 30f) yield return null;
            if (walkMode) Act1WalkMode.Requested = true;
            GameManager.Instance.LoadLevel(room);
            float r0 = Time.realtimeSinceStartup;
            while (!(SceneManager.GetActiveScene().name == room && GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - r0 < 180f) yield return null;
            yield return BotClock.Wait(2f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            tank = lucy != null ? lucy.GetComponent<TankController>() : null;
            if (pad == null) pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            botCam.CopyFrom(Camera.main);
            botCam.enabled = false;
            botCam.nearClipPlane = 0.05f;
            Record("load_" + room, tank != null && SceneManager.GetActiveScene().name == room && (!walkMode || Act1WalkMode.Active),
                $"in {Time.realtimeSinceStartup - r0:0.0} s, room {RoomTracker.CurrentId}" + (walkMode ? $", walk mode {Act1WalkMode.Active}, figures off {Act1WalkMode.Figures}, doors open {Act1WalkMode.Doors}" : "") + $", memory {Rss()}");
            if (room == "Act1" && tank != null) yield return KeepTheRoomsOfTheClips();
        }

        /// <summary>
        /// The level takes over 5 GB in a record run since the dressing passes (the first Act1 run was stopped at the cap). The rooms that
        /// no clip can see go from the play scene, and their textures and meshes with them. The scene file does not change.
        /// </summary>
        private static readonly HashSet<string> KeptRooms = new HashSet<string> { "W2", "W3", "W4", "W5", "W6", "W7", "W8", "W8b", "W9", "W14", "W15", "H9" };

        private IEnumerator KeepTheRoomsOfTheClips()
        {
            string before = Rss();
            tank.Teleport(Floor(new Vector3(20f, 0f, 12.6f)), 270f); // out of H1 first
            yield return BotClock.Wait(1f);
            int gone = 0;
            foreach (Room room in Room.All.ToArray())
            {
                if (KeptRooms.Contains(room.id)) continue;
                room.gameObject.SetActive(false);
                Destroy(room.gameObject);
                gone++;
            }
            yield return null;
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            yield return BotClock.Wait(1f);
            Record("rooms_kept", Room.All.Count == KeptRooms.Count, $"{gone} rooms gone, {Room.All.Count} kept, memory {before} -> {Rss()}, room {RoomTracker.CurrentId}");
        }

        private static string Rss()
        {
            try { return File.ReadAllLines("/proc/self/status").First(l => l.StartsWith("RssAnon")).Substring(8).Trim(); }
            catch (Exception) { return "?"; }
        }

        /// <summary>A clip. hud: the player HUD over the game camera. Without it, nothing is drawn over the picture.</summary>
        private static void BeginClip(string name, bool hud, Func<Camera> camera = null)
        {
            if (!FrameRecorder.Enabled) return;
            FrameRecorder.OverlayProvider = hud ? null : (Func<List<Canvas>>)(() => new List<Canvas>());
            FrameRecorder.OverlaysOnOwnCamera = false;
            FrameRecorder.CameraProvider = camera;
            FrameRecorder.Ensure().Begin(name);
        }

        private static IEnumerator EndClip()
        {
            yield return DevlogClip.End();
            FrameRecorder.OverlayProvider = null;
            FrameRecorder.CameraProvider = null;
        }

        private static int Frames(float clipStart) => Mathf.RoundToInt((BotClock.Now - clipStart) * FrameRecorder.Fps);

        // ── 1. hud_hides ──────────────────────────────────────────────

        /// <summary>The readout's fade runs on the unscaled clock (0.3 s of real time), and a captured frame takes longer than that in
        /// real time, so in a clip the fade would be one step. This puts the same fade on the video clock: the same rule, the same 0.3 s.</summary>
        [DefaultExecutionOrder(9000)]
        private sealed class FadeOnVideoClock : MonoBehaviour
        {
            public PlayerHud Hud;
            public CanvasGroup Readout;
            public float Alpha = 1f;
            private void LateUpdate()
            {
                if (Hud == null || Readout == null) return;
                Alpha = Mathf.MoveTowards(Alpha, Hud.ReadoutShown ? 1f : 0f, Time.deltaTime / PlayerHud.FadeSeconds);
                Readout.alpha = Alpha;
            }
        }

        private IEnumerator HudHides()
        {
            yield return Load("TrainingRoom", false);
            if (tank == null) yield break;
            PlayerHud hud = FindFirstObjectByType<PlayerHud>();
            Health health = lucy.GetComponentInChildren<Health>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            GameObject a = GameObject.Find("Dummy_A"), b = GameObject.Find("Dummy_B");
            if (hud == null || a == null || b == null) { Record("hud", false, $"hud {hud != null} Dummy_A {a != null} Dummy_B {b != null}"); yield break; }
            FadeOnVideoClock fade = hud.gameObject.AddComponent<FadeOnVideoClock>();
            fade.Hud = hud;
            fade.Readout = hud.Canvas.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "Readout");
            b.SetActive(false); // one opponent: the frame stays clear
            foreach (GameObject cast in SceneManager.GetActiveScene().GetRootGameObjects())
                if (cast.name.StartsWith("Cast_")) cast.SetActive(false); // the line of class models is no part of a fight
            GameObject crate = GameObject.Find("Prop_Crate_1");
            if (crate != null) crate.SetActive(false); // it stood under the power list in the second picture
            // The gore option on Off (a player's option): with the splash on the wall behind him, take 1 read as if he died.
            GoreTier tier = GoreManager.Instance != null ? GoreManager.Instance.CurrentTier : GoreTier.Full;
            if (GoreManager.Instance != null) GoreManager.Instance.SetTier(GoreTier.Off);
            DummyShooter gun = a.GetComponent<DummyShooter>();
            Health his = a.GetComponent<Health>();
            his.SetMaxHealth(1000f, true); // her blast hurts him and does not kill him
            gun.HoldFire = true;

            // The set-up of Cam_NorthEast (it looks south-west over the room): she stands in its zone, he in the middle distance.
            Vector3 herAt = new Vector3(2.0f, 0f, 1.6f), hisAt = new Vector3(-1.8f, 0f, -0.4f);
            MoveFigure(a, hisAt, YawTo(hisAt, herAt));
            tank.Teleport(herAt, YawTo(herAt, hisAt));
            stats.DebugSet(100f, 0f);
            powers.Select(PowerKind.Blast);
            yield return BotClock.Wait(1.5f);
            Debug.Log($"[Devlog11Bot] hud: camera {FixedCameraDirector.Instance?.CurrentName}, her {lucy.transform.position}, him {a.transform.position}, HP {health.CurrentHealth:0}, shown {hud.ReadoutShown} ({hud.ShowReason})");

            BeginClip("hud_hides_raw", true);
            float c0 = BotClock.Now;
            gun.HoldFire = false;
            int shots = gun.ShotsFired;
            yield return Until(() => gun.ShotsFired > shots, 8f);
            Record("he_fires", gun.ShotsFired > shots, $"frame {Frames(c0)}, her HP {health.CurrentHealth:0}");
            yield return BotClock.Wait(0.5f);
            gun.HoldFire = true;
            float hp0 = his.CurrentHealth;
            lockOn.SetTarget(a.GetComponentInChildren<LockOnTargetable>());
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return Until(() => his.CurrentHealth < hp0, powers.Selected.fullChargeTime + 0.6f);
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return Until(() => his.CurrentHealth < hp0, 0.4f);
            if (his.CurrentHealth >= hp0) powers.FireAt(powers.Selected, 1f, a.GetComponentInChildren<LockOnTargetable>());
            yield return BotClock.Wait(0.2f);
            Record("her_blast", his.CurrentHealth < hp0 && !his.IsDead, $"frame {Frames(c0)}, his health {hp0:0} -> {his.CurrentHealth:0}, dead {his.IsDead}, her MK {stats.Nalcon:0}");
            yield return BotClock.Wait(0.5f);

            // His second shot: she dodges it.
            float hp1 = health.CurrentHealth;
            shots = gun.ShotsFired;
            gun.HoldFire = false;
            yield return Until(() => gun.TelegraphProgress > 0.72f, 8f);
            pad.SetHeld(InputManager.GameAction.TurnRight, true);
            pad.Tap(InputManager.GameAction.Dodge);
            yield return null;
            yield return null;
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            yield return Until(() => gun.ShotsFired > shots, 3f);
            gun.HoldFire = true;
            yield return BotClock.Wait(0.3f);
            Record("she_dodges", gun.ShotsFired > shots && health.CurrentHealth >= hp1, $"frame {Frames(c0)}, HP {hp1:0} -> {health.CurrentHealth:0}");
            yield return BotClock.Wait(1.2f);

            // The end of the fight: he holds his fire from here on and stays on his feet, the lock lets go of him, and she walks to the
            // south-west corner, where Cam_SouthWest has the picture (he stands at its right side).
            Record("fight_ends", !his.IsDead && !health.IsDead, $"frame {Frames(c0)}, combat {CombatState.Now}, HP {health.CurrentHealth:0}");
            foreach (LockOnTargetable t in a.GetComponentsInChildren<LockOnTargetable>()) t.enabled = false;
            lockOn.SetTarget(null);
            tank.Teleport(new Vector3(-1.25f, 0f, -2.6f), 270f);
            yield return null;
            Debug.Log($"[Devlog11Bot] hud: the cut at frame {Frames(c0)}, camera {FixedCameraDirector.Instance?.CurrentName}");
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return BotClock.Wait(0.9f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return Until(() => !CombatState.Now, 14f);
            float quiet = BotClock.Now;
            Record("combat_over", !CombatState.Now, $"frame {Frames(c0)}, shown {hud.ReadoutShown}, reason {hud.ShowReason}");
            yield return Until(() => !hud.ReadoutShown, PlayerHud.HideSeconds + 6f);
            Record("hud_hides", !hud.ReadoutShown && BotClock.Now - quiet > PlayerHud.HideSeconds - 0.3f, $"frame {Frames(c0)}, {BotClock.Now - quiet:0.0} s after the last reason (the rule: {PlayerHud.HideSeconds} s)");
            yield return Until(() => fade.Alpha <= 0f, 2f);
            Record("hud_gone", fade.Alpha <= 0f, $"frame {Frames(c0)}, the fade {PlayerHud.FadeSeconds} s");
            yield return BotClock.Wait(1.0f);
            pad.SetHeld(InputManager.GameAction.Forward, true); // a clean picture that still plays
            yield return BotClock.Wait(0.9f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return BotClock.Wait(2.6f);
            Record("hud_stays_off", !hud.ReadoutShown && !his.IsDead && a.activeInHierarchy, $"frame {Frames(c0)}, he is alive {!his.IsDead}");
            yield return EndClip();
            if (GoreManager.Instance != null) GoreManager.Instance.SetTier(tier);
        }

        private static void MoveFigure(GameObject figure, Vector3 at, float yaw)
        {
            NavMeshAgent agent = figure.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(at);
            figure.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Rigidbody body = figure.GetComponent<Rigidbody>();
            if (body != null) { body.position = at; body.rotation = figure.transform.rotation; }
            Physics.SyncTransforms();
        }

        // ── 2. server_rack ────────────────────────────────────────────

        private IEnumerator Rack()
        {
            yield return Load("Act1", true);
            if (tank == null) yield break;
            Room w8b = Room.Of("W8b");
            Transform rack = w8b != null ? w8b.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Look_Server_Rack") : null;
            if (rack == null) { Record("rack", false, "no Look_Server_Rack in W8b"); yield break; }
            // She stands in W8b, unseen: the room cull follows her room.
            tank.Teleport(Floor(new Vector3(15.6f, 0f, 5.9f)), 0f);
            yield return BotClock.Wait(1.5f);
            Renderer[] hers = lucy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (Renderer r in hers) r.enabled = false;
            Bounds box = new Bounds(rack.position, Vector3.zero);
            foreach (Renderer r in rack.GetComponentsInChildren<Renderer>()) box.Encapsulate(r.bounds);
            // The lens near the south-east edge of the block, so two faces with their LED bars show. The game's own camera films it, put
            // there with a FixedCamera and the director override: it has the level's grade, and a separate bot camera cut the lamp's
            // light on the wall in hard steps (takes 1 and 2). The bot saves a still of each place and waits up to 150 s for a pick
            // (<run>/pick.txt, the number). No pick: place 0.
            Vector3 edge = new Vector3(box.max.x, 0f, box.min.z), mid = box.center;
            var lens = new List<(Vector3 at, Vector3 look, float fov)>
            {
                (edge + new Vector3(0.75f, 1.45f, -0.95f), mid + Vector3.up * 0.05f, 56f),
                (edge + new Vector3(0.55f, 2.0f, -0.75f), mid + Vector3.up * 0.15f, 54f),
                (new Vector3(16.2f, 2.5f, 5.6f), mid + Vector3.up * 0.05f, 36f),
                (edge + new Vector3(0.35f, 1.5f, -1.15f), mid + new Vector3(0.1f, 0.05f, 0f), 56f),
            };
            var place = new GameObject("[Devlog11_Rack_Camera]").AddComponent<FixedCamera>();
            place.cameraName = "Devlog11_Rack";
            void Aim(int i)
            {
                place.transform.SetPositionAndRotation(lens[i].at, Quaternion.LookRotation(lens[i].look - lens[i].at));
                place.fieldOfView = lens[i].fov;
                FixedCameraDirector.Instance.Override(place);
            }
            for (int i = 0; i < lens.Count; i++)
            {
                Aim(i);
                yield return null;
                yield return null;
                ShotRenderer.Render(Camera.main, Path.Combine(BotArgs.RunDir, "lens", i + ".png"), 1920, 1080, useTargetTexture: true);
            }
            string pickFile = Path.Combine(BotArgs.RunDir, "pick.txt");
            Debug.Log($"[Devlog11Bot] rack: {lens.Count} stills saved, waiting for {pickFile}");
            float p0 = Time.realtimeSinceStartup;
            while (!File.Exists(pickFile) && Time.realtimeSinceStartup - p0 < 150f) yield return null;
            yield return null;
            int pick = File.Exists(pickFile) && int.TryParse(File.ReadAllText(pickFile).Trim(), out int picked) ? Mathf.Clamp(picked, 0, lens.Count - 1) : 0;
            Aim(pick);
            yield return null;
            yield return null;
            Vector3 at = lens[pick].at;
            BeginClip("server_rack_raw", false);
            yield return BotClock.Wait(10.5f);
            yield return EndClip();
            FixedCameraDirector.Instance.Override(null);
            foreach (Renderer r in hers) r.enabled = true;
            Record("rack", RoomTracker.CurrentId == "W8b", $"lens {pick}, room {RoomTracker.CurrentId}, the block {box.size:0.00} at {box.center:0.00}, the lens {at:0.00}, {hers.Length} renderers of her off");
        }

        // ── 3. act1_rooms_walk ────────────────────────────────────────

        private IEnumerator RoomsWalk()
        {
            yield return Load("Act1", true);
            if (tank == null) yield break;
            FixedCameraDirector director = FixedCameraDirector.Instance;

            // a. W2, from its east end west: Cam_W2_04, Cam_W2_03. She stops being filmed before x 16.2 (Cam_W2_add0 looks into W14).
            yield return Piece("walk_a", new Vector3(23.3f, 0f, 12.6f), null, () => lucy.transform.position.x < 16.5f, "W2", new Vector3(15.0f, 0f, 12.6f));
            // b. W2, its west end, through the game camera Cam_W2_02 (its own zone there gives way to Cam_W2_add0).
            FixedCamera low = FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).FirstOrDefault(c => c.cameraName == "Cam_W2_02");
            director.Override(low);
            yield return Piece("walk_b", new Vector3(8.6f, 0f, 12.6f), null, () => lucy.transform.position.x < 4.2f, "W2", new Vector3(2.5f, 0f, 12.6f));
            director.Override(null);
            yield return SouthWalk();

            yield return GymWalk();
            yield return KitchenWalk();
        }

        private IEnumerator SouthWalk()
        {
            // c. W5, from its north door south, then to the doorway of W9 (not through it).
            Place(new Vector3(1.4f, 0f, 10.6f), 180f);
            yield return BotClock.Wait(1.5f);
            BeginClip("walk_c", false);
            float c0 = BotClock.Now;
            yield return WalkTo(new Vector3(1.4f, 0f, -5.9f), 20f, 0.3f, straight: true);
            int south = Frames(c0);
            yield return BotClock.Wait(0.4f);
            yield return WalkTo(new Vector3(2.75f, 0f, -6.1f), 6f, 0.3f, straight: true);
            int end = Frames(c0);
            while (BotClock.Now - c0 < 14.5f) yield return null;
            yield return EndClip();
            Record("walk_c", RoomTracker.CurrentId == "W5" && lucy.transform.position.z < -5f, $"south at frame {south}, the doorway at frame {end}, room {RoomTracker.CurrentId}, at {lucy.transform.position:0.00}, camera {FixedCameraDirector.Instance.CurrentName}");
        }

        private IEnumerator GymWalk()
        {
            FixedCameraDirector director = FixedCameraDirector.Instance;
            // d. W7: in through the door, to a training dummy, beside it, then out to the east side.
            Vector3 dummy = new Vector3(8.1f, 0f, -1.2f);
            Vector3 beside = new Vector3(8.82f, 0f, -0.98f); // between two dummies: off the NavMesh (the agents are wider than she is)
            Place(new Vector3(3.6f, 0f, 1.5f), 90f);
            yield return BotClock.Wait(1.5f);
            BeginClip("walk_d", false);
            float d0 = BotClock.Now;
            yield return WalkTo(new Vector3(9.3f, 0f, 1.2f), 12f, 0.5f);
            yield return WalkTo(beside, 8f, 0.12f, straight: true);
            yield return Face(YawTo(lucy.transform.position, new Vector3(5.2f, 0f, 4.3f)), 3f); // to the lens of Cam_W7_add0
            Record("walk_d_beside", BotSteering.PlanarDistance(lucy.transform.position, dummy) < 1.1f,
                $"frame {Frames(d0)}, {BotSteering.PlanarDistance(lucy.transform.position, dummy):0.00} m from the dummy, at {lucy.transform.position:0.00}, camera {director.CurrentName}");
            yield return BotClock.Wait(7.5f);
            yield return WalkTo(new Vector3(9.4f, 0f, 1.4f), 8f, 0.5f);
            yield return WalkTo(new Vector3(5.0f, 0f, 1.6f), 10f, 0.5f);
            while (BotClock.Now - d0 < 21.5f) yield return null;
            yield return EndClip();
            Record("walk_d", RoomTracker.CurrentId == "W7", $"room {RoomTracker.CurrentId}, camera {director.CurrentName}");

        }

        private IEnumerator KitchenWalk()
        {
            FixedCameraDirector director = FixedCameraDirector.Instance;
            // e. W15: in from its door, to the east side, a look, and back out to W2.
            Place(new Vector3(24.9f, 0f, 12.7f), 95f);
            yield return BotClock.Wait(1.5f);
            BeginClip("walk_e", false);
            float e0 = BotClock.Now;
            yield return WalkTo(new Vector3(31.2f, 0f, 12.0f), 12f, 0.4f);
            string far = director.CurrentName;
            yield return Face(YawTo(lucy.transform.position, new Vector3(29.2f, 0f, 10.4f)), 3f); // to the birthday table
            yield return BotClock.Wait(2.6f);
            yield return WalkTo(new Vector3(25.0f, 0f, 12.7f), 14f, 0.5f);
            int door = Frames(e0);
            yield return WalkTo(new Vector3(17.0f, 0f, 12.6f), 14f, 0.4f);
            int end = Frames(e0);
            while (BotClock.Now - e0 < 22.5f) yield return null;
            yield return EndClip();
            Record("walk_e", RoomTracker.CurrentId == "W2" && lucy.transform.position.x > 16.25f, $"room {RoomTracker.CurrentId}, the far camera {far}, at the door frame {door}, the end of the walk frame {end}, at {lucy.transform.position:0.00}, camera {director.CurrentName}");
        }

        /// <summary>One filmed walk: placed at a point, already walking when the clip starts, to the stop condition.</summary>
        private IEnumerator Piece(string name, Vector3 from, float? yaw, Func<bool> stop, string room, Vector3 to)
        {
            Place(from, yaw ?? YawTo(from, to));
            yield return BotClock.Wait(1.5f);
            var cameras = new List<string>();
            BeginClip(name, false);
            float c0 = BotClock.Now;
            yield return WalkTo(to, 25f, 0.45f, stop, () =>
            {
                string n = FixedCameraDirector.Instance.CurrentName;
                if (cameras.Count == 0 || !cameras[cameras.Count - 1].StartsWith(n + " ")) cameras.Add($"{n} @{Frames(c0)}");
            });
            int frames = Frames(c0);
            yield return EndClip();
            pad.ReleaseAll();
            Record(name, stop() && RoomTracker.CurrentId == room, $"{frames} frames, room {RoomTracker.CurrentId}, at {lucy.transform.position:0.00}, cameras {string.Join(", ", cameras)}");
        }

        private void Place(Vector3 at, float yaw)
        {
            pad.ReleaseAll();
            tank.Teleport(Floor(at), yaw);
            Physics.SyncTransforms();
        }

        /// <summary>A NavMesh walk with the tank keys (the steering of Act1ClipsPlaythrough.WalkTo: a key that came up stays up 0.5 s, so
        /// a double tap never dodges).</summary>
        private IEnumerator WalkTo(Vector3 goal, float max, float reachGoal, Func<bool> stop = null, Action perFrame = null, bool straight = false)
        {
            var path = new NavMeshPath();
            List<Vector3> corners;
            if (straight) corners = new List<Vector3> { goal };
            else if (NavMesh.SamplePosition(lucy.transform.position, out NavMeshHit a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out NavMeshHit b, 1.5f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                corners = path.corners.Skip(1).ToList();
            else
            {
                Debug.LogWarning($"[Devlog11Bot] no NavMesh path to {goal}: a straight walk");
                corners = new List<Vector3> { goal };
            }
            Debug.Log($"[Devlog11Bot] walk from {lucy.transform.position:0.0}: {string.Join(" > ", corners.Select(p => p.ToString("0.0")))}");
            float t0 = BotClock.Now, leftUp = -9f, rightUp = -9f, forwardUp = -9f;
            bool walking = false, left = false, right = false;
            bool Key(InputManager.GameAction action, bool down, bool press, bool release, ref float upAt)
            {
                if (down && release) { down = false; upAt = BotClock.Now; }
                else if (!down && press && BotClock.Now - upAt >= 0.5f) down = true;
                pad.SetHeld(action, down);
                return down;
            }
            for (int k = 0; k < corners.Count; k++)
            {
                Vector3 corner = corners[k];
                float reach = k < corners.Count - 1 ? 0.6f : reachGoal;
                while (BotClock.Now - t0 < max && BotSteering.PlanarDistance(lucy.transform.position, corner) > reach)
                {
                    if (stop != null && stop()) yield break;
                    Vector3 to = corner - lucy.transform.position; to.y = 0f;
                    Vector3 fwd = lucy.transform.forward; fwd.y = 0f;
                    float signed = Vector3.SignedAngle(fwd, to, Vector3.up);
                    left = Key(InputManager.GameAction.TurnLeft, left, signed < -6f, signed > -2f, ref leftUp);
                    right = Key(InputManager.GameAction.TurnRight, right, signed > 6f, signed < 2f, ref rightUp);
                    walking = Key(InputManager.GameAction.Forward, walking, Mathf.Abs(signed) < 8f, Mathf.Abs(signed) > 25f, ref forwardUp);
                    perFrame?.Invoke();
                    yield return null;
                }
            }
            if (BotClock.Now - t0 >= max) Debug.LogWarning($"[Devlog11Bot] the walk to {goal} ran out of its {max:0} s at {lucy.transform.position:0.00}");
            pad.SetHeld(InputManager.GameAction.Forward, false);
            pad.SetHeld(InputManager.GameAction.TurnLeft, false);
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            yield return null;
        }

        /// <summary>The turn keys until she faces the yaw.</summary>
        private IEnumerator Face(float yaw, float max)
        {
            yield return BotClock.Wait(0.5f);
            float t0 = BotClock.Now;
            while (BotClock.Now - t0 < max)
            {
                float d = Mathf.DeltaAngle(lucy.transform.eulerAngles.y, yaw);
                if (Mathf.Abs(d) < 4f) break;
                pad.SetHeld(InputManager.GameAction.TurnRight, d > 0f);
                pad.SetHeld(InputManager.GameAction.TurnLeft, d < 0f);
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            pad.SetHeld(InputManager.GameAction.TurnLeft, false);
            yield return null;
        }

        private static Vector3 Floor(Vector3 p) => NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : p;

        private static float YawTo(Vector3 from, Vector3 to) => BotSteering.YawTo(from, to);

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = BotClock.Now;
            while (!condition() && BotClock.Now - t0 < seconds) yield return null;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            pad?.ReleaseAll();
            if (pad != null) GameInput.ClearBotSource(pad);
            SaveSystem.Folder = null;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"").Append(Esc(BotArgs.Bot)).Append("\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDir;
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            }
            Debug.Log($"[Devlog11Bot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("devlog11_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
