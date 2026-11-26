using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Spectacle;
using GlorifiedBody.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The cost of the T64 haze on this PC (GTX 1050, 2 GB), Bruno 2026-11-26: "test the haze". In COVER TEST, from the game
    /// camera rendered into a 1920 x 1080 target each frame, no vsync: the frame time with no haze, then with the room full of
    /// haze (every cell of the fight at its cap), then the haze with the T64 effects off. The soldiers stand still, so every
    /// case draws the same room. Bot "haze_perf" (COVER TEST) and "haze_perf_act1" (the G2 concourse of Act 1, from its room
    /// camera that sees the most of its floor). Batch: tools/unity.sh play CoverTest Main_Menu haze_perf 600;
    /// tools/unity.sh play Act1 Main_Menu haze_perf_act1 900
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class HazePerfPlaythrough : MonoBehaviour
    {
        public static bool InAct1 => string.Equals(BotArgs.Bot, "haze_perf_act1", StringComparison.OrdinalIgnoreCase);
        public static bool IsRequested => string.Equals(BotArgs.Bot, "haze_perf", StringComparison.OrdinalIgnoreCase) || InAct1;

        private const int Width = 1920, Height = 1080;
        private const float Seconds = 8f;
        private readonly StringBuilder lines = new StringBuilder();
        private bool finished;
        private RenderTexture target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<HazePerfPlaythrough>() != null) return;
            var go = new GameObject("[HazePerfPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<HazePerfPlaythrough>();
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            float start = Time.realtimeSinceStartup;
            GameManager gm = GameManager.Instance;
            while ((gm == null || !gm.IsInMenu) && Time.realtimeSinceStartup - start < 60f) { gm = GameManager.Instance; yield return null; }
            SpectacleFx.Enabled = true;
            string scene = InAct1 ? "Act1" : "CoverTest";
            gm.LoadLevel(scene);
            while (!(SceneManager.GetActiveScene().name == scene && (gm.IsPlaying || gm.IsCutscene)) && Time.realtimeSinceStartup - start < 180f) yield return null;
            // Act 1 opens with a cutscene: end it, and any reading card, until the game plays.
            float t1 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t1 < 20f)
            {
                if (gm.IsCutscene) gm.EndCutscene();
                else if (gm.IsReading) gm.EndReading();
                if (Time.timeScale <= 0f) Time.timeScale = 1f;
                yield return new WaitForSecondsRealtime(0.25f);
                if (gm.IsPlaying && Time.realtimeSinceStartup - t1 > 3f) break;
            }
            yield return new WaitForSecondsRealtime(2f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            foreach (SoldierBrain s in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)) s.Hold(9999f); // no shot, no move
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            // GB_HAZE_MIPLIMIT=1: every texture one mip lower. A test of the crash of 2026-11-26 05:00 (the GL driver at the
            // first haze draw, with the 2 GB card almost full): with less video memory in use, does the crash go away?
            if (int.TryParse(System.Environment.GetEnvironmentVariable("GB_HAZE_MIPLIMIT"), out int mipLimit) && mipLimit > 0)
            {
                QualitySettings.globalTextureMipmapLimit = mipLimit;
                Log("texture mip limit " + mipLimit);
            }
            GlorifiedBody.Rooms.Room hallRoom = null;
            if (InAct1)
            {
                // The big hard room: the concourse G2, else the Dining Hall G18. Her in its middle, the room camera that sees
                // the most of its floor.
                hallRoom = GlorifiedBody.Rooms.Room.Of("G2") ?? GlorifiedBody.Rooms.Room.Of("G18");
                if (hallRoom == null) { Log("no G2 or G18 room"); Finish(); yield break; }
                Vector3 at = hallRoom.Centre;
                if (UnityEngine.AI.NavMesh.SamplePosition(at, out UnityEngine.AI.NavMeshHit nh, 4f, UnityEngine.AI.NavMesh.AllAreas)) at = nh.position;
                lucy.GetComponent<GlorifiedBody.Player.TankController>().Teleport(at, 0f);
                yield return null;
                GlorifiedBody.Cameras.FixedCamera best = null;
                int bestSeen = -1;
                foreach (GlorifiedBody.Cameras.FixedCamera fc in FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsSortMode.None))
                {
                    if (!hallRoom.Contains(fc.transform.position, 0.5f)) continue;
                    int seen = 0;
                    foreach (Vector3 p in FloorGrid(hallRoom, 2f))
                    {
                        Vector3 d = p + Vector3.up * 1.5f - fc.transform.position;
                        if (Vector3.Angle(fc.transform.forward, d) < 30f && d.magnitude < 25f) seen++;
                    }
                    if (seen > bestSeen) { bestSeen = seen; best = fc; }
                }
                if (best == null) { Log($"no camera in {hallRoom.id}"); Finish(); yield break; }
                GlorifiedBody.Cameras.FixedCameraDirector.Instance.Override(best);
                yield return new WaitForSecondsRealtime(1f);
                Vector4 rc = hallRoom.rect;
                Log($"Act 1 room {hallRoom.id} ({rc.z - rc.x:0.0} x {rc.w - rc.y:0.0} m), camera {best.cameraName} ({bestSeen} floor points in its look)");
            }
            Camera cam = Camera.main;
            target = new RenderTexture(Width, Height, 24);
            cam.targetTexture = target;
            Log($"camera {cam.name}, target {Width}x{Height}, GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB), quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            yield return new WaitForSecondsRealtime(2f);

            yield return Measure("1_no_haze");

            // The room full of haze: puffs over the whole floor the camera sees, until every cell is at its cap or the rig is full.
            Bounds room = RoomBounds();
            if (hallRoom != null)
            {
                Vector4 rc = hallRoom.rect;
                Vector3 o = hallRoom.transform.position;
                room = new Bounds();
                room.SetMinMax(new Vector3(o.x + rc.x, o.y, o.z + rc.y), new Vector3(o.x + rc.z, o.y, o.z + rc.w));
            }
            // The floor is where she stands (run 2: the bounds took the ceiling slab, 3.3 m up, and the haze hung over the roof).
            float floorY = lucy.transform.position.y;
            room.min = new Vector3(room.min.x, floorY, room.min.z);
            room.max = new Vector3(room.max.x, floorY, room.max.z);
            int asked = 0;
            for (int round = 0; round < 6; round++)
                for (float x = room.min.x + 1f; x <= room.max.x - 1f; x += 1.5f)
                    for (float z = room.min.z + 1f; z <= room.max.z - 1f; z += 1.5f)
                    {
                        SpectacleFx.Haze(new Vector3(x, room.min.y + 1.3f, z), 1f, 2);
                        asked += 2;
                    }
            yield return new WaitForSecondsRealtime(1f);
            SpectacleRig rig = SpectacleRig.Get();
            Log($"haze asked {asked}, alive {rig.Haze.Alive} (rig cap {SpectacleRig.HazeCap}), capped {SpectacleFx.HazeCapped}, most in one cell {SpectacleFx.HazeCellMax()}, summed alpha {rig.HazeAlphaSum():0.0}");
            {
                var ps = new ParticleSystem.Particle[rig.Haze.System.particleCount];
                int n = rig.Haze.System.GetParticles(ps);
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
                int inView = 0;
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                float alphaMax = 0f, sizeMean = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = rig.Haze.System.main.simulationSpace == ParticleSystemSimulationSpace.World ? ps[i].position : rig.Haze.System.transform.TransformPoint(ps[i].position);
                    lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                    if (GeometryUtility.TestPlanesAABB(planes, new Bounds(p, Vector3.one))) inView++;
                    alphaMax = Mathf.Max(alphaMax, ps[i].GetCurrentColor(rig.Haze.System).a / 255f);
                    sizeMean += ps[i].GetCurrentSize(rig.Haze.System) / Mathf.Max(1, n);
                }
                Log($"room {room.min} to {room.max}; puffs {n} from {lo} to {hi}, {inView} in the camera's view, max alpha {alphaMax:0.00}, mean size {sizeMean:0.0} m; camera at {cam.transform.position}, culling mask {cam.cullingMask}, haze layer {LayerMask.LayerToName(rig.Haze.System.gameObject.layer)}");
            }
            yield return Measure("2_full_haze");

            // The same haze hidden (its renderer off): the difference is the cost of drawing it.
            var hazeRenderer = rig.Haze.System.GetComponent<ParticleSystemRenderer>();
            hazeRenderer.enabled = false;
            yield return Measure("3_haze_not_drawn");
            hazeRenderer.enabled = true;
            // The still last (run 3: the frame after a 1080p read-back and PNG write took about 200 ms, inside case 2).
            yield return null;
            ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDirOrData, "haze_perf_full.png"), Width, Height, useTargetTexture: true);

            Finish();
        }

        private static IEnumerable<Vector3> FloorGrid(GlorifiedBody.Rooms.Room r, float step)
        {
            Vector3 o = r.transform.position;
            for (float x = r.rect.x + 0.5f; x <= r.rect.z - 0.5f; x += step)
                for (float z = r.rect.y + 0.5f; z <= r.rect.w - 0.5f; z += step)
                    yield return new Vector3(o.x + x, o.y, o.z + z);
        }

        private Bounds RoomBounds()
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || c.gameObject.layer != LayerMask.NameToLayer("Default")) continue;
                if (c.bounds.size.x < 6f || c.bounds.size.z < 6f || c.bounds.size.y > 0.6f) continue; // the floor slabs
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            if (!any) b = new Bounds(Vector3.zero, new Vector3(16f, 0.2f, 16f));
            b.min = new Vector3(b.min.x, b.max.y, b.min.z);
            return b;
        }

        private IEnumerator Measure(string name)
        {
            var cpu = new List<float>();
            var gpu = new List<float>();
            var timings = new FrameTiming[1];
            float t0 = Time.realtimeSinceStartup;
            Camera cam = Camera.main;
            while (Time.realtimeSinceStartup - t0 < Seconds)
            {
                yield return null;
                // A batch editor draws no game view: the camera renders into its 1080p target here, once each frame.
                if (cam != null) { cam.targetTexture = target; cam.Render(); }
                cpu.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0) gpu.Add((float)timings[0].gpuFrameTime);
            }
            cpu.Sort();
            gpu.Sort();
            string g = gpu.Count > 10 ? $"GPU mean {gpu.Average():0.00} ms, p95 {gpu[(int)(gpu.Count * 0.95f)]:0.00} ms" : "GPU time n/a";
            Log($"{name}: {cpu.Count} frames, frame mean {cpu.Average():0.00} ms, median {cpu[cpu.Count / 2]:0.00} ms, p95 {cpu[(int)(cpu.Count * 0.95f)]:0.00} ms, max {cpu[cpu.Count - 1]:0.00} ms ({1000f / cpu.Average():0} fps); {g}");
        }

        private void Log(string line)
        {
            Debug.Log("[HazePerf] " + line);
            lines.Append(line).Append('\n');
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            string dir = BotArgs.RunDir;
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "haze_perf.txt"), lines.ToString());
            string json = "{\n  \"bot\": \"haze_perf\",\n  \"pass\": true,\n  \"steps\": [{\"name\": \"haze_perf\", \"ok\": true, \"t\": 0, \"detail\": \"" +
                          lines.ToString().Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " | ") + "\"}]\n}\n";
            File.WriteAllText(Path.Combine(dir, "playthrough.json"), json);
            Debug.Log("[HazePerf] finished");
        }
    }
}
