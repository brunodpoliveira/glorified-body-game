#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// The grenades in flight (sweep item 12 of 2026-11-20): the stock models W8a (the 40 mm grenade) and W9a (the M18 smoke grenade),
    /// imported by tools/props_stock.sh as Art/Shared/Props/grenade_40mm and smoke_grenade, nested in prefabs under
    /// Resources/Grenades/ so EnemyGrenade loads them in play. Its pivot at the middle of the model, its long axis along +z (the flight).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Props.GrenadeModels.Build
    /// </summary>
    public static class GrenadeModels
    {
        public const string Folder = "Assets/_Game/Resources/Grenades";

        public static void Build()
        {
            System.IO.Directory.CreateDirectory(Folder);
            int made = 0;
            foreach ((string thing, string name) in new[] { ("grenade_40mm", "PF_grenade_40mm"), ("smoke_grenade", "PF_smoke_grenade") })
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Shared/Props/{thing}/PF_Shared_{thing}.prefab");
                if (src == null) { Debug.LogError($"[GrenadeModels] no prop {thing}: run tools/props_stock.sh {thing}"); continue; }
                var root = new GameObject(name);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                inst.transform.SetParent(root.transform, false);
                Bounds b = new Bounds();
                bool first = true;
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                // The long axis along +z (the flight), the middle at the pivot.
                if (b.size.y >= b.size.x && b.size.y >= b.size.z) inst.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                else if (b.size.x >= b.size.z) inst.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                first = true;
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                inst.transform.position -= b.center;
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{name}.prefab");
                Object.DestroyImmediate(root);
                Debug.Log($"[GrenadeModels] {name}: {b.size.x:0.000} x {b.size.y:0.000} x {b.size.z:0.000} m");
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[GrenadeModels] {made} of 2 grenade models in {Folder}");
        }
    }
}
#endif
