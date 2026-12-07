#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 589 (Bruno, 2026-12-06) on the saved scenes, no rebuild (the builders, DemoWard, make the same at the next build):
    /// - Lucy's line at the first card door that refuses the card: DemoWard.CodesNoticedLine on every LockedDoor that had the old line.
    /// - The sign over the door of the post W13, on the W12 side: WARD SECURITY. STAFF ONLY. (DEMO_PLAN §7), dressed again as a ward sign.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round589.Patch (Act1PlacedArt.PatchAndFrames runs it too).
    /// </summary>
    public static class Act1Round589
    {
        private const string OldLine = "They must have rotated the code.";

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int lines = 0;
                foreach (LockedDoor door in Object.FindObjectsByType<LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (door.rotatedLine != OldLine) continue;
                    door.rotatedLine = DemoWard.CodesNoticedLine;
                    EditorUtility.SetDirty(door);
                    lines++;
                }
                Room w12 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "W12");
                SignWords sign = w12 != null ? w12.GetComponentsInChildren<SignWords>(true).FirstOrDefault(s => s.name == "Sign_Security_Post") : null;
                string done = "no sign";
                if (sign != null)
                {
                    sign.words = DemoWard.SecurityPostSign;
                    Transform plate = sign.transform.Find("Plate") ?? sign.transform.Find("Label");
                    if (plate != null)
                    {
                        // The grow of the sign rule (at most 1.5 times) stays: the new size takes the same factor.
                        float grow = Mathf.Max(1f, plate.localScale.y / DemoWard.SecurityPostSignSize.y);
                        Vector2 size = DemoWard.SecurityPostSignSize * grow;
                        done = $"plate {plate.localScale.x:0.00} x {plate.localScale.y:0.00} to {size.x:0.00} x {size.y:0.00}";
                        plate.localScale = new Vector3(size.x, size.y, plate.localScale.z);
                    }
                    Act1Signs.DressNew(new[] { sign }, Act1Details.MeshFolder + "/Signs589");
                    done = $"'{sign.words}', {done}, text '{Act1Signs.Words(sign)?.text}'";
                }
                Debug.Log($"[Act1Round589] {scene.name}: {lines} doors get the line; the W13 door sign: {done}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
