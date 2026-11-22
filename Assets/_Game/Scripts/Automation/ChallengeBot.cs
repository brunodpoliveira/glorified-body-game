using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GlorifiedBody.Boss;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The bot of the challenge mode (round 378): the stills of the new screens and of a run. On the main menu: the row with
    /// CHALLENGE, then the map, the outfit and the loadout screens (the guard). START: Act1 in the mode. In the run: the start (the
    /// clock waits), a few steps (the clock runs), the pause menu (RETRY, QUIT), then the last enemy down (she cannot die: a bot
    /// run, the waves called at once) and the result screen. Shots in runs/&lt;id&gt;/shots/challenge_*.png, the checks in
    /// playthrough.json. Batch: tools/unity.sh play Act1 Main_Menu challenge 900
    /// </summary>
    public sealed class ChallengeBot : MonoBehaviour
    {
        public static bool IsRequested => string.Equals(BotArgs.Bot, "challenge", StringComparison.OrdinalIgnoreCase);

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<ChallengeBot>() != null) return;
            var go = new GameObject("[ChallengeBot]");
            DontDestroyOnLoad(go);
            go.AddComponent<ChallengeBot>();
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
                Record("timeout", false, $"the bot did not finish in {limit:0} s");
                Finish();
            }
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[ChallengeBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }

        private static Canvas CanvasNamed(string name)
        {
            GameObject g = GameObject.Find(name);
            return g != null ? g.GetComponent<Canvas>() : null;
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDirOrData, "shots"));
            yield return Until(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 30f);
            yield return new WaitForSecondsRealtime(1.5f);
            MainMenuUI menu = FindFirstObjectByType<MainMenuUI>();
            if (menu == null) { Record("main_menu", false, "no MainMenuUI"); Finish(); yield break; }

            // The main row, CHALLENGE selected.
            Button entry = FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.GetComponentsInChildren<Text>(true).Any(t => t.text == "CHALLENGE"));
            Record("menu_entry", entry != null, entry != null ? entry.name : "no CHALLENGE symbol");
            if (entry != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(entry.gameObject);
            yield return OverlayShot.Capture(CanvasNamed("MainMenuCanvas"), "challenge_0_main_menu.png", 0.5f);

            menu.OpenChallenge();
            ChallengeMenuUI screens = menu.ChallengeMenu;
            yield return null;
            Record("map_screen", screens != null && screens.IsVisible && screens.Current == ChallengeMenuUI.Step.Map);
            yield return OverlayShot.Capture(screens.Canvas, "challenge_1_map.png", 0.5f);
            screens.PickMap(ChallengeMode.MapId);
            yield return null;
            Record("outfit_screen", screens.Current == ChallengeMenuUI.Step.Outfit);
            yield return OverlayShot.Capture(screens.Canvas, "challenge_2_outfit.png", 0.5f);
            screens.PickOutfit("guard");
            yield return null;
            Record("loadout_screen", screens.Current == ChallengeMenuUI.Step.Loadout && screens.Slots == 8 && screens.Setup.Total == 8,
                $"slots {screens.Slots}, loadout {screens.Setup.Words()}");
            yield return OverlayShot.Capture(screens.Canvas, "challenge_3_loadout.png", 0.5f);

            screens.StartRun();
            yield return Until(() => SceneManager.GetActiveScene().name == ChallengeMode.Scene && GameManager.Instance.IsPlaying && ChallengeRun.Instance != null && ChallengeRun.Instance.Ready, 120f);
            ChallengeRun run = ChallengeRun.Instance;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (run == null || lucy == null) { Record("run_loads", false, $"scene {SceneManager.GetActiveScene().name}"); Finish(); yield break; }
            Record("run_loads", ChallengeMode.Active && run.Setup.outfit == "guard", $"doors {ChallengeMode.Doors}, scripts off {ChallengeMode.Scripts}, map rooms {ChallengeMode.MapRooms.Count}");
            Health health = lucy.GetComponentInChildren<Health>();
            health.SetInvulnerable(true); // a bot run: the stills, not a fight
            yield return new WaitForSecondsRealtime(1.5f);
            Record("clock_waits", !run.Started && run.Seconds == 0f, "seconds " + run.Seconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            yield return OverlayShot.Capture(run.HudCanvas, "challenge_4_run_start.png", 0.2f);

            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[ChallengePad]").AddComponent<PadDriver>();
            driver.Pad = pad;
            pad.SetHeld(InputManager.GameAction.Forward, true); // the W key
            yield return Until(() => run.Started, 4f);
            yield return new WaitForSeconds(1.2f);
            pad.ReleaseAll();
            Record("clock_runs", run.Started && run.Seconds > 0.5f, "seconds " + run.Seconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            yield return OverlayShot.Capture(run.HudCanvas, "challenge_5_clock_running.png", 0.3f);
            GameInput.ClearBotSource(pad);
            Destroy(driver.gameObject);

            GameManager.Instance.Pause();
            yield return new WaitForSecondsRealtime(0.4f);
            Canvas pause = CanvasNamed("PauseMenuUICanvas");
            bool retryQuit = pause != null && pause.GetComponentsInChildren<Text>().Any(t => t.text == "RETRY") && pause.GetComponentsInChildren<Text>().Any(t => t.text == "QUIT");
            Record("pause_retry_quit", retryQuit);
            if (pause != null) yield return OverlayShot.Capture(pause, "challenge_6_pause.png", 0.2f);
            GameManager.Instance.Resume();
            yield return new WaitForSeconds(0.5f);

            // The end: the waves at once, every enemy down, until the run ends.
            for (int i = 0; i < ChallengeRun.WaveCount; i++)
            {
                int before = run.WavesCalled;
                run.CallWave();
                yield return Until(() => run.WavesCalled > before, 5f);
            }
            float t0 = Time.realtimeSinceStartup;
            while (!run.Finished && Time.realtimeSinceStartup - t0 < 60f)
            {
                foreach (DummyShooter gun in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None))
                {
                    Health h = gun.GetComponent<Health>();
                    if (h != null && !h.IsDead) h.Kill();
                }
                foreach (BrainNode node in FindObjectsByType<BrainNode>(FindObjectsSortMode.None)) if (!node.IsDead) node.Health.Kill();
                yield return new WaitForSeconds(0.3f);
            }
            Record("run_clears", run.Finished && run.Cleared, $"time {GlorifiedBody.Saving.ChallengeRecords.Clock(run.Seconds)}, kills {run.Kills}/{run.Enemies}, waves {run.WavesCalled}");
            yield return Until(() => GameManager.Instance.IsLevelComplete, 10f);
            ChallengeResultUI result = FindFirstObjectByType<ChallengeResultUI>();
            yield return Until(() => result != null && result.IsVisible, 5f);
            Record("result_screen", result != null && result.IsVisible, result != null ? $"grade {result.Value("GRADE")}, best {result.Value("BEST")}" : "");
            if (result != null && result.Canvas != null) yield return OverlayShot.Capture(result.Canvas, "challenge_7_result.png", 0.4f);
            Finish();
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new System.Text.StringBuilder();
            sb.Append("{\n  \"bot\": \"challenge\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
                sb.Append("    ").Append(JsonUtility.ToJson(steps[i])).Append(i < steps.Count - 1 ? ",\n" : "\n");
            sb.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "playthrough.json"), sb.ToString());
            Debug.Log($"[ChallengeBot] finished, pass={pass}");
        }
    }
}
