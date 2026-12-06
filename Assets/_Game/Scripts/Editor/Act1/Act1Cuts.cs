#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The props that Bruno cut from the level, taken out of the saved scenes (Act1.unity and the ward slice). The builder
    /// (DemoHold, DemoWard) no longer makes them, so a new build has none. RULINGS round 582 (2026-12-06, "Keep lift, cut
    /// others"): the sleeper under a sheet on the H2 bed. Each cut object goes, and so do its renderers in the camera sight lists.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Cuts.Patch
    /// </summary>
    public static class Act1Cuts
    {
        public static readonly (string room, string path)[] Cuts =
        {
            ("H2", "[Props]/Sleeper_Under_Sheet"),
        };

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) { Debug.Log($"[Act1Cuts] no {path}"); continue; }
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int cut = Apply(scene);
                if (cut > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                Debug.Log($"[Act1Cuts] {path}: {cut} objects cut");
            }
            AssetDatabase.SaveAssets();
        }

        public static int Apply(Scene scene)
        {
            List<Room> rooms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Room>(true)).ToList();
            var gone = new HashSet<Renderer>();
            var doomed = new List<GameObject>();
            foreach ((string roomId, string path) in Cuts)
            {
                Room room = rooms.FirstOrDefault(r => r.id == roomId);
                Transform t = room != null ? room.transform.Find(path) : null;
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) gone.Add(r);
                doomed.Add(t.gameObject);
            }
            if (doomed.Count == 0) return 0;
            int lists = 0;
            foreach (CameraSight sight in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CameraSight>(true)))
            {
                int before = sight.hidden.Length + sight.shadowOnly.Length;
                sight.hidden = sight.hidden.Where(r => r != null && !gone.Contains(r)).ToArray();
                sight.shadowOnly = sight.shadowOnly.Where(r => r != null && !gone.Contains(r)).ToArray();
                if (sight.hidden.Length + sight.shadowOnly.Length != before) { lists++; EditorUtility.SetDirty(sight); }
            }
            foreach (GameObject g in doomed)
            {
                Debug.Log($"[Act1Cuts] cut {g.name} ({string.Join("/", g.GetComponentsInParent<Transform>(true).Reverse().Select(p => p.name))}), out of {lists} sight lists");
                Object.DestroyImmediate(g);
            }
            return doomed.Count;
        }
    }
}
#endif
