using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Spectacle;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The stills of the combat spectacle (T64, Bruno 2026-11-25): each moment twice from the same game camera, "now" (the look
    /// before T64: SpectacleFx.Enabled false) and "new". Bot "spectacle": COVER TEST, the muzzle flash and the smoke, the blood
    /// on the wall, a table that breaks, the wall and column hits, the side wave of mk_warspite. Bot "spectacle_act1": the real
    /// level, the imported props that break and the wall hits in a hospital room. Shots: shots/{now,new}_&lt;nn&gt;_&lt;moment&gt;.png.
    /// Batch: tools/unity.sh play CoverTest Main_Menu spectacle 900; tools/unity.sh play Act1 Main_Menu spectacle_act1 1500
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class SpectaclePlaythrough : MonoBehaviour
    {
        private const int ShotWidth = 1920, ShotHeight = 1080;

        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private string shots, phase;
        private EnemyGun[] guns = new EnemyGun[0];
        private int[] gunShots = new int[0];
        private string shotOnFire;

        public static bool Act1 => string.Equals(BotArgs.Bot, "spectacle_act1", StringComparison.OrdinalIgnoreCase);
        public static bool IsRequested => string.Equals(BotArgs.Bot, "spectacle", StringComparison.OrdinalIgnoreCase) || Act1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<SpectaclePlaythrough>() != null) return;
            var go = new GameObject("[SpectaclePlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<SpectaclePlaythrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            shots = Path.Combine(BotArgs.RunDirOrData, "shots");
            Directory.CreateDirectory(shots);
            StartCoroutine(Act1 ? RunAct1() : RunCover());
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
            string line = $"[SpectacleBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float t0 = BotClock.Now;
            while (!condition() && BotClock.Now - t0 < seconds) yield return null;
        }

        /// <summary>
        /// The run of 2026-11-25 21:34 froze the world after the grenade in Act 1 (three identical frames): the game left the
        /// Playing state. Each shot first notes a state that is not Playing and puts the game back in play.
        /// </summary>
        private void Unfreeze(string moment)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.IsPlaying && Time.timeScale > 0f) return;
            string state = gm.CurrentState.ToString();
            if (gm.IsCutscene) gm.EndCutscene();
            else if (gm.IsReading) gm.EndReading();
            else if (gm.IsInventory) gm.CloseInventory();
            else if (gm.IsPaused) gm.Resume();
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            if (frozenNoted++ < 6) Record($"{phase}_state_{moment}", true, $"the game was {state} (time scale 0): put back in play");
        }

        private void Shot(string moment)
        {
            Unfreeze(moment);
            Camera cam = Camera.main;
            if (cam == null) return;
            string path = Path.Combine(shots, $"{phase}_{moment}.png");
            bool ok = ShotRenderer.Render(cam, path, ShotWidth, ShotHeight, useTargetTexture: true);
            if (!ok) Record("shot_" + moment, false, "not saved");
        }

        // The muzzle frame: the shot renders in the LateUpdate of the frame the gun fired (the flash lives one or two frames).
        private bool keepPlaying;
        private int frozenNoted;

        private void LateUpdate()
        {
            if (keepPlaying) Unfreeze("frame");
            for (int i = 0; i < guns.Length; i++)
            {
                if (guns[i] == null) continue;
                if (guns[i].Shots > gunShots[i])
                {
                    gunShots[i] = guns[i].Shots;
                    if (shotOnFire != null) { Shot(shotOnFire); shotOnFire = null; }
                }
            }
        }

        private IEnumerator Level(string scene, bool spectacle)
        {
            SpectacleFx.Enabled = spectacle;
            phase = spectacle ? "new" : "now";
            GameManager gm = GameManager.Instance;
            keepPlaying = false;
            if (SceneManager.GetActiveScene().name != "Main_Menu")
            {
                gm.LoadMainMenu(); // the menu ends the session: the room damage ledger starts empty
                yield return Until(() => SceneManager.GetActiveScene().name == "Main_Menu" && gm.IsInMenu, 30f);
                yield return BotClock.Wait(1f);
            }
            gm.LoadLevel(scene);
            yield return Until(() => SceneManager.GetActiveScene().name == scene && gm.IsPlaying, 120f);
            yield return BotClock.Wait(1.5f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            guns = FindObjectsByType<EnemyGun>(FindObjectsSortMode.None);
            gunShots = guns.Select(g => g.Shots).ToArray();
            keepPlaying = true;
            Record($"{phase}_level", SceneManager.GetActiveScene().name == scene, $"state {gm.CurrentState}; " + $"{scene}, spectacle {spectacle}, {guns.Length} guns, {PropBreakables.Made.Count} imported props made breakable");
        }

        /// <summary>
        /// A wait in game time: the "now" and the "new" runs step the same world time between two frames (round 2 check: in
        /// Act 1 a slow frame let the real-time wait run ahead, and "7 s" of the now run showed a blast still burning).
        /// </summary>
        private static IEnumerator GameWait(float seconds)
        {
            float t0 = Time.time;
            float real0 = Time.realtimeSinceStartup;
            while (Time.time - t0 < seconds && Time.realtimeSinceStartup - real0 < seconds * 6f + 5f) yield return null;
        }

        private static FixedCamera Cam(string name) => FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).FirstOrDefault(c => c.cameraName == name || c.name == name);

        private static void Kill(GameObject lucy, string soldier, bool gore)
        {
            GameObject s = GameObject.Find(soldier);
            if (s == null) return;
            Health h = s.GetComponentInChildren<Health>() ?? s.GetComponentInParent<Health>();
            if (h == null || h.IsDead) return;
            if (gore)
            {
                // He stands 1.4 m from the north wall, her 4 m south of him: the blood flies to the wall.
                Vector3 spot = new Vector3(-3.4f, 0f, 4.6f); // the same spot in "now" and "new" (round 2 check), clear of the plaster patch
                UnityEngine.AI.NavMeshAgent agent = h.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>();
                if (agent != null && agent.isOnNavMesh) agent.Warp(spot); else h.transform.position = spot;
                lucy.GetComponent<TankController>().Teleport(new Vector3(spot.x + 0.5f, 0f, spot.z - 4f), 0f);
            }
            h.TakeDamage(99999f);
            if (!gore) return;
            HitEventBus.Raise(new HitInfo
            {
                Attacker = lucy, Victim = h.gameObject, HitTransform = h.transform,
                HitPoint = h.transform.position + Vector3.up * 1.3f, HitNormal = Vector3.back,
                DamageAmount = 200f, DamageType = DamageType.ShortShock, WasFatal = true
            });
        }

        // ── COVER TEST ─────────────────────────────────────────────

        private IEnumerator RunCover()
        {
            yield return GameWait(1f);
            foreach (bool spectacle in new[] { false, true })
            {
                yield return Level("CoverTest", spectacle);
                GameObject lucy = GameObject.FindGameObjectWithTag("Player");
                TankController tank = lucy.GetComponent<TankController>();
                PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
                FixedCameraDirector director = FixedCameraDirector.Instance;
                FixedCamera southWest = Cam("Cam_SouthWest"), northEast = Cam("Cam_NorthEast");

                // 1. The muzzle flash, the smoke, the haze: the rifleman fires at her.
                tank.Teleport(new Vector3(-2.5f, 0f, -3.8f), 0f);
                director.Override(southWest);
                yield return null;
                GameObject rifleman = GameObject.Find("Rifleman_A");
                SoldierBrain brain = rifleman != null ? rifleman.GetComponentInChildren<SoldierBrain>() ?? rifleman.GetComponentInParent<SoldierBrain>() : null;
                EnemyGun gun = rifleman != null ? rifleman.GetComponentInChildren<EnemyGun>() : null;
                Kill(lucy, "Soldier_B", gore: false); // one gun at a time
                brain?.Alert("bot", callOthers: false);
                int shots0 = gun != null ? gun.Shots : 0;
                shotOnFire = "01_muzzle_flash";
                yield return Until(() => shotOnFire == null, 30f);
                Record($"{phase}_muzzle", shotOnFire == null, $"flashes {SpectacleFx.Flashes}, heavy {SpectacleFx.LastHeavy}");
                shotOnFire = null;
                yield return GameWait(1.8f);
                Shot("02_smoke_2s");
                yield return Until(() => gun == null || gun.Shots >= shots0 + 6, 25f);
                yield return GameWait(0.5f);
                shotOnFire = "03_muzzle_later";
                yield return Until(() => shotOnFire == null, 10f);
                shotOnFire = null;
                // The burst ends at nine shots: he stops (his brain and his gun off), then the haze 2 s, 15 s and 45 s later
                // (Bruno, round 2: "a medium-haze ... and eventually dissipates").
                yield return Until(() => gun == null || gun.Shots >= shots0 + 9, 25f);
                float burstEnd = Time.time;
                int burst = gun != null ? gun.Shots - shots0 : 0;
                foreach (MonoBehaviour m in new MonoBehaviour[] { brain, rifleman.GetComponentInChildren<DummyShooter>() }) if (m != null) m.enabled = false;
                yield return Until(() => Time.time - burstEnd >= 2f, 20f);
                Shot("04_haze_2s");
                int cell2 = SpectacleFx.HazeCellMax(), alive2 = SpectacleRig.Get().Haze.Alive;
                yield return Until(() => Time.time - burstEnd >= 15f, 90f);
                Shot("04b_haze_15s");
                int alive15 = SpectacleRig.Get().Haze.Alive;
                yield return Until(() => Time.time - burstEnd >= 45f, 180f);
                Shot("04c_haze_45s");
                int alive45 = SpectacleRig.Get().Haze.Alive;
                yield return Until(() => Time.time - burstEnd >= 62f, 90f);
                int alive62 = SpectacleRig.Get().Haze.Alive;
                Record($"{phase}_smoke", true, $"his burst {burst} shots, smoke puffs {SpectacleFx.SmokePuffs}, haze puffs {SpectacleFx.HazePuffs} (capped {SpectacleFx.HazeCapped}), " +
                    $"most puffs in one cell {cell2} (cap {SpectacleFx.HazePerCell}, opacity cap {SpectacleFx.HazeCellOpacityCap:0.00}); haze alive {alive2} at 2 s, {alive15} at 15 s, {alive45} at 45 s, {alive62} at 62 s; barrel wisps {GunSmoke.Wisps}");

                // 2. The blood: a gruesome kill against the north wall, then the same wall 12 s later.
                tank.Teleport(new Vector3(rifleman.transform.position.x + 0.5f, 0f, rifleman.transform.position.z - 4f), 0f);
                yield return null;
                Kill(lucy, "Rifleman_A", gore: true);
                yield return GameWait(0.6f);
                Shot("05_blood_0s");
                yield return GameWait(12f);
                Shot("06_blood_12s");
                Record($"{phase}_blood", true, $"stains {GlorifiedBody.Gore.FloorStains.Count}, ring {GlorifiedBody.Gore.ThatIndividual.ThatIndividualGoreDriver.Instance?.LiveStains}");

                // 3. A table breaks (a grenade beside it).
                Breakable table = Breakable.All.FirstOrDefault(b => b.Id == "Table_1" || b.name == "Table_1");
                if (table != null)
                {
                    Vector3 at = table.Bounds.center + new Vector3(0.6f, -0.3f, 0f);
                    ShotEffects.Explosion(at);
                    Breakables.Splash(at, 2.2f, 90f, DamageType.Grenade);
                    yield return GameWait(0.12f);
                    Shot("07_break_0s");
                    yield return GameWait(0.5f);
                    Shot("08_break_05s");
                    yield return GameWait(5f);
                    Shot("09_break_6s");
                    Record($"{phase}_break", table.IsBroken, $"splinters {SpectacleFx.SplintersEmitted}, chips {SpectacleFx.ChipsEmitted}");
                }

                // 4. The wall and column hits: the north face of the pillar and the south wall, from the north-east camera.
                tank.Teleport(new Vector3(-5f, 0f, -4.2f), 90f);
                director.Override(northEast);
                yield return null;
                GameObject pillar = GameObject.Find("Pillar");
                Bounds pb = pillar.GetComponent<Collider>().bounds;
                for (int i = 0; i < 22; i++) // 22 into one spot: the column face stripped (stage 5)
                {
                    SpectacleFx.TestBullet(new Vector3(pb.center.x + UnityEngine.Random.Range(-0.12f, 0.12f), 1.5f + UnityEngine.Random.Range(-0.15f, 0.15f), pb.max.z + 3f), Vector3.back);
                    if (i % 2 == 0)
                        SpectacleFx.TestBullet(new Vector3(1.2f + UnityEngine.Random.Range(-0.5f, 0.5f), 1.4f + UnityEngine.Random.Range(-0.4f, 0.4f), -2f), Vector3.back);
                    yield return GameWait(0.07f);
                }
                Shot("10_walls_0s");
                yield return GameWait(1.2f);
                Shot("11_walls_1s");
                yield return GameWait(6f);
                Shot("12_walls_7s");
                // A detail frame (not a game camera): 1.8 m in front of the pillar's north face, a work light beside it.
                var detail = new GameObject("BotDetailCam").AddComponent<Camera>();
                detail.transform.position = new Vector3(pb.center.x + 0.4f, 1.6f, pb.max.z + 1.8f);
                detail.transform.LookAt(new Vector3(pb.center.x, 1.45f, pb.max.z));
                detail.fieldOfView = 50f;
                var work = new GameObject("BotDetailLight").AddComponent<Light>();
                work.type = LightType.Point;
                work.range = 6f;
                work.intensity = 3f;
                work.transform.position = new Vector3(pb.center.x - 1.2f, 2.4f, pb.max.z + 1.4f);
                yield return null;
                ShotRenderer.Render(detail, Path.Combine(shots, $"{phase}_12b_walls_detail.png"), ShotWidth, ShotHeight, useTargetTexture: true);
                Destroy(detail.gameObject);
                Destroy(work.gameObject);
                Record($"{phase}_walls", true, $"room hits {SpectacleFx.RoomHits}, max stage {WallDamage.MaxStage}, pocks {WallDamage.Pocks}, tears {WallDamage.Tears}, chunks {WallDamage.Chunks}");

                // 5. The side wave of mk_warspite along the south of the room, a crate beside it.
                var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
                target.name = "BotWaveTarget";
                target.transform.position = new Vector3(7.2f, 1f, -4.3f);
                target.transform.localScale = new Vector3(0.3f, 2f, 0.3f);
                LockOnTargetable lockOn = target.AddComponent<LockOnTargetable>();
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "BotWaveCrate";
                crate.transform.position = new Vector3(0.5f, 0.3f, -2.6f);
                crate.transform.localScale = Vector3.one * 0.6f;
                crate.AddComponent<Rigidbody>().mass = 20f;
                tank.Teleport(new Vector3(-4.5f, 0f, -4.3f), 90f);
                yield return GameWait(0.6f);
                powers.Select(PowerKind.Blast);
                Shot("13_wave_before");
                powers.FireAt(powers.Selected, 1f, lockOn);
                yield return GameWait(0.15f);
                Shot("14_wave_0s");
                yield return GameWait(1.5f);
                Shot("15_wave_15s");
                Record($"{phase}_wave", true, $"side damage {WaveSides.Damaged}, thrown {WaveSides.Thrown}, shaken {WaveSides.Shaken}, scoured {WaveSides.Scoured}, pushed {powers.WavePushed}");
                director.Override(null);
            }
            SpectacleFx.Enabled = true;
            Finish();
        }

        // ── THE REAL LEVEL ─────────────────────────────────────────

        private IEnumerator RunAct1()
        {
            yield return GameWait(1f);
            string scene = !string.IsNullOrEmpty(BotArgs.Level) && BotArgs.Level.StartsWith("Act1") ? BotArgs.Level : "Act1";
            // "new" first: it finds the room and the camera with the most imported props that break; "now" takes the same frames.
            FixedCamera best = null;
            string bestName = null;
            Vector3 lucyAt = Vector3.zero, blastAt = Vector3.zero, wallFrom = Vector3.zero, wallDir = Vector3.forward;
            string heavyName = null, heavyCam = null, heavyId = null;
            Vector3 heavyAt = Vector3.zero, heavyLucy = Vector3.zero;
            foreach (bool spectacle in new[] { true, false })
            {
                yield return Level(scene, spectacle);
                GameObject lucy = GameObject.FindGameObjectWithTag("Player");
                TankController tank = lucy.GetComponent<TankController>();
                FixedCameraDirector director = FixedCameraDirector.Instance;
                if (spectacle)
                {
                    Record("new_installed", PropBreakables.Made.Count > 0,
                        $"{PropBreakables.Installed} made: {string.Join(", ", PropBreakables.InstalledByType.Select(p => p.Key + " " + p.Value))}; reskinned old {PropBreakables.Reskinned}; " +
                        $"left whole: {string.Join("; ", PropBreakables.SkippedByType.Select(p => p.Key + ": " + p.Value))}");
                    // The camera that sees the most of them within 11 m (a room's own camera, the game's frame).
                    int bestCount = 0;
                    foreach (FixedCamera c in FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
                    {
                        Vector3 p = c.transform.position;
                        Vector3 f = c.transform.forward;
                        int n = PropBreakables.Made.Count(b => b != null && (b.Bounds.center - p).magnitude < 11f && Vector3.Angle(f, b.Bounds.center - p) < 32f
                                                         && !Physics.Linecast(p, b.Bounds.center + Vector3.up * 0.3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore));
                        if (n > bestCount) { bestCount = n; best = c; }
                    }
                    // G13 (the admissions office: desks, monitors, office chairs) when it has props in view: the frame of the round 2 check.
                    FixedCamera g13 = Cam("Cam_G13_00");
                    if (g13 != null && PropBreakables.Made.Count(b => b != null && (b.Bounds.center - g13.transform.position).magnitude < 11f && Vector3.Angle(g13.transform.forward, b.Bounds.center - g13.transform.position) < 32f) >= 3) best = g13;
                    if (best == null) { Record("camera", false, "no camera sees an imported prop"); break; }
                    bestName = best.cameraName;
                    var seen = PropBreakables.Made.Where(b => b != null && (b.Bounds.center - best.transform.position).magnitude < 11f && Vector3.Angle(best.transform.forward, b.Bounds.center - best.transform.position) < 32f).ToList();
                    Vector3 centre = seen.Aggregate(Vector3.zero, (s, b) => s + b.Bounds.center) / seen.Count;
                    Breakable nearest = seen.OrderBy(b => (b.Bounds.center - centre).sqrMagnitude).First();
                    blastAt = new Vector3(nearest.Bounds.center.x, nearest.Bounds.min.y + 0.3f, nearest.Bounds.center.z);
                    // Her: behind the camera's look, out of the blast; the wall: the first static wall the camera's look meets.
                    Vector3 flat = Vector3.ProjectOnPlane(best.transform.forward, Vector3.up).normalized;
                    // Her: under the camera, a little behind its look, out of the frame (pass 1 had her head in front of the lens).
                    lucyAt = new Vector3(best.transform.position.x, blastAt.y - 0.3f, best.transform.position.z) - flat * 0.6f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(lucyAt, out UnityEngine.AI.NavMeshHit nh, 2f, UnityEngine.AI.NavMesh.AllAreas)) lucyAt = nh.position;
                    wallFrom = blastAt + Vector3.up * 1.2f;
                    wallDir = flat;
                    Record("camera", true, $"{bestName}: {bestCount} imported props in view ({string.Join(", ", seen.Select(b => b.name))}); the blast at {blastAt}, her at {lucyAt}");
                }
                else best = Cam(bestName);
                tank.Teleport(lucyAt, 0f);
                yield return null;
                director.Override(best);
                yield return GameWait(1f);
                Shot("21_props_before");
                // A burst of bullets into the nearest prop and a wall behind, then a grenade among the props.
                for (int i = 0; i < 10; i++)
                {
                    SpectacleFx.TestBullet(best.transform.position + Vector3.down * 0.5f, (blastAt + Vector3.up * 0.4f + UnityEngine.Random.insideUnitSphere * 0.3f - (best.transform.position + Vector3.down * 0.5f)).normalized);
                    SpectacleFx.TestBullet(wallFrom, (wallDir + UnityEngine.Random.insideUnitSphere * 0.05f).normalized);
                    yield return GameWait(0.06f);
                }
                Shot("22_bullets_0s");
                yield return GameWait(1f);
                ShotEffects.Explosion(blastAt);
                Breakables.Splash(blastAt, 2.6f, 110f, DamageType.Grenade);
                yield return GameWait(0.12f);
                Shot("23_grenade_0s");
                yield return GameWait(0.6f);
                Shot("24_grenade_07s");
                yield return GameWait(6f);
                Shot("25_grenade_7s");
                int broken = PropBreakables.Made.Count(b => b != null && b.IsBroken);
                Record($"{phase}_props", true, $"imported props broken {broken} of {PropBreakables.Made.Count} ({string.Join(", ", PropBreakables.Made.Where(b => b != null && b.IsBroken).Select(b => b.name))}), movable {PropBreakables.MovableMade}; all breakables broken {Breakable.All.Count(b => b.IsBroken)}; " +
                                                 $"splinters {SpectacleFx.SplintersEmitted}, chips {SpectacleFx.ChipsEmitted}, sparks {SpectacleFx.SparksEmitted}, pocks {WallDamage.Pocks}, tears {WallDamage.Tears}");

                // A heavy prop (round 2: "yes, if taken enough damage"): a fridge or a locker bank, two grenades in front of it.
                if (spectacle)
                {
                    Breakable heavy = PropBreakables.Made.Where(b => b != null && !b.IsBroken && (b.name.StartsWith("Fridge") || b.name.StartsWith("Locker")))
                        .OrderBy(b => b.name.StartsWith("Fridge") ? 0 : 1).FirstOrDefault(b => SeenBy(b) != null);
                    FixedCamera hc = heavy != null ? SeenBy(heavy) : null;
                    if (heavy != null && hc != null)
                    {
                        heavyName = heavy.name;
                        heavyId = heavy.Id; // the name repeats (three fridges in Act 1), the id is the room path
                        heavyCam = hc.cameraName;
                        Vector3 toCam = Vector3.ProjectOnPlane(hc.transform.position - heavy.Bounds.center, Vector3.up).normalized;
                        heavyAt = new Vector3(heavy.Bounds.center.x, heavy.Bounds.min.y + 0.3f, heavy.Bounds.center.z) + toCam * (Mathf.Max(heavy.Bounds.extents.x, heavy.Bounds.extents.z) + 0.3f);
                        heavyLucy = new Vector3(hc.transform.position.x, heavy.Bounds.min.y, hc.transform.position.z) + toCam * 0.6f; // behind the lens
                        Record("heavy_prop", true, $"{heavyName} ({heavy.Material}, health {heavy.MaxHealth:0}) from {heavyCam}");
                    }
                    else Record("heavy_prop", false, "no fridge or locker bank in a camera's view");
                }
                if (heavyName != null)
                {
                    tank.Teleport(heavyLucy, 0f);
                    yield return null;
                    director.Override(Cam(heavyCam));
                    yield return GameWait(1f);
                    Shot("31_heavy_before");
                    Breakable target = Breakable.All.FirstOrDefault(b => b != null && b.Id == heavyId);
                    float h0 = target != null ? target.Health : -1f;
                    ShotEffects.Explosion(heavyAt);
                    Breakables.Splash(heavyAt, 2.6f, 110f, DamageType.Grenade);
                    float h1 = target != null ? target.Health : -1f;
                    yield return GameWait(1.2f);
                    ShotEffects.Explosion(heavyAt);
                    Breakables.Splash(heavyAt, 2.6f, 110f, DamageType.Grenade);
                    yield return GameWait(0.12f);
                    Shot("32_heavy_0s");
                    yield return GameWait(0.6f);
                    Shot("33_heavy_07s");
                    yield return GameWait(6f);
                    Shot("34_heavy_7s");
                    Record($"{phase}_heavy", true, $"{heavyName}: health {h0:0} -> {h1:0} after one grenade -> broken {target != null && target.IsBroken} after two; " +
                        $"tears blocked by a sign or glass {WallDamage.TearsBlocked}; the torn surfaces: {string.Join(", ", WallDamage.TearLog.Distinct())}");
                }
                director.Override(null);
            }
            SpectacleFx.Enabled = true;
            Finish();
        }

        /// <summary>A room camera that sees the breakable within 10 m, in the middle of its frame, with no wall between.</summary>
        private static FixedCamera SeenBy(Breakable b)
        {
            FixedCamera best = null;
            float bestAngle = 30f;
            foreach (FixedCamera c in FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
            {
                Vector3 to = b.Bounds.center - c.transform.position;
                float angle = Vector3.Angle(c.transform.forward, to);
                if (to.magnitude > 10f || angle >= bestAngle) continue;
                if (Physics.Linecast(c.transform.position, b.Bounds.center + Vector3.up * 0.3f, out RaycastHit hit, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(b.transform)) continue;
                best = c;
                bestAngle = angle;
            }
            return best;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"").Append(Act1 ? "spectacle_act1" : "spectacle").Append("\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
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
            Debug.Log($"[SpectacleBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            GlorifiedBody.DebugTools.RunTelemetry.Event("spectacle_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
