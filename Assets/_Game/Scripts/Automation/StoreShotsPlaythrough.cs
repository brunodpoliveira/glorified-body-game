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
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The staged store shots (RULINGS round 578: "more elaborate in-game posed pictures, like lucy levitating a soldier in front of the
    /// cherry tree for example, bullets spraying and spreading debris and lucy is in mid-roll, a shot of her deflecting laser beam"). In
    /// Act 1, with the game's own powers, figures and props, each moment plays, then the photo mode (PhotoMode) stops the time and saves:
    /// 1. lift: G3, the donor wall. A rifle soldier stands two metres off the tree; she lifts him with mk_orzabal, and he hangs in front
    ///    of the cherry tree of hands.
    /// 2. spray: G18, the Dining Hall, on the most open floor 6 to 10 m from the hall team. The team fires on her, and the props near
    ///    the line of fire break. Two moments, each frozen just after a shot leaves a gun: she runs across the line of fire
    ///    (spray_run), then she stands and holds the Blast charge in her power pose (spray_cast). The dodge clip read as a fall (Bruno,
    ///    2026-12-06), and the game has no roll. Two more frames: over her shoulder, and her front three-quarters.
    /// 3. parry: H7, the control room (GB_SHOT_LASER_ROOM). A Guard with the laser rifle (soldier_laser) fires; her timed defend press is
    ///    the parry, and the stream bends on her dome.
    /// Each moment gives two free frames (a side view and a low three-quarter view, found by PhotoMode.SetCamera at the first clear spot)
    /// and the frame of the game camera, all at 3840 x 2160 (PhotoMode.MaxRenderPixels), to
    /// ~/MEGA/glorified/renders/game/store_shots/staged_&lt;stamp&gt;/. GB_SHOTS=lift,parry runs a part.
    /// Batch: tools/unity.sh play Act1 Main_Menu storeshots 1500
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class StoreShotsPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private string folder;
        private VirtualPad pad;
        private GameObject lucy;
        private TankController tank;
        private PsychicPowers powers;
        private LockOnController lockOn;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "storeshots", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<StoreShotsPlaythrough>() != null) return;
            var go = new GameObject("[StoreShotsPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<StoreShotsPlaythrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        /// <summary>The pad first in every frame, before the game reads it.</summary>
        private void Update() => pad?.Commit();

        private IEnumerator Watchdog()
        {
            float limit = BotArgs.TimeoutSeconds;
            while (!finished && Time.unscaledTime - startTime < limit) yield return null;
            if (!finished) { Record("timeout", false, $"bot did not finish in {limit:0}s"); Finish(); }
        }

        /// <summary>A step that did not happen but does not fail the run (a small room with no clear side spot).</summary>
        private void Note(string name, string detail)
        {
            steps.Add(new Step { name = name, ok = true, detail = "skipped: " + detail, t = Time.unscaledTime - startTime });
            Debug.Log($"[StoreShots] NOTE {name} {detail}");
        }

        private bool ramOk;

        /// <summary>
        /// The RAM before a 4K render (2026-12-06: a larger render took the PC's memory). It waits up to 30 s for MinFreeMb of
        /// MemAvailable; with less, the frame is skipped and the step fails.
        /// </summary>
        private IEnumerator RamGate(string step)
        {
            const long MinFreeMb = 1000; // a 3840 x 2160 capture needs about 100 MB; the 7680 render that froze the PC is gone
            float t0 = Time.realtimeSinceStartup;
            long free = FreeMb();
            while (free >= 0 && free < MinFreeMb && Time.realtimeSinceStartup - t0 < 30f)
            {
                yield return null;
                free = FreeMb();
            }
            ramOk = free < 0 || free >= MinFreeMb;
            if (!ramOk) Record(step, false, $"skipped: {free} MB of RAM free, under {MinFreeMb} MB");
        }

        /// <summary>MemAvailable in MB from /proc/meminfo, or -1 where there is none.</summary>
        private static long FreeMb()
        {
            try
            {
                foreach (string line in File.ReadLines("/proc/meminfo"))
                    if (line.StartsWith("MemAvailable:"))
                        return long.Parse(line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture) / 1024;
            }
            catch (Exception) { }
            return -1;
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[StoreShots] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private static bool Wants(string part)
        {
            string list = Environment.GetEnvironmentVariable("GB_SHOTS");
            return string.IsNullOrEmpty(list) || list.Split(',').Any(s => string.Equals(s.Trim(), part, StringComparison.OrdinalIgnoreCase));
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1f);
            folder = Path.Combine(PhotoMode.Folder, "staged_" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(folder);

            GameManager gm = GameManager.Instance;
            gm.LoadLevel("Act1");
            float t0 = Time.realtimeSinceStartup;
            while ((SceneManager.GetActiveScene().name != "Act1" || !gm.IsPlaying) && Time.realtimeSinceStartup - t0 < 300f) yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null || FixedCameraDirector.Instance == null) { Record("act1", false, "no Act 1, no player or no camera director"); Finish(); yield break; }
            Record("act1", true, $"loaded in {Time.realtimeSinceStartup - t0:0} s");
            lucy.GetComponentInChildren<Health>()?.SetInvulnerable(true);
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 30f)
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                if (StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f) break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            tank = lucy.GetComponent<TankController>();
            powers = lucy.GetComponent<PsychicPowers>();
            lockOn = lucy.GetComponentInChildren<LockOnController>();
            // Act 1 starts with low MK bars (the first lift said "no_nalcon"): every power needs its bar for a staged moment.
            lucy.GetComponent<PsychicStats>()?.RefillAll();
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);

            if (Wants("lift")) yield return Lift();
            if (Wants("spray")) yield return Spray();
            if (Wants("parry")) yield return ParryShot();

            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            Finish();
        }

        // ── 1. The lift in front of the cherry tree ───────────────────

        private IEnumerator Lift()
        {
            Room g3 = Room.Of("G3");
            GameObject tree = GameObject.Find("Donor_Tree_Model");
            if (g3 == null || tree == null) { Record("lift_room", false, $"G3 {g3 != null}, Donor_Tree_Model {tree != null}"); yield break; }
            Bounds wall = BoundsOf(tree);
            // The wall faces the room: its normal is the axis from the tree to the room's middle.
            Vector3 n = Snap(g3.Centre - wall.center);
            Vector3 along = Vector3.Cross(Vector3.up, n);
            Vector3 foot = new Vector3(wall.center.x, g3.BaseY, wall.center.z) + n * 2.1f;
            Vector3 herAt = OnNav(foot - along * 1.2f), himAt = OnNav(foot + along * 1.3f);
            tank.Teleport(herAt, Yaw(himAt - herAt));
            yield return null;
            GameObject soldier = Spawn("Shot_Lift", "soldier_rifle", himAt, Quaternion.LookRotation(Flat(herAt - himAt)));
            yield return null;
            yield return null;
            soldier = GameObject.Find("Shot_Lift");
            if (soldier == null || soldier.GetComponent<SoldierBrain>() == null) { Record("lift_soldier", false, "the spawn made no figure"); yield break; }
            DummyShooter gun = soldier.GetComponent<DummyShooter>();
            if (gun != null) gun.HoldFire = true;
            Record("lift_place", true, $"G3: the tree {wall.size.ToString("F1")} at {wall.center.ToString("F1")}, she at {herAt.ToString("F2")}, the soldier at {himAt.ToString("F2")}");
            yield return new WaitForSecondsRealtime(0.4f);

            powers.Select(PowerKind.Telekinesis);
            LockOnTargetable target = soldier.GetComponentInChildren<LockOnTargetable>();
            if (target == null || lockOn == null) { Record("lift_lock", false, "no lock target on the soldier"); Destroy(soldier); yield break; }
            lockOn.SetTarget(target);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, true); // mk_orzabal lifts on the press (2026-11-07)
            yield return null;
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, false);
            float w0 = Time.realtimeSinceStartup;
            while ((powers.HeldLift == null || powers.HeldLift.HeightOverFloor < 1.0f) && Time.realtimeSinceStartup - w0 < 3f) yield return null;
            TelekinesisLift held = powers.HeldLift;
            bool lifted = held != null && held.gameObject == soldier;
            Record("lift_up", lifted, lifted ? $"he hangs {held.HeightOverFloor:0.00} m over the floor" : $"no lift on him (the last result {powers.LastResult})");
            if (!lifted) { Destroy(soldier); yield break; }
            yield return new WaitForSecondsRealtime(0.25f);

            Vector3 herChest = Chest(lucy), hisChest = Chest(soldier);
            yield return Shoot("lift", g3, herChest, hisChest, () =>
            {
                // The tree behind both: the camera stands out from the wall and looks at it, a little low.
                Vector3 mid = Vector3.Lerp(herChest, hisChest, 0.5f);
                Vector3 look = new Vector3(mid.x, g3.BaseY + 1.75f, mid.z) - n * 1.5f;
                foreach (float d in new[] { 3.2f, 2.7f, 2.2f, 1.8f })
                {
                    Vector3 back = mid + n * d;
                    back.y = g3.BaseY + 1.15f;
                    if (!g3.Contains(back, -0.3f) || Physics.CheckSphere(back, 0.3f, EnvMask(), QueryTriggerInteraction.Ignore)) continue;
                    return new[] { (back, look, 58f, "front") };
                }
                return new (Vector3, Vector3, float, string)[0];
            });
            // Let him fall before he goes: a held body destroyed in the air made the end of play spin (2026-12-06, two runs).
            if (held != null) held.Release(lucy);
            float r0 = Time.realtimeSinceStartup;
            while (powers.HeldLift != null && Time.realtimeSinceStartup - r0 < 3f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            Destroy(soldier);
        }

        // ── 2. The spray of the Dining Hall: the run and the cast ─────

        private IEnumerator Spray()
        {
            Room g18 = Room.Of(Environment.GetEnvironmentVariable("GB_SHOT_SPRAY_ROOM") ?? "G18");
            if (g18 == null) { Record("spray_room", false, "no G18"); yield break; }
            // First to the spot of DiningHallTests.InTheHall, so the hall and its team wake.
            tank.Teleport(OnNav(g18.transform.position + new Vector3(36.3f, 0f, 3f)), 90f);
            float w0 = Time.realtimeSinceStartup;
            SoldierBrain[] team = new SoldierBrain[0];
            while (Time.realtimeSinceStartup - w0 < 8f)
            {
                GameObject hall = GameObject.Find("Hall_Team");
                team = hall != null ? hall.GetComponentsInChildren<SoldierBrain>().Where(s => s.name != "Hall_Power_Armour").ToArray() : new SoldierBrain[0];
                if (RoomTracker.CurrentId == g18.id && team.Length >= 6) break;
                yield return null;
            }
            if (team.Length == 0) { Record("spray_team", false, "no hall team"); yield break; }

            // Bruno, 2026-12-06, on the first spray shots: "her pose reads as a fall" and "the place is wrong" (by the dark wall, props
            // in front of the lens). Now: the most open floor of the hall 6 to 10 m from the team, with a clear line of fire.
            Vector3 shooters = Centroid(team.Select(s => s.transform.position));
            if (OpenSpot(g18, team, 6f, 10f, out Vector3 herAt, out string spotHow))
            {
                tank.Teleport(herAt, Yaw(shooters - herAt));
                yield return null;
            }
            Record("spray_place", true, spotHow);

            // Bruno, 2026-12-06: "the dinner scene needs to have one person firing at a time, it gets too chaotic too fast". One
            // soldier with a clear line fires at her; the others stand where they are with their guns down.
            SoldierBrain shooter = OneShooter(team, lucy.transform.position + Vector3.up * 1.2f);
            if (shooter == null) { Record("spray_shooter", false, "no soldier with a clear line to her"); yield break; }
            // Every soldier in the hall, the armour too (2026-12-06: it walked up beside her), holds; only his gun fires.
            SoldierBrain[] inHall = FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(s => s.gameObject.activeInHierarchy && (team.Contains(s) || g18.Contains(s.transform.position, 1f))).ToArray();
            foreach (SoldierBrain s in inHall) Hold(s, s == shooter);
            DummyShooter shooterGun = shooter.GetComponent<DummyShooter>();
            Record("spray_shooter", true, $"{shooter.name} ({shooterGun.WeaponKind}) {Flat(shooter.transform.position - lucy.transform.position).magnitude:0.0} m from her, {inHall.Length - 1} others hold fire");
            team = new[] { shooter };
            w0 = Time.realtimeSinceStartup;
            int inAir = 0;
            while (Time.realtimeSinceStartup - w0 < 15f)
            {
                inAir = Projectiles().Count;
                if (inAir >= 1) break; // one pistol: one shot in the air at a time
                yield return null;
            }
            Record("spray_fire", inAir >= 1, $"{team.Length} soldiers, {inAir} shots in the air after {Time.realtimeSinceStartup - w0:0.0} s");
            if (inAir == 0) yield break;

            // 1. The run: she runs across the line of fire, the shots pass her.
            shooters = Centroid(team.Where(s => s != null && s.gameObject.activeInHierarchy).Select(s => s.transform.position));
            Vector3 toShooters = Flat(shooters - lucy.transform.position).normalized;
            Vector3 runWay = Vector3.Cross(Vector3.up, toShooters);
            if (FreeFloor(lucy.transform.position, -runWay) > FreeFloor(lucy.transform.position, runWay)) runWay = -runWay; // the side with more floor
            tank.Teleport(lucy.transform.position - runWay * 1.2f, Yaw(runWay));
            yield return null;
            int broken = 0; // no props break in the run: their dust filled the hall (Bruno: "too chaotic")
            yield return Telegraph(shooterGun, 0.45f); // she starts to run just before his shot
            pad.SetHeld(InputManager.GameAction.Forward, true);
            pad.SetHeld(InputManager.GameAction.Run, true);
            yield return Volley(team, 1.2f);
            Record("spray_run", tank.IsRunning, $"running {tank.IsRunning}, {telegraph}, {volley}, {broken} props broken");
            Vector3 herChest = Chest(lucy);
            yield return Shoot("spray_run", g18, herChest, herChest + Flat(shooters - herChest).normalized * 4.5f, () => ActionPoses(g18, shooters));
            pad.SetHeld(InputManager.GameAction.Forward, false);
            pad.SetHeld(InputManager.GameAction.Run, false);

            // 2. The cast: she stands in the spray and holds the Blast charge (her power pose), the props break round her.
            float c0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - c0 < 0.4f) yield return null;
            shooters = Centroid(team.Where(s => s != null && s.gameObject.activeInHierarchy).Select(s => s.transform.position));
            tank.Teleport(lucy.transform.position, Yaw(shooters - lucy.transform.position));
            yield return null;
            broken = BreakNear(lucy.transform.position, shooters, 6f, 2); // two: the dust of four hid her
            powers.Select(PowerKind.Blast);
            yield return Telegraph(shooterGun, 0.7f); // a full charge fires by itself at about 0.9 s: the charge starts just before his shot
            pad.SetHeld(InputManager.GameAction.Charge, true);
            c0 = Time.realtimeSinceStartup;
            PowerArm arm = lucy.GetComponent<PowerArm>();
            while ((arm == null || arm.Weight < 0.99f) && Time.realtimeSinceStartup - c0 < 0.6f) yield return null;
            yield return Volley(team, 0.8f - (Time.realtimeSinceStartup - c0));
            Record("spray_cast", arm != null && arm.Weight > 0.9f, $"the arm weight {(arm != null ? arm.Weight : 0f):0.00}, {telegraph}, {volley}, {broken} props broken");
            herChest = Chest(lucy);
            yield return Shoot("spray_cast", g18, herChest, herChest + Flat(shooters - herChest).normalized * 4.5f, () => ActionPoses(g18, shooters));
            pad.SetHeld(InputManager.GameAction.Charge, false);
        }

        private string volley = "", telegraph = "";

        /// <summary>Waits until his gun is in its telegraph with at most `before` seconds to the shot (up to 10 s).</summary>
        private IEnumerator Telegraph(DummyShooter gun, float before)
        {
            float t0 = Time.realtimeSinceStartup;
            while (gun != null && !gun.IsDead && !(gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire <= before) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            telegraph = gun != null && gun.Current == DummyShooter.State.Telegraph
                ? $"his telegraph {gun.SecondsToFire:0.00} s to the shot after {Time.realtimeSinceStartup - t0:0.0} s"
                : $"no telegraph in {Time.realtimeSinceStartup - t0:0.0} s";
        }

        /// <summary>The one soldier who fires: a clear line from his chest to hers, a rifle (its burst puts three shots in the air)
        /// before a pistol before the rest, then the one nearest to 8 m.</summary>
        private static SoldierBrain OneShooter(SoldierBrain[] team, Vector3 herChest)
        {
            int mask = EnvMask();
            SoldierBrain best = null;
            float bestScore = float.MinValue;
            foreach (SoldierBrain s in team)
            {
                if (s == null || !s.gameObject.activeInHierarchy) continue;
                DummyShooter gun = s.GetComponent<DummyShooter>();
                if (gun == null || gun.IsDead) continue;
                Vector3 chest = s.transform.position + Vector3.up * 1.3f;
                if (Physics.Linecast(herChest, Vector3.MoveTowards(chest, herChest, 0.4f), mask, QueryTriggerInteraction.Ignore)) continue;
                float kind = gun.WeaponKind == DummyShooter.Weapon.Rifle ? 20f : gun.WeaponKind == DummyShooter.Weapon.Pistol ? 10f : 0f;
                float score = kind - Mathf.Abs(Flat(chest - herChest).magnitude - 8f);
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }

        /// <summary>His brain off and his body held where he stands (as in the parry); only the one shooter's gun fires.</summary>
        private static void Hold(SoldierBrain s, bool fire)
        {
            if (s == null) return;
            s.enabled = false;
            s.Body?.Suspend(true);
            NavMeshAgent nav = s.GetComponent<NavMeshAgent>();
            if (nav != null && nav.isOnNavMesh) nav.isStopped = true;
            DummyShooter gun = s.GetComponent<DummyShooter>();
            if (gun != null) gun.HoldFire = !fire;
        }

        /// <summary>Waits for the moment of a volley: a shot that just left a muzzle (within 1.5 m of a soldier's chest, so his flame
        /// shows), the shots within 11 m of her in the log. The hall team fires through its own brain (soldier_shoot), not through
        /// EnemyGun, so the bullets are the sign. Gives up after the limit and takes the frame as it is.</summary>
        private IEnumerator Volley(SoldierBrain[] team, float limit)
        {
            float t0 = Time.realtimeSinceStartup;
            int leaving = 0, near = 0;
            while (Time.realtimeSinceStartup - t0 < limit)
            {
                List<EnemyProjectile> shots = Projectiles();
                Vector3 her = lucy.transform.position;
                near = shots.Count(p => Vector3.Distance(p.transform.position, her) < 11f); // one shooter 6 to 10 m away: his shots in the air
                leaving = shots.Count(p => team.Any(t => t != null && Vector3.Distance(p.transform.position, t.transform.position + Vector3.up * 1.3f) < 1.5f));
                if (leaving >= 1) break; // one shooter: his shot just out of the muzzle
                yield return null;
            }
            volley = $"{leaving} shots leaving a muzzle, {near} shots within 11 m";
        }

        /// <summary>The free floor from her chest along a way, up to 8 m.</summary>
        private static float FreeFloor(Vector3 her, Vector3 way) =>
            Physics.SphereCast(her + Vector3.up * 1.0f, 0.3f, way, out RaycastHit hit, 8f, EnvMask(), QueryTriggerInteraction.Ignore) ? hit.distance : 8f;

        /// <summary>Two own frames of an action: over her shoulder to the shooters, and her front three-quarters with the shots
        /// coming in past the lens.</summary>
        private (Vector3 at, Vector3 look, float fov, string tag)[] ActionPoses(Room room, Vector3 shooters)
        {
            var poses = new List<(Vector3, Vector3, float, string)>();
            Vector3 her = lucy.transform.position;
            float floor = room.BaseY;
            Vector3 to = Flat(shooters - her).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, to);
            Vector3 chest = Chest(lucy);
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 back = her - to * 2.0f + side * (1.0f * s);
                back.y = floor + 1.55f;
                if (!room.Contains(back, -0.4f) || Physics.CheckSphere(back, 0.4f, EnvMask(), QueryTriggerInteraction.Ignore)) continue;
                poses.Add((back, Vector3.Lerp(chest, new Vector3(shooters.x, floor + 1.2f, shooters.z), 0.35f), 55f, "shoulder"));
                break;
            }
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 front = her + to * 2.2f + side * (2.0f * s);
                front.y = floor + 1.0f;
                if (!room.Contains(front, -0.4f) || Physics.CheckSphere(front, 0.4f, EnvMask(), QueryTriggerInteraction.Ignore)) continue;
                poses.Add((front, chest + to * 0.6f, 58f, "front"));
                break;
            }
            return poses.ToArray();
        }

        /// <summary>The most open floor of the room minDist to maxDist from the middle of the team, with a clear line from her chest to
        /// the chests of two or more of them (they stand behind the tables: the middle of the team is often behind cover).</summary>
        private static bool OpenSpot(Room room, SoldierBrain[] team, float minDist, float maxDist, out Vector3 spot, out string how)
        {
            spot = Vector3.zero;
            Vector3 shooters = Centroid(team.Select(t => t.transform.position));
            int mask = EnvMask();
            float bestScore = float.MinValue, bestClear = 0f;
            int tried = 0;
            for (float x = room.rect.x + 1f; x <= room.rect.z - 1f; x += 0.5f)
                for (float z = room.rect.y + 1f; z <= room.rect.w - 1f; z += 0.5f)
                {
                    Vector3 p = room.transform.position + new Vector3(x, 0f, z);
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - room.BaseY) > 0.3f) continue;
                    float d = Flat(shooters - hit.position).magnitude;
                    if (d < minDist || d > maxDist) continue;
                    tried++;
                    float clear = 0f;
                    foreach (float r in new[] { 2.6f, 2.2f, 1.8f, 1.4f })
                        if (!Physics.CheckCapsule(hit.position + Vector3.up * (r + 0.1f), hit.position + Vector3.up * Mathf.Max(r + 0.1f, 1.8f), r, mask, QueryTriggerInteraction.Ignore)) { clear = r; break; } // the lower sphere clear of the floor
                    if (clear <= 0f) continue;
                    Vector3 chest = hit.position + Vector3.up * 1.2f;
                    int seen = team.Count(t => t != null && !Physics.Linecast(chest, Vector3.MoveTowards(t.transform.position + Vector3.up * 1.3f, chest, 0.4f), mask, QueryTriggerInteraction.Ignore));
                    if (seen < 2) continue;
                    float score = clear * 10f - Mathf.Abs(d - 8f);
                    if (score > bestScore) { bestScore = score; bestClear = clear; spot = hit.position; }
                }
            how = bestScore > float.MinValue
                ? $"the open spot {spot.ToString("F2")}: {bestClear:0.0} m clear, {Flat(shooters - spot).magnitude:0.0} m from the team ({tried} spots tried)"
                : $"no open spot {minDist:0}-{maxDist:0} m from the team with a clear line ({tried} spots tried): the old spot";
            return bestScore > float.MinValue;
        }

        // ── 3. The parry of the laser stream ──────────────────────────

        private IEnumerator ParryShot()
        {
            Room room = Room.Of(Environment.GetEnvironmentVariable("GB_SHOT_LASER_ROOM") ?? "H7");
            if (room == null) { Record("parry_room", false, "no room"); yield break; }
            if (!Pair(room, 5f, 8f, out Vector3 herAt, out Vector3 himAt, out string how, 1.4f) && !Pair(room, 5f, 8f, out herAt, out himAt, out how)) { Record("parry_place", false, how); yield break; }
            tank.Teleport(herAt, Yaw(himAt - herAt));
            yield return null;
            QuietTheRoom(room, "Shot_Laser");
            Spawn("Shot_Laser", "soldier_laser", himAt, Quaternion.LookRotation(Flat(herAt - himAt)));
            yield return null;
            yield return null;
            GameObject soldier = GameObject.Find("Shot_Laser");
            if (soldier == null || soldier.GetComponent<DummyShooter>() == null) { Record("parry_soldier", false, "the spawn made no laser soldier"); yield break; }
            // As LaserTests: his brain off and his body held, only his gun runs, on his spot.
            SoldierBrain brain = soldier.GetComponent<SoldierBrain>();
            if (brain != null) { brain.enabled = false; brain.Body?.Suspend(true); }
            NavMeshAgent nav = soldier.GetComponent<NavMeshAgent>();
            if (nav != null && nav.isOnNavMesh) nav.isStopped = true;
            DummyShooter gun = soldier.GetComponent<DummyShooter>();
            gun.RequireLineOfSight = false;
            gun.HoldFire = false;
            Record("parry_place", true, $"{room.id}: {how}");
            powers.Select(PowerKind.Blast);
            float w0 = Time.realtimeSinceStartup;
            while (!(gun.Current == DummyShooter.State.Telegraph && gun.SecondsToFire <= Parry.Window - 0.05f) && Time.realtimeSinceStartup - w0 < 15f)
            {
                QuietTheRoom(room, "Shot_Laser");
                yield return null;
            }
            pad.Tap(InputManager.GameAction.Defend);
            w0 = Time.realtimeSinceStartup;
            while (gun.Current != DummyShooter.State.Firing && Time.realtimeSinceStartup - w0 < 3f) yield return null;
            w0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - w0 < 0.6f) yield return null;
            LaserDeflect dome = LaserDeflect.Of(lucy);
            bool parried = dome.Up && dome.Parried;
            Record("parry_bend", parried, $"the gun {gun.Current}, the dome up {dome.Up}, parried {dome.Parried}, the last result {powers.LastResult}");
            if (!parried) { Destroy(soldier); yield break; }
            yield return Shoot("parry", room, Chest(lucy), Chest(soldier), () => ActionPoses(room, soldier.transform.position));
            Destroy(soldier);
        }

        // ── The photo ─────────────────────────────────────────────────

        /// <summary>
        /// Stops the time, then saves the free frames and the game camera's frame. own: poses to try first (null: none). Then the side
        /// view and the low three-quarter view that Frame finds.
        /// </summary>
        private IEnumerator Shoot(string name, Room room, Vector3 a, Vector3 b, Func<(Vector3 at, Vector3 look, float fov, string tag)[]> own)
        {
            PowerArm arm = lucy.GetComponent<PowerArm>();
            float weight0 = arm != null ? arm.Weight : 0f;
            Vector3 hand0 = arm != null ? arm.AimHand : Vector3.zero;
            bool deflecting = powers != null && powers.Deflecting;
            if (!PhotoMode.Enter()) { Record(name + "_photo", false, "the photo mode did not start"); yield break; }
            yield return null; // the marker, the culls and the canvases take the new state
            yield return null;
            // Her power pose (PowerArm) stays in the frozen frame: Bruno, 2026-12-06, "she's just standing there".
            if (arm != null && weight0 > 0.5f)
            {
                float moved = Vector3.Distance(arm.AimHand, hand0);
                Record(name + "_pose", moved < 0.05f, $"the arm weight {weight0:0.00} in play, {arm.Weight:0.00} frozen, the hand moved {moved:0.000} m, deflecting {deflecting}");
            }
            else Note(name + "_pose", $"no power pose at the freeze (the arm weight {weight0:0.00}, deflecting {deflecting})");
            var poses = new List<(Vector3 at, Vector3 look, float fov, string tag)>();
            if (own != null) poses.AddRange(own());
            if (Frame(a, b, room, 1, new[] { 0.35f }, new[] { 1.25f, 1.6f, 0.95f }, 0.45f, out var side, out string sideHow)) poses.Add((side.at, side.look, side.fov, "side"));
            else Note(name + "_side", sideHow);
            // The low three-quarter view from behind her: she is near and large, the far figure small.
            if (Frame(a, b, room, -1, new[] { 0.9f, 1.4f }, new[] { 0.7f, 0.95f }, 0.35f, out var low, out string lowHow)) poses.Add((low.at, low.look, low.fov, "low"));
            else Note(name + "_low", lowHow);
            foreach (var p in poses)
            {
                PhotoMode.SetCamera(p.at, p.look, p.fov);
                yield return null;
                yield return RamGate(name + "_" + p.tag);
                if (!ramOk) continue;
                string file = Path.Combine(folder, $"{name}_{p.tag}.png");
                bool ok = PhotoMode.Capture(file);
                Record($"{name}_{p.tag}", ok, $"camera {p.at.ToString("F2")} to {p.look.ToString("F2")}, lens {p.fov:0}");
            }
            PhotoMode.ResetCamera();
            yield return null;
            yield return RamGate(name + "_game");
            string game = Path.Combine(folder, $"{name}_game.png");
            string camName = FixedCameraDirector.Instance != null ? FixedCameraDirector.Instance.CurrentName : "-";
            if (ramOk) Record($"{name}_game", PhotoMode.Capture(game), "the game camera " + camName);
            // The in-game frame: the game camera with the HUD over it, as the player sees it (Bruno, 2026-12-06: "in-game screenshots
            // (with the ui, with the camera angle)"). The HUD is drawn after the post, as in a clip.
            PhotoMode.ShowHud(true);
            yield return null;
            yield return RamGate(name + "_ingame");
            if (ramOk)
            {
                bool still = FrameRecorder.Ensure().Still(Camera.main, Path.Combine(folder, $"{name}_ingame.png"), PhotoMode.ShotWidth, PhotoMode.ShotHeight);
                Record($"{name}_ingame", still, "the game camera " + camName + " with the HUD");
            }
            PhotoMode.ShowHud(false);
            PhotoMode.Exit();
            yield return null;
            Record(name + "_restored", Time.timeScale > 0f && !PhotoMode.Active && FixedCameraDirector.Instance != null && FixedCameraDirector.Instance.enabled,
                $"time {Time.timeScale:0.00}, the director on {FixedCameraDirector.Instance != null && FixedCameraDirector.Instance.enabled}");
        }

        /// <summary>
        /// A camera to the side of the line from a to b: the first spot over the room's floor, clear of walls and props, that sees both
        /// chests. lookShare: the point it looks at, from a (0) to b (1). The lens takes both figures with a margin.
        /// </summary>
        private static bool Frame(Vector3 a, Vector3 b, Room room, int sideFirst, float[] backShares, float[] heights, float lookShare,
            out (Vector3 at, Vector3 look, float fov) pose, out string how)
        {
            pose = default;
            Vector3 axis = Flat(b - a);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.forward;
            axis.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            Vector3 look = Vector3.Lerp(a, b, lookShare);
            int mask = EnvMask();
            int tried = 0;
            float bestLens = float.MaxValue;
            (Vector3 at, Vector3 look, float fov) best = default;
            string bestHow = "";
            // The nearest clear spot whose lens holds both figures at MaxLens or less: the camera steps back until they fit.
            for (float d = 2.2f; d <= 9.01f; d += 0.4f)
                foreach (int s in new[] { sideFirst, -sideFirst })
                    foreach (float back in backShares)
                        foreach (float h in heights)
                        {
                            tried++;
                            Vector3 at = look + side * (s * d) - axis * (back * d);
                            at.y = room.BaseY + h;
                            if (!room.Contains(at, -0.4f)) continue;
                            if (Physics.CheckSphere(at, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;
                            if (Physics.Linecast(at, a, mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(at, b, mask, QueryTriggerInteraction.Ignore)) continue;
                            Vector3 aim = new Vector3(look.x, Mathf.Lerp(at.y, look.y, 0.7f), look.z);
                            float lens = LensFor(at, aim, a, b);
                            if (lens < bestLens) { bestLens = lens; best = (at, aim, lens); bestHow = $"side {s}, {d:0.0} m out, back {back:0.00}, {h:0.00} m up, lens {lens:0} (a small room: the widest lens allowed)"; }
                            if (lens > MaxLens) continue;
                            pose = (at, aim, Mathf.Max(lens, MinLens));
                            how = $"side {s}, {d:0.0} m out, back {back:0.00}, {h:0.00} m up, lens {lens:0}";
                            return true;
                        }
            // A small room (G3 is 6 m deep): the clear spot with the narrowest lens, up to WideLens.
            if (bestLens <= WideLens) { pose = best; how = bestHow; return true; }
            how = $"no clear spot with both figures in a {WideLens:0} degree lens in {tried} tries (the best lens {bestLens:0})";
            return false;
        }

        private const float MaxLens = 62f, WideLens = 80f, MinLens = 34f;

        /// <summary>The vertical lens that holds both figures (their heads and feet) with a margin, in 16:9.</summary>
        private static float LensFor(Vector3 at, Vector3 look, Vector3 a, Vector3 b)
        {
            Quaternion inv = Quaternion.Inverse(Quaternion.LookRotation(look - at, Vector3.up));
            float v = 0f, h = 0f;
            foreach (Vector3 c in new[] { a, b })
                foreach (Vector3 p in new[] { c + Vector3.up * 0.6f, c - Vector3.up * 1.2f, c + Vector3.right * 0.4f, c - Vector3.right * 0.4f })
                {
                    Vector3 l = inv * (p - at);
                    if (l.z < 0.1f) continue;
                    v = Mathf.Max(v, Mathf.Atan(Mathf.Abs(l.y) / l.z));
                    h = Mathf.Max(h, Mathf.Atan(Mathf.Abs(l.x) / l.z));
                }
            float fromH = 2f * Mathf.Atan(Mathf.Tan(h) / (16f / 9f));
            return Mathf.Max(2f * v, fromH) * Mathf.Rad2Deg * 1.2f + 4f;
        }

        /// <summary>Two floor spots in the room, minDist to maxDist apart, with a clear line between the chests: the longest pair.</summary>
        private static bool Pair(Room room, float minDist, float maxDist, out Vector3 her, out Vector3 him, out string how, float herClear = 0f)
        {
            her = him = Vector3.zero;
            var spots = new List<Vector3>();
            int mask = EnvMask();
            for (float x = room.rect.x + 0.8f; x <= room.rect.z - 0.8f; x += 0.6f)
                for (float z = room.rect.y + 0.8f; z <= room.rect.w - 0.8f; z += 0.6f)
                {
                    Vector3 p = room.transform.position + new Vector3(x, 0f, z);
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - room.BaseY) > 0.3f) continue;
                    if (Physics.CheckCapsule(hit.position + Vector3.up * 0.5f, hit.position + Vector3.up * 1.6f, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;
                    spots.Add(hit.position);
                }
            float best = 0f;
            foreach (Vector3 p in spots)
                foreach (Vector3 q in spots)
                {
                    float d = Vector3.Distance(p, q);
                    if (d < minDist || d > maxDist || d <= best) continue;
                    // Open floor round her, so the free camera has room beside her (2026-12-06: no low frame by the console row).
                    if (herClear > 0f && Physics.CheckCapsule(p + Vector3.up * (herClear + 0.1f), p + Vector3.up * Mathf.Max(herClear + 0.1f, 1.6f), herClear, mask, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.SphereCast(p + Vector3.up * 1.2f, 0.25f, (q - p).normalized, out _, d, mask, QueryTriggerInteraction.Ignore)) continue;
                    best = d; her = p; him = q;
                }
            how = best > 0f ? $"she at {her.ToString("F2")}, he at {him.ToString("F2")}, {best:0.0} m apart ({spots.Count} clear spots)" : $"no pair {minDist:0}-{maxDist:0} m apart with a clear line ({spots.Count} clear spots)";
            return best > 0f;
        }

        // ── Helpers ───────────────────────────────────────────────────

        private static GameObject Spawn(string label, string kind, Vector3 at, Quaternion facing)
        {
            if (Resources.Load<GameObject>(EnemySpawn.Folder + kind) == null) return null;
            var marker = new GameObject(label);
            marker.SetActive(false);
            marker.transform.SetPositionAndRotation(at, facing);
            marker.AddComponent<EnemySpawn>().kind = kind;
            marker.SetActive(true); // the figure takes the marker's place and name on its first frame
            return marker;
        }

        /// <summary>Every other figure of the room goes: the frame holds the staged ones only.</summary>
        private static void QuietTheRoom(Room room, string keep)
        {
            foreach (DummyShooter s in FindObjectsByType<DummyShooter>(FindObjectsSortMode.None))
                if (s.name != keep && Room.At(s.transform.position + Vector3.up * 0.1f) == room) s.gameObject.SetActive(false);
            foreach (CivilianBrain c in FindObjectsByType<CivilianBrain>(FindObjectsSortMode.None))
                if (Room.At(c.transform.position + Vector3.up * 0.1f) == room) c.gameObject.SetActive(false);
        }

        /// <summary>Breaks up to max props near her on the line to the shooters, so their pieces fly in the frame.</summary>
        private static int BreakNear(Vector3 her, Vector3 shooters, float radius, int max)
        {
            Vector3 dir = Flat(shooters - her).normalized;
            int n = 0;
            foreach (Breakable b in Breakable.All.Where(b => b != null && !b.IsBroken && b.isActiveAndEnabled)
                         .OrderBy(b => Vector3.Distance(b.Bounds.center, her)))
            {
                Vector3 to = Flat(b.Bounds.center - her);
                if (to.magnitude > radius || Vector3.Dot(to.normalized, dir) < 0.2f) continue;
                b.Break(b.Bounds.center, -dir);
                if (++n >= max) break;
            }
            return n;
        }

        private static List<EnemyProjectile> Projectiles() =>
            FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None).Where(p => p != null && p.gameObject.activeInHierarchy).ToList();

        private static Vector3 Chest(GameObject figure)
        {
            Animator animator = figure.GetComponentInChildren<Animator>();
            Transform bone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
            return bone != null ? bone.position : figure.transform.position + Vector3.up * 1.2f;
        }

        private static Bounds BoundsOf(GameObject root)
        {
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = all.Length > 0 ? all[0].bounds : new Bounds(root.transform.position, Vector3.one);
            foreach (Renderer r in all) b.Encapsulate(r.bounds);
            return b;
        }

        private static Vector3 Snap(Vector3 v)
        {
            v = Flat(v);
            return Mathf.Abs(v.x) > Mathf.Abs(v.z) ? new Vector3(Mathf.Sign(v.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        private static Vector3 OnNav(Vector3 p) => NavMesh.SamplePosition(p, out NavMeshHit hit, 1.0f, NavMesh.AllAreas) ? hit.position : p;
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        private static Vector3 Centroid(IEnumerable<Vector3> points)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Vector3 p in points) { sum += p; n++; }
            return n > 0 ? sum / n : Vector3.zero;
        }

        /// <summary>The walls, the floors and the props: no figure, no debris.</summary>
        private static int EnvMask()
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
            if (PhotoMode.Active) PhotoMode.Exit();
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"storeshots\",\n  \"pass\": ").Append(pass ? "true" : "false")
              .Append(",\n  \"folder\": \"").Append(Esc(folder)).Append("\",\n  \"steps\": [\n");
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
            }
            Debug.Log($"[StoreShots] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)} folder={folder}");
            RunTelemetry.Event("storeshots_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
