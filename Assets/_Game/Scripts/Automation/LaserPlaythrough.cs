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

        private DummyShooter freeGun;

        private void Update()
        {
            if (freeGun != null) freeGun.HoldFire = false;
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

            // The film (tools/unity.sh record, 2026-11-26): the first stream and the deflect, from her side, with the game's sound.
            bool filming = FrameRecorder.Enabled;
            Camera film = null;
            AudioCapture sound = null;
            if (filming)
            {
                film = new GameObject("[LaserFilm]").AddComponent<Camera>();
                if (Camera.main != null) film.CopyFrom(Camera.main);
                film.enabled = false;
                film.fieldOfView = 50f;
                Vector3 eye = Side(lucy.transform, soldier.transform, 5.2f, 1.9f);
                film.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Mid(lucy.transform, soldier.transform, 0.5f) - eye));
                FrameRecorder.CameraProvider = () => film;
                FrameRecorder.Ensure().Begin("laser_fight");
                sound = AudioCapture.Ensure();
                sound.Begin(Path.Combine(BotArgs.RunDir, "frames", "laser_fight.wav"));
            }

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

            // 2. The deflect: mk_orzabal, the defend key held near the end of the circle, before the parry window (a press
            // inside it is the free parry, 2026-12-02; this step shows the paid deflect, its slide and its MK).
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
            while (!(gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire < Parry.Window + 0.2f) && BotClock.Now - t0 < 15f) yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, true);
            while (stream.Streams == streamsBefore && BotClock.Now - t0 < 18f) yield return null;
            Record("the_dome_rises_with_the_stream", dome.Up && stream.HitsOnHer == hitsBefore && stream.LastHit == LaserStream.Hit.Dome,
                $"up={dome.Up} hit={stream.LastHit} hits on her {stream.HitsOnHer - hitsBefore} result={powers.LastResult}");
            var path = new StrandPath();
            if (bystander != null) StartCoroutine(SampleStrands(path, stream, dome, bystander.transform, gun));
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
            Record("strand_path", true, "INFORMATION ONLY: " + path.Summary());
            if (filming)
            {
                FrameRecorder.Instance?.End();
                sound.End();
                FrameRecorder.CameraProvider = null;
                Destroy(film.gameObject);
                Record("film", true, string.Format(System.Globalization.CultureInfo.InvariantCulture, "INFORMATION ONLY: {0:0.0} s of the game's sound, peak {1:0.000}", sound.Seconds, sound.Peak));
            }
            yield return BotClock.Wait(0.5f);
            herHealth.SetHealth(herHealth.MaxHealth);

            // 3. No MK, no dome.
            // His gun stays free while his brain is off (2026-11-26, the T70 Guard): when the strand burns the bystander to death,
            // SoldierBrain.Shock holds him (HoldFire), and only his brain, which is off here, lets go after the shock's 2 s. The
            // death can come in this step (the burn), so the bot frees the gun on every frame of it (Update).
            Hold(soldier, brain, true);
            freeGun = gun;
            stats.DebugSetMk(PowerKind.Telekinesis, 0f);
            hitsBefore = stream.HitsOnHer;
            streamsBefore = stream.Streams;
            t0 = BotClock.Now;
            while (!(gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire < Parry.Window + 0.2f) && BotClock.Now - t0 < 15f) yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, true);
            while (stream.Streams == streamsBefore && BotClock.Now - t0 < 18f) yield return null;
            yield return BotClock.Wait(0.5f);
            Record("no_mk_no_dome", !dome.Up && stream.HitsOnHer > hitsBefore && powers.LastResult == "no_nalcon", $"up={dome.Up} hits {stream.HitsOnHer - hitsBefore} result={powers.LastResult}");
            pad.SetHeld(InputManager.GameAction.Defend, false);
            while (stream.Running && BotClock.Now - t0 < 30f) yield return null;
            herHealth.SetHealth(herHealth.MaxHealth);

            // 4. His brain on: he fights with the stream.
            freeGun = null;
            Hold(soldier, brain, false);
            streamsBefore = stream.Streams;
            t0 = BotClock.Now;
            while (stream.Streams == streamsBefore && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1f);
            Record("he_fights_with_it", stream.Streams > streamsBefore, $"streams {stream.Streams}");
            // The T71 sounds played (Bruno's picks): the power-up, the hum, the burn on a surface, a burning figure, the dome.
            string[] keys = { LaserStream.StartSfx, LaserStream.HumSfx, LaserStream.BurnSfx, GlorifiedBody.Audio.Sfx.BurnLoop, LaserDeflect.DeflectSfx };
            Record("the_sounds_play", keys.All(k => GlorifiedBody.Audio.GameAudio.PlayedCount(k) > 0),
                string.Join(", ", keys.Select(k => $"{k} {GlorifiedBody.Audio.GameAudio.PlayedCount(k)}")));
            yield return Shot("in_the_fight");
            Finish();
        }

        /// <summary>Where the strands pass the bystander, over the frames of a deflect (the cause of a miss or a kill).</summary>
        private sealed class StrandPath
        {
            public int frames, onHim;
            public float t0;
            public float missMin = float.MaxValue, missMax, heightMin = float.MaxValue, heightMax = float.MinValue;
            public float contactMin = float.MaxValue, contactMax = float.MinValue, muzzle, slideFrom = float.NaN, slideTo;
            public Vector3 firstNear, lastNear, firstWay, lastWay, him;
            public readonly System.Collections.Generic.List<string> track = new System.Collections.Generic.List<string>();
            public string Summary() => frames == 0 ? "no bent frames" : string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} frames; the nearer strand passes {1:0.00} to {2:0.00} m beside his axis, at {3:0.00} to {4:0.00} m high (his body 0 to 1.8 m, radius 0.3 m); " +
                "inside his body {5} frames; the dome contact {6:0.00} to {7:0.00} m high; the muzzle {8:0.00} m high; her z {9:0.00} to {10:0.00}; " +
                "him at ({11:0.00}, {12:0.00}); the strand's nearest point to him first ({13:0.00}, {14:0.00}) way ({15:0.00}, {16:0.00}), last ({17:0.00}, {18:0.00}) way ({19:0.00}, {20:0.00})",
                frames, missMin, missMax, heightMin, heightMax, onHim, contactMin, contactMax, muzzle, slideFrom, slideTo,
                him.x, him.z, firstNear.x, firstNear.z, firstWay.x, firstWay.z, lastNear.x, lastNear.z, lastWay.x, lastWay.z)
                + "; track (t s: her z, the strand's side offset from his spawn, m): " + string.Join(" ", track);
        }

        private static IEnumerator SampleStrands(StrandPath path, LaserStream stream, LaserDeflect dome, Transform him, DummyShooter gun)
        {
            int seen = stream.FramesBent;
            while (stream.Running)
            {
                yield return null;
                if (stream.FramesBent == seen) continue;
                seen = stream.FramesBent;
                Vector3 from = dome.LastContact, axis = him.position;
                float bestMiss = float.MaxValue, bestHeight = 0f;
                Vector3 bestPoint = Vector3.zero, bestWay = Vector3.zero;
                foreach (Vector3 way in new[] { stream.LastStrandOutA, stream.LastStrandOutB })
                {
                    Vector2 flat = new Vector2(way.x, way.z);
                    if (flat.sqrMagnitude < 1e-6f) continue;
                    Vector2 to = new Vector2(axis.x - from.x, axis.z - from.z);
                    float along = Vector2.Dot(to, flat) / flat.sqrMagnitude; // the ray's step where it is nearest his axis
                    if (along <= 0f) continue;
                    Vector3 p = from + way * along;
                    float miss = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(axis.x, axis.z));
                    if (miss < bestMiss) { bestMiss = miss; bestHeight = p.y - axis.y; bestPoint = p; bestWay = way; }
                }
                if (bestMiss == float.MaxValue) continue;
                if (path.frames == 0) { path.firstNear = bestPoint; path.firstWay = bestWay; path.him = axis; path.t0 = Time.time; }
                if (path.frames % 30 == 0)
                {
                    // The signed side offset of the strand from his first place (n: the strand's flat way turned 90 degrees).
                    Vector2 wf = new Vector2(bestWay.x, bestWay.z).normalized, nrm = new Vector2(wf.y, -wf.x);
                    float side = Vector2.Dot(new Vector2(path.him.x - bestPoint.x, path.him.z - bestPoint.z), nrm);
                    float herZ = GameObject.FindGameObjectWithTag("Player").transform.position.z;
                    path.track.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}:{1:0.00}/{2:+0.00;-0.00}", Time.time - path.t0, herZ, side));
                }
                path.lastNear = bestPoint;
                path.lastWay = bestWay;
                path.frames++;
                path.missMin = Mathf.Min(path.missMin, bestMiss);
                path.missMax = Mathf.Max(path.missMax, bestMiss);
                path.heightMin = Mathf.Min(path.heightMin, bestHeight);
                path.heightMax = Mathf.Max(path.heightMax, bestHeight);
                if (bestMiss < 0.3f && bestHeight > 0f && bestHeight < 1.8f) path.onHim++;
                path.contactMin = Mathf.Min(path.contactMin, from.y);
                path.contactMax = Mathf.Max(path.contactMax, from.y);
                Transform m = gun.MuzzleOverride;
                if (m != null) path.muzzle = m.position.y;
                float z = GameObject.FindGameObjectWithTag("Player").transform.position.z;
                if (float.IsNaN(path.slideFrom)) path.slideFrom = z;
                path.slideTo = z;
            }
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
