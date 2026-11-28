using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The frame cost of a fight (round 472, Bruno: "do the enemies affect framerate? is it possible to make the player invincible and
    /// run a gameplay test?"). The challenge mode (round 378: every enemy at its post, every power, every door open), Lucy cannot die.
    /// In each fight room (GB_FIGHT_ROOMS, else the four rooms with the most soldiers) she stands in the room: "start" (the soldiers
    /// see her), "fight" (she fires the Blast at a soldier every 1.2 s, a grenade splash breaks the props every 3 s, the soldiers
    /// shoot back), "wreck" (the room after the fight: bodies, debris, wall damage). In the last room the response waves come too
    /// ("waves"). Each second: the render of the game camera at 1080p with the wait for the GPU (as PerfPlaythrough), the game loop
    /// (PlayerLoop: scripts, AI, physics, animation, particles), and the counts. Writes fight.tsv in the run folder, stills in shots/.
    /// GB_FIGHT_EMPTY=1: the same rooms with every figure off ("empty"), the baseline. After the fight of each room (and in the empty
    /// rooms) the editor profiler takes 5 s of the game loop (Editor/Automation/FightProfile): profile.tsv, the largest samples.
    /// GB_PERF_TEXMIP as PerfPlaythrough (default 1).
    /// Round 515: the bot's render no longer stops the frame for the GPU. It asks for one pixel back without a wait
    /// (AsyncGPUReadback) and waits for that pixel only before the next render, so the GPU works while the next frame runs, as in the
    /// game with one frame in flight. A GPU-bound frame still shows, as gpu_wait_ms. GB_FIGHT_SYNC=1: the old full wait (ReadPixels).
    /// Round 476: GB_FIGHT_LASER=n puts n laser soldiers (soldier_laser, the T70 Guard; Act1 places none yet) in each fight room before
    /// its start. GB_FIGHT_BENCH=1: the figure bench instead of the fights. In one room (GB_BENCH_ROOM, default G10) with every figure
    /// off: the empty frame, the frame with Lucy hidden and with her shadow off, then four of each kind (GB_BENCH_KINDS) around her,
    /// frozen in their idle (no AI, the animator on), one kind at a time.
    /// Batch: tools/unity.sh play Act1 Main_Menu fight 1800
    /// </summary>
    public sealed class FightPerfPlaythrough : MonoBehaviour
    {
        private static bool Requested => string.Equals(BotArgs.Bot, "fight", StringComparison.OrdinalIgnoreCase);

        private readonly StringBuilder rows = new StringBuilder("room\tphase\tt\tcamera\tframe_ms\tframe_max_ms\trender_ms\trender_max_ms\tloop_ms\tloop_max_ms\tscripts_ms\tphysics_ms\tanim_ms\tsoldiers\talive\tbodies_awake\tparticles\tlights_on\tdraws\tasleep\tgpu_wait_ms\tgpu_wait_max_ms\n");
        private readonly StringBuilder prof = new StringBuilder("room_phase\tsample\tself_ms\ttotal_ms\tcalls\tframes\n");
        private readonly List<string> log = new List<string>();
        private bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!Requested || FindFirstObjectByType<FightPerfPlaythrough>() != null) return;
            var go = new GameObject("[FightPerf]");
            DontDestroyOnLoad(go);
            go.AddComponent<FightPerfPlaythrough>();
        }

        private void Start() => StartCoroutine(Run());

        private void Note(string line)
        {
            log.Add(line);
            Debug.Log("[FightPerf] " + line);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }

        private IEnumerator Run()
        {
            yield return Until(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 30f);
            yield return new WaitForSecondsRealtime(1.5f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            MainMenuUI menu = FindFirstObjectByType<MainMenuUI>();
            if (menu == null) { Note("no main menu"); Finish(false); yield break; }
            menu.OpenChallenge();
            yield return null;
            ChallengeMenuUI screens = menu.ChallengeMenu;
            screens.PickMap(ChallengeMode.MapId);
            yield return null;
            screens.PickOutfit("guard");
            yield return null;
            screens.StartRun();
            // Round 476: a still of the loading screen while it works.
            yield return Until(() => FindFirstObjectByType<LoadingScreen>() != null, 5f);
            LoadingScreen loading = FindFirstObjectByType<LoadingScreen>();
            if (loading != null) yield return OverlayShot.Capture(loading.GetComponent<Canvas>(), "loading_screen.png", 0.3f);
            yield return Until(() => SceneManager.GetActiveScene().name == ChallengeMode.Scene && GameManager.Instance.IsPlaying && ChallengeRun.Instance != null && ChallengeRun.Instance.Ready, 120f);
            ChallengeRun run = ChallengeRun.Instance;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (run == null || lucy == null) { Note("the challenge run did not load"); Finish(false); yield break; }
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponentInChildren<PsychicPowers>();
            GlorifiedBody.Rendering.GraphicsOptions.SetPreset(GlorifiedBody.Rendering.GraphicsPreset.High);
            int mip = int.TryParse(Environment.GetEnvironmentVariable("GB_PERF_TEXMIP"), out int m) ? m : 1;
            if (mip > 0) QualitySettings.globalTextureMipmapLimit = mip;
            yield return new WaitForSecondsRealtime(3f);

            SoldierBrain[] all = FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None);
            Note($"the run: {all.Length} soldiers, {run.Enemies} enemies, textures {mip} mip lower, {SystemInfo.graphicsDeviceType}");
            string wanted = Environment.GetEnvironmentVariable("GB_FIGHT_ROOMS");
            List<Room> rooms = !string.IsNullOrEmpty(wanted)
                ? wanted.Split(',').Select(id => Room.Of(id.Trim())).Where(r => r != null).ToList()
                : all.Where(s => !s.Body.IsDead).GroupBy(s => Room.At(s.transform.position)).Where(g => g.Key != null)
                    .OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key).ToList();
            Note("the fight rooms: " + string.Join(", ", rooms.Select(r => $"{r.id} ({all.Count(s => Room.At(s.transform.position) == r)})")));
            yield return SleepCheck(all);
            string shots = Path.Combine(BotArgs.RunDirOrData, "shots");
            Directory.CreateDirectory(shots);
            // GB_FIGHT_RECORD=1 (round 476): the editor records the shader variants of the run (the fights, then every camera) to SVC_Act1.
            Type recorder = Environment.GetEnvironmentVariable("GB_FIGHT_RECORD") == "1" ? Type.GetType("GlorifiedBody.Editor.Gore.Act1Warmup, Assembly-CSharp-Editor") : null;
            recorder?.GetMethod("RecordBegin").Invoke(null, null);
            if (recorder != null) Note("record: the shader variants from now");
            if (Environment.GetEnvironmentVariable("GB_FIGHT_SHEETS") == "1")
            {
                yield return Sheets(tank, shots);
                Finish(true);
                yield break;
            }
            if (Environment.GetEnvironmentVariable("GB_FIGHT_BENCH") == "1")
            {
                yield return Bench(tank, lucy, shots);
                Finish(!benchFailed);
                yield break;
            }
            if (Environment.GetEnvironmentVariable("GB_FIGHT_EMPTY") == "1")
            {
                int off = 0;
                foreach (Room r in FindObjectsByType<Room>(FindObjectsSortMode.None))
                {
                    Transform figures = r.transform.Find("[Figures]");
                    if (figures != null && figures.gameObject.activeSelf) { off += figures.childCount; figures.gameObject.SetActive(false); }
                }
                foreach (UnityEngine.AI.NavMeshAgent agent in FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None))
                    if (!agent.CompareTag("Player") && agent.GetComponentInParent<TankController>() == null) { agent.gameObject.SetActive(false); off++; }
                Note($"empty: {off} figures off, {FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Length} soldiers left");
                yield return new WaitForSeconds(1f);
                foreach (Room room in rooms)
                {
                    if (!UnityEngine.AI.NavMesh.SamplePosition(room.Centre, out UnityEngine.AI.NavMeshHit at, 6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    tank.Teleport(at.position, 0f);
                    Physics.SyncTransforms();
                    yield return new WaitForSeconds(1f);
                    yield return Measure(room, "empty", 5f, new SoldierBrain[0], null);
                    yield return Shot(Path.Combine(shots, $"fight_{room.id}_empty.jpg"));
                    yield return Profile(room.id + "_empty", 5f, null);
                }
                Finish(true);
                yield break;
            }

            for (int k = 0; k < rooms.Count; k++)
            {
                Room room = rooms[k];
                if (!UnityEngine.AI.NavMesh.SamplePosition(room.Centre, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) { Note("no floor in " + room.id); continue; }
                tank.Teleport(hit.position, 0f);
                Physics.SyncTransforms();
                if (int.TryParse(Environment.GetEnvironmentVariable("GB_FIGHT_LASER"), out int lasers) && lasers > 0)
                {
                    for (int i = 0; i < lasers; i++) Spawn(room, "soldier_laser", hit.position + Quaternion.Euler(0f, i * 360f / lasers, 0f) * Vector3.forward * 3.5f, hit.position);
                    yield return null;
                    Note($"laser: {lasers} laser soldiers in {room.id}");
                }
                SoldierBrain[] here = Soldiers(room);
                // Round 518: GB_FIGHT_NEW_ASSETS=1 names the assets that load in the start and the fight (a first use that reads from disk).
                HashSet<UnityEngine.Object> loadedBefore = Environment.GetEnvironmentVariable("GB_FIGHT_NEW_ASSETS") is "1" or "all" ? LoadedAssets() : null;
                // GB_FIGHT_PROFILE_START=1: the profiler over the start (the hitch when the soldiers first see her), worst frame included.
                bool profileStart = Environment.GetEnvironmentVariable("GB_FIGHT_PROFILE_START") == "1";
                Type helper = profileStart ? Type.GetType("GlorifiedBody.Editor.Automation.FightProfile, Assembly-CSharp-Editor") : null;
                helper?.GetMethod("Begin").Invoke(null, null);
                yield return Measure(room, "start", 3f, here, null);
                if (helper != null) prof.Append((string)helper.GetMethod("End").Invoke(null, new object[] { room.id + "_start" }));
                // Round 477: the incremental cull against a full pass (the room change and the camera cuts of the start).
                string differs = "";
                int differ = RoomTracker.Instance != null ? RoomTracker.Instance.CheckCull(out differs) : 0;
                Note($"cull check {room.id}: {differ} renderers and lamps differ from a full pass: {differs}");
                if (differ > 0) cullFailed = true;
                yield return Shot(Path.Combine(shots, $"fight_{room.id}_start.jpg"));
                // Round 511: GB_FIGHT_PROFILE_FIGHT=1 profiles the measured fight itself (its spikes are in it, not in the Profile window).
                Type fightHelper = Environment.GetEnvironmentVariable("GB_FIGHT_PROFILE_FIGHT") == "1"
                    ? Type.GetType("GlorifiedBody.Editor.Automation.FightProfile, Assembly-CSharp-Editor") : null;
                fightHelper?.GetMethod("Begin").Invoke(null, null);
                yield return Measure(room, "fight", 14f, here, () => Act(powers, room, here));
                if (loadedBefore != null)
                {
                    var fresh = LoadedAssets().Where(o => !loadedBefore.Contains(o)).ToList();
                    Note($"new assets {room.id}: {fresh.Count}; " + string.Join("; ", fresh.GroupBy(o => o.GetType().Name)
                        .Select(g => g.Key + " x" + g.Count() + ": " + string.Join(", ", g.Select(o => o.name).Distinct().Take(25)))));
                }
                if (fightHelper != null) prof.Append((string)fightHelper.GetMethod("End").Invoke(null, new object[] { room.id + "_fightm" }));
                yield return Shot(Path.Combine(shots, $"fight_{room.id}_fight.jpg"));
                yield return Profile(room.id + "_fight", 5f, () => Act(powers, room, here));
                if (k == rooms.Count - 1)
                {
                    for (int w = 0; w < ChallengeRun.WaveCount; w++) run.CallWave();
                    yield return new WaitForSeconds(2f);
                    // Round 520: GB_FIGHT_PROFILE_WAVES=1 profiles the waves (a frame of 150 ms when the response wave came in).
                    Type wavesHelper = Environment.GetEnvironmentVariable("GB_FIGHT_PROFILE_WAVES") == "1"
                        ? Type.GetType("GlorifiedBody.Editor.Automation.FightProfile, Assembly-CSharp-Editor") : null;
                    wavesHelper?.GetMethod("Begin").Invoke(null, null);
                    yield return Measure(room, "waves", 16f, null, () => Act(powers, room, null));
                    if (wavesHelper != null) prof.Append((string)wavesHelper.GetMethod("End").Invoke(null, new object[] { room.id + "_waves" }));
                    yield return Shot(Path.Combine(shots, $"fight_{room.id}_waves.jpg"));
                }
                foreach (SoldierBrain s in Soldiers(room).Concat(here)) if (s != null && !s.Body.IsDead) s.GetComponent<Health>()?.Kill();
                yield return new WaitForSeconds(2f);
                yield return Measure(room, "wreck", 4f, here, null);
                // Round 477: the census of the particle systems in the wreck, and the merged debris.
                var census = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)
                    .GroupBy(p => p.transform.root.name + "/" + p.name)
                    .Select(g => (name: g.Key, n: g.Count(), playing: g.Count(p => p.isPlaying), alive: g.Sum(p => p.particleCount)))
                    .OrderByDescending(x => x.n).Take(12).ToList();
                Note($"particles {room.id}: {census.Sum(c => c.n)} in the top names; " + string.Join("; ", census.Select(c => $"{c.name} x{c.n} playing {c.playing} alive {c.alive}")));
                Note($"debris {room.id}: {GlorifiedBody.Destruction.DebrisMerge.Built} merged meshes so far");
                // Round 483: the blood that stays, and how much of it draws as merged meshes.
                Note($"bodies {room.id}: " + BodyAudit());
                int stumps = 0, ends = 0;
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (t.name == "LimbStump") stumps++;
                    else if (t.name == "LimbEnd") ends++;
                }
                Note($"gore pool {room.id}: {GlorifiedBody.Gore.LimbGorePool.Taken} copies taken, {GlorifiedBody.Gore.LimbGorePool.Missed} made in a kill's frame; {GlorifiedBody.Gore.GruesomeDeathFx.LimbsCut} limbs cut, {stumps} stumps on bodies and {ends} on pieces in view; bursts {GlorifiedBody.Destruction.DestructionFx.Bursts} played, {GlorifiedBody.Destruction.BurstPool.Made} made in play; one-shot sources made in play {GlorifiedBody.Audio.OneShotPool.Made}; impacts made in play {GlorifiedBody.Enemy.ImpactPool.Made}; bullets made in play {GlorifiedBody.Enemy.EnemyProjectile.Made}; fire rigs made in play {GlorifiedBody.Rendering.FireFx.Made}, {GlorifiedBody.Rendering.FireFx.Burning} burning; {GlorifiedBody.Rendering.LaserScorch.Count} scorch marks");
                Material[] mats = Resources.FindObjectsOfTypeAll<Material>();
                Note($"materials {room.id}: {mats.Length} in memory, {mats.Count(m => m.name.StartsWith("Shot_"))} shared shot materials, {mats.Count(m => m.name == "")} with no name");
                Note($"blood {room.id}: {GlorifiedBody.Gore.FloorStains.Count} stains, {GlorifiedBody.Gore.BodyBloodPool.Count} pools, {GlorifiedBody.Gore.StainMerge.Merged} of them in {GlorifiedBody.Gore.StainMerge.Meshes} merged meshes");
                yield return Shot(Path.Combine(shots, $"fight_{room.id}_wreck.jpg"));
                if (Environment.GetEnvironmentVariable("GB_FIGHT_PARTS") == "1") yield return Parts(room, here);
            }
            if (recorder != null)
            {
                yield return Tour();
                Note("record: " + (string)recorder.GetMethod("RecordSave").Invoke(null, null));
            }
            Finish(!sleepFailed && !cullFailed);
        }

        /// <summary>Every fixed camera of the level, rendered twice (the shader variants of each room).</summary>
        private IEnumerator Tour()
        {
            FixedCameraDirector director = FixedCameraDirector.Instance;
            var rt = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.DefaultHDR);
            int n = 0;
            foreach (FixedCamera fc in FindObjectsByType<FixedCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                director?.Override(fc);
                if (RoomTracker.Instance != null) RoomTracker.Instance.Recull();
                yield return null;
                Camera cam = Camera.main;
                if (cam == null) continue;
                for (int i = 0; i < 2; i++) { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
                n++;
            }
            director?.Override(null);
            RenderTexture.ReleaseTemporary(rt);
            Note($"record: the tour rendered {n} cameras");
        }

        /// <summary>
        /// The check of FigureSleep (round 473): far figures sleep, and an alert wakes a sleeping soldier within the next check. A failure
        /// fails the run.
        /// </summary>
        private IEnumerator SleepCheck(SoldierBrain[] all)
        {
            yield return new WaitForSeconds(1f);
            int asleep = FigureSleep.Asleep;
            if (!FigureSleep.Enabled) yield break;
            // The probe: a sleeping soldier that takes the alert (a held or passive soldier ignores it, round 477).
            SoldierBrain sleeper = null;
            Animator anim = null;
            bool offBefore = false;
            foreach (SoldierBrain s in all.Where(s => s != null && !s.Body.IsDead && s.TryGetComponent(out HitReactions h) && !h.enabled).Take(8))
            {
                Animator a = s.GetComponentInChildren<Animator>(true);
                bool off = a != null && !a.enabled;
                s.Alert("bot", callOthers: false);
                if (!s.Alerted) continue;
                sleeper = s; anim = a; offBefore = off;
                break;
            }
            Note($"sleep: {asleep} figures asleep, the probe {(sleeper != null ? sleeper.name : "none")}");
            if (asleep == 0 || sleeper == null) { sleepFailed = true; Note("sleep FAIL: no figure asleep that takes an alert"); yield break; }
            yield return new WaitForSeconds(0.6f);
            bool woke = sleeper.GetComponent<HitReactions>().enabled && (anim == null || anim.enabled);
            Note($"sleep: the animator off asleep {offBefore}, the alert woke him {woke}");
            if (!offBefore || !woke) sleepFailed = true;
        }

        private bool sleepFailed, cullFailed;

        /// <summary>
        /// The parts of the fight in the render (round 475, GB_FIGHT_PARTS=1): in the wreck, each part hidden in turn, then back. Debris
        /// (DebrisPiece), figures (every AI figure, the bodies too), the shadows of the figures, the wall damage (Spec_ quads and chunks),
        /// the decals (blood, contact shadows), the particles. Rows "no_&lt;part&gt;" with the count of what it hid.
        /// </summary>
        private IEnumerator Parts(Room room, SoldierBrain[] here)
        {
            var figures = new List<Renderer>();
            foreach (HitReactions f in HitReactions.All) if (f != null) figures.AddRange(f.GetComponentsInChildren<Renderer>());
            var parts = new List<(string name, List<Renderer> renderers, bool shadowOnly)>
            {
                ("debris", FindObjectsByType<DebrisPiece>(FindObjectsSortMode.None).SelectMany(d => d.GetComponentsInChildren<Renderer>()).ToList(), false),
                ("figures", figures, false),
                ("figure_shadows", figures, true),
                ("wall_damage", FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Spec_")).ToList(), false),
                ("particles", FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None).Cast<Renderer>().ToList(), false),
            };
            foreach ((string name, List<Renderer> list, bool shadowOnly) in parts)
            {
                var saved = new List<(Renderer r, bool on, UnityEngine.Rendering.ShadowCastingMode mode)>();
                foreach (Renderer r in list)
                {
                    if (r == null || !r.enabled) continue;
                    saved.Add((r, r.enabled, r.shadowCastingMode));
                    if (shadowOnly) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    else r.enabled = false;
                }
                Note($"parts: {room.id} no_{name} hides {saved.Count} renderers");
                yield return Measure(room, "no_" + name, 2.5f, here, null);
                foreach ((Renderer r, bool on, UnityEngine.Rendering.ShadowCastingMode mode) in saved)
                    if (r != null) { r.enabled = on; r.shadowCastingMode = mode; }
            }
            var decals = FindObjectsByType<UnityEngine.Rendering.Universal.DecalProjector>(FindObjectsSortMode.None).Where(d => d.enabled).ToList();
            foreach (var d in decals) d.enabled = false;
            Note($"parts: {room.id} no_decals hides {decals.Count} projectors");
            yield return Measure(room, "no_decals", 2.5f, here, null);
            foreach (var d in decals) if (d != null) d.enabled = true;

            // Round 511 (the lamps): the shadows of the lamps (251 of 573 are shadowed spots), then the point and spot lamps
            // themselves. RoomTracker switches lamps by room, so each part saves and restores what it changed.
            var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && (l.type == LightType.Point || l.type == LightType.Spot)).ToList();
            var shadowed = lamps.Where(l => l.shadows != LightShadows.None).ToList();
            var modes = shadowed.Select(l => l.shadows).ToList();
            foreach (Light l in shadowed) l.shadows = LightShadows.None;
            Note($"parts: {room.id} no_lamp_shadows turns off the shadows of {shadowed.Count} of {lamps.Count} lamps on");
            yield return Measure(room, "no_lamp_shadows", 2.5f, here, null);
            for (int i = 0; i < shadowed.Count; i++) if (shadowed[i] != null) shadowed[i].shadows = modes[i];
            foreach (Light l in lamps) l.enabled = false;
            Note($"parts: {room.id} no_lamps turns off {lamps.Count} lamps");
            yield return Measure(room, "no_lamps", 2.5f, here, null);
            foreach (Light l in lamps) if (l != null) l.enabled = true;
        }

        private bool benchFailed;

        /// <summary>
        /// The plastic sheets (round 476, GB_FIGHT_SHEETS=1): every figure off, Lucy beside the first sheet (it wakes and runs), the
        /// sheets off, then Lucy 9 m away (they sleep). The rows sheet_on, sheet_off, sheet_far.
        /// </summary>
        private IEnumerator Sheets(TankController tank, string shots)
        {
            foreach (Room r in FindObjectsByType<Room>(FindObjectsSortMode.None))
            {
                Transform figures = r.transform.Find("[Figures]");
                if (figures != null) figures.gameObject.SetActive(false);
            }
            GlorifiedBody.Rendering.HangingSheet[] sheets = FindObjectsByType<GlorifiedBody.Rendering.HangingSheet>(FindObjectsSortMode.None);
            if (sheets.Length == 0) { Note("sheets: none"); yield break; }
            GlorifiedBody.Rendering.HangingSheet first = sheets[0];
            Room room = Room.At(first.transform.position + Vector3.down * 1f) ?? Room.All.First();
            Vector3 beside = first.transform.position + first.transform.forward * 0.9f;
            if (UnityEngine.AI.NavMesh.SamplePosition(beside, out UnityEngine.AI.NavMeshHit at, 3f, UnityEngine.AI.NavMesh.AllAreas)) beside = at.position;
            tank.Teleport(beside, 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(2f);
            Note($"sheets: {sheets.Length} in the level, the first {first.name} in {(room != null ? room.id : "-")}, awake {sheets.Count(s => s.Awake_)}");
            yield return Measure(room, "sheet_warmup", 3f, new SoldierBrain[0], null);
            yield return Measure(room, "sheet_on", 4f, new SoldierBrain[0], null);
            yield return Shot(Path.Combine(shots, "sheet_on.jpg"));
            foreach (var s in sheets) s.enabled = false;
            yield return Measure(room, "sheet_off", 4f, new SoldierBrain[0], null);
            foreach (var s in sheets) s.enabled = true;
            Vector3 far = beside - first.transform.forward * 0f + (beside - first.transform.position).normalized * 9f;
            if (UnityEngine.AI.NavMesh.SamplePosition(far, out UnityEngine.AI.NavMeshHit away, 4f, UnityEngine.AI.NavMesh.AllAreas)) far = away.position;
            tank.Teleport(far, 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(3.5f);
            Note($"sheets: far, awake {sheets.Count(s => s.Awake_)}");
            yield return Measure(room, "sheet_far", 4f, new SoldierBrain[0], null);
        }

        /// <summary>A figure of the kind at the point, facing the other point (an EnemySpawn marker, as the waves). Null when it failed.</summary>
        private static GameObject Spawn(Room room, string kind, Vector3 at, Vector3 face)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out UnityEngine.AI.NavMeshHit onFloor, 2f, UnityEngine.AI.NavMesh.AllAreas)) at = onFloor.position;
            Vector3 look = face - at;
            look.y = 0f;
            string figureName = $"Bot_{kind}_{UnityEngine.Random.Range(0, 1000000)}";
            var marker = new GameObject(figureName);
            marker.SetActive(false);
            marker.transform.SetParent(room.transform, true);
            marker.transform.SetPositionAndRotation(at, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
            marker.AddComponent<EnemySpawn>().kind = kind;
            marker.SetActive(true);
            Transform figure = room.transform.Find(figureName);
            return figure != null ? figure.gameObject : null;
        }

        /// <summary>The figure stands in its idle: its AI, brain and shooter off, its body kinematic; the animator, the gun pose and the cable stay.</summary>
        private static void Freeze(GameObject figure)
        {
            foreach (Behaviour b in figure.GetComponentsInChildren<Behaviour>())
                if (b is SoldierBrain || b is CivilianBrain || b is PatientBrain || b is DummyShooter || b is Invector.vCharacterController.AI.vAIMotor
                    || b is Invector.vCharacterController.AI.FSMBehaviour.vFSMBehaviourController || b is UnityEngine.AI.NavMeshAgent)
                    b.enabled = false;
            if (figure.TryGetComponent(out Rigidbody body)) body.isKinematic = true;
        }

        private IEnumerator Bench(TankController tank, GameObject lucy, string shots)
        {
            string id = Environment.GetEnvironmentVariable("GB_BENCH_ROOM");
            Room room = Room.Of(string.IsNullOrEmpty(id) ? "G10" : id);
            string list = Environment.GetEnvironmentVariable("GB_BENCH_KINDS");
            string[] kinds = string.IsNullOrEmpty(list)
                ? new[] { "soldier_rifle", "soldier_laser", "soldier_shield", "guard_pistol", "labworker", "nurse", "power_armour_guns", "agent_warspite" }
                : list.Split(',');
            if (room == null || !UnityEngine.AI.NavMesh.SamplePosition(room.Centre, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas))
            {
                Note("bench FAIL: no room"); benchFailed = true; yield break;
            }
            int off = 0;
            foreach (Room r in FindObjectsByType<Room>(FindObjectsSortMode.None))
            {
                Transform figures = r.transform.Find("[Figures]");
                if (figures != null && figures.gameObject.activeSelf) { off += figures.childCount; figures.gameObject.SetActive(false); }
            }
            foreach (UnityEngine.AI.NavMeshAgent agent in FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None))
                if (!agent.CompareTag("Player") && agent.GetComponentInParent<TankController>() == null) { agent.gameObject.SetActive(false); off++; }
            tank.Teleport(hit.position, 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(1.5f);
            Note($"bench: {room.id}, {off} figures off, kinds {string.Join(",", kinds)}");
            yield return Measure(room, "bench_warmup", 4f, new SoldierBrain[0], null); // the first frames compile shaders: not counted
            yield return Measure(room, "bench_empty", 3f, new SoldierBrain[0], null);
            yield return Shot(Path.Combine(shots, "bench_empty.jpg"));

            Renderer[] hers = lucy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (Renderer r in hers) r.enabled = false;
            yield return Measure(room, "bench_no_lucy", 3f, new SoldierBrain[0], null);
            foreach (Renderer r in hers) r.enabled = true;
            var modes = hers.ToDictionary(r => r, r => r.shadowCastingMode);
            foreach (Renderer r in hers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return Measure(room, "bench_lucy_no_shadow", 3f, new SoldierBrain[0], null);
            foreach (Renderer r in hers) r.shadowCastingMode = modes[r];

            Vector3 her = lucy.transform.position;
            foreach (string kind in kinds)
            {
                var made = new List<GameObject>();
                for (int i = 0; i < 4; i++)
                {
                    Vector3 at = her + Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * 1.8f;
                    GameObject f = Spawn(room, kind.Trim(), at, her);
                    if (f != null) made.Add(f);
                }
                if (made.Count == 0) { Note($"bench: no figure of {kind}"); benchFailed = true; continue; }
                yield return null;
                foreach (GameObject f in made) Freeze(f);
                yield return new WaitForSeconds(1.5f);
                yield return Measure(room, "bench_warm_" + kind.Trim(), 1.5f, new SoldierBrain[0], null); // its shaders compile: not counted
                int tris = made.Sum(f => f.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Sum(r =>
                {
                    Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                    long n = 0;
                    if (m != null) for (int k = 0; k < m.subMeshCount; k++) n += m.GetIndexCount(k) / 3;
                    return (int)n;
                }));
                Note($"bench: {kind} x{made.Count}, {tris} triangles drawn by their renderers");
                yield return Measure(room, "bench_" + kind.Trim(), 3f, new SoldierBrain[0], null);
                yield return Shot(Path.Combine(shots, $"bench_{kind.Trim()}.jpg"));
                foreach (GameObject f in made) Destroy(f);
                yield return new WaitForSeconds(0.5f);
            }
            yield return Measure(room, "bench_empty_end", 3f, new SoldierBrain[0], null); // the drift of the run
        }

        /// <summary>The soldiers whose feet stand in the room now (the response team walks in).</summary>
        private static SoldierBrain[] Soldiers(Room room) =>
            FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(s => Room.At(s.transform.position) == room).ToArray();

        private float nextBlast, nextSplash;

        /// <summary>Her side of the fight: a Blast at the nearest living soldier, a grenade splash among the props.</summary>
        private int shot;
        // GB_FIGHT_SLOW_MS: the power call that the bot logs with its parts (default 50 ms).
        private static readonly double SlowCallMs = double.TryParse(Environment.GetEnvironmentVariable("GB_FIGHT_SLOW_MS"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double slow) ? slow : 50.0;
        private static PowerKind LastKind = PowerKind.Blast;
        private static PowerKind[] fightPowers;
        private static PowerKind[] FightPowers
        {
            get
            {
                if (fightPowers != null) return fightPowers;
                var list = new List<PowerKind>();
                foreach (string part in (Environment.GetEnvironmentVariable("GB_FIGHT_POWERS") ?? "Blast").Split(','))
                    if (Enum.TryParse(part.Trim(), true, out PowerKind k)) list.Add(k);
                fightPowers = list.Count > 0 ? list.ToArray() : new[] { PowerKind.Blast };
                return fightPowers;
            }
        }

        private void Act(PsychicPowers powers, Room room, SoldierBrain[] here)
        {
            if (Time.time >= nextBlast && powers != null)
            {
                nextBlast = Time.time + 1.2f;
                Vector3 me = powers.transform.position;
                SoldierBrain target = (here != null && here.Any(s => s != null && !s.Body.IsDead) ? here : Soldiers(room))
                    .Where(s => s != null && !s.Body.IsDead).OrderBy(s => (s.transform.position - me).sqrMagnitude).FirstOrDefault();
                LockOnTargetable lockOn = target != null ? target.GetComponentInChildren<LockOnTargetable>() : null;
                if (lockOn != null)
                {
                    // Round 523: GB_FIGHT_POWERS=Blast,Fire,Telekinesis fires them in turn (default: the Blast only).
                    PowerKind kind = FightPowers[shot++ % FightPowers.Length];
                    LastKind = kind;
                    powers.Select(kind);
                    powers.FireAt(powers.Selected, 1f, lockOn);
                }
            }
            if (Time.time >= nextSplash)
            {
                nextSplash = Time.time + 3f;
                Vector3 c = room.Centre;
                var p = new Vector3(c.x + UnityEngine.Random.Range(-1f, 1f) * Mathf.Abs(room.rect.z - room.rect.x) * 0.35f, room.BaseY + 0.5f,
                    c.z + UnityEngine.Random.Range(-1f, 1f) * Mathf.Abs(room.rect.w - room.rect.y) * 0.35f);
                Breakables.Splash(p, 2.6f, 110f, DamageType.Grenade);
            }
        }

        private IEnumerator Measure(Room room, string phase, float seconds, SoldierBrain[] here, Action act)
        {
            using ProfilerRecorder loop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 1);
            using ProfilerRecorder scripts = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate", 1);
            using ProfilerRecorder physics = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate", 1);
            using ProfilerRecorder anim = ProfilerRecorder.StartNew(ProfilerCategory.Animation, "Animators.Update", 1);
            using ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.DefaultHDR);
            var one = new Texture2D(1, 1, TextureFormat.RGBAFloat, false);
            bool sync = Environment.GetEnvironmentVariable("GB_FIGHT_SYNC") == "1" || !SystemInfo.supportsAsyncGPUReadback;
            if (sync && Environment.GetEnvironmentVariable("GB_FIGHT_SYNC") != "1") Note("no AsyncGPUReadback: the bot waits for the GPU each frame");
            UnityEngine.Rendering.AsyncGPUReadbackRequest pending = default;
            bool inFlight = false;
            var waits = new List<float>();
            float end = Time.realtimeSinceStartup + seconds, second = Time.realtimeSinceStartup + 1f, t0 = Time.realtimeSinceStartup;
            var render = new List<float>();
            var loops = new List<float>();
            double sc = 0, ph = 0, an = 0;
            int n = 0;
            float prevRender = 0f;
            List<(string name, ProfilerRecorder rec)> parts = SpikeRecorders();
            GlorifiedBody.Combat.HitEventBus.TimeListeners = System.Environment.GetEnvironmentVariable("GB_FIGHT_HIT_TIMES") == "1";
            double act0 = 0;
            string hits0 = "";
            // The bot's own time in each frame (its render, its power call, its logs and its rows), to tell its cost from the game's.
            var self = System.Diagnostics.Stopwatch.StartNew();
            var logWatch = new System.Diagnostics.Stopwatch();
            double selfMs = 0, prevSelf = 0, prevLog = 0;
            while (Time.realtimeSinceStartup < end)
            {
                // Round 511: the bot's power call and the hit listeners of this frame. The spike line after the next yield reports this
                // frame, so it reads act0 and hits0 (round 517: it read the values of the frame before).
                GlorifiedBody.Combat.HitEventBus.ListenerMs.Clear();
                var actWatch = System.Diagnostics.Stopwatch.StartNew();
                PsychicPowers.TimeParts = GlorifiedBody.Spectacle.WaveSides.TimeParts = GlorifiedBody.Gore.SeveredLimb.TimeParts = true;
                act?.Invoke();
                act0 = actWatch.Elapsed.TotalMilliseconds;
                hits0 = string.Join(", ", GlorifiedBody.Combat.HitEventBus.ListenerMs.Where(p => p.Value >= 1.0).OrderByDescending(p => p.Value).Take(8).Select(p => $"{p.Key} {p.Value:0.0}"));
                if (act0 > SlowCallMs) Debug.Log($"[FightPerf] slow power call {act0:0} ms ({LastKind}), {room.id} {phase} t {Time.realtimeSinceStartup - t0:0.0}: {PsychicPowers.LastParts}; hits: {hits0}; {GlorifiedBody.Gore.SeveredLimb.LastParts}");
                selfMs = self.Elapsed.TotalMilliseconds;
                yield return null;
                prevSelf = selfMs; prevLog = logWatch.Elapsed.TotalMilliseconds;
                self.Restart(); logWatch.Reset();
                Camera cam = Camera.main;
                if (cam == null) continue;
                // The wait for the GPU to finish the render of the frame before (none in sync mode: that render waited at once).
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (inFlight) { pending.WaitForCompletion(); inFlight = false; }
                float wMs = (float)watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                cam.targetTexture = rt;
                cam.Render();
                if (sync)
                {
                    RenderTexture.active = rt;
                    one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                }
                else
                {
                    pending = UnityEngine.Rendering.AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1, null);
                    inFlight = true;
                }
                cam.targetTexture = null;
                float sMs = (float)watch.Elapsed.TotalMilliseconds, rMs = wMs + sMs, lMs = Ms(loop);
                render.Add(rMs);
                waits.Add(wMs);
                loops.Add(lMs);
                // Round 511 (the G18 hitch): the loop of the last frame holds the bot's own render of the frame before it (the
                // coroutine renders inside the loop). The game's part is the loop less that render. A spike of either is logged with
                // its frame number, to match the events of runtime.jsonl.
                float gameMs = lMs - prevRender;
                if (gameMs > SpikeMs)
                {
                    // The parts of that frame (the recorders hold the last finished frame, as the loop does).
                    string top = string.Join(", ", parts.Where(p => p.rec.Valid && p.rec.Count > 0).Select(p => (p.name, ms: p.rec.LastValue / 1e6))
                        .Where(p => p.ms >= 2.0).OrderByDescending(p => p.ms).Take(10).Select(p => $"{p.name} {p.ms:0.0}"));
                    logWatch.Start();
                    Debug.Log($"[FightPerf] spike game {gameMs:0} ms, frame {Time.frameCount - 1}, {room.id} {phase} t {Time.realtimeSinceStartup - t0:0.0}: {top} | the power call {act0:0.0} ms; the bot in that frame {prevSelf:0.0} ms, its logs {prevLog:0.0} ms; hits: {hits0}");
                    logWatch.Stop();
                }
                logWatch.Start();
                if (rMs > SpikeMs) Debug.Log($"[FightPerf] spike bot render {rMs:0} ms (the GPU wait {wMs:0}, the render {sMs:0}), frame {Time.frameCount}, {room.id} {phase} t {Time.realtimeSinceStartup - t0:0.0}");
                logWatch.Stop();
                prevRender = rMs;
                sc += Ms(scripts); ph += Ms(physics); an += Ms(anim); n++;
                if (Time.realtimeSinceStartup < second) continue;
                second += 1f;
                logWatch.Start();
                Row(room, phase, Time.realtimeSinceStartup - t0, cam, render, loops, waits, sc / n, ph / n, an / n, here, draws.LastValue);
                logWatch.Stop();
                render.Clear(); loops.Clear(); waits.Clear(); sc = ph = an = 0; n = 0;
            }
            if (inFlight) pending.WaitForCompletion(); // the request reads rt: it ends before rt goes back to the pool
            RenderTexture.ReleaseTemporary(rt);
            Destroy(one);
            foreach ((string name, ProfilerRecorder rec) in parts) rec.Dispose();
        }

        /// <summary>Round 511 (the G18 hitch): the engine's parts of a frame, as recorders that run without the profiler.</summary>
        private static readonly string[] SpikeMarkers =
        {
            "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "Update.ScriptRunDelayedDynamicFrameRate", "Physics.Simulate",
            "Physics.ProcessReports", "Physics.SyncTransforms", "Animators.Update", "Loading.ReadObject", "Loading.LoadFileHeaders", "File.Read",
            "Instantiate", "Instantiate.Copy", "GC.Collect", "Shader.CreateGPUProgram", "Shader.Parse", "Texture.AwakeFromLoad",
            "Gfx.WaitForPresentOnGfxThread", "PostLateUpdate.FinishFrameRendering", "Camera.Render", "Mesh.UploadMeshData", "MeshSkinning.Update",
            "AudioManager.Update", "ParticleSystem.Update", "Director.ProcessFrame", "UI.Canvas.SendWillRenderCanvases",
        };

        private static Dictionary<string, ProfilerRecorderHandle> markerHandles;

        private static List<(string name, ProfilerRecorder rec)> SpikeRecorders()
        {
            if (markerHandles == null)
            {
                markerHandles = new Dictionary<string, ProfilerRecorderHandle>();
                var all = new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(all);
                foreach (ProfilerRecorderHandle h in all)
                {
                    string n = ProfilerRecorderHandle.GetDescription(h).Name;
                    if (Array.IndexOf(SpikeMarkers, n) >= 0 && !markerHandles.ContainsKey(n)) markerHandles[n] = h;
                }
            }
            var list = new List<(string, ProfilerRecorder)>();
            foreach (KeyValuePair<string, ProfilerRecorderHandle> p in markerHandles)
            {
                ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(p.Value);
                list.Add((p.Key, ProfilerRecorder.StartNew(d.Category, d.Name, 1)));
            }
            return list;
        }

        private const float SpikeMs = 100f;

        /// <summary>The textures, meshes, materials and clips in memory that come from asset files (no clone, no instance).</summary>
        private static HashSet<UnityEngine.Object> LoadedAssets()
        {
            var set = new HashSet<UnityEngine.Object>();
            void Add(IEnumerable<UnityEngine.Object> all)
            {
                foreach (UnityEngine.Object o in all)
                    if (o != null && !string.IsNullOrEmpty(o.name) && !o.name.Contains("(Clone)") && !o.name.Contains("(Instance)")) set.Add(o);
            }
            Add(Resources.FindObjectsOfTypeAll<Texture>());
            Add(Resources.FindObjectsOfTypeAll<Mesh>());
            Add(Resources.FindObjectsOfTypeAll<Material>());
            Add(Resources.FindObjectsOfTypeAll<AudioClip>());
            // Round 525: GB_FIGHT_NEW_ASSETS=all adds every other kind of asset (an animation, a prefab, a profile), not the objects
            // of a scene.
            if (Environment.GetEnvironmentVariable("GB_FIGHT_NEW_ASSETS") == "all")
                foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll<UnityEngine.Object>())
                {
                    if (o == null || o is Texture || o is Mesh || o is Material || o is AudioClip || string.IsNullOrEmpty(o.name)) continue;
                    if (o is Component c && (c.gameObject.scene.IsValid() || c.gameObject.hideFlags != HideFlags.None)) continue;
                    if (o is GameObject g && (g.scene.IsValid() || g.hideFlags != HideFlags.None)) continue;
                    if (o.name.Contains("(Clone)") || o.name.Contains("(Instance)")) continue;
                    set.Add(o);
                }
            return set;
        }

        private static float Ms(ProfilerRecorder r) => r.Valid && r.Count > 0 ? r.LastValue / 1e6f : 0f;

        private void Row(Room room, string phase, float t, Camera cam, List<float> render, List<float> loops, List<float> waits, double scripts, double physics, double anim, SoldierBrain[] here, long draws)
        {
            if (render.Count == 0) return;
            // The game loop holds the bot's own render (the coroutine runs in it): the frame is the loop, the game part is loop - render.
            List<float> frame = loops;
            SoldierBrain[] now = Soldiers(room);
            int awake = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Count(b => !b.isKinematic && !b.IsSleeping());
            int particles = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(p => p.isPlaying && p.particleCount > 0);
            int lights = FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.enabled);
            FixedCamera fc = FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.Current : null;
            string row = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}\t{1}\t{2:0.0}\t{3}\t{4:0.0}\t{5:0.0}\t{6:0.0}\t{7:0.0}\t{8:0.0}\t{9:0.0}\t{10:0.00}\t{11:0.00}\t{12:0.00}\t{13}\t{14}\t{15}\t{16}\t{17}\t{18}\t{19}\t{20:0.0}\t{21:0.0}",
                room.id, phase, t, fc != null ? fc.name : cam.name, frame.Average(), frame.Max(), render.Average(), render.Max(), loops.Average(), loops.Max(),
                scripts, physics, anim, now.Length, now.Count(s => !s.Body.IsDead), awake, particles, lights, draws, FigureSleep.Asleep, waits.Average(), waits.Max());
            rows.AppendLine(row);
            Debug.Log("[FightPerf] " + row.Replace('\t', ' '));
            string movers = KinematicMovers();
            if (movers != "") Debug.Log("[FightPerf] kinematic movers: " + movers);
        }

        private static IEnumerator Shot(string file)
        {
            yield return null;
            Camera cam = Camera.main;
            if (cam == null) yield break;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var shot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(file, shot.EncodeToJPG(88));
            Destroy(shot);
            RenderTexture.ReleaseTemporary(rt);
        }

        /// <summary>The editor profiler over the game loop for some seconds (FightProfile, by reflection: the editor assembly).</summary>
        private IEnumerator Profile(string label, float seconds, Action act)
        {
            // GB_FIGHT_NO_PROFILE=1 (round 477): no profiler. With many objects loaded (the camera tour) the editor profiler crashed
            // in its object dump (Profiler.SetEnabled, signal 11).
            if (Environment.GetEnvironmentVariable("GB_FIGHT_NO_PROFILE") == "1") yield break;
            Type helper = Type.GetType("GlorifiedBody.Editor.Automation.FightProfile, Assembly-CSharp-Editor");
            if (helper == null) { Note("no profiler helper (not an editor run)"); yield break; }
            helper.GetMethod("Begin").Invoke(null, null);
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) { act?.Invoke(); yield return null; }
            prof.Append((string)helper.GetMethod("End").Invoke(null, new object[] { label }));
        }

        private void Finish(bool pass)
        {
            if (finished) return;
            finished = true;
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "fight.tsv"), rows.ToString());
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "profile.tsv"), prof.ToString());
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "playthrough.json"),
                "{\"bot\": \"fight\", \"pass\": " + (pass ? "true" : "false") + ", \"steps\": []}\n");
            Debug.Log($"[FightPerf] step offset on a kinematic body: {StepOffsetOnKinematic} samples (round 502: 0 after the fix)");
            Debug.Log("[FightPerf] done: " + string.Join(" | ", log));
            if (!Application.isEditor) Application.Quit();
        }
    
        /// <summary>
        /// Round 483 (Bruno: the bodies stay, a gameplay mechanic; "set to lower lod, set to static etc whatever to save up resources"):
        /// what still runs on the dead. The ragdoll states, the animators on, the skinned renderers (and how many draw), the bones that
        /// still move, and the scripts still on, by type.
        /// </summary>
        private static readonly System.Reflection.FieldInfo StepOffsetField = typeof(Invector.vCharacterController.AI.vAIMotor)
            .GetField("_useStepOffSet", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        /// <summary>Samples of a figure on a kinematic body with Invector's step offset on (round 502: it must stay 0).</summary>
        private static int StepOffsetOnKinematic;

        /// <summary>Round 483: the figures whose Invector motor runs on a kinematic body (the warning "Setting linear velocity of a kinematic body").</summary>
        private static string KinematicMovers()
        {
            var sb = new StringBuilder();
            foreach (HitReactions f in HitReactions.All)
            {
                if (f == null || !f.TryGetComponent(out Invector.vCharacterController.AI.vAIMotor motor) || !motor.enabled) continue;
                if (!f.TryGetComponent(out Rigidbody rb) || !rb.isKinematic) continue;
                bool dead = f.TryGetComponent(out Health h) && h.IsDead;
                bool stepOn = StepOffsetField != null && (bool)StepOffsetField.GetValue(motor);
                if (stepOn) StepOffsetOnKinematic++;
                string brain = f.TryGetComponent(out SoldierBrain sb2) ? $"{sb2.Current} enabled={sb2.enabled}" : "-";
                string rd = f.TryGetComponent(out EnemyRagdoll r) ? r.Current.ToString() : "-";
                sb.Append($"{f.name} step offset {(stepOn ? "ON" : "off")} dead={dead} ragdoll={rd} brain={brain} fsm={(f.TryGetComponent(out Invector.vCharacterController.AI.FSMBehaviour.vFSMBehaviourController fsm) && fsm.enabled)}; ");
            }
            return sb.ToString();
        }

        private static string BodyAudit()
        {
            var dead = HitReactions.All.Where(f => f != null && f.TryGetComponent(out Health h) && h.IsDead).ToList();
            var scripts = new Dictionary<string, int>();
            var states = new Dictionary<string, int>();
            int animators = 0, skinned = 0, skinnedSeen = 0, dynamicBones = 0, awakeBones = 0, otherBodies = 0;
            foreach (HitReactions f in dead)
            {
                string st = f.TryGetComponent(out EnemyRagdoll rd) ? rd.Current.ToString() : "no ragdoll";
                states[st] = states.TryGetValue(st, out int sc) ? sc + 1 : 1;
                foreach (Behaviour b in f.GetComponentsInChildren<Behaviour>(false))
                {
                    if (b == null || !b.enabled) continue;
                    if (b is Animator) { animators++; continue; }
                    if (!(b is MonoBehaviour)) continue;
                    string n = b.GetType().Name;
                    scripts[n] = scripts.TryGetValue(n, out int c) ? c + 1 : 1;
                }
                foreach (SkinnedMeshRenderer r in f.GetComponentsInChildren<SkinnedMeshRenderer>(false)) { skinned++; if (r.isVisible) skinnedSeen++; }
                foreach (Rigidbody rb in f.GetComponentsInChildren<Rigidbody>(false))
                {
                    if (rb.isKinematic) continue;
                    dynamicBones++;
                    if (!rb.IsSleeping()) awakeBones++;
                }
            }
            // The guns and shields they dropped (free bodies with their cables), not children of the figure any more.
            foreach (GunCable cable in FindObjectsByType<GunCable>(FindObjectsSortMode.None)) if (cable != null && cable.isActiveAndEnabled) otherBodies++;
            (float far, float size) place = BodyRest.CheckPlace(out int placeMeshes);
            return $"at rest {BodyRest.Bodies} bodies, {BodyRest.Meshes} static meshes (over {placeMeshes}: the farthest {place.far:0.00} m from its hips, the largest {place.size:0.00} m), {BodyRest.ScriptsOff} scripts off, {BodyRest.Wakes} wakes, {BodyRest.MergedParts} of them merged into {BodyRest.MergedMeshes} | " +
                   $"{dead.Count} dead ({string.Join(", ", states.Select(p => $"{p.Key} {p.Value}"))}); animators on {animators}; skinned renderers {skinned} ({skinnedSeen} visible); " +
                   $"moving bones {dynamicBones} ({awakeBones} awake); gun cables on {otherBodies}; scripts on: " +
                   string.Join(", ", scripts.OrderByDescending(p => p.Value).Take(30).Select(p => $"{p.Key} {p.Value}"));
        }
}
}
