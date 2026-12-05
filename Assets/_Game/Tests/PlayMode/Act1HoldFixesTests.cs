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
    /// The faults of Bruno's play of 2026-12-04 in the saved Act1 scene (Editor/Act1/Act1HoldFixes): the airlock's signs big, on its glass door
    /// or its glass, in the cell; the floor sign on the glass floor; the airlock's reader takes the card; every card reader is the stock
    /// keypad with an LED; every pickup is unlit, as the crates.
    /// </summary>
    public class Act1HoldFixesTests
    {
        private const string World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_holdfix_tests");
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

        [UnityTest, Timeout(600000)] // the load of Act1 takes 30 s, and up to 160 s on a busy PC
        public IEnumerator TheAirlockSigns_AreBig_OnTheGlassDoorOrTheGlass_InsideTheCell_InTheFrame()
        {
            // Bruno, 2026-12-04: "they are behind/below the glass and some are going over the wall and floating", then "make the signs bigger
            // if possible". SECURITY CARD REQUIRED and SEALED ride the glass door, inside the ring's opening; the tube warning is on the north panel.
            yield return LoadWorld();
            Room h5 = Room.Of("H5");
            const float w = 0.15f;
            float glass = h5.transform.position.x + h5.rect.x + w;
            float z0 = h5.transform.position.z + h5.rect.y + w, z1 = h5.transform.position.z + h5.rect.w - w;
            Bounds ring = Find(h5, "Round_Door_Ring").GetComponent<Renderer>().bounds;
            float rOut = ring.extents.y, rIn = ring.extents.y - ring.size.x;
            LockedDoor door = h5.GetComponentsInChildren<LockedDoor>(true).Single(d => d.name == "Door_HT");
            Bounds leaf = door.leaf.GetComponent<Renderer>().bounds;
            FixedCamera view = h5.GetComponentsInChildren<FixedCamera>(true).OrderByDescending(c => Vector3.Dot(c.transform.forward, Vector3.left)).First();
            Camera cam = new GameObject("Test_View").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            cam.fieldOfView = view.fieldOfView;
            cam.aspect = 16f / 9f;
            var fails = new List<string>();
            // The sign, its least width (before: 0.80, 0.73, 0.63 m), and whether it rides the door.
            foreach ((string n, float least, bool onDoor) in new[] { ("Sign_Card_Door", 1.2f, true), ("Sign_Tube_Warning", 0.73f, false), ("Sign_Sealed", 0.9f, true) })
            {
                Transform sign = Find(h5, n);
                if (sign == null) { fails.Add(n + ": not found"); continue; }
                bool was = sign.gameObject.activeSelf;
                sign.gameObject.SetActive(true); // the SEALED sign shows in the lockdown only (its FlagGate): measured in this frame
                Bounds b = Shown(sign);
                sign.gameObject.SetActive(was);
                if (b.size.z < least) fails.Add($"{n}: {b.size.z:0.00} m wide, less than {least:0.00}");
                if (b.max.y > h5.BaseY + 2.84f || b.min.y < h5.BaseY + 0.9f) fails.Add($"{n}: y {b.min.y:0.00} to {b.max.y:0.00}");
                float back = onDoor ? leaf.max.x : glass;
                if (b.min.x < back - 0.001f || b.min.x > back + 0.01f) fails.Add($"{n}: its back {b.min.x - back:0.000} m from the {(onDoor ? "door's" : "wall's")} glass");
                Vector2[] corners = { new Vector2(b.min.z, b.min.y), new Vector2(b.min.z, b.max.y), new Vector2(b.max.z, b.min.y), new Vector2(b.max.z, b.max.y) };
                Vector2 rc = new Vector2(ring.center.z, ring.center.y);
                if (onDoor)
                {
                    if (!sign.IsChildOf(door.leaf)) fails.Add($"{n}: not on the door's leaf (it stays when the door opens)");
                    if (b.min.z < leaf.min.z + 0.1f || b.max.z > leaf.max.z - 0.1f) fails.Add($"{n}: z {b.min.z:0.00} to {b.max.z:0.00} under the casings (leaf {leaf.min.z:0.00} to {leaf.max.z:0.00})");
                    foreach (Vector2 c in corners)
                        if ((c - rc).magnitude > rIn) { fails.Add($"{n}: a corner {(c - rc).magnitude:0.00} m from the ring's centre, under the ring (opening {rIn:0.00})"); break; }
                }
                else
                {
                    if (b.min.z < z0 || b.max.z > z1) fails.Add($"{n}: z {b.min.z:0.00} to {b.max.z:0.00} is out of the cell ({z0:0.00} to {z1:0.00})");
                    float nz = Mathf.Clamp(rc.x, b.min.z, b.max.z), ny = Mathf.Clamp(rc.y, b.min.y, b.max.y);
                    if ((new Vector2(nz, ny) - rc).magnitude < rOut) fails.Add($"{n}: under the ring");
                }
                foreach (Vector2 c in corners)
                {
                    Vector3 v = cam.WorldToViewportPoint(new Vector3(b.max.x, c.y, c.x));
                    if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) { fails.Add($"{n}: a corner out of the frame of {view.name} ({v.x:0.00}, {v.y:0.00})"); break; }
                }
                Debug.Log($"[Act1HoldFixesTests] {n}: {b.size.z:0.00} x {b.size.y:0.00} m, z {b.min.z:0.00} to {b.max.z:0.00}, y {b.min.y:0.00} to {b.max.y:0.00}, {b.min.x - back:0.000} m off its glass");
            }
            UnityEngine.Object.Destroy(cam.gameObject);
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        [UnityTest, Timeout(600000)] // the load of Act1 takes 30 s, and up to 160 s on a busy PC
        public IEnumerator TheDoorSigns_Hide_WhenTheCardOpensTheDoor()
        {
            // Bruno, 2026-12-04: "they disappear when it is unlocked right? otherwise they'll just keep floating in mid-air". The open leaf
            // slides into the wall, but no wall box holds the signs whole (z 37.15 to 38.85 at the end of the slide): their gate hides them.
            yield return LoadWorld();
            Room h5 = Room.Of("H5");
            LockedDoor door = h5.GetComponentsInChildren<LockedDoor>(true).Single(d => d.name == "Door_HT");
            Transform card = Find(h5, "Sign_Card_Door"), sealedSign = Find(h5, "Sign_Sealed");
            Assert.IsTrue(card.gameObject.activeInHierarchy, "SECURITY CARD REQUIRED shows on the shut door");
            door.Open();
            yield return null;
            yield return null;
            Assert.IsFalse(card.gameObject.activeInHierarchy, "SECURITY CARD REQUIRED hides when the card opens the door");
            Assert.IsFalse(sealedSign.gameObject.activeInHierarchy, "SEALED hides when the card opens the door");
            yield return new WaitForSeconds(door.openSeconds + 0.2f);
            Assert.IsFalse(card.gameObject.activeInHierarchy || sealedSign.gameObject.activeInHierarchy, "the signs stay hidden at the end of the slide");
            Debug.Log($"[Act1HoldFixesTests] open door: the signs hide, the leaf at z {door.leaf.position.z:0.00}");
        }

        [UnityTest, Timeout(600000)] // the load of Act1 takes 30 s, and up to 160 s on a busy PC
        public IEnumerator TheFloorSign_LiesOnTheGlassFloor_NoFrameBarOverIt()
        {
            // Bruno, 2026-12-04: "also the 100ft drop placard is also behind the glass".
            yield return LoadWorld();
            Room h5 = Room.Of("H5");
            Renderer face = Find(h5, "Sign_Gap").Find("Face").GetComponent<Renderer>();
            Bounds glass = Find(h5, "Glass_Floor").GetComponent<Renderer>().bounds, f = face.bounds;
            float over = f.center.y - glass.max.y;
            Debug.Log($"[Act1HoldFixesTests] the floor sign: {over * 1000f:0.0} mm over the glass floor");
            Assert.That(over, Is.InRange(0.0005f, 0.004f), "the floor sign lies on the glass, not under it");
            var bars = h5.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Floor_Frame_") && r.enabled && r.gameObject.activeInHierarchy).ToList();
            Assert.Greater(bars.Count, 0, "the floor frame is there");
            foreach (Renderer bar in bars)
            {
                Bounds b = bar.bounds;
                bool crosses = b.max.x > f.min.x + 0.005f && b.min.x < f.max.x - 0.005f && b.max.z > f.min.z + 0.005f && b.min.z < f.max.z - 0.005f;
                Assert.IsFalse(crosses && b.max.y > f.center.y, $"{bar.name} lies over the floor sign");
            }
        }

        [UnityTest, Timeout(600000)] // the load of Act1 takes 30 s, and up to 160 s on a busy PC
        public IEnumerator TheAirlockReader_TakesTheCard_InFrontOfIt_WithTheGurneyBesideHer_ThenTurnsGreen()
        {
            // Bruno, 2026-12-04: "have card reader accept card of hold tube (as of now I need to be in the center of the tube to see prompt)".
            yield return LoadWorld();
            Room h5 = Room.Of("H5");
            LockedDoor door = h5.GetComponentsInChildren<LockedDoor>(true).Single(d => d.name == "Door_HT");
            Transform reader = Find(h5, "Card_Reader_Airlock");
            Assert.AreEqual(reader, door.point, "the key reaches the door at its reader");
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsTrue(lucy.GetComponent<ItemInventory>().TryAdd(ItemDefinition.Find("security_card")), "she has the security card");
            // She stands 0.8 m in front of the reader, facing it; the gurney stands beside her, nearer to her than the reader.
            Vector3 stand = new Vector3(reader.position.x + 0.8f, h5.BaseY, reader.position.z + 0.2f);
            lucy.GetComponent<TankController>().Teleport(stand, 270f);
            HoldSoftlock gurney = UnityEngine.Object.FindObjectsByType<HoldSoftlock>(FindObjectsSortMode.None).FirstOrDefault();
            Assert.IsNotNull(gurney, "the gurney of the Hold");
            Rigidbody body = gurney.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;
            gurney.transform.position = stand + new Vector3(-0.45f, 0f, 0.45f); // in her cone, nearer than the reader
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Interactor her = lucy.GetComponent<Interactor>();
            Interactable focus = her.FindFocus();
            Debug.Log($"[Act1HoldFixesTests] she stands at {lucy.transform.position}, the reader at {reader.position}, the gurney at {gurney.transform.position}: the focus is {(focus != null ? focus.name : "none")}");
            Assert.AreEqual(door, focus, "the reader takes the key, not the gurney");
            Assert.AreEqual(InteractKind.Ask, door.KindFor(her));
            Assert.AreEqual("Use the security card?", door.TextFor(her));
            // In the doorway, away from the reader (1.9 m), the key no longer reaches the door.
            lucy.GetComponent<TankController>().Teleport(new Vector3(door.transform.position.x + 0.6f, h5.BaseY, door.transform.position.z), 270f);
            gurney.transform.position = stand + new Vector3(2f, 0f, 2f);
            Physics.SyncTransforms();
            yield return null;
            Assert.AreNotEqual(door, her.FindFocus(), "the door is opened at its reader only");
            // The reader is red, the card opens the door, the reader turns green.
            Renderer led = door.reader;
            Assert.IsNotNull(led, "the door has its LED");
            SameColour(LockedDoor.ReaderRed, BaseColour(led), "red before the card");
            Assert.AreEqual("opened:Door_HT", door.Confirm(her));
            yield return null;
            Assert.IsTrue(door.IsOpen);
            SameColour(LockedDoor.ReaderGreen, BaseColour(led), "green after the card");
            if (body != null) body.isKinematic = false;
        }

        [UnityTest, Timeout(600000)] // the load of Act1 takes 30 s, and up to 160 s on a busy PC
        public IEnumerator EveryCardReader_IsTheStockKeypad_OnItsWall_WithAnLed()
        {
            // Bruno, 2026-12-04: "have card readers be final object".
            yield return LoadWorld();
            Transform[] boxes = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("Card_Reader_") && !t.name.EndsWith("_Model") && !t.name.EndsWith("_Led")).ToArray();
            Assert.GreaterOrEqual(boxes.Length, 5, "the airlock, W3, two at W10, S1");
            var fails = new List<string>();
            foreach (Transform box in boxes)
            {
                Transform model = box.parent.Find(box.name + "_Model"), led = box.parent.Find(box.name + "_Led");
                if (box.GetComponent<Renderer>().enabled) fails.Add(box.name + ": the placeholder box still shows");
                if (model == null || !model.GetComponentsInChildren<Renderer>(true).Any()) { fails.Add(box.name + ": no keypad"); continue; }
                if (led == null) { fails.Add(box.name + ": no LED"); continue; }
                Bounds b = Shown(model);
                if (b.size.y < 0.15f || b.size.y > 0.35f) fails.Add($"{box.name}: the keypad is {b.size.y:0.00} m tall");
                if (Vector3.Distance(b.center, box.position) > 0.08f) fails.Add($"{box.name}: the keypad is {Vector3.Distance(b.center, box.position):0.00} m from the reader's place");
                // Its back on a wall: a solid within 6 cm behind its face.
                Vector3 face = model.forward;
                bool wall = Physics.RaycastAll(b.center, -face, 0.08f, ~0, QueryTriggerInteraction.Ignore).Any(h => h.collider.transform != box && !h.collider.transform.IsChildOf(model));
                if (!wall) fails.Add(box.name + ": no wall behind it");
            }
            foreach (LockedDoor d in UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d.reader != null))
                if (!d.reader.name.EndsWith("_Led")) fails.Add($"{d.name}: its reader colour is on {d.reader.name}, not the LED");
            Debug.Log($"[Act1HoldFixesTests] {boxes.Length} card readers: {string.Join(", ", boxes.Select(b => b.name))}; {fails.Count} faults");
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        [UnityTest, Timeout(600000)] // the load of Act1 takes 30 s, and up to 160 s on a busy PC
        public IEnumerator EveryPickup_IsUnlit_AsTheCrates_ScreensExcepted()
        {
            // Bruno, 2026-12-04: "the interactable objects should have no lighting, just like the physics objects; that way they're always
            // visible and clearly demarcated no matter what happens".
            yield return LoadWorld();
            var lit = new List<string>();
            int pickups = 0, slots = 0;
            foreach (ItemPickup p in UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                pickups++;
                foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled || !Placeholder(r, p))) // a hidden placeholder (the card's box, a note's slab) never shows
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null || m.shader == null || m.name.ToLowerInvariant().Contains("screen") || m.shader.name.StartsWith("TextMeshPro")) continue;
                        slots++;
                        if (m.shader.name != "Universal Render Pipeline/Unlit") lit.Add($"{p.name}/{r.name}: {m.name} ({m.shader.name})");
                    }
            }
            Debug.Log($"[Act1HoldFixesTests] {pickups} pickups, {slots} material slots, {lit.Count} lit" + (lit.Count > 0 ? ":\n" + string.Join("\n", lit) : ""));
            Assert.Greater(pickups, 30);
            Assert.IsEmpty(lit, string.Join("\n", lit));
        }

        // ── Helpers ──────────────────────────────────────────────────

        /// <summary>A placeholder the build hid for good: the pickup's own box, the slab of a sign (the room cull hides others for a time).</summary>
        private static bool Placeholder(Renderer r, Component owner) =>
            r.gameObject == owner.gameObject || (r.sharedMaterial != null && r.sharedMaterial.name == "GB_Unlit_sign_plate");

        private static void SameColour(Color want, Color got, string what) =>
            Assert.Less(Mathf.Max(Mathf.Abs(want.r - got.r), Mathf.Abs(want.g - got.g), Mathf.Abs(want.b - got.b)), 0.01f, $"{what}: {got}");

        private static Color BaseColour(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.isEmpty ? r.sharedMaterial.GetColor("_BaseColor") : block.GetColor("_BaseColor");
        }

        private static Transform Find(Component root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static Bounds Shown(Transform t)
        {
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                // Every renderer, on or off (the room cull turns renderers off in play), but the slab the build hid for good.
                if (!r.gameObject.activeInHierarchy || r.bounds.size.sqrMagnitude < 1e-8f || (!r.enabled && Placeholder(r, t))) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(t.position, Vector3.zero);
            return b;
        }

        private static IEnumerator LoadWorld()
        {
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f); // the loading screen's preloads take 30 s, and up to 140 s on a busy PC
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
