#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The obligatory art puzzle in the real level (RULINGS rounds 583 to 586, Act1ArtPuzzleLock, PlinthReward, PlinthDrawer):
    /// - a wrong order: the static of the PA, the foyer lamps flicker, no damage, the U0 steel door and the lift stay shut;
    /// - the right order: the warm tone and the warm lamps, cutscene 08b, SHORT +10, the U0 door open (no leaf, a NavMesh way to U1),
    ///   the drawer out of the base of Modesty with the second wind pill and the three capsules, the lift open;
    /// - a load with the flag up: the end state at once, no cutscene;
    /// - the carry: she brings the small Modesty from W16 down the W12 stairs to G1 with mk_orzabal. Since round 640 she walks while she
    ///   carries; this test still proves the way by a relay: lift, steer it along the way, set it down, walk to it, lift again.
    /// Prints "[ArtPuzzleLock]" with the numbers. Batch: tools/unity.sh test playmode ArtPuzzleLockTests
    /// </summary>
    public class ArtPuzzleLockTests
    {
        private const string Flag = "demo_g5_plinths";
        // Act1ArtPuzzleLock (editor code): the gates of the U0 door and the drugs of the drawer.
        private const string ShutGate = "Gate_U0_Steel_Door_Shut", OpenGate = "Gate_U0_Steel_Door_Open";
        private static readonly DrugType[] DrawerDrugs = { DrugType.DFelon, DrugType.Nalcon, DrugType.NalconFire, DrugType.NalconLift };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            StoryFlags.Drop(Flag);
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_art_puzzle_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HoldSoftlockTests.Pad.Stop();
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return HoldSoftlockTests.WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            StoryFlags.Drop(Flag);
            SaveSystem.Folder = null;
        }

        private static GameObject Her() => GameObject.FindWithTag("Player");
        private static PlinthPuzzle Puzzle => Object.FindAnyObjectByType<PlinthPuzzle>();
        private static PlinthReward Reward => Object.FindAnyObjectByType<PlinthReward>();
        private static FlagGate Gate(string name) => Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(g => g.name == name);
        private static bool Shows(string gate) => Gate(gate).transform.GetChild(0).gameObject.activeInHierarchy;

        /// <summary>The figures near the foyer out of the way (the fight of G5 is not this test).</summary>
        private static void ClearFoyer()
        {
            Vector3 c = Room.Of("G5").Centre;
            foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (!h.CompareTag("Player") && h.GetComponentInParent<TankController>() == null && Vector3.Distance(h.transform.position, c) < 22f) h.gameObject.SetActive(false);
        }

        /// <summary>The copies onto the bases: base i gets copy order[i].</summary>
        private static IEnumerator Place(PlinthPuzzle puzzle, int[] order)
        {
            Vector3 c = Room.Of("G5").Centre;
            for (int i = 0; i < 4; i++) puzzle.copies[i].GetComponent<MovableProp>().Place(c + new Vector3(-4.5f + i * 3f, 0.9f, 3.6f), Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < 4; i++) puzzle.copies[order[i]].GetComponent<MovableProp>().Place(puzzle.bases[i].position + Vector3.up * (puzzle.restHeight - 0.015f), Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
        }

        private static Vector3 U0Mouth(out Vector3 outward)
        {
            Room u0 = Room.Of("U0");
            Room.Exit e = u0.exits.First(x => x.to == "U1");
            outward = e.outward.normalized;
            return u0.transform.position + e.mouth;
        }

        private static NavMeshPathStatus Way(Vector3 a, Vector3 b)
        {
            if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1.5f, NavMesh.AllAreas)) return NavMeshPathStatus.PathInvalid;
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            return path.status;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AWrongOrder_GivesTheStaticAndTheFlicker_NoDamage_AndTheU0DoorStaysShut()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake(); // the wake is a cutscene: past it before the counts
            ClearFoyer();
            PlinthPuzzle puzzle = Puzzle;
            PlinthReward reward = Reward;
            Assert.IsNotNull(reward, "the reward of the plinths (Act1ArtPuzzleLock)");
            Assert.IsTrue(Shows(ShutGate), "the U0 steel door is shut at the start");
            Assert.IsFalse(Shows(OpenGate), "no open leaf at the start");
            Vector3 mouth = U0Mouth(out Vector3 outward);
            yield return null;
            NavMeshPathStatus shutWay = Way(mouth - outward * 1.5f, mouth + outward * 2f);
            Health hp = Her().GetComponentInChildren<Health>();
            hp.SetInvulnerable(false);
            float before = hp.CurrentHealth;
            int statics = PlinthReward.Statics;
            Light lamp = reward.lamps.First(l => l != null) /* the room cull turns the foyer lamps off while she is out of G5 */;
            float own = lamp.intensity, low = own;

            yield return Place(puzzle, new[] { 1, 0, 2, 3 });
            float t0 = Time.time;
            bool flickered = false;
            while (Time.time - t0 < 5f)
            {
                flickered |= reward.Flickering;
                low = Mathf.Min(low, lamp.intensity);
                yield return null;
            }
            Debug.Log($"[ArtPuzzleLock] wrong order: wrong orders {puzzle.WrongOrders}, statics {PlinthReward.Statics - statics}, lamp {own:0.00} down to {low:0.00}, HP {before:0} to {hp.CurrentHealth:0}, NavMesh through the shut door {shutWay}");
            Assert.AreEqual(1, puzzle.WrongOrders, "one wrong order");
            Assert.AreEqual(1, PlinthReward.Statics - statics, "the static of the PA, once");
            Assert.IsTrue(flickered && low < own * 0.5f, "the foyer lamps flicker");
            Assert.AreEqual(own, lamp.intensity, 0.001f, "and come back");
            Assert.AreEqual(before, hp.CurrentHealth, 0.001f, "no damage");
            Assert.IsFalse(StoryFlags.Has(Flag), "no flag");
            Assert.IsTrue(Shows(ShutGate), "the U0 door stays shut");
            Assert.AreNotEqual(NavMeshPathStatus.PathComplete, shutWay, "the shut leaf carves the way to U1");
            Assert.IsFalse(Object.FindAnyObjectByType<PlinthDrawer>().IsOpen, "the drawer stays shut");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheRightOrder_PlaysTheMemory_WarmsTheLamps_OpensU0_AndTheDrawer()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake(); // the wake is a cutscene: past it before the counts
            ClearFoyer();
            PlinthPuzzle puzzle = Puzzle;
            PlinthReward reward = Reward;
            PlinthDrawer drawer = Object.FindAnyObjectByType<PlinthDrawer>();
            PsychicStats stats = Her().GetComponent<PsychicStats>();
            stats.ResetShort();
            float shortBefore = stats.Short;
            Light lamp = reward.lamps.First(l => l != null) /* the room cull turns the foyer lamps off while she is out of G5 */;
            Color own = lamp.color;
            Assert.IsFalse(drawer.contents.activeSelf, "the pills are not reachable in the shut drawer");

            yield return Place(puzzle, new[] { 0, 1, 2, 3 });
            Assert.IsTrue(StoryFlags.Has(Flag), "the oldest first: the flag");
            Assert.IsTrue(reward.Running, "the reward plays");
            yield return HoldSoftlockTests.WaitUntil(() => CutscenePlayer.IsPlaying, 10f);
            string played = CutscenePlayer.Current;
            float warmAtCut = reward.Warmth;
            Assert.IsTrue(CutscenePlayer.IsPlaying, "the memory plays");
            Assert.AreEqual("08b_the_showcase", played, "cutscene 08b");
            Assert.IsFalse(drawer.IsOpen, "the drawer waits for the end of the memory");
            CutscenePlayer.Skip();
            // SHORT drains with time (the outfit's decay): the gain is its peak as the reward ends.
            float shortPeak = stats.Short;
            yield return HoldSoftlockTests.WaitUntil(() => { shortPeak = Mathf.Max(shortPeak, stats.Short); return !reward.Running; }, 10f);
            for (float t = 0f; t < 1f; t += Time.deltaTime) { shortPeak = Mathf.Max(shortPeak, stats.Short); yield return null; }
            Vector3 mouth = U0Mouth(out Vector3 outward);
            NavMeshPathStatus openWay = Way(mouth - outward * 1.5f, mouth + outward * 2f);
            ItemPickup[] inDrawer = drawer.contents.GetComponentsInChildren<ItemPickup>(true);
            string[] pills = inDrawer.Select(p => p.item.itemId).ToArray();
            Debug.Log($"[ArtPuzzleLock] right order: cutscene {played}, warmth {warmAtCut:0.00}, lamp {own} to {lamp.color}, SHORT {shortBefore:0} to a peak of {shortPeak:0.0} ({stats.Short:0.0} now), drawer open {drawer.IsOpen} " +
                      $"slide {drawer.slider.localPosition.z:0.00}, pills [{string.Join(", ", pills)}], NavMesh to U1 {openWay}");
            Assert.AreEqual(reward.warmShare, warmAtCut, 0.02f, "the lamps go warm before the memory");
            // Round 729 (Bruno, "keep it that way"): the foyer lamps are PublicGold (1, 0.5, 0.08) since the zone light (416b8a7b), so
            // the blend toward reward.warm (1, 0.78, 0.55) makes them paler, not "warmer". The check: the lamp colour moves toward
            // reward.warm by the blend, and the change is visible.
            Color blended = Color.Lerp(own, reward.warm, reward.warmShare);
            Vector3 Rgb(Color c) => new Vector3(c.r, c.g, c.b);
            Assert.Less(Vector3.Distance(Rgb(lamp.color), Rgb(blended)), 0.03f, $"the lamp blends toward reward.warm by {reward.warmShare:0.00}: {own} to {lamp.color}, expected {blended}");
            Assert.Greater(Vector3.Distance(Rgb(lamp.color), Rgb(own)), 0.1f, "a visible change of the lamp colour");
            Assert.Less(Vector3.Distance(Rgb(lamp.color), Rgb(reward.warm)), Vector3.Distance(Rgb(own), Rgb(reward.warm)), "nearer reward.warm than before");
            Assert.AreEqual(shortBefore + reward.shortGain, shortPeak, 0.5f, "the memory costs SHORT +10");
            Assert.IsFalse(Shows(ShutGate), "the shut leaf is gone");
            Assert.IsTrue(Shows(OpenGate), "the leaf stands open");
            Assert.AreEqual(NavMeshPathStatus.PathComplete, openWay, "a way through the U0 door to U1");
            Assert.IsTrue(drawer.IsOpen && drawer.contents.activeInHierarchy && drawer.lamp.enabled, "the drawer is out, its green lamp on");
            Assert.AreEqual(1, drawer.Opens, "it slid out with its click");
            CollectionAssert.AreEquivalent(DrawerDrugs, inDrawer.Select(p => p.item.drugType).ToArray(), "the second wind pill and one capsule of each power");
            Assert.IsFalse(GameObject.Find("Lift_Door") != null && GameObject.Find("Lift_Door").activeInHierarchy, "the lift opens too (round 582)");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ALoadWithTheFlag_GivesTheEndState_WithNoCutscene()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake(); // the wake is a cutscene: past it before the counts
            PlinthReward reward = Reward;
            PlinthDrawer drawer = Object.FindAnyObjectByType<PlinthDrawer>();
            int played = CutscenePlayer.Played;
            StoryFlags.Set(new[] { Flag });
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[ArtPuzzleLock] load: drawer {drawer.IsOpen}, warmth {reward.Warmth:0.00}, cutscenes {CutscenePlayer.Played - played}");
            Assert.IsTrue(drawer.IsOpen, "the drawer is out");
            Assert.AreEqual(0, drawer.Opens, "with no slide and no click");
            Assert.AreEqual(reward.warmShare, reward.Warmth, 0.01f, "warm lamps");
            Assert.IsFalse(CutscenePlayer.IsPlaying, "no memory at a load");
            Assert.AreEqual(played, CutscenePlayer.Played);
            Assert.IsFalse(Shows(ShutGate), "the U0 door is open");
            StoryFlags.Set(new string[0]);
            yield return null;
            Assert.IsFalse(drawer.IsOpen, "a load before the puzzle shuts it");
            Assert.AreEqual(0f, reward.Warmth, 0.001f);
        }

        /// <summary>
        /// Round 584 item 5: she carries the small Modesty out of W16 to the public floor. Round 778: the cold room is at the west end
        /// of the wing corridor P1, on the public floor, so the way is the wing and the clinic, with no stair.
        /// </summary>
        [UnityTest, Timeout(480000)]
        public IEnumerator SheCarriesTheSmallModesty_FromW16_ThroughTheWing_ToG1()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake(); // the wake is a cutscene: past it before the counts
            // The trap of W16 is over (sprung, the valve shut), its sleepers and the hybrid out of the way: the walk, not the fight.
            StoryFlags.Raise(ColdTrap.TrapFlag);
            StoryFlags.Raise(ColdTrap.ValveFlag);
            foreach (ColdTrap trap in Object.FindObjectsByType<ColdTrap>(FindObjectsSortMode.None)) trap.enabled = false;
            foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (!h.CompareTag("Player") && h.GetComponentInParent<TankController>() == null) h.gameObject.SetActive(false);
            foreach (FireDoor d in Object.FindObjectsByType<FireDoor>(FindObjectsSortMode.None)) d.Open("test", true);
            foreach (LockedDoor d in Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None)) d.Open(true);
            GameObject lucy = Her();
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            Transform copy = Puzzle.copies[2]; // the small Modesty (base III)
            Assert.AreEqual("W16", Room.At(copy.position)?.id, "the small Modesty waits in W16");
            // The way of the copy: the NavMesh corners from W16 to the middle of G1, the room at the foot of the stair S1. The open doors
            // carve the NavMesh on a later frame: wait for it.
            yield return new WaitForSeconds(0.5f);
            var path = new NavMeshPath();
            // From the floor 2.2 m in front of the copy, toward the middle of W16 (the copy's own spot may sample onto the machine).
            Vector3 inFront = copy.position + Flat(Room.Of("W16").Centre - copy.position).normalized * 2.2f;
            inFront.y = Room.Of("W16").BaseY;
            Assert.IsTrue(NavMesh.SamplePosition(inFront, out NavMeshHit from, 1.5f, NavMesh.AllAreas), "the floor in front of the copy is on the NavMesh");
            Assert.IsTrue(NavMesh.SamplePosition(Room.Of("G1").Centre, out NavMeshHit to, 2f, NavMesh.AllAreas), "G1 is on the NavMesh");
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"a way from W16 ({from.position:0.0}) to G1 ({to.position:0.0}): it ends at {(path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : from.position):0.0}");
            List<Vector3> way = path.corners.Skip(1).ToList();
            // She starts in W16, on the floor in front of the copy (the trap fight is over).
            tank.Teleport(from.position, Quaternion.LookRotation(Flat(copy.position - from.position)).eulerAngles.y);
            yield return new WaitForSeconds(0.5f);
            HoldSoftlockTests.Pad.Start();
            VirtualPad pad = HoldSoftlockTests.Pad.pad;
            powers.Select(PowerKind.Telekinesis);
            stats.ResetShort();
            float reach = powers.Selected.range;
            var rooms = new List<string> { "W16" };
            int lifts = 0, next = 0;
            float t0 = Time.time;
            while (Time.time - t0 < 240f && next < way.Count && Room.At(copy.position + Vector3.up * 0.1f)?.id != "G1")
            {
                // Her place: 1.6 m behind the copy on its way, facing it, on the NavMesh under the copy (not at the copy's height: a
                // copy set down on the stair stands over a lower floor than the one she lifted it from).
                Vector3 ahead = Flat(way[next] - copy.position);
                NavUnder(Bottom(copy), out Vector3 under);
                Vector3 stand = under - (ahead.sqrMagnitude > 0.01f ? ahead.normalized : lucy.transform.forward) * 1.6f;
                if (NavMesh.SamplePosition(stand, out NavMeshHit standHit, 1.5f, NavMesh.AllAreas)) stand = standHit.position;
                yield return WalkTo(lucy.transform, pad, stand, 60f, () => false);
                tank.Teleport(lucy.transform.position, Quaternion.LookRotation(Flat(copy.position - lucy.transform.position)).eulerAngles.y); // the turn on the spot
                yield return new WaitForSeconds(0.3f);
                stats.FillMk(PowerKind.Telekinesis); // the MK of each lift is in the log; the bar refills here
                // The lift: she locks the copy (the carry lifts the locked prop first, as a player does with the switch key: a chair of
                // W11 stands nearer). A second try when the press did not lift the copy: she puts down what she holds first.
                for (int attempt = 0; attempt < 2 && !(powers.Carrying && powers.HeldLift != null && powers.HeldLift.transform == copy); attempt++)
                {
                    if (powers.Carrying)
                    {
                        Debug.Log($"[ArtPuzzleLock] lift {lifts + 1}: she holds {powers.HeldLift?.name ?? "-"}, not the copy: she puts it down and locks the copy");
                        pad.Tap(InputManager.GameAction.Carry);
                        yield return HoldSoftlockTests.WaitUntil(() => !powers.Carrying, 2f);
                        yield return new WaitForSeconds(1.5f); // the dropped prop lands: the next press waits for its lift to end
                    }
                    lucy.GetComponent<LockOnController>().SetTarget(copy.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>() ?? copy.GetComponentInChildren<GlorifiedBody.Combat.LockOnTargetable>());
                    pad.Tap(InputManager.GameAction.Carry);
                    yield return HoldSoftlockTests.WaitUntil(() => powers.Carrying, 2f);
                }
                Assert.IsTrue(powers.Carrying && powers.HeldLift != null && powers.HeldLift.transform == copy,
                    $"lift {lifts + 1}: she lifts the small Modesty: {powers.LastResult}, holds {(powers.HeldLift != null ? powers.HeldLift.name : "-")}, " +
                    $"she at {lucy.transform.position:0.0}, the copy at {copy.position:0.0}, {Vector3.Distance(lucy.transform.position, copy.position):0.0} m");
                lifts++;
                yield return new WaitForSeconds(PsychicPowers.CarryRise + 0.2f);
                // The steer (the mouse, as UpdateHeld sends it): along the corners, until she cannot reach farther or it stops. The copy
                // follows the ramp down: it keeps about 0.8 m over the NavMesh under it (over a hole in the NavMesh, the NavMesh just
                // ahead). A lift keeps the floor it started on, so over the stair the copy goes down only so far: more than 1 m over the
                // NavMesh, it goes no farther ahead; when it stays that high for 1 s, the lift ends, and it goes back to the last place
                // where it was low enough and is set down there (the relay: she walks down after it and lifts it again).
                float stuckSince = Time.time, lowSince = Time.time + (lifts == 1 ? 1.5f : 0f); // the first lift: 2.5 s to come off the base and go down
                Vector3 last = copy.position, low = copy.position;
                bool lowSet = false;
                while (next < way.Count && Time.time - t0 < 240f)
                {
                    Vector3 target = way[next];
                    if (Flat(target - copy.position).magnitude < 0.4f) { next++; continue; }
                    if (Flat(copy.position - lucy.transform.position).magnitude > reach - 1f) break; // the copy at the end of her reach: set it down here
                    Vector3 step = Vector3.ClampMagnitude(Flat(target - copy.position), 3f * Time.deltaTime);
                    Vector3 foot = Bottom(copy);
                    bool found = NavUnder(foot, out Vector3 floorNow) || NavUnder(foot + Flat(target - copy.position).normalized * 0.5f, out floorNow);
                    float over = found ? foot.y - floorNow.y : 0.8f;
                    if (found && over <= SetDownOver) { low = copy.position; lowSet = true; lowSince = Time.time; }
                    else if (found && Time.time - lowSince > 1f) break; // too high for 1 s: this lift goes no lower
                    if (found && over > SetDownOver && lowSet) step = Vector3.zero; // too high: no farther ahead until it is lower
                    float down = Mathf.Clamp((0.8f - over) * 2f, -2f, 2f) * Time.deltaTime; // keep it about 0.8 m over the NavMesh under it
                    powers.HeldLift.SteerBy(step, down, reach);
                    yield return null;
                    if (Vector3.Distance(copy.position, last) > 0.05f) { last = copy.position; stuckSince = Time.time; }
                    else if (Time.time - stuckSince > 1.5f) break; // a wall or the stair: set it down, walk round
                    string r = Room.At(copy.position + Vector3.up * 0.1f)?.id;
                    if (r != null && rooms[rooms.Count - 1] != r) rooms.Add(r);
                }
                // Set it down only under 1 m over the NavMesh: a copy left higher goes back to the last place where it was low enough
                // (in this lift; the first lift off the base has none).
                float back = Time.time;
                while (lowSet && Time.time - back < 3f)
                {
                    Vector3 foot1 = Bottom(copy);
                    if (!NavUnder(foot1, out Vector3 under1) || foot1.y - under1.y <= SetDownOver) break;
                    float high = foot1.y - under1.y;
                    powers.HeldLift.SteerBy(Vector3.ClampMagnitude(Flat(low - copy.position), 2f * Time.deltaTime), Mathf.Clamp((0.8f - high) * 2f, -2f, 2f) * Time.deltaTime, reach);
                    yield return null;
                }
                Vector3 foot2 = Bottom(copy);
                float setDownOver = NavUnder(foot2, out Vector3 f2) ? foot2.y - f2.y : -1f;
                pad.Tap(InputManager.GameAction.Carry);
                yield return HoldSoftlockTests.WaitUntil(() => !powers.Carrying, 2f);
                yield return new WaitForSeconds(1.2f);
                string at = Room.At(copy.position + Vector3.up * 0.1f)?.id;
                if (at != null && rooms[rooms.Count - 1] != at) rooms.Add(at);
                Debug.Log($"[ArtPuzzleLock] carry lift {lifts}: set down {setDownOver:0.00} m over the NavMesh, the copy in {at ?? "-"} at {copy.position:0.0}, corner {next} of {way.Count}, upright {Vector3.Angle(copy.up, Vector3.up):0} deg");
                if (lifts > 30) break;
            }
            string end = Room.At(copy.position + Vector3.up * 0.1f)?.id ?? "-";
            Debug.Log($"[ArtPuzzleLock] carry: the copy went {string.Join(" > ", rooms)} in {lifts} lifts ({lifts * PsychicPowers.LiftCost:0} MK), {Time.time - t0:0} s, ends in {end}, " +
                      $"upright {Vector3.Angle(copy.up, Vector3.up):0} deg");
            Assert.AreEqual("G1", end, "through the wing to G1");
            CollectionAssert.IsSubsetOf(new[] { "P1", "P0", "G24" }, rooms, "by the wing corridor, the wing door and the clinic (round 778)");
            CollectionAssert.DoesNotContain(rooms, "S1", "no stair on the way: the cold room is on the public floor");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>The lowest point of the copy's solid colliders, under the middle of their bounds (a copy that fell over too).</summary>
        private static Vector3 Bottom(Transform copy)
        {
            Bounds b = default;
            bool any = false;
            foreach (Collider c in copy.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return any ? new Vector3(b.center.x, b.min.y, b.center.z) : copy.position;
        }

        /// <summary>The carry sets the copy down only when its lowest point is this high or less over the NavMesh under it (m).</summary>
        private const float SetDownOver = 1f;

        /// <summary>
        /// The NavMesh under a point: the highest NavMesh point at or below it, within 0.6 m on the floor plan (the copy's own place
        /// may have no NavMesh). Searches 8 m down. False when there is none.
        /// </summary>
        private static bool NavUnder(Vector3 p, out Vector3 floor)
        {
            for (float dy = 0f; dy <= 8f; dy += 0.3f)
                if (NavMesh.SamplePosition(p + Vector3.down * dy, out NavMeshHit h, 0.4f, NavMesh.AllAreas) && h.position.y <= p.y + 0.1f && Planar(h.position, p) < 0.6f)
                {
                    floor = h.position;
                    return true;
                }
            floor = p;
            return false;
        }

        /// <summary>A walk on the NavMesh with the tank keys (Act1ClipsPlaythrough.WalkTo): she turns to each corner, then walks. Stops when stop() is true.</summary>
        private static IEnumerator WalkTo(Transform lucy, VirtualPad pad, Vector3 goal, float max, System.Func<bool> stop)
        {
            var path = new NavMeshPath();
            List<Vector3> corners;
            if (NavMesh.SamplePosition(lucy.position, out NavMeshHit a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out NavMeshHit b, 1.5f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                corners = path.corners.Skip(1).ToList();
            else { Assert.Fail("no NavMesh path to " + goal); yield break; }
            float t0 = Time.time, leftUp = -9f, rightUp = -9f, forwardUp = -9f;
            bool walking = false, left = false, right = false;
            bool Key(InputManager.GameAction action, bool down, bool press, bool release, ref float upAt)
            {
                if (down && release) { down = false; upAt = Time.time; }
                else if (!down && press && Time.time - upAt >= 0.5f) down = true;
                pad.SetHeld(action, down);
                return down;
            }
            for (int k = 0; k < corners.Count; k++)
            {
                Vector3 corner = corners[k];
                float reach = k < corners.Count - 1 ? 0.9f : 0.6f;
                while (Time.time - t0 < max && Planar(lucy.position, corner) > reach)
                {
                    if (stop()) { k = corners.Count; break; }
                    Vector3 to = corner - lucy.position; to.y = 0f;
                    Vector3 fwd = lucy.forward; fwd.y = 0f;
                    float signed = Vector3.SignedAngle(fwd, to, Vector3.up);
                    left = Key(InputManager.GameAction.TurnLeft, left, signed < -6f, signed > -2f, ref leftUp);
                    right = Key(InputManager.GameAction.TurnRight, right, signed > 6f, signed < 2f, ref rightUp);
                    walking = Key(InputManager.GameAction.Forward, walking, Mathf.Abs(signed) < 8f, Mathf.Abs(signed) > 25f, ref forwardUp);
                    yield return null;
                }
            }
            pad.SetHeld(InputManager.GameAction.Forward, false);
            pad.SetHeld(InputManager.GameAction.TurnLeft, false);
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            yield return null;
        }

        private static float Planar(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
#endif
