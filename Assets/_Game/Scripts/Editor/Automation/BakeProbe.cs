#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

namespace GlorifiedBody.Editor.Automation
{
    /// <summary>Round 483: how SkinnedMeshRenderer.BakeMesh places a figure's skins (BodyRest). Batch: tools/unity.sh exec GlorifiedBody.Editor.Automation.BakeProbe.Run</summary>
    public static class BakeProbe
    {
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Enemies/soldier_rifle.prefab");
            GameObject go = Object.Instantiate(prefab);
            foreach (SkinnedMeshRenderer s in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                s.updateWhenOffscreen = true;
                var f = new Mesh(); s.BakeMesh(f, false);
                var t = new Mesh(); s.BakeMesh(t, true);
                Debug.Log($"[BakeProbe] {s.name}: lossy {s.transform.lossyScale} local {s.transform.localScale} parent {(s.transform.parent ? s.transform.parent.name + " " + s.transform.parent.lossyScale : "-")} root {(s.rootBone ? s.rootBone.name + " " + s.rootBone.lossyScale : "-")} | skin world {s.bounds.size} | false {f.bounds.size} | true {t.bounds.size} | shared {s.sharedMesh.bounds.size}");
            }
            Object.DestroyImmediate(go);
        }
    }
}
#endif
