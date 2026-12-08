#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 639 (Bruno, 2026-12-08, CANON): four placeholder texts get their words, with no rebuild (DemoPublic, Act1Trap and
    /// DeathScreenSetup make the same at the next build):
    /// - The delivery note in the G5 lift car is the log L47 (draft D3). The item asset item_l38_the_copies moves to
    ///   item_l47_delivery_note (the same guid, so the scene keeps its reference), with the id l47_delivery_note and the words of
    ///   DEMO_PLAN §8 L47. The page of the note in Act1.unity gets the new words.
    /// - The tag of the fuse of G16 (draft F3).
    /// - The death screen: the entry softlock_gurney goes, and the default hint has its words (DeathScreenSetup.FallbackHint).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round639.Patch (safe to run again).
    /// </summary>
    public static class Act1Round639
    {
        public const string OldNote = "Assets/_Game/Resources/Items/item_l38_the_copies.asset", NewNote = "Assets/_Game/Resources/Items/item_l47_delivery_note.asset";

        public static void Patch()
        {
            var said = new List<string>();
            // The note's asset: move it (the guid stays), then the words.
            if (AssetDatabase.LoadAssetAtPath<ItemDefinition>(OldNote) != null && AssetDatabase.LoadAssetAtPath<ItemDefinition>(NewNote) == null)
            {
                string error = AssetDatabase.MoveAsset(OldNote, NewNote);
                said.Add(string.IsNullOrEmpty(error) ? "item_l38_the_copies moved to item_l47_delivery_note" : "the move failed: " + error);
            }
            ItemDefinition note = DemoItems.L47();
            said.Add($"L47 '{note.itemId}', {note.logText.Length} characters, dated {note.datedDays}");
            ItemDefinition fuse = Act1Trap.Fuse();
            said.Add($"the fuse tag, {fuse.description.Length} characters");

            DeathScreenContent content = AssetDatabase.LoadAssetAtPath<DeathScreenContent>(MenuLoopSetup.DeathContentPath);
            if (content != null)
            {
                int gone = DeathScreenSetup.Retire(content);
                content.fallback.hint = DeathScreenSetup.FallbackHint;
                EditorUtility.SetDirty(content);
                said.Add($"the death screen: {gone} retired, the default hint");
            }
            else said.Add("no death screen content");
            AssetDatabase.SaveAssets();
            Debug.Log("[Act1Round639] assets: " + string.Join("; ", said));

            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ItemPickup[] notes = Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(p => p.name == "Lift_Delivery_Note").ToArray();
                int pages = 0;
                foreach (ItemPickup p in notes)
                {
                    if (p.item != note) { p.item = note; EditorUtility.SetDirty(p); }
                    pages += Act1Logs.RefreshPage(p);
                }
                Debug.Log($"[Act1Round639] {scene.name}: {notes.Length} delivery note(s), {pages} page(s) set");
                if (notes.Length == 0) continue; // nothing of this round in the scene: no save
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
#endif
