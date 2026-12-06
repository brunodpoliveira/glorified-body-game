#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// A dump of the things in some rooms of the saved Act1 scenes: each object's path, active state, prefab source, renderer,
    /// world bounds and components (2026-12-06, the placed-art work: what is a model and what is a box).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlacedArtDump.Dump (GB_DUMP_ROOMS=H4,W5; writes runs/placed_art_dump.txt).
    /// </summary>
    public static class Act1PlacedArtDump
    {
        public static void Dump()
        {
            string env = System.Environment.GetEnvironmentVariable("GB_DUMP_ROOMS");
            var ids = new HashSet<string>((string.IsNullOrEmpty(env) ? "" : env).Split(',').Where(s => s.Length > 0));
            var lines = new List<string>();
            string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.00},{1:0.00},{2:0.00}", v.x, v.y, v.z);
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(r => r.id))
                {
                    if (ids.Count > 0 && !ids.Contains(room.id)) continue;
                    lines.Add($"## {scene.name} {room.id} at {F(room.transform.position)} rect {room.rect}");
                    foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                    {
                        int depth = 0;
                        for (Transform p = t.parent; p != null && p != room.transform; p = p.parent) depth++;
                        if (depth > 3) continue;
                        string rel = t.name;
                        for (Transform p = t.parent; p != null && p != room.transform; p = p.parent) rel = p.name + "/" + rel;
                        GameObject src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject);
                        bool root = PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject);
                        if (src != null && !root) continue; // the inside of a prefab instance
                        string prefab = src != null ? Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(src)) : "";
                        var r = t.GetComponent<Renderer>();
                        string mesh = t.GetComponent<MeshFilter>() != null && t.GetComponent<MeshFilter>().sharedMesh != null ? t.GetComponent<MeshFilter>().sharedMesh.name : "";
                        Bounds b = Act1Audit.Bounds(t.gameObject);
                        string comps = string.Join(" ", t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is MeshFilter)).Select(c => c.GetType().Name));
                        lines.Add($"{rel} | act {t.gameObject.activeInHierarchy} | pf {prefab} | mesh {mesh} | ren {(r != null ? r.enabled.ToString() : "-")} | min {F(b.min)} max {F(b.max)} | {comps}");
                    }
                }
            }
            string outPath = Path.GetFullPath("runs/placed_art_dump.txt");
            File.WriteAllText(outPath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            Debug.Log($"[Act1PlacedArtDump] {lines.Count} lines to {outPath}");
        }
        /// <summary>The size of some stock prefabs at scale 1 and yaw 0 (x, y, z in metres), their centre over the pivot, and their parts.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlacedArtDump.Prefabs (GB_DUMP_THINGS=gurney,coffee_mug; writes runs/placed_art_prefabs.txt).</summary>
        public static void Prefabs()
        {
            string env = System.Environment.GetEnvironmentVariable("GB_DUMP_THINGS") ?? "";
            var lines = new List<string>();
            string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000}", v.x, v.y, v.z);
            foreach (string thing in env.Split(',').Where(s => s.Length > 0))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{thing}/PF_Shared_{thing}.prefab");
                if (prefab == null) { lines.Add(thing + " | no prefab"); continue; }
                var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Bounds b = Act1Audit.Bounds(m);
                string parts = string.Join(" ", m.GetComponentsInChildren<Renderer>(true).Select(r => r.name + "[" + string.Join("+", r.sharedMaterials.Where(x => x != null).Select(x => x.name)) + "]"));
                lines.Add($"{thing} | size {F(b.size)} | centre {F(b.center)} | {parts}");
                Object.DestroyImmediate(m);
            }
            File.WriteAllText(Path.GetFullPath("runs/placed_art_prefabs.txt"), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }
        /// <summary>The prefab sizes (GB_DUMP_THINGS), then the frames of the fixed cameras (-gbCams, as Act1Stills.Cameras) into
        /// runs/stills/cameras: one Unity start for both. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlacedArtDump.PrefabsAndFrames -gbCams Cam_H4_*</summary>
        public static void PrefabsAndFrames()
        {
            Prefabs();
            Act1Stills.Cameras();
        }
        /// <summary>
        /// The frame fill (Act1FrameRuleTests) of the cameras of some rooms (GB_DUMP_ROOMS), with all things in, then with each thing of
        /// GB_FILL_OFF out, then with each try of GB_FILL_TRY ("Name@x,z,yaw[,foot y];..." in world metres) in its place. Writes runs/placed_art_fills.txt.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlacedArtDump.Fills
        /// </summary>
        public static void Fills()
        {
            var ids = new HashSet<string>((System.Environment.GetEnvironmentVariable("GB_DUMP_ROOMS") ?? "").Split(',').Where(s => s.Length > 0));
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            int solid = 1 << LayerMask.NameToLayer("Default");
            var cams = Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.GetComponentInParent<Room>(true) != null && ids.Contains(c.GetComponentInParent<Room>(true).id)).OrderBy(c => c.name).ToList();
            var lines = new List<string>();
            string Measure()
            {
                GlorifiedBody.Automation.CameraCoverage.MakeSightProxies();
                var parts = new List<string>();
                foreach (var cam in cams)
                {
                    Room own = cam.GetComponentInParent<Room>(true);
                    float f = GlorifiedBody.Automation.CameraCoverage.FrameFill(cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid,
                        GlorifiedBody.Automation.CameraCoverage.WallNear, own.BaseY, own);
                    parts.Add($"{cam.name} {f * 100f:0.0}");
                }
                GlorifiedBody.Automation.CameraCoverage.DropSightProxies();
                return string.Join(" | ", parts);
            }
            GameObject Named(string n) => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == n)?.gameObject;
            foreach (var cam in cams) lines.Add($"{cam.name}: at {cam.transform.position}, yaw {cam.transform.eulerAngles.y:0}, pitch {cam.transform.eulerAngles.x:0}, fov {cam.fieldOfView:0}");
            lines.Add("ALL IN: " + Measure());
            foreach (string n in (System.Environment.GetEnvironmentVariable("GB_FILL_OFF") ?? "").Split(',').Where(s => s.Length > 0))
            {
                GameObject g = Named(n);
                if (g == null) { lines.Add(n + " OFF: not found"); continue; }
                g.SetActive(false);
                lines.Add(n + " OFF: " + Measure());
                g.SetActive(true);
            }
            foreach (string t in (System.Environment.GetEnvironmentVariable("GB_FILL_TRY") ?? "").Split(';').Where(s => s.Contains("@")))
            {
                string[] kv = t.Split('@');
                float[] v = kv[1].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                GameObject g = Named(kv[0]);
                if (g == null) { lines.Add(t + ": not found"); continue; }
                Vector3 pos = g.transform.position;
                Quaternion rot = g.transform.rotation;
                Bounds b = Act1Audit.Bounds(g);
                g.transform.rotation = Quaternion.Euler(0f, v[2], 0f);
                Bounds b2 = Act1Audit.Bounds(g);
                g.transform.position += new Vector3(v[0] - b2.center.x, v.Length > 3 ? v[3] - b2.min.y : 0f, v[1] - b2.center.z);
                lines.Add(t + ": " + Measure());
                g.transform.SetPositionAndRotation(pos, rot);
            }
            File.WriteAllText(Path.GetFullPath("runs/placed_art_fills.txt"), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }
    }
}
#endif
