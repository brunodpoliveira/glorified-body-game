using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.DebugTools;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// TEST ONLY (round 723, T81 oxblood): the colour test of Lucy's oxblood latex suit in the real level. In Act 1, for each camera
    /// of GB_OX_CAMS: Lucy stands in the camera's zone at a play distance (her whole body in the frame, the best spot of a 0.5 m grid),
    /// turned 25 degrees off the camera; the animator stops; one still with her current materials (A_white), then one with the test
    /// materials of Assets/_Game/Characters/Oxblood_Test/ on her renderers (B_oxblood). Only the scene instance changes: the prefab, the
    /// materials and the textures of the game stay. Shots: shots/ox_&lt;camera&gt;_A_white.png and _B_oxblood.png.
    /// Active only when BotArgs.Bot == "oxblood": tools/unity.sh play Act1 Main_Menu oxblood 1500
    /// Remove with the Oxblood_Test folder when the test is done.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class OxbloodPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private const int Width = 1920, Height = 1080;
        private const string Folder = "Assets/_Game/Characters/Oxblood_Test/";
        private static readonly string[] DefaultCams =
        {
            "Cam_H1_00", "Cam_H1_01", "Cam_H1_02", "Cam_H2_00", "Cam_H2_01", "Cam_H2_02",
            "Cam_H9_00", "Cam_H9_01", "Cam_H9_02", "Cam_H9_03",
            "Cam_W2_00", "Cam_W2_01", "Cam_W2_02", "Cam_W7_00", "Cam_W7_01",
            "Cam_W9_00", "Cam_W9_01", "Cam_W9_02",
            "Cam_G5_00", "Cam_G5_01", "Cam_G5_02", "Cam_G5_03", "Cam_G5_low_north",
            "Cam_G18_entry", "Cam_G18_nave", "Cam_G18_bar", "Cam_G18_north_aisle",
        };

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "oxblood", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<OxbloodPlaythrough>() != null) return;
            var go = new GameObject("[OxbloodPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<OxbloodPlaythrough>();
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
            if (!finished) { Record("timeout", false, $"bot did not finish in {limit:0}s"); Finish(); }
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[OxbloodBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private static Material LoadMaterial(string file)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(Folder + file);
#else
            return null;
#endif
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            string shots = Path.Combine(BotArgs.RunDirOrData, "shots");
            Directory.CreateDirectory(shots);
            Material oxBody = LoadMaterial("lucy_bare_oxblood.mat"), oxCrown = LoadMaterial("lucy_bare_crown_t27_oxblood.mat");
            Record("materials", oxBody != null && oxCrown != null, $"body {(oxBody != null ? oxBody.name : "none")}, crown {(oxCrown != null ? oxCrown.name : "none")}");
            if (oxBody == null || oxCrown == null) { Finish(); yield break; }

            GameManager gm = GameManager.Instance;
            gm.LoadLevel("Act1");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Act1" || !gm.IsPlaying) && Time.realtimeSinceStartup - t0 < 120f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null || FixedCameraDirector.Instance == null) { Record("act1", false, "no Act 1, no player or no camera director"); Finish(); yield break; }
            float tw = Time.realtimeSinceStartup;
            while (!GlorifiedBody.Story.CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - tw < 5f) yield return null;
            GlorifiedBody.Story.CutscenePlayer.Skip();
            while (GlorifiedBody.Story.CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - tw < 15f) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSecondsRealtime(0.5f);
            ClearTheWay(lucy.transform);
            lucy.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            LockOnController lockOn = lucy.GetComponentInChildren<LockOnController>();
            if (lockOn != null) lockOn.ShowMarker = false;

            // Her renderers and the swap: the current material names to the test materials (only this scene instance).
            Renderer[] looks = lucy.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToArray();
            var now = new Dictionary<Renderer, Material[]>();
            var ox = new Dictionary<Renderer, Material[]>();
            int swapped = 0;
            foreach (Renderer r in looks)
            {
                Material[] cur = r.sharedMaterials;
                var next = new Material[cur.Length];
                bool any = false;
                for (int i = 0; i < cur.Length; i++)
                {
                    string n = cur[i] != null ? cur[i].name.Replace(" (Instance)", "") : "";
                    next[i] = n == "lucy_bare" ? oxBody : n == "lucy_bare_crown_t27" ? oxCrown : cur[i];
                    if (next[i] != cur[i]) { any = true; swapped++; }
                }
                if (!any) continue;
                now[r] = cur;
                ox[r] = next;
            }
            Record("her_look", swapped >= 2, $"{LucyModelName(lucy)}; {swapped} slots swap on {now.Count} renderers: {string.Join(", ", now.Keys.Select(r => r.name + "[" + string.Join("|", now[r].Select(m => m != null ? m.name : "null")) + "]"))}");
            if (swapped == 0) { Finish(); yield break; }

            Animator animator = lucy.GetComponentInChildren<Animator>();
            var cams = FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(c => c.cameraName).ToDictionary(g => g.Key, g => g.First());
            var zones = FindObjectsByType<CameraZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string list = Environment.GetEnvironmentVariable("GB_OX_CAMS");
            string[] wanted = string.IsNullOrEmpty(list) ? DefaultCams : list.Split(',');
            FixedCameraDirector director = FixedCameraDirector.Instance;
            var report = new StringBuilder("camera\troom\tx\ty\tz\tyaw\tdist_m\tvp_x\theight_frac\n");
            foreach (string camName in wanted)
            {
                if (!cams.TryGetValue(camName, out FixedCamera cam)) { Record($"{camName}", false, "no such camera"); continue; }
                string roomId = camName.Substring(4).Split('_')[0];
                Room room = Room.Of(roomId);
                if (room == null) { Record($"{camName}", false, "no room " + roomId); continue; }
                if (animator != null) animator.speed = 1f;
                // The camera first, so its lens frames the spot search.
                tank.Teleport(FreePoint(room, room.Centre), 0f);
                yield return null;
                director.Override(cam);
                yield return null;
                yield return null;
                Camera main = Camera.main;
                Bounds[] areas = zones.Where(z => z.fixedCamera == cam && z.GetComponent<BoxCollider>() != null).Select(z => z.GetComponent<BoxCollider>().bounds).ToArray();
                if (areas.Length == 0) areas = new[] { new Bounds(room.Centre, new Vector3(100f, 20f, 100f)) };
                if (!BestSpot(main, room, areas, out Vector3 at, out float dist, out float vpx, out float frac))
                {
                    Record($"{camName}", false, $"no spot in {areas.Length} zones with her whole body in the frame");
                    continue;
                }
                Vector3 look = main.transform.position - at; look.y = 0f;
                float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + 25f;
                tank.Teleport(at, yaw);
                yield return null;
                director.Override(cam);
                yield return new WaitForSecondsRealtime(1.2f); // the room's lights and probes, her idle
                if (animator != null) animator.speed = 0f;
                yield return null;
                foreach (var kv in now) kv.Key.sharedMaterials = kv.Value;
                yield return null;
                yield return null;
                bool a = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"ox_{camName}_A_white.png"), Width, Height, useTargetTexture: true);
                foreach (var kv in ox) kv.Key.sharedMaterials = kv.Value;
                yield return null;
                yield return null;
                bool b = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"ox_{camName}_B_oxblood.png"), Width, Height, useTargetTexture: true);
                foreach (var kv in now) kv.Key.sharedMaterials = kv.Value;
                report.Append(string.Join("\t", camName, RoomTracker.CurrentId, at.x.ToString("F2", CultureInfo.InvariantCulture), at.y.ToString("F2", CultureInfo.InvariantCulture),
                    at.z.ToString("F2", CultureInfo.InvariantCulture), yaw.ToString("F0", CultureInfo.InvariantCulture), dist.ToString("F1", CultureInfo.InvariantCulture),
                    vpx.ToString("F2", CultureInfo.InvariantCulture), frac.ToString("F2", CultureInfo.InvariantCulture))).Append('\n');
                Record($"{camName}", a && b, $"room {RoomTracker.CurrentId}, at {at.ToString("F2")}, {dist:0.0} m from the lens, her middle at x {vpx:0.00}, her height {frac:0.00} of the frame; white {a}, oxblood {b}");
            }
            if (animator != null) animator.speed = 1f;
            director.Override(null);
            File.WriteAllText(Path.Combine(BotArgs.RunDirOrData, "oxblood_spots.tsv"), report.ToString());
            Finish();
        }

        private static string LucyModelName(GameObject lucy)
        {
            try { return "model " + GlorifiedBody.Characters.LucyModel.Current(lucy); } catch { return "model ?"; }
        }

        /// <summary>The spot of a 0.5 m grid in the camera's zones with her whole body in the frame, nothing between, and the size of a
        /// play view: her height 0.30 to 0.60 of the frame, best at 0.42, near the middle across.</summary>
        private static bool BestSpot(Camera cam, Room room, Bounds[] areas, out Vector3 best, out float bestDist, out float bestVx, out float bestFrac)
        {
            best = Vector3.zero; bestDist = 0f; bestVx = 0f; bestFrac = 0f;
            float bestScore = float.MaxValue;
            int mask = SightMask();
            foreach (Bounds area in areas)
            {
                for (float x = area.min.x + 0.25f; x <= area.max.x; x += 0.5f)
                    for (float z = area.min.z + 0.25f; z <= area.max.z; z += 0.5f)
                    {
                        Vector3 p = new Vector3(x, room.BaseY, z);
                        if (!room.Contains(p, -0.4f)) continue;
                        Vector3 f = Floor(p);
                        if (Mathf.Abs(f.y - room.BaseY) > 0.3f) continue;
                        if (!Free(f)) continue;
                        if (!NavMesh.SamplePosition(f, out NavMeshHit nav, 0.3f, NavMesh.AllAreas)) continue;
                        f = nav.position;
                        Vector3 head = f + Vector3.up * 1.72f, feet = f + Vector3.up * 0.03f, chest = f + Vector3.up * 1.25f, knee = f + Vector3.up * 0.5f;
                        Vector3 vh = cam.WorldToViewportPoint(head), vf = cam.WorldToViewportPoint(feet);
                        if (vh.z <= 0.5f || vf.z <= 0.5f) continue;
                        if (vh.y > 0.93f || vf.y < 0.05f || vh.x < 0.1f || vh.x > 0.9f || vf.x < 0.1f || vf.x > 0.9f) continue;
                        if (Blocked(cam.transform.position, head, mask) || Blocked(cam.transform.position, chest, mask) || Blocked(cam.transform.position, knee, mask)) continue;
                        float frac = vh.y - vf.y;
                        if (frac < 0.22f || frac > 0.7f) continue;
                        float vx = (vh.x + vf.x) * 0.5f;
                        float score = Mathf.Abs(frac - 0.42f) * 4f + Mathf.Abs(vx - 0.5f) * 2f + Mathf.Abs((vh.y + vf.y) * 0.5f - 0.48f);
                        if (score < bestScore)
                        {
                            bestScore = score; best = f; bestDist = Vector3.Distance(cam.transform.position, chest); bestVx = vx; bestFrac = frac;
                        }
                    }
            }
            return bestScore < float.MaxValue;
        }

        private static bool Blocked(Vector3 from, Vector3 to, int mask)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), mask, QueryTriggerInteraction.Ignore))
            {
                Renderer r = hit.collider.GetComponentInParent<Renderer>();
                if (r == null || r.enabled) return true; // a collider with no shown mesh (an invisible wall) does not hide her
            }
            return false;
        }

        private static int SightMask()
        {
            int mask = Physics.DefaultRaycastLayers;
            foreach (string layer in new[] { "Enemy", "Player", "BodyPart", "Debris", "Ignore Raycast" })
                if (LayerMask.NameToLayer(layer) is int n && n >= 0) mask &= ~(1 << n);
            return mask;
        }

        private static Vector3 FreePoint(Room room, Vector3 c)
        {
            for (float r = 0f; r <= 8f; r += 0.4f)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    Vector3 p = new Vector3(c.x + Mathf.Cos(a) * r, room.BaseY, c.z + Mathf.Sin(a) * r);
                    if (!room.Contains(p, -0.4f)) continue;
                    Vector3 f = Floor(p);
                    if (Mathf.Abs(f.y - room.BaseY) > 0.3f) continue;
                    if (Free(f)) return f;
                }
            return Floor(c);
        }

        private static Vector3 Floor(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 8f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) ? hit.point : p;

        private static bool Free(Vector3 p)
        {
            Vector3 f = Floor(p);
            return !Physics.CheckCapsule(f + Vector3.up * 0.4f, f + Vector3.up * 1.5f, 0.35f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
        }

        /// <summary>As Act1Playthrough: the beats done, the figures off, the doors open (no figure or lock in the frames).</summary>
        private void ClearTheWay(Transform lucy)
        {
            int beats = 0, figures = 0, doors = 0;
            foreach (GlorifiedBody.Story.ScriptedSequence seq in FindObjectsByType<GlorifiedBody.Story.ScriptedSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(seq.doneFlag) && !StoryFlags.Has(seq.doneFlag)) { StoryFlags.Raise(seq.doneFlag); beats++; }
            foreach (string flag in new[] { "hold_tube_out", "hold_airlock_open", "hold_h2_runner_out", "hold_h3_open", "hold_h4_release", "g18_breaker_on", "w8_disc_in", "w8_w9_released" }) StoryFlags.Raise(flag);
            foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
                if (agent.transform != lucy && !agent.transform.IsChildOf(lucy)) { agent.gameObject.SetActive(false); figures++; }
            foreach (FireDoor d in FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) { d.Open("bot", true); doors++; }
            foreach (LockedDoor d in FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) { d.Open(true); doors++; }
            foreach (GlassDoor d in FindObjectsByType<GlassDoor>(FindObjectsSortMode.None)) { d.Open(true); doors++; }
            Physics.SyncTransforms();
            Record("clear_the_way", true, $"{beats} beats marked done, {figures} figures off, {doors} doors open");
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"oxblood\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDirOrData;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            Debug.Log($"[OxbloodBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("oxblood_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
