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
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The laser bot (2026-11-26): in LASER TEST the laser soldier (soldier_laser) fires four streams at her.
    /// 1. On her: the aim takes the time of every gun, the stream hits her in the frame it starts, it lasts 5 s, and the things
    ///    round her catch fire (the shockwave radius, LaserFire).
    /// 2. The deflect: mk_orzabal and the defend key held at the end of the circle. The dome rises in the frame the stream
    ///    starts; she takes no damage; the two strands go to the sides, never back at him; she slides back; the MK goes.
    /// 3. With no MK: no dome, the stream reaches her.
    /// 4. His brain on: he fights with it.
    /// For 1 to 3 his brain is off and his body held, so the gun alone runs, on his spot (as HumanShieldTests).
    /// Shots: shots/laser_&lt;n&gt;_&lt;moment&gt;.png. Active only when BotArgs.Bot == "laser":
    /// tools/unity.sh play LaserTest Main_Menu laser 300
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class LaserPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step
        {
            public string name;
            public bool ok;
            public string detail;
            public float t;
        }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;
        private VirtualPad pad;
        private PadDriver padDriver;
        private Health herHealth;
        private bool topUp;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "laser", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested) return;
            if (FindFirstObjectByType<LaserPlaythrough>() != null) return;
            var go = new GameObject("[LaserPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<LaserPlaythrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        // She must live through the run: low HP comes back (the hits still count in the stream's own numbers).
        private void LateUpdate()
        {
            if (!topUp || herHealth == null || herHealth.IsDead) return;
            if (herHealth.CurrentHealth < herHealth.MaxHealth * 0.4f) herHealth.SetHealth(herHealth.MaxHealth);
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
            string line = $"[LaserBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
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
            herHealth = lucy.GetComponentInChildren<Health>();
            herHealth.SetInvulnerable(false);
            topUp = true;
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            padDriver = new GameObject("[LaserPad]").AddComponent<PadDriver>();
            DontDestroyOnLoad(padDriver.gameObject);
            padDriver.Pad = pad;

            GameObject soldier = GameObject.Find("Guard_Laser");
            GameObject bystander = GameObject.Find("Guard_Bystander");
            DummyShooter gun = soldier != null ? soldier.GetComponent<DummyShooter>() : null;
            if (gun == null) { Record("figures_in_room", false, "no Guard_Laser with a gun (LaserTestSetup.BuildLaserTest, InvectorEnemyFactory soldier_laser)"); Finish(); yield break; }
            Record("the_laser_rifle", gun.WeaponKind == DummyShooter.Weapon.Laser && DummyShooter.RangedAttackOf(gun.WeaponKind) == DummyShooter.Attack.Stream,
                $"weapon={gun.WeaponKind} muzzle={(gun.MuzzleOverride != null ? gun.MuzzleOverride.name : "stand-in")}");
            SoldierBrain brain = soldier.GetComponent<SoldierBrain>();
            Hold(soldier, brain, true);
            gun.RequireLineOfSight = false;
            gun.HoldFire = false;
            LockOnTargetable soldierTarget = soldier.GetComponent<LockOnTargetable>();
            if (soldierTarget != null) lockOn.SetTarget(soldierTarget);

            // 1. The stream on her.
            float aimStart = -1f, fireAt = -1f;
            t0 = BotClock.Now;
            while (gun.Current != DummyShooter.State.Aiming && BotClock.Now - t0 < 10f) yield return null;
            aimStart = Time.time;
            while (gun.Current != DummyShooter.State.Firing && BotClock.Now - t0 < 15f) yield return null;
            fireAt = Time.time;
            LaserStream stream = gun.Stream;
            float want = DifficultyManager.Instance != null ? DifficultyManager.Instance.AttackSeconds : -1f;
            Record("same_aim_time", stream != null && Mathf.Abs(fireAt - aimStart - want) < 0.12f, $"laser to stream {fireAt - aimStart:0.00} s, every gun {want:0.00} s");
            Record("hits_at_once", stream != null && stream.FirstHitDelay == 0f && stream.HitsOnHer >= 1,
                stream != null ? $"first hit after {stream.FirstHitDelay:0.000} s, hits {stream.HitsOnHer}" : "no stream");
            if (stream == null) { Finish(); yield break; }
            yield return BotClock.Wait(1.2f);
            yield return Shot("stream_on_her");
            yield return Shot("stream_close", Side(lucy.transform, soldier.transform, 3.4f, 1.1f), Mid(lucy.transform, soldier.transform, 0.35f));
            int litBefore = LaserFire.Ignited;
            while (stream.Running && BotClock.Now - t0 < 25f) yield return null;
            float lasted = stream.Elapsed;
            Record("lasts_5_seconds", Mathf.Abs(lasted - LaserStream.Seconds) < 0.1f, $"{lasted:0.00} s, {stream.HitsOnHer} hits, {stream.DamageOnHer:0} HP before the difficulty");
            Record("sets_things_on_fire", LaserFire.Ignited > 0, $"{LaserFire.Ignited} things: {string.Join(", ", LaserFire.IgnitedNames)}; burning now {ThingFire.Burning}");
            yield return BotClock.Wait(0.6f);
            yield return Shot("things_burn");
            yield return Shot("things_burn_close", lucy.transform.position + new Vector3(-3.2f, 2.4f, -3.4f), lucy.transform.position + new Vector3(0.3f, 0.6f, 0.8f));
            herHealth.SetHealth(herHealth.MaxHealth);

            // 2. The deflect: mk_orzabal, the defend key held at the end of the circle.
            pad.Tap(InputManager.GameAction.PowerTelekinesis);
            yield return BotClock.Wait(0.2f);
            stats.FillMk(PowerKind.Telekinesis);
            if (soldierTarget != null) lockOn.SetTarget(soldierTarget);
            LaserDeflect dome = LaserDeflect.Of(lucy);
            int hitsBefore = stream.HitsOnHer;
            int streamsBefore = stream.Streams;
            Health bystanderHealth = bystander != null ? bystander.GetComponentInChildren<Health>() : null;
            float bystanderHp = bystanderHealth != null ? bystanderHealth.CurrentHealth : 0f;
            Vector3 standAt = lucy.transform.position;
            float mk0 = stats.Mk(PowerKind.Telekinesis);
            t0 = BotClock.Now;
            while (!(gun.Current == DummyShooter.State.Telegraph && gun.TelegraphProgress > 0.88f) && BotClock.Now - t0 < 15f) yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, true);
            while (stream.Streams == streamsBefore && BotClock.Now - t0 < 18f) yield return null;
            Record("the_dome_rises_with_the_stream", dome.Up && stream.HitsOnHer == hitsBefore && stream.LastHit == LaserStream.Hit.Dome,
                $"up={dome.Up} hit={stream.LastHit} hits on her {stream.HitsOnHer - hitsBefore} result={powers.LastResult}");
            yield return BotClock.Wait(1.4f);
            yield return Shot("deflect_wide");
            yield return Shot("deflect_side", Side(lucy.transform, soldier.transform, 3.6f, 1.25f, true), dome.Centre + Vector3.down * 0.1f);
            yield return BotClock.Wait(1.2f);
            yield return Shot("deflect_from_behind", lucy.transform.position - (soldier.transform.position - lucy.transform.position).normalized * 3.2f + Vector3.up * 2.1f, dome.Centre);
            while (stream.Running && BotClock.Now - t0 < 30f) yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, false);
            float mkSpent = mk0 - stats.Mk(PowerKind.Telekinesis);
            Record("no_damage_while_bent", stream.HitsOnHer == hitsBefore, $"hits on her {stream.HitsOnHer - hitsBefore}, frames bent {stream.FramesBent}");
            Record("strands_never_back_at_him", stream.FramesBent > 30 && stream.WorstStrandToShooter < 0f && stream.StrandHitsOnShooter == 0,
                $"worst cosine to him {stream.WorstStrandToShooter:0.00}, strand hits on him {stream.StrandHitsOnShooter}, on figures {stream.StrandHitsOnFigures}");
            Record("she_slides_back", dome.Slid > 0.3f && Vector3.Distance(standAt, lucy.transform.position) > 0.3f, $"slid {dome.Slid:0.00} m");
            Record("the_mk_goes", mkSpent >= LaserDeflect.RaiseCost + 10f, $"{mkSpent:0.0} MK for one stream");
            float burnt = bystanderHealth != null ? bystanderHp - bystanderHealth.CurrentHealth : 0f;
            Record("a_strand_burns_a_figure", stream.StrandHitsOnFigures > 0 || burnt > 0f, $"the bystander lost {burnt:0} HP, strand hits {stream.StrandHitsOnFigures}");
            yield return BotClock.Wait(0.5f);
            herHealth.SetHealth(herHealth.MaxHealth);

            // 3. No MK, no dome.
            stats.DebugSetMk(PowerKind.Telekinesis, 0f);
            hitsBefore = stream.HitsOnHer;
            streamsBefore = stream.Streams;
            t0 = BotClock.Now;
            while (!(gun.Current == DummyShooter.State.Telegraph && gun.TelegraphProgress > 0.88f) && BotClock.Now - t0 < 15f) yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, true);
            while (stream.Streams == streamsBefore && BotClock.Now - t0 < 18f) yield return null;
            yield return BotClock.Wait(0.5f);
            Record("no_mk_no_dome", !dome.Up && stream.HitsOnHer > hitsBefore && powers.LastResult == "no_nalcon", $"up={dome.Up} hits {stream.HitsOnHer - hitsBefore} result={powers.LastResult}");
            pad.SetHeld(InputManager.GameAction.Defend, false);
            while (stream.Running && BotClock.Now - t0 < 30f) yield return null;
            herHealth.SetHealth(herHealth.MaxHealth);

            // 4. His brain on: he fights with the stream.
            Hold(soldier, brain, false);
            streamsBefore = stream.Streams;
            t0 = BotClock.Now;
            while (stream.Streams == streamsBefore && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1f);
            Record("he_fights_with_it", stream.Streams > streamsBefore, $"streams {stream.Streams}");
            yield return Shot("in_the_fight");
            Finish();
        }

        // His brain off and his body still (the gun alone runs, on his spot), or both on again.
        private static void Hold(GameObject soldier, SoldierBrain brain, bool hold)
        {
            if (brain != null)
            {
                brain.enabled = !hold;
                brain.Body?.Suspend(hold);
            }
            NavMeshAgent agent = soldier.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh) agent.isStopped = hold;
        }

        // A point to the side of her line to him, at a height (the Akira frame looks from the side).
        private static Vector3 Side(Transform her, Transform him, float away, float height, bool right = true)
        {
            Vector3 line = Vector3.ProjectOnPlane(him.position - her.position, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, line) * (right ? 1f : -1f);
            return her.position + side * away + line * 0.6f + Vector3.up * height;
        }

        private static Vector3 Mid(Transform her, Transform him, float k) => Vector3.Lerp(her.position, him.position, k) + Vector3.up * 1.2f;

        private IEnumerator Shot(string moment, Vector3 from, Vector3 at)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 55f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            yield return Shot(moment, cam);
            Destroy(obj);
        }

        private IEnumerator Shot(string moment, Camera own = null)
        {
            shotIndex++;
            yield return null; // not WaitForEndOfFrame: it never comes in a batch run
            Camera cam = own != null ? own : Camera.main;
            if (cam == null) yield break;
            var canvases = new List<Canvas>();
            if (SubtitleUI.Instance != null) canvases.Add(SubtitleUI.Instance.GetComponent<Canvas>());
            GlorifiedBody.UI.PlayerHud hud = FindFirstObjectByType<GlorifiedBody.UI.PlayerHud>();
            Canvas hudCanvas = hud != null ? hud.GetComponentInChildren<Canvas>() : null;
            if (hudCanvas != null) canvases.Add(hudCanvas);
            var old = canvases.Select(c => (c.renderMode, c.worldCamera, c.planeDistance)).ToList();
            foreach (Canvas c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f;
            }
            Canvas.ForceUpdateCanvases();
            try
            {
                ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"laser_{shotIndex:00}_{moment}.png"), useTargetTexture: true);
            }
            finally
            {
                for (int i = 0; i < canvases.Count; i++)
                {
                    canvases[i].renderMode = old[i].renderMode;
                    canvases[i].worldCamera = old[i].worldCamera;
                    canvases[i].planeDistance = old[i].planeDistance;
                }
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            topUp = false;
            if (padDriver != null) { GameInput.ClearBotSource(padDriver.Pad); Destroy(padDriver.gameObject); }
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"laser\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[LaserBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("laser_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
