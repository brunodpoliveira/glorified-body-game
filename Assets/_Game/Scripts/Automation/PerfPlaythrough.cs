using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Rooms;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The frame cost of the real level (Bruno, 2026-11-25: "framerate is awful, it is very choppy, even without any enemies"). In the
    /// walk mode it puts her in a list of rooms and measures the mean frame, the draw calls and the shadow casters of the presets High and Medium.
    /// Batch: tools/unity.sh play Act1 Main_Menu perf 900. Writes perf.tsv in the run folder.
    /// </summary>
    public sealed class PerfPlaythrough : MonoBehaviour
    {
        private static readonly string[] Rooms = { "H1", "H4", "H6", "H9", "W2", "W4", "W7", "W9", "W15", "W16", "G2", "G3", "G4", "G5", "G9", "G9b", "G13b", "G16", "G18", "G19", "U1" };
        private readonly StringBuilder rows = new StringBuilder("room\tcase\tmean_ms\tp95_ms\tfps\tmain_ms\trender_ms\trender_cpu_ms\tdraws\tsetpass\ttris\tshadow_casters\tlights_on\tspots_shadow\n");

        private static bool Requested => string.Equals(BotArgs.Bot, "perf", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!Requested || FindFirstObjectByType<PerfPlaythrough>() != null) return;
            var go = new GameObject("[PerfPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfPlaythrough>();
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            GlorifiedBody.Story.Act1WalkMode.Requested = true;
            string scene = !string.IsNullOrEmpty(BotArgs.Level) ? BotArgs.Level : "Act1";
            GameManager.Instance.LoadLevel(scene);
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != scene || !GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 120f) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            player.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Debug.Log($"[Perf] {SystemInfo.graphicsDeviceType} lights {lights.Length}, spots with shadows {lights.Count(l => l.shadows != LightShadows.None)}, preset {GlorifiedBody.Rendering.GraphicsOptions.Preset}, renderers {FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length}, rigidbodies {FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length}");
            foreach (string id in Rooms)
            {
                Room room = Room.Of(id);
                if (room == null) { Debug.LogWarning("[Perf] no room " + id); continue; }
                if (!UnityEngine.AI.NavMesh.SamplePosition(room.Centre, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = hit.position + Vector3.up * 0.05f;
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(1.5f);
                foreach (GlorifiedBody.Rendering.GraphicsPreset preset in new[] { GlorifiedBody.Rendering.GraphicsPreset.High, GlorifiedBody.Rendering.GraphicsPreset.Medium })
                {
                    GlorifiedBody.Rendering.GraphicsOptions.SetPreset(preset);
                    yield return Measure(id, preset.ToString());
                }
                GlorifiedBody.Rendering.GraphicsOptions.SetPreset(GlorifiedBody.Rendering.GraphicsPreset.High);
            }
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "perf.tsv"), rows.ToString());
            Debug.Log("[Perf] done");
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "playthrough.json"), "{\"bot\": \"perf\", \"pass\": true, \"steps\": []}\n");
        }

        /// <summary>The light belongs to the room (its root).</summary>
        private static bool Owner(Light l, string id)
        {
            Room r = l.GetComponentInParent<Room>(true);
            return r == null || r.id == id;
        }

        private IEnumerator Measure(string room, string what)
        {
            for (int i = 0; i < 12; i++) yield return null;
            using ProfilerRecorder main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 200);
            using ProfilerRecorder render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 200);
            using ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using ProfilerRecorder setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using ProfilerRecorder tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using ProfilerRecorder casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            var times = new List<float>();
            double gpu = 0; int gpuN = 0;
            // A batch run draws no game view: the main camera draws here, at 1080p, and a one-pixel read waits for the GPU.
            Camera cam = Camera.main;
            if (cam != null)
            {
                var rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.DefaultHDR);
                var one = new Texture2D(1, 1, TextureFormat.RGBAFloat, false);
                for (int i = 0; i < 34; i++)
                {
                    yield return null;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    cam.targetTexture = rt;
                    cam.Render();
                    double cpu = watch.Elapsed.TotalMilliseconds;
                    RenderTexture.active = rt;
                    one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    double all = watch.Elapsed.TotalMilliseconds;
                    if (i < 4) continue; // the first frames settle
                    times.Add((float)all);
                    gpu += cpu; gpuN++; // the column render_cpu_ms: the CPU part of the render (culling and submit); mean_ms: with the wait for the GPU
                }
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(one);
            }
            else
            {
                float until = Time.realtimeSinceStartup + 1.2f;
                while (Time.realtimeSinceStartup < until || times.Count < 20) { yield return null; times.Add(Time.unscaledDeltaTime * 1000f); }
            }
            times.Sort();
            float mean = times.Average();
            Light[] on = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled).ToArray();
            string row = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}\t{1}\t{2:0.0}\t{3:0.0}\t{4:0}\t{5:0.0}\t{6:0.0}\t{7:0.0}\t{8}\t{9}\t{10}\t{11}\t{12}\t{13}",
                room, what, mean, times[(int)(times.Count * 0.95f)], 1000f / mean, Mean(main), Mean(render), gpuN > 0 ? gpu / gpuN : 0, draws.LastValue, setpass.LastValue, tris.LastValue, casters.LastValue, on.Length, on.Count(l => l.shadows != LightShadows.None));
            rows.AppendLine(row);
            Debug.Log("[Perf] " + row.Replace('\t', ' '));
        }

        private static double Mean(ProfilerRecorder r)
        {
            if (!r.Valid || r.Count == 0) return 0;
            double sum = 0;
            for (int i = 0; i < r.Count; i++) sum += r.GetSample(i).Value;
            return sum / r.Count * 1e-6;
        }
    }
}
