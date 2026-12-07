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
using GlorifiedBody.Audio;
using GlorifiedBody.Interaction;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The logs list of the inventory (Bruno, 2026-12-07: "critical docs ... go on top of the inventory section of them and the
    /// ones with just lore can be organized by oldest to newest"), with the real document assets in the training room: the
    /// screen shows the critical documents first, then the lore by date, and a save and a load keep the order.
    /// Batch: tools/unity.sh test playmode DocumentOrderPlayTests.
    /// </summary>
    public class DocumentOrderPlayTests
    {
        // The order she finds them in this test.
        private static readonly string[] Found =
        {
            "l12_till_sheet", "art_a8", "l15_facilities_memo", "note_g8_it", "l26_gene_birthday", "art_a6", "l19_incident_review", "art_a1", "l5_security_logbook",
        };
        // The order of the screen: the critical (the IT note a year ago, then Modesty and Puritas, both tonight, in the found
        // order), then the lore (31 Oct, 2 Dec, 22 Dec, 31 Dec 01:52, her voice tonight, 31 Dec 05:52).
        private static readonly string[] Shown =
        {
            "note_g8_it", "art_a8", "art_a6", "l19_incident_review", "l15_facilities_memo", "l26_gene_birthday", "l5_security_logbook", "art_a1", "l12_till_sheet",
        };

        private GameObject lucy;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_document_order_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadGameplay();
            yield return Room();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InventoryUI ui = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
            if (ui != null && ui.IsOpen) ui.Close();
            if (TapePlayer.Instance != null) TapePlayer.Instance.Stop();
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheLogs_ShowTheCriticalFirst_ThenTheLoreByDate_AndASaveAndALoadKeepIt()
        {
            ItemInventory inventory = lucy.GetComponent<ItemInventory>();
            inventory.Clear();
            foreach (string id in Found)
            {
                ItemDefinition item = ItemDefinition.Find(id);
                Assert.IsNotNull(item, id + " in Resources/Items");
                Assert.IsTrue(inventory.TryAdd(item), id + " taken");
            }
            if (TapePlayer.Instance != null) TapePlayer.Instance.Stop();
            CollectionAssert.AreEqual(Shown, ShownLogs(), "the logs of the screen");

            SavePoint point = UnityEngine.Object.FindFirstObjectByType<SavePoint>();
            Assert.IsNotNull(point, "the training room has a save machine");
            Assert.IsTrue(SaveSystem.SaveManual(1, point.SpotId), "saved in slot 1");
            inventory.Clear();
            int applied = SaveSystem.Applies;
            Assert.IsTrue(SaveSystem.Load(1), "the load of slot 1 starts");
            yield return WaitUntil(() => SaveSystem.Applies > applied, 15f);
            yield return Room();
            yield return WaitUntil(() => !LoadingScreen.Busy, 10f);
            CollectionAssert.AreEqual(Found, lucy.GetComponent<ItemInventory>().Critical.Select(i => i.itemId).ToArray(), "the load keeps the found order");
            CollectionAssert.AreEqual(Shown, ShownLogs(), "the logs of the screen after the load");
            yield return Still("logs_order");
        }

        /// <summary>
        /// A still of the inventory for Bruno, the first log selected: ~/MEGA/glorified/renders/game/inventory_documents/. The canvas
        /// is an overlay, so for one frame it draws through a camera into a texture.
        /// </summary>
        private static IEnumerator Still(string name)
        {
            InventoryUI ui = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
            ui.Open();
            int first = ui.Entries.ToList().FindIndex(e => e.Category == InventoryUI.Logs);
            if (first >= 0) ui.SelectIndex(first);
            yield return null;
            const int w = 1600, h = 900;
            var obj = new GameObject("[InventoryStill]");
            Camera cam = obj.AddComponent<Camera>();
            if (Camera.main != null)
            {
                cam.CopyFrom(Camera.main);
                obj.transform.SetPositionAndRotation(Camera.main.transform.position, Camera.main.transform.rotation);
            }
            cam.enabled = false;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            Canvas canvas = ui.Canvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            cam.cullingMask |= 1 << canvas.gameObject.layer;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/inventory_documents");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, name + ".png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Debug.Log("[DocumentOrderPlayTests] " + file);
            UnityEngine.Object.Destroy(tex);
            rt.Release();
            UnityEngine.Object.Destroy(obj);
            ui.Close();
        }

        /// <summary>Opens the inventory and reads the ids of its logs column, top to bottom, then closes it.</summary>
        private static string[] ShownLogs()
        {
            InventoryUI ui = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
            Assert.IsNotNull(ui, "the inventory UI in the room");
            ui.Open();
            Assert.IsTrue(ui.IsOpen, "the inventory opens");
            string[] shown = ui.Entries.Where(e => e.Category == InventoryUI.Logs).Select(e => e.Item.itemId).ToArray();
            ui.Close();
            return shown;
        }

        private IEnumerator Room()
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TrainingRoom" && GameManager.Instance.IsPlaying, 15f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(lucy, "Lucy in the training room");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
