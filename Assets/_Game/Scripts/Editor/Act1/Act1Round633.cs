#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Rounds 633 and 634 (Bruno, 2026-12-07) on the saved scenes, no rebuild (DemoHold and Act1Unique make the same at the next build):
    /// - THE SECURITY CARD moves from the second scientist of H2 (the runner who cowers in the stores H2b) to the nurse of the H4
    ///   booth (round 633, CANON: the short usually killed the scientist). The runner keeps his run, his cower and his two lines.
    /// - The nurse: the drop (the card at her feet, its model with it), the give after the scan C11, the scan C11 on her, the deny
    ///   and give lines. Her old deny ("I don't know where it is") goes. The Ask reaches her only from her side of the booth glass
    ///   (round 634, CANON: no hatch; the alarm opens the booth door).
    /// - Round 637 (CANON): the scan on her reaches through the closed booth glass from the Theater side (a longer reach on her scan
    ///   only); the Ask still does not.
    /// - The caption of the scan C11 on the reader of the airlock H5 and on her: the same text (DemoHold.C11Text).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round633.Patch (safe to run again).
    /// </summary>
    public static class Act1Round633
    {
        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string done = Apply();
                Debug.Log($"[Act1Round633] {scene.name}: {done}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        private static IEnumerable<T> All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        /// <summary>The changes on the open scene. Returns what it did, or what it did not find.</summary>
        public static string Apply()
        {
            EnemySpawn runner = All<EnemySpawn>().FirstOrDefault(s => s.name == "Scientist_Runner");
            EnemySpawn nurse = All<EnemySpawn>().FirstOrDefault(s => s.name == "Nurse_Booth");
            ItemPickup card = All<ItemPickup>().FirstOrDefault(p => p.name == "Security_Card");
            Room h4 = All<Room>().FirstOrDefault(r => r.id == "H4");
            if (nurse == null || card == null || h4 == null) return $"not found: nurse {nurse != null}, card {card != null}, H4 {h4 != null}";
            Transform props = h4.transform.Find("[Props]");
            Transform glass = h4.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Booth_Glass_W");
            if (props == null || glass == null) return $"not found in H4: [Props] {props != null}, Booth_Glass_W {glass != null}";

            var said = new List<string>();
            if (runner != null)
            {
                runner.drop = null;
                runner.giveAfterFlag = "";
                runner.scanImage = null;
                runner.scanCaption = "";
                runner.scanFlag = "";
                runner.denyLine = "";
                runner.giveLine = "";
                EditorUtility.SetDirty(runner);
                said.Add("the runner has no card");
            }

            // The card at her feet in the booth, hidden as before (ItemCarrier shows it at her death; a copy hangs at her hip).
            Vector3 at = nurse.transform.position + (DemoHold.CardAt - DemoHold.NurseAt);
            card.transform.SetParent(props, true);
            card.transform.position = at;
            card.gameObject.SetActive(false);
            EditorUtility.SetDirty(card.gameObject);
            said.Add($"the card at {at:F2} under {h4.id}/[Props] (model {(card.transform.Find("Security_Card_Model") != null ? "with it" : "MISSING")})");

            nurse.askLine = "";
            nurse.askItemId = "";
            nurse.askItemName = "";
            nurse.drop = card;
            nurse.giveAfterFlag = DemoHold.CardScanned;
            nurse.askSide = glass;
            nurse.scanImage = GlorifiedBody.Editor.TutorialSetup.EnsureScanImage();
            nurse.scanCaption = DemoHold.C11Caption();
            nurse.scanFlag = DemoHold.CardScanned;
            nurse.scanRange = DemoHold.NurseScanRange; // round 637: the scan reaches her through the closed glass
            nurse.denyLine = DemoHold.Bark("h2_deny_card");
            nurse.giveLine = DemoHold.Bark("h2_give_card");
            EditorUtility.SetDirty(nurse);
            said.Add($"the nurse carries it: deny '{nurse.denyLine}', give '{nurse.giveLine}', the Ask from her side of {glass.name}");

            Scannable reader = All<Scannable>().FirstOrDefault(s => s.name == "Scan_C11");
            if (reader != null)
            {
                reader.caption = DemoHold.C11Caption();
                EditorUtility.SetDirty(reader);
                said.Add("the reader's C11 caption");
            }
            else said.Add("no Scan_C11");
            return string.Join("; ", said);
        }
    }
}
#endif
