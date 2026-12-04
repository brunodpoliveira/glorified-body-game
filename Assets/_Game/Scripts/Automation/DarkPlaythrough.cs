using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Cameras;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The dark bot (2026-11-08): in DARK TEST she walks into the office and the lights go out, the release is dead, she
    /// starts a unit out of order and the alarm trips, then the units in order, the monitors come back, the release works.
    /// Shots: shots/dark_&lt;n&gt;_&lt;moment&gt;.png, most from the office's own camera. Active only when
    /// BotArgs.Bot == "dark": tools/unity.sh play DarkTest Main_Menu dark 300
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class DarkPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step
        {
            public string name;
            public bool ok;
            public string detail;
            public float t;
        }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;
        private VirtualPad pad;
        private PadDriver padDriver;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "dark", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<DarkPlaythrough>() != null) return;
            var go = new GameObject("[DarkPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<DarkPlaythrough>();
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
            string line = $"[DarkBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("DarkTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "DarkTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(0.5f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[DarkPad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;
            tank = lucy.GetComponent<TankController>();
            interactor = lucy.GetComponent<Interactor>();
            DarkRoom dark = FindFirstObjectByType<DarkRoom>();
            UpsBank bank = FindFirstObjectByType<UpsBank>();
            FlagSwitch release = GameObject.Find("Release_Button")?.GetComponent<FlagSwitch>();
            Room office = Room.Of("Q2"), closet = Room.Of("Q3");
            if (dark == null || bank == null || release == null || office == null) { Record("pieces_in_room", false, "no dark room, bank or release (DarkTestSetup.BuildDarkTest)"); Finish(); yield break; }
            FixedCamera officeCam = office.GetComponentsInChildren<FixedCamera>().First();
            FixedCamera closetCam = closet.GetComponentsInChildren<FixedCamera>().First();

            // 1. Before she enters: the office is lit and the monitor wall runs.
            yield return Shot("office_lit", officeCam);
            Record("lit_before", !dark.IsDark && bank.MonitorsOn == 6, $"monitors={bank.MonitorsOn}");

            // The devlog 8 clip dark_room_countdown (2026-12-03, video only): the same steps as one continuous clip, walked by the keys.
            if (FrameRecorder.Enabled) yield return Clip(lucy, dark, bank, office, officeCam);
            else
            {
                // 2. She walks in: the lights go out, the monitors go black, the units beep.
                tank.Teleport(office.Centre + new Vector3(-1.5f, 0f, -1.5f), 30f);
                t0 = BotClock.Now;
                while ((!dark.IsDark || !dark.HasInside(lucy)) && BotClock.Now - t0 < 3f) yield return null;
                yield return BotClock.Wait(0.3f);
                yield return Shot("office_dark", officeCam);
                Record("the_lights_go_out", dark.IsDark && bank.Beeping && bank.MonitorsOn == 0, $"state={bank.Current}");

                // 3. The release is dead: WAITING FOR NET.
                yield return Face(release.Point + Vector3.left * 1.0f, release.Point);
                yield return Press(InputManager.GameAction.Interact);
                yield return Shot("release_waits", officeCam);
                Record("the_release_waits", interactor.Text == "WAITING FOR NET.", interactor.Text);
                yield return BotClock.Wait(2.2f);

                // 4. ACCESS first: the alarm trips (the bot shortens the 5 s).
                bank.resetSeconds = 2f;
                yield return Unit(bank, "ACCESS");
                yield return Shot("alarm", closetCam);
                Record("access_first_trips_the_alarm", bank.Current == UpsBank.State.Alarm && bank.Alarms == 1, $"state={bank.Current}");
                t0 = BotClock.Now;
                while (!bank.Beeping && BotClock.Now - t0 < 5f) yield return null;

                // 5. NET, REC, ACCESS: the monitors come back, one by one.
                yield return Unit(bank, "NET");
                yield return Unit(bank, "REC");
                yield return Shot("two_units_up", closetCam);
                yield return Unit(bank, "ACCESS");
                yield return BotClock.Wait(bank.monitorGap * 2.5f);
                yield return Shot("monitors_coming_back", officeCam);
                t0 = BotClock.Now;
                while (bank.MonitorsOn < 6 && BotClock.Now - t0 < 6f) yield return null;
                yield return BotClock.Wait(0.3f);
                tank.Teleport(office.Centre, 0f);
                yield return BotClock.Wait(0.3f);
                yield return Shot("monitors_light_the_dark", officeCam);
                Record("the_units_in_order", bank.Done && bank.MonitorsOn == 6 && dark.IsDark, $"monitors={bank.MonitorsOn}");

                // 5b. The room lights come back after the monitors (Bruno, 2026-11-08).
                t0 = BotClock.Now;
                while (dark.IsDark && BotClock.Now - t0 < bank.lightsBackSeconds + 3f) yield return null;
                yield return BotClock.Wait(0.3f);
                yield return Shot("the_lights_come_back", officeCam);
                Record("the_lights_come_back", !dark.IsDark, $"dark={dark.IsDark}");

            }

            // 6. The release works now.
            yield return Face(release.Point + Vector3.left * 1.0f, release.Point);
            yield return Press(InputManager.GameAction.Interact);
            yield return Press(InputManager.GameAction.Interact);
            Record("the_release_works", Saving.StoryFlags.Has(release.flag), interactor.LastResult);
            Finish();
        }

        /// <summary>
        /// dark_room_countdown (devlog 8, section 16): she walks into the office and the lights go out; in the closet ACCESS first trips
        /// the alarm and she steps back; a close camera reads the displays count FAULT 5 to FAULT 1 (the full 5 s); she walks to NET,
        /// REC and ACCESS with the tank keys; the office camera shows the monitors come back one by one and the room lights 1.5 s later.
        /// </summary>
        private IEnumerator Clip(GameObject lucy, DarkRoom dark, UpsBank bank, Room office, FixedCamera officeCam)
        {
            FixedCameraDirector director = FixedCameraDirector.Instance;
            FrameRecorder.OverlayProvider = DevlogClip.AllOverlays;
            Vector3 door = new Vector3(4f, 0f, 6f); // the office's south door (DarkTestSetup: Door('S', 4, Hall))
            tank.Teleport(door + new Vector3(0f, 0f, -2.2f), 0f);
            yield return BotClock.Wait(0.8f);
            DevlogClip.Room("dark_room_countdown");
            yield return BotClock.Wait(0.6f);
            pad.SetHeld(InputManager.GameAction.Forward, true);
            float t0 = BotClock.Now;
            while ((!dark.IsDark || !dark.HasInside(lucy)) && BotClock.Now - t0 < 5f) yield return null;
            yield return BotClock.Wait(0.9f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return BotClock.Wait(1.2f);
            Record("the_lights_go_out", dark.IsDark && bank.Beeping && bank.MonitorsOn == 0, $"state={bank.Current}");

            // The closet (a cut: the closet camera): ACCESS first.
            UpsUnit access = bank.units.First(u => u.label == "ACCESS");
            yield return Face(access.Point, access.transform.position);
            yield return BotClock.Wait(0.7f);
            yield return Press(InputManager.GameAction.Interact);
            Record("access_first_trips_the_alarm", bank.Current == UpsBank.State.Alarm && bank.Alarms == 1, $"state={bank.Current} reset={bank.resetSeconds:0.0} s");
            var shown = new List<string> { access.DisplayShown };
            yield return BotClock.Wait(0.2f);

            // The countdown on the displays: a close camera from the south-west of the row; she steps back, out of its line.
            Vector3 mid = Vector3.zero;
            foreach (UpsUnit u in bank.units) mid += u.transform.position;
            mid /= bank.units.Count();
            Vector3 look = mid + new Vector3(-0.21f, 0.4f, 0f);
            var camGo = new GameObject("[DevlogUpsCamera]");
            Camera close = camGo.AddComponent<Camera>();
            if (Camera.main != null) close.CopyFrom(Camera.main);
            close.enabled = false;
            close.fieldOfView = 42f;
            close.nearClipPlane = 0.05f;
            camGo.transform.position = look + new Vector3(-1.25f, 0.55f, -1.35f);
            camGo.transform.LookAt(look);
            FrameRecorder.CameraProvider = () => close;
            pad.SetHeld(InputManager.GameAction.Back, true);
            float back0 = BotClock.Now;
            t0 = BotClock.Now;
            while (!bank.Beeping && BotClock.Now - t0 < bank.resetSeconds + 3f)
            {
                if (BotClock.Now - back0 > 0.9f) pad.SetHeld(InputManager.GameAction.Back, false);
                string d = access.DisplayShown;
                if (shown.Count == 0 || shown[shown.Count - 1] != d) shown.Add(d);
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.Back, false);
            yield return BotClock.Wait(0.6f);
            FrameRecorder.CameraProvider = null;
            Destroy(camGo);
            Record("the_countdown", shown.Contains("FAULT 5") && shown.Contains("FAULT 1") && bank.Beeping, string.Join(" > ", shown));

            // NET, REC, ACCESS by the keys.
            foreach (string label in new[] { "NET", "REC", "ACCESS" })
            {
                UpsUnit unit = bank.units.First(u => u.label == label);
                yield return WalkToUnit(unit);
                yield return Press(InputManager.GameAction.Interact);
                yield return BotClock.Wait(0.5f);
            }
            // The office camera that sees the monitor wall: the monitors one by one, then the room lights. (The first office camera,
            // the one of the bot's stills, looks away from the wall: 2026-12-03, record run 2.)
            var screens = new List<Vector3>();
            for (int i = 0; i < 6; i++) { GameObject m = GameObject.Find("Monitor_" + i); if (m != null) screens.Add(m.transform.position); }
            FixedCamera wallCam = screens.Count > 0
                ? office.GetComponentsInChildren<FixedCamera>(true).OrderByDescending(c => screens.Count(p => Sees(c, p))).First()
                : officeCam;
            Debug.Log($"[DarkBot] clip: the office camera {wallCam.cameraName} sees {screens.Count(p => Sees(wallCam, p))} of {screens.Count} monitors");
            if (director != null) director.Override(wallCam);
            t0 = BotClock.Now;
            while (bank.MonitorsOn < 6 && BotClock.Now - t0 < 6f) yield return null;
            Record("the_units_in_order", bank.Done && bank.MonitorsOn == 6 && dark.IsDark, $"monitors={bank.MonitorsOn}");
            float last = BotClock.Now;
            while (dark.IsDark && BotClock.Now - t0 < bank.lightsBackSeconds + 8f) yield return null;
            Record("the_lights_come_back", !dark.IsDark, $"dark={dark.IsDark}, {BotClock.Now - last:0.00} s after the last monitor");
            yield return DevlogClip.End(1.8f);
            if (director != null) director.Override(null);
            FrameRecorder.OverlayProvider = null;
        }

        /// <summary>A point in the camera's 16:9 frame, with no wall between.</summary>
        private static bool Sees(FixedCamera c, Vector3 p)
        {
            Vector3 local = Quaternion.Inverse(c.transform.rotation) * (p - c.transform.position);
            float tanV = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;
            if (local.z < 0.3f || Mathf.Abs(local.x / local.z) > tanH || Mathf.Abs(local.y / local.z) > tanV) return false;
            return !Physics.Linecast(c.transform.position, p + (c.transform.position - p).normalized * 0.15f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The tank keys to the unit's point (turn, walk), then she turns to face it.</summary>
        private IEnumerator WalkToUnit(UpsUnit unit)
        {
            Vector3 goal = unit.Point; goal.y = 0f;
            float t0 = BotClock.Now;
            bool walking = false;
            while (BotClock.Now - t0 < 6f)
            {
                Vector3 to = goal - tank.transform.position; to.y = 0f;
                if (to.magnitude < 0.22f) break;
                float signed = Vector3.SignedAngle(Vector3.ProjectOnPlane(tank.transform.forward, Vector3.up), to, Vector3.up);
                pad.SetHeld(InputManager.GameAction.TurnLeft, signed < -4f);
                pad.SetHeld(InputManager.GameAction.TurnRight, signed > 4f);
                // Her turning circle is about 0.6 m across at a walk: close to the point she turns in place first, or she circles it.
                float stopAngle = to.magnitude < 0.8f ? 12f : 60f;
                if (!walking && Mathf.Abs(signed) < (to.magnitude < 0.8f ? 6f : 15f)) walking = true;
                if (walking && Mathf.Abs(signed) > stopAngle) walking = false;
                pad.SetHeld(InputManager.GameAction.Forward, walking);
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            Vector3 face = unit.transform.position - tank.transform.position; face.y = 0f;
            float yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            t0 = BotClock.Now;
            while (BotClock.Now - t0 < 3f)
            {
                float d = Mathf.DeltaAngle(tank.transform.eulerAngles.y, yaw);
                if (Mathf.Abs(d) < 4f) break;
                pad.SetHeld(InputManager.GameAction.TurnRight, d > 0f);
                pad.SetHeld(InputManager.GameAction.TurnLeft, d < 0f);
                yield return null;
            }
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            pad.SetHeld(InputManager.GameAction.TurnLeft, false);
            yield return null;
            Interactable focus = interactor.FindFocus();
            Debug.Log($"[DarkBot] at {unit.label} (point {unit.Point}): her at {tank.transform.position} in {BotClock.Now - t0:0.0} s, focus {(focus != null ? focus.name : "none")}");
            if (focus == null || focus.gameObject != unit.gameObject)
            {
                Debug.LogWarning($"[DarkBot] the walk did not reach {unit.label}: Face");
                yield return Face(unit.Point, unit.transform.position);
            }
        }

        private IEnumerator Unit(UpsBank bank, string label)
        {
            UpsUnit unit = bank.units.First(u => u.label == label);
            yield return Face(unit.Point, unit.transform.position);
            yield return Press(InputManager.GameAction.Interact);
        }

        private IEnumerator Shot(string moment, FixedCamera pose)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = pose.fieldOfView;
            obj.transform.SetPositionAndRotation(pose.transform.position, pose.transform.rotation);
            cam.enabled = false;
            yield return Shot(moment, cam);
            Destroy(obj);
        }

        private TankController tank;
        private Interactor interactor;

        private IEnumerator Face(Vector3 point, Vector3 target)
        {
            point.y = 0f;
            Vector3 to = target - point;
            tank.Teleport(point, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            yield return null;
            yield return null;
        }

        private IEnumerator Press(InputManager.GameAction action)
        {
            pad.Tap(action);
            yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>The same through a camera of its own at the place, looking at the point (a close look at a screen).</summary>
        private IEnumerator Shot(string moment, Vector3 from, Vector3 at)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 50f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            yield return Shot(moment, cam);
            Destroy(obj);
        }

        private IEnumerator Shot(string moment, Camera own = null)
        {
            shotIndex++;
            yield return null; // not WaitForEndOfFrame: it never comes in a batch run
            Camera cam = own != null ? own : Camera.main;
            if (cam == null) yield break;
            // Every overlay on screen: the HUD, the subtitles, the Interact message and hint, the keypad.
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            var old = canvases.Select(c => (c.renderMode, c.worldCamera, c.planeDistance)).ToList();
            foreach (Canvas c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f;
            }
            Canvas.ForceUpdateCanvases();
            try
            {
                ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"dark_{shotIndex:00}_{moment}.png"), useTargetTexture: true);
            }
            finally
            {
                for (int i = 0; i < canvases.Count; i++)
                {
                    canvases[i].renderMode = old[i].renderMode;
                    canvases[i].worldCamera = old[i].worldCamera;
                    canvases[i].planeDistance = old[i].planeDistance;
                }
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (padDriver != null) { GameInput.ClearBotSource(padDriver.Pad); Destroy(padDriver.gameObject); }
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"dark\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[DarkBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("dark_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
