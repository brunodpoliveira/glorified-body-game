#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The carry of mk_orzabal (Bruno, 2026-11-06: hold to select and lift, the mouse moves it, release to drop; the carry key since 2026-12-04) and the
    /// physics puzzle, in the PHYSICS TEST room (PhysicsTestSetup.BuildPhysicsTest). Batch: tools/unity.sh test playmode PhysicsTests.
    /// </summary>
    public class PhysicsTests
    {
        private const string Room = "PhysicsTest";

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private GameObject lucy;
        private PsychicStats stats;
        private PsychicPowers powers;
        private TankController tank;
        private GameObject boxA, boxB;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            StoryFlags.Set(new string[0]);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 15f);
            yield return null;
            Assert.AreEqual(Room, SceneManager.GetActiveScene().name, "PhysicsTestSetup.BuildPhysicsTest");
            lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            stats = lucy.GetComponent<PsychicStats>();
            powers = lucy.GetComponent<PsychicPowers>();
            tank = lucy.GetComponent<TankController>();
            boxA = GameObject.Find("Box_A");
            boxB = GameObject.Find("Box_B");
            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            powers.Select(PowerKind.Telekinesis);
            yield return new WaitForSeconds(0.5f); // the boxes settle
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            pad.ReleaseAll();
            pad.Look = Vector2.zero;
            pad.Scroll = 0f;
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            yield return null;
        }

        private void Face(GameObject target)
        {
            Vector3 to = target.transform.position - lucy.transform.position;
            to.y = 0f;
            tank.Teleport(lucy.transform.position, Quaternion.LookRotation(to).eulerAngles.y);
        }

        private IEnumerator Lift(GameObject box)
        {
            Face(box);
            yield return null;
            pad.Tap(InputManager.GameAction.Carry);
            yield return WaitUntil(() => powers.Carrying, 2f);
            Assert.IsTrue(powers.Carrying, "the press lifts " + box.name);
            Assert.AreEqual(box, powers.HeldLift.gameObject, "the one in front of her");
            yield return new WaitForSeconds(PsychicPowers.CarryRise + 0.1f);
        }

        /// <summary>Holds the mouse until the box is near the point, seen from above.</summary>
        private IEnumerator Steer(GameObject box, Vector3 point, float seconds)
        {
            Camera cam = Camera.main;
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                Vector3 to = point - box.transform.position;
                to.y = 0f;
                if (to.magnitude < 0.08f) break;
                Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized, away = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                pad.Look = new Vector2(Mathf.Clamp(Vector3.Dot(to, right) * 3f, -1f, 1f), Mathf.Clamp(Vector3.Dot(to, away) * 3f, -1f, 1f));
                yield return null;
            }
            pad.Look = Vector2.zero;
        }

        private IEnumerator Raise(float seconds)
        {
            pad.Scroll = 0.05f;
            yield return new WaitForSeconds(seconds);
            pad.Scroll = 0f;
        }

        [UnityTest]
        public IEnumerator TheHeldKey_LiftsTheBox_TheMouseMovesIt_TheReleaseDropsIt_ForTheCostOfALift()
        {
            stats.DebugSet(100f, 0f);
            float floorY = boxA.transform.position.y;
            yield return Lift(boxA);
            Assert.Greater(boxA.transform.position.y, floorY + 0.4f, "it rises");
            Assert.IsFalse(tank.MovementLocked, "she walks while she holds it (round 640)");
            float heading = lucy.transform.eulerAngles.y;

            Vector3 at = boxA.transform.position;
            Camera cam = Camera.main;
            Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            pad.Look = new Vector2(1f, 0f);
            yield return new WaitForSeconds(0.4f);
            pad.Look = Vector2.zero;
            Assert.Greater(Vector3.Dot(boxA.transform.position - at, right), 0.3f, "mouse right: it goes right on the screen");

            at = boxA.transform.position;
            Vector3 away = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            pad.Look = new Vector2(0f, -1f);
            yield return new WaitForSeconds(0.3f);
            pad.Look = Vector2.zero;
            Assert.Less(Vector3.Dot(boxA.transform.position - at, away), -0.2f, "mouse down: it comes toward the camera");

            float height = boxA.transform.position.y;
            yield return Raise(0.3f);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(boxA.transform.position.y, height + 0.3f, "the wheel raises it");

            pad.Tap(InputManager.GameAction.Carry);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(powers.Carrying);
            Assert.AreEqual(floorY, boxA.transform.position.y, 0.05f, "it falls to the floor");
            Assert.IsNotNull(boxA, "a drop does not break it");
            Assert.IsFalse(tank.MovementLocked, "her feet are free");
            Assert.AreEqual(100f - PsychicPowers.LiftCost, stats.Mk(PowerKind.Telekinesis), 0.01f, "a lift costs the same on anything");
        }

        [UnityTest]
        public IEnumerator TheCarry_SheWalksWithTheBox_ItGoesWithHerAndTurnsWithHer_TheNextPressDropsIt()
        {
            // Round 640 (Bruno, CANON): "yes, let her walk while carrying". The move keys move her during the carry of the key R.
            stats.DebugSet(100f, 0f);
            // An open lane: the box 1.5 m north of her, nothing in front of it for 3 m.
            Rigidbody body = boxA.GetComponent<Rigidbody>();
            body.position = new Vector3(-5f, boxA.transform.position.y, -3.5f);
            boxA.transform.position = body.position;
            tank.Teleport(new Vector3(-5f, 0f, -5f), 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            float floorY = boxA.transform.position.y;
            yield return Lift(boxA);
            Assert.IsFalse(tank.MovementLocked, "the carry does not lock her feet");
            yield return new WaitForSeconds(0.2f);

            Vector3 herStart = lucy.transform.position, boxStart = boxA.transform.position;
            Vector3 offsetStart = Vector3.ProjectOnPlane(boxStart - herStart, Vector3.up);
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return new WaitForSeconds(1f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return new WaitForSeconds(0.2f);
            Vector3 herMoved = Vector3.ProjectOnPlane(lucy.transform.position - herStart, Vector3.up);
            Vector3 boxMoved = Vector3.ProjectOnPlane(boxA.transform.position - boxStart, Vector3.up);
            Vector3 offsetNow = Vector3.ProjectOnPlane(boxA.transform.position - lucy.transform.position, Vector3.up);
            Debug.Log($"[PhysicsTests] the walk with the carry: she moved {herMoved.magnitude:0.00} m, the box {boxMoved.magnitude:0.00} m, " +
                      $"the box from her {offsetStart.magnitude:0.00} m before, {offsetNow.magnitude:0.00} m after (a change of {(offsetNow - offsetStart).magnitude:0.00} m), " +
                      $"the box {boxA.transform.position.y - boxStart.y:+0.00;-0.00} m in height");
            Assert.Greater(herMoved.magnitude, 1f, "the forward key moves her while she carries");
            Assert.Greater(boxMoved.magnitude, 1f, "the box goes with her");
            Assert.Less((offsetNow - offsetStart).magnitude, 0.25f, "the box keeps its place in front of her: it is not left behind and it does not snap");
            Assert.IsTrue(powers.Carrying && powers.HeldLift != null && powers.HeldLift.gameObject == boxA, "she still carries the box");
            Assert.AreEqual(boxStart.y, boxA.transform.position.y, 0.1f, "it stays at its height");

            // A turn key turns her, and the box turns with her: it keeps its place in front of her.
            float yawStart = lucy.transform.eulerAngles.y;
            float bearingStart = Vector3.SignedAngle(lucy.transform.forward, offsetNow, Vector3.up);
            pad.SetHeld(InputManager.GameAction.TurnRight, true);
            yield return new WaitForSeconds(0.5f);
            pad.SetHeld(InputManager.GameAction.TurnRight, false);
            yield return new WaitForSeconds(0.3f);
            float turned = Mathf.DeltaAngle(yawStart, lucy.transform.eulerAngles.y);
            Vector3 offsetTurned = Vector3.ProjectOnPlane(boxA.transform.position - lucy.transform.position, Vector3.up);
            float bearing = Vector3.SignedAngle(lucy.transform.forward, offsetTurned, Vector3.up);
            Debug.Log($"[PhysicsTests] the turn with the carry: she turned {turned:0} degrees; the box {bearingStart:0} degrees off her facing before, {bearing:0} after, " +
                      $"{offsetTurned.magnitude:0.00} m from her");
            Assert.Greater(turned, 30f, "the turn key turns her while she carries");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(bearingStart, bearing)), 15f, "the box turns with her");
            Assert.AreEqual(offsetNow.magnitude, offsetTurned.magnitude, 0.25f, "at the same distance");
            Assert.IsTrue(powers.Carrying, "she still carries the box");

            pad.Tap(InputManager.GameAction.Carry);
            yield return WaitUntil(() => !powers.Carrying, 2f);
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(powers.Carrying, "the next press drops it");
            Assert.AreEqual(floorY, boxA.transform.position.y, 0.05f, "it falls to the floor");
            Assert.IsFalse(tank.MovementLocked, "her feet are free");
        }

        [UnityTest]
        public IEnumerator AWall_StopsTheBox_TheBoxStaysInTheRoom()
        {
            yield return Lift(boxA);
            pad.Look = new Vector2(-1f, 0f);
            yield return new WaitForSeconds(3f);
            pad.Look = Vector2.zero;
            Assert.Greater(boxA.transform.position.x, -PhysicsWest, "the west wall stops it");
            pad.Tap(InputManager.GameAction.Carry);
            yield return null;
        }

        private const float PhysicsWest = 8f; // the half width of the room

        [UnityTest]
        public IEnumerator TheBox_OverTheRail_OntoThePlate_OpensTheGate_AndOffItShutsIt()
        {
            const string flag = "physics_test_plate";
            PressurePlate plate = UnityEngine.Object.FindAnyObjectByType<PressurePlate>();
            GameObject gate = GameObject.Find("Gate_Leaf");
            Assert.IsNotNull(gate);
            Assert.IsTrue(gate.activeInHierarchy, "the gate is shut");
            yield return Lift(boxA);
            Vector3 over = plate.transform.position;

            // Without the height the rail stops it.
            yield return Steer(boxA, over, 2.5f);
            Assert.Less(boxA.transform.position.z, 1.5f, "the rail stops a low box");

            yield return Raise(0.5f);
            yield return new WaitForSeconds(0.2f);
            yield return Steer(boxA, over, 4f);
            Assert.Less(Vector3.ProjectOnPlane(boxA.transform.position - over, Vector3.up).magnitude, 0.3f, "over the plate");
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(plate.Pressed, "in the air it presses nothing");
            pad.Tap(InputManager.GameAction.Carry);
            yield return WaitUntil(() => plate.Pressed, 3f);
            Assert.IsTrue(plate.Pressed, $"the box lies on the plate: it lies at {boxA.transform.position}, the plate at {over}");
            Assert.IsTrue(StoryFlags.Has(flag));
            yield return null;
            Assert.IsFalse(gate.activeInHierarchy, "the gate opens");
            Debug.Log($"[PhysicsTests] the box lies at {boxA.transform.position}; the plate at {over}");

            // She lifts it again: the plate rises and the gate shuts.
            pad.ReleaseAll();
            yield return null;
            yield return Lift(boxA);
            yield return WaitUntil(() => !plate.Pressed, 2f);
            Assert.IsFalse(plate.Pressed, "she lifted it");
            yield return null;
            Assert.IsTrue(gate.activeInHierarchy, "the gate shuts");
            pad.Tap(InputManager.GameAction.Carry);
        }

        [UnityTest]
        public IEnumerator ABox_DroppedOnABox_StaysOnIt()
        {
            yield return Lift(boxA);
            Vector3 onto = boxB.transform.position;
            yield return Raise(0.5f);
            yield return new WaitForSeconds(0.3f);
            yield return Steer(boxA, onto, 3f);
            pad.Tap(InputManager.GameAction.Carry);
            yield return new WaitForSeconds(1.5f);
            float edge = boxB.GetComponent<Collider>().bounds.size.y;
            Debug.Log($"[PhysicsTests] stack: A at {boxA.transform.position}, B at {boxB.transform.position}");
            Assert.AreEqual(boxB.transform.position.y + edge, boxA.transform.position.y, 0.1f, "it rests on the other box");
        }

        [UnityTest, Ignore("2026-11-16: the surf is plain physics now (Bruno: no special treatment; the mouse moves the held thing under her, TankController.PlatformDelta carries her). A test of the new surf waits for a run.")]
        public IEnumerator TheSurf_OnABox_TheHeldKeyLiftsItWithHer_TheWalkKeysMoveIt_TheReleaseSetsItDown()
        {
            // Bruno, 2026-11-14: "i need to test if it's possible to manipulate objects to get her to surf on them".
            stats.DebugSet(100f, 0f);
            Rideable ride = boxA.GetComponent<Rideable>();
            Assert.IsNotNull(ride, "every puzzle box is rideable");
            Interactor hand = lucy.GetComponent<Interactor>();
            Vector3 start = boxA.transform.position;
            tank.Teleport(new Vector3(start.x, 0f, start.z - 0.9f), 0f);
            yield return null;
            Assert.AreNotSame(ride, hand.FindFocus(), "no key climbs on (Bruno, 2026-11-16)");
            Assert.IsTrue(ride.ClimbOn(), "the test's step onto it");
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(ride.OnTop(lucy.transform), "she stands on the box");
            float mk = stats.Mk(PowerKind.Telekinesis);
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return WaitUntil(() => powers.Riding != null, 1f);
            Assert.AreSame(ride, powers.Riding, "the held key lifts the box under her feet");
            Assert.IsFalse(powers.Carrying, "a ride, no carry");
            Assert.AreEqual(PsychicPowers.LiftCost, mk - stats.Mk(PowerKind.Telekinesis), 0.5f, "a box costs a lift");
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return new WaitForSeconds(1f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            Vector3 moved = Vector3.ProjectOnPlane(boxA.transform.position - start, Vector3.up);
            Debug.Log($"[PhysicsTests] the surf: the box moved {moved.magnitude:0.00} m, her feet {lucy.transform.position.y:0.00} m, the box top {boxA.GetComponent<Collider>().bounds.max.y:0.00} m");
            Assert.Greater(moved.magnitude, 1.2f, "the walk keys move the box with her");
            Assert.Greater(Vector3.Dot(moved, Vector3.forward), 1.2f, "along her facing");
            Assert.IsTrue(ride.OnTop(lucy.transform), "she rides on it");
            pad.SetHeld(InputManager.GameAction.Defend, false);
            yield return WaitUntil(() => powers.Riding == null, 1f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(powers.Riding, "the release sets it down");
            Assert.AreEqual(start.y, boxA.transform.position.y, 0.06f, "on the floor");
            Assert.IsFalse(boxA.GetComponent<Rigidbody>().isKinematic, "a box again: it falls and rests");
            Assert.IsTrue(ride.OnTop(lucy.transform), "she still stands on it");
            pad.SetHeld(InputManager.GameAction.Forward, true); // she walks off it
            yield return new WaitForSeconds(1.0f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return new WaitForSeconds(0.3f);
            Assert.Less(lucy.transform.position.y, 0.2f, "she stands on the floor");
            Assert.IsFalse(tank.MovementLocked);
        }

        [UnityTest]
        public IEnumerator AThrow_FromTheCarry_CostsByItsCharge_AndWithNoMkTheBoxStaysHeld()
        {
            stats.DebugSet(100f, 0f);
            yield return Lift(boxA);
            stats.DebugSetMk(PowerKind.Telekinesis, 5f);
            Assert.IsFalse(powers.TryLaunch(0.5f), "no MK");
            Assert.AreEqual("no_nalcon", powers.LastResult);
            Assert.IsTrue(powers.Carrying, "she still holds it");
            stats.DebugSet(100f, 0f);
            Assert.IsTrue(powers.TryLaunch(0.5f));
            Assert.AreEqual(100f - powers.Selected.nalconCost * 0.5f, stats.Nalcon, 0.01f, "half a charge");
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(boxA == null, "a thrown prop breaks");
            Assert.IsFalse(tank.MovementLocked, "her feet are free");
        }

        [UnityTest]
        public IEnumerator SwitchingThePower_DropsTheBox()
        {
            yield return Lift(boxA);
            powers.Select(PowerKind.Blast);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(powers.Carrying);
            Assert.IsNotNull(boxA);
            Assert.IsFalse(tank.MovementLocked);
        }

        /// <summary>The lift by a press: she locks the box and it rises at once. Her feet stay free, and she holds it with no key down.</summary>
        private IEnumerator PressLift(GameObject box)
        {
            Face(box);
            yield return null;
            lucy.GetComponent<LockOnController>().SetTarget(box.GetComponent<LockOnTargetable>());
            pad.Tap(InputManager.GameAction.Charge);
            yield return new WaitForSeconds(powers.Selected.liftSeconds + 0.1f);
            Assert.AreEqual(box, powers.HeldLift != null ? powers.HeldLift.gameObject : null, "she holds " + box.name);
        }

        [UnityTest]
        public IEnumerator TheDefendPress_DropsALiftedBox_Whole_AndItStaysOnAnotherBox()
        {
            // Bruno, 2026-11-07: "right clicking should cancel the lift and drop the object gently on the ground".
            stats.DebugSet(100f, 0f);
            yield return PressLift(boxA);
            Vector3 onto = boxB.transform.position;
            yield return Steer(boxA, onto, 3f);
            float mk = stats.Mk(PowerKind.Telekinesis);

            pad.Tap(InputManager.GameAction.Defend);
            yield return null;
            yield return null;
            Assert.IsNull(powers.HeldLift, "the press lets it go");
            float fastest = 0f;
            Rigidbody body = boxA.GetComponent<Rigidbody>();
            float t0 = Time.time;
            while (Time.time - t0 < 1.5f)
            {
                fastest = Mathf.Max(fastest, body.linearVelocity.magnitude);
                yield return null;
            }
            float edge = boxB.GetComponent<Collider>().bounds.size.y;
            Debug.Log($"[PhysicsTests] the drop: fastest {fastest:0.00} m/s; A at {boxA.transform.position}, B at {boxB.transform.position}");
            Assert.IsTrue(boxA != null, "a drop does not break it");
            Assert.AreEqual(boxB.transform.position.y + edge, boxA.transform.position.y, 0.1f, "it rests on the other box");
            Assert.Less(Vector3.Distance(onto, boxB.transform.position), 0.1f, "the other box stays where it was");
            Assert.AreEqual(mk, stats.Mk(PowerKind.Telekinesis), 0.01f, "a drop costs no MK");
        }

        [UnityTest]
        public IEnumerator TheDefendPress_FromTheTopHeight_KeepsTheStack()
        {
            stats.DebugSet(100f, 0f);
            yield return PressLift(boxA);
            Vector3 onto = boxB.transform.position;
            yield return Steer(boxA, onto, 3f);
            yield return Raise(1.5f);
            yield return new WaitForSeconds(0.5f);
            yield return Steer(boxA, onto, 1f);
            float height = boxA.transform.position.y;
            Assert.Greater(height, TelekinesisLift.MaxHeight - 0.2f, "the wheel took it to the top");

            pad.Tap(InputManager.GameAction.Defend);
            yield return new WaitForSeconds(2f);
            float edge = boxB.GetComponent<Collider>().bounds.size.y;
            Debug.Log($"[PhysicsTests] from {height:0.00} m: A at {boxA.transform.position}, B at {boxB.transform.position}");
            Assert.IsTrue(boxA != null, "a drop does not break it");
            Assert.AreEqual(boxB.transform.position.y + edge, boxA.transform.position.y, 0.1f, "it rests on the other box");
            Assert.Less(Vector3.Distance(onto, boxB.transform.position), 0.1f, "the other box stays where it was");
        }

        [UnityTest]
        public IEnumerator TheDefendPress_DuringACharge_OnlyCancels_AndTheKeyHeldLiftsNothingNew()
        {
            stats.DebugSet(100f, 0f);
            yield return PressLift(boxA);
            pad.SetHeld(InputManager.GameAction.Charge, true);
            yield return WaitUntil(() => powers.Charge > 0.1f, 2f);
            pad.Tap(InputManager.GameAction.Defend);
            yield return null;
            yield return null;
            pad.SetHeld(InputManager.GameAction.Charge, false);
            yield return null;
            Assert.AreEqual("cancel", powers.LastResult, "the press ends the charge");
            Assert.IsNotNull(powers.HeldLift, "and she still holds it");

            // The next press drops it. The key stays down: it starts no carry and no shield until it rises.
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return new WaitForSeconds(PsychicPowers.ShieldHoldDelay + 0.3f);
            Assert.IsNull(powers.HeldLift, "the press lets it go");
            Assert.IsFalse(powers.Carrying, "the same key lifts nothing new");
            Assert.AreEqual(0f, powers.ShieldCharge, 0.001f, "and fills no circle");
            pad.SetHeld(InputManager.GameAction.Defend, false);
        }

        [UnityTest]
        public IEnumerator TheDefendKeyHeld_FacingABox_RaisesTheSlab_AndTheCarryKeyCarriesTheBox()
        {
            // 2026-12-04, Bruno: "split the inputs". Before, the held defend key carried the box in front of her, and only with no box
            // there did it make the floor shield. Now the held defend key always makes the slab, and the carry key always carries.
            stats.DebugSet(100f, 0f);
            Face(boxA);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Defend, true);
            yield return WaitUntil(() => FloorShield.Current != null, 3f);
            pad.SetHeld(InputManager.GameAction.Defend, false);
            Assert.IsFalse(powers.Carrying, "the defend key carries nothing");
            Assert.IsNull(powers.HeldLift, "the box stays down");
            Assert.IsNotNull(FloorShield.Current, "the held defend key raises the slab, with a box in front of her");
            FloorShield.Current.Shatter();
            yield return null;

            yield return Lift(boxA); // the carry key
            Assert.AreEqual(0f, powers.ShieldCharge, 0.001f, "the carry key fills no circle");
            pad.Tap(InputManager.GameAction.Carry);
            yield return WaitUntil(() => !powers.Carrying, 2f);
            Assert.IsFalse(powers.Carrying, "the next press drops it");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
