#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The Theater H4 teaches mk_erebus (Bruno, 2026-12-05: "every room teaches one power: warspite, erebus, then orzabal. as it is the
    /// theater control room can be passed without using erebus power"; "remove the glass break solution; make sure to have the flamable
    /// bed as the alternate solution"). Fire on the nurse, or on the drapes of the surgery table, rings the alarm, and the alarm opens
    /// the doors. Two fixes in the saved scenes (the builders DemoHold and GlassPanes.BoothDoor make the same on the next build):
    ///   1. The booth door is Invincible glass with no lock target. Before, two blasts of mk_warspite or the gurney thrown at it broke it.
    ///      GlassDoor also does this when the level wakes, so a scene that misses this patch still holds.
    ///   2. The fire of the drapes burns on the table. The table and the gurney changed places on 2026-11-16, and the flames stayed at
    ///      the old place, over the gurney, 4.5 m from the drapes. Now the flames stand over the drapes and cover the whole table.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1TheaterFixes.Patch
    /// </summary>
    public static class Act1TheaterFixes
    {
        public const string DrapesName = "Drapes", FlamesName = "Drape_Flames", FireName = "Fire";

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string done = Apply();
                Debug.Log($"[Act1TheaterFixes] {scene.name}: {done}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        /// <summary>Both fixes in the open scene. Returns what it did.</summary>
        public static string Apply()
        {
            int doors = 0;
            foreach (GlassDoor door in Object.FindObjectsByType<GlassDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                GlorifiedBody.Editor.Destruction.GlassPanes.BoothDoor(door);
                doors++;
            }
            return $"{doors} booth door(s) Invincible; the drape fire: {MoveDrapeFire()}";
        }

        /// <summary>Moves the flames of the drapes over the drapes, and sizes the fire to the table. Run again, it moves nothing.</summary>
        public static string MoveDrapeFire()
        {
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform drapes = all.FirstOrDefault(t => t.name == DrapesName);
            Transform flames = all.FirstOrDefault(t => t.name == FlamesName);
            if (drapes == null || flames == null) return "no drapes or no flames here";
            Bounds cloth = drapes.TryGetComponent(out Renderer r) ? r.bounds
                : drapes.TryGetComponent(out Collider c) ? c.bounds : new Bounds(drapes.position, Vector3.one * 0.5f);
            Transform fire = flames.Find(FireName);
            Vector3 from = fire != null ? fire.position : flames.Cast<Transform>().Aggregate(Vector3.zero, (a, t) => a + t.position) / Mathf.Max(1, flames.childCount);
            Vector3 delta = new Vector3(cloth.center.x - from.x, 0f, cloth.center.z - from.z);
            foreach (Transform child in flames.Cast<Transform>().ToArray())
            {
                Undo.RecordObject(child, "drape fire");
                child.position += delta;
                EditorUtility.SetDirty(child);
            }
            if (fire != null && fire.TryGetComponent(out FireFx fx))
            {
                fx.size = new Vector3(Mathf.Max(0.5f, cloth.size.x), fx.size.y, Mathf.Max(0.3f, cloth.size.z));
                EditorUtility.SetDirty(fx);
            }
            return $"moved {delta.magnitude:0.00} m to {cloth.center.x:0.00}, {cloth.center.z:0.00} (the drapes {cloth.size.x:0.00} x {cloth.size.z:0.00} m)";
        }
    }
}
#endif
