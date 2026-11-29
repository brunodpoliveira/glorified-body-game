#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Level;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Build order step 2 in the training room: tank controls, the dodge, the fixed cameras, the lock-on.
    /// The tests drive Lucy through the virtual pad (the input bot seam). Batch: tools/unity.sh test playmode.
    /// </summary>
    public class TankControlTests
    {
        private const string MainMenu = "Main_Menu";
        private const string Room = "TrainingRoom";

        /// <summary>Commits the pad before every player script reads it.</summary>
        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private GameObject player;
        private TankController tank;
        private LockOnController lockOn;
        private Health health;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(MainMenu);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MainMenu && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;

            foreach (DummyShooter shooter in UnityEngine.Object.FindObjectsByType<DummyShooter>(FindObjectsSortMode.None)) shooter.enabled = false;
            player = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(player, "player");
            tank = player.GetComponent<TankController>();
            lockOn = player.GetComponent<LockOnController>();
            health = player.GetComponentInChildren<Health>();
            Assert.IsNotNull(tank, "TankController");
            Assert.IsNotNull(lockOn, "LockOnController");
            Assert.IsNotNull(health, "Health");

            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            // The first frames after a scene load hitch (shader compiles, imports). Let the game clock settle,
            // then measure in scaled time: the controller integrates Time.deltaTime, not the wall clock.
            yield return Settle();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (pad != null)
            {
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
            }
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheMouse_TurnsHer_BySensitivity_AndTheOptionTurnsItOff()
        {
            // Bruno, 2026-11-03, on Mouse Sensitivity: "keep it and have it actually do something".
            SettingsManager settings = SettingsManager.Instance;
            bool ownTurn = settings.MouseTurn;
            float ownSens = settings.MouseSensitivity;
            try
            {
                settings.MouseTurn = true;
                settings.MouseSensitivity = 2f;
                yield return null;
                float yaw = player.transform.eulerAngles.y;
                pad.Look = new Vector2(5f, 0f);
                yield return null;
                yield return null;
                pad.Look = Vector2.zero;
                yield return null;
                float turned = Mathf.DeltaAngle(yaw, player.transform.eulerAngles.y);
                Assert.Greater(turned, 9f, "five mouse units at sensitivity 2: ten degrees a frame, to the right");
                pad.Look = new Vector2(-5f, 0f);
                yaw = player.transform.eulerAngles.y;
                yield return null;
                yield return null;
                pad.Look = Vector2.zero;
                yield return null;
                Assert.Less(Mathf.DeltaAngle(yaw, player.transform.eulerAngles.y), -9f, "and to the left");

                settings.MouseTurn = false;
                yaw = player.transform.eulerAngles.y;
                pad.Look = new Vector2(5f, 0f);
                yield return null;
                yield return null;
                pad.Look = Vector2.zero;
                Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, player.transform.eulerAngles.y), 0.01f, "Mouse Turn off: the keys alone");
            }
            finally
            {
                settings.MouseTurn = ownTurn;
                settings.MouseSensitivity = ownSens;
            }
        }

        [UnityTest]
        public IEnumerator Forward_MovesAlongTheFacing_NotTheCamera()
        {
            Vector3 start = player.transform.position;
            Vector3 forward = player.transform.forward;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return WaitReal(1f);
            pad.ReleaseAll();
            yield return null;
            Vector3 delta = player.transform.position - start;
            float along = Vector3.Dot(delta, forward);
            float across = Vector3.ProjectOnPlane(delta, forward).magnitude;
            Assert.GreaterOrEqual(along, 0.8f, "walks at least 0.8 m along the facing in 1 s");
            Assert.LessOrEqual(along, 2.2f, "walks no faster than the walk speed");
            Assert.Less(across, 0.15f, "no drift across the facing");
        }

        [UnityTest]
        public IEnumerator Back_MovesBackward_Slower()
        {
            Vector3 start = player.transform.position;
            Vector3 forward = player.transform.forward;
            pad.SetHeld(InputManager.GameAction.Back, true);
            yield return WaitReal(1f);
            pad.ReleaseAll();
            yield return null;
            float along = Vector3.Dot(player.transform.position - start, forward);
            Assert.Less(along, -0.5f, "moves backward");
            Assert.Greater(along, -1.5f, "slower than the forward walk");
        }

        [UnityTest]
        public IEnumerator TurnRight_ChangesYaw_AtTheTurnRate()
        {
            float yaw0 = tank.Yaw;
            pad.SetHeld(InputManager.GameAction.TurnRight, true);
            yield return WaitReal(0.5f);
            pad.ReleaseAll();
            yield return null;
            float turned = Mathf.DeltaAngle(yaw0, tank.Yaw);
            Assert.Greater(turned, 45f, "turns right (positive yaw)");
            Assert.Less(turned, 110f, "not faster than the turn rate");
        }

        [UnityTest]
        public IEnumerator Run_IsFasterThanWalk()
        {
            Vector3 start = player.transform.position;
            Vector3 forward = player.transform.forward;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            pad.SetHeld(InputManager.GameAction.Run, true);
            yield return WaitReal(0.6f);
            pad.ReleaseAll();
            yield return null;
            float ran = Vector3.Dot(player.transform.position - start, forward);
            Assert.Greater(ran, 0.6f * tank.WalkSpeed * 1.3f, $"run covers more than 1.3x the walk in 0.6 s ({ran:0.00} m)");
        }

        [UnityTest]
        public IEnumerator Wall_StopsTheWalk()
        {
            tank.Teleport(new Vector3(0f, 1f, 3.5f), 0f);
            yield return Settle();
            pad.SetHeld(InputManager.GameAction.Forward, true);
            pad.SetHeld(InputManager.GameAction.Run, true);
            yield return WaitReal(1.5f);
            pad.ReleaseAll();
            yield return null;
            Assert.Less(player.transform.position.z, 4.75f, "the north wall holds her inside the room");
            Assert.Greater(player.transform.position.z, 4.0f, "she walked up to the wall");
        }

        [UnityTest]
        public IEnumerator Dodge_DashesBack_GrantsInvulnerability_AndAPressInTheCooldownWaits()
        {
            Vector3 start = player.transform.position;
            Vector3 forward = player.transform.forward;
            pad.Tap(InputManager.GameAction.Dodge);
            yield return null;
            yield return null;
            Assert.IsTrue(tank.IsDodging, "dodging after the tap");
            Assert.IsTrue(health.IsInvulnerable, "invulnerable during the dodge");

            yield return WaitReal(0.6f);
            float along = Vector3.Dot(player.transform.position - start, forward);
            Assert.Less(along, -1f, "the default dodge is a step back");
            Assert.IsFalse(tank.IsDodging, "the dodge ended");
            Assert.IsFalse(health.IsInvulnerable, "the invulnerability ended");

            Vector3 again = player.transform.position;
            pad.Tap(InputManager.GameAction.Dodge);
            yield return null;
            yield return null;
            Assert.IsFalse(tank.IsDodging, "a press inside the cooldown does not dodge at once");
            Assert.IsTrue(tank.DodgePending, "the press waits for the cooldown (Bruno, 2026-10-21: the cooldown ate it before)");
            Assert.Less(Vector3.Distance(again, player.transform.position), 0.05f);
            yield return WaitUntil(() => tank.IsDodging, 0.5f);
            Assert.IsTrue(tank.IsDodging, "the kept press fires when the dodge is ready");
            Assert.AreEqual(TankController.DodgeDirection.Back, tank.LastDodge, "no key held: the step back");
        }

        /// <summary>
        /// Bruno (2026-10-21): "hard to trigger the dodge at the sides". Space one frame before the side key gave
        /// the step back, because the direction was read on the Space frame only.
        /// </summary>
        [UnityTest]
        public IEnumerator Dodge_SpaceOneFrameBeforeTheSideKey_DashesToTheSide()
        {
            Vector3 start = player.transform.position;
            Vector3 right = player.transform.right;
            pad.Tap(InputManager.GameAction.Dodge);
            yield return null;
            pad.SetHeld(InputManager.GameAction.TurnRight, true);
            yield return null;
            yield return null;
            Assert.IsTrue(tank.IsDodging, "dodging");
            Assert.AreEqual(TankController.DodgeDirection.Right, tank.LastDodge, "the side key one frame after Space aims the dash");
            pad.ReleaseAll();
            yield return WaitReal(0.5f);
            float across = Vector3.Dot(player.transform.position - start, right);
            Assert.Greater(across, 1.2f, $"she moved to her right (across={across:0.00})");
        }

        /// <summary>Walking with W held, Space plus D is a dodge to the right: the key pressed last wins, not W.</summary>
        [UnityTest]
        public IEnumerator Dodge_WhileWalking_TheDirectionKeyPressedLastWins()
        {
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return WaitReal(0.3f);
            pad.SetHeld(InputManager.GameAction.TurnRight, true);
            pad.Tap(InputManager.GameAction.Dodge);
            yield return null;
            yield return null;
            Assert.IsTrue(tank.IsDodging, "dodging");
            Assert.AreEqual(TankController.DodgeDirection.Right, tank.LastDodge, "D pressed after W: a dodge to the right, not forward");
            pad.ReleaseAll();
        }

        /// <summary>Two taps 0.35 s apart are a double tap. The window was 0.3 s, and a slow hand missed it.</summary>
        [UnityTest]
        public IEnumerator DoubleTap_AtAThirdOfASecond_Dodges()
        {
            Assert.GreaterOrEqual(tank.DoubleTapWindow, 0.4f, "the scene carries the 0.4 s window (the builder sets it)");
            pad.Tap(InputManager.GameAction.TurnLeft);
            yield return WaitReal(0.35f);
            pad.Tap(InputManager.GameAction.TurnLeft);
            yield return null;
            yield return null;
            Assert.IsTrue(tank.IsDodging, "two taps 0.35 s apart dodge");
            Assert.AreEqual(TankController.DodgeDirection.Left, tank.LastDodge, "to the left");
        }

        [UnityTest]
        public IEnumerator Dodge_WithAHeldDirection_DashesThatWay()
        {
            Vector3 start = player.transform.position;
            Vector3 right = player.transform.right;
            pad.SetHeld(InputManager.GameAction.TurnRight, true);
            yield return null;
            pad.Tap(InputManager.GameAction.Dodge);
            yield return null;
            yield return null;
            pad.ReleaseAll();
            Assert.IsTrue(tank.IsDodging, "dodging");
            Assert.AreEqual(TankController.DodgeDirection.Right, tank.LastDodge, "Space plus TurnRight dashes right");
            yield return WaitReal(0.5f);
            float across = Vector3.Dot(player.transform.position - start, right);
            Assert.Greater(across, 1.5f, "she moved to her right");
        }

        [UnityTest]
        public IEnumerator DoubleTap_Forward_Dodges_Forward()
        {
            Vector3 start = player.transform.position;
            Vector3 forward = player.transform.forward;
            pad.Tap(InputManager.GameAction.Forward);
            yield return null;
            yield return null;
            yield return null;
            pad.Tap(InputManager.GameAction.Forward);
            yield return null;
            yield return null;
            Assert.IsTrue(tank.IsDodging, "a double tap dodges");
            Assert.AreEqual(TankController.DodgeDirection.Forward, tank.LastDodge, "forward, the tapped direction");
            yield return WaitReal(0.5f);
            float along = Vector3.Dot(player.transform.position - start, forward);
            Assert.Greater(along, 1.5f, "she dashed ahead");
        }

        [UnityTest]
        public IEnumerator SingleTap_DoesNotDodge()
        {
            pad.Tap(InputManager.GameAction.TurnLeft);
            yield return null;
            yield return null;
            Assert.IsFalse(tank.IsDodging, "one tap is a turn, not a dodge");
        }

        [UnityTest]
        public IEnumerator CameraZone_CutsToTheZoneCamera_AndBack()
        {
            FixedCameraDirector director = FixedCameraDirector.Instance;
            Assert.IsNotNull(director, "FixedCameraDirector");
            Assert.AreEqual("Cam_Wide", director.CurrentName, "the wide camera at the start");

            tank.Teleport(new Vector3(3f, 1f, 3f), 180f);
            yield return WaitUntil(() => director.CurrentName == "Cam_NorthEast", 1.5f);
            Assert.AreEqual("Cam_NorthEast", director.CurrentName, "the north-east zone cuts to its camera");
            Assert.Less(Vector3.Distance(Camera.main.transform.position, director.Current.transform.position), 0.01f, "Camera.main took the pose");

            // Round 399 (Bruno: "on G16 sometimes the camera cuts back to h1"): with no zone under her, the camera of the moment stays.
            // The default camera only starts a scene.
            tank.Teleport(new Vector3(0f, 1f, 0f), 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, director.ActiveZones.Count, "no zone at the middle of the room");
            Assert.AreEqual("Cam_NorthEast", director.CurrentName, "out of the zone, onto no zone: the camera of the moment stays (round 399)");
        }

        [UnityTest]
        public IEnumerator LockOn_TakesTheNearest_SwitchesOnTab_DropsOnDeath()
        {
            yield return WaitUntil(() => lockOn.HasTarget, 1.5f);
            Assert.IsTrue(lockOn.HasTarget, "auto-lock found a target");
            Assert.AreEqual("Dummy_A", lockOn.TargetName, "the nearest dummy first");

            pad.Tap(InputManager.GameAction.SwitchTarget);
            yield return null;
            yield return null;
            Assert.AreEqual("Dummy_B", lockOn.TargetName, "Tab switches to the other dummy");

            Health dummyHealth = lockOn.CurrentTarget.GetComponent<Health>();
            dummyHealth.TakeDamage(9999f);
            yield return WaitUntil(() => lockOn.TargetName == "Dummy_A", 1.5f);
            Assert.AreEqual("Dummy_A", lockOn.TargetName, "a dead target drops and the next nearest locks");
        }

        [UnityTest]
        public IEnumerator LockNearest_JumpsBackToTheNearest_TheMarkerDrawsOverEverything()
        {
            // Bruno, 2026-11-16: "it needs an option to lock onto the nearest target"; "the indicator is hidden behind walls".
            yield return WaitUntil(() => lockOn.HasTarget, 1.5f);
            Assert.AreEqual("Dummy_A", lockOn.TargetName, "the nearest dummy first");
            pad.Tap(InputManager.GameAction.SwitchTarget);
            yield return null;
            yield return null;
            Assert.AreEqual("Dummy_B", lockOn.TargetName);
            pad.Tap(InputManager.GameAction.LockNearest);
            yield return null;
            yield return null;
            Assert.AreEqual("Dummy_A", lockOn.TargetName, "the wheel click goes back to the nearest");
            GameObject marker = GameObject.Find("LockMarker");
            Assert.IsNotNull(marker, "the marker shows");
            Assert.AreEqual("GB/OnTop", marker.GetComponent<Renderer>().sharedMaterial.shader.name, "no wall hides it");
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/GB_Silhouette"), "the silhouette shader is in a build");
            Assert.AreSame(lockOn.CurrentTarget, lockOn.SilhouetteOn, "the silhouette follows the lock");
        }

        [UnityTest]
        public IEnumerator Charge_StopsTheWalk_AndFacesTheTarget()
        {
            yield return WaitUntil(() => lockOn.HasTarget, 1.5f);
            Vector3 start = player.transform.position;
            pad.SetHeld(InputManager.GameAction.Charge, true);
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return WaitReal(0.6f);
            Assert.IsTrue(lockOn.IsCharging, "charging while the button is held");
            Assert.Less(Vector3.Distance(start, player.transform.position), 0.05f, "she stands still while she charges");
            Vector3 to = lockOn.CurrentTarget.GetLockPoint() - player.transform.position;
            to.y = 0f;
            Assert.Less(Vector3.Angle(player.transform.forward, to), 8f, "she faces the target");

            pad.ReleaseAll();
            yield return null;
            yield return null;
            Assert.IsFalse(lockOn.IsCharging, "the charge ends on release");
            Assert.IsFalse(tank.MovementLocked, "movement is free again");
        }

        /// <summary>
        /// Bruno (2026-10-21) walked into the step 1 kill volume, a dark box at (4, 1, 0), and died at once. The
        /// room has no kill volume now (the bot and the tests kill through Health), and a walk through that spot
        /// along the east wall leaves her alive and at full HP.
        /// </summary>
        [UnityTest]
        public IEnumerator TheRoom_HasNoKillVolume_SheWalksTheEastWallAndLives()
        {
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<PlayerDeathTestVolume>(FindObjectsSortMode.None).Length, "no PlayerDeathTestVolume in the room");
            Assert.IsNull(GameObject.Find("KillVolume"), "no KillVolume object");
            float hpBefore = health.CurrentHealth;
            tank.Teleport(new Vector3(2.5f, 1f, 0f), 90f); // facing east, the box stood from x 3.5 to 4.5
            yield return Settle();
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return WaitReal(2f);
            pad.ReleaseAll();
            yield return null;
            Assert.IsFalse(health.IsDead, "alive after the walk along the east wall");
            Assert.AreEqual(hpBefore, health.CurrentHealth, 0.01f, "no damage on the walk");
            Assert.Greater(player.transform.position.x, 3.6f, $"she walked through where the box stood (x={player.transform.position.x:0.00})");
            Assert.IsTrue(GameManager.Instance.IsPlaying, "state " + GameManager.Instance.CurrentState);
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>Game-clock wait: the distance a controller covers follows this clock, not the wall clock.</summary>
        private static IEnumerator WaitReal(float seconds)
        {
            yield return new WaitForSeconds(seconds);
        }

        private static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSeconds(0.2f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds)
            {
                yield return null;
            }
        }
    }
}
#endif
