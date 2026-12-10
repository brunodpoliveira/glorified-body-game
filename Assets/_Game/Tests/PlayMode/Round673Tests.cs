#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Round 673 (CANON) and round 675 (CANON: the frosted port) in the real level (Act1Round673; the scene: Act1World.BuildAll or
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round673.Patch).
    /// W16: the close-up camera looks through the frosted port of bay 2 at the hybrid on the ice. It is the camera of its zone before her
    /// wake, off in combat (as the low cameras of G5, round 399), and never the camera after her wake: not when the fight ends, not after
    /// she dies, not when Lucy leaves and comes back. The low cameras stay on in combat.
    /// U1: L48 and L49 lie on the site desk by the empty rack, beside L23, and she can read them. The words come from DEMO_PLAN §8 (the
    /// final words, round 678): the test checks the ids, the titles and a body, not the words. L49 lies in a plastic sleeve.
    /// Batch: tools/unity.sh test playmode Round673Tests.
    /// </summary>
    public class Round673Tests
    {
        private const string CloseUp = "Cam_W16_closeup", LowPrefix = "Cam_W16_low_";
        private GameObject lucy;
        private TankController tank;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_r673_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 30f);
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 480f); // the Act1 load took 143 s, and over 240 s, on a busy PC (round 673)
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(lucy, "Lucy: the Act1 load ended in time");
            tank = lucy.GetComponent<TankController>();
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GlorifiedBody.UI.CombatState.Override = null;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
        }

        private IEnumerator GoTo(Vector3 floor, float yaw, float settle = 0.4f)
        {
            tank.Teleport(floor + Vector3.up * 0.05f, yaw);
            yield return new WaitForSeconds(settle);
        }

        private static Vector3 Middle(CameraZone z) => z.GetComponent<BoxCollider>().bounds.center;

        private IEnumerator Into(CameraZone z)
        {
            Vector3 c = Middle(z);
            yield return GoTo(new Vector3(c.x, Room.Of("W16").BaseY, c.z), 0f);
        }

        [UnityTest, Timeout(1200000)] // the load of Act1 takes 30 s, and over 240 s on a busy PC (round 673)
        public IEnumerator TheCloseUp_ShowsHerOnTheIceBeforeTheWake_AndNeverAfter_TheLowCamerasStayOnInCombat()
        {
            FixedCameraDirector d = FixedCameraDirector.Instance;
            Room w16 = Room.Of("W16");
            Assert.IsNotNull(w16, "W16");
            FixedCamera[] cams = w16.GetComponentsInChildren<FixedCamera>(true);
            FixedCamera close = cams.FirstOrDefault(c => c.cameraName == CloseUp);
            Assert.IsNotNull(close, "the close-up camera of W16 (Act1Round673)");
            Assert.IsTrue(close.notInCombat, "off in combat, as the low cameras of G5 (round 399)");
            Assert.AreEqual(ColdTrap.HybridAwakeFlag, close.offAfterFlag, "off for good from her wake");
            FixedCamera[] lows = cams.Where(c => c.cameraName.StartsWith(LowPrefix)).ToArray();
            Assert.GreaterOrEqual(lows.Length, 1, "the low cameras of W16");
            foreach (FixedCamera low in lows)
            {
                Assert.IsFalse(low.notInCombat, low.cameraName + " stays on in the fight");
                Assert.IsTrue(string.IsNullOrEmpty(low.offAfterFlag), low.cameraName + " never turns off");
                Assert.Less(low.transform.position.y - w16.BaseY, 1f, low.cameraName + " is low");
                Assert.Greater(low.transform.forward.y, 0.15f, low.cameraName + " looks up");
            }
            CameraZone[] zones = w16.GetComponentsInChildren<CameraZone>(true);
            CameraZone[] closeZones = zones.Where(z => z.fixedCamera == close).ToArray();
            Assert.Greater(closeZones.Length, 0, "the close-up has a zone");

            // The armed figures near W16 out of it (the test is the camera).
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (h.gameObject != lucy && !h.transform.IsChildOf(lucy.transform) && h.GetComponent<Sleeper>() == null && Vector3.Distance(h.transform.position, w16.Centre) < 30f) h.Kill();

            ColdTrap trap = UnityEngine.Object.FindFirstObjectByType<ColdTrap>();
            Assert.IsNotNull(trap, "the trap of W16");
            Sleeper hybrid = trap.hybrid;
            Assert.IsNotNull(hybrid, "the hybrid");
            Assert.IsFalse(hybrid.IsAwake, "asleep at the start");
            Assert.AreEqual(ColdTrap.HybridAwakeFlag, hybrid.wakeFlag, "her wake raises the flag");
            Assert.IsFalse(StoryFlags.Has(ColdTrap.HybridAwakeFlag), "no flag at the start");

            // Bay 2 is closed, and the close-up looks through its frosted port at her (round 675).
            GameObject front = hybrid.asleepLook;
            Assert.IsNotNull(front, "the tank front of bay 2 is her asleep look");
            Assert.IsTrue(front.activeInHierarchy, "bay 2 is closed before the wake");
            Transform pane = front.transform.Find("Port_Frost");
            Assert.IsNotNull(pane, "the frosted port");
            Bounds hb = new Bounds(hybrid.transform.position, Vector3.zero);
            foreach (Renderer r in hybrid.GetComponentsInChildren<Renderer>()) hb.Encapsulate(r.bounds);
            Vector3 lens = close.transform.position, through = pane.position - lens;
            Vector3 axis = new Vector3(hb.center.x, 0f, hb.center.z);
            Vector3 flat = new Vector3(through.x, 0f, through.z);
            float t = Vector3.Dot(axis - new Vector3(lens.x, 0f, lens.z), flat.normalized) / flat.magnitude; // the line on to her axis
            Vector3 atHer = lens + through * t;
            float miss = Vector2.Distance(new Vector2(atHer.x, atHer.z), new Vector2(axis.x, axis.z));
            Debug.Log($"[Round673Tests] the close-up at {lens:F2}, fov {close.fieldOfView:0}, the port at {pane.position:F2}, the line through it reaches her axis {miss:0.00} m off at {atHer.y - w16.BaseY:0.00} m up (she is {hb.min.y - w16.BaseY:0.00} to {hb.max.y - w16.BaseY:0.00} m), {closeZones.Length} zone cells, {lows.Length} low cameras");
            Assert.IsTrue(CameraCoverage.InFrame(close, pane.position, 0.05f), "the port is in the close-up's frame");
            Assert.Less(miss, 0.35f, "the line through the port meets her");
            Assert.That(atHer.y, Is.InRange(hb.min.y + 0.4f * hb.size.y, hb.max.y), "the port shows her upper body");

            // Before the wake: the close-up is the camera of its zone; off in combat, back in peace.
            GlorifiedBody.UI.CombatState.Override = false;
            yield return Into(closeZones[closeZones.Length / 2]);
            Debug.Log($"[Round673Tests] before the wake, in its zone: {d.CurrentName}");
            Assert.AreSame(close, d.Current, "the close-up before the wake");
            GlorifiedBody.UI.CombatState.Override = true;
            yield return new WaitForSeconds(0.2f);
            Assert.AreNotSame(close, d.Current, "off in combat (round 399)");
            GlorifiedBody.UI.CombatState.Override = false;
            yield return new WaitForSeconds(0.2f);
            Assert.AreSame(close, d.Current, "back in peace before the wake");

            // The wake.
            trap.Spring();
            yield return WaitUntil(() => hybrid.IsAwake, trap.hybridAt + 3f);
            Assert.IsTrue(hybrid.IsAwake, "she wakes");
            Assert.IsTrue(StoryFlags.Has(ColdTrap.HybridAwakeFlag), "her wake raised the flag");
            Assert.IsFalse(front.activeInHierarchy, "the tank front goes at her wake");
            yield return new WaitForSeconds(0.2f);
            Debug.Log($"[Round673Tests] after the wake, in the close-up's zone: {d.CurrentName}");
            Assert.AreNotSame(close, d.Current, "off at her wake, in peace too");
            StringAssert.Contains("W16", d.CurrentName, "a camera of W16 takes over");

            // The low cameras in the fight: each is the camera of its zone in combat.
            GlorifiedBody.UI.CombatState.Override = true;
            foreach (FixedCamera low in lows)
            {
                CameraZone[] lz = zones.Where(z => z.fixedCamera == low).ToArray();
                Assert.Greater(lz.Length, 0, low.cameraName + " has a zone");
                yield return Into(lz[lz.Length / 2]);
                Debug.Log($"[Round673Tests] in combat, in the zone of {low.cameraName} ({lz.Length} cells): {d.CurrentName}");
                Assert.AreSame(low, d.Current, low.cameraName + " in combat");
            }

            // For good: the fight ends, she dies, Lucy leaves and comes back.
            GlorifiedBody.UI.CombatState.Override = false;
            yield return Into(closeZones[closeZones.Length / 2]);
            Assert.AreNotSame(close, d.Current, "not back when the fight ends");
            hybrid.GetComponent<Health>().Kill();
            yield return new WaitForSeconds(0.5f);
            yield return Into(closeZones[0]);
            Assert.AreNotSame(close, d.Current, "not back after she dies");
            Room w11 = Room.Of("W11");
            yield return GoTo(w11.Centre, 0f, 0.8f);
            Assert.AreEqual("W11", RoomTracker.CurrentId, "Lucy left W16");
            yield return Into(closeZones[closeZones.Length - 1]);
            Assert.AreEqual("W16", RoomTracker.CurrentId, "Lucy is back in W16");
            Debug.Log($"[Round673Tests] back in W16 after the fight, the death and a visit to W11: {d.CurrentName}");
            Assert.AreNotSame(close, d.Current, "not back when Lucy leaves and returns");
            GlorifiedBody.UI.CombatState.Override = null;
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotSame(close, d.Current, "not back with the game's own combat state");
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator L48AndL49_LieOnTheSiteDeskOfU1_AndCanBeRead()
        {
            ItemPickup Get(string name) => UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.name == name);
            ItemPickup l48 = Get("L48_Cold_Register"), l49 = Get("L49_Unit_One_Review"), l23 = Get("L23_Growth_Study");
            Assert.IsNotNull(l48, "L48");
            Assert.IsNotNull(l49, "L49");
            Assert.IsNotNull(l23, "L23");
            Transform desk = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Look_U1_Site_Desk");
            Assert.IsNotNull(desk, "the site desk");
            Bounds db = new Bounds(desk.position, Vector3.zero);
            foreach (Renderer r in desk.GetComponentsInChildren<Renderer>()) db.Encapsulate(r.bounds);
            foreach ((ItemPickup p, string id, string title) in new[] { (l48, "l48_cold_register", "THE REGISTER OF TRANSFERS"), (l49, "l49_unit_one_review", "S.A.'S MEMO") })
            {
                Assert.AreEqual("U1", p.GetComponentInParent<Room>(true).id, p.name + " is in U1");
                Assert.AreEqual(id, p.item.itemId);
                Assert.AreEqual(title, p.item.displayName);
                Assert.AreEqual(ItemKind.Log, p.item.kind, p.name + " is a log");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.item.logText), p.name + " has words (the final words of round 678, from DEMO_PLAN §8)");
                Assert.IsNotNull(p.transform.Find("Look"), p.name + " shows its look (Act1Logs)");
                if (p == l49) Assert.IsNotNull(p.transform.Find("Sleeve"), "the memo lies in a plastic sleeve (round 678)");
                Vector3 at = p.transform.position;
                Assert.IsTrue(at.x > db.min.x && at.x < db.max.x && at.z > db.min.z && at.z < db.max.z, p.name + " is over the desk");
                Assert.That(at.y, Is.InRange(db.max.y - 0.05f, db.max.y + 0.15f), p.name + " lies on the desk's top");
                Debug.Log($"[Round673Tests] {p.name}: '{p.item.displayName}', {p.item.logText.Length} characters, {Vector3.Distance(at, l23.transform.position):0.00} m from L23");
            }
            Assert.Less(Vector3.Distance(desk.position, l23.transform.position), 3.5f, "the desk stands by the empty rack and L23");

            // She reads them: in front of the desk, the Interact key's focus is one of them, and both go to her logs.
            Room u1 = Room.Of("U1");
            Vector3 toRoom = u1.Centre - db.center;
            Vector3 face = Mathf.Abs(toRoom.x) > Mathf.Abs(toRoom.z) ? new Vector3(Mathf.Sign(toRoom.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toRoom.z));
            Vector3 stand = new Vector3(db.center.x, u1.BaseY, db.center.z) + face * (Mathf.Abs(Vector3.Dot(db.extents, new Vector3(Mathf.Abs(face.x), 0f, Mathf.Abs(face.z)))) + 0.45f);
            yield return GoTo(stand, Quaternion.LookRotation(-face).eulerAngles.y, 0.8f);
            Assert.AreEqual("U1", RoomTracker.CurrentId, "she is in U1");
            Interactor hand = lucy.GetComponent<Interactor>();
            Interactable focus = hand.FindFocus();
            Debug.Log($"[Round673Tests] in front of the desk at {lucy.transform.position:F2}: the focus {(focus != null ? focus.name : "none")}");
            Assert.IsTrue(focus == l48 || focus == l49, "the Interact key reaches the logs on the desk");
            Assert.AreEqual("taken:l48_cold_register", l48.Confirm(hand));
            Assert.AreEqual("taken:l49_unit_one_review", l49.Confirm(hand));
            yield return null;
            Assert.IsTrue(hand.Inventory.Has("l48_cold_register") && hand.Inventory.Has("l49_unit_one_review"), "both are in her logs");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
