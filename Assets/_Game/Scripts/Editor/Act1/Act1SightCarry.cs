#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The baked camera sight (round 449, CameraSight) through a rebuild (2026-12-14, the full build of rounds 732 to 738). The bake of every
    /// camera takes about 28 small night runs (Act1CameraSight.Bake, a whole run froze the PC twice), and a rebuild made every camera new, so
    /// the build lost all of it. Read takes the lists of the saved scene before the build replaces it. Apply puts them back on the built scene,
    /// only on a camera of the same path, position, rotation and field of view, and in its lists only a renderer or a lamp that stands where it
    /// stood (the same path and the same box, or the same place and range). A renderer that moved, or that is new, is never hidden by an old
    /// bake: it is drawn (as Act1PlayFixes.Unbake does). The cameras that keep no bake are listed by room for a new bake
    /// (GB_SIGHT_ROOMS=... Act1CameraSight.Bake). GB_SIGHT_CARRY=0 turns it off.
    /// </summary>
    public static class Act1SightCarry
    {
        private const float PosTol = 0.01f, AngleTol = 0.1f, BoxTol = 0.02f;

        public sealed class Thing { public string path; public Vector3 centre, size; }

        public sealed class Cam
        {
            public string path, room, baked;
            public Vector3 pos;
            public Quaternion rot;
            public float fov;
            public bool sun;
            public List<Thing> hidden = new List<Thing>(), shadowOnly = new List<Thing>(), dark = new List<Thing>(), faint = new List<Thing>(), shadowRank = new List<Thing>();
            public List<float> shadowScore = new List<float>();
        }

        /// <summary>
        /// The self test (no save): the bakes of each saved scene read, then matched on the same scene opened again. Every bake must carry
        /// with no entry dropped. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1SightCarry.SelfTest
        /// </summary>
        public static void SelfTest()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
                Apply(path, Read(path), save: false);
        }

        public static bool On => System.Environment.GetEnvironmentVariable("GB_SIGHT_CARRY") != "0";

        /// <summary>The path of a transform in its scene: each name, with #k when k siblings before it have the same name.</summary>
        public static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (Transform x = t; x != null; x = x.parent)
            {
                int k = 0;
                if (x.parent != null)
                {
                    for (int i = 0; i < x.parent.childCount; i++)
                    {
                        Transform s = x.parent.GetChild(i);
                        if (s == x) break;
                        if (s.name == x.name) k++;
                    }
                }
                else
                {
                    foreach (GameObject g in x.gameObject.scene.GetRootGameObjects())
                    {
                        if (g.transform == x) break;
                        if (g.name == x.name) k++;
                    }
                }
                parts.Add(k > 0 ? $"{x.name}#{k}" : x.name);
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static Thing Of(Renderer r) => r == null ? null : new Thing { path = PathOf(r.transform), centre = r.bounds.center, size = r.bounds.size };
        private static Thing Of(Light l) => l == null ? null : new Thing { path = PathOf(l.transform), centre = l.transform.position, size = new Vector3(l.range, l.spotAngle, (float)l.type) };

        /// <summary>The bakes of the saved scene (it opens it). Empty when the scene is not there or carries no bake.</summary>
        public static List<Cam> Read(string scenePath)
        {
            var list = new List<Cam>();
            if (!On || !File.Exists(scenePath)) return list;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (CameraSight s in Object.FindObjectsByType<CameraSight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                FixedCamera fc = s.GetComponent<FixedCamera>();
                if (fc == null || string.IsNullOrEmpty(s.baked)) continue;
                var c = new Cam
                {
                    path = PathOf(s.transform), room = s.GetComponentInParent<Room>(true)?.id ?? "", baked = s.baked,
                    pos = s.transform.position, rot = s.transform.rotation, fov = fc.fieldOfView, sun = s.sun,
                };
                c.hidden.AddRange(s.hidden.Select(Of).Where(t => t != null));
                c.shadowOnly.AddRange(s.shadowOnly.Select(Of).Where(t => t != null));
                c.dark.AddRange(s.dark.Select(Of).Where(t => t != null));
                c.faint.AddRange(s.faint.Select(Of).Where(t => t != null));
                for (int i = 0; i < s.shadowRank.Length; i++)
                {
                    if (s.shadowRank[i] == null) continue;
                    c.shadowRank.Add(Of(s.shadowRank[i]));
                    c.shadowScore.Add(i < s.shadowScore.Length ? s.shadowScore[i] : 0f);
                }
                list.Add(c);
            }
            Debug.Log($"[Act1SightCarry] {scenePath}: {list.Count} camera bakes read");
            // The old scene out of memory before the build (the batch run has a RAM cap).
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorUtility.UnloadUnusedAssetsImmediate();
            return list;
        }

        private static bool Same(Thing a, Vector3 centre, Vector3 size) => Vector3.Distance(a.centre, centre) <= BoxTol && Vector3.Distance(a.size, size) <= BoxTol;

        /// <summary>
        /// The bakes on the saved scene of the build (it opens it, sets what it can, saves). Returns the report; writes the cameras with no bake
        /// by room to runs/sight_rebake_&lt;scene&gt;.txt.
        /// </summary>
        public static string Apply(string scenePath, List<Cam> bakes, bool save = true)
        {
            if (!On || bakes == null || bakes.Count == 0) return "no bakes to carry";
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var transforms = new Dictionary<string, Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    transforms[PathOf(t)] = t;
            int carried = 0, lost = 0, dropped = 0, kept = 0;
            var rebake = new SortedDictionary<string, List<string>>(System.StringComparer.Ordinal);
            void Rebake(string room, string cam) { if (!rebake.TryGetValue(room, out var l)) rebake[room] = l = new List<string>(); l.Add(cam); }
            var done = new HashSet<FixedCamera>();
            foreach (Cam c in bakes)
            {
                if (!transforms.TryGetValue(c.path, out Transform t) || !t.TryGetComponent(out FixedCamera fc))
                {
                    lost++;
                    Rebake(c.room, c.path.Split('/').Last() + " (gone)");
                    continue;
                }
                if (Vector3.Distance(t.position, c.pos) > PosTol || Quaternion.Angle(t.rotation, c.rot) > AngleTol || Mathf.Abs(fc.fieldOfView - c.fov) > 0.01f)
                {
                    lost++;
                    Rebake(c.room, fc.name + " (moved)");
                    continue;
                }
                Renderer R(Thing x)
                {
                    if (transforms.TryGetValue(x.path, out Transform rt) && rt.TryGetComponent(out Renderer r) && Same(x, r.bounds.center, r.bounds.size)) { kept++; return r; }
                    dropped++;
                    return null;
                }
                Light L(Thing x)
                {
                    if (transforms.TryGetValue(x.path, out Transform lt) && lt.TryGetComponent(out Light l) && Same(x, l.transform.position, new Vector3(l.range, l.spotAngle, (float)l.type))) { kept++; return l; }
                    dropped++;
                    return null;
                }
                CameraSight s = MenuLoopSetup.EnsureComponent<CameraSight>(t.gameObject);
                s.hidden = c.hidden.Select(R).Where(r => r != null).ToArray();
                s.shadowOnly = c.shadowOnly.Select(R).Where(r => r != null).ToArray();
                s.dark = c.dark.Select(L).Where(l => l != null).ToArray();
                s.faint = c.faint.Select(L).Where(l => l != null).ToArray();
                var rank = new List<Light>();
                var score = new List<float>();
                for (int i = 0; i < c.shadowRank.Count; i++)
                {
                    Light l = L(c.shadowRank[i]);
                    if (l == null) continue;
                    rank.Add(l);
                    score.Add(c.shadowScore[i]);
                }
                s.shadowRank = rank.ToArray();
                s.shadowScore = score.ToArray();
                s.sun = c.sun;
                s.baked = c.baked + " (carried through the rebuild of 2026-12-14)";
                EditorUtility.SetDirty(s);
                done.Add(fc);
                carried++;
            }
            // The cameras of the build that had no bake to carry: a new camera, or one of a room the old scene did not bake.
            int fresh = 0;
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (done.Contains(fc) || fc.followPlayerYaw) continue;
                CameraSight s = fc.GetComponent<CameraSight>();
                if (s != null && !string.IsNullOrEmpty(s.baked)) continue;
                Room room = fc.GetComponentInParent<Room>(true);
                if (room == null) continue;
                if (bakes.Any(b => b.room == room.id)) { Rebake(room.id, fc.name + " (new)"); fresh++; }
            }
            if (save)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            var sb = new StringBuilder();
            sb.AppendLine($"{scene.name}: {carried} of {bakes.Count} camera bakes carried, {lost} lost (moved or gone), {fresh} new cameras with no bake; " +
                          $"{kept} list entries kept, {dropped} dropped (moved, new or gone: drawn)");
            foreach (var kv in rebake) sb.AppendLine($"  {kv.Key}: {string.Join(", ", kv.Value)}");
            sb.AppendLine("  GB_SIGHT_ROOMS=" + string.Join(",", rebake.Keys.Where(k => k.Length > 0)));
            string dir = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRunDir", Path.GetFullPath("runs"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"sight_rebake_{scene.name}.txt"), sb.ToString());
            Debug.Log("[Act1SightCarry] " + sb);
            return sb.ToString();
        }
    }
}
#endif
