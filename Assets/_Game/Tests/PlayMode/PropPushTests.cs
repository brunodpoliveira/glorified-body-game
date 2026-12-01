#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Lucy pushes the props she walks into (PropPush, round 563). In the training room she walks 2.5 s at a light box 1.2 m in front
    /// of her: it moves along her walk. A kinematic box in the same place does not move (the negative check).
    /// Batch: tools/unity.sh test playmode PropPushTests.
    /// </summary>
    public class PropPushTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 30f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HoldSoftlockTests.Pad.Stop();
            yield return null;
        }

        [UnityTest]
        public IEnumerator SheWalksIntoALightBox_ItMoves_AKinematicBoxStays()
        {
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(lucy, "Lucy");
            Assert.IsTrue(lucy.TryGetComponent(out PropPush _), "TankController adds PropPush");
            TankController tank = lucy.GetComponent<TankController>();

            foreach (bool kinematic in new[] { false, true })
            {
                Vector3 start = lucy.transform.position;
                Vector3 forward = Vector3.ProjectOnPlane(lucy.transform.forward, Vector3.up).normalized;
                tank.Teleport(start, Quaternion.LookRotation(forward).eulerAngles.y);
                yield return null;
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = kinematic ? "PushTest_Kinematic" : "PushTest_Light";
                box.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
                box.transform.position = start + forward * 1.2f + Vector3.up * 0.26f;
                Rigidbody body = box.AddComponent<Rigidbody>();
                body.mass = 5f;
                body.isKinematic = kinematic;
                yield return new WaitForFixedUpdate();
                Vector3 boxStart = box.transform.position;
                int pushesBefore = PropPush.Pushes;

                HoldSoftlockTests.Pad.Start();
                HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, true);
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 2.5f) yield return null;
                HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, false);
                yield return new WaitForSeconds(0.5f);

                float moved = Vector3.Dot(box.transform.position - boxStart, forward);
                Debug.Log($"[PropPushTests] {(kinematic ? "kinematic" : "light")} box: moved {moved:0.00} m along her walk, pushes {PropPush.Pushes - pushesBefore}, she walked {Vector3.Distance(start, lucy.transform.position):0.00} m");
                if (kinematic) Assert.Less(moved, 0.02f, "a kinematic box does not move");
                else
                {
                    Assert.Greater(PropPush.Pushes - pushesBefore, 0, "her contact pushed the box");
                    Assert.Greater(moved, 0.3f, "the light box moves along her walk");
                }
                UnityEngine.Object.Destroy(box);
                HoldSoftlockTests.Pad.Stop();
                tank.Teleport(start, Quaternion.LookRotation(forward).eulerAngles.y);
                yield return new WaitForSeconds(0.3f);
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
