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
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The lift of the foyer G5 (rounds 147 and 148): the car is the locked place of the plinth puzzle. While the flag
    /// demo_g5_plinths is down, she must not get into the car, from the foyer or from the main entrance G13b next to it, and
    /// she must not take the reward in it. With the flag up, she walks in, takes the reward and rides up to W2. The test
    /// asks the NavMesh for a path and drives her with the real controller (a virtual pad, as the walk bot).
    /// Batch: tools/unity.sh test playmode LiftGateTests.
    /// </summary>
    public class LiftGateTests
    {
        private const string World = "Act1", Flag = "demo_g5_plinths";
        private const float InCar = 0.9f; // she stands in the car: this close to its floor point

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_lift_gate_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            HoldSoftlockTests.Pad.Stop();
            StoryFlags.Drop(Flag);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheShutLift_KeepsHerOut_FromTheFoyer_AndFromTheMainEntrance_TheOpenLift_TakesHerUp()
        {
            yield return LoadWorld();
            Assert.IsFalse(StoryFlags.Has(Flag), "the plinths are not in order at the start");
            Transform car = GameObject.Find("Lift_Car_G5").transform, plinth = GameObject.Find("Modesty_Plinth").transform;
            FlagGate gate = UnityEngine.Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(g => g.name == "Gate_Lift");
            Transform leaf = gate.transform.Find("Lift_Door");
            LiftRide ride = UnityEngine.Object.FindObjectsByType<LiftRide>(FindObjectsSortMode.None).First(l => l.name == "Lift_Button_G5");
            ItemPickup[] reward = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None)
                .Where(p => p.name == "Capsule_Lift_Edgar" || p.name == "Capsule_Lift_Warspite" || p.name == "Lift_Delivery_Note").ToArray();
            Assert.AreEqual(3, reward.Length, "the reward in the car: two capsules and the note");
            string[] names = reward.Select(p => p.name).ToArray();
            Assert.IsTrue(leaf.gameObject.activeInHierarchy, "the lift door is shut");
            Vector3 carAt = car.position, centre = plinth.position;
            Vector3 dir = carAt - centre; dir.y = 0f; dir.Normalize();
            Debug.Log($"[LiftGate] car {V(carAt)}, foyer centre {V(centre)}, door {V(leaf.position)} size {V(leaf.lossyScale)} yaw {leaf.eulerAngles.y:0}");
            foreach (Collider c in Physics.OverlapBox(carAt + Vector3.up * 1.2f, new Vector3(2.5f, 1f, 2.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                         .OrderBy(c => Vector3.Distance(c.bounds.center, carAt)))
                Debug.Log($"[LiftGate] solid near the car: {c.name} (on {c.transform.parent?.name}) centre {V(c.bounds.center)} size {V(c.bounds.size)}");
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (!h.CompareTag("Player") && h.GetComponentInParent<TankController>() == null && Vector3.Distance(h.transform.position, centre) < 16f)
                {
                    Transform body = h.transform; // the largest part of the tree that holds only this figure
                    while (body.parent != null && body.parent.GetComponent<GlorifiedBody.Rooms.Room>() == null && body.parent.GetComponentsInChildren<Health>(true).Length == 1) body = body.parent;
                    body.gameObject.SetActive(false); // the fight of the foyer stays out of the walk
                }

            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            Interactor hand = lucy.GetComponent<Interactor>();
            GlorifiedBody.Rooms.Room g13b = GlorifiedBody.Rooms.Room.Of("G13b");
            GlorifiedBody.Rooms.Room.Exit east = g13b.exits.First(e => e.to == "G5");
            Vector3 eastMouth = g13b.transform.position + east.mouth;
            Vector3 foyerStart = centre + dir * 5.2f, entranceStart = eastMouth - east.outward * 2.5f;
            var failures = new List<string>();

            // (a) The NavMesh, the door shut.
            for (int i = 0; i < 10; i++) yield return null;
            foreach ((string from, Vector3 at) in new[] { ("the foyer", foyerStart), ("G13b", entranceStart) })
            {
                string path = NavPath(at, carAt, out bool complete, out float length);
                Debug.Log($"[LiftGate] shut: NavMesh path from {from} to the car: {path}");
                if (complete) failures.Add($"shut: a complete NavMesh path from {from} into the car, {length:0.0} m");
            }

            // (b) The walk, the door shut: straight at the car from the foyer; through the doorway of G13b and on to the car.
            HoldSoftlockTests.Pad.Start();
            var walks = new (string from, Vector3 start, Vector3[] way)[]
            {
                ("the foyer", foyerStart, new[] { carAt }),
                ("G13b", entranceStart, new[] { eastMouth + east.outward * 0.9f, carAt }),
                ("G13b, by the NavMesh", entranceStart, Corners(entranceStart, carAt)),
            };
            foreach (var walk in walks)
            {
                tank.Teleport(walk.start, Yaw(walk.start, walk.way[0]));
                yield return new WaitForSecondsRealtime(0.3f);
                foreach (Vector3 corner in walk.way) yield return Drive(lucy.transform, corner, 12f);
                float off = Planar(lucy.transform.position, carAt);
                yield return TryTheCar(hand, ride, reward);
                string taken = string.Join(", ", names.Where((n, k) => Gone(reward[k])));
                Debug.Log($"[LiftGate] shut: the walk from {walk.from} ends at {V(lucy.transform.position)}, {off:0.00} m from the car point, " +
                          $"along the lift axis {Vector3.Dot(lucy.transform.position - centre, dir):0.00} m from the centre (the door at 7.5), " +
                          $"focus '{hand.Focus?.name}', last '{hand.LastResult}', taken [{taken}], rides {ride.Rides}");
                if (off < InCar) failures.Add($"shut: from {walk.from} she stands in the car, {off:0.00} m from its point");
                if (taken.Length > 0) failures.Add($"shut: from {walk.from} she takes [{taken}]");
                if (ride.Rides > 0) failures.Add($"shut: from {walk.from} the lift rides");
            }

            // The reverse: the plinths in order, the door opens, she walks in, takes the reward and rides up.
            StoryFlags.Raise(Flag);
            yield return WaitUntil(() => !leaf.gameObject.activeInHierarchy, 3f);
            for (int i = 0; i < 10; i++) yield return null; // the carving follows the leaf
            Assert.IsFalse(leaf.gameObject.activeInHierarchy, "the door opens with the flag");
            string open = NavPath(foyerStart, carAt, out bool openComplete, out float openLength);
            Debug.Log($"[LiftGate] open: NavMesh path from the foyer to the car: {open}");
            if (!openComplete) failures.Add("open: no complete NavMesh path from the foyer into the car");
            tank.Teleport(foyerStart, Yaw(foyerStart, carAt));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Drive(lucy.transform, carAt, 12f);
            float inside = Planar(lucy.transform.position, carAt);
            for (int k = 0; k < 6 && ride.Rides == 0; k++) yield return TryTheCar(hand, ride, reward);
            yield return new WaitForSecondsRealtime(1.5f);
            Transform landing = GameObject.Find("Lift_Landing_W2").transform;
            float atLanding = Planar(lucy.transform.position, landing.position);
            Debug.Log($"[LiftGate] open: she stops {inside:0.00} m from the car point, takes {reward.Count(Gone)} of 3, rides {ride.Rides}, " +
                      $"ends {atLanding:0.00} m from the landing in W2 (room {GlorifiedBody.Rooms.RoomTracker.CurrentId})");
            if (inside >= InCar) failures.Add($"open: she does not get into the car, {inside:0.00} m from its point");
            if (ride.Rides != 1 || atLanding > 1f) failures.Add($"open: the ride does not take her up: rides {ride.Rides}, {atLanding:0.00} m from the landing");
            HoldSoftlockTests.Pad.Stop();
            Debug.Log($"[LiftGate] {failures.Count} failures");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        /// <summary>The Interact key on what she faces in the car: a pickup gets the question and the yes, the button its press.</summary>
        private static IEnumerator TryTheCar(Interactor hand, LiftRide ride, ItemPickup[] reward)
        {
            for (int k = 0; k < 4; k++)
            {
                yield return null;
                Interactable focus = hand.Focus;
                if (focus == null || (focus != ride && !reward.Any(p => p != null && p == focus))) yield break;
                HoldSoftlockTests.Pad.pad.Tap(InputManager.GameAction.Interact);
                yield return new WaitForSecondsRealtime(0.3f);
                if (hand.Current == Interactor.State.Confirming)
                {
                    HoldSoftlockTests.Pad.pad.Tap(InputManager.GameAction.Interact);
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                if (hand.Current == Interactor.State.Message) yield return new WaitForSecondsRealtime(Interactor.MessageSeconds + 0.3f);
                if (hand.Current == Interactor.State.Reading) // the delivery note opens in the reader (the game waits): closed with Back
                {
                    Debug.Log($"[LiftGate] she reads {hand.Reading?.name}");
                    HoldSoftlockTests.Pad.pad.Tap(InputManager.GameAction.Back);
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                if (focus == ride) yield break;
            }
        }

        /// <summary>Tank steering at one point, as the walk bot: turn until she faces it, then walk; stops 0.3 m short, or on the time.</summary>
        private static IEnumerator Drive(Transform lucy, Vector3 corner, float seconds)
        {
            VirtualPad pad = HoldSoftlockTests.Pad.pad;
            float t0 = Time.realtimeSinceStartup;
            int turning = 0;
            while (Time.realtimeSinceStartup - t0 < seconds && Planar(lucy.position, corner) > 0.3f)
            {
                Vector3 to = corner - lucy.position; to.y = 0f;
                Vector3 fwd = lucy.forward; fwd.y = 0f;
                float signed = Vector3.SignedAngle(fwd, to, Vector3.up), dist = to.magnitude;
                if (turning == 0 && Mathf.Abs(signed) > 8f) turning = signed < 0f ? -1 : 1;
                if (turning != 0 && (Mathf.Abs(signed) <= 2f || Mathf.Sign(signed) != turning)) turning = 0;
                pad.SetHeld(InputManager.GameAction.TurnLeft, turning < 0);
                pad.SetHeld(InputManager.GameAction.TurnRight, turning > 0);
                bool ahead = Mathf.Abs(signed) < (dist < 2f ? 15f : 45f);
                pad.SetHeld(InputManager.GameAction.Forward, ahead);
                pad.SetHeld(InputManager.GameAction.Run, false);
                yield return null;
            }
            pad.ReleaseAll();
            yield return null;
        }

        private static string NavPath(Vector3 from, Vector3 to, out bool complete, out float length)
        {
            complete = false;
            length = 0f;
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 1.5f, NavMesh.AllAreas)) return "no NavMesh at the start";
            if (!NavMesh.SamplePosition(to, out NavMeshHit b, 1.5f, NavMesh.AllAreas)) return "no NavMesh within 1.5 m of the car point";
            var path = new NavMeshPath();
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
            for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
            Vector3 end = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : a.position;
            complete = path.status == NavMeshPathStatus.PathComplete && Planar(end, to) < InCar;
            return $"{path.status}, {length:0.0} m, {path.corners.Length} corners, ends {Planar(end, to):0.00} m from the car point (the sample {Planar(b.position, to):0.00} m off)";
        }

        private static Vector3[] Corners(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out NavMeshHit b, 1.5f, NavMesh.AllAreas))
                return new[] { to };
            var path = new NavMeshPath();
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
            return path.corners.Skip(1).Concat(new[] { to }).ToArray();
        }

        /// <summary>A pickup she took: marked, or already gone from the scene.</summary>
        private static bool Gone(ItemPickup p) => p == null || p.Taken;

        private static float Planar(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
        private static float Yaw(Vector3 from, Vector3 to) { Vector3 d = to - from; d.y = 0f; return Quaternion.LookRotation(d, Vector3.up).eulerAngles.y; }
        private static string V(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f); // the loading screen takes 26 to 64 s on a busy PC (2026-12-18, 402 cameras in its tour): 30 s cut it short, and the wake came after the test freed her
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the slice is in the build (Act1World.BuildAll)");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            // The wake (cutscene 01 and the frame) at the load: skipped and freed, as the act1 bot does.
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSecondsRealtime(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
