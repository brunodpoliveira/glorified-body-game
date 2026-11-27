using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Characters;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The Guard bot (T70, round 468): the Guard soldier with the laser rifle in LASER TEST, for the eye.
    /// 0. The room's game camera with the Guard on his own spawn (the room as the player sees it).
    /// 1. The idle: Guard_Laser (kind soldier_laser) in the middle of the room, his brain off, the rifle at the low ready, the cable
    ///    from the rifle to the port of his battery pack. Shots from the front, the side, the back and the back right, and close
    ///    shots of the pack port, the rifle plug and the radio. Checks: he faces his forward (the pack behind him), the cable ends on the pack.
    /// 2. The clips of the model (the class prefab with its own controller): idle, walk (Speed 0.5) and run (Speed 1). Checks: the
    ///    state plays the clip and the feet move. Side shots of the walk and the run.
    /// 3. The fight move: his brain on, she stands 12.5 m ahead, he moves on her (Invector's locomotion clips) with the rifle. Checks:
    ///    he moves, the rifle stays in his hands, the cable stays on the pack. Shots.
    /// A white key light and a fill are added for the shots of 1 and 2 (the room is dim on purpose); 3 is in the room's own light.
    /// Shots: shots/guard_&lt;n&gt;_&lt;moment&gt;.png. Active only when BotArgs.Bot == "guard":
    /// tools/unity.sh play LaserTest Main_Menu guard 300
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GuardPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "guard", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<GuardPlaythrough>() != null) return;
            var go = new GameObject("[GuardPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<GuardPlaythrough>();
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
            string line = $"[GuardBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("LaserTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "LaserTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1.5f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Health her = lucy.GetComponentInChildren<Health>();
            her.SetInvulnerable(true);
            GameObject guard = GameObject.Find("Guard_Laser");
            EnemyGun gun = guard != null ? guard.GetComponent<EnemyGun>() : null;
            DummyShooter shooter = guard != null ? guard.GetComponent<DummyShooter>() : null;
            SoldierBrain brain = guard != null ? guard.GetComponent<SoldierBrain>() : null;
            Animator animator = guard != null ? guard.GetComponent<Animator>() : null;
            if (gun == null || shooter == null || brain == null || animator == null) { Record("guard_in_room", false, "no Guard_Laser with a gun (LaserTestSetup, BuildEnemyPrefabs -gbKinds soldier_laser)"); Finish(); yield break; }
            string cls = HoldOffsets.ClassOf(animator);
            Record("guard_in_room", cls == "guard_soldier", $"class {cls}, hold {(gun.HoldEntry != null ? gun.HoldEntry.classId + " " + gun.HoldEntry.weapon : "NONE")}, avatar {animator.avatar?.name}");
            // 0. The room as the player sees it: the room's game camera, the Guard on his own spawn, before the bot moves anything.
            Camera game = Camera.main;
            if (game != null)
            {
                shotIndex++;
                yield return null;
                var hud = new List<Canvas>();
                foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled && c.isRootCanvas) { c.enabled = false; hud.Add(c); }
                try { ShotRenderer.Render(game, Path.Combine(BotArgs.RunDir, "shots", $"guard_{shotIndex:00}_room_game_camera.png"), 1920, 1080, useTargetTexture: true); }
                finally { foreach (Canvas c in hud) if (c != null) c.enabled = true; }
                Vector3 vp = game.WorldToViewportPoint(guard.transform.position + Vector3.up * 1.2f);
                Record("room_game_camera", vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f, $"{game.name}: his chest at the viewport {vp.x:0.00}, {vp.y:0.00}, {vp.z:0.0} m away");
            }
            foreach (DummyShooter other in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) if (other != shooter) other.gameObject.SetActive(false);
            foreach (CivilianBrain other in FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None)) other.gameObject.SetActive(false);

            // 1. The idle, in the middle of the room.
            Hold(guard, brain, shooter, true);
            Place(guard, Vector3.zero, Quaternion.LookRotation(Vector3.back));
            Move(lucy, new Vector3(6.5f, 0f, -6f));
            Renderer[] herLooks = lucy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (Renderer r in herLooks) r.enabled = false;
            List<GameObject> lights = KeyLights();
            // The model only: no lock marker over his head, no room sign behind him.
            GlorifiedBody.Player.LockOnController lockOn = lucy.GetComponentInChildren<GlorifiedBody.Player.LockOnController>();
            if (lockOn != null) lockOn.ShowMarker = false;
            GameObject sign = GameObject.Find("Sign_Key");
            if (sign != null) sign.SetActive(false);
            yield return BotClock.Wait(2.5f); // the cable settles
            Transform t = guard.transform;
            Vector3 chest = t.position + Vector3.up * 1.0f;
            Renderer pack = guard.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "guard_pack");
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips), head = animator.GetBoneTransform(HumanBodyBones.Head);
            float packBehind = pack != null ? Vector3.Dot(pack.bounds.center - hips.position, t.forward) : 0f;
            float muzzleAhead = gun.Muzzle != null ? Vector3.Dot(gun.Muzzle.position - hips.position, t.forward) : 0f;
            Bounds all = new Bounds(t.position, Vector3.zero);
            foreach (Renderer r in guard.GetComponentsInChildren<Renderer>()) if (r is SkinnedMeshRenderer) all.Encapsulate(r.bounds);
            Record("facing", pack != null && packBehind < -0.1f && muzzleAhead > 0.1f,
                $"the pack {-packBehind:0.00} m behind the hips, the muzzle {muzzleAhead:0.00} m ahead (his forward {t.forward.ToString("F2")}); height {all.max.y - t.position.y:0.00} m, head {head.position.y - t.position.y:0.00} m");
            Vector3 hipsOff = Quaternion.Inverse(t.rotation) * (hips.position - t.position);
            Transform lfoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot), rfoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 feetOff = Quaternion.Inverse(t.rotation) * ((lfoot.position + rfoot.position) * 0.5f - t.position);
            Record("on_his_root", new Vector2(feetOff.x, feetOff.z).magnitude < 0.15f && Mathf.Abs(feetOff.y) < 0.15f,
                $"the feet's middle {feetOff.x:0.00} right, {feetOff.z:0.00} forward, {feetOff.y:0.00} up of his root; the hips {hipsOff.x:0.00} right, {hipsOff.z:0.00} forward");
            GunCable cable = gun.Model != null ? gun.Model.GetComponent<GunCable>() : null;
            bool onPack = cable != null && cable.Socket != null && cable.Socket.parent != null && cable.Socket.parent.name == "cable_port";
            float socketToPack = cable != null && cable.Socket != null && pack != null ? Vector3.Distance(pack.bounds.ClosestPoint(cable.Socket.position), cable.Socket.position) : -1f;
            Record("cable_on_pack", onPack && !cable.Released && socketToPack < 0.04f, cable == null ? "no cable" :
                $"socket on {(cable.Socket != null ? cable.Socket.parent.name : "none")}, {socketToPack * 100f:0.0} cm from the pack, {Stretch(cable)}, plug {(cable.Released ? "OUT" : "in")}");
            float d = 3.6f;
            yield return Shot("idle_front", chest + t.forward * d + Vector3.up * 0.1f, chest, 40f);
            yield return Shot("idle_side", chest + t.right * d + Vector3.up * 0.1f, chest, 40f);
            yield return Shot("idle_back", chest - t.forward * d + Vector3.up * 0.1f, chest, 40f);
            yield return Shot("idle_back_right", chest + (-t.forward + t.right).normalized * d + Vector3.up * 0.3f, chest, 40f);
            yield return Shot("idle_three_quarter", chest + (t.forward + t.right * 0.8f).normalized * d + Vector3.up * 0.2f, chest, 40f);
            if (cable != null && cable.Socket != null)
            {
                Vector3 port = cable.Socket.position;
                yield return Shot("port_close", port + (-t.forward * 0.6f + t.right * 0.55f + Vector3.up * 0.2f), port + Vector3.down * 0.15f, 45f);
                yield return Shot("plug_close", cable.Plug.position + (t.right * 0.6f + Vector3.up * 0.15f + t.forward * 0.1f), cable.Plug.position, 45f);
            }
            Renderer radio = guard.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "guard_radio");
            Record("radio", radio != null && Vector3.Dot(radio.bounds.center - hips.position, t.forward) > 0f && Vector3.Dot(radio.bounds.center - hips.position, -t.right) > 0f,
                radio == null ? "no guard_radio mesh" : $"the PRC-152 on his left chest: {Vector3.Dot(radio.bounds.center - hips.position, -t.right):0.00} m left, {Vector3.Dot(radio.bounds.center - hips.position, t.forward):0.00} m ahead of the hips, {radio.bounds.center.y - t.position.y:0.00} m up, size {radio.bounds.size.ToString("F2")}");
            if (radio != null)
                yield return Shot("radio_close", radio.bounds.center + (t.forward * 0.55f - t.right * 0.45f + Vector3.up * 0.1f), radio.bounds.center, 45f);

            // 2. The clips of the model on the class prefab.
            guard.SetActive(false);
            CharacterEntry entry = CharacterCatalog.Load()?.Find("guard_soldier");
            if (entry == null || entry.prefab == null) Record("class_prefab", false, "no guard_soldier in the catalog (CreateCharacterAssets.BuildGuardSoldier)");
            else
            {
                GameObject model = Instantiate(entry.prefab, Vector3.zero, Quaternion.LookRotation(Vector3.back));
                Animator a = model.GetComponentInChildren<Animator>();
                a.applyRootMotion = false;
                foreach (var (label, speed, minFoot) in new[] { ("idle", 0f, 0f), ("walk", 0.5f, 0.25f), ("run", 1f, 0.35f) })
                {
                    a.SetFloat("Speed", speed);
                    yield return BotClock.Wait(0.6f);
                    Transform lf = a.GetBoneTransform(HumanBodyBones.LeftFoot), rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
                    float lo = float.MaxValue, hi = float.MinValue;
                    string clips = string.Join(", ", a.GetCurrentAnimatorClipInfo(0).Where(c => c.weight > 0.05f).Select(c => $"{c.clip.name} {c.weight:0.00}"));
                    float s0 = BotClock.Now;
                    bool shot = false;
                    while (BotClock.Now - s0 < 1.6f)
                    {
                        float stride = Vector3.Dot(lf.position - rf.position, model.transform.forward);
                        lo = Mathf.Min(lo, stride);
                        hi = Mathf.Max(hi, stride);
                        if (!shot && label != "idle" && BotClock.Now - s0 > 0.5f)
                        {
                            shot = true;
                            Vector3 c = model.transform.position + Vector3.up * 1.0f;
                            yield return Shot($"clip_{label}_side", c + model.transform.right * 3.6f, c, 40f);
                        }
                        yield return null;
                    }
                    bool plays = clips.Contains(label) && (hi - lo) >= minFoot;
                    Record($"clip_{label}", plays, $"clips {clips}; the feet's stride swing {hi - lo:0.00} m (at least {minFoot:0.00}), speed {speed:0.0}");
                }
                Destroy(model);
            }
            foreach (GameObject l in lights) Destroy(l);
            foreach (Renderer r in herLooks) if (r != null) r.enabled = true;
            if (sign != null) sign.SetActive(true);

            // 3. The fight move: his brain on, she stands 12.5 m ahead (out of his 10 m range: he moves to a firing spot).
            guard.SetActive(true);
            yield return null;
            Place(guard, new Vector3(0f, 0f, 6f), Quaternion.LookRotation(Vector3.back));
            Move(lucy, new Vector3(0f, 0f, -6.5f));
            Hold(guard, brain, shooter, false);
            brain.Alert("bot", callOthers: false);
            Vector3 from = guard.transform.position;
            float moved = 0f, startedAt = -1f, meanSpeed = 0f;
            bool movingShot = false;
            t0 = BotClock.Now;
            while (BotClock.Now - t0 < 6f)
            {
                Vector3 p = guard.transform.position;
                moved = Vector3.Distance(from, p);
                if (startedAt < 0f && moved > 0.05f) startedAt = BotClock.Now;
                if (startedAt > 0f && BotClock.Now - startedAt > 0.2f) meanSpeed = moved / (BotClock.Now - startedAt); // the mean speed since he set off
                if (!movingShot && moved > 1.0f)
                {
                    movingShot = true;
                    Vector3 c = guard.transform.position + Vector3.up * 1.0f;
                    yield return Shot("fight_move_side", c + guard.transform.right * 3.4f + Vector3.up * 0.3f, c, 45f);
                    yield return Shot("fight_move_back", c - guard.transform.forward * 3.0f + guard.transform.right * 1.2f + Vector3.up * 0.5f, c, 45f);
                }
                if (moved > 2.5f && movingShot) break;
                yield return null;
            }
            bool inHands = gun.Model != null && gun.Model.parent == guard.transform && !gun.Dropped;
            Record("fight_move", moved > 1.0f && inHands && cable != null && !cable.Released,
                $"moved {moved:0.00} m, mean speed {meanSpeed:0.0} m/s (shots included), Invector's {(meanSpeed > 2.5f ? "run" : "walk")}, the rifle in his hands {inHands}, {Stretch(cable)}, plug {(cable != null && cable.Released ? "OUT" : "in")}");
            yield return BotClock.Wait(1.5f);
            yield return Shot("fight_after", guard.transform.position + guard.transform.forward * 3.2f + guard.transform.right * 1.5f + Vector3.up * 1.4f, guard.transform.position + Vector3.up * 1.0f, 45f);
            if (lockOn != null) lockOn.ShowMarker = true;
            Finish();
        }

        /// <summary>His brain and gun off (true) or on (false), as the agent bot holds a figure on its spot.</summary>
        private static void Hold(GameObject guard, SoldierBrain brain, DummyShooter shooter, bool off)
        {
            brain.enabled = !off;
            brain.Body?.Suspend(off);
            shooter.HoldFire = off;
            NavMeshAgent nav = guard.GetComponent<NavMeshAgent>();
            if (nav != null && nav.isOnNavMesh) nav.isStopped = off;
        }

        private static void Place(GameObject guard, Vector3 at, Quaternion turn)
        {
            NavMeshAgent nav = guard.GetComponent<NavMeshAgent>();
            if (nav != null && nav.isOnNavMesh) nav.Warp(at);
            guard.transform.SetPositionAndRotation(at, turn);
            Physics.SyncTransforms();
        }

        private static void Move(GameObject lucy, Vector3 to)
        {
            CharacterController cc = lucy.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            lucy.transform.position = to;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>A white key light from the front left and a weak fill from the back right, for the model shots only.</summary>
        private static List<GameObject> KeyLights()
        {
            var made = new List<GameObject>();
            foreach (var (name, euler, intensity) in new[] { ("[GuardBotKey]", new Vector3(40f, 150f, 0f), 1.3f), ("[GuardBotFill]", new Vector3(25f, -30f, 0f), 0.5f) })
            {
                var go = new GameObject(name);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Directional;
                l.color = new Color(1f, 0.97f, 0.92f);
                l.intensity = intensity;
                l.shadows = LightShadows.Hard;
                go.transform.rotation = Quaternion.Euler(euler);
                made.Add(go);
            }
            return made;
        }

        private static string Stretch(GunCable cable)
        {
            if (cable == null || cable.Joints == null) return "no joints";
            Vector3[] j = cable.Joints;
            float worst = 0f;
            for (int i = 0; i < cable.Links; i++) worst = Mathf.Max(worst, Mathf.Abs(Vector3.Distance(j[i], j[i + 1]) / cable.LinkLength - 1f));
            return $"the worst link stretch {worst * 100f:0.0} %, lowest joint {j.Min(p => p.y):0.00} m";
        }

        private IEnumerator Shot(string moment, Vector3 from, Vector3 at, float fov)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            shotIndex++;
            yield return null; // not WaitForEndOfFrame: it never comes in a batch run
            // No HUD and no lines in these shots: the model only.
            var hidden = new List<Canvas>();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled && c.isRootCanvas) { c.enabled = false; hidden.Add(c); }
            try { ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"guard_{shotIndex:00}_{moment}.png"), useTargetTexture: true); }
            finally { foreach (Canvas c in hidden) if (c != null) c.enabled = true; }
            Destroy(obj);
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"guard\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[GuardBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("guard_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
