#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// What stands in the kept garden of G18 that is not the garden (round 541, Bruno: "take a look at this supercomputer object sticking
    /// out in the garden"). Lists every renderer whose bounds enter the garden's volume (the plan frame x 43 to 66, z 0 to -20, from the
    /// ground to 8 m) and that is not under the garden's own group, with its room and its path. Read only: it saves nothing.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.GardenCheck.Run
    /// </summary>
    public static class GardenCheck
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room g18 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G18");
            if (g18 == null) { Debug.LogError("[GardenCheck] no room G18"); return; }
            Vector3 o = g18.transform.position;
            var garden = new Bounds();
            garden.SetMinMax(o + new Vector3(43.6f, -0.5f, -19.6f), o + new Vector3(66.6f, 8f, -0.25f));
            int n = 0;
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null || !r.bounds.Intersects(garden)) continue;
                string path = Path(r.transform);
                if (path.Contains(Act1DiningWindow.Group) || path.Contains(Act1DiningWindow.WallGroup)) continue;
                Room room = r.GetComponentInParent<Room>(true);
                Bounds b = r.bounds;
                Debug.Log($"[GardenCheck] {r.name} in {(room != null ? room.id : "-")}, {(r.gameObject.activeInHierarchy && r.enabled ? "drawn" : "off")}: " +
                    $"plan min {b.min - o} max {b.max - o}; {path}");
                n++;
            }
            Debug.Log($"[GardenCheck] {n} renderers in the garden that are not the garden");
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
#endif
