#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The coverage rule (Act1Cameras.AddForCoverage) on the saved Act1 scene, for a few rooms, with no full build (2026-11-29: the move
    /// of Bench_B in G20 and the glass repair of G13b opened floor that no camera framed: 11 points). Each room gets a DemoRoom made from
    /// its Room component (its id and its rect). First the pass with no new camera (a zone patch), then, for the points that stay, the
    /// pass that can add a camera, then the 180 rule on those rooms (keep every point). The scene saves only when fewer points fail and
    /// no more exits are out of view. Then bake the sight of the rooms: GB_SIGHT_ROOMS=G20,G13b ... Act1CameraSight.Bake.
    /// Batch: GB_COVER_ROOMS=G20,G13b tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1CoverageFix.Run
    /// </summary>
    public static class Act1CoverageFix
    {
        public static void Run()
        {
            string list = System.Environment.GetEnvironmentVariable("GB_COVER_ROOMS");
            if (string.IsNullOrEmpty(list)) list = "G20,G13b";
            var ids = new HashSet<string>(list.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            GameObject world = GameObject.Find("[World]");
            if (world == null) { Debug.LogError("[CoverageFix] no [World] root"); return; }
            int solid = 1 << LayerMask.NameToLayer("Default");
            Room[] all = world.GetComponentsInChildren<Room>(true);

            var rooms = new Dictionary<string, DemoRoom>();
            ConstructorInfo ctor = typeof(DemoRoom).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
                new[] { typeof(RoomSpec), typeof(GameObject), typeof(GlorifiedBody.Characters.CharacterCatalog), typeof(WallLedger) }, null);
            foreach (Room r in all.Where(r => ids.Contains(r.id)))
            {
                // The ctor makes [Room], [Props], [Figures] and [Story] when they are not there: a room of the saved scene has them all.
                foreach (string child in new[] { "[Room]", "[Props]", "[Figures]", "[Story]" })
                    if (r.transform.Find(child) == null) Debug.LogWarning($"[CoverageFix] {r.id}: no {child}; the wrap makes an empty one");
                var spec = new RoomSpec { Id = r.id, Title = r.title, Floor = r.floor, X0 = r.rect.x, Z0 = r.rect.y, X1 = r.rect.z, Z1 = r.rect.w, Height = r.height };
                var room = (DemoRoom)ctor.Invoke(new object[] { spec, r.gameObject, null, null });
                room.Cameras.AddRange(r.GetComponentsInChildren<FixedCamera>(true));
                rooms[r.id] = room;
            }
            foreach (string id in ids) if (!rooms.ContainsKey(id)) Debug.LogWarning($"[CoverageFix] no room {id}");

            FixedCameraDirector director = Object.FindFirstObjectByType<FixedCameraDirector>(FindObjectsInactive.Include);
            int Uncovered(string tag)
            {
                Physics.SyncTransforms();
                CameraCoverage.Report rep = CameraCoverage.Check(director, CameraCoverage.GameRoomNear, false);
                Debug.Log($"[CoverageFix] {tag}: {rep}");
                return rep.Uncovered.Count;
            }
            int ExitsOut()
            {
                Physics.SyncTransforms();
                int n = 0;
                foreach (Room r in all)
                    foreach (Room.Exit e in r.exits)
                        if (!e.noShot && !Act1Cameras.ExitShows(world, r, e, solid)) n++;
                return n;
            }

            int before = Uncovered("before"), exits0 = ExitsOut();
            Debug.Log($"[CoverageFix] before: {exits0} exits out of view");
            if (before == 0) { Debug.Log("[CoverageFix] nothing to do"); return; }

            Debug.Log($"[CoverageFix] {CameraCoverage.MakeSightProxies()} sight proxies");
            var added = new List<string>();
            try
            {
                added.AddRange(Act1Cameras.AddForCoverage(rooms, patchOnly: true));
                if (Uncovered("after the zone patches") > 0) added.AddRange(Act1Cameras.AddForCoverage(rooms));
                if (added.Count > 0)
                    foreach (string line in Act1Cameras.FixFlips(world, Act1Cameras.Owners(rooms.Values), "the coverage fix", keepAll: true))
                        Debug.Log("[CoverageFix] flips: " + line);
            }
            finally { CameraCoverage.DropSightProxies(); }

            int after = Uncovered("after"), exits1 = ExitsOut();
            Debug.Log($"[CoverageFix] after: {after} points (was {before}), {exits1} exits out of view (was {exits0}), {added.Count} cameras added");
            foreach (string a in added) Debug.Log("[CoverageFix] added " + a);
            if (after >= before || exits1 > exits0)
            {
                Debug.LogError("[CoverageFix] not saved: the pass did not make the coverage better, or it put an exit out of view");
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CoverageFix] saved " + Act1World.ScenePath);
        }
    }
}
#endif
