#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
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
    /// The lock points inside a collider of another thing (2026-12-06, the audit after Bruno's "I can't switch targets to the bed":
    /// HoldTests.TheBooth_TheSwitchReachesTheDrapes). The switch (LockOnController.SwitchTarget, the line from her chest) and the hold
    /// need a clear line to the lock point, or a first hit on the target itself. A lock point inside another thing's collider is
    /// offered from few spots or none.
    ///   1. Every lock target of Act1 at the load, but a sleeper of W16 asleep (the bay the player never sees, CANON round 297).
    ///   2. G11: the stacking chair Chair_B at the east end of the break room table, with mk_orzabal. Until 2026-12-06 its box was
    ///      0.43 m inside the table's box in the saved scene; it is a body (a movable prop), so at the load the physics pushed it south,
    ///      and 0.47 m of it stood in the lane of the G15 doorway. Act1Lower.ChairAtTableEnd puts it clear of the table. The lane test:
    ///      no overlap, a gap to the lane, the NavMesh paths to G15, and her walks through the doorway.
    ///   3. W16: the cryo hybrid. Asleep in the hatch bay it is no target; awake on the floor the switch reaches it.
    /// Each test prints its numbers ("[BuriedLockTests]"). Batch: tools/unity.sh test playmode BuriedLockTests.
    /// </summary>
    public class BuriedLockTests
    {
        private const string World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_buried_lock_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(World);
            // 240 s: the first, cold load of Act1 in a batch run can pass 30 s (as HoldTests).
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f);
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            yield return WaitUntil(() =>
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                UprightRestraint.FreeAll();
                return StoryFlags.Has("demo_h1_wake") && !CutscenePlayer.IsPlaying && Time.timeScale > 0f;
            }, 20f);
            yield return new WaitForSeconds(1f); // the bodies of the props settle
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HoldSoftlockTests.Pad.Stop();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryLockPoint_IsClearOfOtherThings_ButASleeperInItsPlace()
        {
            var buried = new List<string>();
            int checkedCount = 0, asleep = 0;
            foreach (LockOnTargetable t in TargetRegistry.All.ToList())
            {
                if (t == null || !t.Selectable || !t.IsAlive) continue;
                Sleeper sleeper = t.GetComponent<Sleeper>();
                if (sleeper != null && !sleeper.IsAwake) { asleep++; continue; }
                checkedCount++;
                string inside = Inside(t);
                if (inside != null) buried.Add(inside);
            }
            Debug.Log($"[BuriedLockTests] {checkedCount} lock targets checked ({asleep} sleepers asleep left out): {buried.Count} buried{(buried.Count > 0 ? ": " + string.Join(" | ", buried) : "")}");
            Assert.Greater(checkedCount, 20, "the targets of Act1 are registered");
            Assert.IsEmpty(buried, "no lock point inside a collider of another thing");
            yield return null;
        }

        [UnityTest]
        public IEnumerator G11_TheSwitchReachesTheChairAtTheEndOfTheTable_WithMkOrzabal()
        {
            GameObject lucy = Her();
            Room g11 = Room.Of("G11");
            LockOnTargetable chair = g11.GetComponentsInChildren<LockOnTargetable>(true).First(t => t.name == "Chair_B");
            Collider table = g11.GetComponentsInChildren<Collider>(true).First(c => c.name == "Table" && !c.isTrigger);
            Kill(lucy, chair.GetLockPoint(), 25f);
            lucy.GetComponent<PsychicPowers>().Select(PowerKind.Telekinesis);
            yield return null;
            Vector3 aim = chair.GetLockPoint();
            Bounds top = table.bounds;
            Debug.Log($"[BuriedLockTests] G11: the chair's lock point {aim.ToString("F2")} (its box {chair.GetComponent<Collider>().bounds.min.ToString("F2")} to {chair.GetComponent<Collider>().bounds.max.ToString("F2")}), the table {top.min.ToString("F2")} to {top.max.ToString("F2")}; inside: {Inside(chair) ?? "nothing"}");
            Assert.IsNull(Inside(chair), "the chair's lock point is clear of the table");
            // The spots round the chair: "open" when the table is not between her and the chair.
            (int tried, int found, List<string> missed, List<string> rows) = Ring(lucy, chair, g11, new[] { 0.9f, 1.6f }, 12);
            foreach (string row in rows) Debug.Log("[BuriedLockTests] G11 at " + row);
            List<string> openMissed = missed.Where(m => m.StartsWith("open")).ToList();
            Debug.Log($"[BuriedLockTests] G11: the switch offers the chair at {found}/{tried} spots; missed on the open side: {openMissed.Count}");
            Assert.GreaterOrEqual(rows.Count(r => r.StartsWith("open")), 6, "spots with no table between her and the chair");
            Assert.IsEmpty(openMissed, "the switch offers the chair from every spot with no table between them");
        }

        [UnityTest]
        public IEnumerator W16_TheHybridAsleepIsNoTarget_AwakeOnTheFloorTheSwitchReachesIt()
        {
            GameObject lucy = Her();
            Room w16 = Room.Of("W16");
            ColdTrap trap = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Sleeper hybrid = trap.hybrid;
            LockOnTargetable target = hybrid.GetComponent<LockOnTargetable>();
            Transform machine = w16.GetComponentsInChildren<Transform>(true).First(t => t.name == "Cryo_Machine");
            Kill(lucy, machine.position, 30f);
            lucy.GetComponent<PsychicPowers>().Select(PowerKind.Blast);
            yield return null;
            // Asleep: from spots round the machine the switch never offers it, and the auto-lock does not take it.
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            TankController tank = lucy.GetComponent<TankController>();
            int asleepTried = 0;
            var asleepOffered = new List<string>();
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(machine.position.x + Mathf.Cos(a) * 3.2f, w16.BaseY, machine.position.z + Mathf.Sin(a) * 3.2f);
                if (!Stand(tank, p, machine.position)) continue;
                yield return null;
                if (Room.At(lucy.transform.position + Vector3.up * 0.1f) != w16) continue;
                asleepTried++;
                List<string> offered = Cycle(lockOn);
                if (offered.Contains(hybrid.name) || lockOn.CurrentTarget == target) asleepOffered.Add($"({p.x:0.0}, {p.z:0.0})");
            }
            Debug.Log($"[BuriedLockTests] W16 asleep: the lock point {target.GetLockPoint().ToString("F2")}, the target {(target.isActiveAndEnabled ? "on" : "off")}; offered at {asleepOffered.Count}/{asleepTried} spots {string.Join(" ", asleepOffered)}");
            Assert.GreaterOrEqual(asleepTried, 8, "spots round the machine");
            Assert.IsEmpty(asleepOffered, "asleep in the bay the hybrid is no target (the bay the player never sees)");

            // Awake: it leaps onto the floor. It holds still for the test (its brain off): the test is the lock, not the hunt.
            tank.Teleport(new Vector3(machine.position.x + 4f, w16.BaseY, machine.position.z), 270f);
            yield return null;
            hybrid.Wake();
            yield return WaitUntil(() => !hybrid.Leaping, 3f);
            yield return null;
            hybrid.enabled = false;
            NavMeshAgent agent = hybrid.GetComponent<NavMeshAgent>();
            if (agent.isOnNavMesh) agent.isStopped = true;
            Debug.Log($"[BuriedLockTests] W16 awake: landed at {hybrid.LandedAt.ToString("F2")}, the lock point {target.GetLockPoint().ToString("F2")}, the target {(target.isActiveAndEnabled ? "on" : "off")}; inside: {Inside(target) ?? "nothing"}");
            Assert.IsTrue(target.Selectable, "awake, it is a target");
            Assert.IsNull(Inside(target), "awake, its lock point is clear");
            (int tried, int found, List<string> missed, List<string> rows) = Ring(lucy, target, w16, new[] { 1.6f, 2.6f }, 12, machine.position, 2.0f);
            foreach (string row in rows) Debug.Log("[BuriedLockTests] W16 at " + row);
            List<string> openMissed = missed.Where(m => m.StartsWith("open")).ToList();
            Debug.Log($"[BuriedLockTests] W16 awake: the switch offers the hybrid at {found}/{tried} spots; missed with the machine not between: {openMissed.Count}");
            Assert.GreaterOrEqual(rows.Count(r => r.StartsWith("open")), 8, "spots round the hybrid");
            Assert.IsEmpty(openMissed, "the switch offers the hybrid from every spot where the machine is not between them");
        }

        [UnityTest]
        public IEnumerator G11_TheChairStandsClearOfTheTableAndTheLane_SheAndTheNavMeshPassToG15()
        {
            // Round 295: Act1Lower moved Chair_B out of the lane to the door of G15. 2026-12-06 (Bruno: "Yes, check it"): in the saved
            // scene its box overlapped the table, and the physics pushed it 0.43 m south at the load, back toward the lane.
            GameObject lucy = Her();
            Room g11 = Room.Of("G11");
            LockOnTargetable chair = g11.GetComponentsInChildren<LockOnTargetable>(true).First(x => x.name == "Chair_B");
            Collider table = g11.GetComponentsInChildren<Collider>(true).First(x => x.name == "Table" && !x.isTrigger);
            Room.Exit exit = g11.exits.First(e => e.to == "G15");
            Vector3 mouth = g11.transform.position + exit.mouth, inward = -exit.outward, side = Vector3.Cross(Vector3.up, inward);
            Kill(lucy, mouth, 25f);
            yield return new WaitForSeconds(0.5f); // the carve of the chair (a moving prop carves its own hole)
            Bounds c = chair.GetComponent<Collider>().bounds, t = table.bounds;
            var plan = new List<string>();
            foreach (Collider k in g11.GetComponentsInChildren<Collider>(true).Where(x => !x.isTrigger && x.enabled && x.bounds.size.y > 0.2f && x.bounds.min.y < g11.BaseY + 1f && x.bounds.size.x < 6f && x.bounds.size.z < 6f))
                plan.Add($"{k.name} x {k.bounds.min.x:0.00}..{k.bounds.max.x:0.00} z {k.bounds.min.z:0.00}..{k.bounds.max.z:0.00}");
            Debug.Log($"[BuriedLockTests] G11 plan: rect {(g11.transform.position + new Vector3(g11.rect.x, 0f, g11.rect.y)).ToString("F2")} to {(g11.transform.position + new Vector3(g11.rect.z, 0f, g11.rect.w)).ToString("F2")}; the G15 doorway at {mouth.ToString("F2")}, {exit.width:0.00} m wide, inward {inward.ToString("F2")}; {string.Join("; ", plan)}");
            // The lane: the doorway's width, from the doorway 1.5 m into the room. The gap: the plan distance from the chair's box to it.
            float half = exit.width * 0.5f, gap = float.MaxValue;
            for (int i = 0; i <= 30; i++)
                for (int j = 0; j <= 10; j++)
                {
                    Vector3 q = mouth + inward * (1.5f * i / 30f) + side * (-half + exit.width * j / 10f);
                    Vector3 near = c.ClosestPoint(new Vector3(q.x, c.center.y, q.z));
                    gap = Mathf.Min(gap, Flat(near - q).magnitude);
                }
            float overlap = Mathf.Max(0f, Mathf.Min(c.max.x, t.max.x) - Mathf.Max(c.min.x, t.min.x)) * Mathf.Max(0f, Mathf.Min(c.max.z, t.max.z) - Mathf.Max(c.min.z, t.min.z));
            // The NavMesh: paths from three places of G11 to a point 1.5 m into G15.
            Vector3 into = mouth + exit.outward * 1.5f;
            var paths = new List<string>();
            bool allWays = true;
            foreach ((string name, Vector3 from) in new[] { ("east of the table", new Vector3(t.max.x + 0.9f, g11.BaseY, t.center.z)), ("north of the table", new Vector3(t.center.x, g11.BaseY, t.max.z + 0.9f)), ("before the door", mouth + inward * 1.8f) })
            {
                var path = new NavMeshPath();
                bool a = NavMesh.SamplePosition(from, out NavMeshHit ha, 1.5f, NavMesh.AllAreas), b = NavMesh.SamplePosition(into, out NavMeshHit hb, 1.5f, NavMesh.AllAreas);
                if (a && b) NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                paths.Add($"{name} {(a && b ? path.status.ToString() : "no NavMesh")} {length:0.00} m");
                allWays &= a && b && path.status == NavMeshPathStatus.PathComplete;
            }
            // Her walks (the tank, the forward key): from 1.2 m before the doorway straight in, and from the floor east of the table along
            // the strip south of it (where the chair stood after the push) into the doorway.
            var walks = new List<string>();
            bool allIn = true;
            foreach ((string name, Vector3 from) in new[] { ("before the door", mouth + inward * 1.2f), ("from the east", new Vector3(t.max.x + 0.9f, g11.BaseY, mouth.z + 0.9f)) })
            {
                Vector3 start = new Vector3(from.x, g11.BaseY, from.z);
                lucy.GetComponent<TankController>().Teleport(start, Quaternion.LookRotation(Flat(mouth + exit.outward * 0.6f - start)).eulerAngles.y);
                yield return null;
                yield return null;
                string startRoom = RoomTracker.CurrentId;
                HoldSoftlockTests.Pad.Start();
                HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, true);
                float t0 = Time.time;
                while (Time.time - t0 < 5f && RoomTracker.CurrentId != "G15") yield return null;
                HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, false);
                yield return null;
                HoldSoftlockTests.Pad.Stop();
                bool inG15 = RoomTracker.CurrentId == "G15";
                allIn &= inG15 && startRoom == "G11";
                walks.Add($"{name} from ({start.x:0.00}, {start.z:0.00}) in {startRoom}: {(inG15 ? "in G15" : "NOT IN G15, at " + lucy.transform.position.ToString("F2"))} after {Time.time - t0:0.0} s");
            }
            Debug.Log($"[BuriedLockTests] G11 lane: the chair box x {c.min.x:0.00}..{c.max.x:0.00} z {c.min.z:0.00}..{c.max.z:0.00}, its overlap with the table {overlap:0.000} m2, the gap to the lane {gap:0.00} m; NavMesh to G15: {string.Join(", ", paths)}; her walks: {string.Join("; ", walks)}");
            Assert.Less(overlap, 0.001f, "the chair stands clear of the table");
            Assert.Greater(gap, 0.3f, "the chair stands clear of the lane to the G15 door");
            Assert.IsTrue(allWays, "the NavMesh path to G15 is complete");
            Assert.IsTrue(allIn, "she walks through the doorway into G15 from both places");
        }

        // ── Helpers ──

        /// <summary>
        /// The spots of a ring round the target. "open": for a thing with a block (the machine: centre and radius), the flat line from
        /// the spot to the target keeps out of the block; else, the flat line does not cross the plan of the table (the chair). Each row:
        /// open or across, the spot, what the switch offers, the first hit of the line from her chest.
        /// </summary>
        private static (int tried, int found, List<string> missed, List<string> rows) Ring(GameObject lucy, LockOnTargetable target, Room room, float[] radii, int steps,
            Vector3? blockCentre = null, float blockRadius = 0f)
        {
            TankController tank = lucy.GetComponent<TankController>();
            LockOnController lockOn = lucy.GetComponent<LockOnController>();
            Vector3 aim = target.GetLockPoint();
            Bounds plan = default;
            if (blockCentre == null)
            {
                plan = room.GetComponentsInChildren<Collider>(true).First(c => c.name == "Table" && !c.isTrigger).bounds;
                plan.Expand(new Vector3(-0.04f, 0f, -0.04f));
            }
            var rows = new List<string>();
            var missed = new List<string>();
            int tried = 0, found = 0;
            foreach (float r in radii)
                for (int i = 0; i < steps; i++)
                {
                    float a = i * (360f / steps) * Mathf.Deg2Rad;
                    Vector3 p = new Vector3(aim.x + Mathf.Cos(a) * r, room.BaseY, aim.z + Mathf.Sin(a) * r);
                    if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, 0.3f, 1, QueryTriggerInteraction.Ignore)) continue;
                    if (Room.At(p + Vector3.up * 0.1f) != room) continue;
                    bool open = blockCentre != null
                        ? SegmentDistance(Flat(blockCentre.Value), Flat(p), Flat(aim)) > blockRadius
                        : !CrossesPlan(plan, p, aim);
                    tank.Teleport(p, Quaternion.LookRotation(Flat(aim - p).sqrMagnitude > 1e-4f ? Flat(aim - p) : Vector3.forward).eulerAngles.y);
                    // No frame passes: the switch at once (the body of a prop or the figure does not move between the spots).
                    Physics.SyncTransforms();
                    if (Room.At(lucy.transform.position + Vector3.up * 0.1f) != room) continue;
                    tried++;
                    List<string> offered = Cycle(lockOn);
                    bool ok = offered.Contains(target.name);
                    if (ok) found++;
                    Vector3 chest = lucy.transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
                    string first = Physics.Linecast(chest, aim, out RaycastHit hit, 1, QueryTriggerInteraction.Ignore) ? $"{hit.collider.name}@{hit.point.y - room.BaseY:0.00}" : "clear";
                    string row = $"{(open ? "open" : "across")} r {r:0.0} ({p.x:0.00}, {p.z:0.00}): {(ok ? "offered" : "NOT OFFERED")} [{string.Join(", ", offered)}], the chest line {first}";
                    rows.Add(row);
                    if (!ok) missed.Add(row);
                }
            return (tried, found, missed, rows);
        }

        /// <summary>The switch key, pressed until the cycle comes round: the targets it offers here.</summary>
        private static List<string> Cycle(LockOnController lockOn)
        {
            lockOn.SetTarget(null);
            var offered = new List<string>();
            for (int i = 0; i < 10 && lockOn.SwitchTarget(); i++)
            {
                if (offered.Contains(lockOn.TargetName)) break;
                offered.Add(lockOn.TargetName);
            }
            return offered;
        }

        private static bool Stand(TankController tank, Vector3 p, Vector3 face)
        {
            if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, 0.3f, 1, QueryTriggerInteraction.Ignore)) return false;
            tank.Teleport(p, Quaternion.LookRotation(Flat(face - p)).eulerAngles.y);
            return true;
        }

        /// <summary>The armed figures near the place stay out of it (the test is the lock).</summary>
        private static void Kill(GameObject lucy, Vector3 near, float radius)
        {
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (h.gameObject != lucy && !h.transform.IsChildOf(lucy.transform) && h.GetComponent<Sleeper>() == null && Vector3.Distance(h.transform.position, near) < radius) h.Kill();
        }

        /// <summary>The path of the first solid collider of another thing round the lock point (the Default layer, as the lock), or null.</summary>
        private static string Inside(LockOnTargetable t)
        {
            Vector3 p = t.GetLockPoint();
            foreach (Collider c in Physics.OverlapSphere(p, 0.01f, 1, QueryTriggerInteraction.Ignore))
            {
                if (c.transform == t.transform || c.transform.IsChildOf(t.transform) || t.transform.IsChildOf(c.transform)) continue;
                return $"{t.name} at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) in {PathOf(c.transform)}";
            }
            return null;
        }

        /// <summary>The flat line from a to b crosses the plan (x, z) of the box.</summary>
        private static bool CrossesPlan(Bounds box, Vector3 a, Vector3 b)
        {
            float t0 = 0f, t1 = 1f;
            float[] p = { -(b.x - a.x), b.x - a.x, -(b.z - a.z), b.z - a.z };
            float[] q = { a.x - box.min.x, box.max.x - a.x, a.z - box.min.z, box.max.z - a.z };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Abs(p[i]) < 1e-6f) { if (q[i] < 0f) return false; continue; }
                float r = q[i] / p[i];
                if (p[i] < 0f) t0 = Mathf.Max(t0, r); else t1 = Mathf.Min(t1, r);
                if (t0 > t1) return false;
            }
            return true;
        }

        private static float SegmentDistance(Vector3 c, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float k = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(c, a + ab * k);
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static GameObject Her() => GameObject.FindGameObjectWithTag("Player");

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
