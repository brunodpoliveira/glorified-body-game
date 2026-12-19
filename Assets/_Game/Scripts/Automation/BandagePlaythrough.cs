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
    /// TEST ONLY (round 753, T81 L9a bands): the colour test of the white bands (the layout of Leeloo's thermal bandages) on Lucy's
    /// oxblood suit in the real level. In Act 1, at the fixed spots of the black and gold test (camera, position, yaw from
    /// blackgold_spots.tsv), the animator stops and three stills come from the same frame: her current materials (1_now), the oxblood
    /// test materials of Assets/_Game/Characters/Oxblood_Test/ (2_oxblood), and the L9a body of Assets/_Game/Characters/Bandage_Test/
    /// with the oxblood crown (3_l9a). Only the scene instance changes: the prefab, the materials and the textures of the game stay.
    /// Shots: shots/bg_&lt;camera&gt;_&lt;kind&gt;_&lt;look&gt;.png. Active only when BotArgs.Bot == "bandage":
    /// tools/unity.sh play Act1 Main_Menu bandage 1200. Remove with the Bandage_Test folder when the test is done.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class BandagePlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private const int Width = 1920, Height = 1080;
        private const string OxFolder = "Assets/_Game/Characters/Oxblood_Test/", BandFolder = "Assets/_Game/Characters/Bandage_Test/";
        // camera, kind, x, y, z, yaw: the 17 spots on the black and gold sheet (9 play, 8 dark)
        private static readonly string[] Spots =
        {
            "Cam_H1_00 play 27.75 0.02 35.25 109",
            "Cam_H2_02 play 20.75 0.02 35.75 199",
            "Cam_H9_03 play 6.63 0.02 17.25 16",
            "Cam_H9_03 dark 7.63 0.02 17.25 -19",
            "Cam_W2_01 play 3.75 0.02 12.75 115",
            "Cam_W7_00 play 5.75 0.02 1.25 173",
            "Cam_W7_00 dark 6.75 0.02 1.75 195",
            "Cam_W9_00 play 8.25 0.02 -6.25 111",
            "Cam_W9_00 dark 9.75 0.02 -4.25 153",
            "Cam_G5_02 play 29.75 -3.98 -41.25 -131",
            "Cam_G18_nave play 58.25 -3.98 -25.69 95",
            "Cam_G18_entry play 58.75 -3.98 -29.25 104",
            "Cam_W9_01 dark 11.75 0.02 -9.25 -3",
            "Cam_G18_north_aisle dark 66.75 -3.98 -19.05 123",
            "Cam_G5_00 dark 28.25 -3.98 -43.25 43",
            "Cam_G5_03 dark 27.50 -3.98 -38.75 145",
            "Cam_H9_01 dark 2.38 0.02 15.75 42"
        };

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "bandage", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<BandagePlaythrough>() != null) return;
            var go = new GameObject("[BandagePlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<BandagePlaythrough>();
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
            string line = $"[BandageBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private static Material LoadMaterial(string path)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
#else
            return null;
#endif
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            string shots = Path.Combine(BotArgs.RunDirOrData, "shots");
            Directory.CreateDirectory(shots);
            Material oxBody = LoadMaterial(OxFolder + "lucy_bare_oxblood.mat"), oxCrown = LoadMaterial(OxFolder + "lucy_bare_crown_t27_oxblood.mat");
            Material bandBody = LoadMaterial(BandFolder + "lucy_bare_l9a.mat");
            Record("materials", oxBody != null && oxCrown != null && bandBody != null,
                $"oxblood body {(oxBody != null ? oxBody.name : "none")}, crown {(oxCrown != null ? oxCrown.name : "none")}, l9a body {(bandBody != null ? bandBody.name : "none")}");
            if (oxBody == null || oxCrown == null || bandBody == null) { Finish(); yield break; }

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

            // Her renderers and the two swaps (only this scene instance).
            Renderer[] looks = lucy.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToArray();
            var now = new Dictionary<Renderer, Material[]>();
            var ox = new Dictionary<Renderer, Material[]>();
            var band = new Dictionary<Renderer, Material[]>();
            int swapped = 0;
            foreach (Renderer r in looks)
            {
                Material[] cur = r.sharedMaterials;
                var nextOx = new Material[cur.Length];
                var nextBand = new Material[cur.Length];
                bool any = false;
                for (int i = 0; i < cur.Length; i++)
                {
                    string n = cur[i] != null ? cur[i].name.Replace(" (Instance)", "") : "";
                    nextOx[i] = n == "lucy_bare" ? oxBody : n == "lucy_bare_crown_t27" ? oxCrown : cur[i];
                    nextBand[i] = n == "lucy_bare" ? bandBody : n == "lucy_bare_crown_t27" ? oxCrown : cur[i];
                    if (nextOx[i] != cur[i]) { any = true; swapped++; }
                }
                if (!any) continue;
                now[r] = cur;
                ox[r] = nextOx;
                band[r] = nextBand;
            }
            Record("her_look", swapped >= 2, $"{swapped} slots swap on {now.Count} renderers: {string.Join(", ", now.Keys.Select(r => r.name + "[" + string.Join("|", now[r].Select(m => m != null ? m.name : "null")) + "]"))}");
            if (swapped == 0) { Finish(); yield break; }

            Animator animator = lucy.GetComponentInChildren<Animator>();
            var cams = FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(c => c.cameraName).ToDictionary(g => g.Key, g => g.First());
            FixedCameraDirector director = FixedCameraDirector.Instance;
            foreach (string line in Spots)
            {
                string[] f = line.Split(' ');
                string camName = f[0], kind = f[1], spot = camName + "_" + kind;
                Vector3 at = new Vector3(F(f[2]), F(f[3]), F(f[4]));
                float yaw = F(f[5]);
                if (!cams.TryGetValue(camName, out FixedCamera cam)) { Record(spot, false, "no such camera"); continue; }
                if (animator != null) animator.speed = 1f;
                foreach (var kv in now) kv.Key.sharedMaterials = kv.Value;
                tank.Teleport(at, yaw);
                yield return null;
                director.Override(cam);
                yield return new WaitForSecondsRealtime(1.2f); // the room's lights and probes, her idle
                if (animator != null) animator.speed = 0f;
                yield return null;
                yield return null;
                Vector3 got = lucy.transform.position;
                bool a = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"bg_{spot}_1_now.png"), Width, Height, useTargetTexture: true);
                foreach (var kv in ox) kv.Key.sharedMaterials = kv.Value;
                yield return null;
                yield return null;
                bool b = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"bg_{spot}_2_oxblood.png"), Width, Height, useTargetTexture: true);
                foreach (var kv in band) kv.Key.sharedMaterials = kv.Value;
                yield return null;
                yield return null;
                bool c = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"bg_{spot}_3_l9a.png"), Width, Height, useTargetTexture: true);
                foreach (var kv in now) kv.Key.sharedMaterials = kv.Value;
                float off = Vector3.Distance(new Vector3(got.x, 0f, got.z), new Vector3(at.x, 0f, at.z));
                Record(spot, a && b && c && off < 0.2f, $"room {RoomTracker.CurrentId}, asked {at.ToString("F2")}, at {got.ToString("F2")} ({off:0.00} m off), yaw {yaw:0}, camera {(Camera.main != null ? Camera.main.name : "none")}; now {a}, oxblood {b}, l9a {c}");
            }
            if (animator != null) animator.speed = 1f;
            director.Override(null);
            Finish();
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
            sb.Append("{\n  \"bot\": \"bandage\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[BandageBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("bandage_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
