#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The look of an enemy bullet (Bruno, 2026-12-06, on the store shots: the tracers "look bad", the bullets must read as fire). A hot
    /// core stretched along the flight, over the bloom threshold, and an additive streak: near white at the bullet, red at the tail,
    /// fading out. Batch: tools/unity.sh test playmode ShotLookTests.
    /// </summary>
    public class ShotLookTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 60f);
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTest]
        public IEnumerator TheBullet_ReadsAsFire_AHotCoreAndAnAdditiveStreakThatFades()
        {
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Vector3 origin = lucy.transform.position - lucy.transform.forward * 3f + Vector3.up * 2.2f;
            EnemyProjectile bullet = EnemyProjectile.Launch(origin, -lucy.transform.forward + Vector3.up * 0.2f, 12f, 0f, null, "test");
            yield return null;
            yield return null;

            TrailRenderer trail = bullet.GetComponent<TrailRenderer>();
            Assert.IsNotNull(trail, "the bullet has its streak");
            Material streak = trail.sharedMaterial;
            Assert.IsNotNull(ShotMaterials.Streak(), "the streak material (a copy of the fx glow)");
            Assert.AreSame(ShotMaterials.Streak(), streak, "the streak uses the additive material");
            StringAssert.Contains("Particles", streak.shader.name, "a URP particle shader");
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, streak.GetFloat("_DstBlend"), "additive: it adds light, it hides nothing");

            Gradient heat = trail.colorGradient;
            Color head = heat.Evaluate(0f), tail = heat.Evaluate(1f);
            Debug.Log($"[ShotLookTests] the streak: head {head}, middle {heat.Evaluate(0.3f)}, tail {tail}");
            Assert.AreEqual(1f, head.a, 0.01f, "full at the bullet");
            Assert.AreEqual(0f, tail.a, 0.01f, "it fades out at the tail");
            Assert.Greater(head.g, tail.g + 0.3f, "white-hot at the bullet, red at the tail");
            Assert.Greater(head.b, 0.5f, "the head is near white");

            Vector3 size = bullet.transform.localScale;
            Assert.Greater(size.z, size.x * 3f, "the core is a slug along the flight, not a ball");
            Renderer core = bullet.GetComponent<MeshRenderer>();
            Assert.Greater(core.sharedMaterial.color.maxColorComponent, 1f, "the core is over the bloom threshold");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
