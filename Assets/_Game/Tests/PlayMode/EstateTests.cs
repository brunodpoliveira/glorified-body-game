#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// mk_estate, the drain of the dead (CANON, rounds 325 to 334), in the ESTATE TEST room (EstateTestSetup.BuildAll): one use
    /// gives the feed HP of the dead in her room and 40 MK a body shared to the four bars; the body next door and the living give
    /// nothing; a second use gives nothing; a full bar passes its part on; the flag takes the feed prompt away, and without it the
    /// feed works and the power cannot be selected. Batch: tools/unity.sh test playmode EstateTests
    /// </summary>
    public class EstateTests
    {
        private const string Room = "EstateTest";

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private static readonly PowerKind[] Four = { PowerKind.Blast, PowerKind.Fire, PowerKind.Telekinesis, PowerKind.Domination };
        private VirtualPad pad;
        private PadDriver driver;
        private GameObject lucy;
        private Health her;
        private PsychicStats stats;
        private PsychicPowers powers;
        private PlayerHud hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            StoryFlags.Set(new string[0]);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 20f);
            Assert.AreEqual(Room, SceneManager.GetActiveScene().name, "EstateTestSetup.BuildAll");
            yield return WaitUntil(() => EstateTestStart.Ready, 10f);
            Assert.IsTrue(EstateTestStart.Ready, "the bodies are down");
            lucy = GameObject.FindGameObjectWithTag("Player");
            her = lucy.GetComponentInChildren<Health>();
            stats = lucy.GetComponent<PsychicStats>();
            powers = lucy.GetComponent<PsychicPowers>();
            hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.pad = pad;
            GameInput.SetBotSource(pad);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            StoryFlags.Drop(PsychicPowers.EstateFlag); // the flags never leak into the next test class
            StoryFlags.Drop(PsychicPowers.SargonFlag);
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
            yield return null;
        }

        private static FeedableBody Body(string name)
        {
            GameObject spawn = GameObject.Find(name);
            Assert.IsNotNull(spawn, name);
            FeedableBody body = spawn.GetComponentInChildren<FeedableBody>();
            Assert.IsNotNull(body, name + " has its figure");
            return body;
        }

        private static readonly string[] RoomBodies = { "Body_Nurse", "Body_Worker", "Body_Soldier", "Body_Guard" };

        [UnityTest]
        public IEnumerator TheRoom_IsSet_AndTheHudShowsTheLightRedSymbol_WithNoMkBar()
        {
            Assert.IsTrue(PsychicPowers.EstateUnlocked, "the room raises mk_estate_unlocked");
            Assert.AreEqual(PowerKind.Estate, powers.Selected.kind, "mk_estate selected");
            Assert.AreEqual(EstateTestStart.StartHp, her.CurrentHealth, 0.5f, "low HP");
            foreach (string name in RoomBodies.Concat(new[] { "Body_Next" })) Assert.IsTrue(Body(name).IsDead, name + " is dead");
            Assert.IsFalse(Body("Living_Guard").IsDead, "the living guard lives");
            Assert.AreEqual(0f, stats.Short, 0.01f, "no SHORT: she has mk_sargon by act 4");
            Assert.AreEqual("E1", GlorifiedBody.Rooms.Room.At(lucy.transform.position)?.id, "she is in E1");
            Assert.AreEqual("E2", GlorifiedBody.Rooms.Room.At(Body("Body_Next").Point)?.id, "the next body is in E2");
            yield return null;
            Assert.AreEqual(PowerKind.Estate, hud.SelectedSymbol, "the bright symbol is mk_estate's");
            Assert.IsFalse(hud.MkBarShown, "no MK bar for mk_estate");
            Assert.IsTrue(PsychicPowers.EdgarUnlocked, "she has mk_edgar by act 4");
            Assert.AreEqual(EstateTestStart.StartMk, stats.Mk(PowerKind.Domination), 0.01f, "its bar as the others");
            Assert.AreEqual(6, hud.PowerSymbolsShown, "1 2 3 4 5 6");
            Assert.IsNotNull(Resources.Load<Texture2D>(PlayerHud.PowerIconFolder + "estate"), "UI_power_estate in Resources/UI/Hud");
            Assert.AreEqual(KeyCode.Alpha6, InputManager.Instance.GetKey(InputManager.GameAction.PowerEstate), "key 6");
            Debug.Log($"[EstateTests] the HUD: {hud.PowerSymbolsShown} symbols, the bright one {hud.SelectedSymbol}, MK bar shown {hud.MkBarShown}");
        }

        [UnityTest]
        public IEnumerator OneUse_GivesTheFeedHpOfTheRoomsDead_AndTheirMkShared_NotTheNextRoomOrTheLiving()
        {
            float[] feed = RoomBodies.Select(n => Body(n).Left).ToArray();
            float expectedHp = feed.Sum();
            FeedableBody next = Body("Body_Next"), living = Body("Living_Guard");
            float nextLeft = next.Left, livingLeft = living.Left;
            float hp0 = her.CurrentHealth;
            float[] mk0 = Four.Select(stats.Mk).ToArray();
            Assert.LessOrEqual(hp0 + expectedHp, her.MaxHealth, "the room fits under her maximum");

            // The press drains at once (Bruno, 2026-11-23: "it should be instant"): no circle.
            pad.SetHeld(InputManager.GameAction.Charge, true);
            int frames = 0;
            while (powers.LastResult != "estate" && frames < 3) { frames++; yield return null; }
            Assert.AreEqual("estate", powers.LastResult, $"the press drains at once (within {frames} frames)");
            Assert.AreEqual(0f, powers.Charge, 0.001f, "no circle");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(0f, powers.Charge, 0.001f, "the held key fills no circle");
            Assert.IsFalse(lucy.GetComponent<TankController>().MovementLocked, "and does not hold her feet");
            pad.ReleaseAll();
            Estate.Haul haul = powers.LastEstate;
            float[] mk1 = Four.Select(stats.Mk).ToArray();
            Debug.Log($"[EstateTests] one use: {haul.bodies} bodies; the feed values {string.Join(" + ", RoomBodies.Select((n, i) => $"{n} {feed[i]:0}"))} = {expectedHp:0}; HP {hp0:0} -> {her.CurrentHealth:0}; MK {string.Join(",", mk0.Select(v => v.ToString("0")))} -> {string.Join(",", mk1.Select(v => v.ToString("0")))}; next {next.Left:0}, living {living.Left:0}");
            Assert.AreEqual(4, haul.bodies, "the four dead of E1");
            Assert.AreEqual(hp0 + expectedHp, her.CurrentHealth, 0.5f, "HP up by the sum of their feed values");
            for (int i = 0; i < 4; i++) Assert.AreEqual(mk0[i] + Estate.MkPerBody * 4 / 4f, mk1[i], 0.01f, Four[i] + ": its share, 10 a body");
            Assert.Greater(feed[0], feed[2], "the nurse (a civilian) gives more than the soldier");
            Assert.IsFalse(next.Drained, "the body next door is not drained");
            Assert.AreEqual(nextLeft, next.Left, 0.01f, "and keeps its HP");
            Assert.IsFalse(living.Drained, "the living give nothing");
            Assert.AreEqual(livingLeft, living.Left, 0.01f);
            Assert.IsFalse(living.IsDead, "and live");
            foreach (string n in RoomBodies) Assert.IsTrue(Body(n).Drained, n + " is drained");
            Assert.Greater(EstateStreak.Shown, 3, "a streak from each body");

            // A second use: nothing from the same bodies.
            yield return new WaitForSeconds(0.3f);
            float hp1 = her.CurrentHealth;
            Assert.IsFalse(powers.StartEstate(), "nothing left in the room");
            Assert.AreEqual("estate_none", powers.LastResult);
            Assert.AreEqual(hp1, her.CurrentHealth, 0.01f, "no HP");
            CollectionAssert.AreEqual(mk1, Four.Select(stats.Mk).ToArray(), "no MK");
        }

        [UnityTest]
        public IEnumerator OneUse_IsFree_ItSpendsNoMkAndNoHp()
        {
            // CANON, round 337: "make mk_estate free, no cost". What she has after a use is what she had plus what the bodies gave.
            float hp0 = her.CurrentHealth;
            float[] mk0 = Four.Select(stats.Mk).ToArray();
            Assert.IsTrue(powers.StartEstate());
            Estate.Haul haul = powers.LastEstate;
            float[] mk1 = Four.Select(stats.Mk).ToArray();
            Debug.Log($"[EstateTests] free: HP {hp0:0} + {haul.healed:0} given = {her.CurrentHealth:0}; MK {mk0.Sum():0} + {haul.mk:0} given = {mk1.Sum():0}");
            Assert.AreEqual(hp0 + haul.healed, her.CurrentHealth, 0.01f, "no HP spent: only the gain");
            Assert.AreEqual(mk0.Sum() + haul.mk, mk1.Sum(), 0.01f, "no MK spent: only the gain");
            for (int i = 0; i < 4; i++) Assert.GreaterOrEqual(mk1[i], mk0[i] - 0.001f, Four[i] + " did not go down");
            // And with nothing left to drain: the use changes nothing at all.
            Assert.IsFalse(powers.StartEstate());
            Assert.AreEqual(hp0 + haul.healed, her.CurrentHealth, 0.01f, "an empty use: no HP");
            CollectionAssert.AreEqual(mk1, Four.Select(stats.Mk).ToArray(), "an empty use: no MK");
            Assert.AreEqual(0f, stats.Short, 0.01f, "and no SHORT from it");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AFullBar_PassesItsPartOn()
        {
            stats.DebugSetMk(PowerKind.Blast, 95f);
            float before = Four.Sum(stats.Mk);
            Assert.IsTrue(powers.StartEstate());
            float[] mk = Four.Select(stats.Mk).ToArray();
            Debug.Log($"[EstateTests] a full bar: 95,10,10,10 + {Estate.MkPerBody * 4:0} -> {string.Join(",", mk.Select(v => v.ToString("0.0")))}");
            Assert.AreEqual(100f, mk[0], 0.01f, "the bar fills to its top");
            Assert.AreEqual(before + Estate.MkPerBody * 4, mk.Sum(), 0.05f, "none of the 160 MK is lost");
            Assert.AreEqual(mk[1], mk[2], 0.01f);
            Assert.AreEqual(mk[1], mk[3], 0.01f, "the rest shared equally");
            Assert.Greater(mk[1], EstateTestStart.StartMk + 40f, "more than their own 40 each");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WithTheFlag_NoFeedPrompt_WithoutIt_TheFeedWorks_AndEstateCannotBeSelected()
        {
            FeedableBody nurse = Body("Body_Nurse");
            Assert.IsFalse(nurse.Available, "with mk_estate: no feed prompt");
            Feeding feeding = lucy.GetComponent<Feeding>();
            Assert.IsFalse(feeding.Begin(nurse), "and no feed");

            StoryFlags.Drop(PsychicPowers.EstateFlag);
            powers.Select(PowerKind.Blast);
            yield return null;
            pad.Tap(InputManager.GameAction.PowerEstate);
            yield return null;
            yield return null;
            Assert.AreEqual(PowerKind.Blast, powers.Selected.kind, "key 6 does nothing before the flag");
            powers.Select(PowerKind.Estate);
            Assert.AreEqual(PowerKind.Blast, powers.Selected.kind, "it cannot be selected");
            Assert.IsTrue(nurse.Available, "the feed prompt is back");
            Assert.AreEqual("Feed on the body?", nurse.TextFor(lucy.GetComponent<Interactor>()));
            float hp0 = her.CurrentHealth;
            Assert.IsTrue(feeding.Begin(nurse), "the feed starts");
            yield return new WaitForSeconds(Feeding.FeedSeconds + 0.6f);
            Debug.Log($"[EstateTests] the feed without the flag: HP {hp0:0} -> {her.CurrentHealth:0} ({feeding.LastEnd})");
            Assert.AreEqual(hp0 + Feeding.ValueOf(GlorifiedBody.Enemy.EnemyMorale.Rank.UnarmedCivilian) * Feeding.DifficultyScale, her.CurrentHealth, 1f, "the nurse's feed, as before");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }
    }
}
#endif
