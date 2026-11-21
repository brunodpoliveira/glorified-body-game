using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The slap bot (Bruno, 2026-11-21, round 310: "a powerful back-hand slap that ragdolls lucy"). In AI TEST, with only Armour_C
    /// awake, she stands in front of the armour; it draws its free arm back across the chest and slaps her; she flies, lies on the
    /// floor and gets up. Stills of each moment from a camera in front of the armour (her back to it) and one from the room's camera,
    /// and the numbers (the time from the aim to the hit, the damage, the throw, the time down). Then a second slap kills her at 1 HP.
    /// Active only when BotArgs.Bot == "slap": tools/unity.sh play AiTest Main_Menu slap 300 (stills),
    /// tools/unity.sh record AiTest Main_Menu slap 300 (clips).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class SlapPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step
        {
            public string name;
            public bool ok;
            public string detail;
            public float t;
        }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;
        private Transform focus;
        private Vector3 shotFrom, shotAt;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "slap", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<SlapPlaythrough>() != null) return;
            var go = new GameObject("[SlapPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<SlapPlaythrough>();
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
            if (!finished)
            {
                Record("timeout", false, $"bot did not finish in {limit:0}s");
                Finish();
            }
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[SlapBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("AiTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "AiTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Health health = lucy.GetComponentInChildren<Health>();
            TankController tank = lucy.GetComponent<TankController>();
            health.SetInvulnerable(true);
            SoldierBrain armour = GameObject.Find("Armour_C")?.GetComponent<SoldierBrain>();
            if (armour == null) { Record("armour_in_room", false, "no Armour_C (AiTestSetup.BuildAiTest)"); Finish(); yield break; }
            foreach (SoldierBrain b in FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (b != armour) b.gameObject.SetActive(false);
            DummyShooter gun = armour.Gun;
            EnemyGun arm = armour.GetComponent<EnemyGun>();
            Record("the_armour_slaps", gun.Slaps && gun.MeleeKillerId == DummyShooter.SlapKillerId,
                $"{gun.EnemyId}: damage {gun.MeleeDamage:0} range {gun.MeleeRange:0.0} reach {gun.MeleeReach:0.0} killer {gun.MeleeKillerId}");

            // 1. The slap she lives through.
            yield return StandInFront(armour, tank, lucy, 1.6f);
            t0 = BotClock.Now;
            while (!(gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee) && BotClock.Now - t0 < 12f) yield return null;
            if (!gun.HoldsSlot) { Record("the_wind_up", false, "no melee aim in 12 s"); Finish(); yield break; }
            float aimAt = Time.time;
            DevlogClip.Close("slap_lands", focus, t => shotFrom - t.position, Vector3.Distance(shotFrom, shotAt), 0f);
            health.SetInvulnerable(false);
            health.SetHealth(health.MaxHealth);
            float hp = health.CurrentHealth;
            int strikes = gun.MeleeStrikes;
            bool cockShot = false;
            float cocked = float.MinValue;
            while (gun.MeleeStrikes == strikes && Time.time - aimAt < 4f)
            {
                if (arm.SlapArmed) cocked = Mathf.Max(cocked, arm.SlapHandLocal.x);
                if (!cockShot && gun.Current == DummyShooter.State.Telegraph && gun.TelegraphProgress > 0.5f)
                {
                    cockShot = true;
                    yield return Shot("1_wind_up");
                    yield return RoomShot("1_wind_up_room");
                }
                yield return null;
            }
            float timeToHit = Time.time - aimAt;
            Record("the_wind_up", cockShot && cocked > 0.1f, $"armed: the free hand {cocked:0.00} m right of the left shoulder (across the chest); {timeToHit:0.00} s from the aim to the hit, the contact {gun.LastSlapContactDelay:0.000} s after the strike started");
            PlayerKnockdown down = lucy.GetComponent<PlayerKnockdown>();
            float dealt = hp - health.CurrentHealth;
            yield return Shot("2_contact");
            yield return RoomShot("2_contact_room");
            Record("the_slap_lands", down != null && down.IsDown && dealt > 0f,
                $"damage {dealt:0.0} (slap {DummyShooter.SlapDamage:0} by the difficulty), push {gun.LastSlapPush.magnitude:0.0} m/s, line '{armour.GetComponent<Bark>()?.Shown}'");
            if (down == null) { Finish(); yield break; }
            float hitAt = Time.time;
            bool flight = false, floor = false, rising = false;
            while (down.IsDown && Time.time - hitAt < 5f)
            {
                float t = Time.time - hitAt;
                if (!flight && t > 0.2f) { flight = true; yield return Shot("3_follow_through"); yield return RoomShot("3_follow_through_room"); continue; }
                if (!floor && t > 0.95f && down.Current == PlayerKnockdown.Phase.Down) { floor = true; yield return Shot("4_on_the_floor"); yield return RoomShot("4_on_the_floor_room"); continue; }
                if (!rising && down.Current == PlayerKnockdown.Phase.GettingUp && t > 0f)
                {
                    rising = true;
                    yield return BotClock.Wait(PlayerKnockdown.GetUpSeconds * 0.45f);
                    yield return Shot("5_getting_up");
                }
                yield return null;
            }
            yield return BotClock.Wait(0.2f);
            yield return Shot("6_standing");
            Record("she_gets_up", !down.IsDown && tank.enabled && !tank.MovementLocked,
                $"down {down.LastDownSeconds:0.00} s, the hips thrown {down.LastThrowDistance:0.00} m, controls {(tank.enabled && !tank.MovementLocked ? "back" : "off")}");
            yield return DevlogClip.End(0.8f);
            health.SetInvulnerable(true);
            health.SetHealth(health.MaxHealth);
            yield return BotClock.Wait(2.5f);

            // 2. The fatal slap: at 1 HP with no second wind.
            yield return StandInFront(armour, tank, lucy, 1.6f);
            t0 = BotClock.Now;
            while (!(gun.HoldsSlot && gun.CurrentAttack == DummyShooter.Attack.Melee) && BotClock.Now - t0 < 12f) yield return null;
            DevlogClip.Close("slap_kills", focus, t => shotFrom - t.position, Vector3.Distance(shotFrom, shotAt), 0f);
            health.SetSecondWindEnabled(false);
            health.SetInvulnerable(false);
            health.SetHealth(1f);
            strikes = gun.MeleeStrikes;
            t0 = BotClock.Now;
            while (gun.MeleeStrikes == strikes && BotClock.Now - t0 < 4f) yield return null;
            yield return BotClock.Wait(0.5f);
            yield return Shot("7_fatal_fall");
            PlayerDeathFall fall = lucy.GetComponent<PlayerDeathFall>();
            Record("the_fatal_slap", health.IsDead && GlorifiedBody.UI.DeathMenuUI.LastKillerId == DummyShooter.SlapKillerId && fall != null && fall.Fallen,
                $"dead {health.IsDead}, killer '{GlorifiedBody.UI.DeathMenuUI.LastKillerId}', push {(fall != null ? fall.LastPush : 0f):0.0} m/s, line '{armour.GetComponent<Bark>()?.Shown}'");
            yield return DevlogClip.End(1.0f);
            Finish();
        }

        /// <summary>The armour alerted and standing; she stands the distance in front of him, facing him. The stills' camera stands in
        /// front of him past her, a little to his left, so the swing and the throw (to his left) both show.</summary>
        private IEnumerator StandInFront(SoldierBrain armour, TankController tank, GameObject lucy, float distance)
        {
            armour.Alert("sight", callOthers: false);
            float t0 = BotClock.Now;
            while (!(armour.Alerted && !armour.Gun.HoldsSlot) && BotClock.Now - t0 < 10f) yield return null;
            Vector3 f = armour.transform.forward;
            f.y = 0f;
            f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            Vector3 left = Vector3.Cross(f, Vector3.up);
            Vector3 at = armour.transform.position + f * distance;
            tank.Teleport(new Vector3(at.x, lucy.transform.position.y, at.z), Quaternion.LookRotation(-f).eulerAngles.y);
            Vector3 root = armour.transform.position;
            shotAt = root + f * 1.3f + left * 1.3f + Vector3.up * 1.2f;
            shotFrom = root + f * 7.5f + left * 2.2f + Vector3.up * 1.9f;
            if (focus == null) focus = new GameObject("[SlapFocus]").transform;
            focus.position = shotAt;
            yield return BotClock.Wait(0.3f);
        }

        /// <summary>After every LateUpdate of the frame (LateShots, order 10000): the poses of LateUpdate (the slap's arm, the get-up)
        /// are on the bones. The armour's animator updates with the physics, so a still taken in the coroutine showed the raw clip pose.
        /// (WaitForEndOfFrame does not come in the batch editor.)</summary>
        private IEnumerator Shot(string moment)
        {
            Vector3 from = shotFrom, at = shotAt;
            string path = Path.Combine(BotArgs.RunDir, "shots", $"slap_{++shotIndex:00}_{moment}.png");
            yield return LateShots.Take(() =>
            {
                Camera main = Camera.main;
                var obj = new GameObject("[SlapShotCamera]");
                Camera cam = obj.AddComponent<Camera>();
                if (main != null) cam.CopyFrom(main);
                cam.fieldOfView = 45f;
                cam.nearClipPlane = 0.05f;
                obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.enabled = false;
                ShotRenderer.Render(cam, path, 1920, 1080, useTargetTexture: true);
                Destroy(obj);
            });
        }

        /// <summary>The frame of the room's fixed camera (what the player sees).</summary>
        private IEnumerator RoomShot(string moment)
        {
            string path = Path.Combine(BotArgs.RunDir, "shots", $"slap_{++shotIndex:00}_{moment}.png");
            yield return LateShots.Take(() =>
            {
                Camera main = Camera.main;
                if (main != null) ShotRenderer.Render(main, path, 1920, 1080, useTargetTexture: true);
            });
        }

        /// <summary>Runs a still after every other LateUpdate of the frame.</summary>
        [DefaultExecutionOrder(10000)]
        private sealed class LateShots : MonoBehaviour
        {
            private static LateShots instance;
            private Action pending;

            public static IEnumerator Take(Action shot)
            {
                if (instance == null)
                {
                    var go = new GameObject("[SlapLateShots]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<LateShots>();
                }
                instance.pending = shot;
                while (instance.pending != null) yield return null;
            }

            private void LateUpdate()
            {
                if (pending == null) return;
                Action shot = pending;
                pending = null;
                shot();
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"slap\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[SlapBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("slap_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
