using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// BotArgs.Bot == "wake" (round 752): the wake and Stevens' speech, shot frame by frame with the screen text over the picture.
    /// 1. She is held in the frame of H1: the frame camera, then two debug views (three-quarter and side) that show the straps round
    ///    her body and her back on the backboard. The pull is open at once (no tableau, round 752).
    /// 2. The pull: 12 presses of the Interact key as a player does (never FreeAll), the frame alarm, the quiet cell (no voice).
    /// 3. The guard post H3: she stands in it, the two guards die, and Stevens speaks as an audio log while the pad walks her about.
    /// tools/unity.sh play Act1 Main_Menu wake 600 -> shots/wake_NN_moment.png and playthrough.json with the times.
    /// </summary>
    [DefaultExecutionOrder(-1000)] // the pad commits before her controller reads it
    public sealed class WakePlaythrough : MonoBehaviour
    {
        private sealed class Step { public string name; public bool ok; public float t; public string detail; }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private int shotIndex;
        private bool finished;
        private VirtualPad pad;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "wake", StringComparison.OrdinalIgnoreCase);

        /// <summary>The debug views of the frame (round 752): three-quarter from her front left, and her side (the backboard behind her).</summary>
        public static readonly (string name, Vector3 at, Vector3 look, float fov)[] FrameViews =
        {
            ("held_three_quarter", new Vector3(27.75f, 1.45f, 34.25f), new Vector3(29.15f, 1.0f, 35.5f), 44f),
            ("held_side", new Vector3(29.2f, 1.05f, 33.3f), new Vector3(29.2f, 0.95f, 35.5f), 58f),
            ("held_close", new Vector3(28.05f, 1.2f, 35.05f), new Vector3(29.1f, 1.0f, 35.5f), 50f),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<WakePlaythrough>() != null) return;
            var go = new GameObject("[WakePlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<WakePlaythrough>();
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
            while (!finished && Time.unscaledTime - startTime < BotArgs.TimeoutSeconds) yield return null;
            if (!finished) { Record("timeout", false, "the bot ran out of time"); Finish(); }
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            GameManager.Instance.LoadLevel("Act1");
            yield return Until(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 240f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            UprightRestraint frame = FindFirstObjectByType<UprightRestraint>();
            // The opening (the title card and the black): skipped, as a player can.
            yield return Until(() => CutscenePlayer.IsPlaying || (frame != null && frame.Holding), 20f);
            if (CutscenePlayer.IsPlaying) { yield return new WaitForSecondsRealtime(0.5f); CutscenePlayer.Skip(); }
            yield return Until(() => frame != null && frame.Holding, 20f);
            float heldAt = Time.unscaledTime;
            Record("held", frame != null && frame.Holding, "the frame holds her");
            // Round 752: no tableau, so the pull is open at once (an old scene opens it after the tableau: the wait shows it).
            yield return Until(() => frame.Ready, 90f);
            Interactor hand = lucy.GetComponent<Interactor>();
            Record("pull_open", frame.Ready && Time.unscaledTime - heldAt < 1.5f,
                $"{Time.unscaledTime - heldAt:0.0} s after the hold, camera {FixedCameraDirector.Instance?.CurrentName}, focus {(hand.FindFocus() != null ? hand.FindFocus().name : "none")}, figures of a tableau {GameObject.Find("Tableau_Nurse") != null}");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("held_frame_camera");
            yield return Views(FrameViews);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("prompt");

            // The pull: 12 presses as a player taps.
            for (int i = 0; i < UprightRestraint.PressesNeeded && !frame.Broken; i++)
            {
                frame.Confirm(hand);
                yield return new WaitForSecondsRealtime(0.16f);
                if (i == 5) yield return Shot("pull_one_strap_gone");
            }
            float freeAt = Time.unscaledTime;
            Record("free", StoryFlags.Has("hold_free") && !StoryFlags.Has(UprightRestraint.ForcedFlag), $"freed by the presses, straps showing {frame.straps.Count(s => s != null && s.activeInHierarchy)}");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("frame_alarm");
            // The cell is quiet: no line of his for 6 s.
            bool quiet = true;
            float until = Time.unscaledTime + 6f;
            while (Time.unscaledTime < until) { quiet &= !SubtitleService.Lines.Any(l => l.Speaker == "STEVENS"); yield return null; }
            Record("quiet_cell", quiet && !tank.MovementLocked, $"no STEVENS line in 6 s after the break {quiet}, her feet free {!tank.MovementLocked}");

            // H3: the guard post, the two guards dead, Stevens over play.
            tank.Teleport(new Vector3(13.8f, 0f, 35.5f), 270f);
            yield return new WaitForSecondsRealtime(1.2f);
            Health[] guards = FindObjectsByType<Health>(FindObjectsSortMode.None).Where(h => h.name.StartsWith("Guard_H3")).ToArray();
            Record("in_h3", GlorifiedBody.Rooms.RoomTracker.CurrentId == "H3" && guards.Length == 2, $"room {GlorifiedBody.Rooms.RoomTracker.CurrentId}, guards {guards.Length}");
            yield return Shot("h3_guards_alive");
            guards[0].TakeDamage(9999f);
            yield return new WaitForSecondsRealtime(2.5f);
            bool earlyLine = SubtitleService.Lines.Any(l => l.Speaker == "STEVENS");
            Record("one_guard_dead_no_speech", !earlyLine, "no line of his while one guard lives");
            guards[1].TakeDamage(9999f);
            float deadAt = Time.unscaledTime;
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var heard = new List<string>();
            float first = -1f;
            bool lockedEver = false;
            Vector3 from = lucy.transform.position;
            float walked = 0f;
            Vector3 last = from;
            until = Time.unscaledTime + 90f;
            // She walks a small circle in the post (tank controls: forward and turn left held), so the shots show her moving while he speaks.
            pad.SetHeld(InputManager.GameAction.Forward, true);
            pad.SetHeld(InputManager.GameAction.TurnLeft, true);
            int overlap = 0;
            string overlapText = "";
            while (!StoryFlags.Has("demo_h3_stevens") && Time.unscaledTime < until)
            {
                lockedEver |= tank.MovementLocked;
                if (SubtitleService.Lines.Any(l => l.Speaker == "STEVENS" && l.Until > Time.time) && SubtitleService.Lines.Any(l => l.Speaker != "STEVENS" && l.Until > Time.time))
                {
                    overlap++;
                    overlapText = string.Join(" | ", SubtitleService.Lines.Select(SubtitleService.Format));
                }
                walked += Vector3.Distance(last, lucy.transform.position);
                last = lucy.transform.position;
                foreach (SubtitleService.Line l in SubtitleService.Lines.Where(l => l.Speaker == "STEVENS").ToList())
                {
                    if (heard.Contains(l.Text)) continue;
                    heard.Add(l.Text);
                    if (first < 0f) first = Time.unscaledTime - deadAt;
                    yield return new WaitForSecondsRealtime(0.9f);
                    yield return Shot($"h3_stevens_{heard.Count}_walking");
                }
                yield return null;
            }
            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            pad = null;
            var items = lucy.GetComponent<ItemInventory>();
            Record("stevens_in_h3", heard.Count == 4 && first >= 0.5f, $"first line {first:0.0} s after the second guard died, {heard.Count} lines");
            Record("no_line_over_his", overlap == 0, $"frames with another subtitle over his line {overlap}{(overlap > 0 ? " (" + overlapText + ")" : "")}");
            Record("she_moves_while_he_speaks", !lockedEver && walked > 2f, $"her feet locked at any time {lockedEver}, she walked {walked:0.0} m during the speech");
            Record("note_after_speech", items != null && items.Has("stevens_note"), $"Stevens' note in the inventory {items != null && items.Has("stevens_note")}, toast '{SaveSystem.LastToast}'");
            Finish();
        }

        /// <summary>Shots from debug views: a camera made here, held by the director's override, then the zones again.</summary>
        private IEnumerator Views((string name, Vector3 at, Vector3 look, float fov)[] views)
        {
            if (FixedCameraDirector.Instance == null) yield break;
            var go = new GameObject("Cam_WakeBot_view");
            FixedCamera view = go.AddComponent<FixedCamera>();
            view.cameraName = "Cam_WakeBot_view";
            FixedCamera here = FixedCameraDirector.Instance.Current;
            view.sees = here != null ? here.sees : new string[0];
            foreach ((string name, Vector3 at, Vector3 look, float fov) in views)
            {
                go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
                view.fieldOfView = fov;
                FixedCameraDirector.Instance.Override(view);
                for (int i = 0; i < 3; i++) yield return null;
                yield return Shot(name);
            }
            FixedCameraDirector.Instance.Override(null);
            Destroy(go);
            yield return null;
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = Time.unscaledTime;
            while (!condition() && Time.unscaledTime - t0 < seconds) yield return null;
        }

        private void Record(string name, bool ok, string detail)
        {
            steps.Add(new Step { name = name, ok = ok, t = Time.unscaledTime - startTime, detail = detail });
            Debug.Log($"[WakeBot] {name}: {(ok ? "ok" : "FAIL")} ({detail})");
        }

        /// <summary>The frame through the main camera with every screen-space canvas over it (the prompt, the subtitles).</summary>
        private IEnumerator Shot(string moment)
        {
            shotIndex++;
            Debug.Log($"[WakeBot] shot {shotIndex} {moment}: camera {FixedCameraDirector.Instance?.CurrentName}, her room {GlorifiedBody.Rooms.RoomTracker.CurrentId}");
            yield return null; // not WaitForEndOfFrame: it never comes in a batch run
            Camera cam = Camera.main;
            if (cam == null || string.IsNullOrEmpty(BotArgs.RunDir)) yield break;
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.enabled && c.gameObject.activeInHierarchy && c.renderMode == RenderMode.ScreenSpaceOverlay).OrderBy(c => c.sortingOrder).ToArray();
            var old = canvases.Select(c => (c.renderMode, c.worldCamera, c.planeDistance)).ToList();
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = cam.nearClipPlane + 0.05f + 0.001f * (canvases.Length - i);
            }
            Canvas.ForceUpdateCanvases();
            try
            {
                Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
                ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"wake_{shotIndex:00}_{moment}.png"), useTargetTexture: true);
            }
            finally
            {
                for (int i = 0; i < canvases.Length; i++)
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
            if (pad != null) { pad.ReleaseAll(); GameInput.ClearBotSource(pad); pad = null; }
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"wake\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDirOrData;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            Debug.Log($"[WakeBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("wake_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
