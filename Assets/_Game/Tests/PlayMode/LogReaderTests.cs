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
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;
using GlorifiedBody.Tutorial;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The two faults of the log reader that Bruno found in act 1 (round 553), in the tutorial gym:
    /// 1. A long log scrolls (ReaderScroll): its text starts at the top, the back key moves it down and the forward key up, clamped to
    ///    its height; a short log does not move and Back still closes it. In the reader of a taken log and in the inventory.
    /// 2. A paper log (a log pickup with a page that shows its words) asks nothing: Interact saves it and shows the closeup of the page,
    ///    the next Interact shows the text. The page stays in the room for a second read (PageReread). A ReadableSign (Bruno: the halon
    ///    warning) goes the same way but saves nothing and reads again on every press.
    /// Batch: tools/unity.sh test playmode LogReaderTests.
    /// </summary>
    public class LogReaderTests
    {
        private VirtualPad pad;
        private PadDriver driver;
        private TankController tank;
        private Interactor interactor;
        private ItemInventory inventory;
        private InteractionUI ui;
        private InventoryUI inventoryUi;
        private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(TutorialDirector.SceneName);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == TutorialDirector.SceneName && GameManager.Instance.IsPlaying, 10f);
            yield return new WaitForSecondsRealtime(0.5f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            tank = player.GetComponent<TankController>();
            interactor = player.GetComponent<Interactor>();
            inventory = player.GetComponent<ItemInventory>();
            ui = UnityEngine.Object.FindFirstObjectByType<InteractionUI>();
            inventoryUi = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
            Assert.IsNotNull(interactor);
            Assert.IsNotNull(ui, "the interaction UI in the room");
            Assert.IsNotNull(inventoryUi, "the inventory UI in the room");
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            driver.Pad = pad;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsInventory) GameManager.Instance.CloseInventory();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            foreach (UnityEngine.Object o in made) if (o != null) UnityEngine.Object.Destroy(o);
            made.Clear();
            yield return null;
        }

        /// <summary>A log of about 4,000 letters: far taller than either reader.</summary>
        private ItemDefinition LongLog(string id = "test_long_log")
        {
            var log = ScriptableObject.CreateInstance<ItemDefinition>();
            log.itemId = id;
            log.displayName = "A LONG TEST LOG";
            log.kind = ItemKind.Log;
            log.colour = Color.white;
            log.logText = string.Join("\n\n", Enumerable.Range(1, 14).Select(i =>
                $"PARAGRAPH {i}. The words of a long log go on past the bottom of the page, so the reader must scroll. Line {i} of the test."));
            log.logText += "\n\nTHE LAST LINE.";
            made.Add(log);
            return log;
        }

        private ItemDefinition ShortLog()
        {
            var log = ScriptableObject.CreateInstance<ItemDefinition>();
            log.itemId = "test_short_log";
            log.displayName = "A SHORT TEST LOG";
            log.kind = ItemKind.Log;
            log.logText = "Two short lines.\nThey fit.";
            made.Add(log);
            return log;
        }

        [UnityTest]
        public IEnumerator ALongLog_Scrolls_InTheReader_AndAShortOneDoesNot()
        {
            ItemDefinition log = LongLog();
            interactor.OpenReader(log);
            yield return null;
            ReaderScroll s = ui.PageScroll;
            Assert.IsTrue(ui.ReaderShown);
            Assert.IsTrue(s.Scrolls, $"the long log scrolls (text {s.TextHeight:0} in a view of {s.Viewport.rect.height:0})");
            Assert.AreEqual(0f, s.Offset, 0.01f, "it opens at the top");
            Assert.IsFalse(s.MoreAbove);
            Assert.IsTrue(s.MoreBelow, "the down mark shows");
            Assert.IsNotNull(s.Viewport.GetComponent<UnityEngine.UI.RectMask2D>(), "the viewport clips the text");
            StringAssert.Contains("SCROLL", ui.ReaderKeysShown);
            float top = s.Body.rectTransform.anchoredPosition.y;

            pad.SetHeld(InputManager.GameAction.Back, true);
            yield return new WaitForSecondsRealtime(0.4f);
            pad.SetHeld(InputManager.GameAction.Back, false);
            yield return null;
            float moved = s.Body.rectTransform.anchoredPosition.y - top;
            Debug.Log($"[LogReaderTests] world reader: text {s.TextHeight:0}, view {s.Viewport.rect.height:0}, most {s.MaxOffset:0}; 0.4 s of Back moved it {moved:0}");
            Assert.Greater(moved, 100f, "Back moves the text up the page");
            Assert.AreEqual(s.Offset, moved, 0.5f, "the body moves by the offset");
            Assert.AreEqual(Interactor.State.Reading, interactor.Current, "Back did not close a text that scrolls");

            pad.SetHeld(InputManager.GameAction.Back, true);
            yield return new WaitForSecondsRealtime(s.MaxOffset / ReaderScroll.KeySpeed + 0.6f);
            pad.SetHeld(InputManager.GameAction.Back, false);
            yield return null;
            Assert.AreEqual(s.MaxOffset, s.Offset, 0.01f, "clamped at the end of the text");
            Assert.AreEqual(s.TextHeight, s.Offset + s.Viewport.rect.height, 1f, "the last line is at the bottom of the view");
            Assert.IsFalse(s.MoreBelow);
            Assert.IsTrue(s.MoreAbove, "the up mark shows");

            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return new WaitForSecondsRealtime(0.3f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return null;
            Assert.Less(s.Offset, s.MaxOffset - 50f, "Forward moves it back up");
            pad.Scroll = 5f; // the wheel, far up
            yield return null;
            yield return null;
            pad.Scroll = 0f;
            yield return null;
            Assert.AreEqual(0f, s.Offset, 0.01f, "the wheel up, clamped at the top");

            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Free, interactor.Current, "Interact closes it");
            Assert.IsNull(ReaderScroll.Active, "nothing scrolls after the close");
            Assert.IsFalse(GameManager.Instance.AllowsAction(InputManager.GameAction.Forward) && GameManager.Instance.IsReading);

            // Again: from the top.
            interactor.OpenReader(log);
            yield return null;
            pad.SetHeld(InputManager.GameAction.Back, true);
            yield return new WaitForSecondsRealtime(0.3f);
            pad.SetHeld(InputManager.GameAction.Back, false);
            yield return Press(InputManager.GameAction.Interact);
            interactor.OpenReader(log);
            yield return null;
            Assert.AreEqual(0f, ui.PageScroll.Offset, 0.01f, "it opens at the top each time");
            yield return Press(InputManager.GameAction.Interact);

            // A short log: no scroll, the old look, and Back closes it.
            interactor.OpenReader(ShortLog());
            yield return null;
            Assert.IsFalse(ui.PageScroll.Scrolls, "a short log fits");
            Assert.IsFalse(ui.PageScroll.MoreAbove || ui.PageScroll.MoreBelow, "no marks");
            Assert.AreEqual(TextAnchor.UpperLeft, ui.PageScroll.Body.alignment, "the old anchor");
            Assert.AreEqual(ui.PageScroll.Viewport.rect.height, ui.PageScroll.Body.rectTransform.rect.height, 0.5f, "the old box: the text fills the view");
            StringAssert.DoesNotContain("SCROLL", ui.ReaderKeysShown);
            float before = ui.PageScroll.Body.rectTransform.anchoredPosition.y;
            pad.SetHeld(InputManager.GameAction.Forward, true);
            yield return new WaitForSecondsRealtime(0.2f);
            pad.SetHeld(InputManager.GameAction.Forward, false);
            yield return null;
            Assert.AreEqual(before, ui.PageScroll.Body.rectTransform.anchoredPosition.y, 0.01f, "a short log does not move");
            yield return Press(InputManager.GameAction.Back);
            Assert.AreEqual(Interactor.State.Free, interactor.Current, "Back closes a log that fits");
        }

        [UnityTest]
        public IEnumerator ALongLog_Scrolls_InTheInventory_AndAShortOneDoesNot()
        {
            ItemDefinition log = LongLog();
            ItemDefinition small = ShortLog();
            Assert.IsTrue(inventory.TryAdd(log));
            Assert.IsTrue(inventory.TryAdd(small));
            inventoryUi.Open();
            yield return null;
            int at = inventoryUi.Entries.ToList().FindIndex(e => e.Item == log);
            Assert.GreaterOrEqual(at, 0, "the long log is in the list");
            inventoryUi.SelectIndex(at);
            yield return null;
            yield return Press(InputManager.GameAction.Interact);
            Assert.IsTrue(inventoryUi.ReaderOpen, "the page opens");
            ReaderScroll s = inventoryUi.PageScroll;
            Assert.IsTrue(s.Scrolls);
            Assert.AreEqual(0f, s.Offset, 0.01f, "from the top");
            Assert.AreEqual("", inventoryUi.KeysShown, "the list keys are off while the page is open");
            StringAssert.Contains("SCROLL", inventoryUi.ReaderKeysShown);

            pad.SetHeld(InputManager.GameAction.Back, true);
            yield return new WaitForSecondsRealtime(s.MaxOffset / ReaderScroll.KeySpeed + 0.6f);
            pad.SetHeld(InputManager.GameAction.Back, false);
            yield return null;
            Debug.Log($"[LogReaderTests] inventory reader: text {s.TextHeight:0}, view {s.Viewport.rect.height:0}, offset {s.Offset:0} of {s.MaxOffset:0}");
            Assert.AreEqual(s.MaxOffset, s.Offset, 0.01f, "clamped at the end");
            Assert.AreEqual(s.Offset, s.Body.rectTransform.anchoredPosition.y, 0.5f, "the body moved");
            Assert.IsTrue(inventoryUi.ReaderOpen, "Back did not close it");
            Assert.AreEqual(at, inventoryUi.Selected, "Back did not move the list under it");

            yield return Press(InputManager.GameAction.Interact);
            Assert.IsFalse(inventoryUi.ReaderOpen, "Interact closes it");
            Assert.IsTrue(inventoryUi.IsOpen, "the inventory stays");
            StringAssert.Contains("category", inventoryUi.KeysShown, "the list keys are back");

            int shortAt = inventoryUi.Entries.ToList().FindIndex(e => e.Item == small);
            inventoryUi.SelectIndex(shortAt);
            yield return Press(InputManager.GameAction.Interact);
            Assert.IsTrue(inventoryUi.ReaderOpen);
            Assert.IsFalse(inventoryUi.PageScroll.Scrolls, "the short one fits");
            Assert.AreEqual(TextAnchor.MiddleLeft, inventoryUi.PageScroll.Body.alignment, "the old anchor");
            yield return Press(InputManager.GameAction.Back);
            Assert.IsFalse(inventoryUi.ReaderOpen, "Back closes a page that fits");
            Assert.IsTrue(inventoryUi.IsOpen);
        }

        /// <summary>A paper log as Act1Logs makes it: the pickup (its box hidden), a Look child with the paper and the words on it.</summary>
        private ItemPickup PaperLog(ItemDefinition log, Vector3 at, Vector3 facing)
        {
            Quaternion q = Quaternion.LookRotation(facing, Vector3.up);
            ItemPickup p = ItemPickup.Spawn(log, "Test_Paper_Log", at, new Vector3(0.21f, 0.3f, 0.03f), q);
            p.GetComponent<Renderer>().enabled = false;
            p.transform.localScale = Vector3.one; // as Act1Logs leaves it: the box goes, the look keeps its true size
            made.Add(p.gameObject);
            var look = new GameObject("Look").transform;
            look.SetParent(p.transform, false);
            look.SetPositionAndRotation(at, q);
            GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Quad);
            paper.name = "Paper";
            UnityEngine.Object.Destroy(paper.GetComponent<Collider>());
            paper.transform.SetParent(look, false);
            paper.transform.localPosition = new Vector3(0f, 0f, 0.002f);
            paper.transform.localScale = new Vector3(0.21f, 0.297f, 1f);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var m = new Material(unlit);
                m.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.84f));
                paper.GetComponent<Renderer>().sharedMaterial = m;
                made.Add(m);
            }
            var words = new GameObject("Words", typeof(RectTransform)).AddComponent<TMPro.TextMeshPro>();
            words.transform.SetParent(look, false);
            words.rectTransform.sizeDelta = new Vector2(0.175f, 0.25f);
            words.enableAutoSizing = true;
            words.fontSizeMin = 0.05f;
            words.fontSizeMax = 1f;
            words.color = new Color(0.07f, 0.07f, 0.1f);
            words.alignment = TMPro.TextAlignmentOptions.TopLeft;
            words.text = log.displayName + "\n\n" + log.logText.Substring(0, Mathf.Min(300, log.logText.Length));
            return p;
        }

        [UnityTest]
        public IEnumerator APaperLog_GoesCloseup_ThenText_AndIsSaved_AndItsPageStays()
        {
            ItemDefinition log = LongLog("test_paper_log");
            Transform her = tank.transform;
            Vector3 forward = Vector3.ProjectOnPlane(her.forward, Vector3.up).normalized;
            ItemPickup p = PaperLog(log, her.position + forward * 0.6f + Vector3.up * 1.3f, forward);
            Transform words = p.Page;
            Assert.IsNotNull(words, "the pickup finds the words on its page");
            Assert.IsTrue(p.IsPaperLog);
            Assert.AreEqual(InteractKind.Act, p.KindFor(interactor), "a paper log asks nothing");
            yield return null;
            yield return null;
            Assert.AreSame(p, interactor.FindFocus(), "the page is in reach and in front of her");

            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Closeup, interactor.Current, "the first press shows the closeup, no question");
            Assert.IsFalse(ui.ConfirmShown, "no question");
            Assert.IsTrue(ui.CloseupShown, "the picture of the page on screen");
            Assert.IsFalse(ui.ReaderShown, "the text waits");
            Assert.IsTrue(inventory.Has(log.itemId), "the press saved it");
            Assert.AreEqual(0f, Time.timeScale, 0.001f, "the closeup stops the world");
            Assert.IsTrue(tank.MovementLocked);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.IsNotNull(ui.CloseupTextureShown, "the page was rendered");
                float d = Vector3.Distance(PageCloseup.LastCameraAt, words.position);
                Debug.Log($"[LogReaderTests] the closeup camera is {d:0.00} m from the words, the paper {PageCloseup.LastPaperSize.x:0.000} x {PageCloseup.LastPaperSize.y:0.000} m");
                Assert.Less(d, 1f, "the camera is close to the page");
                Assert.AreEqual(0.21f, PageCloseup.LastPaperSize.x, 0.02f, "it frames the paper's width");
                Assert.AreEqual(0.297f, PageCloseup.LastPaperSize.y, 0.02f, "it frames the paper's height");
            }
            Assert.IsTrue(p == null || !p.gameObject.activeInHierarchy, "the pickup went as any taken item");
            PageReread kept = UnityEngine.Object.FindObjectsByType<PageReread>(FindObjectsSortMode.None).FirstOrDefault(r => r.item == log);
            Assert.IsNotNull(kept, "the page stays in the room");
            made.Add(kept.gameObject);
            Assert.IsTrue(words != null && words.gameObject.activeInHierarchy && words.IsChildOf(kept.transform), "the words are on the page that stays");

            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Reading, interactor.Current, "the next press shows the text");
            Assert.IsFalse(ui.CloseupShown);
            Assert.IsTrue(ui.ReaderShown);
            StringAssert.Contains("THE LAST LINE", ui.ReaderTextShown, "the whole text, not only the page");
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Free, interactor.Current);
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "the world runs again");

            // The second read: the page in front of her, no second copy.
            yield return null;
            yield return null;
            Assert.AreSame(kept, interactor.FindFocus(), "the page offers a second read");
            StringAssert.StartsWith("read ", kept.Hint);
            int logs = inventory.Critical.Count;
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Closeup, interactor.Current, "the closeup again");
            StringAssert.StartsWith("closeup:", interactor.LastResult);
            Assert.AreEqual(logs, inventory.Critical.Count, "nothing added twice");
            yield return Press(InputManager.GameAction.Back);
            Assert.AreEqual(Interactor.State.Free, interactor.Current, "Back closes the closeup");
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // A load removes a taken pickup (SaveSystem: MarkTaken, then it goes): a paper log leaves its page.
            ItemDefinition other = ShortLog();
            ItemPickup loaded = PaperLog(other, her.position - forward * 2f + Vector3.up * 1.3f, -forward);
            loaded.MarkTaken();
            loaded.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(loaded.gameObject);
            yield return null;
            PageReread left = UnityEngine.Object.FindObjectsByType<PageReread>(FindObjectsSortMode.None).FirstOrDefault(r => r.item == other);
            Assert.IsNotNull(left, "after a load the page is still on the wall");
            made.Add(left.gameObject);
            Assert.IsTrue(left.page != null && left.page.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator ALogWithNoPage_StillAsks()
        {
            ItemDefinition log = ShortLog();
            Transform her = tank.transform;
            Vector3 forward = Vector3.ProjectOnPlane(her.forward, Vector3.up).normalized;
            ItemPickup p = ItemPickup.Spawn(log, "Test_Box_Log", her.position + forward * 0.6f + Vector3.up * 0.8f, Vector3.one * 0.2f, Quaternion.identity);
            made.Add(p.gameObject);
            Assert.IsFalse(p.IsPaperLog, "no page");
            Assert.AreEqual(InteractKind.Ask, p.KindFor(interactor));
            yield return null;
            yield return null;
            Assert.AreSame(p, interactor.FindFocus());
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Confirming, interactor.Current, "it asks");
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Reading, interactor.Current, "straight to the text, no closeup");
            yield return Press(InputManager.GameAction.Back);
            Assert.AreEqual(Interactor.State.Free, interactor.Current);
        }

        /// <summary>A sign with the words in its texture: a plain quad "Face", no TextMeshPro (the level's own-texture signs).</summary>
        private ReadableSign Sign(Vector3 at, Vector3 facing, Vector2 size)
        {
            var sign = new GameObject("Test_Readable_Sign");
            made.Add(sign);
            sign.SetActive(false);
            sign.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing, Vector3.up));
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Face";
            UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(sign.transform, false);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var m = new Material(unlit);
                m.SetColor("_BaseColor", new Color(0.9f, 0.75f, 0.1f));
                quad.GetComponent<Renderer>().sharedMaterial = m;
                made.Add(m);
            }
            ReadableSign r = sign.AddComponent<ReadableSign>();
            r.title = "the test warning";
            r.words = "DANGER. HALON GAS. Leave the room when the alarm sounds. " + string.Join(" ", Enumerable.Repeat("Do not enter until the gas clears.", 30));
            r.page = quad.transform;
            sign.SetActive(true);
            return r;
        }

        [UnityTest]
        public IEnumerator AReadableSign_Closeup_ThenText_NotSaved_AndReadsAgain()
        {
            Transform her = tank.transform;
            Vector3 forward = Vector3.ProjectOnPlane(her.forward, Vector3.up).normalized;
            ReadableSign sign = Sign(her.position + forward * 0.7f + Vector3.up * 1.4f, forward, new Vector2(0.5f, 0.7f));
            int critical = inventory.Critical.Count, used = inventory.UsedSlots;
            yield return null;
            yield return null;
            Assert.AreSame(sign, interactor.FindFocus(), "the sign is in reach");
            StringAssert.Contains("read the test warning", sign.Hint);
            for (int read = 1; read <= 2; read++)
            {
                yield return Press(InputManager.GameAction.Interact);
                Assert.AreEqual(Interactor.State.Closeup, interactor.Current, $"read {read}: the closeup first, no question, no message");
                Assert.IsTrue(ui.CloseupShown);
                Assert.IsFalse(ui.ConfirmShown, "no question and no message box");
                Assert.AreEqual(0f, Time.timeScale, 0.001f, "the world stops");
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Assert.IsNotNull(ui.CloseupTextureShown);
                    Debug.Log($"[LogReaderTests] sign closeup {read}: the face {PageCloseup.LastPaperSize.x:0.000} x {PageCloseup.LastPaperSize.y:0.000} m, camera {Vector3.Distance(PageCloseup.LastCameraAt, sign.page.position):0.00} m");
                    Assert.AreEqual(0.5f, PageCloseup.LastPaperSize.x, 0.02f, "a plain renderer: its own width");
                    Assert.AreEqual(0.7f, PageCloseup.LastPaperSize.y, 0.02f, "and its own height");
                    Assert.Less(Vector3.Dot(PageCloseup.LastCameraAt - sign.page.position, forward), 0f, "the camera is on her side of the sign");
                }
                yield return Press(InputManager.GameAction.Interact);
                Assert.AreEqual(Interactor.State.Reading, interactor.Current, "then the text");
                StringAssert.StartsWith("DANGER. HALON GAS.", ui.ReaderTextShown);
                yield return Press(InputManager.GameAction.Interact);
                Assert.AreEqual(Interactor.State.Free, interactor.Current);
                Assert.AreEqual(critical, inventory.Critical.Count, "nothing saved");
                Assert.AreEqual(used, inventory.UsedSlots, "no slot used");
                Assert.IsFalse(inventory.Has("sign_Test_Readable_Sign"));
                Assert.IsTrue(sign != null && sign.Available, "it stays to read again");
                yield return null;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator APaperLog_WithAPlainFace_FramesTheFace()
        {
            // The level's note pickups (Note_W15_Handbook ...): a log item, its page set to a "Face" quad with the words in its texture.
            ItemDefinition log = ShortLog();
            Transform her = tank.transform;
            Vector3 forward = Vector3.ProjectOnPlane(her.forward, Vector3.up).normalized;
            Vector3 at = her.position + forward * 0.6f + Vector3.up * 1.3f;
            ItemPickup p = ItemPickup.Spawn(log, "Test_Face_Note", at, new Vector3(0.3f, 0.4f, 0.03f), Quaternion.LookRotation(forward));
            p.GetComponent<Renderer>().enabled = false;
            made.Add(p.gameObject);
            var look = new GameObject("Look").transform;
            look.SetParent(p.transform, false);
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Face";
            UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(look, false);
            quad.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
            quad.transform.localScale = new Vector3(0.3f / p.transform.lossyScale.x, 0.4f / p.transform.lossyScale.y, 1f);
            p.page = quad.transform;
            Assert.IsTrue(p.IsPaperLog, "a log with a page");
            yield return null;
            yield return null;
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Closeup, interactor.Current);
            Assert.IsTrue(inventory.Has(log.itemId), "saved");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.AreEqual(0.3f, PageCloseup.LastPaperSize.x, 0.02f);
                Assert.AreEqual(0.4f, PageCloseup.LastPaperSize.y, 0.02f);
            }
            PageReread kept = UnityEngine.Object.FindObjectsByType<PageReread>(FindObjectsSortMode.None).FirstOrDefault(r => r.item == log);
            Assert.IsNotNull(kept, "the face stays on the wall");
            made.Add(kept.gameObject);
            Assert.AreSame(quad.transform, kept.page);
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Reading, interactor.Current);
            yield return Press(InputManager.GameAction.Back);
            Assert.AreEqual(Interactor.State.Free, interactor.Current);
        }

        private IEnumerator Press(InputManager.GameAction action)
        {
            pad.Tap(action);
            yield return null;
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }
    }

    /// <summary>
    /// The real page of act 1 (round 553): L26 "A PRINTED EMAIL" on the wall of W15, in the puzzle mode. The closeup, the text, the
    /// scroll, and the stills for Bruno in ~/MEGA/glorified/renders/game/act1_slice/fixes_2026-11-30/.
    /// Batch: tools/unity.sh test playmode LogReaderAct1Tests.
    /// </summary>
    public class LogReaderAct1Tests
    {
        private VirtualPad pad;
        private GameObject driver;
        private GameObject lucy;
        private TankController tank;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_logreader_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            Act1PuzzleMode.Requested = true;
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 40f);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            tank = lucy.GetComponent<TankController>();
            pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            driver = new GameObject("[PadDriver]");
            driver.AddComponent<Driver>().Pad = pad;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsInventory) GameManager.Instance.CloseInventory();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver);
            GlorifiedBody.UI.CombatState.Override = null;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
        }

        private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/fixes_2026-11-30");

        [UnityTest]
        public IEnumerator L26_OnTheWall_Closeup_Text_Scroll_AndStills()
        {
            ItemPickup l26 = UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p.item != null && p.item.itemId == "l26_gene_birthday");
            Assert.IsNotNull(l26, "L26 in the scene");
            Assert.IsTrue(l26.IsPaperLog, "L26 has a page with its words (Act1Logs)");
            Transform words = l26.Page;
            Room w15 = l26.GetComponentInParent<Room>();
            Vector3 face = -Vector3.ProjectOnPlane(words.forward, Vector3.up).normalized; // out of the wall
            Vector3 stand = l26.Point + face * 0.9f;
            stand.y = w15 != null ? w15.BaseY : stand.y - 1.45f;
            if (UnityEngine.AI.NavMesh.SamplePosition(stand, out UnityEngine.AI.NavMeshHit hit, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) stand = hit.position;
            tank.Teleport(stand + Vector3.up * 0.05f, Quaternion.LookRotation(-face).eulerAngles.y);
            yield return new WaitForSeconds(0.6f);
            Interactor who = lucy.GetComponent<Interactor>();
            InteractionUI ui = UnityEngine.Object.FindFirstObjectByType<InteractionUI>();
            Assert.AreSame(l26, who.FindFocus(), "L26 has the key: " + (who.FindFocus() != null ? who.FindFocus().name : "none"));

            pad.Tap(InputManager.GameAction.Interact);
            yield return Frames(3);
            Assert.AreEqual(Interactor.State.Closeup, who.Current, "the closeup of the page");
            Assert.IsTrue(who.Inventory.Has("l26_gene_birthday"), "saved");
            Debug.Log($"[LogReaderAct1Tests] L26 closeup: camera {Vector3.Distance(PageCloseup.LastCameraAt, words.position):0.00} m from the words, paper {PageCloseup.LastPaperSize.x:0.000} x {PageCloseup.LastPaperSize.y:0.000} m");
            // Every renderer within 10 cm in front of the page at the closeup (round 553: a white plane showed over the page).
            Vector3 n = -words.forward;
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Vector3 c = r.bounds.ClosestPoint(words.position + n * 0.05f);
                float ahead = Vector3.Dot(c - words.position, n), side = Vector3.ProjectOnPlane(c - words.position, n).magnitude;
                if (ahead > 0.002f && ahead < 0.1f && side < 0.3f)
                    Debug.Log($"[LogReaderAct1Tests] in front of the page: {r.name} (parent {(r.transform.parent != null ? r.transform.parent.name : "none")}, {r.GetType().Name}) {ahead * 100f:0.0} cm ahead, bounds {r.bounds.size:F3}");
            }
            Shot("l26_closeup.png", ui.Canvas);

            pad.Tap(InputManager.GameAction.Interact);
            yield return Frames(3);
            Assert.AreEqual(Interactor.State.Reading, who.Current, "the text");
            ReaderScroll s = ui.PageScroll;
            Debug.Log($"[LogReaderAct1Tests] L26 in the world reader: text {s.TextHeight:0} in a view of {s.Viewport.rect.height:0}, scrolls {s.Scrolls}");
            Shot("l26_reader_top.png", ui.Canvas);
            if (s.Scrolls)
            {
                pad.SetHeld(InputManager.GameAction.Back, true);
                yield return new WaitForSecondsRealtime(s.MaxOffset / ReaderScroll.KeySpeed + 0.5f);
                pad.SetHeld(InputManager.GameAction.Back, false);
                yield return Frames(2);
                Assert.AreEqual(s.MaxOffset, s.Offset, 0.01f);
                Shot("l26_reader_scrolled.png", ui.Canvas);
            }
            pad.Tap(InputManager.GameAction.Interact);
            yield return Frames(3);
            Assert.AreEqual(Interactor.State.Free, who.Current);
            PageReread kept = UnityEngine.Object.FindObjectsByType<PageReread>(FindObjectsSortMode.None).FirstOrDefault(r => r.item != null && r.item.itemId == "l26_gene_birthday");
            Assert.IsNotNull(kept, "the page stays on the wall");
            Assert.IsTrue(words != null && words.gameObject.activeInHierarchy, "its words still show");

            // The inventory page of the same log (Bruno's screenshot): it scrolls to its end.
            InventoryUI inv = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
            inv.Open();
            yield return Frames(2);
            int at = inv.Entries.ToList().FindIndex(e => e.Item != null && e.Item.itemId == "l26_gene_birthday");
            Assert.GreaterOrEqual(at, 0);
            inv.SelectIndex(at);
            pad.Tap(InputManager.GameAction.Interact);
            yield return Frames(3);
            Assert.IsTrue(inv.ReaderOpen);
            ReaderScroll t = inv.PageScroll;
            Debug.Log($"[LogReaderAct1Tests] L26 in the inventory: text {t.TextHeight:0} in a view of {t.Viewport.rect.height:0}, scrolls {t.Scrolls}");
            Assert.IsTrue(t.Scrolls, "L26 is longer than the inventory page (Bruno's screenshot)");
            Shot("l26_inventory_top.png", inv.Canvas);
            pad.SetHeld(InputManager.GameAction.Back, true);
            yield return new WaitForSecondsRealtime(t.MaxOffset / ReaderScroll.KeySpeed + 0.5f);
            pad.SetHeld(InputManager.GameAction.Back, false);
            yield return Frames(2);
            Assert.AreEqual(t.MaxOffset, t.Offset, 0.01f);
            Shot("l26_inventory_scrolled.png", inv.Canvas);
            pad.Tap(InputManager.GameAction.Interact);
            yield return Frames(3);
            Assert.IsFalse(inv.ReaderOpen);
        }

        /// <summary>The frame of the room camera with the canvas over it (the canvas on the camera for the render, then back).</summary>
        private static void Shot(string file, Canvas canvas)
        {
            Camera cam = Camera.main;
            if (cam == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            Directory.CreateDirectory(Folder);
            RenderMode mode = canvas.renderMode;
            Camera old = canvas.worldCamera;
            float plane = canvas.planeDistance;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
            try { ShotRenderer.Render(cam, Path.Combine(Folder, file), 1920, 1080, useTargetTexture: true); }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = old;
                canvas.planeDistance = plane;
            }
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }

        [DefaultExecutionOrder(-1000)]
        private sealed class Driver : MonoBehaviour
        {
            public VirtualPad Pad;
            private void Update() => Pad?.Commit();
        }
    }
}
#endif
