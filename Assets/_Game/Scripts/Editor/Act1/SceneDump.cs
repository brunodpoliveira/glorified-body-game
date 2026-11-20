#if UNITY_EDITOR
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// A text dump of a scene (every object: its path, place, turn, scale, active state and component types, sorted), to prove
    /// that a builder change leaves a scene the same (round 276: Demo.unity must not change with the Act1 warp in the room code).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.SceneDump.DumpDemo (writes runs/demo_dump.txt).
    /// </summary>
    public static class SceneDump
    {
        public static void DumpDemo() => Dump(GlorifiedBody.Editor.Demo.DemoWorld.ScenePath, Path.GetFullPath("runs/demo_dump.txt"));

        /// <summary>The same dump of the Act1 slice (round 294: the names and places of a room's things before a rebuild). Writes runs/act1_dump.txt.</summary>
        public static void DumpAct1() => Dump(Act1World.ScenePath, Path.GetFullPath("runs/act1_dump.txt"));

        public static void Dump(string scenePath, string outPath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var lines = new System.Collections.Generic.List<string>();
            string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000}", v.x, v.y, v.z);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    string path = t.name;
                    for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
                    string comps = string.Join(" ", t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name));
                    lines.Add($"{path} | {F(t.position)} | {F(t.eulerAngles)} | {F(t.lossyScale)} | {t.gameObject.activeSelf} | {comps}");
                }
            lines.Sort(System.StringComparer.Ordinal);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            Debug.Log($"[SceneDump] {scenePath}: {lines.Count} objects to {outPath}");
        }
    }
}
#endif
