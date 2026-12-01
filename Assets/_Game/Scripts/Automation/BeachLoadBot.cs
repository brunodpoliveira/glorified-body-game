using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Player;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The "beachload" bot (round 558: the practice beach hides the whole load). Run: tools/unity.sh play Main_Menu Main_Menu beachload 900.
    /// It presses ACT 1: DINING HALL, plays on the beach (she walks in a circle, a Blast at a dummy every 3 s), and times each frame by
    /// the step of the load (LoadingScreen.Step): behind the first screen, on the beach, in the black of the switch, then 15 s of play
    /// in G18 (she cannot die there). The switch comes by itself (round 558: no key).
    /// Writes playthrough.json with the worst frame and the p95 of each step.
    /// </summary>
    public sealed class BeachLoadBot : MonoBehaviour
    {
        public static bool Wanted => OverlayShot.Enabled && string.Equals(BotArgs.Bot, "beachload", System.StringComparison.OrdinalIgnoreCase);

        private const float PlaySeconds = 15f, LoadCap = 420f;
        private readonly Dictionary<string, List<float>> frames = new Dictionary<string, List<float>>();
        private readonly List<string> order = new List<string>();
        private System.Action start;
        private bool timing;
        private string forced;
        private VirtualPad pad;
        private string last;
        private readonly List<string> freezes = new List<string>();
        private bool shotScreen, shotSwitch;

        private void Shot(string name)
        {
            GameObject screen = GameObject.Find("[LoadingScreen]");
            Canvas canvas = screen != null ? screen.GetComponent<Canvas>() : null;
            if (canvas != null) StartCoroutine(OverlayShot.Capture(canvas, name, 0f));
        }

        public static void Begin(System.Action press)
        {
            var go = new GameObject("[BeachLoadBot]");
            DontDestroyOnLoad(go);
            var bot = go.AddComponent<BeachLoadBot>();
            bot.start = press;
            bot.StartCoroutine(bot.Run());
        }

        private string Phase()
        {
            if (forced != null) return forced;
            string scene = SceneManager.GetActiveScene().name;
            if (LoadingScreen.Practicing) return (LoadingScreen.Covered ? "screen " : "beach ") + LoadingScreen.Step;
            if (LoadingScreen.Busy) return "screen " + LoadingScreen.Step; // the first screen, and the black of the switch
            if (scene == PracticeBeach.SceneName) return "beach";
            if (scene == "Main_Menu") return "menu";
            return GameManager.Instance != null && GameManager.Instance.IsPlaying ? "play" : "level " + (GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "");
        }

        private void Update()
        {
            pad?.Commit();
            if (!timing) { last = null; return; }
            // A frame counts for the step that was on at its start (the work of a step makes the frame after its label long).
            string p = last ?? Phase();
            last = Phase();
            if (!frames.TryGetValue(p, out List<float> list)) { frames[p] = list = new List<float>(); order.Add(p); }
            float ms = Time.unscaledDeltaTime * 1000f;
            list.Add(ms);
            if (ms > 500f) freezes.Add($"{p}: {ms:0} ms");
            // The stills for Bruno: the first screen, then the black of the switch (the beach and G18 are shot in Run).
            if (!shotScreen && p == (LoadingScreen.HeavyBeforeBeach ? "screen THE LEVEL" : "screen THE BEACH")
                && SceneManager.GetActiveScene().name == PracticeBeach.SceneName) { shotScreen = true; Shot("1_first_screen.png"); }
            if (!shotSwitch && p == "screen THE SWITCH" && LoadingScreen.Covered) { shotSwitch = true; Shot("3_switch_black.png"); }
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            timing = true;
            float t0 = Time.realtimeSinceStartup;
            start?.Invoke();
            yield return null;
            // The beach.
            while (SceneManager.GetActiveScene().name != PracticeBeach.SceneName && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            float beachAt = Time.realtimeSinceStartup - t0;
            bool beach = SceneManager.GetActiveScene().name == PracticeBeach.SceneName;
            // She plays: a slow circle, a Blast at a dummy every 3 s.
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            pad.SetHeld(InputManager.GameAction.Forward, true);
            pad.SetHeld(InputManager.GameAction.TurnLeft, true);
            float nextBlast = 0f, beachShown = 0f;
            bool shot = false;
            int blasts = 0;
            while (Time.realtimeSinceStartup - t0 < LoadCap)
            {
                string scene = SceneManager.GetActiveScene().name;
                if (scene != PracticeBeach.SceneName && scene != "Main_Menu") break;
                // A shot of the beach with its corner line, once she has played a second.
                if (!shot && LoadingScreen.Practicing && Time.realtimeSinceStartup - beachShown > 1f)
                {
                    shot = true;
                    GameObject line = GameObject.Find("[PracticeLine]");
                    if (line != null) StartCoroutine(OverlayShot.Capture(line.GetComponent<Canvas>(), "2_beach_loading.png", 0f));
                }
                if (beachShown == 0f && LoadingScreen.Practicing) beachShown = Time.realtimeSinceStartup;
                if (scene == PracticeBeach.SceneName && Time.realtimeSinceStartup > nextBlast)
                {
                    nextBlast = Time.realtimeSinceStartup + 3f;
                    GameObject lucy = GameObject.FindGameObjectWithTag("Player");
                    PsychicPowers powers = lucy != null ? lucy.GetComponent<PsychicPowers>() : null;
                    Health dummy = FindObjectsByType<Health>(FindObjectsSortMode.None).FirstOrDefault(h => h.name.StartsWith("Dummy_") && !h.IsDead);
                    if (powers != null && dummy != null && GameManager.Instance != null && GameManager.Instance.IsPlaying)
                    {
                        powers.Select(PowerKind.Blast);
                        powers.FireAt(powers.Selected, 1f, dummy.GetComponent<LockOnTargetable>());
                        blasts++;
                    }
                }
                yield return null;
            }
            pad.ReleaseAll();
            // Play: the level runs, the dev start puts her in G18.
            while (!(GameManager.Instance != null && GameManager.Instance.IsPlaying && !LoadingScreen.Busy && SceneManager.GetActiveScene().name == MainMenuUI.Act1Scene)
                   && Time.realtimeSinceStartup - t0 < LoadCap) yield return null;
            float playAt = Time.realtimeSinceStartup - t0;
            float switchMs = LoadingScreen.LastSwitchMs;
            GameInput.ClearBotSource(pad);
            pad = null;
            // She stands in G18's fight for the timing: nothing kills her (the run failed on a game over in the first try).
            GameObject she = GameObject.FindGameObjectWithTag("Player");
            Health hp = she != null ? she.GetComponentInChildren<Health>() : null;
            if (hp != null) hp.SetInvulnerable(true);
            float p0 = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(2f);
            if (Camera.main != null) ShotRenderer.Render(Camera.main, System.IO.Path.Combine(BotArgs.RunDir, "shots", "4_g18_after_switch.png"));
            while (Time.realtimeSinceStartup - p0 < PlaySeconds) yield return null;
            timing = false;

            bool inAct1 = SceneManager.GetActiveScene().name == MainMenuUI.Act1Scene;
            bool playing = GameManager.Instance != null && GameManager.Instance.IsPlaying;
            GameObject her = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Rooms.Room g18 = GlorifiedBody.Rooms.Room.Of("G18");
            bool inG18 = her != null && g18 != null && GlorifiedBody.Rooms.Room.At(her.transform.position) == g18;
            var inv = CultureInfo.InvariantCulture;
            string Stats(string p)
            {
                List<float> list = frames[p];
                var sorted = list.OrderBy(x => x).ToList();
                float p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)];
                return string.Format(inv, "\"{0}\": {{\"frames\": {1}, \"seconds\": {2:0.00}, \"max_ms\": {3:0}, \"p95_ms\": {4:0}, \"over_50ms\": {5}, \"over_100ms\": {6}}}",
                    p, list.Count, list.Sum() / 1000f, sorted[sorted.Count - 1], p95, list.Count(x => x > 50f), list.Count(x => x > 100f));
            }
            // All the beach frames together (the player's view of the load).
            List<float> all = order.Where(p => p.StartsWith("beach")).SelectMany(p => frames[p]).OrderBy(x => x).ToList();
            string beachAll = all.Count == 0 ? "null" : string.Format(inv, "{{\"frames\": {0}, \"seconds\": {1:0.00}, \"max_ms\": {2:0}, \"p95_ms\": {3:0}, \"over_50ms\": {4}, \"over_100ms\": {5}}}",
                all.Count, all.Sum() / 1000f, all[all.Count - 1], all[Mathf.Clamp(Mathf.CeilToInt(all.Count * 0.95f) - 1, 0, all.Count - 1)], all.Count(x => x > 50f), all.Count(x => x > 100f));
            string Step(string name, bool ok, string detail) => $"{{\"name\": \"{name}\", \"ok\": {(ok ? "true" : "false")}, \"detail\": \"{detail}\"}}";
            bool pass = beach && inAct1 && playing && inG18;
            string json = "{\n  \"bot\": \"beachload\",\n  \"pass\": " + (pass ? "true" : "false")
                + ",\n  \"beach_at_s\": " + beachAt.ToString("0.0", inv) + ", \"play_at_s\": " + playAt.ToString("0.0", inv) + ", \"blasts\": " + blasts + ", \"switch_black_ms\": " + switchMs.ToString("0", inv)
                + ",\n  \"heavy_before_beach\": " + (LoadingScreen.HeavyBeforeBeach ? "true" : "false")
                + ",\n  \"freezes_over_500ms\": [" + string.Join(", ", freezes.Select(f => "\"" + f + "\"")) + "]"
                + ",\n  \"beach_all\": " + beachAll
                + ",\n  \"phases\": {\n    " + string.Join(",\n    ", order.Select(Stats)) + "\n  },\n  \"steps\": [\n    "
                + Step("beach", beach, "") + ",\n    "
                + Step("in_act1", inAct1, SceneManager.GetActiveScene().name) + ",\n    "
                + Step("playing", playing, GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "no manager") + ",\n    "
                + Step("in_g18", inG18, her != null ? her.transform.position.ToString() : "no Lucy") + "\n  ]\n}\n";
            System.IO.File.WriteAllText(System.IO.Path.Combine(BotArgs.RunDir, "playthrough.json"), json);
            Debug.Log("[BeachLoadBot] " + json.Replace("\n", " "));
            Debug.Log("[BeachLoadBot] finished");
        }

        private void OnDestroy()
        {
            if (pad != null) GameInput.ClearBotSource(pad);
        }
    }
}
