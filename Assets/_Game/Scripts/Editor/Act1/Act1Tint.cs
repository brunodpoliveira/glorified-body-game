#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The purple and electric blue tint of the hospital (CANON rounds 84, 88, 89; round 470: a coloured ambient for each room, as
    /// the level has no light maps). Apply puts a RoomTint on every room of the hospital in both scenes: the ward (W) and the
    /// floor below the stair (G, S1). Not on W16 (its own teal, round 452), the Hold (white, round 278 OPEN), the brain sector,
    /// the unfinished wing, the shop, the toll yard and the car park. The stills come from the play run (PerfPlaythrough,
    /// GB_PERF_TINT): a batch editor never ends a frame, so it keeps the first ambient probe it uploads.
    /// </summary>
    public static class Act1Tint
    {
        /// <summary>The share of the ambient in purple and blue (PROPOSED, round 470).</summary>
        public const float Strength = 0.6f;

        public static bool Hospital(string id) =>
            id == "S1" || (id.StartsWith("G") && id.Length > 1 && char.IsDigit(id[1])) || (id.StartsWith("W") && id != "W16" && id.Length > 1 && char.IsDigit(id[1]));

        public static void Apply()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0, off = 0;
                foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    bool want = Hospital(room.id);
                    bool has = room.TryGetComponent(out RoomTint tint);
                    if (!want)
                    {
                        if (has) { Object.DestroyImmediate(tint); off++; }
                        continue;
                    }
                    if (!has) tint = room.gameObject.AddComponent<RoomTint>();
                    tint.strength = Strength;
                    n++;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Act1Tint] {scene.name}: the tint on {n} rooms, {off} taken off, saved");
            }
        }
    }
}
#endif
