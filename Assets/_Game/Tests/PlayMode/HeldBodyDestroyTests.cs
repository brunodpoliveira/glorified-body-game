#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// A body that mk_orzabal holds in the air goes away while she holds it. On 2026-12-06 the storeshots bot destroyed a held
    /// soldier, and the end of play then turned one CPU core at 100 % until the batch timeout. The game destroys a held body only
    /// when the scene goes (a quit to the menu, a level change, the end of play). Each test holds a choking soldier in the AI test
    /// room and takes him away: a destroy in the air (her lift then works on the next soldier), a quit to the menu, and the end of
    /// play with him in the air. The end of play after each test is part of the check: a hang there stops the batch run.
    /// The result (2026-12-06, run 20261206-124648): 3 of 3 passed, and the run quit 60 s after its start. The lift is not the
    /// cause: a later bot run spun with the release before the destroy too. The spin comes in PlaythroughRunner.Done, which calls
    /// EditorApplication.Exit while the play mode still runs. Batch: tools/unity.sh test playmode HeldBodyDestroyTests.
    /// </summary>
    public class HeldBodyDestroyTests
    {
        private GameObject lucy;
        private PsychicPowers powers;
        private SoldierBrain[] soldiers;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("AiTest");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "AiTest" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            powers = lucy.GetComponent<PsychicPowers>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.RegenPaused = true;
            stats.DebugSet(45f, 0f);
            soldiers = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).OrderBy(s => s.name).ToArray();
        }

        [UnityTest]
        public IEnumerator HeldSoldier_DestroyedInTheAir_HerLiftWorksAgain()
        {
            SoldierBrain soldier = Hold("Soldier_A", out _);
            yield return new WaitForSeconds(1.0f);
            Assert.IsNotNull(powers.HeldLift, "she holds him");
            Assert.AreEqual(EnemyRagdoll.State.Held, soldier.GetComponent<EnemyRagdoll>().Current, "he is a held ragdoll");
            Debug.Log($"[HeldBodyDestroyTests] destroy: {soldier.name} at {soldier.transform.position.y:0.00} m, choking {soldier.GetComponent<EnemyRagdoll>().Choking}");
            UnityEngine.Object.Destroy(soldier.gameObject);
            yield return null;
            yield return new WaitForSeconds(1.0f);
            Assert.IsNull(powers.HeldLift, "nothing held after he goes");

            // Her lift works on the next soldier.
            Debug.Log("[HeldBodyDestroyTests] soldiers: " + string.Join(", ", soldiers.Where(s => s != null).Select(s =>
                $"{s.name} heavy={s.GetComponent<LockOnTargetable>()?.IsHeavy} dead={s.GetComponent<Health>()?.IsDead} active={s.gameObject.activeInHierarchy}")));
            SoldierBrain next = soldiers.FirstOrDefault(s => s != null && s.name != "Soldier_A" && s.gameObject.activeInHierarchy
                && s.GetComponent<LockOnTargetable>() != null && !s.GetComponent<LockOnTargetable>().IsHeavy
                && s.GetComponent<Health>() != null && !s.GetComponent<Health>().IsDead);
            Assert.IsNotNull(next, "a second soldier that is not heavy");
            powers.FireAt(powers.Selected, 1f, next.GetComponent<LockOnTargetable>(), 1f);
            Debug.Log($"[HeldBodyDestroyTests] destroy: the next lift on {next.name}: {powers.LastResult}");
            yield return new WaitForSeconds(1.0f);
            Assert.IsNotNull(powers.HeldLift, $"she lifts the next soldier ({next.name}, the result {powers.LastResult})");
            Assert.IsTrue(powers.HeldLift.Release(null), "she lets him go");
            yield return new WaitForSeconds(0.5f);
            Debug.Log("[HeldBodyDestroyTests] destroy: done, the end of play comes next");
        }

        [UnityTest]
        public IEnumerator HeldSoldier_QuitToTheMenu_TheMenuComes()
        {
            Hold("Soldier_A", out _);
            yield return new WaitForSeconds(1.0f);
            Assert.IsNotNull(powers.HeldLift, "she holds him");
            Debug.Log("[HeldBodyDestroyTests] menu: the quit to the menu with a held body");
            GameManager.Instance.LoadMainMenu();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance.IsInMenu, 10f);
            Assert.AreEqual("Main_Menu", SceneManager.GetActiveScene().name, "the menu came");
            yield return new WaitForSeconds(1.0f);
            Debug.Log("[HeldBodyDestroyTests] menu: done, the end of play comes next");
        }

        [UnityTest]
        public IEnumerator HeldSoldier_StillHeldAtTheEndOfPlay()
        {
            Hold("Soldier_A", out _);
            yield return new WaitForSeconds(1.0f);
            Assert.IsNotNull(powers.HeldLift, "she holds him");
            Debug.Log("[HeldBodyDestroyTests] held: the end of play comes next, with him in the air");
        }

        private SoldierBrain Hold(string name, out EnemyRagdoll ragdoll)
        {
            SoldierBrain soldier = soldiers.FirstOrDefault(s => s.name == name);
            Assert.IsNotNull(soldier, name);
            ragdoll = soldier.GetComponent<EnemyRagdoll>();
            powers.Select(PowerKind.Telekinesis);
            powers.FireAt(powers.Selected, 1f, soldier.GetComponent<LockOnTargetable>(), 1f);
            return soldier;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
