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
    /// What a death does to the others, in the AI test room (design §11.4 and §11.5; Bruno 2026-10-24: CPR and the
    /// drag of a body): the witnesses' shock, the fear by rank (a guard retreats and cowers, a soldier never runs),
    /// and a colleague who drags the body and does CPR while she hides. Lucy takes no damage.
    /// Batch: tools/unity.sh test playmode EnemyMoraleTests.
    /// </summary>
    public class EnemyMoraleTests
    {
        private GameObject lucy;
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
            soldiers = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).OrderBy(s => s.name).ToArray();
            DebugTools.RunTelemetry.OnEvent -= LogEvent;
            DebugTools.RunTelemetry.OnEvent += LogEvent;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DebugTools.RunTelemetry.OnEvent -= LogEvent;
            yield return null;
        }

        private static void LogEvent(string name, string detail)
        {
            if (name.StartsWith("care") || name.StartsWith("soldier_shock") || name.StartsWith("soldier_retreat") || name.StartsWith("soldier_cower") || name.StartsWith("enemy_witness") || name.StartsWith("enemy_death"))
                Debug.Log($"[EnemyMoraleTests] event {name} {detail}");
        }

        [UnityTest]
        public IEnumerator GruesomeDeath_TheWitnessesSeeIt_AndAreShocked()
        {
            yield return WaitUntil(() => soldiers.All(s => s.Alerted), 8f);
            SoldierBrain victim = Find("Soldier_A");
            Kill(victim, DamageType.ShortShock);
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(victim.GetComponent<EnemyMorale>().DiedGruesome, "a death by the short is gruesome");
            var living = soldiers.Where(s => s != victim).ToArray();
            int witnesses = living.Count(s => s.GetComponent<EnemyMorale>().Witnessed > 0);
            Debug.Log("[EnemyMoraleTests] witnesses: " + string.Join(" ", living.Select(s => $"{s.name}:seen={s.GetComponent<EnemyMorale>().Witnessed}/fear={s.GetComponent<EnemyMorale>().Fear}/shocks={s.ShockCount}/phase={s.Current}")));
            Assert.GreaterOrEqual(witnesses, 1, "a colleague saw the death");
            foreach (SoldierBrain s in living.Where(s => s.GetComponent<EnemyMorale>().Witnessed > 0 && !s.Retreating))
            {
                Assert.GreaterOrEqual(s.ShockCount, 1, s.name + " is shocked");
                Assert.IsFalse(s.Gun.HoldsSlot, s.name + " lost its aim");
                Assert.IsTrue(s.Current == SoldierBrain.Phase.Hold, s.name + " stands still in the shock");
            }
            Assert.Greater(Bark.Count, 0, "a bark over a head");
        }

        [UnityTest]
        public IEnumerator Fear_TheGuardRetreatsAndCowers_TheSoldierNeverRuns()
        {
            yield return WaitUntil(() => soldiers.All(s => s.Alerted), 8f);
            SoldierBrain guard = Find("Guard_B");
            SoldierBrain soldier = Find("Gasser_D");
            SoldierBrain armour = Find("Armour_C");
            EnemyMorale corpseA = Find("Soldier_A").GetComponent<EnemyMorale>();
            Assert.AreEqual(EnemyMorale.Rank.Guard, guard.GetComponent<EnemyMorale>().RankOf);
            Assert.AreEqual(EnemyMorale.Rank.Soldier, soldier.GetComponent<EnemyMorale>().RankOf);
            Assert.AreEqual(EnemyMorale.Rank.Heavy, armour.GetComponent<EnemyMorale>().RankOf);

            // A gruesome death (+2) and a plain one (+1): the guard's limit is 3.
            guard.GetComponent<EnemyMorale>().See(corpseA, gruesome: true);
            Assert.IsFalse(guard.Retreating, "fear 2: shocked, not yet running");
            guard.GetComponent<EnemyMorale>().See(corpseA, gruesome: false);
            Assert.IsTrue(guard.Retreating, "fear 3: the guard runs");
            for (int i = 0; i < 6; i++)
            {
                soldier.GetComponent<EnemyMorale>().See(corpseA, gruesome: true);
                armour.GetComponent<EnemyMorale>().See(corpseA, gruesome: true);
            }
            Assert.IsFalse(soldier.Retreating, "a soldier never runs");
            Assert.IsFalse(armour.Retreating, "the power armour never runs");

            Vector3 start = guard.transform.position;
            float startGap = Flat(start, lucy.transform.position);
            int attacks = guard.Gun.ShotsFired;
            yield return WaitUntil(() => guard.Current == SoldierBrain.Phase.Cower, 10f);
            Debug.Log($"[EnemyMoraleTests] guard {start} -> {guard.transform.position}, gap {startGap:0.0} -> {Flat(guard.transform.position, lucy.transform.position):0.0} m, phase {guard.Current}");
            Assert.AreEqual(SoldierBrain.Phase.Cower, guard.Current, "it reached its spot and cowers");
            Assert.Greater(Flat(guard.transform.position, lucy.transform.position), startGap, "it ran away from her");
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(attacks, guard.Gun.ShotsFired, "a cowering guard does not attack");
            Assert.AreEqual(SoldierBrain.Phase.Cower, guard.Current, "it stays down");
        }

        /// <summary>
        /// Bruno's report (2026-10-24): "the guard runs away but doesn't actually leave the place; he tries to
        /// retreat but runs in place". The fear reaches its limit while the guard aims.
        /// </summary>
        [UnityTest]
        public IEnumerator Fear_TheGuardRetreatsDuringHisAim_AndLeavesHisPlace()
        {
            yield return WaitUntil(() => soldiers.All(s => s.Alerted), 8f);
            SoldierBrain guard = Find("Guard_B");
            EnemyMorale corpseA = Find("Soldier_A").GetComponent<EnemyMorale>();
            yield return WaitUntil(() => guard.Gun.HoldsSlot && guard.Gun.Current == DummyShooter.State.Telegraph, 20f);
            Assert.IsTrue(guard.Gun.HoldsSlot, "the guard aims");
            yield return new WaitForSeconds(0.1f);
            guard.GetComponent<EnemyMorale>().See(corpseA, gruesome: true);
            guard.GetComponent<EnemyMorale>().See(corpseA, gruesome: false);
            Assert.IsTrue(guard.Retreating, "fear 3: the guard runs");
            Vector3 start = guard.transform.position;
            yield return new WaitForSeconds(2.5f);
            float moved = Flat(start, guard.transform.position);
            Debug.Log($"[EnemyMoraleTests] retreat during the aim: moved {moved:0.00} m in 2.5 s, phase {guard.Current}, kinematic {guard.GetComponent<Rigidbody>().isKinematic}");
            Assert.Greater(moved, 2f, "he left his place");
        }

        [UnityTest]
        public IEnumerator Care_ACollegueDragsTheBodyAway_ThenDoesCpr_AndStopsWhenHeSeesHer()
        {
            yield return WaitUntil(() => soldiers.All(s => s.Alerted), 8f);
            SoldierBrain victim = Find("Soldier_A");
            SoldierBrain medic = Find("Gasser_D");
            Kill(victim, DamageType.PsychicBlast);
            yield return new WaitForSeconds(2.2f); // the corpse lies down
            Vector3 home = lucy.transform.position;
            Hide();
            yield return new WaitForSeconds(0.2f);
            // The rule may already have sent a colleague (one without a line to her for 3 s). Follow that one, or
            // send the medic.
            CorpseCare care = UnityEngine.Object.FindObjectsByType<CorpseCare>(FindObjectsSortMode.None).FirstOrDefault(c => c.Patient == victim.transform);
            if (care == null)
            {
                yield return WaitUntil(() => medic.CanCare, 3f);
                care = medic.GetComponent<CorpseCare>();
                Assert.IsTrue(care.Begin(victim.transform), "the medic takes the body");
            }
            medic = care.GetComponent<SoldierBrain>();
            Debug.Log($"[EnemyMoraleTests] carer {medic.name}");
            Assert.AreSame(victim.transform, care.Patient, "his patient");
            Vector3 bodyStart = victim.transform.position;
            yield return WaitUntil(() => care.Current == CorpseCare.Step.Cpr || !care.Active, 20f);
            Debug.Log($"[EnemyMoraleTests] care: step {care.Current}, dragged {care.Dragged:0.0} m, body {bodyStart} -> {victim.transform.position}");
            Assert.AreEqual(CorpseCare.Step.Cpr, care.Current, "he dragged the body, then started CPR");
            Assert.Greater(care.Dragged, 1.5f, "the body moved with him");
            Assert.Greater(Flat(victim.transform.position, bodyStart), 1.5f, "the body is in a new place");
            int pumps = care.Compressions;
            yield return new WaitForSeconds(2f);
            Assert.GreaterOrEqual(care.Compressions - pumps, 3, "the chest compressions go on (110 a minute)");
            Assert.IsFalse(medic.Gun.HoldsSlot, "no aim during the care");
            // Bruno, 2026-10-24: the gun floated in the air during the CPR. It hangs on his back now.
            EnemyGun gun = medic.GetComponent<EnemyGun>();
            Animator body = medic.GetComponent<Animator>();
            Transform chest = body.GetBoneTransform(HumanBodyBones.UpperChest) ?? body.GetBoneTransform(HumanBodyBones.Chest);
            Transform rightHand = body.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 gunCentre = gun.Model.GetComponentInChildren<Renderer>().bounds.center;
            Vector3 torsoForward = Vector3.ProjectOnPlane(chest.position - body.GetBoneTransform(HumanBodyBones.Hips).position, Vector3.up).sqrMagnitude > 0.01f ? medic.transform.forward : medic.transform.forward;
            Debug.Log($"[EnemyMoraleTests] the gun in the CPR: {Vector3.Distance(gunCentre, rightHand.position):0.00} m from his hand, {Vector3.Dot(gunCentre - chest.position, torsoForward):0.00} m before his chest");
            Assert.Greater(Vector3.Distance(gun.Model.position, rightHand.position), 0.25f, "the gun is not in his hand during the CPR");
            Assert.Less(Vector3.Dot(gunCentre - chest.position, torsoForward), 0f, "it hangs on his back");
            // Bruno, 2026-11-02: the CPR kneels on both knees (the vendor kneel has one knee up, 0.41 m).
            yield return null; // the bones keep the last LateUpdate's pose until the animator runs again
            float floor = medic.transform.position.y;
            float leftKnee = body.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position.y - floor;
            float rightKnee = body.GetBoneTransform(HumanBodyBones.RightLowerLeg).position.y - floor;
            Debug.Log($"[EnemyMoraleTests] the knees in the CPR: L {leftKnee:0.00} m, R {rightKnee:0.00} m over the floor");
            Assert.Less(Mathf.Max(leftKnee, rightKnee), 0.2f, "both knees on the floor");

            // She comes back into view: he drops the body and fights.
            lucy.GetComponent<TankController>().Teleport(home, 0f);
            yield return WaitUntil(() => !care.Active, 2f);
            Assert.IsFalse(care.Active, "he saw her and stopped");
            Assert.AreNotEqual(SoldierBrain.Phase.Care, medic.Current, "back to the fight");
        }

        [UnityTest]
        public IEnumerator Care_StartsByItself_WhenSheHidesNearABody()
        {
            yield return WaitUntil(() => soldiers.All(s => s.Alerted), 8f);
            SoldierBrain victim = Find("Guard_B");
            Kill(victim, DamageType.PsychicBlast);
            yield return new WaitForSeconds(1.6f);
            Hide();
            yield return WaitUntil(() => soldiers.Any(s => s.GetComponent<CorpseCare>() != null && s.GetComponent<CorpseCare>().Active), 10f);
            SoldierBrain carer = soldiers.FirstOrDefault(s => s.GetComponent<CorpseCare>() != null && s.GetComponent<CorpseCare>().Active);
            Debug.Log($"[EnemyMoraleTests] carer: {(carer != null ? carer.name : "none")}");
            Assert.IsNotNull(carer, "a colleague came to tend the body while she hid");
            Assert.AreSame(victim.transform, carer.GetComponent<CorpseCare>().Patient);
            Assert.AreNotEqual("Armour_C", carer.name, "the power armour does not tend bodies");
        }

        /// <summary>
        /// Round 553, Bruno: "cpr continues even after body moved". The body moves 1 m during the CPR: the compressions stop at
        /// once, he walks to its new side and starts the CPR again there.
        /// </summary>
        [UnityTest]
        public IEnumerator Care_TheBodyMoves1mDuringTheCpr_TheCompressionsStop_HeFollowsIt()
        {
            yield return ToCpr();
            CorpseCare care = cprCare;
            Transform body = care.Patient;
            Transform chest = body.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Chest) ?? body.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Spine);
            yield return WaitUntil(() => care.CprAnchored || !care.Active, CorpseCare.SettleLimit + 1f);
            Assert.IsTrue(care.Active && care.CprAnchored, "the CPR keeps the point of the chest when the body settled");
            int pumps = care.Compressions;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(CorpseCare.Step.Cpr, care.Current, "the CPR goes on while the body lies still");
            Assert.GreaterOrEqual(care.Compressions - pumps, 1, "the compressions go on");
            // The body moves 1 m on the floor, away from him (a free floor point of the NavMesh).
            Vector3 away = Vector3.ProjectOnPlane(chest.position - care.transform.position, Vector3.up).normalized;
            Vector3 shift = Vector3.zero;
            for (int i = 0; i < 8 && shift == Vector3.zero; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 45f, 0f) * away;
                Vector3 to = body.position + d;
                if (UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit hit, 0.3f, UnityEngine.AI.NavMesh.AllAreas)
                    && !Physics.Linecast(chest.position, chest.position + d, 1, QueryTriggerInteraction.Ignore)) shift = d;
            }
            Assert.AreNotEqual(Vector3.zero, shift, "a free floor point 1 m from the body");
            Vector3 before = chest.position;
            body.position += shift;
            Physics.SyncTransforms();
            float t0 = Time.time;
            yield return WaitUntil(() => care.Current != CorpseCare.Step.Cpr, 2f);
            float stopped = Time.time - t0;
            int atStop = care.Compressions;
            Debug.Log($"[EnemyMoraleTests] the body moved {Flat(before, chest.position):0.00} m: the step {care.Current} after {stopped:0.00} s, follows {care.Follows}, compressions {atStop}");
            Assert.Less(stopped, 0.5f, "the compressions stop within 0.5 s");
            Assert.AreEqual(CorpseCare.Step.Follow, care.Current, "he goes after the body");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(atStop, care.Compressions, "no compressions while he walks");
            yield return WaitUntil(() => care.Current == CorpseCare.Step.Cpr || !care.Active, 7f);
            float gap = Flat(care.transform.position, chest.position);
            Debug.Log($"[EnemyMoraleTests] the CPR again: step {care.Current}, {gap:0.00} m from the chest, follows {care.Follows}, last stop '{care.LastStop}'");
            Assert.AreEqual(CorpseCare.Step.Cpr, care.Current, "the CPR starts again at the new place");
            Assert.AreEqual(1, care.Follows);
            Assert.Less(gap, CorpseCare.FollowKneel + 0.15f, "he kneels at the body's side");
            yield return WaitUntil(() => care.CprAnchored || !care.Active, CorpseCare.SettleLimit + 1f);
            Assert.Less(Flat(care.CprAnchor, chest.position), 0.1f, "the new point is where the body lies now");
            pumps = care.Compressions;
            yield return new WaitForSeconds(1.5f);
            Assert.GreaterOrEqual(care.Compressions - pumps, 2, "the compressions go on at the new place");
        }

        /// <summary>A body that goes far during the CPR (3.5 m, as if someone took it away): the care ends.</summary>
        [UnityTest]
        public IEnumerator Care_TheBodyGoesFar_TheCareEnds()
        {
            yield return ToCpr();
            CorpseCare care = cprCare;
            yield return WaitUntil(() => care.CprAnchored || !care.Active, CorpseCare.SettleLimit + 1f);
            Assert.IsTrue(care.Active && care.CprAnchored);
            Vector3 d = Vector3.ProjectOnPlane(care.Patient.position - care.transform.position, Vector3.up).normalized;
            care.Patient.position += d * 3.5f;
            Physics.SyncTransforms();
            float t0 = Time.time;
            yield return WaitUntil(() => !care.Active, 2f);
            Debug.Log($"[EnemyMoraleTests] the body went 3.5 m: active {care.Active} after {Time.time - t0:0.00} s, last stop '{care.LastStop}'");
            Assert.IsFalse(care.Active, "the care ends");
            StringAssert.Contains("went away", care.LastStop);
        }

        [UnityTest]
        public IEnumerator Care_TheBodyLiesStill_TheCprRunsItsFullTime()
        {
            yield return ToCpr();
            CorpseCare care = cprCare;
            float t0 = Time.time;
            int pumps = care.Compressions;
            yield return WaitUntil(() => !care.Active, 16f);
            float lasted = Time.time - t0;
            Debug.Log($"[EnemyMoraleTests] the still body: the CPR lasted {lasted:0.0} s, {care.Compressions - pumps} compressions, follows {care.Follows}, last stop '{care.LastStop}'");
            Assert.AreEqual("cpr over", care.LastStop, "the CPR ran to its end");
            Assert.AreEqual(0, care.Follows, "the settle of the drop did not stop it");
            Assert.Greater(lasted, 11.5f, "the full 12 s");
            Assert.GreaterOrEqual(care.Compressions - pumps, 18, "110 a minute for 12 s");
        }

        private CorpseCare cprCare;

        /// <summary>A colleague drags Soldier_A's body and starts the CPR while she hides (as the first care test).</summary>
        private IEnumerator ToCpr()
        {
            cprCare = null;
            yield return WaitUntil(() => soldiers.All(s => s.Alerted), 8f);
            SoldierBrain victim = Find("Soldier_A");
            SoldierBrain medic = Find("Gasser_D");
            Kill(victim, DamageType.PsychicBlast);
            yield return new WaitForSeconds(2.2f);
            Hide();
            yield return new WaitForSeconds(0.2f);
            CorpseCare care = UnityEngine.Object.FindObjectsByType<CorpseCare>(FindObjectsSortMode.None).FirstOrDefault(c => c.Patient == victim.transform);
            if (care == null)
            {
                yield return WaitUntil(() => medic.CanCare, 3f);
                care = medic.GetComponent<CorpseCare>();
                Assert.IsTrue(care.Begin(victim.transform), "the medic takes the body");
            }
            yield return WaitUntil(() => care.Current == CorpseCare.Step.Cpr || !care.Active, 20f);
            Assert.AreEqual(CorpseCare.Step.Cpr, care.Current, "he dragged the body, then started CPR");
            Transform chest = victim.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Chest) ?? victim.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Spine);
            Debug.Log($"[EnemyMoraleTests] carer {care.name} at the CPR, dragged {care.Dragged:0.0} m, {Flat(care.transform.position, chest.position):0.00} m from the chest");
            cprCare = care;
        }

        // ── Helpers ───────────────────────────────────────────────────

        /// <summary>A kill as the game does it: the damage, then the hit event with its cause.</summary>
        private static void Kill(SoldierBrain s, DamageType cause)
        {
            Health h = s.GetComponent<Health>();
            h.TakeDamage(h.MaxHealth * 10f);
            HitEventBus.Raise(new HitInfo { Victim = h.gameObject, HitTransform = s.transform, HitPoint = s.transform.position + Vector3.up, DamageAmount = h.MaxHealth * 10f, DamageType = cause, WasFatal = true });
        }

        /// <summary>She hides: out of every line of sight (under the floor; she takes no damage).</summary>
        private void Hide()
        {
            CharacterController cc = lucy.GetComponent<CharacterController>();
            cc.enabled = false;
            lucy.transform.position = new Vector3(0f, -30f, -5f);
            Physics.SyncTransforms();
            lucy.GetComponent<TankController>().enabled = false;
        }

        private SoldierBrain Find(string name)
        {
            SoldierBrain s = soldiers.FirstOrDefault(x => x.name == name);
            Assert.IsNotNull(s, name);
            return s;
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
