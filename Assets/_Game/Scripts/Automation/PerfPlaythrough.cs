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
    /// Round 449, the cameras: GB_PERF_ROOMS=G5 puts her in each room of the list and measures each of its fixed cameras on HIGH, with the
    /// baked camera sight (CameraSight) off and on, and saves both frames (sight/&lt;camera&gt;_off.png, _on.png) for the check of the picture.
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
            string camRooms = System.Environment.GetEnvironmentVariable("GB_PERF_ROOMS");
            if (!string.IsNullOrEmpty(camRooms))
            {
                yield return Cameras(player, camRooms.Split(','));
                File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "perf.tsv"), rows.ToString());
                Debug.Log("[Perf] done");
                File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "playthrough.json"), "{\"bot\": \"perf\", \"pass\": true, \"steps\": []}\n");
                if (!Application.isEditor) Application.Quit(); // the player run ends with the bot (the editor run ends in PlaythroughRunner)
                yield break;
            }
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

        /// <summary>Each fixed camera of the rooms, the sight off and on (round 449).</summary>
        private IEnumerator Cameras(GameObject player, string[] ids)
        {
            GlorifiedBody.Rendering.GraphicsOptions.SetPreset(GlorifiedBody.Rendering.GraphicsPreset.High);
            Memory("start");
            // GB_PERF_TEXMIP=n: the textures n mip levels lower (the video memory test: the 2 GB card is 96 % full while it measures).
            if (int.TryParse(System.Environment.GetEnvironmentVariable("GB_PERF_TEXMIP"), out int mip) && mip > 0)
            {
                QualitySettings.globalTextureMipmapLimit = mip;
                Debug.Log("[Perf] textures " + mip + " mip levels lower");
                yield return new WaitForSecondsRealtime(3f);
            }
            FixedCameraDirector director = FixedCameraDirector.Instance;
            string dir = Path.Combine(BotArgs.RunDirOrData, "sight");
            Directory.CreateDirectory(dir);
            foreach (string raw in ids)
            {
                string id = raw.Trim();
                Room room = Room.Of(id);
                if (room == null || director == null) { Debug.LogWarning("[Perf] no room or no director: " + id); continue; }
                if (!UnityEngine.AI.NavMesh.SamplePosition(room.Centre, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = hit.position + Vector3.up * 0.05f;
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(1.5f);
                string camList = System.Environment.GetEnvironmentVariable("GB_PERF_CAMS");
                var onlyCams = string.IsNullOrEmpty(camList) ? null : new HashSet<string>(camList.Split(','));
                foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).Where(c => onlyCams == null || onlyCams.Contains(c.name)).OrderBy(c => c.name))
                {
                    director.Override(fc);
                    foreach (bool on in new[] { false, true })
                    {
                        CameraSight.Enabled = on;
                        if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                        yield return Measure(fc.name, on ? "sight_on" : "sight_off", Path.Combine(dir, fc.name + (on ? "_on.png" : "_off.png")));
                    }
                    // The lamp budget (round 469): GB_PERF_LAMPS=1 measures the frame with the faint lamps on (lamps_all).
                    if (System.Environment.GetEnvironmentVariable("GB_PERF_LAMPS") == "1")
                    {
                        CameraSight.LampBudget = false;
                        if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                        yield return Measure(fc.name, "lamps_all", Path.Combine(dir, fc.name + "_lamps_all.png"));
                        CameraSight.LampBudget = true;
                        if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                    }
                    // The lamp cost (round 477): GB_PERF_LAMPRANGE=0.75 measures the frame with every point and spot range scaled (range_x);
                    // GB_PERF_RES=0.75 renders at that share of 1080p and scales the picture up (res_x), as a lower render scale.
                    if (float.TryParse(System.Environment.GetEnvironmentVariable("GB_PERF_LAMPRANGE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rangeScale) && rangeScale > 0f)
                    {
                        var ranges = new List<(Light l, float r)>();
                        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                            if (l.type == LightType.Point || l.type == LightType.Spot) { ranges.Add((l, l.range)); l.range *= rangeScale; }
                        yield return Measure(fc.name, "range_" + rangeScale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), Path.Combine(dir, fc.name + "_range.png"));
                        foreach ((Light l, float r) in ranges) if (l != null) l.range = r;
                    }
                    if (float.TryParse(System.Environment.GetEnvironmentVariable("GB_PERF_RES"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float res) && res > 0f && res < 1f)
                    {
                        MeasureScale = res;
                        yield return Measure(fc.name, "res_" + res.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), Path.Combine(dir, fc.name + "_res.png"));
                        MeasureScale = 1f;
                    }
                    // The tint of the hospital (round 470): GB_PERF_TINT=0,1,1.6 shoots the frame at each RoomTint.Scale (0: no tint).
                    string tints = System.Environment.GetEnvironmentVariable("GB_PERF_TINT");
                    if (!string.IsNullOrEmpty(tints))
                    {
                        foreach (string s in tints.Split(','))
                        {
                            if (!float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float scale)) continue;
                            RoomTint.Scale = scale;
                            yield return null;
                            yield return Measure(fc.name, "tint_" + s, Path.Combine(dir, fc.name + "_tint" + s + ".png"));
                        }
                        RoomTint.Scale = 1f;
                    }
                    // The parts of a frame with the sight and the shadow budget on (GB_PERF_PARTS=1): each part off in turn, then back.
                    if (System.Environment.GetEnvironmentVariable("GB_PERF_PARTS") == "1") yield return Parts(fc.name);
                    // The shadow budget (round 463): GB_PERF_BUDGETS=-1,0,2,4,8 (-1: the sight on, every shadow kept).
                    string budgets = System.Environment.GetEnvironmentVariable("GB_PERF_BUDGETS");
                    if (!string.IsNullOrEmpty(budgets))
                    {
                        int budget0 = CameraSight.ShadowBudget;
                        foreach (string b in budgets.Split(','))
                        {
                            if (!int.TryParse(b.Trim(), out int k)) continue;
                            CameraSight.ShadowBudget = k;
                            if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                            Debug.Log($"[Perf] {fc.name} budget {k}: {(RoomTracker.Instance != null ? RoomTracker.Instance.UnshadowedCount : 0)} lamps lose their shadows, {(RoomTracker.Instance != null ? RoomTracker.Instance.ShadowOnlyCount : 0)} renderers shadow only");
                            yield return Measure(fc.name, "budget_" + (k < 0 ? "all" : k.ToString()), Path.Combine(dir, fc.name + "_budget_" + (k < 0 ? "all" : k.ToString()) + ".png"));
                        }
                        CameraSight.ShadowBudget = budget0;
                        if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                    }
                    // The anti-aliasing test (the post split: SMAA High took 33 to 38 ms of a G5 frame): the sight on, the shadows on, each mode.
                    if (System.Environment.GetEnvironmentVariable("GB_PERF_AA") == "1")
                    {
                        var cd = Camera.main != null ? Camera.main.GetComponent<UniversalAdditionalCameraData>() : null;
                        if (cd != null)
                        {
                            AntialiasingMode mode0 = cd.antialiasing;
                            AntialiasingQuality q0 = cd.antialiasingQuality;
                            foreach ((string name, AntialiasingMode m, AntialiasingQuality q) in new[] {
                                ("aa_none", AntialiasingMode.None, AntialiasingQuality.High), ("aa_fxaa", AntialiasingMode.FastApproximateAntialiasing, AntialiasingQuality.High),
                                ("aa_smaa_low", AntialiasingMode.SubpixelMorphologicalAntiAliasing, AntialiasingQuality.Low),
                                ("aa_smaa_medium", AntialiasingMode.SubpixelMorphologicalAntiAliasing, AntialiasingQuality.Medium),
                                ("aa_smaa_high", AntialiasingMode.SubpixelMorphologicalAntiAliasing, AntialiasingQuality.High) })
                            {
                                cd.antialiasing = m; cd.antialiasingQuality = q;
                                yield return Measure(fc.name, name, Path.Combine(dir, fc.name + "_" + name + ".png"));
                            }
                            // Hardware MSAA: the edges only, the textures stay sharp.
                            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                            {
                                int msaa0 = urp.msaaSampleCount;
                                bool allow0 = Camera.main.allowMSAA;
                                Camera.main.allowMSAA = true;
                                cd.antialiasing = AntialiasingMode.None;
                                foreach (int n in new[] { 2, 4 })
                                {
                                    urp.msaaSampleCount = n;
                                    TargetSamples = n;
                                    yield return Measure(fc.name, "aa_msaa" + n, Path.Combine(dir, fc.name + "_aa_msaa" + n + ".png"));
                                    TargetSamples = 1;
                                }
                                urp.msaaSampleCount = msaa0;
                                Camera.main.allowMSAA = allow0;
                            }
                            cd.antialiasing = mode0; cd.antialiasingQuality = q0;
                        }
                    }
                    // The shadow test (the triangle report: the main view holds 40 to 500 thousand triangles, the profiler counts 2.2 million):
                    // the sight on and every lamp's shadow off, then back.
                    if (System.Environment.GetEnvironmentVariable("GB_PERF_NOSHADOW") == "1")
                    {
                        var shadowed = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None && l.type != LightType.Directional).ToList();
                        var modes = shadowed.ToDictionary(l => l, l => l.shadows);
                        foreach (Light l in shadowed) l.shadows = LightShadows.None;
                        yield return Measure(fc.name, "sight_on_noshadow", Path.Combine(dir, fc.name + "_noshadow.png"));
                        // The rest of the cost, split: the lamps (no lamp but the sun), then the post-processing (bloom, the grade).
                        var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToList();
                        foreach (Light l in lamps) l.enabled = false;
                        yield return Measure(fc.name, "noshadow_nolamps");
                        foreach (Light l in lamps) l.enabled = true;
                        var data = Camera.main != null ? Camera.main.GetComponent<UniversalAdditionalCameraData>() : null;
                        if (data != null)
                        {
                            data.renderPostProcessing = false;
                            yield return Measure(fc.name, "noshadow_nopost");
                            data.renderPostProcessing = true;
                            // The post, split: the anti-aliasing (SMAA on High), then the bloom of the grade.
                            AntialiasingMode aa = data.antialiasing;
                            data.antialiasing = AntialiasingMode.None;
                            yield return Measure(fc.name, "noshadow_noaa");
                            data.antialiasing = aa;
                            var blooms = new List<Bloom>();
                            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                                if (v.sharedProfile != null && v.sharedProfile.TryGet(out Bloom b) && b.active) { b.active = false; blooms.Add(b); }
                            yield return Measure(fc.name, "noshadow_nobloom");
                            foreach (Bloom b in blooms) b.active = true;
                            var looks = new List<VolumeComponent>();
                            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                                if (v.sharedProfile != null)
                                    foreach (VolumeComponent c in v.sharedProfile.components)
                                        if (c.active && !(c is Bloom)) { c.active = false; looks.Add(c); }
                            yield return Measure(fc.name, "noshadow_bloom_only");
                            foreach (VolumeComponent c in looks) c.active = true;
                        }
                        foreach (Light l in shadowed) l.shadows = modes[l];
                    }
                }
                // The broken room (round 449; GB_PERF_BREAK=1): every lamp of the room broken, then each camera again (the RoomLightMood).
                if (System.Environment.GetEnvironmentVariable("GB_PERF_BREAK") == "1")
                {
                    int n = 0;
                    foreach (GlorifiedBody.Destruction.BreakableLight b in room.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true))
                        if (!b.IsBroken) { b.Break(b.transform.position, Vector3.down); n++; }
                    yield return new WaitForSecondsRealtime(1.5f);
                    RoomLightMood mood = room.GetComponentInChildren<RoomLightMood>(true);
                    Debug.Log($"[Perf] {id}: {n} lamps broken, the mood {(mood == null ? "none" : mood.Broken ? "broken" : "lit")}");
                    foreach (FixedCamera fc in room.GetComponentsInChildren<FixedCamera>(true).Where(c => onlyCams == null || onlyCams.Contains(c.name)).OrderBy(c => c.name))
                    {
                        director.Override(fc);
                        if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                        yield return Measure(fc.name, "broken", Path.Combine(dir, fc.name + "_broken.png"));
                    }
                }
                director.Override(null);
            }
            CameraSight.Enabled = true;
            if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
        }

        /// <summary>
        /// The video memory report (the half-texture test: with the textures one mip lower the G5 frame went from 75 to 21 ms). The texture
        /// memory streamed and not streamed, the render textures, and the 30 largest textures in memory.
        /// </summary>
        private static void Memory(string when)
        {
            const float MB = 1f / (1024f * 1024f);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[PerfMem] {0}: card {1} MB; textures now {2:0} MB, wanted {3:0} MB, all {4:0} MB, not streamed {5:0} MB; streamed textures {6}, loading {7}; budget {8:0} MB; streaming {9}",
                when, SystemInfo.graphicsMemorySize, Texture.currentTextureMemory * MB, Texture.desiredTextureMemory * MB, Texture.totalTextureMemory * MB,
                Texture.nonStreamingTextureMemory * MB, Texture.streamingTextureCount, Texture.streamingTextureLoadingCount, QualitySettings.streamingMipmapsMemoryBudget,
                QualitySettings.streamingMipmapsActive));
            var list = new List<(long size, string what)>();
            foreach (Texture t in Resources.FindObjectsOfTypeAll<Texture>())
            {
                long size = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
                if (size < 2L * 1024 * 1024) continue;
                string kind = t is RenderTexture rtx ? $"RT {rtx.width}x{rtx.height} {rtx.format} aa{rtx.antiAliasing}" : t is Texture2D t2 ? $"{t2.width}x{t2.height} {t2.format} mips{t2.mipmapCount} stream {t2.streamingMipmaps}" : t.GetType().Name + $" {t.width}x{t.height}";
                list.Add((size, $"{t.name} [{kind}]"));
            }
            long rts = list.Where(x => x.what.Contains("[RT ")).Sum(x => x.size);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[PerfMem] {0}: {1} textures over 2 MB, {2:0} MB in all; render textures {3:0} MB", when, list.Count, list.Sum(x => x.size) * MB, rts * MB));
            foreach ((long size, string what) in list.OrderByDescending(x => x.size).Take(30)) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[PerfMem]   {0,6:0.0} MB {1}", size * MB, what));
        }

        /// <summary>
        /// The parts of a frame (round 463, after the shadow budget): the cameras that draw in a frame, then the frame with each part off in
        /// turn: the SSAO, every renderer feature, the lamp shadows, the lamps, the post, the bloom, the anti-aliasing.
        /// </summary>
        private IEnumerator Parts(string cam)
        {
            var drawn = new Dictionary<string, int>();
            void Count(ScriptableRenderContext ctx, Camera c) { string k = $"{c.name} ({c.cameraType}, {c.pixelWidth}x{c.pixelHeight}{(c.targetTexture != null ? ", to " + c.targetTexture.name : "")})"; drawn[k] = (drawn.TryGetValue(k, out int n) ? n : 0) + 1; }
            RenderPipelineManager.beginCameraRendering += Count;
            for (int i = 0; i < 30; i++) yield return null;
            RenderPipelineManager.beginCameraRendering -= Count;
            Debug.Log($"[PerfParts] {cam}: cameras drawn in 30 frames: {string.Join("; ", drawn.Select(p => p.Key + " x" + p.Value))}");
            yield return Measure(cam, "parts_base");
            var features = new List<ScriptableRendererFeature>();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field?.GetValue(urp) is ScriptableRendererData[] list)
                    foreach (ScriptableRendererData rd in list)
                        if (rd != null) foreach (ScriptableRendererFeature f in rd.rendererFeatures) if (f != null && f.isActive) features.Add(f);
            }
            Debug.Log($"[PerfParts] {cam}: renderer features on: {string.Join(", ", features.Select(f => f.name + " (" + f.GetType().Name + ")"))}");
            var ssao = features.Where(f => f.GetType().Name.Contains("AmbientOcclusion")).ToList();
            foreach (ScriptableRendererFeature f in ssao) f.SetActive(false);
            yield return Measure(cam, "no_ssao");
            foreach (ScriptableRendererFeature f in ssao) f.SetActive(true);
            foreach (ScriptableRendererFeature f in features) f.SetActive(false);
            yield return Measure(cam, "no_features");
            foreach (ScriptableRendererFeature f in features) f.SetActive(true);
            var shadowed = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.shadows != LightShadows.None && l.type != LightType.Directional).ToList();
            var modes = shadowed.ToDictionary(l => l, l => l.shadows);
            foreach (Light l in shadowed) l.shadows = LightShadows.None;
            yield return Measure(cam, "no_shadows");
            foreach (Light l in shadowed) l.shadows = modes[l];
            var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToList();
            foreach (Light l in lamps) l.enabled = false;
            yield return Measure(cam, "no_lamps");
            foreach (Light l in lamps) l.enabled = true;
            var data = Camera.main != null ? Camera.main.GetComponent<UniversalAdditionalCameraData>() : null;
            if (data != null)
            {
                data.renderPostProcessing = false;
                yield return Measure(cam, "no_post");
                data.renderPostProcessing = true;
                AntialiasingMode aa = data.antialiasing;
                data.antialiasing = AntialiasingMode.None;
                yield return Measure(cam, "no_aa");
                data.antialiasing = aa;
            }
            var blooms = new List<Bloom>();
            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.sharedProfile != null && v.sharedProfile.TryGet(out Bloom b) && b.active) { b.active = false; blooms.Add(b); }
            yield return Measure(cam, "no_bloom");
            foreach (Bloom b in blooms) b.active = true;
        }

        /// <summary>The light belongs to the room (its root).</summary>
        private static bool Owner(Light l, string id)
        {
            Room r = l.GetComponentInParent<Room>(true);
            return r == null || r.id == id;
        }

        /// <summary>The MSAA samples of the measuring target (1: none).</summary>
        private static int TargetSamples = 1;
        /// <summary>The share of 1080p the camera renders at (GB_PERF_RES); the still scales up to 1080p.</summary>
        private static float MeasureScale = 1f;

        private IEnumerator Measure(string room, string what, string still = null)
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
                // The MSAA test needs the samples on the target: with a camera target texture, URP takes its MSAA from the texture.
                // GB_PERF_LDR=1: an 8-bit sRGB target, as the screen (the AA test: is the cost of SMAA a cost of the HDR target only?).
                bool screenLike = System.Environment.GetEnvironmentVariable("GB_PERF_LDR") == "1";
                int w = Mathf.RoundToInt(1920 * MeasureScale), h = Mathf.RoundToInt(1080 * MeasureScale);
                var rt = screenLike ? RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, TargetSamples)
                    : RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.DefaultHDR, RenderTextureReadWrite.Default, TargetSamples);
                rt.filterMode = FilterMode.Bilinear;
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
                if (still != null)
                {
                    // The frame for the check of the picture, at the end of the run (8 bits).
                    var ldr = RenderTexture.GetTemporary(1920, 1080, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(rt, ldr);
                    var shot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                    RenderTexture.active = ldr;
                    shot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(still, shot.EncodeToPNG());
                    Destroy(shot);
                    RenderTexture.ReleaseTemporary(ldr);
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
