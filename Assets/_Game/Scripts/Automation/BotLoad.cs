using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The wait of a bot for the end of a level load (2026-12-13, as AiPlaythrough since 71c22673). The loading screen holds the game
    /// time at 0 until its last step (LoadingScreen.Busy), so a wait for the scene name alone, or a fixed wait after the switch, counts
    /// load time as play time. WaitForLevel waits until the active scene is the one asked and LoadingScreen.Busy is false, in real
    /// time, with a cap. At the cap the step records a clear failure (the scene, the busy flag, the loading step). The bot keeps its
    /// own waits after the load.
    /// </summary>
    public static class BotLoad
    {
        /// <summary>The longest load a bot waits for, in seconds of real time.</summary>
        public const float Cap = 120f;

        /// <summary>The last wait: true when the load ended before the cap.</summary>
        public static bool Ended { get; private set; }
        /// <summary>The last wait: its length in seconds of real time.</summary>
        public static float Seconds { get; private set; }
        /// <summary>The last wait: the load time, or what stood at the cap.</summary>
        public static string Detail { get; private set; } = "";

        /// <summary>The level is loaded: the active scene is sceneName and the loading screen is done.</summary>
        public static bool Loaded(string sceneName) => !LoadingScreen.Busy && SceneManager.GetActiveScene().name == sceneName;

        /// <summary>
        /// Waits until the active scene is sceneName and LoadingScreen.Busy is false, or capSeconds of real time. Calls
        /// record(step, ok, detail) once at the end when record is given. Ended, Seconds and Detail keep the result.
        /// </summary>
        public static IEnumerator WaitForLevel(string sceneName, Action<string, bool, string> record = null, string step = "load_end", float capSeconds = Cap)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!Loaded(sceneName) && Time.realtimeSinceStartup - t0 < capSeconds) yield return null;
            Seconds = Time.realtimeSinceStartup - t0;
            Ended = Loaded(sceneName);
            Detail = Ended
                ? $"{sceneName}: load {Seconds:0.0} s"
                : $"the load of {sceneName} did not end in {capSeconds:0} s: scene={SceneManager.GetActiveScene().name} busy={LoadingScreen.Busy} step={LoadingScreen.Step}";
            if (!Ended) Debug.LogWarning($"[BotLoad] {Detail}");
            record?.Invoke(step, Ended, Detail);
        }
    }
}
