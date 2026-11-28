using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The "newgame" bot (round 532: the load behind the intro and the opening). Run: tools/unity.sh play Main_Menu Main_Menu newgame 300.
    /// It presses START, then times each frame by what is on the screen: the menu's intro, the title card, the movie while the level
    /// loads, the movie after the load, the loading screen. When the load is done it skips the rest of the opening, and it checks that
    /// the game plays in act 1 and that the H1 beat did not play the opening again. Writes playthrough.json.
    /// </summary>
    public sealed class NewGameBot : MonoBehaviour
    {
        public static bool Wanted => UI.OverlayShot.Enabled && string.Equals(BotArgs.Bot, "newgame", System.StringComparison.OrdinalIgnoreCase);

        private readonly Dictionary<string, List<float>> frames = new Dictionary<string, List<float>>();
        private System.Action start;
        private string phase = "menu";

        public static void Begin(System.Action pressStart)
        {
            var go = new GameObject("[NewGameBot]");
            DontDestroyOnLoad(go);
            var bot = go.AddComponent<NewGameBot>();
            bot.start = pressStart;
            bot.StartCoroutine(bot.Run());
        }

        private string Phase()
        {
            if (phase == "menu" || phase == "done") return phase;
            bool menuScene = SceneManager.GetActiveScene().name == "Main_Menu";
            if (CutscenePlayer.IsPlaying && !CutscenePlayer.SkippedNow)
            {
                if (CutscenePlayer.ShotIndex == 0) return LoadingScreen.Busy ? "title_card" : "title_card_after_load";
                if (CutscenePlayer.ShotIndex > 0) return LoadingScreen.Busy ? "movie_while_loading" : "movie_after_load";
            }
            if (menuScene) return "intro";
            return LoadingScreen.Busy ? "loading_screen" : "play";
        }

        private void Update()
        {
            string p = Phase();
            if (p == "menu" || p == "done") return;
            if (!frames.TryGetValue(p, out List<float> list)) frames[p] = list = new List<float>();
            list.Add(Time.unscaledDeltaTime * 1000f);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            phase = "running";
            float t0 = Time.realtimeSinceStartup;
            start?.Invoke();
            yield return null;
            // The load ends (the loading screen's work), with a time cap.
            while ((LoadingScreen.Busy || SceneManager.GetActiveScene().name == "Main_Menu") && Time.realtimeSinceStartup - t0 < 180f) yield return null;
            float loadSeconds = Time.realtimeSinceStartup - t0;
            bool openingAtLoadEnd = CutscenePlayer.IsPlaying;
            int shotAtLoadEnd = CutscenePlayer.ShotIndex;
            // Two more seconds of the movie after the load, then the skip.
            yield return new WaitForSecondsRealtime(2f);
            if (CutscenePlayer.IsPlaying) { CutscenePlayer.OpenMenu(); yield return null; CutscenePlayer.Skip(); }
            float t1 = Time.realtimeSinceStartup;
            while (!(GameManager.Instance != null && GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t1 < 30f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            phase = "done";

            bool inAct1 = SceneManager.GetActiveScene().name == UI.MainMenuUI.Act1Scene;
            bool playing = GameManager.Instance != null && GameManager.Instance.IsPlaying;
            bool once = CutscenePlayer.Played == 1;
            bool taken = string.IsNullOrEmpty(CutscenePlayer.OverLoadId);
            bool lucy = GameObject.FindGameObjectWithTag("Player") != null;
            var inv = CultureInfo.InvariantCulture;
            string Stats(string p)
            {
                if (!frames.TryGetValue(p, out List<float> list) || list.Count == 0) return $"\"{p}\": null";
                var sorted = list.OrderBy(x => x).ToList();
                float p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)];
                return string.Format(inv, "\"{0}\": {{\"frames\": {1}, \"seconds\": {2:0.00}, \"max_ms\": {3:0}, \"p95_ms\": {4:0}, \"over_50ms\": {5}, \"over_100ms\": {6}}}",
                    p, list.Count, list.Sum() / 1000f, sorted[sorted.Count - 1], p95, list.Count(x => x > 50f), list.Count(x => x > 100f));
            }
            string Step(string name, bool ok, string detail) => $"{{\"name\": \"{name}\", \"ok\": {(ok ? "true" : "false")}, \"detail\": \"{detail}\"}}";
            string[] phases = { "intro", "title_card", "title_card_after_load", "movie_while_loading", "movie_after_load", "loading_screen", "play" };
            string json = "{\n  \"bot\": \"newgame\",\n  \"pass\": " + (inAct1 && playing && once && taken && lucy ? "true" : "false")
                + ",\n  \"load_seconds\": " + loadSeconds.ToString("0.0", inv)
                + ",\n  \"opening_at_load_end\": " + (openingAtLoadEnd ? "true" : "false") + ", \"shot_at_load_end\": " + shotAtLoadEnd
                + ",\n  \"phases\": {\n    " + string.Join(",\n    ", phases.Select(Stats)) + "\n  },\n  \"steps\": [\n    "
                + Step("in_act1", inAct1, SceneManager.GetActiveScene().name) + ",\n    "
                + Step("playing", playing, GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "no manager") + ",\n    "
                + Step("opening_once", once, "played " + CutscenePlayer.Played) + ",\n    "
                + Step("beat_took_opening", taken, CutscenePlayer.OverLoadId ?? "") + ",\n    "
                + Step("lucy", lucy, "") + "\n  ]\n}\n";
            System.IO.File.WriteAllText(System.IO.Path.Combine(BotArgs.RunDir, "playthrough.json"), json);
            Debug.Log("[NewGameBot] " + json.Replace("\n", " "));
            Debug.Log("[NewGameBot] finished");
        }
    }
}
