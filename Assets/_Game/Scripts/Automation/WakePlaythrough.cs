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
    /// BotArgs.Bot == "wake" (rounds 647 and 648): the wake in the new order, shot frame by frame with the screen text over the picture:
    /// the tableau of the Theater through the clear walls (three frames), the pull prompt, the pull, the frame alarm, and Stevens' lines
    /// on the speaker. It presses the Interact key on the frame as a player does (12 presses), never FreeAll.
    /// tools/unity.sh play Act1 Main_Menu wake 600 -> shots/wake_NN_moment.png and playthrough.json with the times.
    /// </summary>
    public sealed class WakePlaythrough : MonoBehaviour
    {
        private sealed class Step { public string name; public bool ok; public float t; public string detail; }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private int shotIndex;
        private bool finished;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "wake", StringComparison.OrdinalIgnoreCase);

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
            UprightRestraint frame = FindFirstObjectByType<UprightRestraint>();
            // The opening (the title card and the black): skipped, as a player can.
            yield return Until(() => CutscenePlayer.IsPlaying || (frame != null && frame.Holding), 20f);
            if (CutscenePlayer.IsPlaying) { yield return new WaitForSecondsRealtime(0.5f); CutscenePlayer.Skip(); }
            yield return Until(() => frame != null && frame.Holding, 20f);
            Record("held", frame != null && frame.Holding, "the frame holds her");
            WakeTableau tableau = WakeTableau.Instance;
            yield return Until(() => tableau != null && tableau.Figure != null, 10f);
            float t0 = Time.unscaledTime;
            Record("tableau_starts", tableau != null && tableau.Figure != null, $"camera {FixedCameraDirector.Instance?.CurrentName}, pull open {frame.Ready}");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("tableau_door");
            yield return Until(() => tableau.Done.Contains("tray"), 30f);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("tableau_tray");
            // GB_WAKE_VIEWS (a look test): the same moment from other views, "x,y,z|x,y,z|fov;..." (the view goes back after).
            string views = Environment.GetEnvironmentVariable("GB_WAKE_VIEWS");
            if (!string.IsNullOrEmpty(views) && tableau.View != null)
            {
                Transform cam = tableau.View.transform;
                (Vector3 p, Quaternion r, float f) keep = (cam.position, cam.rotation, tableau.View.fieldOfView);
                int k = 0;
                foreach (string v in views.Split(';'))
                {
                    string[] parts = v.Split('|');
                    Vector3 at = V3(parts[0]), look = V3(parts[1]);
                    cam.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
                    tableau.View.fieldOfView = float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
                    FixedCameraDirector.Instance.Override(tableau.View);
                    for (int i = 0; i < 3; i++) yield return null;
                    yield return Shot($"view_{k++}");
                }
                cam.SetPositionAndRotation(keep.p, keep.r);
                tableau.View.fieldOfView = keep.f;
                FixedCameraDirector.Instance.Override(tableau.View);
            }
            yield return Until(() => tableau.Done.Contains("arm1"), 30f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("tableau_arms");
            yield return Until(() => tableau.Done.Contains("clipboard"), 30f);
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("tableau_clipboard");
            yield return Until(() => tableau.Done.Contains("clipboard_down"), 30f);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("tableau_back");
            yield return Until(() => StoryFlags.Has(tableau.doneFlag), 40f);
            Record("tableau_ends", StoryFlags.Has(tableau.doneFlag), $"{Time.unscaledTime - t0:0.0} s, acts {string.Join(",", tableau.Done)}");
            yield return new WaitForSecondsRealtime(0.8f);
            Interactor hand = lucy.GetComponent<Interactor>();
            Record("prompt", frame.Ready && hand.FindFocus() == frame, $"camera {FixedCameraDirector.Instance?.CurrentName}, focus {(hand.FindFocus() != null ? hand.FindFocus().name : "none")}");
            yield return Shot("prompt");
            // The pull: 12 presses as a player taps.
            for (int i = 0; i < UprightRestraint.PressesNeeded && !frame.Broken; i++)
            {
                frame.Confirm(hand);
                yield return new WaitForSecondsRealtime(0.16f);
                if (i == UprightRestraint.PressesNeeded / 2) yield return Shot("pull");
            }
            float freeAt = Time.unscaledTime;
            Record("free", StoryFlags.Has("hold_free") && !StoryFlags.Has(UprightRestraint.ForcedFlag), "freed by the presses");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("frame_alarm");
            var heard = new List<string>();
            float first = -1f;
            float until = Time.unscaledTime + 60f;
            while (!StoryFlags.Has("demo_h1_stevens") && Time.unscaledTime < until)
            {
                foreach (SubtitleService.Line l in SubtitleService.Lines.Where(l => l.Speaker == "STEVENS"))
                {
                    if (heard.Contains(l.Text)) continue;
                    heard.Add(l.Text);
                    if (first < 0f) first = Time.unscaledTime - freeAt;
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot($"stevens_{heard.Count}");
                }
                yield return null;
            }
            Record("stevens", heard.Count == 4 && first >= 1.5f, $"first line {first:0.0} s after the break, {heard.Count} lines");
            Finish();
        }

        private static Vector3 V3(string t)
        {
            float[] f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            return new Vector3(f[0], f[1], f[2]);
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
