#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Interaction;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 618 (Bruno, 2026-12-07): "physics objects get illuminated normally; it's the grabbable/interatble objects like pills, docs,
    /// door switches. that don't get illuminated". The interactables are unlit, so the player always sees them: the pickups
    /// (Act1HoldFixes.UnlitPickups), the levers (Act1Shortcuts.Unlit) and, here, the switches (FlagSwitch), the halon abort button
    /// (HalonAbort) and the UPS units (UpsUnit). The physics props take the room light: the crate material (PropAssets.CrateMaterial)
    /// is lit now. The build runs World. Patch runs on the saved scenes, with no rebuild, and is safe to run again.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1InteractLight.Patch
    /// </summary>
    public static class Act1InteractLight
    {
        /// <summary>The switch kinds that round 618 makes unlit (the levers and the pickups have their own passes).</summary>
        public static readonly System.Type[] SwitchKinds = { typeof(FlagSwitch), typeof(HalonAbort), typeof(UpsUnit), typeof(DoorLever) };

        /// <summary>A material that the pass leaves as it is: no material, text, or a screen (Act1HoldFixes.Lit).</summary>
        private static bool Keep(Material m) => !Act1HoldFixes.Lit(m);

        /// <summary>Every shown renderer of every switch under root (the whole open scene when root is null) takes the unlit copies of its
        /// materials (Act1Logs.PickupMaterial). A hidden placeholder stays as it is. The count of material slots changed.</summary>
        public static int Switches(Transform root)
        {
            int n = 0;
            foreach (System.Type kind in SwitchKinds)
            {
                IEnumerable<Component> found = root != null
                    ? root.GetComponentsInChildren(kind, true)
                    : Object.FindObjectsByType(kind, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>();
                foreach (Component s in found)
                    foreach (Renderer r in s.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r.enabled || r is TMPro.TMP_SubMesh || r.GetComponent<TMPro.TMP_Text>() != null) continue;
                        Material[] mats = r.sharedMaterials;
                        bool changed = false;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (Keep(mats[i])) continue;
                            Material u = Act1Logs.PickupMaterial(mats[i]);
                            if (u == mats[i]) continue;
                            mats[i] = u;
                            changed = true;
                            n++;
                        }
                        if (changed) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); }
                    }
            }
            AssetDatabase.SaveAssets();
            return n;
        }

        /// <summary>The build (Act1World.Build, after the levers of Act1Shortcuts.World).</summary>
        public static void World(GameObject world)
        {
            PropAssets.CrateMaterial(); // lit (round 618): the crates in the build take the room light
            Debug.Log($"[Act1InteractLight] {Switches(world.transform)} material slots of the switches unlit");
        }

        /// <summary>The saved scenes (Act1, then the ward slice): the switches unlit, the crate material lit. No rebuild.</summary>
        public static void Patch()
        {
            Material crate = PropAssets.CrateMaterial();
            Debug.Log($"[Act1InteractLight] the crate material {crate.name} uses {crate.shader.name}");
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = Switches(null);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Act1InteractLight] {scene.name}: {n} material slots of the switches unlit");
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
