#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Three of the four "other work" shapes of round 593 (Bruno: "Use your picks"; renders/game/built_shapes_20261206/shapes_list.tsv) on
    /// the saved scenes, no rebuild (Act1Finish.W3Curtain, Act1Lower.G5Sheeting and Act1Art.ModelFor make the same at the next build):
    /// - W3: the W4 curtain cloth hangs on the rail, drawn back to its end (row 10).
    /// - G5: the sheeted door to sector C gets the plastic_sheeting texture (row 31).
    /// - G10: the radio is the made broadcast_radio, in place of the walkie-talkie (row 40). Its box keeps the news (Broadcast).
    /// The W14 drawings (row 21) wait for Bruno: they need drawn pictures.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round593.Patch (safe to run again).
    /// </summary>
    public static class Act1Round593
    {
        public const string RadioModel = "Radio_Model";

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Room Get(string id) => rooms.FirstOrDefault(r => r.id == id);
                var done = new List<string>();
                Room w3 = Get("W3"), g5 = Get("G5"), g10 = Get("G10");
                if (w3 != null)
                {
                    Transform props = w3.transform.Find("[Props]");
                    Transform old = props != null ? props.Find(Act1Finish.W3CurtainName) : null;
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    done.Add($"W3 curtain {(props != null ? Act1Finish.W3Curtain(props.gameObject) : 0)}");
                }
                if (g5 != null)
                {
                    Material sheet = Act1Art.Surface("plastic_sheeting");
                    Transform story = g5.transform.Find("[Story]");
                    int n = 0;
                    foreach (Renderer x in Act1Lower.G5Sheeting(story != null ? story.gameObject : null)) { x.sharedMaterial = sheet; EditorUtility.SetDirty(x); n++; }
                    done.Add($"G5 sheeting {n} renderer(s) on {(sheet != null ? sheet.name : "NONE")}");
                }
                if (g10 != null) done.Add("G10 " + Radio(g10));
                Debug.Log($"[Act1Round593] {scene.name}: {string.Join("; ", done)}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The walkie-talkie model of the G10 radio goes; the broadcast radio stands at its true size on the same counter, its back to the wall.</summary>
        private static string Radio(Room g10)
        {
            Transform props = g10.transform.Find("[Props]");
            Transform box = props != null ? props.Find("Radio") : null;
            if (box == null) return "no Radio";
            Transform old = props.Find(RadioModel);
            Bounds at = box.GetComponent<Renderer>() != null ? box.GetComponent<Renderer>().bounds : new Bounds(box.position, Vector3.one * 0.2f);
            float yaw = 0f;
            if (old != null)
            {
                Renderer[] rs = old.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0) { at = rs[0].bounds; foreach (Renderer r in rs) at.Encapsulate(r.bounds); }
                yaw = old.eulerAngles.y;
                Object.DestroyImmediate(old.gameObject);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/broadcast_radio/PF_Shared_broadcast_radio.prefab");
            if (prefab == null) return "no broadcast_radio prefab";
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, props);
            model.name = RadioModel;
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            model.transform.position = Vector3.zero;
            Bounds mb = Bounds(model);
            // Its foot on the counter where the old model stood, centred on the old place.
            model.transform.position = new Vector3(at.center.x, at.min.y, at.center.z) - new Vector3(mb.center.x, mb.min.y, mb.center.z);
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            Renderer own = box.GetComponent<Renderer>();
            if (own != null) own.enabled = false;
            mb = Bounds(model);
            return $"broadcast_radio {mb.size.x:0.00} x {mb.size.y:0.00} x {mb.size.z:0.00} m at {mb.center:F2}, yaw {yaw:0}";
        }

        private static Bounds Bounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
#endif
