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

        /// <summary>What cuts the line from each camera of a room to her head (1.6 m) over one floor point (round 372: a G5 point).
        /// Env GB_ROOM (the room id) and GB_POINT ("x,z" world metres). Batch: GB_ROOM=G5 GB_POINT=40,-46.6 tools/unity.sh exec
        /// GlorifiedBody.Editor.Act1.Act1Audit.PointAt</summary>
        public static void PointAt()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string id = System.Environment.GetEnvironmentVariable("GB_ROOM");
            string[] xz = (System.Environment.GetEnvironmentVariable("GB_POINT") ?? "0,0").Split(',');
            Room room = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == id);
            Vector3 p = new Vector3(float.Parse(xz[0], CultureInfo.InvariantCulture), room.BaseY, float.Parse(xz[1], CultureInfo.InvariantCulture));
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var on = Physics.OverlapBox(p + Vector3.up * 0.9f, new Vector3(0.3f, 0.8f, 0.3f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
            Debug.Log($"[Act1Audit] point {p}: on it {string.Join(", ", on.Select(c => PathOf(c.transform)))}");
            foreach (FixedCamera cam in room.GetComponentsInChildren<FixedCamera>(true))
            {
                Vector3 head = p + Vector3.up * 1.6f;
                bool hit = Physics.Linecast(cam.transform.position, head, out RaycastHit h, solid, QueryTriggerInteraction.Ignore);
                Debug.Log($"[Act1Audit]   {cam.cameraName} at {cam.transform.position}: {(hit ? "cut by " + PathOf(h.collider.transform) + " at " + h.point : "clear")}");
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
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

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
                if (sa && !ok || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete)
                {
                    // The blocked doorway: the NavMesh along the line, then the colliders in a box round the end of the path.
                    for (float t = 0f; t <= 1.001f; t += 0.05f)
                    {
                        Vector3 q = Vector3.Lerp(p.a, p.b, t);
                        bool on = UnityEngine.AI.NavMesh.SamplePosition(q, out UnityEngine.AI.NavMeshHit hq, 0.3f, UnityEngine.AI.NavMesh.AllAreas);
                        Debug.Log($"[NavProbe] {p.name} line {q.ToString("F2")}: navmesh {on} {(on ? hq.position.ToString("F2") : "")}");
                    }
                    Vector3 mid = Vector3.Lerp(p.a, p.b, 0.9f);
                    var st = UnityEngine.AI.NavMesh.GetSettingsByIndex(0);
                    Debug.Log($"[NavProbe] agent radius {st.agentRadius} height {st.agentHeight} climb {st.agentClimb}");
                    for (float y = 0.05f; y < 3f; y += 0.25f)
                        foreach (Collider c in Physics.OverlapBox(new Vector3(88.5f, -4f + y, -11f), new Vector3(0.6f, 0.12f, 1.0f)))
                        {
                            var mods = c.GetComponentsInParent<Unity.AI.Navigation.NavMeshModifier>(true);
                            Debug.Log($"[NavProbe] door y {y:F2}: {PathOf(c.transform)} layer {LayerMask.LayerToName(c.gameObject.layer)} trigger {c.isTrigger} active {c.gameObject.activeInHierarchy} ignore {string.Join(",", mods.Select(m => m.ignoreFromBuild))} bounds {c.bounds.min.ToString("F2")}..{c.bounds.max.ToString("F2")}");
                        }
                    Vector3 end = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : p.a;
                    foreach (Collider c in Physics.OverlapBox(end + Vector3.up * 1f, new Vector3(1.6f, 1f, 1.6f)))
                        Debug.Log($"[NavProbe] {p.name} near end: {c.name} ({c.GetType().Name}) on {PathOf(c.transform)} bounds {c.bounds.center.ToString("F2")} size {c.bounds.size.ToString("F2")} trigger {c.isTrigger}");
                }
                Debug.Log($"[NavProbe] {p.name}: a {sa} {(sa ? ha.position.ToString() : "")}, b {sb} {(sb ? hb.position.ToString() : "")}, path {ok} {path.status} corners {string.Join(" ", path.corners.Select(c => c.ToString("F2")))}");
            }
        }

        /// <summary>The NavMesh across a door at x (a row of 13 samples along z) and the solid colliders in it (a build-time check).</summary>
        public static string DoorRow(float x, float z, float y = -4f)
        {
            var row = new StringBuilder();
            for (float dz = -1.2f; dz <= 1.21f; dz += 0.2f)
                row.Append(UnityEngine.AI.NavMesh.SamplePosition(new Vector3(x, y, z + dz), out _, 0.12f, UnityEngine.AI.NavMesh.AllAreas) ? '#' : '.');
            var solid = Physics.OverlapBox(new Vector3(x, y + 1f, z), new Vector3(0.6f, 0.95f, 0.75f)).Where(c => !c.isTrigger).Select(c => PathOf(c.transform));
            return row + " solid: " + string.Join("; ", solid);
        }

        /// <summary>Every room camera whose frame a near wall fills (CameraCoverage.WallFill), with its share. Batch: exec ...Act1Audit.WallFillProbe</summary>
        public static void WallFillProbe()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            foreach (GlorifiedBody.Cameras.FixedCamera cam in Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                if (cam.GetComponentInParent<Room>() == null) continue;
                float f = CameraCoverage.WallFill(cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid);
                float g = CameraCoverage.WallFill(cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid, 2f, 0.42f);
                float g3 = CameraCoverage.WallFill(cam.transform.position, cam.transform.rotation, cam.fieldOfView, solid, 3f, 0.42f);
                float pitch = cam.transform.eulerAngles.x;
                Vector3 p = cam.transform.position;
                float wall = 99f;
                foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    if (Physics.Raycast(p, d, out RaycastHit h, 5f, solid, QueryTriggerInteraction.Ignore)) wall = Mathf.Min(wall, h.distance);
                if (f >= 0.1f || g >= 0.05f) Debug.Log($"[WallFill] {cam.name}: near {f:P0} grazing2 {g:P0} grazing3 {g3:P0} pitch {pitch:0} wall {wall:0.00} m");
            }
        }

        /// <summary>The calibration of CameraCoverage.FrameFill's far part (round 300, step 4): the fill of each room camera for some FarNear, FarGrazing and FreeNear values, with the sight proxies. Writes frame_calib.tsv.</summary>
        public static void FrameCalib()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            var sets = new (float far, float graze, float free, float stand)[] { (4f, 0.5f, 5f, 0f), (4f, 0.5f, 5f, 2.5f), (4f, 0.5f, 5f, 3f), (4f, 0.6f, 5f, 3f), (4.5f, 0.5f, 5f, 3f) };
            var rows = new Dictionary<string, StringBuilder>();
            var cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name)
                .Select(c => (c, own: c.GetComponentInParent<Room>(true))).Where(x => x.own != null && !x.c.followPlayerYaw).ToList();
            foreach (var x in cams) rows[x.c.name] = new StringBuilder($"{x.c.name}\t{x.own.id}");
            for (int pass = 1; pass < 2; pass++)
            {
                if (pass == 1) Debug.Log($"[FrameCalib] {CameraCoverage.MakeSightProxies()} sight proxies");
                foreach (var set in sets)
                {
                    CameraCoverage.FarNear = set.far; CameraCoverage.FarGrazing = set.graze; CameraCoverage.FreeNear = set.free; CameraCoverage.StandNear = set.stand;
                    foreach (var x in cams)
                    {
                        Transform t = x.c.transform;
                        float floorY = x.own.id == "S1" ? float.NaN : x.own.BaseY;
                        rows[x.c.name].Append($"\t{F(CameraCoverage.FrameFill(t.position, t.rotation, x.c.fieldOfView, solid, CameraCoverage.WallNear, floorY, set.free > 0f ? x.own : null))}");
                    }
                }
            }
            CameraCoverage.DropSightProxies();
            CameraCoverage.FarNear = 4f; CameraCoverage.FarGrazing = 0.5f; CameraCoverage.FreeNear = 5f; CameraCoverage.StandNear = 0f;
            var sb = new StringBuilder("camera\troom");
            foreach (var set in sets) sb.Append($"\tP{F(set.far)}g{F(set.graze)}f{F(set.free)}s{F(set.stand)}");
            sb.Append("\n");
            foreach (var x in cams) sb.Append(rows[x.c.name]).Append("\n");
            string dir = RunDir();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "frame_calib.tsv"), sb.ToString());
        }

        /// <summary>
        /// Every room camera of Act1.unity (round 300, the frame rule): its pose, the share of its frame a near wall fills
        /// (CameraCoverage.FrameFill), the rays cut by the near plane, and a solid within LensClearance. Writes camera_poses.tsv in
        /// the run folder; two such files give the list of the cameras that moved. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Audit.Frames
        /// </summary>
        public static void Frames()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default"), mask = RoomSight.SolidMask();
            CameraCoverage.MakeSightProxies(); // round 300, step 4: the fill meets the drawn meshes too (as the test)
            var sb = new StringBuilder("camera\troom\tx\ty\tz\tyaw\tpitch\tfov\tfill\tnear_cut\tsphere\n");
            int bad = 0, n = 0;
            foreach (GlorifiedBody.Cameras.FixedCamera cam in Object.FindObjectsByType<GlorifiedBody.Cameras.FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
            {
                Room own = cam.GetComponentInParent<Room>(true);
                if (own == null) continue;
                n++;
                Transform t = cam.transform;
                float fill = CameraCoverage.FrameFill(t.position, t.rotation, cam.fieldOfView, solid, CameraCoverage.WallNear, own.id == "S1" ? float.NaN : own.BaseY, own);
                int cut = CameraCoverage.NearCut(t.position, t.rotation, cam.fieldOfView, mask, null, Demo.DemoRoom.DoorLeaf);
                string near = string.Join(",", Physics.OverlapSphere(t.position, CameraCoverage.LensClearance, mask, QueryTriggerInteraction.Ignore).Where(c => !Demo.DemoRoom.DoorLeaf(c)).Select(c => c.name));
                Vector3 e = t.eulerAngles;
                sb.Append($"{cam.name}\t{own.id}\t{F(t.position.x)}\t{F(t.position.y)}\t{F(t.position.z)}\t{F(e.y)}\t{F(e.x)}\t{F(cam.fieldOfView)}\t{F(fill)}\t{cut}\t{near}\n");
                bool fails = fill >= Demo.DemoRoom.LimitOf(own, cam.name) || cut > 0 || near.Length > 0;
                if (fails) { bad++; Debug.Log($"[Frames] {cam.name} ({own.id}): fill {fill:P0}, near cut {cut} rays, within {CameraCoverage.LensClearance} m: {(near.Length > 0 ? near : "none")}"); }
            }
            string dir = RunDir();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "camera_poses.tsv"), sb.ToString());
            Debug.Log($"[Frames] {n} cameras, {bad} fail the frame rule or the lens clearance; poses in {Path.Combine(dir, "camera_poses.tsv")}");
        }

        /// <summary>What the frame rule's rays of the named cameras hit, with the sight proxies, to 6 m: the thing, the nearest distance, |cos| to its normal (env GB_CAMS, comma list). Batch: GB_CAMS=Cam_H4_01 tools/unity.sh exec ...Act1Audit.FrameHits</summary>
        public static void FrameHits()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            CameraCoverage.MakeSightProxies();
            var names = new HashSet<string>((System.Environment.GetEnvironmentVariable("GB_CAMS") ?? "").Split(','));
            int mask = 1 << LayerMask.NameToLayer("Default") | 1 << CameraCoverage.ProxyLayer;
            Physics.queriesHitBackfaces = true;
            foreach (FixedCamera cam in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => names.Contains(c.name)))
            {
                Transform t = cam.transform;
                float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * CameraCoverage.Aspect;
                var owners = new Dictionary<string, (int n, float d, float dot, float ny)>();
                for (int i = 0; i < 12; i++) for (int j = 0; j < 7; j++)
                {
                    Vector3 dir = t.rotation * new Vector3(((i + 0.5f) / 12f * 2f - 1f) * tanH, ((j + 0.5f) / 7f * 2f - 1f) * tanV, 1f).normalized;
                    if (!Physics.Raycast(t.position, dir, out RaycastHit h, 6f, mask, QueryTriggerInteraction.Ignore)) continue;
                    Transform ht = h.collider.transform;
                    string key = CameraCoverage.ProxySource.TryGetValue(h.collider, out Renderer src) && src != null
                        ? $"{ht.name} of {PathOf(src.transform)} [{string.Join(",", src.sharedMaterials.Where(m => m != null).Select(m => m.name + " q" + m.renderQueue))}]"
                        : PathOf(ht);
                    var o = owners.TryGetValue(key, out var x) ? x : (0, 99f, 0f, 0f);
                    owners[key] = (o.Item1 + 1, Mathf.Min(o.Item2, h.distance), Mathf.Max(o.Item3, Mathf.Abs(Vector3.Dot(dir, h.normal))), h.normal.y);
                }
                Debug.Log($"[FrameHits] {cam.name} at {t.position.ToString("F2")} euler {t.eulerAngles.ToString("F0")} fov {cam.fieldOfView}");
                foreach (var kv in owners.OrderByDescending(k => k.Value.n)) Debug.Log($"[FrameHits] {cam.name}: {kv.Value.n} rays hit {kv.Key}, nearest {F(kv.Value.d)} m, |cos| max {F(kv.Value.dot)}, normal y {F(kv.Value.ny)}");
            }
            Physics.queriesHitBackfaces = false;
            CameraCoverage.DropSightProxies();
        }

        /// <summary>
        /// Round 300, step 5: for each floor point in env GB_PTS ("x,z;x,z", world metres; the floor under it), every camera of the level that
        /// frames it (CameraCoverage.Sees, as the coverage test), with its fill and its limit. Batch: GB_PTS=... tools/unity.sh exec ...Act1Audit.WhoSees
        /// </summary>
        public static void WhoSees()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player")) p.SetActive(false);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            CameraCoverage.MakeSightProxies();
            FixedCamera[] cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => !c.followPlayerYaw && c.GetComponentInParent<Room>(true) != null).ToArray();
            foreach (string one in (System.Environment.GetEnvironmentVariable("GB_PTS") ?? "").Split(';').Where(x => x.Length > 0))
            {
                string[] xz = one.Split(',');
                float x = float.Parse(xz[0], CultureInfo.InvariantCulture), z = float.Parse(xz[1], CultureInfo.InvariantCulture);
                if (!Physics.Raycast(new Vector3(x, 20f, z), Vector3.down, out RaycastHit top, 40f, solid, QueryTriggerInteraction.Ignore)) { Debug.Log($"[WhoSees] {one}: no floor"); continue; }
                // The floor of the point: the highest floor hit is a ceiling on floor 1; take each hit down to the lowest.
                RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 20f, z), Vector3.down, 40f, solid, QueryTriggerInteraction.Ignore).Where(h => h.normal.y > 0.7f).OrderBy(h => h.point.y).ToArray();
                foreach (RaycastHit h in hits.Take(2))
                {
                    Vector3 p = h.point;
                    var lines = new List<string>();
                    foreach (FixedCamera c in cams)
                    {
                        Transform t = c.transform;
                        if (!CameraCoverage.Sees(t.position, t.rotation, c.fieldOfView, p, CameraCoverage.GameRoomNear, solid)) continue;
                        Room own = c.GetComponentInParent<Room>(true);
                        float fill = CameraCoverage.FrameFill(t.position, t.rotation, c.fieldOfView, solid, CameraCoverage.WallNear, own.id == "S1" ? float.NaN : own.BaseY, own);
                        lines.Add($"{c.name} ({own.id}) fill {fill:P0} limit {Demo.DemoRoom.LimitOf(own, c.name):P0}");
                    }
                    Debug.Log($"[WhoSees] {F(p)} on {h.collider.name}: {lines.Count} cameras: {string.Join("; ", lines)}");
                }
            }
            CameraCoverage.DropSightProxies();
        }

        /// <summary>The cuts that flip (the test's rule, every zone of a room, gates noted) and the zones near GB_AT (x,z). Batch: exec ...Act1Audit.Flips</summary>
        public static void Flips()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            int solid = 1 << LayerMask.NameToLayer("Default");
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            List<CameraZone> zones = Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).Where(z => z.fixedCamera != null && z.GetComponentInParent<Room>(true) != null).ToList();
            string Gate(CameraZone z) => string.Join("/", z.GetComponentsInParent<GlorifiedBody.Story.FlagGate>(true).Select(g => $"{g.flag}:{(g.showWhenRaised ? "shows" : "hides")}"));
            foreach (ScreenDirection.Cut c in ScreenDirection.Cuts(rooms, zones, solid))
                if (!c.from.fixedCamera.followPlayerYaw && !c.to.fixedCamera.followPlayerYaw && ScreenDirection.Flips(c))
                    Debug.Log($"[Flips] {c.from.name} ({c.from.fixedCamera.name}, gate {Gate(c.from)}) to {c.to.name} ({c.to.fixedCamera.name}, gate {Gate(c.to)}) at {c.at.ToString("F1")} walk {c.walk.ToString("F1")}");
            string at = System.Environment.GetEnvironmentVariable("GB_AT");
            foreach (string one in (at ?? "").Split(';').Where(x => x.Length > 0))
            {
                string[] xz = one.Split(',');
                var p = new Vector3(float.Parse(xz[0], CultureInfo.InvariantCulture), float.Parse(xz[1], CultureInfo.InvariantCulture), float.Parse(xz[2], CultureInfo.InvariantCulture));
                foreach (CameraZone z in zones)
                {
                    BoxCollider b = z.GetComponent<BoxCollider>();
                    if (b != null && b.bounds.SqrDistance(p) < 2.5f * 2.5f)
                        Debug.Log($"[Flips] near {p}: {z.name} -> {z.fixedCamera.name} priority {z.priority} gate {Gate(z)} bounds {b.bounds.min.ToString("F1")}..{b.bounds.max.ToString("F1")}");
                }
                foreach (Collider c in Physics.OverlapBox(p + Vector3.up, new Vector3(2f, 1f, 2f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore))
                    Debug.Log($"[Flips] solid near {p}: {PathOf(c.transform)} {c.bounds.min.ToString("F2")}..{c.bounds.max.ToString("F2")}");
            }
        }

        /// <summary>The NavMesh build sources within reach of a point (as the surface collects them), and a second bake's door row.</summary>
        public static void DoorSources(GameObject world, Vector3 at)
        {
            var markups = new List<UnityEngine.AI.NavMeshBuildMarkup>();
            foreach (Unity.AI.Navigation.NavMeshModifier m in world.GetComponentsInChildren<Unity.AI.Navigation.NavMeshModifier>(true))
                markups.Add(new UnityEngine.AI.NavMeshBuildMarkup { root = m.transform, ignoreFromBuild = m.ignoreFromBuild, overrideArea = m.overrideArea, area = m.area });
            var sources = new List<UnityEngine.AI.NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(world.transform, LayerMask.GetMask("Default"), UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            foreach (var src in sources)
            {
                Collider c = src.component as Collider;
                if (c == null) { Debug.Log($"[DoorSources] a {src.shape} source on {(src.component != null ? PathOf(src.component.transform) : "-")} area {src.area}"); continue; }
                Bounds b = c.bounds;
                b.Expand(1.2f);
                if (b.Contains(at + Vector3.up * 0.5f)) Debug.Log($"[DoorSources] {PathOf(c.transform)} {src.shape} area {src.area} bounds {c.bounds.min.ToString("F2")}..{c.bounds.max.ToString("F2")} enabled {c.enabled}");
            }
            Debug.Log($"[DoorSources] {sources.Count} sources, {markups.Count} markups");
        }

        /// <summary>The cameras of U1: pose, the room's world rect, inside or not, the shot point. Batch: exec ...Act1Audit.U1Probe</summary>
        public static void U1Probe()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room u1 = Object.FindObjectsByType<Room>(FindObjectsSortMode.None).First(r => r.id == "U1");
            Vector3 o = u1.transform.position;
            Debug.Log($"[U1Probe] U1 rect world x {o.x + u1.rect.x:0.00}..{o.x + u1.rect.z:0.00} z {o.z + u1.rect.y:0.00}..{o.z + u1.rect.w:0.00} floor {o.y:0.00} height {u1.height}");
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Bounds b = r.bounds;
                if (b.max.x < 26.2f || b.min.x > 26.8f || b.max.z < -56f || b.min.z > -47f || b.max.y < -3.9f || b.min.y > 0.1f || b.size.y < 1f) continue;
                Room ow = r.GetComponentInParent<Room>(true);
                Debug.Log($"[U1Probe] near the west wall: {PathOf(r.transform)} ({(ow != null ? ow.id : "-")}) enabled {r.enabled} active {r.gameObject.activeInHierarchy} {b.min.ToString("F2")}..{b.max.ToString("F2")} layer mask {r.renderingLayerMask} face {r.GetComponent<GlorifiedBody.Rendering.RoomFace>() != null}");
            }
            foreach (GlorifiedBody.Cameras.FixedCamera cam in u1.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>(true).OrderBy(c => c.name))
            {
                Vector3 p = cam.transform.position;
                bool inside = p.x > o.x + u1.rect.x && p.x < o.x + u1.rect.z && p.z > o.z + u1.rect.y && p.z < o.z + u1.rect.w;
                var shot = u1.GetComponentsInChildren<GlorifiedBody.Level.Build.ShotPoint>(true).FirstOrDefault(sp => sp.shotName == cam.cameraName);
                if (cam.name.EndsWith("_11") || cam.name.EndsWith("_12"))
                {
                    Debug.Log($"[U1Probe] {cam.name} sees: {string.Join(",", cam.sees ?? new string[0])}");
                    float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * CameraCoverage.Aspect;
                    var owners = new Dictionary<string, int>();
                    for (int i = 0; i < 12; i++) for (int j = 0; j < 7; j++)
                    {
                        Vector3 dir = cam.transform.rotation * new Vector3(((i + 0.5f) / 12f * 2f - 1f) * tanH, ((j + 0.5f) / 7f * 2f - 1f) * tanV, 1f).normalized;
                        if (!Physics.Raycast(p, dir, out RaycastHit h, 30f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        Room ow = h.collider.GetComponentInParent<Room>();
                        string key = $"{h.collider.name} of {(ow != null ? ow.id : "-")} normal {h.normal.ToString("F1")} rend {(h.collider.GetComponent<Renderer>() != null ? h.collider.GetComponent<Renderer>().enabled.ToString() : "none")}";
                        owners[key] = owners.TryGetValue(key, out int n) ? n + 1 : 1;
                    }
                    foreach (var kv in owners.OrderByDescending(k => k.Value)) Debug.Log($"[U1Probe] {cam.name} rays: {kv.Value} hit {kv.Key}");
                }
                Debug.Log($"[U1Probe] {cam.name}: at {p.ToString("F2")} euler {cam.transform.eulerAngles.ToString("F0")} fov {cam.fieldOfView} inside {inside} shot {(shot != null ? shot.transform.position.ToString("F2") : "none")}");
            }
        }

        /// <summary>The W16 copy and its cart as saved (sweep 2026-11-20). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Audit.CopyProbe</summary>
        public static void CopyProbe()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Copy_Modesty" || t.name.StartsWith("Statue_C")))
            {
                Renderer r = t.GetComponent<Renderer>();
                Collider c = t.GetComponent<Collider>();
                if (t.name == "Copy_Modesty" && c != null)
                    foreach (Collider o in Physics.OverlapBox(c.bounds.center, c.bounds.extents + Vector3.one * 0.3f, Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                        Debug.Log($"[CopyProbe] near the copy: {PathOf(o.transform)} ({o.GetType().Name}, trigger {o.isTrigger}, layer {LayerMask.LayerToName(o.gameObject.layer)}) {o.bounds.min.ToString("F2")}..{o.bounds.max.ToString("F2")}");
                Debug.Log($"[CopyProbe] {PathOf(t)} at {t.position.ToString("F3")} active {t.gameObject.activeInHierarchy} layer {LayerMask.LayerToName(t.gameObject.layer)} renderer {(r != null ? r.bounds.min.ToString("F2") + ".." + r.bounds.max.ToString("F2") : "-")} collider {(c != null ? c.GetType().Name + " " + c.bounds.min.ToString("F2") + ".." + c.bounds.max.ToString("F2") + " enabled " + c.enabled : "-")}");
            }
        }

        /// <summary>The R2 to R3 door (sweep 2026-11-20): the path with the obstacles off, then with the shutter gone and the NavMesh rebuilt
        /// in memory (the scene is not saved). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Audit.DoorProbe</summary>
        public static void DoorProbe()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Vector3 a = new Vector3(80.75f, -4f, -10f), b = new Vector3(89.3f, -4f, -11f);
            void Probe(string what)
            {
                UnityEngine.AI.NavMesh.SamplePosition(a, out UnityEngine.AI.NavMeshHit ha, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                UnityEngine.AI.NavMesh.SamplePosition(b, out UnityEngine.AI.NavMeshHit hb, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                var path = new UnityEngine.AI.NavMeshPath();
                UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path);
                var row = new StringBuilder();
                for (float z = -12.2f; z <= -9.8f; z += 0.2f)
                    row.Append(UnityEngine.AI.NavMesh.SamplePosition(new Vector3(88.5f, -4f, z), out _, 0.12f, UnityEngine.AI.NavMesh.AllAreas) ? '#' : '.');
                Debug.Log($"[DoorProbe] {what}: {path.status}, door row z -12.2..-9.8 at x 88.5: {row}");
            }
            Probe("as baked");
            foreach (var o in Object.FindObjectsByType<UnityEngine.AI.NavMeshObstacle>(FindObjectsInactive.Include, FindObjectsSortMode.None)) o.enabled = false;
            Probe("obstacles off");
            GameObject world = GameObject.Find("[World]");
            var surface = world.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            surface.BuildNavMesh();
            Probe("rebuilt, shutter in");
            Transform shutter = world.transform.Find("[R2]/[Story]/Gate_Shutter");
            if (shutter != null) Object.DestroyImmediate(shutter.gameObject);
            surface.BuildNavMesh();
            Probe("rebuilt, shutter gone");
        }
    }
}
#endif
