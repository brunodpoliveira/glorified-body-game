#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The trap of the cold room W16 as a player meets it (DEMO_PLAN §10.5c; round 553, Bruno: "trigger the hybrid fight in w16 after
    /// conditions are met"). She lifts the statue copy off its cart with mk_orzabal and the defend key (the input of the game, not a
    /// flag), the trap springs, the hybrid leaps out of the hatch bay of the centre machine onto the floor, goes to her and strikes.
    /// The vent valve stops the blast. She jams the fire door from the W11 side with its lever, and the door holds the hybrid in the
    /// room: it bangs on the leaf and does not pass. The scene: Act1World.BuildAll. Batch: tools/unity.sh test playmode ColdTrapPlayerTests.
    /// </summary>
    public class ColdTrapPlayerTests
    {
        private const string World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_cold_trap_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 90f); // 90 s: the Act1 load took 53 s on a busy PC (round 553)
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the slice is in the build (Act1World.BuildAll)");
            GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.Current != null, 3f);
            // Past the wake (as Act1Tests).
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SheLiftsTheCopy_TheHybridLeavesTheMachineAndStrikes_TheValveStops_TheJammedDoorHoldsIt()
        {
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            Interactor who = lucy.GetComponent<Interactor>();
            lucy.GetComponent<PsychicStats>().RefillAll();
            ColdTrap trap = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Assert.IsNotNull(trap, "the trap of W16");
            Assert.IsNotNull(trap.copy, "the copy on its cart");
            Assert.IsNotNull(trap.hybrid, "the hybrid");
            Assert.IsFalse(trap.Sprung, "not sprung at the start");
            GlorifiedBody.Rooms.Room w16 = GlorifiedBody.Rooms.Room.Of("W16");
            Transform machine = w16.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Cryo_Machine");
            Assert.IsNotNull(machine, "the centre machine");
            // The armed figures of W11 next door stay out of it (the test is the trap).
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (h.gameObject != lucy && !h.transform.IsChildOf(lucy.transform) && h.GetComponent<Sleeper>() == null && Vector3.Distance(h.transform.position, trap.copy.position) < 30f) h.Kill();

            // She stands 2.2 m before the copy, on the side of the machine, and faces it.
            Vector3 copyFoot = trap.copy.position + Vector3.down * 0.9f;
            Vector3 toMachine = Vector3.ProjectOnPlane(machine.position - copyFoot, Vector3.up).normalized;
            Assert.IsTrue(NavMesh.SamplePosition(copyFoot + toMachine * 2.2f, out NavMeshHit standHit, 1f, NavMesh.AllAreas), "she can stand before the copy");
            Vector3 toCopy = Vector3.ProjectOnPlane(trap.copy.position - standHit.position, Vector3.up).normalized;
            tank.Teleport(standHit.position, Quaternion.LookRotation(toCopy).eulerAngles.y);
            yield return new WaitForSeconds(Mathf.Max(1.5f, ColdTrap.SettleSeconds + 0.5f));
            Assert.IsFalse(trap.Sprung, "she stands by it: nothing yet");

            // The lift: mk_orzabal, the defend key held (the game's input), the copy rises off its cart.
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            float sprungAt;
            try
            {
                powers.Select(PowerKind.Telekinesis);
                lucy.GetComponent<PsychicStats>().ResetShort();
                pad.Tap(InputManager.GameAction.Carry);
                yield return WaitUntil(() => powers.Carrying, 2f);
                Debug.Log($"[ColdTrapPlayerTests] the lift: result '{powers.LastResult}', the copy {Vector3.Distance(lucy.transform.position, trap.copy.position):0.0} m away");
                Assert.IsTrue(powers.Carrying, "the carry key lifts the copy");
                Assert.AreEqual(trap.copy.gameObject, powers.HeldLift.gameObject, "the copy in front of her");
                yield return WaitUntil(() => trap.Sprung, 3f);
                sprungAt = Time.time;
                Debug.Log($"[ColdTrapPlayerTests] the trap: sprung {trap.Sprung}, blowing {trap.Blowing}, the copy at {trap.copy.position.ToString("F2")}");
                Assert.IsTrue(trap.Sprung, "the lift springs the trap");
                Assert.IsTrue(trap.Blowing && trap.blast.activeSelf, "the blast blows in the doorway");
                if (powers.Carrying) pad.Tap(InputManager.GameAction.Carry); // the press drops it, if the blast did not
                yield return WaitUntil(() => !powers.Carrying, 2f);
            }
            finally
            {
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
                UnityEngine.Object.Destroy(driver.gameObject);
            }

            // The hybrid: out of the hatch bay onto the floor, at her, and it strikes.
            Sleeper hybrid = trap.hybrid;
            NavMeshAgent agent = hybrid.GetComponent<NavMeshAgent>();
            yield return WaitUntil(() => hybrid.IsAwake, trap.hybridAt + 2f);
            Assert.IsTrue(hybrid.IsAwake, "the hybrid wakes");
            float wokeAfter = Time.time - sprungAt;
            yield return WaitUntil(() => !hybrid.Leaping, 2f);
            float bay = Flat(hybrid.WokeAt, machine.position), landed = Flat(hybrid.LandedAt, machine.position);
            Debug.Log($"[ColdTrapPlayerTests] the hybrid woke {wokeAfter:0.0} s after the spring at {hybrid.WokeAt.ToString("F2")} ({bay:0.00} m from the machine's axis, {hybrid.WokeAt.y - w16.BaseY:0.00} m over the floor), landed at {hybrid.LandedAt.ToString("F2")} ({landed:0.00} m), on the NavMesh {agent.isOnNavMesh}");
            Assert.Greater(landed, 1.9f, "it lands outside the machine (the plinth is 1.89 m in radius)");
            Assert.Less(Mathf.Abs(hybrid.LandedAt.y - w16.BaseY), 0.3f, "on the floor");
            Assert.IsTrue(agent.isOnNavMesh, "on the NavMesh");
            int strikesBefore = hybrid.Strikes;
            float t0 = Time.time;
            yield return WaitUntil(() => hybrid.Strikes > strikesBefore, 15f);
            float walked = Flat(hybrid.transform.position, hybrid.LandedAt);
            Debug.Log($"[ColdTrapPlayerTests] the first strike {Time.time - t0:0.0} s after the landing, {Flat(hybrid.transform.position, lucy.transform.position):0.00} m from her, walked {walked:0.00} m, strikes {hybrid.Strikes}");
            Assert.Greater(hybrid.Strikes, strikesBefore, "the hybrid strikes her");
            Assert.Less(Flat(hybrid.transform.position, lucy.transform.position), hybrid.reach + 0.3f, "at arm's length");

            // The vent valve at the far end of the room: the blast stops.
            FlagSwitch valve = UnityEngine.Object.FindObjectsByType<FlagSwitch>(FindObjectsSortMode.None).FirstOrDefault(s => s.flag == ColdTrap.ValveFlag);
            Assert.IsNotNull(valve, "the vent valve");
            Vector3 valveFoot = new Vector3(valve.transform.position.x, w16.BaseY, valve.transform.position.z);
            Vector3 inward = Vector3.ProjectOnPlane(machine.position - valveFoot, Vector3.up).normalized;
            Assert.IsTrue(NavMesh.SamplePosition(valveFoot + inward * 0.9f, out NavMeshHit valveHit, 1f, NavMesh.AllAreas), "she can stand at the valve");
            tank.Teleport(valveHit.position, Quaternion.LookRotation(-inward).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            string turned = valve.Confirm(who);
            yield return WaitUntil(() => !trap.Blowing, 2f);
            Debug.Log($"[ColdTrapPlayerTests] the valve: '{turned}', blowing {trap.Blowing}");
            Assert.AreEqual("switch:" + ColdTrap.ValveFlag, turned);
            Assert.IsFalse(trap.Blowing || trap.blast.activeSelf, "the valve stops the blast");

            // Out to W11, the lever jams the fire door: the hybrid comes to the leaf, bangs, and stays in the cold room.
            GlorifiedBody.Rooms.Room.Exit exit = w16.exits.First(e => e.to == "W11");
            Vector3 mouth = w16.transform.position + exit.mouth;
            FireDoor door = FireDoor.All.OrderBy(d => Flat(d.transform.position, mouth)).FirstOrDefault();
            Assert.IsNotNull(door, "the fire door of the cold room");
            Assert.Less(Flat(door.transform.position, mouth), 1f, "the fire door is in the W11 doorway");
            DoorLever lever = UnityEngine.Object.FindObjectsByType<DoorLever>(FindObjectsSortMode.None).FirstOrDefault(l => l.door == door);
            Assert.IsNotNull(lever, "its lever");
            Assert.IsTrue(NavMesh.SamplePosition(mouth + exit.outward * 1.8f, out NavMeshHit outHit, 1f, NavMesh.AllAreas), "a floor point in W11 past the door");
            tank.Teleport(outHit.position, Quaternion.LookRotation(-exit.outward).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            string jam = "";
            for (float t = 0f; t < 4f && !jam.StartsWith("jammed"); t += 0.25f)
            {
                jam = lever.Confirm(who); // a body in the leaf's way refuses it: try again
                if (!jam.StartsWith("jammed")) yield return new WaitForSeconds(0.25f);
            }
            Debug.Log($"[ColdTrapPlayerTests] the lever: '{jam}', the door {door.Current}, the lever in {lever.GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id}");
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "the lever jams the door");
            yield return WaitUntil(() => hybrid.AtDoor || hybrid.Bangs > 0, 20f);
            Assert.IsTrue(hybrid.AtDoor || hybrid.Bangs > 0, "the hybrid comes to the door");
            yield return new WaitForSeconds(4f);
            float side = Vector3.Dot(hybrid.transform.position - mouth, exit.outward);
            Debug.Log($"[ColdTrapPlayerTests] at the door: the hybrid {side:0.00} m on the W11 side of the doorway, bangs {hybrid.Bangs} (door {door.Bangs}, kicks {door.Kicks}), the door {door.Current}");
            Assert.Less(side, 0.1f, "the door holds it in the cold room");
            Assert.Greater(hybrid.Bangs, 0, "it bangs on the door");
            Assert.AreEqual(FireDoor.State.Jammed, door.Current, "the door holds");
            Assert.AreEqual(0, door.Kicks, "it does not break the door");
        }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
