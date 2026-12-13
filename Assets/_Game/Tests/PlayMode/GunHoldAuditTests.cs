#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The gun hold audit (Bruno, 2026-11-28: "how are they holding their guns, in all poses?"). Each armed kind stands alone on an
    /// open floor of Act1 (the puzzle mode: no enemies) and goes through the poses of the game: idle, a scripted walk, then the fight
    /// with her 6 m ahead: each move by its pace (walk, run, sprint), the aim, the shot (the frame of the flash and 0.12 s later), the
    /// low ready after the shot, the melee wind-up and strike (when the kind has one) and a hit flinch. Two stops of the world
    /// (Time.timeScale 0 for 0.6 s: the pause, the inventory, the impact frames) in the aim and at the shot. Each pose: two close
    /// stills (front right and left side, about 1.6 m away at chest height) and the numbers of the hold. Every frame goes into a CSV,
    /// and the first fault frame of each pose gets its own stills. The game has no reload (DummyShooter has no such state).
    /// The numbers: the right palm (half way from the hand bone to the middle finger's first joint) against its fitted place on the
    /// gun (where EnemyGun.PlaceGun puts the gun for the hand of this frame), and against the gun's root (the grip point, info only:
    /// the fit holds the gun 7 to 14 cm from it); the left wrist against its IK target on the fore grip, and the left palm against
    /// the support point (info); the barrel against the line to the aim point (aim and shot); the barrel's pitch; the gun's roll
    /// about the barrel (its up against the world up). A FAULT: a hand more than 6 cm off its place, the barrel more than 15 degrees
    /// off the aim line, a roll over 30 degrees, or a pose that moves in a stop of the world.
    /// THE PISTOL IN BOTH HANDS (Bruno, 2026-12-13: "the enemy holding only a pistol keeps its other arm drooped in a weird way. have
    /// them hold the pistol with both hands"): a pistol holder with no shield, no baton out, not in a melee wind-up or strike, and not
    /// leading a civilian, has his left palm within CupLimit of his right palm. A still with the left hand off the pistol fails the
    /// test (not only in strict mode), and so does a pose with more than CupFrames such frames. Each still also has a view from the
    /// game's own fixed camera that sees him best (view "game", with his box on that frame in stills.jsonl). GB_AUDIT_ONE_HAND=1 gives
    /// the hold before that ruling (EnemyGun.OneHandPistols), for the before stills: then the pistol kinds fail, as they should.
    /// The test fails when a kind does not spawn or a pose has no still; GB_AUDIT_STRICT=1 also fails on a fault. GB_AUDIT_KINDS
    /// (commas) limits the kinds. Output: persistentDataPath/bot_run/gun_holds_audit/ (stills.jsonl, frames_*.csv, *.png).
    /// Batch: tools/unity.sh test playmode GunHoldAuditTests.
    /// </summary>
    public class GunHoldAuditTests
    {
        public const float HandLimit = 0.06f, AimLimit = 15f, RollLimit = 30f;
        /// <summary>The most the left palm may be from the right palm on a two-hand pistol, metres (the cup: about 4 to 9 cm), PROPOSED.</summary>
        public const float CupLimit = 0.12f;
        /// <summary>The most frames of one pose with the left hand off a two-hand pistol (the blend back after a strike), PROPOSED.</summary>
        public const int CupFrames = 6;
        private static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        private static string OutDir => Path.Combine(Application.persistentDataPath, "bot_run", "gun_holds_audit");
        private const int ShotWidth = 800, ShotHeight = 600;

        private GameObject lucy;
        private TankController tank;
        private readonly List<string> problems = new List<string>();
        private int faultStills;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            problems.Clear();
            EnemyGun.OneHandPistols = Environment.GetEnvironmentVariable("GB_AUDIT_ONE_HAND") == "1";
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_gunhold_audit");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            Directory.CreateDirectory(OutDir);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            // The room fight takes the level as the game has it; the lineup takes the puzzle mode (no enemies).
            Act1PuzzleMode.Requested = !TestContext.CurrentContext.Test.Name.Contains("RoomFight");
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 40f);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            tank = lucy.GetComponent<TankController>();
            foreach (Health h in lucy.GetComponentsInChildren<Health>()) h.SetInvulnerable(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            EnemyGun.OneHandPistols = false;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
        }

        /// <summary>Every armed kind of InvectorEnemyFactory.SpecForKind ("+baton": EnemySpawn.baton, the guards of the ward and the Hold).</summary>
        public static readonly string[] Kinds =
        {
            "soldier_rifle", "soldier_shotgun", "soldier_pistol", "soldier_shield", "soldier_grenades", "soldier_gas", "soldier_laser",
            "guard_pistol", "guard_pistol+baton", "guard_shield", "toll_guard_pistol", "labworker_pistol", "labworker_knife", "power_armour", "power_armour_guns",
        };

        // One kind for each load of Act1: in one load, the kinds after the first ones stood in the Move phase with no step and never
        // aimed (the first run, 2026-11-28: the guards and the power armour after another figure), so each kind gets a fresh level.
        [UnityTest, Timeout(600000)]
        public IEnumerator Audit([ValueSource(nameof(Kinds))] string kind) { yield return Audit(new[] { kind }); }

        /// <summary>
        /// The real fight (Bruno, 2026-11-28: "in the muzzle flash the soldier is clearly not holding the rifle correctly", a G room,
        /// "the first shot"): Act1 as the game has it, she stands (unhurt) in the G room with the most rifle soldiers, and every armed
        /// figure of the level gets the probe. 45 s of the fight: the first shot of each figure in her room gets its stills, and so does
        /// the first fault frame of any figure (the level's sleep, the cover, the team and the scripts are all on).
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Audit_RoomFight()
        {
            var all = UnityEngine.Object.FindObjectsByType<EnemyGun>(FindObjectsSortMode.InstanceID)
                .Where(g => g.Model != null && g.GetComponent<SoldierBrain>() != null && g.GetComponent<DummyShooter>() != null).ToList();
            Assert.IsNotEmpty(all, "armed figures in Act1");
            Room pick = all.Select(g => Room.At(g.transform.position + Vector3.up * 0.1f)).Where(r => r != null && r.id.StartsWith("G", StringComparison.Ordinal)).Distinct()
                .OrderByDescending(r => all.Count(g => Room.At(g.transform.position + Vector3.up * 0.1f) == r && g.GetComponent<DummyShooter>().WeaponKind == DummyShooter.Weapon.Rifle))
                .ThenByDescending(r => all.Count(g => Room.At(g.transform.position + Vector3.up * 0.1f) == r)).FirstOrDefault();
            Assert.IsNotNull(pick, "a G room with armed figures");
            var inRoom = all.Where(g => Room.At(g.transform.position + Vector3.up * 0.1f) == pick).ToList();
            Debug.Log($"[GunHoldAudit] the room fight: {pick.id}, {inRoom.Count} armed figures there ({string.Join(", ", inRoom.Select(g => g.name + ":" + g.GetComponent<DummyShooter>().WeaponKind))}), {all.Count} in the level");
            // Every armed figure gets the probe; the stills only for the figures of her room.
            var ctxs = new List<Ctx>();
            foreach (EnemyGun g in all)
            {
                var c = new Ctx { spec = "fight", kind = g.name, tag = "fight_" + pick.id + "_" + g.name.Replace(' ', '_') + "_" + ctxs.Count, body = g.gameObject,
                    animator = g.GetComponent<Animator>(), gun = g, shooter = g.GetComponent<DummyShooter>(), brain = g.GetComponent<SoldierBrain>() };
                if (c.animator == null || c.animator.GetBoneTransform(HumanBodyBones.RightHand) == null) continue;
                c.probe = g.gameObject.AddComponent<Probe>();
                c.probe.Init(c, Path.Combine(OutDir, "frames_" + c.tag + ".csv"));
                c.probe.label = "fight";
                ctxs.Add(c);
            }
            // She stands at the floor point of the room nearest its middle, facing the nearest figure.
            Vector3 at = NavMesh.SamplePosition(pick.Centre + Vector3.up * 0.3f, out NavMeshHit hit, 4f, NavMesh.AllAreas) ? hit.position : pick.Centre;
            EnemyGun nearest = inRoom.OrderBy(g => Vector3.Distance(g.transform.position, at)).FirstOrDefault();
            Face(at, nearest != null ? nearest.transform.position : at + Vector3.forward);
            var shots = ctxs.ToDictionary(c => c, c => c.gun.Shots);
            var seen = new HashSet<Ctx>();
            int fired = 0;
            float t0 = Time.time;
            while (Time.time - t0 < 45f)
            {
                yield return null;
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                foreach (Ctx c in ctxs)
                {
                    if (c.body == null || c.probe == null) continue;
                    bool mine = inRoom.Contains(c.gun);
                    if (c.gun.Shots != shots[c] && seen.Add(c))
                    {
                        fired++;
                        Debug.Log($"[GunHoldAudit] FIRST SHOT {c.tag} at {Time.time - t0:0.0} s: {c.probe.Last.Text()}");
                        if (mine)
                        {
                            yield return null; // the bones of the frame of the shot
                            yield return Still(c, "first_shot");
                        }
                    }
                    if (c.probe.PendingFault != null)
                    {
                        string why = c.probe.PendingFault;
                        c.probe.PendingFault = null;
                        Debug.Log($"[GunHoldAudit] FIGHT FAULT {c.tag}: {why}; {c.probe.Last.Text()}");
                        if (mine || Vector3.Distance(c.body.transform.position, lucy.transform.position) < 15f) yield return Still(c, "fault_fight", why);
                    }
                }
            }
            foreach (Ctx c in ctxs) { if (c.probe != null) { c.probe.Summary(); c.probe.Close(); } }
            Debug.Log($"[GunHoldAudit] the room fight: {fired} figures fired in 45 s");
            Assert.Greater(fired, 0, "a figure fired in the room fight");
        }

        private IEnumerator Audit(params string[] specs)
        {
            string[] only = (Environment.GetEnvironmentVariable("GB_AUDIT_KINDS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (only.Length > 0) specs = specs.Where(s => only.Contains(s)).ToArray();
            if (specs.Length == 0) { Assert.Ignore("no kind of this group in GB_AUDIT_KINDS"); yield break; }
            Spot spot = FindSpot();
            Assert.IsTrue(spot.found, "an open floor in Act1 for the lineup");
            Debug.Log($"[GunHoldAudit] the spot: room {spot.room.id}, at {spot.pos.ToString("F2")}, facing {spot.dir.ToString("F2")}, clear {spot.ahead:0.0} m ahead and {spot.behind:0.0} m behind");
            faultStills = 0;
            foreach (string spec in specs) yield return AuditKind(spec, spot);
            foreach (string p in problems) Debug.LogWarning("[GunHoldAudit] PROBLEM " + p);
            Assert.IsEmpty(problems, "every kind spawned and went through its poses: " + string.Join("; ", problems));
            if (Environment.GetEnvironmentVariable("GB_AUDIT_STRICT") == "1") Assert.AreEqual(0, faultStills, "hold faults (GB_AUDIT_STRICT)");
        }

        // ── One kind ─────────────────────────────────────────────────

        internal sealed class Ctx
        {
            public string spec, kind, tag;
            public GameObject body;
            public Animator animator;
            public EnemyGun gun;
            public DummyShooter shooter;
            public SoldierBrain brain;
            public Probe probe;
            public float height = 1.8f;
            public readonly List<string> poses = new List<string>();
            public bool watchMoves;
        }

        private IEnumerator AuditKind(string spec, Spot spot)
        {
            string kind = spec.Split('+')[0];
            bool baton = spec.EndsWith("+baton", StringComparison.Ordinal);
            string tag = spec.Replace('+', '_');
            if (Resources.Load<GameObject>(EnemySpawn.Folder + kind) == null) { problems.Add($"{tag}: no prefab Resources/Enemies/{kind}"); yield break; }
            string flag = "gb_audit_wake_" + tag + "_" + Time.frameCount;
            Face(spot.pos + spot.dir * 6f, spot.pos);
            yield return Frames(0.3f);
            string label = "Audit_" + tag;
            var marker = new GameObject(label);
            marker.SetActive(false);
            marker.transform.SetPositionAndRotation(spot.pos, Quaternion.LookRotation(spot.dir, Vector3.up));
            EnemySpawn es = marker.AddComponent<EnemySpawn>();
            es.kind = kind;
            es.baton = baton;
            es.passiveUntilFlag = flag;
            marker.SetActive(true);
            yield return null;
            var c = new Ctx { spec = spec, kind = kind, tag = tag, body = GameObject.Find(label) };
            if (c.body == null) { problems.Add($"{tag}: no figure after the spawn"); yield break; }
            c.animator = c.body.GetComponent<Animator>();
            c.gun = c.body.GetComponent<EnemyGun>();
            c.shooter = c.body.GetComponent<DummyShooter>();
            c.brain = c.body.GetComponent<SoldierBrain>();
            if (c.animator == null || c.gun == null || c.shooter == null || c.brain == null)
            {
                problems.Add($"{tag}: not an armed soldier figure (animator {c.animator != null}, gun {c.gun != null}, shooter {c.shooter != null}, brain {c.brain != null})");
                UnityEngine.Object.Destroy(c.body);
                yield break;
            }
            var bounds = new Bounds(c.body.transform.position, Vector3.zero);
            foreach (SkinnedMeshRenderer r in c.body.GetComponentsInChildren<SkinnedMeshRenderer>()) bounds.Encapsulate(r.bounds);
            c.height = Mathf.Clamp(bounds.max.y - c.body.transform.position.y, 1.4f, 3.0f);
            c.probe = c.body.AddComponent<Probe>();
            c.probe.Init(c, Path.Combine(OutDir, "frames_" + tag + ".csv"));
            HoldOffsets.Entry e = c.gun.HoldEntry;
            // The weapon's own size in view (its renderers, no particles): a weapon too small to read is a fault of the look.
            var size = new Bounds();
            int shown = 0;
            if (c.gun.Model != null)
                foreach (Renderer r in c.gun.Model.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) { if (shown++ == 0) size = r.bounds; else size.Encapsulate(r.bounds); }
            Debug.Log(string.Format(IC, "[GunHoldAudit] {0}: the weapon has {1} shown renderers, {2:0.00} m at its longest", tag, shown, shown > 0 ? Mathf.Max(size.size.x, size.size.y, size.size.z) : 0f));
            Debug.Log(string.Format(IC, "[GunHoldAudit] {0}: class {1}, weapon {2}, set {3}, two-hand {4}, clip hold {5} (entry {6}/{7}/{8}, rest fitted {9}, aim fitted {10}, strike fitted {11}), melee {12} slaps {13}, range {14:0.0} min {15:0.0}, height {16:0.00} m, root scale {17}, hand scale {18}, barrel vs gun +z {19:0.0} deg",
                tag, HoldOffsets.ClassOf(c.animator), c.shooter.WeaponKind, c.gun.UpperBody, c.gun.HasLeftGrip, c.gun.ClipHold,
                e?.classId, e?.upperBody, e?.weapon, e?.restFitted, e?.aimFitted, e?.strikeFitted, c.shooter.CanMelee, c.shooter.Slaps,
                c.shooter.Range, c.shooter.MinAttackDistance, c.height, c.body.transform.lossyScale.x.ToString("0.###", IC),
                c.animator.GetBoneTransform(HumanBodyBones.RightHand).lossyScale.x.ToString("0.###", IC),
                c.gun.Model != null && c.gun.Muzzle != null ? Vector3.Angle(c.gun.Model.forward, c.gun.Muzzle.forward) : -1f));

            // 1. Idle: passive (the AI waits for the flag), no target.
            c.probe.label = "idle";
            yield return Frames(1.2f);
            yield return Still(c, "idle");

            // No calm walk: a soldier walks only in the fight or in a script (SoldierBrain.ScriptHold), and neither IEnemyBody.MoveTo
            // nor ScriptHold moved a held figure in the first two runs (no step in 5 s). The moves are the fight's (Tick: move_*).

            // 4. The fight: the flag lets him go, he is alerted with her in front of him.
            // A guard with the baton out only strikes (SoldierBrain.BatonOut): no aim, no shot.
            bool ranged = !baton && DummyShooter.RangedAttackOf(c.shooter.WeaponKind) != DummyShooter.Attack.None && !c.shooter.MeleeOnly;
            float distance = Mathf.Clamp(6f, c.shooter.MinAttackDistance + 0.6f, Mathf.Max(c.shooter.MinAttackDistance + 0.6f, c.shooter.Range - 0.6f));
            StoryFlags.Raise(flag);
            yield return null;
            yield return null;
            c.probe.label = "alert";
            c.watchMoves = true; // from now on each kind of move (walk, run, sprint) gets its stills (Tick)
            if (ranged)
            {
                Face(InFrontOn(c.body.transform, distance, spot.room), c.body.transform.position);
                c.brain.Alert("audit", callOthers: false);
                // 5. Aim: the circle closes.
                c.probe.label = "aim";
                float t0 = Time.time, again = Time.time;
                while (Time.time - t0 < 30f && !(c.shooter.Current == DummyShooter.State.Telegraph && c.shooter.CurrentAttack != DummyShooter.Attack.Melee && c.shooter.TelegraphProgress > 0.45f))
                {
                    if (Time.time - again > 4f && !c.shooter.HoldsSlot)
                    {
                        again = Time.time;
                        Face(InFrontOn(c.body.transform, distance, spot.room), c.body.transform.position);
                        c.brain.Alert("audit", callOthers: false);
                    }
                    yield return Tick(c);
                }
                if (c.shooter.Current != DummyShooter.State.Telegraph) problems.Add($"{tag}: no aim in 30 s (shooter {c.shooter.Current}, brain {c.brain.Current})");
                else
                {
                    yield return Still(c, "aim");
                    yield return Freeze(c, "freeze_aim");
                    // 6. The shot: the first frame after the flash, and 0.12 s later (the vendor's shot clip).
                    int shots = c.gun.Shots;
                    c.probe.label = "shot";
                    float s0 = Time.time;
                    // The laser's stream starts with no OnFired (LaserStream): its shot is the start of the Firing state.
                    bool Fired() => c.gun.Shots != shots || c.shooter.Current == DummyShooter.State.Firing;
                    while (Time.time - s0 < 8f && !Fired()) yield return Tick(c);
                    if (!Fired()) problems.Add($"{tag}: no shot in 8 s after the aim (shooter {c.shooter.Current})");
                    else
                    {
                        yield return null; // the bones of the frame of the shot
                        yield return Still(c, "shot");
                        yield return Freeze(c, "freeze_shot");
                        yield return Frames(0.12f);
                        yield return Still(c, "shot_recoil");
                        // 7. The low ready after the shot (the cooldown).
                        float l0 = Time.time;
                        while (Time.time - l0 < 8f && c.shooter.HoldsSlot) yield return Tick(c);
                        c.probe.label = "lowready";
                        yield return Frames(0.45f);
                        if (!c.shooter.HoldsSlot) yield return Still(c, "lowready");
                        else problems.Add($"{tag}: still aiming 8 s after the shot");
                    }
                }
            }
            else
            {
                c.brain.Alert("audit", callOthers: false);
                yield return Frames(0.5f);
            }

            // 8. The melee strike: she stands in his reach.
            if (c.shooter.CanMelee)
            {
                c.probe.label = "melee_windup";
                float reach = c.shooter.Slaps ? 1.8f : 1.2f;
                int swings = c.gun.MeleeSwings;
                Face(InFrontOn(c.body.transform, reach, spot.room), c.body.transform.position);
                c.brain.Alert("audit", callOthers: false);
                float m0 = Time.time, again = Time.time;
                bool windup = false;
                while (Time.time - m0 < 14f && c.gun.MeleeSwings == swings)
                {
                    if (!windup && c.shooter.CurrentAttack == DummyShooter.Attack.Melee && c.shooter.Current == DummyShooter.State.Telegraph && c.shooter.TelegraphProgress > 0.6f)
                    {
                        windup = true;
                        yield return Still(c, "melee_windup");
                    }
                    if (Time.time - again > 3f && !c.shooter.HoldsSlot)
                    {
                        again = Time.time;
                        Face(InFrontOn(c.body.transform, reach, spot.room), c.body.transform.position);
                    }
                    yield return Tick(c);
                }
                if (c.gun.MeleeSwings == swings) problems.Add($"{tag}: no strike in 14 s");
                else
                {
                    c.probe.label = "melee_strike";
                    yield return Frames(0.1f);
                    yield return Still(c, "melee_strike");
                    yield return Frames(0.6f);
                }
            }

            // 9. The move when alerted: she stands far ahead, he comes for her.
            if (!c.poses.Any(p => p.StartsWith("move_run", StringComparison.Ordinal) || p.StartsWith("move_sprint", StringComparison.Ordinal)))
            {
                c.probe.label = "chase";
                Face(InFrontOn(c.body.transform, Mathf.Min(spot.ahead, 9f), spot.room), c.body.transform.position);
                c.brain.Alert("audit", callOthers: false);
                float a0 = Time.time;
                while (Time.time - a0 < 6f && !c.poses.Any(p => p.StartsWith("move_run", StringComparison.Ordinal) || p.StartsWith("move_sprint", StringComparison.Ordinal))) yield return Tick(c);
                if (!c.poses.Any(p => p.StartsWith("move_", StringComparison.Ordinal))) Debug.Log($"[GunHoldAudit] {tag}: no alert move in 5 s (speed {c.probe.Speed:0.0}, shooter {c.shooter.Current}, brain {c.brain.Current})");
            }

            // 10. The hit flinch (last: a hit adds fear, a lab worker may run).
            c.watchMoves = false;
            c.probe.label = "flinch";
            Transform chest = c.animator.GetBoneTransform(HumanBodyBones.Chest) ?? c.body.transform;
            HitEventBus.Raise(new HitInfo
            {
                Attacker = lucy, Victim = c.body, HitTransform = chest, HitPoint = chest.position,
                HitNormal = (lucy.transform.position - chest.position).normalized, DamageAmount = 5f, DamageType = DamageType.PsychicBlast, Charge = 0.2f,
            });
            yield return Frames(0.15f);
            yield return Still(c, "flinch");
            yield return Frames(0.4f);

            c.probe.Summary();
            foreach (KeyValuePair<string, int> off in c.probe.CupOff)
                if (off.Value > CupFrames) problems.Add($"{tag}: the left hand off the pistol in {off.Value} frames of {off.Key}");
            foreach (string pose in new[] { "idle" }) if (!c.poses.Contains(pose)) problems.Add($"{tag}: no still of {pose}");
            if (ranged) foreach (string pose in new[] { "aim", "shot" }) if (!c.poses.Contains(pose)) problems.Add($"{tag}: no still of {pose}");
            c.probe.Close();
            UnityEngine.Object.Destroy(c.body);
            yield return Frames(0.5f);
        }

        // ── Waits ────────────────────────────────────────────────────

        /// <summary>One frame: a cutscene is skipped, and the first fault frame of a pose gets its stills.</summary>
        private IEnumerator Tick(Ctx c)
        {
            yield return null;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            if (c != null && c.watchMoves && c.probe != null && c.probe.SmoothSpeed > 0.6f && !c.shooter.HoldsSlot)
            {
                // A move of the fight, named by its pace (IEnemyBody.MoveSpeed: walk, run, sprint).
                string pace = c.probe.SmoothSpeed < 2.2f ? "move_walk" : c.probe.SmoothSpeed < 4.5f ? "move_run" : "move_sprint";
                if (!c.poses.Contains(pace))
                {
                    string was = c.probe.label;
                    c.probe.label = pace;
                    yield return Still(c, pace);
                    c.probe.label = was;
                }
            }
            if (c != null && c.probe != null && c.probe.PendingFault != null)
            {
                string why = c.probe.PendingFault;
                c.probe.PendingFault = null;
                yield return Still(c, "fault_" + c.probe.label, why);
            }
        }

        private IEnumerator Frames(float seconds, Ctx c = null)
        {
            float t0 = Time.time;
            while (Time.time - t0 < seconds) { yield return null; if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip(); }
        }

        private IEnumerator WhenMoving(Ctx c, float speed, float after, float timeout)
        {
            float t0 = Time.time, fast = -1f;
            while (Time.time - t0 < timeout)
            {
                if (c.probe.Speed >= speed) { if (fast < 0f) fast = Time.time; if (Time.time - fast >= after) yield break; }
                else fast = -1f;
                yield return Tick(c);
            }
            Debug.Log($"[GunHoldAudit] {c.tag}: {c.probe.label} under {speed:0.0} m/s for {timeout:0} s (now {c.probe.Speed:0.00})");
        }

        private IEnumerator WaitStill(Ctx c, float timeout)
        {
            float t0 = Time.time;
            yield return Frames(0.3f);
            while (Time.time - t0 < timeout && c.probe.Speed > 0.15f) yield return Tick(c);
            yield return Frames(0.3f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }

        /// <summary>She stands at the point, facing the place.</summary>
        private void Face(Vector3 at, Vector3 toward)
        {
            Vector3 d = toward - at;
            d.y = 0f;
            tank.Teleport(at + Vector3.up * 0.05f, d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d).eulerAngles.y : 0f);
        }

        /// <summary>A point on the floor (the NavMesh at his height, in the room) this far from him: in front first, then around.</summary>
        private static Vector3 InFrontOn(Transform him, float metres, Room room)
        {
            foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 120f, -120f, 180f })
            {
                Vector3 p = him.position + Quaternion.Euler(0f, turn, 0f) * him.forward * metres;
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 0.6f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - him.position.y) < 0.5f && room.Contains(hit.position, -0.4f)
                    && !NavMesh.Raycast(him.position, hit.position, out _, NavMesh.AllAreas)) return hit.position;
            }
            return him.position + him.forward * metres;
        }

        // ── The spot ─────────────────────────────────────────────────

        private struct Spot
        {
            public bool found;
            public Room room;
            public Vector3 pos, dir;
            public float ahead, behind, score;
        }

        private static readonly int Obstacles = LayerMask.GetMask("Default", "BlockAIRayCast", "Pushable", "StopMove");

        /// <summary>An open floor: a line 7.2 m ahead and 3.4 m behind with no obstacle, room for the cameras at his sides.</summary>
        private static Spot FindSpot()
        {
            string[] order = { "G18", "G2", "G5", "G8", "U1", "W18", "G17", "G16", "G6", "G4" };
            foreach (string id in order)
            {
                Room r = Room.Of(id);
                if (r == null) continue;
                var best = new Spot();
                Vector3 c = r.Centre;
                for (int dx = -16; dx <= 16; dx++)
                    for (int dz = -16; dz <= 16; dz++)
                    {
                        Vector3 p = new Vector3(c.x + dx, r.BaseY, c.z + dz);
                        if (!r.Contains(p, -1.2f)) continue;
                        if (!NavMesh.SamplePosition(p + Vector3.up * 0.2f, out NavMeshHit hit, 0.4f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - r.BaseY) > 0.3f) continue;
                        p = hit.position;
                        if (Physics.CheckCapsule(p + Vector3.up * 0.8f, p + Vector3.up * 1.9f, 0.6f, Obstacles, QueryTriggerInteraction.Ignore)) continue;
                        for (int k = 0; k < 8; k++)
                        {
                            Vector3 dir = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                            Vector3 right = Vector3.Cross(Vector3.up, dir);
                            if (!Clear(p, dir, 7.2f, r) || !Clear(p, -dir, 3.4f, r)) continue;
                            Vector3 cr = p + Vector3.up * 1.3f + (dir + right).normalized * 1.8f, cl = p + Vector3.up * 1.3f - right * 1.8f;
                            if (!r.Contains(cr, -0.3f) || !r.Contains(cl, -0.3f)) continue;
                            if (Physics.CheckSphere(cr, 0.3f, Obstacles, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(cl, 0.3f, Obstacles, QueryTriggerInteraction.Ignore)) continue;
                            float score = 0f;
                            for (int j = 0; j < 8; j++)
                            {
                                Vector3 d = Quaternion.Euler(0f, j * 45f, 0f) * Vector3.forward;
                                score += Physics.Raycast(p + Vector3.up * 1.2f, d, out RaycastHit h, 4f, Obstacles, QueryTriggerInteraction.Ignore) ? h.distance : 4f;
                            }
                            if (!best.found || score > best.score)
                                best = new Spot { found = true, room = r, pos = p, dir = dir, ahead = Reach(p, dir, r), behind = Reach(p, -dir, r), score = score };
                        }
                    }
                if (best.found) return best;
            }
            return new Spot();
        }

        private static bool Clear(Vector3 p, Vector3 dir, float length, Room r)
        {
            Vector3 end = p + dir * length;
            if (!r.Contains(end, -0.6f)) return false;
            if (Physics.SphereCast(p + Vector3.up * 1.2f, 0.45f, dir, out _, length, Obstacles, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.SphereCast(p + Vector3.up * 0.55f, 0.45f, dir, out _, length, Obstacles, QueryTriggerInteraction.Ignore)) return false;
            return !NavMesh.Raycast(p, end, out _, NavMesh.AllAreas);
        }

        private static float Reach(Vector3 p, Vector3 dir, Room r)
        {
            float d = 0f;
            while (d < 14f && Clear(p, dir, d + 0.5f, r)) d += 0.5f;
            return d;
        }

        // ── The stills ───────────────────────────────────────────────

        /// <summary>Two close stills (front right, left side) and the numbers of the hold now (the probe's last frame).</summary>
        private IEnumerator Still(Ctx c, string pose, string why = null, string extraFault = null)
        {
            if (c.body == null) yield break;
            if (!pose.StartsWith("fault_", StringComparison.Ordinal)) c.poses.Add(pose);
            else faultStills++;
            Probe.Sample s = c.probe.Last;
            if (!string.IsNullOrEmpty(extraFault)) s.faults = string.IsNullOrEmpty(s.faults) ? extraFault : s.faults + "; " + extraFault;
            if (s.cupCheck && s.lCup > CupLimit && !pose.StartsWith("fault_", StringComparison.Ordinal))
                problems.Add(string.Format(IC, "{0} {1}: the left hand {2:0.0} cm off the pistol", c.tag, pose, s.lCup * 100f));
            if (c.shooter.WeaponKind == DummyShooter.Weapon.Pistol) Debug.Log($"[GunHoldAudit] CUP {c.tag} {pose}: {c.probe.CupText()}");
            Transform chestBone = c.animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? c.animator.GetBoneTransform(HumanBodyBones.Chest) ?? c.body.transform;
            Vector3 chest = chestBone.position;
            Vector3 gunAt = c.gun.Model != null && !c.gun.Dropped ? c.gun.Model.position : c.animator.GetBoneTransform(HumanBodyBones.RightHand).position;
            Vector3 look = Vector3.Lerp(chest, gunAt, 0.4f);
            float dist = 1.6f * Mathf.Max(1f, c.height / 1.8f);
            Vector3 f = Vector3.ProjectOnPlane(c.body.transform.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            var views = new[] { ("fr", (f + r).normalized), ("left", -r) };
            var files = new List<string>();
            // The lock silhouette (LockSilhouette: her lock on him) draws red over the body in a test camera: off for the stills.
            var twins = new List<Renderer>();
            foreach (Renderer rr in c.body.GetComponentsInChildren<Renderer>())
                if (rr.enabled && rr.sharedMaterial != null && rr.sharedMaterial.shader != null && rr.sharedMaterial.shader.name.Contains("Silhouette")) { rr.enabled = false; twins.Add(rr); }
            foreach ((string view, Vector3 dir) in views)
            {
                Vector3 eye = look + dir * dist;
                eye.y = chest.y;
                bool clear = false;
                foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f })
                {
                    Vector3 e = look + Quaternion.Euler(0f, turn, 0f) * dir * dist;
                    e.y = chest.y;
                    if (ClearLine(e, look, c.body.transform)) { eye = e; clear = true; break; }
                }
                var go = new GameObject("GunHoldAudit_Cam");
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 50f;
                cam.nearClipPlane = 0.05f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                var fill = go.AddComponent<Light>(); // a soft fill at the camera, so the hands read
                fill.type = LightType.Point;
                fill.range = 5f;
                fill.intensity = 1.2f;
                fill.shadows = LightShadows.None;
                string file = $"{c.tag}_{pose}_{view}.png";
                bool ok = ShotRenderer.Render(cam, Path.Combine(OutDir, file), ShotWidth, ShotHeight, true);
                UnityEngine.Object.Destroy(go);
                if (!ok) problems.Add($"{c.tag}: the still {file} did not render");
                files.Add(file + (clear ? "" : " (view blocked)"));
            }
            string gameView = GameView(c, pose, out string gameCam, out Rect box);
            if (gameView != null) files.Add(gameView);
            foreach (Renderer rr in twins) if (rr != null) rr.enabled = true;
            string line = c.probe.Json(s, c.tag, pose, files, why, gameCam, box);
            File.AppendAllText(Path.Combine(OutDir, "stills.jsonl"), line + "\n");
            Debug.Log($"[GunHoldAudit] STILL {c.tag} {pose}: {s.Text()}{(why != null ? " (first fault frame: " + why + ")" : "")}");
            yield return null;
        }

        /// <summary>
        /// The figure as the player sees him: of the game's fixed cameras (FixedCamera) that have his chest, hips and both hands in view
        /// with a clear line (any collider but his and hers), the one where he is tallest on the frame and most from his front, rendered through the game's own camera (its grade) at twice
        /// 1280 x 720, so a crop of him still reads. Returns the file name, or null with no such camera. The box is his body on that
        /// frame, in pixels from the top left.
        /// </summary>
        private string GameView(Ctx c, string pose, out string camName, out Rect box)
        {
            camName = null;
            box = default;
            Camera main = Camera.main;
            if (main == null || c.body == null) return null;
            Transform chestBone = c.animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? c.animator.GetBoneTransform(HumanBodyBones.Chest) ?? c.body.transform;
            Vector3 chest = chestBone.position;
            const int w = 2560, h = 1440;
            float aspect = (float)w / h;
            GlorifiedBody.Cameras.FixedCamera best = null;
            float bestSize = 0f;
            Transform hips = c.animator.GetBoneTransform(HumanBodyBones.Hips), lHand = c.animator.GetBoneTransform(HumanBodyBones.LeftHand), rHand = c.animator.GetBoneTransform(HumanBodyBones.RightHand);
            foreach (GlorifiedBody.Cameras.FixedCamera fc in UnityEngine.Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsSortMode.None))
            {
                Vector3 to = chest - fc.transform.position;
                float d = to.magnitude;
                if (d < 1.5f || d > 22f) continue;
                Vector3 local = Quaternion.Inverse(fc.transform.rotation) * to;
                if (local.z <= 0.1f) continue;
                float vHalf = fc.fieldOfView * 0.5f * Mathf.Deg2Rad, hHalf = Mathf.Atan(Mathf.Tan(vHalf) * aspect);
                if (Mathf.Abs(Mathf.Atan2(local.y, local.z)) > vHalf * 0.85f || Mathf.Abs(Mathf.Atan2(local.x, local.z)) > hHalf * 0.85f) continue;
                bool seen = true;
                foreach (Transform t in new[] { chestBone, hips, lHand, rHand })
                    if (t != null && !OpenLine(fc.transform.position, t.position, c.body.transform)) seen = false;
                if (!seen) continue;
                // His height on the frame (in frame heights), more from his front: a camera behind him does not show the hands.
                float front = Vector3.Dot(Vector3.ProjectOnPlane(-to, Vector3.up).normalized, Vector3.ProjectOnPlane(c.body.transform.forward, Vector3.up).normalized);
                if (front < -0.2f) continue;
                float size = c.height / (d * Mathf.Tan(vHalf)) * (0.6f + 0.4f * front);
                if (size <= bestSize) continue;
                best = fc;
                bestSize = size;
            }
            if (best == null) return null;
            camName = best.cameraName;
            Vector3 p0 = main.transform.position;
            Quaternion r0 = main.transform.rotation;
            float fov0 = main.fieldOfView;
            try
            {
                main.transform.SetPositionAndRotation(best.transform.position, best.transform.rotation);
                main.fieldOfView = best.fieldOfView;
                main.aspect = (float)w / h; // the still's aspect: the batch screen is 4:3, so the box missed the figure
                var bounds = new Bounds(chest, Vector3.zero);
                foreach (SkinnedMeshRenderer r in c.body.GetComponentsInChildren<SkinnedMeshRenderer>()) bounds.Encapsulate(r.bounds);
                if (c.gun.Model != null) bounds.Encapsulate(c.gun.Model.position);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 v = main.WorldToViewportPoint(corner);
                    x0 = Mathf.Min(x0, v.x * w); x1 = Mathf.Max(x1, v.x * w);
                    y0 = Mathf.Min(y0, (1f - v.y) * h); y1 = Mathf.Max(y1, (1f - v.y) * h);
                }
                box = Rect.MinMaxRect(x0, y0, x1, y1);
                string file = $"{c.tag}_{pose}_game.png";
                if (!ShotRenderer.Render(main, Path.Combine(OutDir, file), w, h, true)) { problems.Add($"{c.tag}: the game still {file} did not render"); return null; }
                return file;
            }
            finally
            {
                main.transform.SetPositionAndRotation(p0, r0);
                main.fieldOfView = fov0;
                main.ResetAspect();
            }
        }

        /// <summary>
        /// The world stops (Time.timeScale 0: the pause, the inventory, the impact frame of the short and of her death,
        /// ImpactFrameController): 0.6 s of real time with the game stopped, then the stills. In a stop nothing moves, so the hand,
        /// the gun and the chest must stay where they were. A FAULT: the palm moved over 3 cm, or the hand or the chest turned over 10 degrees.
        /// </summary>
        private IEnumerator Freeze(Ctx c, string pose)
        {
            Transform hand = c.animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform chest = c.animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? c.animator.GetBoneTransform(HumanBodyBones.Chest);
            string was = c.probe.label;
            c.probe.label = pose;
            float pace = Time.timeScale;
            Time.timeScale = 0f;
            // The frame that reads the new time scale had its time step already: the stop starts one frame later, and the pose to
            // keep is the one at the end of that first stopped frame (read here after the next frame's Update, before its animation).
            yield return null;
            yield return null;
            Vector3 palm0 = hand.position, gun0 = c.gun.Model != null ? c.gun.Model.position : hand.position;
            Quaternion hand0 = hand.rotation, chest0 = chest != null ? chest.rotation : Quaternion.identity;
            float t0 = Time.realtimeSinceStartup;
            int frames = 0;
            while (Time.realtimeSinceStartup - t0 < 0.6f) { yield return null; frames++; }
            float moved = Vector3.Distance(palm0, hand.position), gunMoved = c.gun.Model != null ? Vector3.Distance(gun0, c.gun.Model.position) : 0f;
            float handTurn = Quaternion.Angle(hand0, hand.rotation), chestTurn = chest != null ? Quaternion.Angle(chest0, chest.rotation) : 0f;
            string text = string.Format(IC, "in a stop of {0} frames the hand moved {1:0.0} cm and turned {2:0} deg, the gun moved {3:0.0} cm, the chest turned {4:0} deg", frames, moved * 100f, handTurn, gunMoved * 100f, chestTurn);
            Debug.Log($"[GunHoldAudit] FREEZE {c.tag} {pose}: {text}");
            string fault = moved > 0.03f || gunMoved > 0.03f || handTurn > 10f || chestTurn > 10f ? text : null;
            yield return Still(c, pose, null, fault);
            Time.timeScale = pace;
            c.probe.label = was;
        }

        /// <summary>No collider of any layer between the points (triggers aside), but the figure's and hers.</summary>
        private bool OpenLine(Vector3 from, Vector3 to, Transform figure)
        {
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to) - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(figure) && !h.transform.IsChildOf(lucy.transform)) return false;
            return true;
        }

        private bool ClearLine(Vector3 from, Vector3 to, Transform figure)
        {
            if (Physics.CheckSphere(from, 0.12f, Obstacles, QueryTriggerInteraction.Ignore)) return false;
            foreach (RaycastHit h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), Obstacles, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(figure) && !h.transform.IsChildOf(lucy.transform)) return false;
            return true;
        }

        // ── The probe: the numbers of the hold at the end of each frame ─────────

        [DefaultExecutionOrder(10000)] // after every pose script (EnemyGun 30, GunCable 40, ChokeHold 50): the pose the frame shows
        public sealed class Probe : MonoBehaviour
        {
            public struct Sample
            {
                public int frame;
                public float time, speed, rGap, rOff, lPalm, lWrist, err, pitch, roll, drift, driftAngle, gunUp, palmUp, gunToHandY, lCup;
                public bool aimCheck, valid, cupCheck;
                public string state, attack, phase, faults;

                public string Text() => string.Format(IC,
                    "{0} {1} {2} {3:0.0} m/s; right palm off its grip place {16} cm (to the grip point {4} cm), left palm to support {5} cm, left wrist to IK {6} cm, left palm to right palm {17} cm{18}, barrel off aim {7} deg{8}, pitch {9:0} deg, roll {10} deg, drift from PlaceGun {11} cm / {12} deg, gun root {13:0.00} m over the floor, palm {14:0.00} m{15}",
                    state, attack, phase, speed, Cm(rGap), Cm(lPalm), Cm(lWrist), Num(err), aimCheck ? "" : " (not checked)", pitch, Num(roll), Cm(drift), Num(driftAngle), gunUp, palmUp,
                    string.IsNullOrEmpty(faults) ? ": OK" : ": FAULT " + faults, Cm(rOff), Cm(lCup), cupCheck ? " (two-hand pistol)" : "");
            }

            public string label = "spawn";
            public Sample Last;
            public float Speed, SmoothSpeed;
            public string PendingFault;
            /// <summary>The frames of each pose with the left hand off a two-hand pistol.</summary>
            public readonly Dictionary<string, int> CupOff = new Dictionary<string, int>();
            private Ctx c;
            private Health health;
            private IRagdollBody ragdoll;
            private bool pistolBothHands;
            private Transform lIndex, lLittle;
            private StreamWriter csv;
            private Transform hand, knuckle, lower, lHand, lKnuckle, lLower;
            private Vector3 lastPlace;
            private float aimSince = -1f;
            private bool wasAiming;
            private readonly HashSet<string> faulted = new HashSet<string>();
            private readonly Dictionary<string, float[]> worst = new Dictionary<string, float[]>(); // frames, fault frames, max rGap, max lPalm, max err, max roll, max drift
            private readonly List<string> order = new List<string>();

            internal void Init(Ctx ctx, string csvPath)
            {
                c = ctx;
                Animator a = c.animator;
                hand = a.GetBoneTransform(HumanBodyBones.RightHand);
                knuckle = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                lower = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
                lHand = a.GetBoneTransform(HumanBodyBones.LeftHand);
                lKnuckle = a.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                lLower = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                lIndex = a.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
                lLittle = a.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
                health = c.body.GetComponent<Health>();
                ragdoll = c.body.GetComponent<IRagdollBody>();
                // Every pistol holder holds it in both hands, but a shield guard: his left arm carries the shield.
                pistolBothHands = c.shooter.WeaponKind == DummyShooter.Weapon.Pistol && c.body.GetComponent<EnemyShield>() == null;
                lastPlace = transform.position;
                csv = new StreamWriter(csvPath, false);
                csv.WriteLine("kind,label,frame,time,state,attack,phase,speed,right_palm_to_grip_m,right_palm_off_fit_m,left_palm_to_support_m,left_wrist_to_ik_m,barrel_off_aim_deg,aim_checked,pitch_deg,roll_deg,drift_m,drift_deg,gun_over_floor_m,palm_over_floor_m,faults,left_palm_to_right_palm_m,cup_checked");
            }

            private static Vector3 Palm(Transform h, Transform k, Transform l)
            {
                if (k != null) return Vector3.Lerp(h.position, k.position, 0.5f);
                // A rig with no finger bones (the T70 guard soldier): the palm 17 % of the forearm past the wrist, along the forearm.
                Vector3 along = h.position - l.position;
                return h.position + along * 0.17f;
            }

            private bool Knife => c.shooter.WeaponKind == DummyShooter.Weapon.Knife;

            private void LateUpdate()
            {
                if (c == null || c.body == null) return;
                Vector3 place = transform.position;
                float dt = Time.deltaTime;
                Speed = dt > 0f ? Vector3.ProjectOnPlane(place - lastPlace, Vector3.up).magnitude / dt : 0f;
                if (dt > 0f) SmoothSpeed = Mathf.Lerp(SmoothSpeed, Mathf.Min(Speed, 8f), 1f - Mathf.Exp(-dt / 0.3f));
                lastPlace = place;
                Last = Measure();
                if (!Last.valid) return;
                if (!worst.TryGetValue(label, out float[] w)) { w = new float[7]; worst[label] = w; order.Add(label); }
                w[0]++;
                if (!string.IsNullOrEmpty(Last.faults)) w[1]++;
                if (Last.cupCheck && Last.lCup > CupLimit) CupOff[label] = (CupOff.TryGetValue(label, out int n) ? n : 0) + 1;
                w[2] = Max(w[2], float.IsNaN(Last.rOff) ? Last.rGap : Last.rOff); w[3] = Max(w[3], Last.lPalm); w[4] = Last.aimCheck ? Max(w[4], Last.err) : w[4]; w[5] = Max(w[5], Mathf.Abs(Last.roll)); w[6] = Max(w[6], Last.drift);
                csv?.WriteLine(string.Join(",", c.tag, label, Last.frame.ToString(IC), Last.time.ToString("0.000", IC), Last.state, Last.attack, Last.phase, Last.speed.ToString("0.00", IC),
                    F(Last.rGap), F(Last.rOff), F(Last.lPalm), F(Last.lWrist), F(Last.err), Last.aimCheck ? "1" : "0", F(Last.pitch), F(Last.roll), F(Last.drift), F(Last.driftAngle),
                    F(Last.gunUp), F(Last.palmUp), "\"" + Last.faults + "\"", F(Last.lCup), Last.cupCheck ? "1" : "0"));
                if (!string.IsNullOrEmpty(Last.faults) && faulted.Add(label) && PendingFault == null) PendingFault = Last.faults;
            }

            private Sample Measure()
            {
                var s = new Sample
                {
                    frame = Time.frameCount, time = Time.time, speed = Speed,
                    state = c.shooter.Current.ToString(), attack = c.shooter.CurrentAttack.ToString(), phase = c.brain != null ? c.brain.Current.ToString() : "-",
                    rGap = float.NaN, rOff = float.NaN, lPalm = float.NaN, lWrist = float.NaN, err = float.NaN, pitch = float.NaN, roll = float.NaN, drift = float.NaN, driftAngle = float.NaN,
                    gunUp = float.NaN, palmUp = float.NaN, lCup = float.NaN, faults = "",
                };
                EnemyGun gun = c.gun;
                bool aiming = c.shooter.HoldsSlot && c.shooter.CurrentAttack != DummyShooter.Attack.Melee;
                if (aiming && !wasAiming) aimSince = Time.time;
                wasAiming = aiming;
                if (gun == null || gun.Model == null || gun.Dropped || hand == null || lower == null) { s.faults = ""; s.valid = false; return s; }
                s.valid = true;
                Transform model = gun.Model, muzzle = gun.Muzzle;
                float floor = transform.position.y;
                Vector3 palm = Palm(hand, knuckle, lower);
                Transform knifeGrip = Knife ? FindDeep(model, "grip") : null;
                Vector3 grip = knifeGrip != null ? knifeGrip.position : model.position;
                s.rGap = Vector3.Distance(palm, grip);
                s.gunUp = grip.y - floor;
                s.palmUp = palm.y - floor;
                bool slapping = c.shooter.Slaps && c.shooter.HoldsSlot && c.shooter.CurrentAttack == DummyShooter.Attack.Melee;
                // The pistol in both hands: the left palm on the right hand. Not in a strike (the pistol whip is one hand: the wind-up, the
                // swing and its way back), with the baton out, leading a civilian, or with the body limp.
                if (pistolBothHands && lHand != null && lLower != null)
                {
                    s.lCup = Vector3.Distance(Palm(lHand, lKnuckle, lLower), palm);
                    bool striking = (c.shooter.HoldsSlot && c.shooter.CurrentAttack == DummyShooter.Attack.Melee) || (gun.SwingPhase >= 0f && gun.SwingPhase < 2f)
                        || label.StartsWith("melee", StringComparison.Ordinal);
                    bool limp = (health != null && health.IsDead) || (ragdoll != null && ragdoll.IsRagdolled);
                    s.cupCheck = !striking && !limp && !gun.BatonShown && gun.FreeHandTo == null;
                }
                if (gun.HasLeftGrip && lHand != null && lLower != null && gun.ForeGrip != null)
                {
                    s.lPalm = Vector3.Distance(Palm(lHand, lKnuckle, lLower), gun.ForeGrip.position);
                    if (gun.HoldEntry != null) s.lWrist = Vector3.Distance(lHand.position, gun.LeftWristAt);
                }
                Vector3 barrel;
                bool stick = Knife || gun.BatonShown;
                if (Knife && knifeGrip != null && muzzle != null) barrel = (muzzle.position - knifeGrip.position).normalized;
                else if (gun.BatonShown) barrel = gun.Baton.up;
                else barrel = muzzle != null ? muzzle.forward : model.forward;
                s.pitch = Mathf.Asin(Mathf.Clamp(barrel.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (!stick && Mathf.Abs(s.pitch) < 70f)
                    s.roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, barrel), Vector3.ProjectOnPlane(model.up, barrel), barrel);
                if (aiming && muzzle != null && !gun.BatonShown)
                {
                    s.err = Vector3.Angle(barrel, c.shooter.AimPoint - muzzle.position);
                    s.aimCheck = (c.shooter.Current == DummyShooter.State.Telegraph || c.shooter.Current == DummyShooter.State.Firing) && Time.time - aimSince > 0.3f;
                }
                if (gun.ClipHold && !Knife && gun.HoldEntry != null)
                {
                    HoldOffsets.Entry e = gun.HoldEntry;
                    float fore = Vector3.Distance(hand.position, lower.position);
                    Quaternion turn = hand.rotation * e.GripRotation;
                    Vector3 expected = hand.position + hand.rotation * e.gripOffset * fore + turn * e.tuneGripOffset;
                    s.drift = Vector3.Distance(expected, model.position);
                    s.driftAngle = Quaternion.Angle(turn, model.rotation);
                    // The palm on the gun now against the palm on the gun where PlaceGun puts the gun for this hand (the fit's grip).
                    s.rOff = Vector3.Distance(Quaternion.Inverse(model.rotation) * (palm - model.position), Quaternion.Inverse(turn) * (palm - expected));
                }
                var f = new List<string>();
                // The right hand: off its fitted place on the gun (a clip hold), else off the grip point (the knife, a procedural hold).
                float right = !float.IsNaN(s.rOff) ? s.rOff : s.rGap;
                if (right > HandLimit) f.Add(string.Format(IC, "right hand {0:0.0} cm off its grip", right * 100f));
                // The left hand: the wrist off its IK target on the fore grip (the fit's place), else the palm off the support point.
                float left = !float.IsNaN(s.lWrist) ? s.lWrist : s.lPalm;
                bool pistolStrike = pistolBothHands && !s.cupCheck; // the pistol whip, the baton, the escort: the left hand is off the gun by design
                if (!float.IsNaN(left) && !slapping && !pistolStrike && left > HandLimit) f.Add(string.Format(IC, "left hand {0:0.0} cm off the fore grip", left * 100f));
                if (s.cupCheck && s.lCup > CupLimit) f.Add(string.Format(IC, "left hand {0:0.0} cm off the pistol", s.lCup * 100f));
                if (s.aimCheck && s.err > AimLimit) f.Add(string.Format(IC, "barrel {0:0} deg off the aim", s.err));
                if (!float.IsNaN(s.roll) && Mathf.Abs(s.roll) > RollLimit) f.Add(string.Format(IC, "roll {0:0} deg", s.roll));
                s.faults = string.Join("; ", f);
                return s;
            }

            internal string Json(Sample s, string tag, string pose, List<string> files, string why, string gameCam, Rect box)
            {
                var b = new StringBuilder("{");
                void Str(string k, string v) => b.Append('"').Append(k).Append("\":\"").Append((v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\",");
                void Val(string k, float v) => b.Append('"').Append(k).Append("\":").Append(float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.####", IC)).Append(',');
                Str("kind", tag); Str("pose", pose); Str("state", s.state); Str("attack", s.attack); Str("phase", s.phase);
                Val("frame", s.frame); Val("time", s.time); Val("speed", s.speed); Val("right_palm_to_grip_m", s.rGap); Val("right_palm_off_fit_m", s.rOff); Val("left_palm_to_support_m", s.lPalm);
                Val("left_wrist_to_ik_m", s.lWrist); Val("barrel_off_aim_deg", s.err); b.Append("\"aim_checked\":").Append(s.aimCheck ? "true" : "false").Append(',');
                Val("pitch_deg", s.pitch); Val("roll_deg", s.roll); Val("drift_m", s.drift); Val("drift_deg", s.driftAngle); Val("gun_over_floor_m", s.gunUp); Val("palm_over_floor_m", s.palmUp);
                Val("left_palm_to_right_palm_m", s.lCup); b.Append("\"cup_checked\":").Append(s.cupCheck ? "true" : "false").Append(',');
                Str("game_camera", gameCam);
                if (gameCam != null) b.Append(string.Format(IC, "\"game_box\":[{0:0},{1:0},{2:0},{3:0}],", box.xMin, box.yMin, box.xMax, box.yMax));
                Str("faults", s.faults); Str("first_fault", why);
                b.Append("\"files\":[").Append(string.Join(",", files.Select(x => "\"" + x + "\""))).Append("]}");
                return b.ToString();
            }

            /// <summary>The left hand in the gun's own axes now (x right, y up, z the barrel; cm and directions): the wrist, the fingers, the palm.</summary>
            internal string CupText()
            {
                Transform model = c.gun != null ? c.gun.Model : null;
                if (model == null || lHand == null || lKnuckle == null || lIndex == null || lLittle == null) return "no hand frame";
                Quaternion toGun = Quaternion.Inverse(model.rotation);
                Vector3 along = (lKnuckle.position - lHand.position).normalized, across = lIndex.position - lLittle.position;
                Vector3 palmOut = Vector3.Cross(across, along).normalized; // the left hand: out of the palm (EnemyGun.FindHandFrame)
                Vector3 wrist = toGun * (lHand.position - model.position);
                return string.Format(IC, "wrist ({0:0.0}, {1:0.0}, {2:0.0}) cm, fingers ({3:0.00}, {4:0.00}, {5:0.00}), palm ({6:0.00}, {7:0.00}, {8:0.00}); left palm to right palm {9} cm",
                    wrist.x * 100f, wrist.y * 100f, wrist.z * 100f, (toGun * along).x, (toGun * along).y, (toGun * along).z, (toGun * palmOut).x, (toGun * palmOut).y, (toGun * palmOut).z, Cm(Last.lCup));
            }

            internal void Summary()
            {
                foreach (string l in order)
                {
                    float[] w = worst[l];
                    Debug.Log(string.Format(IC, "[GunHoldAudit] FRAMES {0} {1}: {2} frames, {3} with a fault; the worst: right hand off its grip {4} cm, left palm to support {5} cm, barrel off aim {6} deg, roll {7} deg, drift {8} cm; the left hand off the pistol in {9} frames",
                        c.tag, l, w[0], w[1], Cm(w[2]), Cm(w[3]), Num(w[4]), Num(w[5]), Cm(w[6]), CupOff.TryGetValue(l, out int off) ? off : 0));
                }
            }

            internal void Close()
            {
                csv?.Flush();
                csv?.Dispose();
                csv = null;
            }

            private void OnDestroy() => Close();

            private static float Max(float a, float b) => float.IsNaN(b) ? a : Mathf.Max(a, b);
            private static string F(float v) => float.IsNaN(v) ? "" : v.ToString("0.0000", IC);
            private static string Cm(float v) => float.IsNaN(v) ? "-" : (v * 100f).ToString("0.0", IC);
            private static string Num(float v) => float.IsNaN(v) ? "-" : v.ToString("0", IC);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
#endif
