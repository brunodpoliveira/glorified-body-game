using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The gloss test of the T70 Guard (Bruno, 2026-11-26: "is there a way to test screencaps on the demo level to see if metal or
    /// matte is better?"). In Act 1, for each camera of GB_GLOSS_CAMS (default Cam_W5_02, Cam_H7_02, Cam_G2_00): the Guard (kind
    /// soldier_laser, his brain off, the rifle at the low ready) stands where the camera's middle line meets his chest, turned 25
    /// degrees off the camera. Then the same still from the room's game camera, and a closer one from the same side (the faceplate
    /// and the tubes), with each metallic-smoothness map of GB_GLOSS_DIR (A_as_now_ms.png, B_all_matte_ms.png, C_by_material_ms.png)
    /// on his body material. The map goes on the renderer's own material copy: the asset does not change. In the first room, two
    /// shots of his upper back by the hose end (the hole check). Shots: shots/gloss_&lt;room&gt;_&lt;map&gt;_game|close.png.
    /// Active only when BotArgs.Bot == "gloss": tools/unity.sh play Act1 Main_Menu gloss 900
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GlossPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private static readonly string[] Maps = { "A_as_now_ms", "B_all_matte_ms", "C_by_material_ms" };
        private const int Width = 1920, Height = 1080;
        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "gloss", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<GlossPlaythrough>() != null) return;
            var go = new GameObject("[GlossPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<GlossPlaythrough>();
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
            string line = $"[GlossBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            string shots = Path.Combine(BotArgs.RunDir, "shots");
            Directory.CreateDirectory(shots);
            string dir = Environment.GetEnvironmentVariable("GB_GLOSS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "MEGA/glorified/renders/tests/T70_guard_soldier/game/gloss");
            // GB_GLOSS_ASSET=1: no swap, the body keeps the map of its asset (the check after Bruno's pick).
            bool assetOnly = Environment.GetEnvironmentVariable("GB_GLOSS_ASSET") == "1";
            string[] maps = assetOnly ? new[] { "asset" } : Maps;
            var textures = new Dictionary<string, Texture2D>();
            foreach (string m in assetOnly ? new string[0] : Maps)
            {
                string path = Path.Combine(dir, m + ".png");
                if (!File.Exists(path)) { Record("maps", false, "no " + path); Finish(); yield break; }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = m, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                tex.LoadImage(File.ReadAllBytes(path));
                textures[m] = tex;
            }
            Record("maps", true, assetOnly ? "the asset's own map" : string.Join(", ", textures.Values.Select(t => $"{t.name} {t.width}x{t.height} mips {t.mipmapCount}")));

            GameManager gm = GameManager.Instance;
            gm.LoadLevel("Act1");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Act1" || !gm.IsPlaying) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null || FixedCameraDirector.Instance == null) { Record("act1", false, "no Act 1, no player or no camera director"); Finish(); yield break; }
            lucy.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            LockOnController lockOn = lucy.GetComponentInChildren<LockOnController>();
            if (lockOn != null) lockOn.ShowMarker = false;
            var cams = FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(c => c.cameraName).ToDictionary(g => g.Key, g => g.First());
            string list = Environment.GetEnvironmentVariable("GB_GLOSS_CAMS");
            string[] wanted = string.IsNullOrEmpty(list) ? new[] { "Cam_W5_02", "Cam_H7_02", "Cam_G2_00" } : list.Split(',');
            bool first = true;
            foreach (string camName in wanted)
            {
                if (!cams.TryGetValue(camName, out FixedCamera cam)) { Record($"{camName}_camera", false, "no such camera"); continue; }
                string room = camName.StartsWith("Cam_") ? camName.Substring(4).Split('_')[0] : camName;
                if (!Spot(cam.transform, out Vector3 at, out string how) && !Known(camName, out at, ref how)) { Record($"{room}_spot", false, how); continue; }
                // She stands on the floor under the camera (out of the frame), so the room is hers: its lights and its probes.
                Vector3 her = Physics.Raycast(cam.transform.position, Vector3.down, out RaycastHit under, 12f, FloorMask(), QueryTriggerInteraction.Ignore) ? under.point : at;
                Vector3 toGuard = at - her; toGuard.y = 0f;
                tank.Teleport(her + (toGuard.sqrMagnitude > 1e-4f ? toGuard.normalized * 0.3f : Vector3.zero), 0f);
                yield return null;
                Renderer[] herLooks = lucy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                foreach (Renderer r in herLooks) r.enabled = false;
                QuietTheRoom();
                Vector3 look = cam.transform.position - at; look.y = 0f;
                Quaternion facing = Quaternion.LookRotation(look.normalized) * Quaternion.Euler(0f, 25f, 0f);
                if (!PlaceMarker(at, facing, out string why)) { Record($"{room}_guard", false, why); continue; }
                yield return null; // the spawn makes the figure on its first frame
                yield return null;
                GameObject guard = TakeGuard(at, facing, out why);
                if (guard == null) { Record($"{room}_guard", false, why); foreach (Renderer r in herLooks) if (r != null) r.enabled = true; continue; }
                FixedCameraDirector.Instance.Override(cam);
                yield return new WaitForSecondsRealtime(0.3f);
                float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 2.5f) { QuietTheRoom(); yield return null; } // the cable settles
                Renderer body = guard.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "guard_body");
                if (body == null) { Record($"{room}_guard", false, "no guard_body renderer"); Destroy(guard); continue; }
                Material own = body.material; // his own copy: the asset keeps map A
                Animator animator = guard.GetComponent<Animator>();
                Transform chestBone = animator != null ? animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
                Vector3 chest = chestBone != null ? chestBone.position : at + Vector3.up * 1.25f;
                Camera main = Camera.main;
                Vector3 vp = main != null ? main.WorldToViewportPoint(chest) : Vector3.zero;
                bool seen = main != null && vp.z > 0f && vp.x > 0.05f && vp.x < 0.95f && vp.y > 0.05f && vp.y < 0.95f;
                Record($"{room}_guard", seen, $"{how}; at {at.ToString("F2")}, {Vector3.Distance(cam.transform.position, chest):0.0} m from {camName}, his chest at the viewport {vp.x:0.00}, {vp.y:0.00}; reflection probes in reach {ProbesNear(chest)}");
                Vector3 side = (cam.transform.position - chest).normalized;
                foreach (string m in maps)
                {
                    if (!assetOnly) own.SetTexture("_MetallicGlossMap", textures[m]);
                    yield return null;
                    yield return null;
                    string tag = assetOnly ? "asset" : m.Substring(0, 1);
                    bool a = ShotRenderer.Render(Camera.main, Path.Combine(shots, $"gloss_{room}_{tag}_game.png"), Width, Height, useTargetTexture: true);
                    Vector3 target = chest + Vector3.up * 0.2f;
                    bool b = OwnShot(main, target + side * 2.3f, target, 38f, Path.Combine(shots, $"gloss_{room}_{tag}_close.png"));
                    Texture used = own.GetTexture("_MetallicGlossMap");
                    string usedName = used != null ? used.name : "none";
                    Record($"{room}_{tag}", a && b, $"map {usedName} on {own.name}; game still {a}, close still {b}");
                }
                if (first)
                {
                    // The hole check: his upper back by the hose end, with the map of now.
                    if (!assetOnly) own.SetTexture("_MetallicGlossMap", textures[Maps[0]]);
                    Renderer pack = guard.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "guard_pack");
                    Transform gt = guard.transform;
                    Vector3 top = pack != null ? new Vector3(pack.bounds.center.x, pack.bounds.max.y, pack.bounds.center.z) : chest - gt.forward * 0.25f;
                    Vector3 hoseEnd = top - gt.right * 0.06f + Vector3.up * 0.03f;
                    OwnShot(main, hoseEnd + (-gt.forward * 0.55f - gt.right * 0.45f + Vector3.up * 0.35f), hoseEnd, 40f, Path.Combine(shots, $"gloss_{room}_back_hose_left.png"));
                    OwnShot(main, hoseEnd + (-gt.forward * 0.75f + Vector3.up * 0.1f), hoseEnd - Vector3.up * 0.08f, 40f, Path.Combine(shots, $"gloss_{room}_back_hose_behind.png"));
                    OwnShot(main, hoseEnd + (-gt.right * 0.6f + Vector3.up * 0.05f - gt.forward * 0.05f), hoseEnd - gt.forward * 0.05f, 40f, Path.Combine(shots, $"gloss_{room}_back_hose_side.png"));
                    // The same two views with the pack and the hose hidden and a lamp at the camera: where the open edges of the body are.
                    Renderer[] parts = guard.GetComponentsInChildren<Renderer>().Where(r => r.name == "guard_pack" || r.name == "guard_hose" || r.transform.IsChildOf(pack != null ? pack.transform : gt) && r.name == "Collar").ToArray();
                    foreach (Renderer r in parts) r.enabled = false;
                    var lamp = new GameObject("[GlossLamp]").AddComponent<Light>();
                    lamp.type = LightType.Point; lamp.range = 3f; lamp.intensity = 2.5f; lamp.shadows = LightShadows.None;
                    Vector3 v1 = hoseEnd + (-gt.forward * 0.75f + Vector3.up * 0.1f);
                    lamp.transform.position = v1;
                    OwnShot(main, v1, hoseEnd - Vector3.up * 0.08f, 40f, Path.Combine(shots, $"gloss_{room}_back_no_pack_behind.png"));
                    Vector3 v2 = hoseEnd + (-gt.forward * 0.55f - gt.right * 0.45f + Vector3.up * 0.35f);
                    lamp.transform.position = v2;
                    OwnShot(main, v2, hoseEnd, 40f, Path.Combine(shots, $"gloss_{room}_back_no_pack_left.png"));
                    Destroy(lamp.gameObject);
                    foreach (Renderer r in parts) r.enabled = true;
                    first = false;
                }
                FixedCameraDirector.Instance.Override(null);
                Destroy(own);
                Destroy(guard);
                foreach (Renderer r in herLooks) if (r != null) r.enabled = true;
                yield return null;
            }
            Finish();
        }

        /// <summary>Where the camera's middle line is at chest height over a floor he can stand on, with nothing between.</summary>
        private static bool Spot(Transform cam, out Vector3 at, out string how)
        {
            at = Vector3.zero;
            int mask = FloorMask();
            Vector3 dir = cam.forward;
            for (float d = 2.5f; d < 16f; d += 0.2f)
            {
                Vector3 p = cam.position + dir * d;
                if (!Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out RaycastHit floor, 3f, mask, QueryTriggerInteraction.Ignore)) continue;
                float h = p.y - floor.point.y;
                if (h < 1.0f || h > 1.5f) continue;
                if (!NavMesh.SamplePosition(floor.point, out NavMeshHit nav, 0.4f, NavMesh.AllAreas)) continue;
                Vector3 chest = nav.position + Vector3.up * 1.25f;
                if (Physics.Linecast(cam.position, chest, mask, QueryTriggerInteraction.Ignore)) continue;
                at = nav.position;
                how = $"the middle line of the camera at {d:0.0} m, {h:0.00} m over the floor";
                return true;
            }
            how = "no floor at chest height on the camera's middle line from 2.5 to 16 m";
            return false;
        }

        /// <summary>Her places in Bruno's review frames (Act1Playthrough.Review290), seen by these cameras.</summary>
        private static readonly Dictionary<string, Vector3> KnownSpots = new Dictionary<string, Vector3>
        {
            ["Cam_W5_02"] = new Vector3(1.57f, 0.08f, 6.72f), ["Cam_W4_01"] = new Vector3(20.60f, 0.08f, 16.98f),
            ["Cam_W14_00"] = new Vector3(-6.94f, 0.08f, 13.01f), ["Cam_H7_02"] = new Vector3(7.36f, 0.08f, 26.49f),
        };

        private static bool Known(string camName, out Vector3 at, ref string how)
        {
            at = Vector3.zero;
            if (!KnownSpots.TryGetValue(camName, out Vector3 p)) return false;
            at = NavMesh.SamplePosition(p, out NavMeshHit nav, 0.5f, NavMesh.AllAreas) ? nav.position : p;
            how += $"; her place in Bruno's review frame for {camName} instead";
            return true;
        }

        private static int FloorMask()
        {
            int mask = Physics.DefaultRaycastLayers;
            foreach (string layer in new[] { "Enemy", "Player", "BodyPart", "Debris", "Ignore Raycast" })
                if (LayerMask.NameToLayer(layer) is int n && n >= 0) mask &= ~(1 << n);
            return mask;
        }

        private static int ProbesNear(Vector3 p) => FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Count(r => r.enabled && r.bounds.Contains(p));

        /// <summary>No other figure in the frame: every other armed or unarmed figure goes for the test.</summary>
        private static void QuietTheRoom()
        {
            foreach (DummyShooter s in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None))
                if (!s.name.StartsWith("Gloss_")) s.gameObject.SetActive(false);
            foreach (CivilianBrain c in FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
        }

        private const string Label = "Gloss_Guard";

        private static bool PlaceMarker(Vector3 at, Quaternion facing, out string why)
        {
            why = "";
            if (Resources.Load<GameObject>(EnemySpawn.Folder + "soldier_laser") == null) { why = "no soldier_laser prefab (BuildEnemyPrefabs)"; return false; }
            var marker = new GameObject(Label);
            marker.SetActive(false);
            marker.transform.SetPositionAndRotation(at, facing);
            marker.AddComponent<EnemySpawn>().kind = "soldier_laser";
            marker.SetActive(true); // the figure takes the marker's place and name
            return true;
        }

        private static GameObject TakeGuard(Vector3 at, Quaternion facing, out string why)
        {
            why = "";
            GameObject guard = GameObject.Find(Label);
            if (guard == null || guard.GetComponent<SoldierBrain>() == null) { why = "the spawn made no figure"; return null; }
            SoldierBrain brain = guard.GetComponent<SoldierBrain>();
            brain.enabled = false;
            brain.Body?.Suspend(true);
            DummyShooter shooter = guard.GetComponent<DummyShooter>();
            if (shooter != null) shooter.HoldFire = true;
            NavMeshAgent nav = guard.GetComponent<NavMeshAgent>();
            if (nav != null && nav.isOnNavMesh) { nav.Warp(at); nav.isStopped = true; }
            guard.transform.SetPositionAndRotation(at, facing);
            Physics.SyncTransforms();
            return guard;
        }

        private static bool OwnShot(Camera main, Vector3 from, Vector3 at, float fov, string path)
        {
            var obj = new GameObject("[GlossCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            bool ok = ShotRenderer.Render(cam, path, Width, Height, useTargetTexture: true);
            Destroy(obj);
            return ok;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"gloss\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDir;
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            }
            Debug.Log($"[GlossBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("gloss_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
