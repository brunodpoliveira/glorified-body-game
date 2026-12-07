using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using GlorifiedBody.Editor;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The order of the documents in the inventory (Bruno, 2026-12-07): the documents needed to progress on top, then the lore
    /// from the oldest to the newest; in each group the date, then the order she found them. Every document asset has its row in
    /// DemoDocuments and carries it. Batch: tools/unity.sh test editmode DocumentOrderTests.
    /// </summary>
    public class DocumentOrderTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        private ItemDefinition Doc(string id, bool needed, float days)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.itemId = id;
            item.kind = ItemKind.Log;
            item.neededToProgress = needed;
            item.datedDays = days;
            made.Add(item);
            return item;
        }

        [Test]
        public void TheCriticalOnTop_ThenTheLore_OldestFirst_ThenTheFoundOrder()
        {
            // The found order: the order of the critical list of the inventory.
            var found = new List<ItemDefinition>
            {
                Doc("lore_newest", false, 1.2f),
                Doc("crit_tonight_1", true, 1.1f),
                Doc("lore_old", false, -28f),
                Doc("crit_old", true, -365f),
                Doc("lore_tonight_1", false, 1.1f),
                Doc("crit_tonight_2", true, 1.1f),
                Doc("lore_oldest", false, -60f),
                Doc("lore_tonight_2", false, 1.1f),
            };
            string[] expected = { "crit_old", "crit_tonight_1", "crit_tonight_2", "lore_oldest", "lore_old", "lore_tonight_1", "lore_tonight_2", "lore_newest" };
            CollectionAssert.AreEqual(expected, ItemDefinition.InDocumentOrder(found).Select(i => i.itemId).ToArray());
            CollectionAssert.AreEqual(expected, ItemDefinition.InDocumentOrder(ItemDefinition.InDocumentOrder(found)).Select(i => i.itemId).ToArray(),
                "sorting the sorted list changes nothing");
        }

        [Test]
        public void EveryDocumentAsset_HasItsRow_AndCarriesIt()
        {
            var missing = new List<string>();
            var stale = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemAssets.ItemsFolder }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null || !item.IsDocument || item.itemId.StartsWith("test_")) continue;
                if (!DemoDocuments.Ids.Contains(item.itemId)) missing.Add(item.itemId);
                else
                {
                    var copy = Object.Instantiate(item);
                    made.Add(copy);
                    if (DemoDocuments.Stamp(copy)) stale.Add(item.itemId); // Stamp changes a copy whose fields differ from the row
                }
            }
            Assert.IsEmpty(missing, "a document with no row in DemoDocuments");
            Assert.IsEmpty(stale, "a document asset that does not carry its row: tools/unity.sh exec GlorifiedBody.Editor.Demo.DemoDocuments.StampAll");
        }

        [Test]
        public void TheCriticalSet_IsTheRouteTheCodesAndTheClues()
        {
            string[] critical = DemoDocuments.Ids.Where(id => ItemDefinition.Find(id) != null && ItemDefinition.Find(id).neededToProgress).OrderBy(id => id).ToArray();
            CollectionAssert.AreEquivalent(new[]
            {
                "art_a6", "art_a7", "art_a8", "art_a9", "l10_parking_ticket", "l17_health_note", "l30_release_card", "note_g16_riser", "note_g8_it", "stevens_note",
            }, critical);
        }
    }
}
