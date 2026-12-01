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
using GlorifiedBody.Cameras;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The faults of Bruno's play of 2026-11-30 in the saved Act1 scene (Editor/Act1/Act1PlayFixes): the W14 TV on the wall, the lit window
    /// of the stock microwaves, the wall notes as log pickups, the SHORT capsules on the way. The walk into W14 that starts the show is in
    /// DemoTests.TheW14Tv_PlaysWhenSheWalksIn_InteractWatchesTheRest_HerTextComesAtTheEnd.
    /// </summary>
    public class Act1PlayFixesTests
    {
        private const string World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_playfix_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheW14Tv_HangsOnTheWall_ACameraSeesIt_SheCanStandInFrontOfIt_NoTable()
        {
            // Bruno, round 553: "the tv should also be mounted onto the wall".
            yield return LoadWorld();
            Room w14 = Room.Of("W14");
            InWorldScreen tv = w14.GetComponentsInChildren<InWorldScreen>(true).Single();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Renderer face = tv.faces[0];
            Vector3 front = -tv.transform.forward, c = face.bounds.center;
            float height = c.y - w14.BaseY;
            Debug.Log($"[Act1PlayFixesTests] the W14 screen at {c}, {height:0.00} m over the floor, front {front}");
            Assert.That(height, Is.InRange(1.55f, 1.85f), "the screen centre at 1.6 to 1.8 m");
            // On a wall: a ray back from the screen meets a wall within 0.3 m behind the TV's back.
            Transform tvModel = tv.transform.Find("Tv_0_0_Model");
            Assert.IsNotNull(tvModel, "the stock flat TV");
            Bounds tvBox = Shown(tvModel);
            float depth = Mathf.Abs(Vector3.Dot(tvBox.size, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z))));
            Assert.Less(depth, 0.15f, "a flat TV, no legs");
            Vector3 back = c - front * (depth + 0.02f);
            Assert.IsTrue(Physics.Raycast(back, -front, out RaycastHit wall, 0.3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore), "a wall behind it");
            Assert.IsNull(wall.collider.GetComponentInParent<InWorldScreen>(), "the wall, not the TV itself");
            Assert.Greater(Vector3.Dot(front, w14.Centre - c), 0f, "it faces into the room");
            Assert.IsNull(w14.transform.Find("[Props]/TV_Table"), "no table");
            Assert.IsNull(w14.transform.Find("[Props]/TV_Table_Model"), "no table model");
            // She can stand in front of it, and the Interact key reaches it from there.
            Vector3 stand = new Vector3(c.x, w14.BaseY, c.z) + front * 1.2f;
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(stand, out UnityEngine.AI.NavMeshHit hit, 0.3f, UnityEngine.AI.NavMesh.AllAreas), "the floor in front of it");
            Assert.LessOrEqual(Vector3.Distance(new Vector3(hit.position.x, 0f, hit.position.z), new Vector3(tv.Point.x, 0f, tv.Point.z)), tv.range, "the key reaches it from there");
            // A camera of W14 has it in its frame, with nothing in the way.
            var seen = new List<string>();
            foreach (FixedCamera cam in w14.GetComponentsInChildren<FixedCamera>(true))
            {
                if (!InFrame(cam, c, 0.05f)) continue;
                Vector3 to = c + front * 0.06f;
                if (Physics.Linecast(cam.transform.position, to, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                if (Vector3.Dot(front, (cam.transform.position - c).normalized) < 0.25f) continue; // not edge on
                seen.Add(cam.name);
            }
            Debug.Log($"[Act1PlayFixesTests] the W14 TV is seen by: {string.Join(", ", seen)}");
            Assert.IsNotEmpty(seen, "a camera of W14 sees the screen");
        }

        [UnityTest]
        public IEnumerator TheMicrowaves_LightTheWindowOfTheStockModel_WithNoGreyboxCube()
        {
            // Bruno, round 553: "microwave still shows placeholder microwave when interacted with".
            yield return LoadWorld();
            Interactor hands = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            var failures = new List<string>();
            string[] greybox = { "Body", "Window", "Panel", "Light", "Lunch_Box" };
            foreach (string id in new[] { "W15", "G10", "G11" })
            {
                Fixture micro = Room.Of(id).GetComponentsInChildren<Fixture>(true).Single(f => f.kind == Fixture.Kind.Microwave);
                Transform model = micro.transform.Find("microwave_Model");
                if (model == null) { failures.Add(id + ": no stock model"); continue; }
                StandBefore(hands.gameObject, Room.Of(id), micro);
                yield return null;
                yield return null;
                micro.runSeconds = 1f;
                Assert.AreEqual("fixture:microwave", micro.Confirm(hands));
                yield return null;
                if (!micro.shown.activeInHierarchy) failures.Add(id + ": the glow is off while it runs");
                foreach (Renderer r in micro.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r.transform.IsChildOf(model)) continue;
                    if (r.name != Act1Glow) failures.Add($"{id}: {r.name} shows while it runs");
                    if (greybox.Contains(r.name)) failures.Add($"{id}: the greybox {r.name} shows");
                }
                Transform glow = micro.shown.transform.Find(Act1Glow);
                if (glow == null) { failures.Add(id + ": no lit window"); continue; }
                Bounds m = Shown(model);
                m.Expand(0.02f);
                Bounds g = glow.GetComponent<Renderer>().bounds;
                if (!m.Contains(g.min) || !m.Contains(g.max)) failures.Add($"{id}: the lit window {g} leaves the model {m}");
                Light lamp = micro.shown.GetComponentInChildren<Light>();
                if (lamp == null || !lamp.enabled) failures.Add(id + ": no warm light");
                yield return new WaitForSeconds(1.6f);
                if (micro.shown.activeSelf) failures.Add(id + ": the glow stays on after the ding");
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        [UnityTest]
        public IEnumerator TheCoffeeMachines_PourIntoAMug_TheStreamTheCoffeeTheLamp_NoGreyboxPart_TheMugComesBackEmpty()
        {
            // Round 553, Bruno: "add an animation to the cofee machine as well".
            yield return LoadWorld();
            Interactor hands = GameObject.FindGameObjectWithTag("Player").GetComponent<Interactor>();
            var failures = new List<string>();
            string[] greybox = { "Body", "Spout", "Tray", "Button", "Wall_N", "Wall_S", "Wall_E", "Wall_W", "Bottom", "Coffee" };
            foreach (string id in new[] { "W15", "G10", "G11" })
            {
                Fixture coffee = Room.Of(id).GetComponentsInChildren<Fixture>(true).Single(f => f.kind == Fixture.Kind.Coffee);
                if (coffee.transform.Find("coffee_maker_Model") == null) { failures.Add(id + ": no stock coffee maker"); continue; }
                if (coffee.stream == null || coffee.runLight == null || coffee.steam == null || coffee.moving == null) { failures.Add($"{id}: stream {coffee.stream != null}, lamp {coffee.runLight != null}, steam {coffee.steam != null}, fill {coffee.moving != null}"); continue; }
                if (coffee.shown.transform.Find("Mug_Model") == null) failures.Add(id + ": no mug");
                StandBefore(hands.gameObject, Room.Of(id), coffee);
                yield return null;
                yield return null;
                float empty = coffee.moving.localScale.y;
                if (coffee.runLight.activeInHierarchy) failures.Add(id + ": the lamp is on before it runs");
                Assert.AreEqual("fixture:coffee", coffee.Confirm(hands));
                yield return new WaitForSeconds(1.2f);
                if (!coffee.stream.activeInHierarchy) failures.Add(id + ": no stream while it pours");
                if (!coffee.runLight.activeInHierarchy) failures.Add(id + ": the lamp is off while it runs");
                if (coffee.moving.localScale.y <= empty + 0.001f) failures.Add(id + ": the coffee does not rise");
                foreach (Renderer r in coffee.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && greybox.Contains(r.name)) failures.Add($"{id}: the greybox {r.name} shows");
                // The coffee stays inside the mug: its disc is narrower than the mug and under its rim.
                Bounds mug = Shown(coffee.shown.transform.Find("Mug_Model")), fill = Shown(coffee.moving);
                if (fill.size.x > mug.size.x || fill.size.z > mug.size.z || fill.max.y > mug.max.y + 0.001f) failures.Add($"{id}: the coffee {fill} leaves the mug {mug}");
                yield return WaitUntil(() => !coffee.stream.activeSelf, Fixture.FillSeconds + 1f);
                yield return new WaitForSeconds(0.4f);
                if (!coffee.steam.isPlaying) failures.Add(id + ": no steam over the full mug");
                yield return WaitUntil(() => !coffee.Running, Fixture.FillSeconds + Fixture.DrinkSeconds + 3f);
                if (coffee.Running) { failures.Add(id + ": it does not end"); continue; }
                if (coffee.runLight.activeInHierarchy) failures.Add(id + ": the lamp stays on after");
                if (Mathf.Abs(coffee.moving.localScale.y - empty) > 0.001f) failures.Add(id + ": the mug is not empty again");
                if (!coffee.shown.activeSelf) failures.Add(id + ": the mug does not come back");
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        private const string Act1Glow = "Window_Glow";

        private static readonly (string pickup, string room, string itemId, string sign)[] Notes =
        {
            ("Note_W15_Handbook", "W15", "note_w15_handbook", "Sign_Handbook"),
            ("Note_W15_Pizza", "W15", "note_w15_pizza", "Sign_Leftovers"),
            ("Note_G8_IT", "G8", "note_g8_it", "IT_Note"),
            ("Note_G16_Riser", "G16", "note_g16_riser", "Sign_Riser_Note"),
        };

        [UnityTest]
        public IEnumerator TheWallNotes_AreLogPickups_WithTheWordsOfTheirPaper_TheSignsWithTextAreReadInPlace_ThePlatesStayPlain()
        {
            // Bruno, round 553: "notes on wall should also be readable ... and then it is saved like a note"; "signs like the halon warning
            // should not be collectable".
            yield return LoadWorld();
            var failures = new List<string>();
            foreach ((string name, string room, string itemId, string sign) in Notes)
            {
                Room r = Room.Of(room);
                ItemPickup p = r.GetComponentsInChildren<ItemPickup>(true).FirstOrDefault(x => x.name == name);
                if (p == null) { failures.Add($"{room}: no {name}"); continue; }
                if (p.item == null || p.item.itemId != itemId) failures.Add($"{name}: item {p.item?.itemId}, not {itemId}");
                else if (p.item.kind != ItemKind.Log) failures.Add($"{name}: a {p.item.kind}, not a log");
                else if (string.IsNullOrWhiteSpace(p.item.logText)) failures.Add($"{name}: no words");
                SignWords paper = p.GetComponentsInChildren<SignWords>(true).FirstOrDefault(s => s.name == sign);
                if (paper == null) failures.Add($"{name}: its paper {sign} is not on it");
                else if (!string.IsNullOrEmpty(paper.words) && p.item != null && p.item.logText != paper.words) failures.Add($"{name}: the log says '{p.item.logText}', the paper '{paper.words}'");
                if (paper != null && paper.GetComponentsInChildren<Renderer>(false).Length == 0) failures.Add($"{name}: the paper does not show");
                if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.transform.position.x, r.BaseY, p.transform.position.z), out _, p.range + 0.3f, UnityEngine.AI.NavMesh.AllAreas)) failures.Add($"{name}: out of her reach");
            }
            // No other renderer within 10 cm in front of the page of a paper log of W15 (L21, L26, the notes): the closeup sees the page alone.
            // She stands in W15 first, so the room cull shows its renderers (a renderer that is off then is off by design).
            GameObject her = GameObject.FindGameObjectWithTag("Player");
            Room w15 = Room.Of("W15");
            her.GetComponent<TankController>().Teleport(new Vector3(w15.Centre.x, w15.BaseY, w15.Centre.z - 1f), 0f);
            yield return WaitUntil(() => RoomTracker.CurrentId == "W15", 3f);
            yield return null;
            foreach (ItemPickup p in Room.Of("W15").GetComponentsInChildren<ItemPickup>(true).Where(x => x.item != null && x.item.kind == ItemKind.Log))
                foreach (string blocker in InFrontOfPage(p))
                    failures.Add($"{p.name}: {blocker} within 10 cm in front of its page");
            // The printed signs: never a pickup.
            foreach (SignWords s in UnityEngine.Object.FindObjectsByType<SignWords>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool note = Notes.Any(n => n.sign == s.name);
                bool pickup = s.GetComponentInParent<ItemPickup>(true) != null;
                if (pickup && !note) failures.Add($"{s.name}: a sign in a pickup");
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));

            // One taken: the log in her logs, read like the other paper logs; the paper stays on the wall (the reader of round 553).
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Interactor hands = lucy.GetComponent<Interactor>();
            ItemPickup handbook = Room.Of("W15").GetComponentsInChildren<ItemPickup>(true).First(x => x.name == "Note_W15_Handbook");
            Assert.IsTrue(handbook.IsPaperLog, "a paper log: its page is the face of the sign");
            StringAssert.StartsWith("taken:note_w15_handbook", handbook.Confirm(hands));
            Assert.IsTrue(lucy.GetComponent<ItemInventory>().Has("note_w15_handbook"), "in her logs");
            yield return null;
            Assert.IsTrue(Room.Of("W15").GetComponentsInChildren<SignWords>(true).Any(x => x.name == "Sign_Handbook"), "the page stays on the wall");

            // Round 553: the signs with reading text are read in place, never kept; the short plates stay plain.
            var readFails = new List<string>();
            foreach (string name in new[] { "Sign_Halon_Danger", "Sign_Lockout", "Sign_Halon_Abort", "Sign_Halon_Hand", "Sign_Lodge_Closed" })
            {
                SignWords s = UnityEngine.Object.FindObjectsByType<SignWords>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == name);
                if (s == null) { readFails.Add(name + ": none"); continue; }
                ReadableSign read = s.GetComponent<ReadableSign>();
                if (read == null) { readFails.Add(name + ": not readable"); continue; }
                if (read.words != s.words) readFails.Add($"{name}: reads '{read.words}', the sign says '{s.words}'");
                if (read.Page == null) readFails.Add(name + ": no page for the closeup");
                if (read.Gives != null) readFails.Add(name + ": gives an item");
            }
            foreach (SignWords s in UnityEngine.Object.FindObjectsByType<SignWords>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if ((s.name == "Sign_Wash" || s.name == "Sign_Banner" || s.name == "Sign_Name" || s.name == "Sign_Code") && s.GetComponent<ReadableSign>() != null) readFails.Add($"{s.name}: a short plate is readable");
            Assert.IsEmpty(readFails, string.Join("; ", readFails));
        }

        [UnityTest]
        public IEnumerator TheShortCapsules_LieOnTheWayOfTheWardAndThePublicFloor_NoneInTheHold_EachInTheFrameOfACamera()
        {
            // Bruno, round 553: "we need to add some short pills through the level". DEMO_PLAN §2.2: no SHORT capsule in the Hold.
            yield return LoadWorld();
            var failures = new List<string>();
            var found = new List<string>();
            foreach (ItemPickup p in UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p.item == null || p.item.kind != ItemKind.Drug || p.item.drugType != DrugType.Red) continue;
                Room r = Room.At(p.transform.position);
                if (r == null) { failures.Add(p.name + ": in no room"); continue; }
                found.Add($"{p.name} ({r.id})");
                if (r.id.StartsWith("H")) failures.Add($"{p.name}: in the Hold ({r.id})");
                if (p.transform.Find("Look") == null) failures.Add(p.name + ": no capsule model");
                if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.transform.position.x, r.BaseY, p.transform.position.z), out _, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) failures.Add(p.name + ": off the floor she walks");
                bool seen = false;
                foreach (FixedCamera cam in r.GetComponentsInChildren<FixedCamera>(true))
                {
                    if (!InFrame(cam, p.transform.position, 0.02f)) continue;
                    if (Physics.Linecast(cam.transform.position, p.transform.position + Vector3.up * 0.05f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                    seen = true;
                    break;
                }
                if (!seen) failures.Add($"{p.name}: no camera of {r.id} sees it");
            }
            Debug.Log($"[Act1PlayFixesTests] SHORT capsules: {string.Join(", ", found)}");
            Assert.IsEmpty(failures, string.Join("; ", failures));
            Assert.That(found.Count, Is.InRange(4, 5), "4 to 5 SHORT capsules: " + string.Join(", ", found));
        }

        /// <summary>A point in the frame of a fixed camera (a pose with a vertical field of view; the game frame is 16:9), the margin a share of the half frame.</summary>
        private static bool InFrame(FixedCamera cam, Vector3 point, float margin)
        {
            Vector3 local = Quaternion.Inverse(cam.transform.rotation) * (point - cam.transform.position);
            if (local.z <= 0.1f) return false;
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;
            return Mathf.Abs(local.x / (local.z * tanH)) < 1f - margin && Mathf.Abs(local.y / (local.z * tanV)) < 1f - margin;
        }

        /// <summary>
        /// The renderers (not of the pickup itself) whose box meets the slab 10 cm deep in front of the page of a paper log (the page box
        /// grown 1 cm at its edges, from 2 mm off its front, on the side that looks into its room).
        /// </summary>
        private static List<string> InFrontOfPage(ItemPickup p)
        {
            var found = new List<string>();
            Transform look = p.transform.Find("Look");
            if (look == null) return found;
            Bounds page = Shown(look);
            Room room = p.GetComponentInParent<Room>();
            Vector3 thin = page.size;
            Vector3 normal = thin.x <= thin.y && thin.x <= thin.z ? Vector3.right : thin.z <= thin.y ? Vector3.forward : Vector3.up;
            if (room != null && Vector3.Dot(normal, room.Centre - page.center) < 0f) normal = -normal;
            Vector3 axis = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            float half = Vector3.Dot(page.extents, axis);
            Vector3 size = page.size + Vector3.one * 0.02f;
            size = size - Vector3.Scale(size, axis) + axis * 0.1f; // 10 cm deep, from 2 mm off the page front
            Bounds slab = new Bounds(page.center + normal * (half + 0.002f + 0.05f), size);
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(p.transform) || r is ParticleSystemRenderer) continue;
                if (r.GetComponentInParent<Canvas>() != null) continue;
                if (!r.enabled) continue;
                if (r.bounds.Intersects(slab)) found.Add($"{r.name} ({r.GetType().Name}, {(r.enabled ? "on" : "off")}, {r.bounds.center})");
            }
            return found;
        }

        /// <summary>The bounds of the active renderers under the thing (the room cull turns renderers off and on: not read here).</summary>
        private static Bounds Shown(Transform t)
        {
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>Lucy 0.9 m in front of the fixture (its forward is the way it faces), looking at it (as FloorplanV2Tests).</summary>
        private static void StandBefore(GameObject lucy, Room room, Fixture fixture)
        {
            Vector3 at = fixture.transform.position + fixture.transform.forward * 0.9f;
            at.y = room.BaseY;
            float yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(fixture.Point - at, Vector3.up)).eulerAngles.y;
            lucy.GetComponent<TankController>().Teleport(at, yaw);
        }

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 120f); // the loading screen's preloads take 30 s and more
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
