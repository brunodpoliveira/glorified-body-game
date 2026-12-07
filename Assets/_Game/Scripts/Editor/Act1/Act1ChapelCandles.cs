#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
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
    /// The candle stand of the chapel G4 (Chapel_Candles, the stock candelabrum of Act1Rooms399) away from the pew (Bruno, 2026-12-07:
    /// "the candles are too close to the chair"). Round 399 put its foot at the end of a pew, and the candles touched the seat.
    /// The patch moves the whole stand (the stock model, the hidden boxes with their colliders, and its fill light) round the ring at the
    /// same distance from the altar, the smallest move that gives Clearance to every pew. The new place keeps clear of every doorway of G4,
    /// of every collider and small renderer, and in the view of its own camera (Cam_G4_candles) when a place allows it.
    /// A stand with Clearance to every pew does not move, so the patch is safe to run again.
    /// In the build (Act1World, after Act1ChapelDocs) and on the saved scene with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1ChapelCandles.Patch. The stills: ...Act1ChapelCandles.Stills.
    /// </summary>
    public static class Act1ChapelCandles
    {
        public const string Name = "Chapel_Candles", Model = Name + "_Model", Light = "Fill_" + Name, Camera = "Cam_G4_candles";
        /// <summary>The least level gap (m) from the stand to any pew.</summary>
        public const float Clearance = 0.5f;

        public static void Patch()
        {
            string path = Act1World.ScenePath;
            if (!File.Exists(path)) return;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Room room = Act1ChapelDocs.Get();
            if (room == null) { Debug.LogWarning("[Act1ChapelCandles] no G4"); return; }
            Debug.Log("[Act1ChapelCandles] " + Build(room));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void World(GameObject world)
        {
            Room room = Act1ChapelDocs.Get();
            Debug.Log("[Act1ChapelCandles] " + (room != null ? Build(room) : "no G4"));
        }

        /// <summary>The top pieces of the stand: every thing of the room named Chapel_Candles*, and its fill light.</summary>
        public static List<Transform> Group(Room room)
        {
            var all = room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(Name) || t.name == Light).ToList();
            return all.Where(t => !all.Any(o => o != t && t.IsChildOf(o))).ToList();
        }

        /// <summary>The level bounds of the stand's model (its shown renderers).</summary>
        public static Bounds Stand(Room room)
        {
            Transform m = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Model);
            Renderer[] rs = m != null ? m.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray() : new Renderer[0];
            if (rs.Length == 0) return new Bounds();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>The pews: the shown stock pews (Pew_i_Model) and the boxes with their colliders (Pew_i).</summary>
        public static Bounds[] Pews(Room room) => room.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.StartsWith("Pew_"))
            .SelectMany(t => t.GetComponents<Renderer>().Where(r => r.enabled).Select(r => r.bounds)
                .Concat(t.GetComponents<Collider>().Where(c => c.enabled && !c.isTrigger).Select(c => c.bounds)))
            .ToArray();

        /// <summary>The level gap (m) between two boxes: 0 when they overlap.</summary>
        public static float Gap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float PewGap(Room room, Bounds stand) => Pews(room).Select(p => Gap(stand, p)).DefaultIfEmpty(99f).Min();

        public static string Build(Room room)
        {
            Physics.SyncTransforms();
            Bounds stand = Stand(room);
            if (stand.size == Vector3.zero) return "no " + Model;
            float now = PewGap(room, stand);
            if (now >= Clearance) return $"the stand at {stand.center:F2} is {now:0.00} m from the nearest pew: no move";

            List<Transform> group = Group(room);
            Vector3 c = Act1ChapelDocs.Middle(room);
            Vector3 foot = new Vector3(stand.center.x, room.BaseY, stand.center.z);
            Vector3 from = foot - c;
            float radius = new Vector2(from.x, from.z).magnitude;
            FixedCamera cam = room.GetComponentsInChildren<FixedCamera>(true).FirstOrDefault(k => k.name == Camera);
            Renderer[] small = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && Act1CheriPlaques.Small(r) && r.GetComponentInParent<ParticleSystem>() == null && !group.Any(g => r.transform.IsChildOf(g))).ToArray();
            Vector3 half = new Vector3(stand.extents.x + 0.05f, stand.extents.y - 0.03f, stand.extents.z + 0.05f);

            // The stand's own colliders are out of the search: it leaves its place.
            Collider[] own = group.SelectMany(g => g.GetComponentsInChildren<Collider>()).Where(x => x.enabled).ToArray();
            foreach (Collider x in own) x.enabled = false;
            Physics.SyncTransforms();
            var no = new List<string>();
            Vector3? best = null, seen = null;
            foreach (float dr in new[] { 0f, -0.3f, 0.3f, -0.6f })
                for (float step = 2f; step <= 60f && seen == null; step += 2f)
                    foreach (float s in new[] { 1f, -1f })
                    {
                        Vector3 d = Quaternion.AngleAxis(s * step, Vector3.up) * Act1ChapelDocs.Level(from);
                        Vector3 at = c + d * (radius + dr);
                        Vector3 move = at - foot;
                        Bounds there = stand;
                        there.center += move;
                        float gap = PewGap(room, there);
                        if (gap < Clearance) continue;
                        string door = Act1ChapelDocs.Doorway(room, c, d, Mathf.Max(stand.extents.x, stand.extents.z));
                        if (door != null) { no.Add($"{s * step:0}° {door}"); continue; }
                        if (radius + dr + Mathf.Max(stand.extents.x, stand.extents.z) > Act1ChapelDocs.WallRadius - 0.1f) { no.Add($"{s * step:0}° the wall"); continue; }
                        if (!Act1ChapelDocs.Clear(there.center + Vector3.up * 0.03f, half, Quaternion.identity, small, null, out string what)) { no.Add($"{s * step:0}° {what}"); continue; }
                        best ??= move;
                        if (cam == null || InView(cam, there)) { seen = move; break; }
                    }
            foreach (Collider x in own) x.enabled = true;
            Vector3? pick = seen ?? best;
            if (pick == null) return $"the stand is {now:0.00} m from a pew; NO PLACE: {string.Join(", ", no.Take(12))}";

            foreach (Transform t in group) t.position += pick.Value;
            Physics.SyncTransforms();
            Bounds moved = Stand(room);
            return $"the stand {now:0.00} m from a pew -> moved {pick.Value.magnitude:0.00} m to {moved.center:F2}, {PewGap(room, moved):0.00} m from the nearest pew, "
                + $"{Act1ChapelDocs.FromWayIn(room, moved.center):0}° from the way in, {(cam == null ? "no " + Camera : InView(cam, moved) ? "in view of " + Camera : "OUT of view of " + Camera)} ({group.Count} pieces)";
        }

        /// <summary>The stand's middle is inside the camera's frame, with a margin.</summary>
        public static bool InView(FixedCamera cam, Bounds b)
        {
            Vector3 to = b.center - cam.transform.position;
            return Vector3.Angle(cam.transform.forward, to) < cam.fieldOfView * 0.45f && to.magnitude > 0.6f;
        }

        /// <summary>Every G4 camera that has the stand in view, and a close view. Nothing is saved.</summary>
        public static void Stills()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string folder = Act1ChapelDocs.StillsFolder;
            Directory.CreateDirectory(folder);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            Room room = Act1ChapelDocs.Get();
            if (room == null) return;
            Bounds b = Stand(room);
            foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true))
            {
                Vector3 to = b.center - cam.transform.position;
                if (Vector3.Angle(cam.transform.forward, to) > cam.fieldOfView * 0.6f) continue;
                Act1ArtPuzzleLock.Shot(Path.Combine(folder, $"candles_game_{cam.name}.png"), cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            }
            Vector3 c = Act1ChapelDocs.Middle(room);
            Vector3 eye = b.center + Act1ChapelDocs.Level(c - b.center) * 2.4f + Vector3.up * 0.9f;
            Act1ArtPuzzleLock.Shot(Path.Combine(folder, "candles_close.png"), eye, Quaternion.LookRotation(b.center - eye), 60f);
            Debug.Log($"[Act1ChapelCandles] stills in {folder}, the stand {PewGap(room, b):0.00} m from the nearest pew");
        }
    }
}
#endif
