#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Her comment on a gun (CANON rounds 483 to 485: a gun fires only with its own pulse ring, so she never takes one; round 508:
    /// "once in the whole playthrough"). A gun that falls (the cowering guard) and a gun in a dead hand take the Interact key; the
    /// first try shows the row Dropped_Gun of game/examine.csv; then no gun takes the key, the flag is in the save, nothing goes
    /// into her inventory, and the feed on the body still works. In the AI test room. Each test prints its numbers.
    /// Batch: tools/unity.sh test playmode GunCommentTests
    /// </summary>
    public class GunCommentTests
    {
        private GameObject lucy;
        private TankController tank;
        private Interactor interactor;
        private VirtualPad pad;
        private PadDriver driver;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_gun_comment_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("AiTest");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "AiTest" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            tank = lucy.GetComponent<TankController>();
            interactor = lucy.GetComponent<Interactor>();
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.Pad = pad;
            StoryFlags.Drop(GunComment.Flag);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            SaveSystem.Folder = null;
            yield return null;
        }

        [DefaultExecutionOrder(-1000)] // the pad first, then her Interactor reads it (ExamineTests)
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }

        private static SoldierBrain Find(string name) => UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).First(s => s.name == name);

        private int Items => interactor.Inventory.Critical.Count + interactor.Inventory.UsedSlots;

        [UnityTest]
        public IEnumerator TheFirstGunSheTries_ShowsHerLine_ThenNoGunTakesTheKey_NothingIsTaken_AndTheFlagIsInTheSave()
        {
            string words = WriterLine();
            SoldierBrain guard = Find("Guard_B");
            foreach (SoldierBrain other in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (other != guard && other.name != "Soldier_A") other.gameObject.SetActive(false);
            EnemyGun weapon = guard.GetComponent<EnemyGun>();
            EnemyMorale morale = guard.GetComponent<EnemyMorale>();
            morale.SeeFeed("test");
            morale.SeeFeed("test");
            yield return WaitUntil(() => guard.Current == SoldierBrain.Phase.Cower, 12f);
            Assert.IsTrue(weapon.Dropped, "the cowering guard drops the gun");
            GunComment dropped = UnityEngine.Object.FindObjectsByType<GunComment>(FindObjectsSortMode.None).FirstOrDefault(c => c.transform.parent == null);
            Assert.IsNotNull(dropped, "the dropped gun takes the Interact key");
            Assert.AreEqual(Breakables_DebrisLayer(), dropped.gameObject.layer, "it lies on the debris layer (the key finds it by its list, not by physics)");
            yield return new WaitForSeconds(1.5f); // it lands

            int items = Items;
            yield return Approach(dropped.transform.position);
            Assert.AreSame(dropped, interactor.FindFocus(), "the key reaches the gun");
            yield return Press(InputManager.GameAction.Interact);
            string first = interactor.Text;
            Interactor.State firstState = interactor.Current;
            Assert.AreEqual(Interactor.State.Message, firstState, "her comment, no question");
            Assert.AreEqual(words, first, "the row Dropped_Gun of game/examine.csv");
            Assert.IsTrue(StoryFlags.Has(GunComment.Flag), "the flag of the playthrough is up");
            Assert.AreEqual(items, Items, "never a pickup");

            // Once in the whole playthrough (round 508): the same gun again, then another gun, take no key.
            yield return new WaitForSeconds(Interactor.MessageSeconds + 0.3f);
            yield return Press(InputManager.GameAction.Interact);
            Interactable again = interactor.FindFocus();
            string secondText = interactor.Current == Interactor.State.Message ? interactor.Text : "";
            Assert.IsFalse(dropped.Available, "the gun takes no key now");
            Assert.AreNotEqual(Interactor.State.Message, interactor.Current, "a second try on the same gun shows nothing");
            Assert.IsFalse(again is GunComment, "and it has no focus");

            SoldierBrain soldier = Find("Soldier_A");
            Kill(soldier.GetComponent<Health>());
            yield return new WaitForSeconds(2f);
            GunComment inHand = soldier.GetComponentsInChildren<GunComment>(true).FirstOrDefault();
            Assert.IsNotNull(inHand, "the dead soldier's gun has the comment");
            Assert.IsFalse(inHand.Available, "another gun takes no key either");
            yield return Approach(inHand.transform.position);
            Interactable near = interactor.FindFocus();
            yield return Press(InputManager.GameAction.Interact);
            string otherText = interactor.Current == Interactor.State.Message ? interactor.Text : "";
            Assert.IsFalse(near is GunComment, "no focus on another gun");
            Assert.AreNotEqual(words, otherText, "no line on another gun");

            // The flag is in the save, and a load gives it back.
            SaveSystem.Write(7, SaveSystem.Capture("gun_test"));
            SaveData read = SaveSystem.Read(7);
            StoryFlags.Drop(GunComment.Flag);
            bool goneBefore = !StoryFlags.Has(GunComment.Flag);
            StoryFlags.Set(read.flags); // as SaveSystem's load applies them
            Debug.Log($"[GunCommentTests] the first gun: \"{first}\" ({firstState}), shows {dropped.Shows}, items {items} -> {Items}; again: focus {(again != null ? again.name : "none")}, \"{secondText}\"; another gun: focus {(near != null ? near.GetType().Name : "none")}, \"{otherText}\"; the save holds the flag {read.flags.Contains(GunComment.Flag)}, after the load {StoryFlags.Has(GunComment.Flag)}");
            Assert.IsTrue(read.flags.Contains(GunComment.Flag), "the flag is in the save file");
            Assert.IsTrue(goneBefore && StoryFlags.Has(GunComment.Flag), "a load gives it back");
            Assert.AreEqual(1, dropped.Shows, "the line showed once");
        }

        [UnityTest]
        public IEnumerator ADeadSoldiersGun_ShowsHerLine_AndTheFeedStillWorksOnTheBody()
        {
            string words = WriterLine();
            SoldierBrain soldier = Find("Soldier_A");
            foreach (SoldierBrain other in UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None))
                if (other != soldier) other.gameObject.SetActive(false);
            Kill(soldier.GetComponent<Health>());
            yield return new WaitForSeconds(2.5f); // the ragdoll settles
            GunComment gun = soldier.GetComponentsInChildren<GunComment>(true).FirstOrDefault();
            FeedableBody body = soldier.GetComponent<FeedableBody>();
            Assert.IsNotNull(gun, "the gun in the dead hand has the comment");
            Assert.IsNotNull(body, "the body can be fed on");

            // She is hurt, so the body asks "Feed on the body?".
            Health her = lucy.GetComponentInChildren<Health>();
            her.SetInvulnerable(false);
            her.TakeDamage(40f);
            her.SetInvulnerable(true);

            yield return Approach(gun.transform.position);
            Interactable atGun = interactor.FindFocus();
            yield return Press(InputManager.GameAction.Interact);
            string atGunText = interactor.Text;
            Interactor.State atGunState = interactor.Current;
            Assert.AreSame(gun, atGun, "by the gun, the gun takes the key (its small reach, the feed's priority)");
            Assert.AreEqual(Interactor.State.Message, atGunState);
            Assert.AreEqual(words, atGunText, "the row Dropped_Gun");

            yield return new WaitForSeconds(Interactor.MessageSeconds + 0.3f);
            Transform hips = body.point != null ? body.point : body.transform;
            yield return Approach(hips.position);
            Interactable atBody = interactor.FindFocus();
            yield return Press(InputManager.GameAction.Interact);
            Interactor.State asked = interactor.Current;
            string question = interactor.Text;
            yield return Press(InputManager.GameAction.Interact);
            Feeding feeding = lucy.GetComponent<Feeding>();
            yield return WaitUntil(() => feeding.IsFeeding, 2f);
            Debug.Log($"[GunCommentTests] the dead soldier: at the gun {atGun?.GetType().Name} \"{atGunText}\"; at the hips {atBody?.GetType().Name} {asked} \"{question}\", feeding {feeding.IsFeeding}, the gun open {gun.Available}");
            Assert.AreSame(body, atBody, "by the hips, the body takes the key");
            Assert.AreEqual(Interactor.State.Confirming, asked, "the feed asks");
            Assert.IsTrue(feeding.IsFeeding, "the feed works on the body");
            Assert.IsFalse(gun.Available, "and the gun takes no key again");
        }

        private static int Breakables_DebrisLayer() => GlorifiedBody.Destruction.Breakables.DebrisLayer;

        /// <summary>She stands 0.35 m from a point, facing it, on the floor of her room.</summary>
        private IEnumerator Approach(Vector3 at)
        {
            Vector3 from = lucy.transform.position;
            Vector3 flat = new Vector3(at.x - from.x, 0f, at.z - from.z);
            Vector3 dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
            Vector3 stand = new Vector3(at.x, from.y, at.z) - dir * 0.35f;
            if (UnityEngine.AI.NavMesh.SamplePosition(stand, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas)) stand = hit.position;
            tank.Teleport(stand, Quaternion.LookRotation(dir).eulerAngles.y);
            yield return null;
            yield return null;
        }

        private IEnumerator Press(InputManager.GameAction action)
        {
            pad.Tap(action);
            yield return null;
            yield return null;
            yield return null;
        }

        private void Kill(Health h)
        {
            h.TakeDamage(h.MaxHealth * 10f);
            HitEventBus.Raise(new HitInfo { Attacker = lucy, Victim = h.gameObject, HitTransform = h.transform, HitPoint = h.transform.position + Vector3.up, DamageAmount = 999f, DamageType = DamageType.PsychicBlast, WasFatal = true });
        }

        /// <summary>The row Dropped_Gun of the writer's game/examine.csv, read as the game reads it.</summary>
        private static string WriterLine()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "../../glorified/game/examine.csv"));
            foreach (List<string> row in GunComment.ReadCsv(File.ReadAllText(path)))
                if (row.Count >= 2 && row[0].Trim() == GunComment.Row) return row[1].Trim();
            Assert.Fail("no row " + GunComment.Row + " in " + path);
            return "";
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
