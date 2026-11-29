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
using GlorifiedBody.Characters;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Spectacle;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The three men in black (T68; DEMO_PLAN §14; rounds 405, 431, 443, 445, 455) in AGENT TEST (AgentTestSetup.BuildAgentTest).
    /// The import (paint, props, lenses, coat colour), the coat as a cloth, the draw from the box of roses before any attack, and the
    /// one power of each: faster and stronger than hers, a wider wave. For the power tests one agent stands with his brain off and
    /// his body held (as LaserTests); the other two are out of the room. Each test prints its numbers ([AgentTests]).
    /// Batch: tools/unity.sh test playmode AgentTests
    /// </summary>
    public class AgentTests
    {
        /// <summary>The agents of AgentTestSetup.Agents (west to east).</summary>
        private static readonly string[] Names = { "Agent_Warspite", "Agent_Erebus", "Agent_Orzabal" };
        private GameObject lucy;
        private Health her;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_agent_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("AgentTest");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "AgentTest" && GameManager.Instance.IsPlaying, 20f);
            yield return new WaitForSeconds(0.3f);
            DifficultyManager.Instance?.SetPreset(150);
            lucy = GameObject.FindGameObjectWithTag("Player");
            her = lucy.GetComponentInChildren<Health>();
            her.SetInvulnerable(false);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SaveSystem.Folder = null;
            DifficultyManager.Instance?.SetPreset(DifficultyManager.DefaultPreset);
            yield return null;
        }

        private static GameObject Agent(string name)
        {
            GameObject a = GameObject.Find(name);
            Assert.IsNotNull(a, $"{name} (AgentTestSetup, InvectorEnemyFactory agent kinds)");
            return a;
        }

        /// <summary>One agent alone on his spot, brain off, the gun on her, drawn at once; the other two out.</summary>
        private GameObject Alone(string name)
        {
            foreach (var a in Names)
                if (a != name) { GameObject o = GameObject.Find(a); if (o != null) o.SetActive(false); }
            GameObject agent = Agent(name);
            SoldierBrain brain = agent.GetComponent<SoldierBrain>();
            brain.enabled = false;
            brain.Body?.Suspend(true);
            NavMeshAgent nav = agent.GetComponent<NavMeshAgent>();
            if (nav != null && nav.isOnNavMesh) nav.isStopped = true;
            DummyShooter gun = agent.GetComponent<DummyShooter>();
            gun.RequireLineOfSight = false;
            gun.HoldFire = false;
            // Near her, straight north of her, facing her.
            Vector3 at = lucy.transform.position + Vector3.forward * 6f;
            agent.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.back));
            Physics.SyncTransforms();
            agent.GetComponent<AgentDraw>().BeginDraw("test");
            return agent;
        }

        private void Full()
        {
            her.SetHealth(her.MaxHealth);
        }

        private void MoveHer(Vector3 to)
        {
            CharacterController cc = lucy.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            lucy.transform.position = to;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator TheThree_ImportWithTheirOwnPaintPropsLensesAndCoatColour()
        {
            yield return null;
            var coats = new System.Collections.Generic.List<Texture>();
            foreach (string name in Names)
            {
                GameObject agent = Agent(name);
                Renderer[] rs = agent.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Renderer R(string suffix) => rs.FirstOrDefault(r => r.name.EndsWith(suffix));
                foreach (string part in new[] { "_body", "_coat", "_eyes", "_prop_0" })
                {
                    Renderer r = R(part);
                    Assert.IsNotNull(r, $"{name}: the mesh *{part} (body, coat, lenses, the power's props)");
                    Assert.IsNotNull(r.sharedMaterial != null ? r.sharedMaterial.GetTexture("_BaseMap") : null, $"{name}: *{part} has its own base map");
                }
                Assert.AreNotSame(R("_body").sharedMaterial, R("_coat").sharedMaterial, $"{name}: the coat is its own material");
                coats.Add(R("_coat").sharedMaterial.GetTexture("_BaseMap"));
                Animator animator = agent.GetComponentInChildren<Animator>();
                Assert.IsTrue(animator.isHuman, $"{name}: a Humanoid rig");
                float head = animator.GetBoneTransform(HumanBodyBones.Head).position.y - agent.transform.position.y;
                Assert.That(head, Is.InRange(1.45f, 1.85f), $"{name}: the head of a 1.85 m man");
                Assert.IsNotNull(agent.GetComponent<AgentPower>(), $"{name}: the power");
                Assert.AreEqual(DummyShooter.Weapon.Power, agent.GetComponent<DummyShooter>().WeaponKind, $"{name}: the power is the weapon");
                Assert.IsNull(agent.GetComponent<EnemyGun>(), $"{name}: no gun (round 405, item 10)");
                Debug.Log($"[AgentTests] {name}: head {head:0.00} m, coat map {coats[coats.Count - 1].name}, parts {string.Join(", ", rs.Select(r => r.name))}");
            }
            Assert.AreEqual(3, coats.Distinct().Count(), "three coat colours (round 442): three coat maps");
            Assert.AreEqual(AgentPower.Kind.Warspite, Agent("Agent_Warspite").GetComponent<AgentPower>().Power);
            Assert.AreEqual(AgentPower.Kind.Erebus, Agent("Agent_Erebus").GetComponent<AgentPower>().Power);
            Assert.AreEqual(AgentPower.Kind.Orzabal, Agent("Agent_Orzabal").GetComponent<AgentPower>().Power);
        }

        /// <summary>
        /// The coat (rounds 455, 476). By default it sways on two spring bones under the hips (round 476): no Unity Cloth, the part
        /// above the hips pinned, the skirt free. GB_COAT_CLOTH=1 keeps the Unity Cloth of round 455, and this test then checks the
        /// cloth as before.
        /// </summary>
        [UnityTest]
        public IEnumerator TheCoat_Sways_PinnedAboveTheHips()
        {
            GameObject agent = Alone("Agent_Erebus");
            agent.GetComponent<DummyShooter>().enabled = false;
            yield return new WaitForSeconds(0.5f);
            CoatCloth coat = agent.GetComponent<CoatCloth>();
            Assert.IsNotNull(coat, "the coat cloth (round 455)");
            Assert.AreEqual("", coat.Error);
            if (!CoatCloth.UseCloth)
            {
                Assert.IsTrue(coat.Swaying, "the coat sways on two spring bones (round 476)");
                Assert.IsNull(coat.Cloth, "no Unity Cloth by default (round 476)");
                Assert.Greater(coat.Pinned, 0, "the coat above the hips follows the body");
                Assert.Greater(coat.Free, 0, "the skirt sways");
                float most = 0f;
                Vector3 from = agent.transform.position;
                for (float t = 0f; t < 1.5f; t += Time.deltaTime)
                {
                    agent.transform.position = from + Vector3.right * (t * 2.5f);
                    yield return null;
                    float w = coat.WidestSwing(out _);
                    Assert.IsFalse(float.IsNaN(w), "no NaN in the sway");
                    most = Mathf.Max(most, w);
                }
                Debug.Log($"[AgentTests] coat sway: {coat.Vertices} vertices, {coat.Pinned} pinned, {coat.Free} free; widest hem move {most:0.000} m");
                yield break;
            }
            Assert.IsNotNull(coat.Cloth, "Unity Cloth on the coat (GB_COAT_CLOTH=1)");
            Assert.Greater(coat.Pinned, 0, "the collar and the shoulders are pinned");
            Assert.Greater(coat.Free, 0, "the skirt is free");
            Assert.AreEqual(5, coat.Capsules.Length, "capsules on the spine, the upper arms and the thighs");
            Assert.AreEqual(5, coat.Cloth.capsuleColliders.Length);
            // He walks fast across the street (the body held: the root moves), then stops.
            float widest = 0f, pinnedWidest = 0f, lag = 0f;
            Vector3 start = agent.transform.position;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                agent.transform.position = start + Vector3.right * (t * 2.5f);
                yield return null;
                float w = coat.WidestSwing(out float p);
                Assert.IsFalse(float.IsNaN(w), "no NaN in the cloth");
                widest = Mathf.Max(widest, w);
                pinnedWidest = Mathf.Max(pinnedWidest, p);
                lag = Mathf.Max(lag, coat.Offset.magnitude);
            }
            Debug.Log($"[AgentTests] coat: {coat.Vertices} vertices, {coat.Pinned} pinned, {coat.Free} free; capsule radii " +
                      $"{string.Join(", ", coat.Capsules.Select(c => $"{c.name} {c.radius * c.transform.lossyScale.x:0.000}"))} m; widest swing {widest:0.000} m, pinned {pinnedWidest:0.000} m, readings behind the body by {lag:0.00} m at most");
            // The coefficients: the pinned ones hold, the free ones have their slack. The swing and the body check need the skinning,
            // and a -nographics run does not skin: the agents bot measures them with graphics (AgentPlaythrough, step coat_*).
            ClothSkinningCoefficient[] k = coat.Cloth.coefficients;
            Assert.AreEqual(coat.Pinned, k.Count(x => x.maxDistance <= 0f), "the pinned particles hold");
            Assert.IsTrue(k.All(x => x.maxDistance <= CoatCloth.HemSlack + 0.001f), "no particle has more slack than the hem");
            Assert.IsTrue(coat.Cloth.vertices.All(x => !float.IsNaN(x.x) && !float.IsNaN(x.y) && !float.IsNaN(x.z)), "no NaN in the cloth after the walk");
            Assert.IsFalse(coat.Capsules.Any(c => c.radius * c.transform.lossyScale.x < CoatCloth.ColliderMin - 0.001f || c.radius * c.transform.lossyScale.x > CoatCloth.ColliderMax + 0.001f), "small capsules");
        }

        [UnityTest]
        public IEnumerator TheDraw_ComesBeforeAnyAim_TheRosesFly_TheGauntletsComeOut()
        {
            // All three on the street, brains on. She steps into their sight: each draws, and no aim starts before his draw ends.
            var draws = Names.Select(n => Agent(n).GetComponent<AgentDraw>()).ToArray();
            AgentDraw warspite = draws[0];
            Assert.IsFalse(warspite.WeaponShown, "the Warspite gauntlets travel in the box (round 431)");
            foreach (AgentDraw d in draws)
            {
                Assert.AreEqual(AgentDraw.Phase.Street, d.Current, $"{d.name}: on the street at the start");
                Assert.IsNotNull(d.Box, $"{d.name}: carries the box of roses");
                Assert.IsFalse(d.BoxIsPlaceholder, $"{d.name}: the box is the T69 model (Resources/{AgentDraw.BoxResource}, round 478)");
                AgentLook look = d.GetComponent<AgentLook>();
                Assert.IsNotNull(look, $"{d.name}: the street look (round 478)");
                Assert.AreEqual(AgentLook.Look.Street, look.Current, $"{d.name}: in the street look at the start ({look.Error})");
                Assert.IsFalse(look.BattleShown, $"{d.name}: the battle meshes are off on the street");
            }
            yield return new WaitForSeconds(2f);
            float walked = draws.Sum(d => d.StreetDistance);
            MoveHer(new Vector3(0f, 0f, 4.5f)); // through the middle gap, onto the street
            float firstAim = -1f;
            float t0 = Time.time;
            while (Time.time - t0 < 10f && draws.Any(d => d.Current != AgentDraw.Phase.Drawn || d.GetComponent<DummyShooter>().ShotsFired == 0))
            {
                Full();
                foreach (AgentDraw d in draws)
                {
                    DummyShooter gun = d.GetComponent<DummyShooter>();
                    if (gun.Current == DummyShooter.State.Aiming || gun.HoldsSlot)
                    {
                        Assert.AreEqual(AgentDraw.Phase.Drawn, d.Current, $"{d.name}: no aim before the draw ends (round 443, item 4)");
                        if (firstAim < 0f) firstAim = Time.time;
                    }
                }
                yield return null;
            }
            foreach (AgentDraw d in draws)
            {
                Debug.Log($"[AgentTests] {d.name}: draw ({d.DrawReason}) at {d.DrawStartedAt - t0:0.00} s, box open +{d.OpenedAt - d.DrawStartedAt:0.00} s, drawn +{d.DrawnAt - d.DrawStartedAt:0.00} s, {d.RosesThrown} roses, shots {d.GetComponent<DummyShooter>().ShotsFired}");
                Assert.AreEqual(AgentDraw.Phase.Drawn, d.Current, $"{d.name}: drew");
                Assert.AreEqual(AgentDraw.DrawSeconds, d.DrawnAt - d.DrawStartedAt, 0.1f, $"{d.name}: the draw takes its time");
                Assert.AreEqual(AgentDraw.Roses, d.RosesThrown, $"{d.name}: the roses fly as debris");
                Assert.IsNull(d.Box.transform.parent, $"{d.name}: the box left his arm");
                Assert.IsNotNull(d.Box.GetComponent<Rigidbody>(), $"{d.name}: the box falls as a body");
                Assert.Greater(d.GetComponent<DummyShooter>().ShotsFired, 0, $"{d.name}: then he attacks");
                AgentLook look = d.GetComponent<AgentLook>();
                Assert.AreEqual(AgentLook.Look.Battle, look.Current, $"{d.name}: the battle look after the draw");
                Assert.AreEqual(d.OpenedAt, look.BattleAt, 0.1f, $"{d.name}: the look changes when the box opens");
                Assert.IsFalse(look.StreetShown, $"{d.name}: the street model is gone");
            }
            Assert.IsTrue(warspite.WeaponShown, "the gauntlets are out");
            Debug.Log($"[AgentTests] the street walk before the fight: {walked:0.00} m in all");
            Assert.Greater(walked, 0.5f, "they walk the street before they see her");
        }

        // The aim and circle of an agent, from the aim to the power. Her HP before and after.
        private IEnumerator OnePower(GameObject agent, Action<float, float, float> done)
        {
            DummyShooter gun = agent.GetComponent<DummyShooter>();
            AgentPower power = agent.GetComponent<AgentPower>();
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Aiming, 10f);
            float aimed = Time.time;
            Full();
            float hp = her.CurrentHealth;
            int before = power.Releases;
            yield return WaitUntil(() => power.Releases > before, 6f);
            done(Time.time - aimed, hp, her.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator Warspite_ChargesFasterAndHitsHarderThanHer_KnocksHerDown_TheWaveIsWider()
        {
            GameObject agent = Alone("Agent_Warspite");
            AgentPower power = agent.GetComponent<AgentPower>();
            // A crate 3 m to the side of the line: past her wave (2.5 m), inside his (3.5 m).
            GameObject crate = GameObject.Find("Crate_3");
            Vector3 mid = Vector3.Lerp(lucy.transform.position, agent.transform.position, 0.5f);
            crate.transform.position = new Vector3(mid.x + 3f, crate.transform.position.y, mid.z);
            Rigidbody crateBody = crate.GetComponentInChildren<Rigidbody>();
            if (crateBody == null) crateBody = crate.AddComponent<Rigidbody>();
            crateBody.isKinematic = false;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            Vector3 crateAt = crate.transform.position;
            float total = 0f, hp = 0f, after = 0f;
            yield return OnePower(agent, (a, b, c) => { total = a; hp = b; after = c; });
            yield return new WaitForSeconds(0.4f);
            float moved = Vector3.Distance(crate.transform.position, crateAt);
            Debug.Log($"[AgentTests] warspite: aim to power {total:0.00} s (hers {AgentPower.LucyFullCharge} s), HP {hp:0} -> {after:0} ({power.LastDamage:0.0}, her full blast {35f}), result {power.LastResult}, " +
                      $"down {PlayerKnockdown.Down(lucy)}, side radius {AgentPower.SideRadius} m (hers {WaveSides.SideRadius} m), crate at 3 m moved {moved:0.00} m, things {power.LastThingsMoved}");
            Assert.AreEqual(DifficultyManager.Instance.AttackSeconds * AgentPower.ChargeShare, total, 0.12f, "his aim and circle: a share of every gun's time");
            Assert.Less(total, AgentPower.LucyFullCharge, "he charges faster than she does (round 405, item 4)");
            Assert.AreEqual("her", power.LastResult);
            Assert.Greater(hp - after, 35f, "stronger than her full mk_warspite (35)");
            Assert.IsTrue(PlayerKnockdown.Down(lucy), "the wave throws her down");
            Assert.Greater(AgentPower.SideRadius, WaveSides.SideRadius, "his wave is wider than hers (round 445, item 2)");
            Assert.Greater(moved, 0.05f, "a crate 3 m off the line flies: inside his radius, outside hers");
        }

        [UnityTest]
        public IEnumerator Erebus_SetsHerOnFire_AndTheThingsRoundHer()
        {
            GameObject agent = Alone("Agent_Erebus");
            AgentPower power = agent.GetComponent<AgentPower>();
            float total = 0f, hp = 0f, after = 0f;
            yield return OnePower(agent, (a, b, c) => { total = a; hp = b; after = c; });
            BurningStatus burn = lucy.GetComponentInChildren<BurningStatus>();
            yield return new WaitForSeconds(1.5f);
            float later = her.CurrentHealth;
            Debug.Log($"[AgentTests] erebus: aim to power {total:0.00} s, HP {hp:0} -> {after:0} at once, {later:0} after 1.5 s; burning {(burn != null && burn.IsBurning)}; things lit {power.LastThingsLit}; result {power.LastResult}");
            Assert.Less(total, AgentPower.LucyFullCharge);
            Assert.AreEqual("her", power.LastResult);
            Assert.IsNotNull(burn, "she burns");
            Assert.Less(later, after, "the burn goes on");
            Assert.Greater(power.LastThingsLit, 0, "a table round her catches fire");
        }

        [UnityTest]
        public IEnumerator Orzabal_LiftsAndThrowsHer()
        {
            GameObject agent = Alone("Agent_Orzabal");
            AgentPower power = agent.GetComponent<AgentPower>();
            float total = 0f, hp = 0f, after = 0f;
            yield return OnePower(agent, (a, b, c) => { total = a; hp = b; after = c; });
            PlayerKnockdown k = lucy.GetComponent<PlayerKnockdown>();
            Debug.Log($"[AgentTests] orzabal: aim to power {total:0.00} s, HP {hp:0} -> {after:0} ({power.LastDamage:0.0}, her full slam 40), result {power.LastResult}, push {(k != null ? k.LastPush.ToString("F1") : "-")}");
            Assert.Less(total, AgentPower.LucyFullCharge);
            Assert.AreEqual("her", power.LastResult);
            Assert.Greater(hp - after, 40f, "stronger than her full mk_orzabal (40)");
            Assert.IsNotNull(k, "thrown");
            Assert.GreaterOrEqual(k.LastPush.y, AgentPower.OrzabalLift - 0.01f, "lifted");
        }

        [UnityTest]
        public IEnumerator ASideStep_InTheCircle_DodgesThePower()
        {
            GameObject agent = Alone("Agent_Warspite");
            DummyShooter gun = agent.GetComponent<DummyShooter>();
            AgentPower power = agent.GetComponent<AgentPower>();
            yield return WaitUntil(() => gun.Current == DummyShooter.State.Telegraph, 10f);
            Full();
            float hp = her.CurrentHealth;
            MoveHer(lucy.transform.position + Vector3.right * 2.5f); // out of the locked line
            int before = power.Releases;
            yield return WaitUntil(() => power.Releases > before, 4f);
            Debug.Log($"[AgentTests] dodge: result {power.LastResult}, HP {hp:0} -> {her.CurrentHealth:0}");
            Assert.AreEqual("dodged", power.LastResult);
            Assert.AreEqual(hp, her.CurrentHealth, 0.01f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), "timed out");
        }
    }
}
#endif
