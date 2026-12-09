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
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The check of the hybrid's face v3 and her eyes in the cold room W16 (round 642: the face; round 650, Bruno: "Approve, add sprites").
    /// In Act 1: she wakes (Sleeper.Wake: the leap out of the hatch bay), lands and walks. Then she stands still, turned to a game camera
    /// of W16, at about 3.5 m and 6 m from it (the distance from the camera to her head), and the game camera takes a still. The same
    /// with the nearest game camera of the room (the entry camera, 4.2 m out on the ring) at the nearest place it frames. Lit (teal_b),
    /// then broken (every lamp of the room broken: the red emergency light). After each light: 12 s of the editor frame time with her
    /// awake and walking at Lucy (Lucy cannot die). Then: her eyes are off out of W16, and she dies of damage (Sleeper.Fall).
    /// Shots: shots/hybrid_&lt;lit|broken&gt;_&lt;near|far|close&gt;.png; eyes.tsv: the pixel of each eye sprite in each shot.
    /// Active only when BotArgs.Bot == "hybrideyes": tools/unity.sh play Act1 Main_Menu hybrideyes 600
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class HybridEyesPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private const int Width = 1920, Height = 1080;
        private const float FrameSeconds = 12f;
        private readonly List<Step> steps = new List<Step>();
        private readonly StringBuilder eyes = new StringBuilder("shot\tcamera\tdistance_m\teye\tpx\tpy\tin_view\tclear\n");
        private float startTime;
        private bool finished;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "hybrideyes", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<HybridEyesPlaythrough>() != null) return;
            var go = new GameObject("[HybridEyesPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<HybridEyesPlaythrough>();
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
            string line = $"[HybridEyesBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            string shots = Path.Combine(BotArgs.RunDir, "shots");
            Directory.CreateDirectory(shots);
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("Act1");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Act1" || !gm.IsPlaying) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Room w16 = Room.Of("W16");
            ColdTrap trap = FindFirstObjectByType<ColdTrap>(FindObjectsInactive.Include);
            Sleeper hybrid = trap != null ? trap.hybrid : null;
            if (lucy == null || FixedCameraDirector.Instance == null || w16 == null || hybrid == null) { Record("act1", false, $"Lucy {lucy != null}, director {FixedCameraDirector.Instance != null}, W16 {w16 != null}, the hybrid {hybrid != null}"); Finish(); yield break; }
            HybridEyes look = hybrid.GetComponentInChildren<HybridEyes>(true);
            Record("act1", look != null, look != null ? $"the hybrid {hybrid.name} with HybridEyes ({look.sprites.Length} sprites, emission x{look.emission:0.0}, Light components on her: {hybrid.GetComponentsInChildren<Light>(true).Length})" : "the hybrid has no HybridEyes (CreateCharacterAssets.BuildHybrid)");
            if (look == null) { Finish(); yield break; }
            lucy.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            TankController tank = lucy.GetComponent<TankController>();
            LockOnController lockOn = lucy.GetComponentInChildren<LockOnController>();
            if (lockOn != null) lockOn.ShowMarker = false;
            FixedCamera[] cams = FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.cameraName.StartsWith("Cam_W16_")).OrderBy(c => c.cameraName).ToArray();
            // Lucy stands under the ring camera farthest from the hatch bay, so the hybrid has to walk to her after the leap.
            FixedCamera farCam = cams.Where(c => !c.cameraName.Contains("_add")).OrderByDescending(c => Vector3.Distance(c.transform.position, hybrid.transform.position)).FirstOrDefault();
            Vector3 ringFloor = FloorUnder(farCam != null ? farCam.transform.position : w16.Centre);
            tank.Teleport(ringFloor, 0f);
            yield return new WaitForSecondsRealtime(1f);
            Record("in_w16", RoomTracker.CurrentId == "W16", $"Lucy in {RoomTracker.CurrentId}; {cams.Length} game cameras: " + string.Join(", ", cams.Select(c => $"{c.cameraName} {Vector3.Distance(c.transform.position, new Vector3(w16.Centre.x, c.transform.position.y, w16.Centre.z)):0.0} m from the centre")));
            Record("eyes_asleep", look.On, $"asleep in the bay: eyes on {look.On}, the sprites {string.Join("/", look.sprites.Select(s => s.gameObject.activeInHierarchy))}");

            // Wake: the leap to the floor, then the walk at Lucy.
            Animator animator = hybrid.GetComponentInChildren<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : look.anchors[0].parent;
            hybrid.Wake();
            float w0 = Time.time;
            while ((hybrid.Leaping || !hybrid.IsAwake) && Time.time - w0 < 3f) yield return null;
            Vector3 landed = hybrid.transform.position;
            yield return new WaitForSeconds(2.5f);
            float walked = Vector3.Distance(landed, hybrid.transform.position);
            NavMeshAgent agent = hybrid.GetComponent<NavMeshAgent>();
            float toHer = Vector3.Distance(Flat(hybrid.transform.position), Flat(lucy.transform.position));
            Record("wakes_walks", hybrid.IsAwake && hybrid.Hunting && (walked > 0.5f || toHer <= hybrid.reach * 1.2f), $"awake {hybrid.IsAwake}, leapt {Vector3.Distance(hybrid.WokeAt, hybrid.LandedAt):0.00} m to {hybrid.LandedAt.ToString("F2")} (W16 floor at {w16.BaseY:0.00}), then walked {walked:0.00} m in 2.5 s ({toHer:0.0} m from Lucy); Speed {animator.GetFloat("Speed"):0.00}; " +
                $"agent on {agent.enabled}, on the NavMesh {agent.enabled && agent.isOnNavMesh}, path {(agent.enabled && agent.isOnNavMesh ? agent.pathStatus.ToString() : "-")}, {(agent.enabled && agent.isOnNavMesh ? agent.remainingDistance : -1f):0.0} m to go; Lucy at {lucy.transform.position.ToString("F2")}, at door {hybrid.AtDoor}");

            foreach (string light in new[] { "lit", "broken" })
            {
                if (light == "broken")
                {
                    RoomLightMood mood = RoomLightMood.Of(w16);
                    int n = 0;
                    if (mood != null) foreach (BreakableLight b in mood.lamps) if (b != null && !b.IsBroken) { b.Break(b.transform.position, Vector3.down); n++; }
                    yield return new WaitForSeconds(2f);
                    mood?.Break();
                    yield return new WaitForSeconds(0.5f);
                    Record("broken", mood != null && mood.Broken, $"{n} lamps broken; the mood broken {mood != null && mood.Broken}; red lights on {mood?.brokenOnly.Count(l => l != null && l.enabled)}");
                }
                // The stills: she stands, the brain off.
                hybrid.enabled = false;
                if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
                agent.enabled = false;
                animator.SetFloat("Speed", 0f);
                Renderer[] herLooks = lucy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                foreach (Renderer r in herLooks) r.enabled = false;
                bool done = false;
                foreach (FixedCamera cam in cams.Where(c => !c.cameraName.Contains("_add")).OrderBy(c => c.cameraName == "Cam_W16_04" ? 0 : 1))
                {
                    FixedCameraDirector.Instance.Override(cam);
                    yield return null; yield return null;
                    bool nearOk = Place(Camera.main, head, hybrid.transform, w16, 3.5f, false, out Vector3 nAt, out _);
                    bool farOk = Place(Camera.main, head, hybrid.transform, w16, 6f, false, out Vector3 fAt, out _);
                    if (!nearOk || !farOk) continue;
                    yield return Shoot(cam, hybrid.transform, head, look, nAt, $"hybrid_{light}_near", shots);
                    yield return Shoot(cam, hybrid.transform, head, look, fAt, $"hybrid_{light}_far", shots);
                    done = true;
                    break;
                }
                if (!done) Record($"{light}_stills", false, "no W16 camera frames her at 3.5 m and 6 m");
                // The close camera: the game camera of W16 that frames her nearest (her head in the frame).
                FixedCamera close = null; Vector3 cAt = Vector3.zero; float best = float.MaxValue;
                foreach (FixedCamera cam in cams)
                {
                    FixedCameraDirector.Instance.Override(cam);
                    yield return null; yield return null;
                    if (Place(Camera.main, head, hybrid.transform, w16, 0f, true, out Vector3 at, out float got) && got < best) { best = got; close = cam; cAt = at; }
                }
                if (close != null) yield return Shoot(close, hybrid.transform, head, look, cAt, $"hybrid_{light}_close", shots);
                else Record($"{light}_close", false, "no W16 camera frames her head");
                FixedCameraDirector.Instance.Override(null);
                foreach (Renderer r in herLooks) if (r != null) r.enabled = true;

                // The frame time: she walks at Lucy from about 6 m, the game cameras cut as they do in play.
                FixedCamera far = cams[0];
                Vector3 lucyAt = FloorUnder(far.transform.position);
                tank.Teleport(lucyAt, 0f);
                Vector3 from = lucyAt + Flat(w16.Centre - lucyAt).normalized * 4f;
                Vector3 side = Vector3.Cross(Vector3.up, Flat(w16.Centre - lucyAt).normalized);
                Vector3 start = NavMesh.SamplePosition(from + side * 3f, out NavMeshHit sh, 2f, NavMesh.AllAreas) ? sh.position : from;
                hybrid.transform.position = start;
                agent.enabled = true;
                agent.Warp(start);
                hybrid.enabled = true;
                yield return new WaitForSeconds(1f);
                var frames = new List<float>();
                Vector3 p0 = hybrid.transform.position;
                float f0 = Time.realtimeSinceStartup;
                int strikes0 = hybrid.Strikes;
                while (Time.realtimeSinceStartup - f0 < FrameSeconds) { yield return null; frames.Add(Time.unscaledDeltaTime * 1000f); }
                frames.Sort();
                float avg = frames.Average(), p50 = frames[frames.Count / 2], p95 = frames[(int)(frames.Count * 0.95f)], max = frames[frames.Count - 1];
                int slow = frames.Count(f => f > 33.4f);
                Record($"{light}_frame_time", hybrid.IsAwake && hybrid.Hunting, $"{frames.Count} frames in {FrameSeconds:0} s with her awake in W16: mean {avg:0.0} ms ({1000f / avg:0} fps), p50 {p50:0.0}, p95 {p95:0.0}, max {max:0.0} ms, {slow} frames over 33.4 ms; " +
                    $"she walked {Vector3.Distance(p0, hybrid.transform.position):0.0} m and struck {hybrid.Strikes - strikes0} times; camera {FixedCameraDirector.Instance.Current?.cameraName}; eyes on {look.On}");
            }

            // Out of W16 her eyes go off; back in W16 they come on.
            hybrid.enabled = false;
            agent.enabled = false;
            Room other = w16.neighbours.Select(Room.Of).FirstOrDefault(r => r != null);
            if (other != null && NavMesh.SamplePosition(other.Centre, out NavMeshHit oh, 4f, NavMesh.AllAreas) && Room.At(oh.position) != w16)
            {
                Vector3 back = hybrid.transform.position;
                hybrid.transform.position = oh.position;
                yield return new WaitForSeconds(0.6f);
                float emitOut = look.EmissionNow().maxColorComponent;
                bool offOut = !look.On && look.sprites.All(s => !s.gameObject.activeSelf) && emitOut < 0.01f;
                Room outRoom = Room.At(oh.position);
                hybrid.transform.position = back;
                yield return new WaitForSeconds(0.6f);
                float emitIn = look.EmissionNow().maxColorComponent;
                Record("eyes_w16_only", offOut && look.On && emitIn > 1f, $"in {(outRoom != null ? outRoom.id : "no room")}: eyes off {offOut} (emission {emitOut:0.00}); back in W16: on {look.On} (emission {emitIn:0.00})");
            }
            else Record("eyes_w16_only", false, "no neighbour room point to test");

            // She dies of damage where Cam_W16_add0 frames her: she drops where she stands, and her eyes go out (round 653).
            FixedCamera deadCam = cams.FirstOrDefault(c => c.cameraName == "Cam_W16_add0") ?? cams[0];
            FixedCameraDirector.Instance.Override(deadCam);
            yield return null; yield return null;
            Vector3 dieAt = Place(Camera.main, head, hybrid.transform, w16, 3f, false, out Vector3 pAt, out _) ? pAt : hybrid.transform.position;
            hybrid.transform.SetPositionAndRotation(dieAt, Quaternion.LookRotation(Flat(Camera.main.transform.position - dieAt).normalized));
            agent.enabled = true;
            if (NavMesh.SamplePosition(dieAt, out NavMeshHit dh, 2f, NavMesh.AllAreas)) agent.Warp(dh.position);
            hybrid.enabled = true;
            Health hp = hybrid.GetComponent<Health>();
            yield return null;
            float emitAlive = look.EmissionNow().maxColorComponent;
            if (hp != null) hp.TakeDamage(hp.MaxHealth + 1f);
            yield return new WaitForSeconds(0.25f);
            float emitMid = look.EmissionNow().maxColorComponent;
            yield return new WaitForSeconds(0.6f);
            bool fell = hp != null && hp.IsDead && !hybrid.Hunting && (animator == null || !animator.enabled) && hybrid.GetComponentsInChildren<Collider>().All(c => !c.enabled);
            Record("dies", fell, $"health {(hp != null ? hp.CurrentHealth : -1):0}/{(hp != null ? hp.MaxHealth : -1):0}, dead {hp != null && hp.IsDead}, the animator off {animator != null && !animator.enabled}, tilt {hybrid.transform.eulerAngles.x:0}");
            // Round 653: the eyes are out after her death, and nothing turns them on again.
            bool EyesOut(out string how)
            {
                float e = look.EmissionNow().maxColorComponent;
                bool spritesOff = look.sprites.All(t => t == null || !t.gameObject.activeInHierarchy);
                how = $"dark {look.Dark}, on {look.On}, emission {e:0.000}, sprites off {spritesOff}";
                return look.Dark && !look.On && e < 0.001f && spritesOff;
            }
            bool outAtDeath = EyesOut(out string howDeath);
            Record("eyes_out_at_death", outAtDeath && emitAlive > 1f && emitMid > 0.01f && emitMid < emitAlive,
                $"emission alive {emitAlive:0.00}, 0.25 s after the death {emitMid:0.00} (the fade), after 0.85 s: {howDeath}");
            Renderer[] lucyLooks = lucy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (Renderer r in lucyLooks) r.enabled = false;
            yield return new WaitForSeconds(0.4f);
            bool deadShot = ShotRenderer.Render(Camera.main, Path.Combine(shots, "hybrid_dead_close.png"), Width, Height, useTargetTexture: true);
            foreach (Renderer r in lucyLooks) if (r != null) r.enabled = true;
            Record("dead_still", deadShot, $"{deadCam.cameraName}, her body {Vector3.Distance(Camera.main.transform.position, hybrid.transform.position):0.0} m from the camera");
            // Try to turn them on again: out of W16 and back in, the component off and on, the room's light mood at full glow.
            Vector3 bodyAt = hybrid.transform.position;
            if (other != null && NavMesh.SamplePosition(other.Centre, out NavMeshHit oh2, 4f, NavMesh.AllAreas)) { hybrid.transform.position = oh2.position; yield return new WaitForSeconds(0.6f); }
            hybrid.transform.position = bodyAt;
            yield return new WaitForSeconds(0.6f);
            look.enabled = false; yield return null; look.enabled = true;
            yield return new WaitForSeconds(0.6f);
            RoomLightMood moodNow = RoomLightMood.Of(w16);
            var glow = typeof(RoomLightMood).GetMethod("Glow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (moodNow != null && glow != null) glow.Invoke(moodNow, new object[] { 1f });
            yield return new WaitForSeconds(0.3f);
            bool stillOut = EyesOut(out string howAfter);
            if (moodNow != null && glow != null) glow.Invoke(moodNow, new object[] { moodNow.Broken ? moodNow.brokenGlow : moodNow.litGlow });
            Record("eyes_stay_out", stillOut, $"after W11 and back, the component off and on, the W16 mood glow at full (the mood {(moodNow != null && glow != null ? "found" : "missing")}): {howAfter}");
            File.WriteAllText(Path.Combine(BotArgs.RunDir, "eyes.tsv"), eyes.ToString());
            Finish();
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private static Vector3 FloorUnder(Vector3 p) =>
            Physics.Raycast(p, Vector3.down, out RaycastHit hit, 12f, FloorMask(), QueryTriggerInteraction.Ignore) && NavMesh.SamplePosition(hit.point, out NavMeshHit nav, 1f, NavMesh.AllAreas) ? nav.position : p;

        /// <summary>
        /// A floor place of W16 (on the NavMesh, at the room's floor level: not on the machine) where she stands turned to the camera,
        /// her head in the middle 70 % of the frame and in sight, with her head nearest <paramref name="d"/> m from the camera
        /// (<paramref name="nearest"/>: the nearest such place).
        /// </summary>
        private static bool Place(Camera cam, Transform head, Transform body, Room room, float d, bool nearest, out Vector3 at, out float got)
        {
            at = Vector3.zero; got = 0f;
            Vector3 off = Quaternion.Inverse(body.rotation) * (head.position - body.position);
            Vector3 fwd = Flat(cam.transform.forward).normalized;
            float bestErr = float.MaxValue;
            for (float h = 0.6f; h <= 12f; h += 0.2f)
                for (float yaw = -30f; yaw <= 30f; yaw += 6f)
                {
                    Vector3 p = new Vector3(cam.transform.position.x, cam.transform.position.y, cam.transform.position.z) + Quaternion.Euler(0f, yaw, 0f) * fwd * h;
                    if (!NavMesh.SamplePosition(new Vector3(p.x, room.BaseY, p.z), out NavMeshHit nav, 0.3f, NavMesh.AllAreas)) continue;
                    Vector3 floor = nav.position;
                    if (Mathf.Abs(floor.y - room.BaseY) > 0.3f || Room.At(floor) != room) continue;
                    Quaternion face = Quaternion.LookRotation(Flat(cam.transform.position - floor).normalized);
                    Vector3 hd = floor + face * off;
                    Vector3 vp = cam.WorldToViewportPoint(hd);
                    if (vp.z <= 0f || vp.x < 0.15f || vp.x > 0.85f || vp.y < 0.15f || vp.y > 0.85f) continue;
                    if (Physics.Linecast(cam.transform.position, hd, FloorMask(), QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(cam.transform.position, floor + Vector3.up * 0.5f, FloorMask(), QueryTriggerInteraction.Ignore)) continue;
                    float dist = Vector3.Distance(cam.transform.position, hd);
                    float err = nearest ? dist : Mathf.Abs(dist - d) + Mathf.Abs(yaw) * 0.01f;
                    if (err < bestErr) { bestErr = err; at = floor; got = dist; }
                }
            return bestErr < (nearest ? float.MaxValue : 0.6f);
        }

        private IEnumerator Shoot(FixedCamera cam, Transform body, Transform head, HybridEyes look, Vector3 at, string name, string shots)
        {
            Vector3 toCam = Flat(cam.transform.position - at);
            body.SetPositionAndRotation(at, Quaternion.LookRotation(toCam.normalized));
            Physics.SyncTransforms();
            FixedCameraDirector.Instance.Override(cam);
            yield return new WaitForSeconds(0.6f);
            Camera main = Camera.main;
            bool ok = ShotRenderer.Render(main, Path.Combine(shots, name + ".png"), Width, Height, useTargetTexture: true);
            float dist = Vector3.Distance(main.transform.position, head.position);
            var where = new List<string>();
            for (int i = 0; i < look.sprites.Length; i++)
            {
                Transform s = look.sprites[i];
                Vector3 vp = main.WorldToViewportPoint(s.position);
                bool inView = vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;
                bool clear = !Physics.Linecast(main.transform.position, s.position, FloorMask(), QueryTriggerInteraction.Ignore);
                eyes.Append($"{name}\t{cam.cameraName}\t{dist.ToString("0.00", CultureInfo.InvariantCulture)}\t{i}\t{(vp.x * Width).ToString("0", CultureInfo.InvariantCulture)}\t{((1f - vp.y) * Height).ToString("0", CultureInfo.InvariantCulture)}\t{inView}\t{clear}\n");
                where.Add($"eye {i} at px {vp.x * Width:0},{(1f - vp.y) * Height:0} in view {inView} clear {clear} active {s.gameObject.activeInHierarchy}");
            }
            Record(name, ok && look.On, $"{cam.cameraName}, her head {dist:0.00} m from the camera; eyes on {look.On}; " + string.Join("; ", where));
        }

        private static int FloorMask()
        {
            int mask = Physics.DefaultRaycastLayers;
            foreach (string layer in new[] { "Enemy", "Player", "BodyPart", "Debris", "Ignore Raycast" })
                if (LayerMask.NameToLayer(layer) is int n && n >= 0) mask &= ~(1 << n);
            return mask;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"hybrideyes\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDir;
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
                File.WriteAllText(Path.Combine(dir, "eyes.tsv"), eyes.ToString());
            }
            Debug.Log($"[HybridEyesBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("hybrideyes_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
