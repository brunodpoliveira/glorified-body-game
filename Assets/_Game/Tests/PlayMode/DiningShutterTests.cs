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
    /// The lock of the Dining Hall G18 in the real level (rounds 569 and 570, Act1DiningShutters, HallLock, RollerShutter), in play with
    /// the soldiers of the public floor alerted: she walks in from G2 and the shutters drop behind her; no soldier from outside comes into
    /// the hall while they are down; she cannot walk out through G2 or G19, and the NavMesh has no way out; a save and a load in the locked
    /// hall keep it locked; she climbs the stair on her own feet and throws the breaker on the mezzanine; the shutters go up, the way is
    /// open, the soldiers of the hall still fight, and a save and a load keep the shutters up. Prints "[DiningShutterTests]" with the numbers.
    /// Batch: tools/unity.sh test playmode DiningShutterTests
    /// </summary>
    public class DiningShutterTests
    {
        private const string Down = "g18_shutters_down", Up = "g18_breaker_on";
        private static readonly string[] Inside = { "G18", "G21" };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_shutter_tests");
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
            SaveSystem.Folder = null;
        }

        private static GameObject Her() => GameObject.FindWithTag("Player");
        private static TankController Tank => Her().GetComponent<TankController>();
        private static string RoomOf(Vector3 p) { Room r = Room.At(p + Vector3.up * 0.1f); return r != null ? r.id : "-"; }
        private static Vector3 G18(float x, float y, float z) => Room.Of("G18").transform.position + new Vector3(x, y, z); // the plan frame

        /// <summary>The soldiers of the level whose own room is outside the lock (the public floor), alive.</summary>
        private static SoldierBrain[] Outsiders() => Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)
            .Where(s => s.isActiveAndEnabled && !s.GetComponent<Health>().IsDead)
            .Where(s => { Room own = s.GetComponentInParent<Room>(true); return own == null || !Inside.Contains(own.id); }).ToArray();

        private static SoldierBrain[] HallTeam() => Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)
            .Where(s => s.isActiveAndEnabled && !s.GetComponent<Health>().IsDead && s.GetComponentInParent<Room>(true)?.id == "G18").ToArray();

        private static IEnumerator Walk(float seconds, System.Func<bool> until)
        {
            HoldSoftlockTests.Pad.Start();
            HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, true);
            float t0 = Time.time;
            while (Time.time - t0 < seconds && (until == null || !until())) yield return null;
            HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return null;
            HoldSoftlockTests.Pad.Stop();
        }

        private static NavMeshPathStatus Way(Vector3 a, Vector3 b)
        {
            if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1.5f, NavMesh.AllAreas)) return NavMeshPathStatus.PathInvalid;
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            return path.status;
        }

        private static IEnumerator Reload(int slot, float yaw)
        {
            Assert.IsTrue(SaveSystem.SaveManual(slot, SaveSystem.PoseSpot(Her().transform.position, yaw)), "the save");
            int applies = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(slot));
            yield return HoldSoftlockTests.WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying && SaveSystem.Applies > applies, 240f);
            yield return new WaitForSeconds(1f);
            Her().GetComponentInChildren<Health>().SetInvulnerable(true);
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator TheShutters_KeepTheFloorOut_HoldHerIn_KeepASave_AndTheBreakerRaisesThem()
        {
            yield return HoldSoftlockTests.LoadWorld();
            yield return HoldSoftlockTests.PastTheWake();
            HallLock hall = Object.FindFirstObjectByType<HallLock>();
            Assert.IsNotNull(hall, "the lock of G18 (Act1DiningShutters.Patch)");
            RollerShutter[] shutters = hall.shutters;
            Assert.AreEqual(2, shutters.Length, "G2 and G19");
            Assert.IsTrue(shutters.All(s => !s.IsDown && !s.block.enabled), "up before she comes");
            RollerShutter g2 = shutters.First(s => s.name == "Shutter_G2");

            // 1. In G2 at the glass doors: the public floor wakes and sees her.
            Vector3 mouth = G18(35f, 0f, 3f);
            Tank.Teleport(mouth + Vector3.left * 2.2f, 90f);
            yield return HoldSoftlockTests.WaitUntil(() => RoomTracker.CurrentId == "G2" && Outsiders().Length > 0, 8f);
            SoldierBrain[] outside = Outsiders();
            foreach (SoldierBrain s in outside) s.Alert("test", callOthers: true);
            yield return new WaitForSeconds(1.5f);
            int alerted = outside.Count(s => s != null && s.Alerted);
            Debug.Log($"[DiningShutterTests] outside the hall: {outside.Length} soldiers ({string.Join(", ", outside.Select(s => s.name + "@" + RoomOf(s.transform.position)))}), {alerted} alerted");
            Assert.Greater(alerted, 0, "the soldiers of the public floor hunt her");

            // 2. She walks in: the shutters drop behind her.
            Tank.Teleport(mouth + Vector3.left * 1.2f, 90f);
            yield return null;
            yield return Walk(6f, () => Her().transform.position.x > mouth.x + 1.9f);
            Assert.AreEqual("G18", RoomTracker.CurrentId, "she is in the hall");
            float t0 = Time.time;
            yield return HoldSoftlockTests.WaitUntil(() => StoryFlags.Has(Down), 8f);
            Assert.IsTrue(StoryFlags.Has(Down), "the shutters drop when she crosses into G18");
            yield return HoldSoftlockTests.WaitUntil(() => shutters.All(s => s.Settled), 3f);
            Debug.Log($"[DiningShutterTests] the drop {Time.time - t0:0.0} s after she came in, {hall.Moved} figures moved out of a doorway");
            Assert.IsTrue(shutters.All(s => s.IsDown && s.block.enabled && s.carve.enabled), "both down and solid");
            Round569Stills.From(G18(42.5f, 2.6f, 5.5f), G18(35.3f, 1.2f, 3f), "g18_1_shutters_down");

            // 3. She cannot leave: she walks into the G2 shutter and the G19 shutter, and the NavMesh has no way out.
            Tank.Teleport(G18(36.6f, 0f, 3f), 270f);
            yield return Walk(3f, null);
            float g2x = Her().transform.position.x - mouth.x;
            Assert.AreEqual("G18", RoomTracker.CurrentId, "the G2 shutter holds her in");
            Tank.Teleport(G18(41f, 0f, 1.4f), 180f);
            yield return Walk(3f, null);
            float g19z = Her().transform.position.z - G18(0f, 0f, 0f).z;
            Assert.AreEqual("G18", RoomTracker.CurrentId, "the G19 shutter holds her in");
            yield return new WaitForSeconds(0.5f);
            NavMeshPathStatus toG2 = Way(G18(37f, 0f, 3f), mouth + Vector3.left * 2.5f), toG19 = Way(G18(41f, 0f, 1.5f), G18(41f, 0f, -1.5f));
            Debug.Log($"[DiningShutterTests] she stops {g2x:0.00} m inside the G2 doorway and at plan z {g19z:0.00} at G19; the NavMesh to G2 {toG2}, to G19 {toG19}");
            Assert.Greater(g2x, 0.1f, "she stays inside the G2 doorway");
            Assert.Greater(g19z, 0.2f, "she stays inside the G19 doorway");
            Assert.AreNotEqual(NavMeshPathStatus.PathComplete, toG2, "no way out to G2 for a figure");
            Assert.AreNotEqual(NavMeshPathStatus.PathComplete, toG19, "no way out to G19 for a figure");

            // 4. The flood: 20 s in the middle of the hall, the floor's soldiers on her, none of them comes in.
            Tank.Teleport(G18(43f, 0f, 6.5f), 270f);
            int cameIn = 0;
            float nearest = 99f, watch = Time.time;
            var seen = new HashSet<SoldierBrain>();
            while (Time.time - watch < 20f)
            {
                foreach (SoldierBrain s in Outsiders())
                {
                    seen.Add(s);
                    if (!s.Alerted) s.Alert("test", callOthers: false);
                    if (RoomOf(s.transform.position) == "G18") cameIn++;
                    nearest = Mathf.Min(nearest, HallLock.Distance(g2, s.transform.position));
                }
                yield return null;
            }
            Debug.Log($"[DiningShutterTests] the flood: {seen.Count} soldiers from outside on her for 20 s, the nearest {nearest:0.0} m from the G2 shutter, frames in the hall {cameIn}");
            Assert.AreEqual(0, cameIn, "no soldier from outside comes into the hall while the shutters are down");
            Assert.IsFalse(hall.Valved, "the safety valve did not open it");

            // 5. A save and a load in the locked hall: still locked, at once.
            yield return Reload(1, 270f);
            hall = Object.FindFirstObjectByType<HallLock>();
            shutters = hall.shutters;
            g2 = shutters.First(s => s.name == "Shutter_G2");
            Debug.Log($"[DiningShutterTests] after the load in the hall: she in {RoomTracker.CurrentId}, down {StoryFlags.Has(Down)}, up {StoryFlags.Has(Up)}, shutters {string.Join(", ", shutters.Select(s => s.name + (s.IsDown ? " down" : " up")))}");
            Assert.AreEqual("G18", RoomTracker.CurrentId);
            Assert.IsTrue(StoryFlags.Has(Down) && !StoryFlags.Has(Up), "the flags of the lock");
            Assert.IsTrue(shutters.All(s => s.IsDown && s.Settled && s.block.enabled), "the shutters down at the load, no roll");
            Assert.AreEqual(0, shutters.Sum(s => s.Moves), "no drop played at the load");
            foreach (SoldierBrain s in Outsiders()) s.Alert("test", callOthers: false);
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(0, Outsiders().Count(s => RoomOf(s.transform.position) == "G18"), "still no soldier from outside after the load");

            // 6. The stair on her own feet, then the breaker.
            FlagSwitch breaker = Object.FindObjectsByType<FlagSwitch>(FindObjectsSortMode.None).First(f => f.flag == Up);
            Tank.Teleport(G18(36.6f, 0f, 5.6f), 0f);
            yield return null;
            float top = -99f;
            yield return Walk(10f, () => { top = Mathf.Max(top, Her().transform.position.y); return Her().transform.position.z > G18(0f, 0f, 11.6f).z; });
            Vector3 up = Her().transform.position - G18(0f, 0f, 0f);
            Debug.Log($"[DiningShutterTests] the climb: she stands at plan ({up.x:0.00}, {up.y:0.00}, {up.z:0.00}), the highest {top - G18(0f, 0f, 0f).y:0.00} m");
            Assert.Greater(up.y, 3.5f, "she walks up the stair to the landing");
            Assert.Greater(up.z, 11.1f, "on the landing");
            Tank.Teleport(Her().transform.position, 270f);
            yield return new WaitForSeconds(0.3f);
            Interactor hand = Her().GetComponent<Interactor>();
            Assert.AreEqual(breaker, hand.FindFocus(), "the breaker is the focus when she faces the west wall of the landing");
            Round569Stills.Game("g18_2_breaker_game");
            Round569Stills.From(G18(39.2f, 5.2f, 9.2f), G18(35.6f, 4.4f, 12f), "g18_2_breaker");
            Assert.AreEqual("switch:" + Up, breaker.Confirm(hand));
            yield return HoldSoftlockTests.WaitUntil(() => shutters.All(s => !s.IsDown && s.Settled), 5f);
            Assert.IsTrue(shutters.All(s => !s.IsDown && !s.block.enabled && !s.carve.enabled), "both up, the doorways open");
            Assert.IsFalse(breaker.Available, "the breaker is spent");

            // 7. After: the way is open, she walks out to G2, and the hall still fights.
            yield return new WaitForSeconds(1f);
            NavMeshPathStatus open = Way(G18(37f, 0f, 3f), mouth + Vector3.left * 2.5f);
            SoldierBrain[] team = HallTeam();
            int fighting = team.Count(s => s.Alerted);
            Tank.Teleport(G18(37f, 0f, 3f), 270f);
            yield return null;
            Round569Stills.From(G18(42.5f, 2.6f, 5.5f), G18(35.3f, 1.2f, 3f), "g18_3_shutters_up");
            yield return Walk(5f, () => RoomTracker.CurrentId == "G2");
            Debug.Log($"[DiningShutterTests] after the breaker: the NavMesh to G2 {open}, she in {RoomTracker.CurrentId}, the hall {team.Length} alive, {fighting} on her");
            Assert.AreEqual(NavMeshPathStatus.PathComplete, open, "a figure has its way through again");
            Assert.AreEqual("G2", RoomTracker.CurrentId, "she walks out");
            Assert.Greater(fighting, 0, "the soldiers of the hall keep fighting");

            // 8. A save and a load after: the shutters stay up.
            yield return Reload(2, 270f);
            hall = Object.FindFirstObjectByType<HallLock>();
            Debug.Log($"[DiningShutterTests] after the second load: she in {RoomTracker.CurrentId}, shutters {string.Join(", ", hall.shutters.Select(s => s.name + (s.IsDown ? " down" : " up")))}");
            Assert.IsTrue(hall.shutters.All(s => !s.IsDown && !s.block.enabled), "up for good");
        }
    }
}
#endif
