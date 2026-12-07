#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GlorifiedBody.Automation;

namespace GlorifiedBody.Editor.Automation
{
    /// <summary>
    /// Edit-mode pictures of the built shapes of the level manifest, for Bruno's review (2026-12-06).
    /// The list (-gbList) is a TSV: id, room, name regex, label. For each line the tool finds the objects of [World]/[room]
    /// whose name matches, and writes two pictures: a close three-quarter view, and the view of the room's fixed camera
    /// that sees the objects best. It only reads the scene: it never saves it.
    /// Batch (needs graphics): tools/unity.sh exec GlorifiedBody.Editor.Automation.BuiltShapeShots.Run -gbList FILE [-gbScene Act1]
    /// </summary>
    public static class BuiltShapeShots
    {
        public static void Run()
        {
            string scene = AutomationArgs.Get("-gbScene", "Act1");
            string list = AutomationArgs.Get("-gbList", "");
            string runDir = AutomationArgs.Get("-gbRunDir", Path.Combine(Directory.GetCurrentDirectory(), "Temp", "shapes"));
            string outDir = Path.Combine(runDir, "shots");
            Directory.CreateDirectory(outDir);
            if (!File.Exists(list)) { Debug.LogError("[Shapes] no list: " + list); EditorApplication.Exit(1); return; }
            EditorSceneManager.OpenScene(AutomationArgs.ScenePath(scene), OpenSceneMode.Single);

            GameObject world = GameObject.Find("[World]");
            if (world == null) { Debug.LogError("[Shapes] no [World]"); EditorApplication.Exit(1); return; }

            var camGo = new GameObject("[BuiltShapeShots]") { hideFlags = HideFlags.HideAndDontSave };
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 300f;
            if (Camera.main != null) { cam.clearFlags = Camera.main.clearFlags; cam.backgroundColor = Camera.main.backgroundColor; }

            int ok = 0, lines = 0;
            foreach (string raw in File.ReadAllLines(list))
            {
                if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("#")) continue;
                string[] f = raw.Split('\t');
                if (f.Length < 3) continue;
                lines++;
                string id = f[0], room = f[1];
                var rx = new Regex(f[2], RegexOptions.IgnoreCase);
                Transform roomT = world.transform.Find("[" + room + "]");
                if (roomT == null) { Debug.LogError($"[Shapes] {id}: no room [{room}]"); continue; }

                var renderers = new List<Renderer>();
                foreach (Transform t in roomT.GetComponentsInChildren<Transform>(true))
                {
                    if (!rx.IsMatch(t.name)) continue;
                    string p = PathOf(t, roomT);
                    if (p.Contains("[Lights]") || p.Contains("[Cameras]") || p.Contains("Debris")) continue;
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
                        if (r.enabled && !renderers.Contains(r) && !(r is ParticleSystemRenderer)) renderers.Add(r);
                }
                if (renderers.Count == 0) { Debug.LogError($"[Shapes] {id}: nothing matches '{f[2]}' in [{room}]"); continue; }
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                Bounds roomB = RoomBounds(roomT, b);

                // 1. The close view: only the objects (a free layer), on a plain grey ground, three-quarters and a little above.
                const int Solo = 31;
                var layers = new Dictionary<GameObject, int>();
                foreach (Renderer r in renderers) { if (!layers.ContainsKey(r.gameObject)) layers[r.gameObject] = r.gameObject.layer; r.gameObject.layer = Solo; }
                Vector3 toRoom = roomB.center - b.center; toRoom.y = 0f;
                if (toRoom.sqrMagnitude < 0.01f) toRoom = Vector3.back;
                Vector3 dir = Quaternion.Euler(0f, 30f, 0f) * toRoom.normalized;
                dir = (dir + Vector3.up * 0.6f).normalized;
                cam.fieldOfView = 40f;
                float radius = Mathf.Max(0.05f, b.extents.magnitude);
                float dist = Mathf.Max(0.25f, radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f);
                cam.transform.position = b.center + dir * dist;
                cam.transform.rotation = Quaternion.LookRotation(b.center - cam.transform.position);
                CameraClearFlags flags = cam.clearFlags; Color bg = cam.backgroundColor; int mask = cam.cullingMask;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.32f, 0.33f, 0.35f); cam.cullingMask = 1 << Solo;
                if (ShotRenderer.Render(cam, Path.Combine(outDir, id + "_close.png"))) ok++;
                cam.clearFlags = flags; cam.backgroundColor = bg; cam.cullingMask = mask;
                foreach (var kv in layers) kv.Key.layer = kv.Value;

                // 2. The room's fixed camera that sees the centre of the objects, the nearest first.
                Transform best = null; float bestD = float.MaxValue; float bestFov = 60f;
                foreach (Transform c in roomT.GetComponentsInChildren<Transform>(true))
                {
                    if (!c.name.StartsWith("Cam_") && !c.name.StartsWith("ShotPoint_Cam_")) continue;
                    var sp = c.GetComponent<GlorifiedBody.Level.Build.ShotPoint>();
                    Camera cc = c.GetComponentInChildren<Camera>(true);
                    float fov = sp != null ? sp.fieldOfView : cc != null ? cc.fieldOfView : 60f;
                    cam.transform.SetPositionAndRotation(c.position, c.rotation);
                    cam.fieldOfView = fov;
                    Vector3 v = cam.WorldToViewportPoint(b.center);
                    if (v.z <= 0f || v.x < 0.05f || v.x > 0.95f || v.y < 0.05f || v.y > 0.95f) continue;
                    if (v.z < bestD) { bestD = v.z; best = c; bestFov = fov; }
                }
                if (best != null)
                {
                    cam.transform.SetPositionAndRotation(best.position, best.rotation);
                    cam.fieldOfView = bestFov;
                    if (ShotRenderer.Render(cam, Path.Combine(outDir, id + "_cam.png"))) ok++;
                    // The box of the objects on that picture (viewport, 0 to 1, y up), for the sheet.
                    float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                        Vector3 v = cam.WorldToViewportPoint(corner);
                        if (v.z <= 0f) continue;
                        x0 = Mathf.Min(x0, v.x); y0 = Mathf.Min(y0, v.y); x1 = Mathf.Max(x1, v.x); y1 = Mathf.Max(y1, v.y);
                    }
                    File.AppendAllText(Path.Combine(outDir, "boxes.tsv"), $"{id}\t{Mathf.Clamp01(x0):F4}\t{Mathf.Clamp01(y0):F4}\t{Mathf.Clamp01(x1):F4}\t{Mathf.Clamp01(y1):F4}\n");
                    Debug.Log($"[Shapes] {id}: {renderers.Count} renderers, camera {best.name}");
                }
                else Debug.Log($"[Shapes] {id}: {renderers.Count} renderers, no fixed camera sees it");
            }
            Object.DestroyImmediate(camGo);
            Debug.Log($"[Shapes] {ok} pictures for {lines} lines");
            EditorApplication.Exit(ok > 0 ? 0 : 1);
        }

        private static Bounds RoomBounds(Transform roomT, Bounds fallback)
        {
            Transform shell = roomT.Find("[Room]");
            Renderer[] rs = (shell != null ? shell : roomT).GetComponentsInChildren<Renderer>(false);
            if (rs.Length == 0) return fallback;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) if (r.bounds.size.magnitude < 200f) b.Encapsulate(r.bounds);
            return b;
        }

        private static string PathOf(Transform t, Transform stop)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null && x != stop; x = x.parent) p = x.name + "/" + p;
            return p;
        }
    }
}
#endif
