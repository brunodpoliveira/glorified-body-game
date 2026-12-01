using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The "spin" bot (Bruno, 2026-12-01, round 557: "the animations after they fire make the soldiers twist and turn around themselves
    /// in a very unnatural way"). Act 1, the god cheat on (Health.PlayerGod), Lucy in G2 (the fireteam) and in G18 (the Dining Hall
    /// squad); every few seconds she stands at another spot, so the soldiers fire, move and turn. SpinMeter measures each soldier each
    /// frame (spin.tsv). A close camera at a fixed world angle films each soldier into a ring of frames; at each new flag (and at the
    /// first shot of each soldier, the reference) the frames from 0.5 s before to 1 s after go to shots/spin/&lt;n&gt;_&lt;soldier&gt;_&lt;reason&gt;/.
    /// GB_SPIN_ROOMS (default G2,G18), GB_SPIN_SECONDS (default 45 a room), GB_SPIN_FPS (default 30, the fixed game clock; 0 free).
    /// Batch: tools/unity.sh play Act1 Main_Menu spin 900
    /// </summary>
    public sealed class SpinPlaythrough : MonoBehaviour
    {
        private static bool Requested => string.Equals(BotArgs.Bot, "spin", StringComparison.OrdinalIgnoreCase);

        private const int Size = 320;
        private const int Ring = 60;
        private const int Before = 15, After = 30; // frames around a flag
        private const int MaxDumps = 24; // frame sets in each room

        private SpinMeter meter;
        private readonly List<string> log = new List<string>();
        private readonly Dictionary<SpinMeter.Watch, Queue<(int frame, byte[] jpg)>> rings = new Dictionary<SpinMeter.Watch, Queue<(int, byte[])>>();
        private readonly Dictionary<SpinMeter.Watch, Vector3> views = new Dictionary<SpinMeter.Watch, Vector3>();
        private readonly List<(SpinMeter.Watch w, int frame, string reason, int index)> pending = new List<(SpinMeter.Watch, int, string, int)>();
        private readonly Dictionary<string, float> lastDump = new Dictionary<string, float>();
        private readonly HashSet<SpinMeter.Watch> referenced = new HashSet<SpinMeter.Watch>();
        private readonly HashSet<SpinMeter.Watch> masked = new HashSet<SpinMeter.Watch>();
        private int dumps;
        private Camera cam;
        private RenderTexture rt;
        private Texture2D tex;
        private string shotsDir;
        private bool filming;
        private bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!Requested || FindFirstObjectByType<SpinPlaythrough>() != null) return;
            var go = new GameObject("[SpinBot]");
            DontDestroyOnLoad(go);
            go.AddComponent<SpinPlaythrough>();
        }

        private void Start() => StartCoroutine(Run());

        private void Note(string line)
        {
            log.Add(line);
            Debug.Log("[SpinBot] " + line);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }

        private IEnumerator Run()
        {
            yield return Until(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 30f);
            yield return new WaitForSecondsRealtime(1f);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_spin_bot");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            GameManager.Instance.LoadLevel("Act1");
            yield return Until(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 120f);
            yield return Until(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 60f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null) { Note("no Lucy"); Finish(false); yield break; }
            Health.PlayerGod = true; // the god cheat of round 557: she stands in the fire
            Note("the god cheat is on");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();

            int fps = int.TryParse(Environment.GetEnvironmentVariable("GB_SPIN_FPS"), out int f) ? f : 30;
            float seconds = float.TryParse(Environment.GetEnvironmentVariable("GB_SPIN_SECONDS"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 45f;
            string[] rooms = (Environment.GetEnvironmentVariable("GB_SPIN_ROOMS") ?? "G2,G18").Split(',').Select(r => r.Trim()).Where(r => r.Length > 0).ToArray();
            shotsDir = Path.Combine(BotArgs.RunDirOrData, "shots", "spin");
            Directory.CreateDirectory(shotsDir);
            SetUpCamera();
            meter = SpinMeter.Attach(gameObject, true, AfterMeasure);
            if (fps > 0) Time.captureFramerate = fps;
            Note($"rooms {string.Join(",", rooms)}, {seconds:0} s each, clock {(fps > 0 ? fps + " fps fixed" : "free")}");

            bool any = false;
            foreach (string id in rooms)
            {
                Room room = Room.Of(id);
                if (room == null) { Note($"{id}: no such room"); continue; }
                // Her spots (the test spots of DemoTests and DiningHallTests), and two more 3 m each side on the floor of the room.
                Vector3 start = room.transform.position + (id == "G18" ? new Vector3(36.3f, 0f, 3f) : id == "G2" ? new Vector3(16f, 0f, 1f) : Vector3.zero);
                List<Vector3> spots = new List<Vector3> { start };
                foreach (Vector3 off in new[] { new Vector3(-3f, 0f, 1.5f), new Vector3(2.5f, 0f, -1.5f), new Vector3(-1.5f, 0f, -2f) })
                    if (NavMesh.SamplePosition(start + off, out NavMeshHit hit, 1f, NavMesh.AllAreas) && Room.At(hit.position) == room) spots.Add(hit.position);
                tank.Teleport(start, 90f);
                yield return Until(() => RoomTracker.CurrentId == id, 5f);
                yield return new WaitForSeconds(0.5f);
                meter.Clear();
                rings.Clear();
                views.Clear();
                meter.RoomId = id;
                dumps = 0;
                referenced.Clear();
                lastDump.Clear();
                List<SoldierBrain> here = FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => b != null && !b.Body.IsDead && Room.At(b.transform.position) == room).ToList();
                foreach (SoldierBrain b in here) { meter.Add(b); if (!b.Alerted) b.Alert("spin bot", callOthers: true); }
                Note($"{id}: {here.Count} soldiers: {string.Join(", ", here.Select(b => b.name + "/" + (b.Gun != null ? b.Gun.WeaponKind.ToString() : "-")))}; {spots.Count} spots");
                if (here.Count == 0) continue;
                any = true;
                filming = true;
                float t0 = Time.time;
                int spot = 0;
                float nextMove = t0 + 9f;
                while (Time.time - t0 < seconds)
                {
                    stats.AddShort(-PsychicStats.MaxShort); // no short in the way
                    // Late joiners (the fireteam of G5 comes in): watch them too.
                    foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                        if (b != null && !b.Body.IsDead && Room.At(b.transform.position) == room && !meter.watches.Exists(w => w.brain == b)) { meter.Add(b); Note($"{id}: {b.name} came in at {Time.time - t0:0.0} s"); }
                    if (Time.time >= nextMove && spots.Count > 1)
                    {
                        spot = (spot + 1) % spots.Count;
                        tank.Teleport(spots[spot], 90f + 60f * spot);
                        nextMove = Time.time + 9f;
                    }
                    yield return null;
                }
                filming = false;
                // The dumps of the last second.
                for (int i = 0; i < After + 2; i++) { FlushDumps(force: i == After + 1); yield return null; }
                Note($"{id}: {meter.Summary()}");
            }
            Time.captureFramerate = 0;
            Health.PlayerGod = false;
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "spin.tsv"), meter.rows.ToString());
            Note($"{meter.FlagFrames} flagged soldier-frames, {dumps} frame sets in shots/spin/");
            Finish(any);
        }

        private void SetUpCamera()
        {
            var go = new GameObject("[SpinCam]");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;
            // Only the figures, on a plain grey: no wall, smoke or other room part between the camera and him.
            cam.cullingMask = LayerMask.GetMask("Enemy");
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.32f, 0.33f, 0.35f);
            rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
            tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        }

        /// <summary>After each measured frame: film each soldier into its ring, start the dumps of new flags.</summary>
        private void AfterMeasure()
        {
            if (!filming || meter == null) return;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            foreach (SpinMeter.Watch w in meter.watches)
            {
                if (w.brain == null) continue;
                if (!views.TryGetValue(w, out Vector3 dir))
                {
                    Vector3 toHer = lucy != null ? Vector3.ProjectOnPlane(lucy.transform.position - w.brain.transform.position, Vector3.up) : Vector3.forward;
                    if (toHer.sqrMagnitude < 0.01f) toHer = Vector3.forward;
                    dir = Quaternion.Euler(0f, 40f, 0f) * toHer.normalized; // a fixed world angle: a turn of his reads against the room
                    views[w] = dir;
                }
                if (!masked.Contains(w))
                {
                    masked.Add(w);
                    foreach (Renderer r in w.brain.GetComponentsInChildren<Renderer>()) cam.cullingMask |= 1 << r.gameObject.layer; // his gun too
                    Note($"{w.name}: the close camera draws layers {cam.cullingMask:X}");
                }
                Vector3 chest = w.brain.transform.position + Vector3.up * 1.0f;
                cam.transform.position = w.brain.transform.position + dir * 3.4f + Vector3.up * 2.6f;
                cam.transform.rotation = Quaternion.LookRotation(chest - cam.transform.position, Vector3.up);
                byte[] jpg = Render();
                if (jpg == null) continue;
                if (!rings.TryGetValue(w, out var ring)) rings[w] = ring = new Queue<(int, byte[])>();
                ring.Enqueue((meter.Frame, jpg));
                while (ring.Count > Ring) ring.Dequeue();
            }
            foreach (var (w, reason) in meter.NewFlags)
            {
                string key = w.name + reason;
                if (dumps >= MaxDumps || (lastDump.TryGetValue(key, out float at) && Time.time - at < 4f)) continue;
                lastDump[key] = Time.time;
                pending.Add((w, meter.Frame, reason, ++dumps));
            }
            // The reference: the first shot of each soldier, flagged or not.
            foreach (SpinMeter.Watch w in meter.watches)
                if (w.brain != null && !referenced.Contains(w) && Time.time - w.lastShotTime < 0.0001f && dumps < MaxDumps)
                {
                    referenced.Add(w);
                    pending.Add((w, meter.Frame, "firstshot", ++dumps));
                }
            FlushDumps(false);
        }

        private void FlushDumps(bool force)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var (w, frame, reason, index) = pending[i];
                if (!force && meter.Frame < frame + After) continue;
                pending.RemoveAt(i);
                if (!rings.TryGetValue(w, out var ring)) continue;
                string dir = Path.Combine(shotsDir, $"{meter.RoomId}_{index:00}_{w.name}_{reason}");
                Directory.CreateDirectory(dir);
                int n = 0;
                foreach (var (fr, jpg) in ring)
                    if (fr >= frame - Before && fr <= frame + After) { File.WriteAllBytes(Path.Combine(dir, $"{fr:000000}.jpg"), jpg); n++; }
                File.WriteAllText(Path.Combine(dir, "flag.txt"), $"{meter.RoomId}\t{w.name}\t{reason}\t{frame}\n");
                Note($"frames {index:00}: {w.name} {reason} at frame {frame}, {n} frames");
            }
        }

        private byte[] Render()
        {
            RenderTexture prev = RenderTexture.active;
            try
            {
                var request = new RenderPipeline.StandardRequest();
                if (RenderPipeline.SupportsRenderRequest(cam, request))
                {
                    request.destination = rt;
                    RenderPipeline.SubmitRenderRequest(cam, request);
                }
                else
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                }
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                tex.Apply(false);
                return tex.EncodeToJPG(80);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SpinBot] render: " + e.Message);
                return null;
            }
            finally { RenderTexture.active = prev; }
        }

        private void Finish(bool pass)
        {
            if (finished) return;
            finished = true;
            Health.PlayerGod = false;
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "playthrough.json"),
                "{\"bot\": \"spin\", \"pass\": " + (pass ? "true" : "false") + ", \"steps\": []}\n");
            Debug.Log("[SpinBot] done: " + string.Join(" | ", log));
            if (!Application.isEditor) Application.Quit();
        }
    }
}
