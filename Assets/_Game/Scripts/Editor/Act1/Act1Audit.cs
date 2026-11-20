#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Automation;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The size check of the slice (round 286: "you gotta size them realistically; put lucy or a npc next to them"): one row for
    /// each prop model of Act1.unity (its room, its greybox box, its stock thing, its scale, its size now, the size of the thing
    /// in the size table, and the verdict), the reflection probes and the ambient, and the near things of a named camera.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Audit.Run (writes act1_audit.tsv and act1_near.tsv in the run folder).
    /// </summary>
    public static class Act1Audit
    {
        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        private static string F(Vector3 v) => $"{F(v.x)} x {F(v.y)} x {F(v.z)}";

        public static string RunDir()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-gbRunDir");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("runs");
        }

        public static void Run()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string dir = RunDir();
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder("room\tobject\tthing\tscale\tsize_now\tbox\tcomponents\tparent\n");
            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(r => r.id, System.StringComparer.Ordinal))
            {
                Transform props = room.transform.Find("[Props]");
                if (props == null) continue;
                foreach (Transform t in props.GetComponentsInChildren<Transform>(true))
                {
                    GameObject root = PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject);
                    bool model = root == t.gameObject;
                    bool box = !model && t.GetComponent<MeshFilter>() != null && t.GetComponent<MeshFilter>().sharedMesh != null && t.GetComponent<MeshFilter>().sharedMesh.name == "Cube"
                        && PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) == null && t.parent == props;
                    if (!model && !box) continue;
                    string thing = model ? Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))).Replace("PF_Shared_", "") : "(box)";
                    Bounds b = Bounds(t.gameObject, model);
                    string comps = string.Join(" ", t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)).Select(c => c.GetType().Name));
                    Renderer rr = t.GetComponent<Renderer>();
                    string boxSize = box ? F(t.lossyScale) + (rr != null && !rr.enabled ? " hidden" : "") : "";
                    sb.Append($"{room.id}\t{t.name}\t{thing}\t{F(t.lossyScale)}\t{F(b.size)} @ {F(b.center)}\t{boxSize}\t{comps}\t{t.parent.name}\n");
                }
            }
            File.WriteAllText(Path.Combine(dir, "act1_audit.tsv"), sb.ToString());
            // The near things of the H1 cameras (round 286: a yellow disc and a white capsule near Cam_H1_00).
            var near = new StringBuilder("camera\tobject\tpath\tdistance\tsize\tmaterial\tactive\n");
            foreach (FixedCamera cam in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.cameraName.StartsWith("Cam_H1") || c.cameraName.StartsWith("Cam_HT")))
            {
                Camera c = cam.GetComponent<Camera>();
                Vector3 p = cam.transform.position;
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    float d = Vector3.Distance(r.bounds.ClosestPoint(p), p);
                    if (d > 3f) continue;
                    Vector3 local = cam.transform.InverseTransformPoint(r.bounds.center);
                    if (local.z < -0.2f) continue;
                    string path = r.name;
                    for (Transform q = r.transform.parent; q != null; q = q.parent) path = q.name + "/" + path;
                    near.Append($"{cam.cameraName}\t{r.name}\t{path}\t{F(d)}\t{F(r.bounds.size)}\t{(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}\t{r.gameObject.activeInHierarchy}/{r.enabled}\n");
                }
                near.Append($"{cam.cameraName}\t(camera)\tat {F(p)} fwd {F(cam.transform.forward)} fov {(c != null ? F(c.fieldOfView) : "-")} near {(c != null ? F(c.nearClipPlane) : "-")}\n");
            }
            File.WriteAllText(Path.Combine(dir, "act1_near.tsv"), near.ToString());
            var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Debug.Log($"[Act1Audit] ambient {RenderSettings.ambientLight} mode {RenderSettings.ambientMode}; lighting data {(Lightmapping.lightingDataAsset != null ? AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset) : "none")}; " +
                      $"{probes.Length} probes: {string.Join(", ", probes.Select(p => $"{p.GetComponentInParent<Room>()?.id}:{p.mode}:{(p.bakedTexture != null ? "tex" : p.customBakedTexture != null ? "custom" : "none")}"))}");
            Debug.Log($"[Act1Audit] wrote {dir}/act1_audit.tsv and act1_near.tsv");
            Natives();
        }

        /// <summary>Why a floor point needs a camera: what stands on it, and what cuts the sight line of each camera of its room.</summary>
        public static void Point()
        {
            PointIn(Act1World.ScenePath);
            if (File.Exists(Act1World.Folder + "/Act1_old286.unity")) { AssetDatabase.ImportAsset(Act1World.Folder + "/Act1_old286.unity"); PointIn(Act1World.Folder + "/Act1_old286.unity"); }
        }

        private static void PointIn(string scenePath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Debug.Log("[Act1Audit] scene " + scenePath);
            foreach (CameraZone z in Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None))
                if (z.fixedCamera != null && z.fixedCamera.cameraName == "Cam_W7_add0") z.gameObject.SetActive(false);
            var rep = CameraCoverage.Check(Object.FindFirstObjectByType<FixedCameraDirector>(), CameraCoverage.GameRoomNear, false);
            Debug.Log($"[Act1Audit] coverage {rep.Uncovered.Count} of {rep.Total}: {string.Join(" | ", rep.Uncovered.Where(u => true).Take(20))}");
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            foreach (Vector3 p in new[] { new Vector3(10.45f, 0.05f, -1.05f) })
            {
                var on = Physics.OverlapBox(p + Vector3.up * 0.9f, new Vector3(0.3f, 0.8f, 0.3f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
                Debug.Log($"[Act1Audit] point {p}: on it {string.Join(", ", on.Select(c => c.name))}");
                foreach (FixedCamera cam in Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).Where(c => c.cameraName.StartsWith("Cam_W7")))
                {
                    Vector3 head = p + Vector3.up * 1.6f;
                    bool hit = Physics.Linecast(cam.transform.position, head, out RaycastHit h, solid, QueryTriggerInteraction.Ignore);
                    Debug.Log($"[Act1Audit]   {cam.cameraName} at {cam.transform.position}: {(hit ? "cut by " + h.collider.name + " under " + h.collider.transform.parent?.name + " at " + h.point : "clear")}");
                }
            }
        }

        /// <summary>The size of every stock prop at scale 1 (its true import size), to natives.tsv in the run folder.</summary>
        public static void Natives()
        {
            var sb = new StringBuilder("thing\tx\ty\tz\tmin_y\tcentre\n");
            foreach (string guid in AssetDatabase.FindAssets("PF_Shared_ t:Prefab", new[] { Act1Art.PropsFolder }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                obj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                obj.transform.localScale = Vector3.one;
                Bounds b = Bounds(obj);
                sb.Append($"{Path.GetFileNameWithoutExtension(path).Replace("PF_Shared_", "")}\t{F(b.size.x)}\t{F(b.size.y)}\t{F(b.size.z)}\t{F(b.min.y)}\t{F(b.center)}\n");
                Object.DestroyImmediate(obj);
            }
            File.WriteAllText(Path.Combine(RunDir(), "natives.tsv"), sb.ToString());
            Debug.Log("[Act1Audit] natives.tsv written");
        }

        public static Bounds Bounds(GameObject obj, bool all = true)
        {
            Renderer[] rends = all ? obj.GetComponentsInChildren<Renderer>(true) : new[] { obj.GetComponent<Renderer>() };
            // An inactive renderer has empty bounds at the origin: leave it out (a breakable's debris waits inactive).
            rends = rends.Where(r => r != null && !(r is ParticleSystemRenderer) && r.gameObject.activeInHierarchy && r.bounds.size != Vector3.zero).ToArray();
            if (rends.Length == 0) return new Bounds(obj.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            foreach (Renderer r in rends) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>The NavMesh at the doorways the whole-level walk failed (round 295): each point sampled, each pair pathed.</summary>
        public static void NavProbe()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var pts = new (string name, Vector3 a, Vector3 b)[]
            {
                ("G2-G16", new Vector3(30.5f, -4f, -27f), new Vector3(30.5f, -4f, -22.5f)),
                ("G5-G6", new Vector3(38.5f, -4f, -38f), new Vector3(43f, -4f, -38f)),
                ("G11-G15", new Vector3(14.5f, -4f, -51.5f), new Vector3(14.5f, -4f, -55.5f)),
                ("G2-G4", new Vector3(40.5f, -4f, -27f), new Vector3(40.5f, -4f, -22.5f)),
                ("R2-R3", new Vector3(80.75f, -4f, -10f), new Vector3(89.3f, -4f, -11f)),
            };
            foreach (var p in pts)
            {
                bool sa = UnityEngine.AI.NavMesh.SamplePosition(p.a, out UnityEngine.AI.NavMeshHit ha, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                bool sb = UnityEngine.AI.NavMesh.SamplePosition(p.b, out UnityEngine.AI.NavMeshHit hb, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                var path = new UnityEngine.AI.NavMeshPath();
                bool ok = sa && sb && UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path);
                Debug.Log($"[NavProbe] {p.name}: a {sa} {(sa ? ha.position.ToString() : "")}, b {sb} {(sb ? hb.position.ToString() : "")}, path {ok} {path.status} corners {string.Join(" ", path.corners.Select(c => c.ToString("F2")))}");
            }
        }
    }
}
#endif
