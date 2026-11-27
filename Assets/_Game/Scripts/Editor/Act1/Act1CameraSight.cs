#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The bake of what each fixed camera sees (round 449, CameraSight). For each camera it draws the static opaque renderers of the rooms it
    /// shows, each in its own flat colour, from its pose (and the poses of its follow cone) at 2520x1080 (21:9: a wide screen sees more at
    /// the sides), and reads which renderers cover a pixel. A transparent or cut-out renderer is not an occluder: it counts as seen when its
    /// box is in the frame. A thing that moves (a door, a lift, a truck, a cloth, a body) is never taken away. A lamp stays on when its light
    /// reaches a point of the frame (rays from the lens). An unseen renderer keeps its shadow when a lamp with shadows that stays on reaches it.
    /// Batch: GB_SIGHT_ROOMS=G5 tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1CameraSight.Bake (no list: every room of Act1 and the ward).
    /// </summary>
    public static class Act1CameraSight
    {
        private const int Width = 2520, Height = 1080;
        private const float Far = 500f;
        /// <summary>
        /// The colour code: 32 levels in each channel (32768 ids). The frame may pass through an sRGB target on its way, which moves a value
        /// by up to 2 of 255: the levels stand 8 apart, so the nearest level is the right one.
        /// </summary>
        private const int Levels = 32;
        private static readonly Regex Mover = new Regex("Door|Shutter|Gate|Lift|Ride|Truck|Tube|Fan|Rotat|Spin|Swing|Slide|Sheet|Curtain|Hatch|Lever|Sway|Bob|Wobble|Turn|Follow|Carrier|Elevator|Platform|Mirror|Backdrop", RegexOptions.Compiled);

        public static void Bake()
        {
            string list = System.Environment.GetEnvironmentVariable("GB_SIGHT_ROOMS");
            HashSet<string> only = string.IsNullOrEmpty(list) ? null : new HashSet<string>(list.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            // 2026-11-26: the lamp bake of every camera in one run filled the RAM of the PC (it froze twice). A list of rooms bakes those
            // rooms in both scenes, so a driver can run the level in small parts, one Unity each. A scene with no camera baked is not saved.
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = BakeScene(only);
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                Debug.Log($"[Act1CameraSight] {scene.name}: {n} cameras baked");
            }
        }

        /// <summary>Bakes the cameras of the open scene (only: the room ids, null for all). Returns the number of cameras.</summary>
        public static int BakeScene(HashSet<string> only)
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var byId = new Dictionary<string, Room>();
            foreach (Room r in rooms) if (!byId.ContainsKey(r.id)) byId[r.id] = r;
            Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var wasOn = all.ToDictionary(r => r, r => r.enabled);
            var mats = all.ToDictionary(r => r, r => r.sharedMaterials);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            // The bake's own objects survive the unload of unused assets every 10 cameras (no scene object refers to them).
            const HideFlags Keep = HideFlags.DontUnloadUnusedAsset | HideFlags.DontSave;
            var idMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = Keep };
            idMat.SetFloat("_Surface", 0f);
            var block = new MaterialPropertyBlock();
            var go = new GameObject("[SightCamera]");
            Camera cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.nearClipPlane = FixedCamera.NearClip;
            cam.farClipPlane = Far;
            cam.aspect = (float)Width / Height;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            var desc = new RenderTextureDescriptor(Width, Height, RenderTextureFormat.ARGB32, 24) { sRGB = false, msaaSamples = 1 };
            var rt = new RenderTexture(desc) { hideFlags = Keep };
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true) { hideFlags = Keep };
            int cams = 0;
            // The renderer features (SSAO) darken the colour after the opaque pass, flat colours too: off for the bake, back after it.
            var features = new List<(ScriptableRendererFeature f, bool on)>();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                var so = new SerializedObject(urp);
                SerializedProperty list = so.FindProperty("m_RendererDataList");
                for (int i = 0; list != null && i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue is ScriptableRendererData rd)
                        foreach (ScriptableRendererFeature f in rd.rendererFeatures)
                            if (f != null) { features.Add((f, f.isActive)); f.SetActive(false); }
            }
            Debug.Log($"[Act1CameraSight] renderer features off for the bake: {string.Join(", ", features.Select(x => x.f.name))}");
            // The rank renders (the shadow and the lamp budget): one camera, one target and one buffer for the whole scene. A new camera
            // for each fixed camera made URP keep its buffers, and a new pixel array for each render filled the heap (2026-11-26: the PC
            // froze). The mesh colliders of the collider rank are gone with it (4284 cooked meshes).
            var kit = new RankKit();
            try
            {
                foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(c => c.name))
                {
                    Room own = fc.GetComponentInParent<Room>(true);
                    if (own == null || (only != null && !only.Contains(own.id))) continue;
                    var shownIds = new HashSet<string> { own.id };
                    if (fc.sees != null && fc.sees.Length > 0) shownIds.UnionWith(fc.sees);
                    else if (own.neighbours != null) shownIds.UnionWith(own.neighbours);
                    BakeCamera(fc, shownIds, byId, all, wasOn, mats, idMat, block, cam, rt, tex, kit);
                    cams++;
                    if (cams % 10 == 0)
                    {
                        EditorUtility.UnloadUnusedAssetsImmediate(true);
                        System.GC.Collect();
                        Debug.Log($"[Act1CameraSight] {cams} cameras, memory: process {Rss()} MB, Unity {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} MB, managed {System.GC.GetTotalMemory(false) >> 20} MB");
                    }
                }
            }
            finally
            {
                kit.Dispose();
                foreach (Renderer r in all) if (r != null && r.enabled != wasOn[r]) r.enabled = wasOn[r];
                RenderSettings.fog = fog;
                foreach ((ScriptableRendererFeature f, bool on) in features) f.SetActive(on);
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(idMat);
            }
            return cams;
        }

        private static void BakeCamera(FixedCamera fc, HashSet<string> shownIds, Dictionary<string, Room> byId, Renderer[] all, Dictionary<Renderer, bool> wasOn,
            Dictionary<Renderer, Material[]> mats, Material idMat, MaterialPropertyBlock block, Camera cam, RenderTexture rt, Texture2D tex, RankKit kit)
        {
            // The renderers the room cull draws for this camera: the shell, the props and the lamps of the rooms shown, and the wall pieces.
            var candidates = new List<Renderer>();
            var drawn = new List<Renderer>();
            int moving = 0, other = 0;
            foreach (Renderer r in all)
            {
                if (r == null || !wasOn[r] || !r.gameObject.activeInHierarchy) continue;
                Room room = r.GetComponentInParent<Room>(true);
                if (room == null) continue;
                bool wall = r.name.StartsWith("Wall_") || r.name.StartsWith("Lintel_");
                if (!wall && !shownIds.Contains(room.id)) continue;
                if (!InPart(r, room)) continue;
                drawn.Add(r);
                if (!(r is MeshRenderer)) { other++; continue; }
                if (Moves(r, room)) { moving++; continue; }
                candidates.Add(r);
            }
            var opaque = candidates.Where(r => !SeeThrough(mats[r])).ToList();
            if (opaque.Count >= Levels * Levels * Levels) throw new System.Exception($"[Act1CameraSight] {fc.name}: {opaque.Count} renderers, more than the colour code holds");
            var seen = new HashSet<Renderer>();
            var points = new List<Vector3>();
            List<Quaternion> poses = Poses(fc);
            // The ID pass: only the opaque candidates draw, each in its own colour.
            foreach (Renderer r in all) if (r != null) r.enabled = false;
            Physics.SyncTransforms();
            for (int i = 0; i < opaque.Count; i++)
            {
                Renderer r = opaque[i];
                r.enabled = true;
                var flat = new Material[mats[r].Length];
                for (int k = 0; k < flat.Length; k++) flat[k] = idMat;
                r.sharedMaterials = flat;
                int id = i + 1;
                block.Clear();
                block.SetVector("_BaseColor", new Vector4(id % Levels / (Levels - 1f), id / Levels % Levels / (Levels - 1f), id / (Levels * Levels) % Levels / (Levels - 1f), 1f));
                r.SetPropertyBlock(block);
            }
            cam.fieldOfView = fc.fieldOfView;
            cam.targetTexture = rt;
            int bad = 0;
            foreach (Quaternion pose in poses)
            {
                cam.transform.SetPositionAndRotation(fc.transform.position, pose);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); // no Apply: the pixels are read on the CPU side
                Unity.Collections.NativeArray<Color32> px = tex.GetPixelData<Color32>(0); // no copy (GetPixels32 made 11 MB for each pose)
                // The frame may come back as stored (linear) or sRGB encoded: the reading with fewer values off the levels wins.
                int offLinear = 0, offSrgb = 0;
                for (int i = 0; i < px.Length; i += 7) { Level(px[i].r, false, ref offLinear); Level(px[i].r, true, ref offSrgb); Level(px[i].g, false, ref offLinear); Level(px[i].g, true, ref offSrgb); }
                bool srgb = offSrgb < offLinear;
                var ids = new HashSet<int>();
                int off = 0;
                foreach (Color32 c in px)
                {
                    int id = Level(c.r, srgb, ref off) + Level(c.g, srgb, ref off) * Levels + Level(c.b, srgb, ref off) * Levels * Levels;
                    if (id != 0) ids.Add(id);
                }
                if (off > px.Length / 100)
                {
                    System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath("runs/stills/sight_debug_" + fc.name + ".png"), tex.EncodeToPNG());
                    var hist = new int[256];
                    foreach (Color32 c in px) hist[c.r]++;
                    Debug.LogError("[Act1CameraSight] red values: " + string.Join(" ", Enumerable.Range(0, 256).Where(k => hist[k] > px.Length / 2000).Select(k => k + ":" + hist[k])));
                    throw new System.Exception($"[Act1CameraSight] {fc.name}: {off} pixel channels off the colour levels (sRGB reading {srgb}): the frame was not drawn flat");
                }
                foreach (int id in ids) { if (id >= 1 && id <= opaque.Count) seen.Add(opaque[id - 1]); else bad++; }
                // The points of the frame, for the lamps: rays from the lens.
                for (int y = 0; y < 55; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        Ray ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / 128f, (y + 0.5f) / 55f, 0f));
                        if (Physics.Raycast(ray, out RaycastHit hit, Far, ~0, QueryTriggerInteraction.Ignore)) points.Add(hit.point);
                    }
                // A see-through renderer is seen when its box is in the frame.
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
                foreach (Renderer r in candidates) if (SeeThrough(mats[r]) && GeometryUtility.TestPlanesAABB(planes, r.bounds)) seen.Add(r);
            }
            foreach (Renderer r in opaque) { r.sharedMaterials = mats[r]; r.SetPropertyBlock(null); }
            foreach (Renderer r in all) if (r != null) r.enabled = wasOn[r];
            foreach (Renderer r in seen) points.Add(r.bounds.center);

            // The lamps of the rooms shown, as the room cull takes them.
            var lamps = new List<Light>();
            foreach (string id in shownIds)
                if (byId.TryGetValue(id, out Room room))
                    foreach (Light l in room.GetComponentsInChildren<Light>(true))
                    {
                        if (!l.enabled || !l.gameObject.activeInHierarchy || l.type == LightType.Directional) continue;
                        if (l.GetComponentInParent<GlorifiedBody.Rendering.Blink>(true) != null || l.GetComponentInParent<GlorifiedBody.Interaction.Rideable>(true) != null || l.GetComponentInParent<Animator>(true) != null) continue;
                        lamps.Add(l);
                    }
            var kept = new List<Light>();
            var dark = new List<Light>();
            foreach (Light l in lamps) (Reaches(l, points) ? kept : dark).Add(l);
            bool sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l => l.enabled && l.type == LightType.Directional && l.shadows != LightShadows.None);
            var hidden = new List<Renderer>();
            var shadowOnly = new List<Renderer>();
            foreach (Renderer r in candidates)
            {
                if (seen.Contains(r)) continue;
                bool casts = r.shadowCastingMode != ShadowCastingMode.Off && (sun || kept.Any(l => l.shadows != LightShadows.None && Touches(l, r.bounds)));
                (casts ? shadowOnly : hidden).Add(r);
            }
            CameraSight sight = fc.GetComponent<CameraSight>();
            if (sight == null) sight = fc.gameObject.AddComponent<CameraSight>();
            sight.hidden = hidden.ToArray();
            sight.shadowOnly = shadowOnly.ToArray();
            sight.dark = dark.ToArray();
            var faint = new List<Light>();
            List<(Light l, float score)> rank = RankByRender(fc, shownIds, drawn, all, wasOn, kept, dark, faint, kit);
            sight.shadowRank = rank.Select(x => x.l).ToArray();
            sight.shadowScore = rank.Select(x => x.score).ToArray();
            sight.sun = sun;
            sight.faint = faint.ToArray();
            long tris = 0, trisSeen = 0;
            foreach (Renderer r in candidates) { long t = Tris(r); tris += t; if (seen.Contains(r)) trisSeen += t; }
            sight.baked = $"{System.DateTime.Now:yyyy-MM-dd HH:mm}: {candidates.Count} renderers ({tris} triangles) looked at, {seen.Count} seen ({trisSeen} triangles), {hidden.Count} off, {shadowOnly.Count} shadow only; lamps {kept.Count} on, {dark.Count} off, {faint.Count} faint, {rank.Count} with shadows (top {string.Join(" ", rank.Take(6).Select(x => x.score.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)))}); {moving} that move and {other} of other kinds kept";
            EditorUtility.SetDirty(sight);
            Debug.Log($"[Act1CameraSight] {fc.name} ({poses.Count} poses, rooms {string.Join(",", shownIds.OrderBy(x => x))}): {sight.baked}{(bad > 0 ? $"; {bad} unknown colours" : "")}");
        }

        /// <summary>
        /// Where the triangles and the shadows of a camera come from (round 449, the G5 test: the sight took 8 % of the triangles). For each
        /// camera of GB_SIGHT_CAMS: the renderers in its frame by triangles, with the reason the cull leaves each one, and its shadow lamps.
        /// Batch: GB_SIGHT_CAMS=Cam_G5_04,Cam_G5_car tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1CameraSight.Report
        /// </summary>
        public static void Report()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            string[] names = (System.Environment.GetEnvironmentVariable("GB_SIGHT_CAMS") ?? "Cam_G5_04").Split(',');
            Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (FixedCamera fc in Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => names.Contains(c.name)))
            {
                var go = new GameObject("[SightReport]");
                Camera cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = fc.fieldOfView; cam.nearClipPlane = FixedCamera.NearClip; cam.farClipPlane = Far; cam.aspect = 16f / 9f;
                cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
                Object.DestroyImmediate(go);
                var rows = new List<(long tris, string why, string path)>();
                var byWhy = new Dictionary<string, long>();
                foreach (Renderer r in all)
                {
                    if (r == null || !r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    long t = r is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.triangles.LongLength / 3 : Tris(r);
                    Room room = r.GetComponentInParent<Room>(true);
                    string why = room == null ? "no room" : !InPart(r, room) ? "outside [Room]/[Props]/[Lights]" : !(r is MeshRenderer) ? r.GetType().Name : Moves(r, room) ? "moves" : "culled by sight";
                    byWhy[why] = (byWhy.TryGetValue(why, out long v) ? v : 0) + t;
                    rows.Add((t, why, Path(r.transform)));
                }
                Debug.Log($"[SightReport] {fc.name}: triangles in the frame by reason: {string.Join("; ", byWhy.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value))}");
                foreach ((long t, string why, string path) in rows.OrderByDescending(x => x.tris).Take(30)) Debug.Log($"[SightReport] {fc.name}   {t,8} {why,-32} {path}");
                var shadowLamps = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.shadows != LightShadows.None).ToList();
                Debug.Log($"[SightReport] {fc.name}: lamps with shadows in the scene {shadowLamps.Count}: spots {shadowLamps.Count(l => l.type == LightType.Spot)}, points {shadowLamps.Count(l => l.type == LightType.Point)}, directional {shadowLamps.Count(l => l.type == LightType.Directional)}");
            }
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
            return p.Length > 150 ? "..." + p.Substring(p.Length - 150) : p;
        }

        /// <summary>The part of the room the cull handles: [Room], [Props], [Lights].</summary>
        private static bool InPart(Renderer r, Room room)
        {
            for (Transform t = r.transform; t != null && t != room.transform; t = t.parent)
                if (t.parent == room.transform) return t.name == "[Room]" || t.name == "[Props]" || t.name == "[Lights]";
            return false;
        }

        /// <summary>A thing that moves is never taken away: a body, an animation, a ride, a door, a lift, a cloth.</summary>
        private static bool Moves(Renderer r, Room room)
        {
            if (r.GetComponentInParent<Rigidbody>(true) != null || r.GetComponentInParent<Animator>(true) != null) return true;
            for (Transform t = r.transform; t != null && t != room.transform; t = t.parent)
                foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>())
                    if (b != null && Mover.IsMatch(b.GetType().Name)) return true;
            return false;
        }

        /// <summary>A transparent or cut-out material: not an occluder.</summary>
        private static bool SeeThrough(Material[] ms)
        {
            foreach (Material m in ms)
            {
                if (m == null) continue;
                if (m.renderQueue >= 2450) return true;
                if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return true;
                if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f) return true;
            }
            return false;
        }

        /// <summary>The base pose, and for a camera that follows her, the corners and the middle of its cone.</summary>
        private static List<Quaternion> Poses(FixedCamera fc)
        {
            Quaternion b = fc.transform.rotation;
            var list = new List<Quaternion> { b };
            if (!fc.followPlayerYaw || fc.followMaxYaw <= 0f) return list;
            float m = fc.followMaxYaw;
            foreach (float yaw in new[] { -m, -m * 0.5f, 0f, m * 0.5f, m })
                foreach (float pitch in new[] { -m, 0f, m })
                    if (yaw != 0f || pitch != 0f) list.Add(Quaternion.AngleAxis(yaw, Vector3.up) * b * Quaternion.AngleAxis(pitch, Vector3.right));
            return list;
        }

        private const int RankWidth = 1280, RankHeight = 548;

        /// <summary>The camera, the target and the buffers of the rank renders, made once for a scene.</summary>
        private sealed class RankKit : System.IDisposable
        {
            private readonly GameObject go;
            private readonly Camera cam;
            private readonly RenderTexture rt;
            private readonly Texture2D tex;
            public readonly byte[] baseY = new byte[RankWidth * RankHeight], y = new byte[RankWidth * RankHeight];

            public RankKit()
            {
                go = new GameObject("[SightRankCamera]");
                cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.nearClipPlane = FixedCamera.NearClip;
                cam.farClipPlane = Far;
                cam.aspect = (float)RankWidth / RankHeight;
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                data.renderShadows = true;
                rt = new RenderTexture(new RenderTextureDescriptor(RankWidth, RankHeight, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 1 }) { hideFlags = HideFlags.DontUnloadUnusedAsset | HideFlags.DontSave };
                tex = new Texture2D(RankWidth, RankHeight, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontUnloadUnusedAsset | HideFlags.DontSave };
                cam.targetTexture = rt;
            }

            public void Aim(FixedCamera fc)
            {
                cam.fieldOfView = fc.fieldOfView;
                cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
            }

            /// <summary>Renders the frame and writes its brightness into buffer (no new array).</summary>
            public byte[] Luma(byte[] buffer)
            {
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, RankWidth, RankHeight), 0, 0); // no Apply: the pixels are read on the CPU side
                RenderTexture.active = null;
                Unity.Collections.NativeArray<Color32> px = tex.GetPixelData<Color32>(0);
                for (int i = 0; i < px.Length; i++) buffer[i] = (byte)((px[i].r * 54 + px[i].g * 183 + px[i].b * 19) >> 8);
                return buffer;
            }

            public void Dispose()
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }

        /// <summary>The resident memory of this process in MB (/proc/self/status), 0 when it cannot be read.</summary>
        private static long Rss()
        {
            try
            {
                foreach (string line in System.IO.File.ReadAllLines("/proc/self/status"))
                    if (line.StartsWith("VmRSS:")) return long.Parse(new string(line.Where(char.IsDigit).ToArray())) / 1024;
            }
            catch (System.Exception) { }
            return 0;
        }
        /// <summary>The lamp budget (round 469): a lamp whose light moves less than this part of the frame is faint (0.002: 0.2 %).</summary>
        private const float FaintScore = 0.002f;
        /// <summary>All the faint lamps of a camera off together move at most this part of the frame (0.01: 1 %).</summary>
        private const float FaintTogether = 0.01f;

        /// <summary>
        /// The shadow rank (round 463), from renders. The frame as the game draws it for this camera (the rooms shown, the lamps that stay on,
        /// every shadow, no post) at its base pose, then once more for each lamp with shadows, with that shadow off. The score of a lamp: the
        /// part of the frame whose brightness moves more than 8 of 255. The girl moves, so her shadow is not in the frame: the lamps that
        /// shape the frame shape her shadow too.
        /// </summary>
        private static List<(Light l, float score)> RankByRender(FixedCamera fc, HashSet<string> shownIds, List<Renderer> drawn, Renderer[] all,
            Dictionary<Renderer, bool> wasOn, List<Light> kept, List<Light> dark, List<Light> faint, RankKit kit)
        {
            var shadowed = kept.Where(l => l.shadows != LightShadows.None).ToList();
            var result = new List<(Light l, float score)>();
            if (kept.Count == 0) return result;
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var lightOn = lights.ToDictionary(l => l, l => l.enabled);
            var darkSet = new HashSet<Light>(dark);
            AmbientMode ambMode = RenderSettings.ambientMode;
            Color ambLight = RenderSettings.ambientLight;
            try
            {
                foreach (Renderer r in all) if (r != null) r.enabled = false;
                foreach (Renderer r in drawn) r.enabled = true;
                foreach (Light l in lights)
                {
                    if (l.type == LightType.Directional) continue;
                    Room room = l.GetComponentInParent<Room>(true);
                    if (room != null && (!shownIds.Contains(room.id) || darkSet.Contains(l))) l.enabled = false;
                }
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = GlorifiedBody.Story.Act1WalkMode.Ambient;
                kit.Aim(fc);
                byte[] baseY = kit.baseY;
                kit.Luma(baseY);
                float Moved()
                {
                    byte[] y = kit.Luma(kit.y);
                    int moved = 0;
                    for (int i = 0; i < y.Length; i++) if (Mathf.Abs(y[i] - baseY[i]) > 8) moved++;
                    return moved / (float)y.Length;
                }
                foreach (Light l in shadowed)
                {
                    LightShadows mode = l.shadows;
                    l.shadows = LightShadows.None;
                    float m = Moved();
                    l.shadows = mode;
                    result.Add((l, m));
                }
                // The lamp budget (round 469): each lamp that stays on, off in turn. A lamp under FaintScore is faint. Then all the faint lamps
                // off together: while the frame moves more than FaintTogether, the strongest faint lamp stays on.
                var weak = new List<(Light l, float score)>();
                foreach (Light l in kept)
                {
                    // A coloured lamp is never faint (2026-11-27: the budget took the blue cove of G18 and the soft blue fill of W8, the
                    // tint of rounds 84 and 88): its colour is the art, even when it moves few pixels much.
                    // Warm white is not a colour here: 188 lamps of the level are warm (Act1Art.Warm, saturation 0.24, hue 0.1).
                    Color.RGBToHSV(l.color, out float hue, out float saturation, out _);
                    if (saturation > 0.2f && (hue < 0.02f || hue > 0.17f)) continue;
                    l.enabled = false;
                    float m = Moved();
                    l.enabled = true;
                    if (m < FaintScore) weak.Add((l, m));
                }
                var off = weak.OrderBy(x => x.score).Select(x => x.l).ToList();
                while (off.Count > 0)
                {
                    foreach (Light l in off) l.enabled = false;
                    float m = Moved();
                    foreach (Light l in off) l.enabled = true;
                    if (m <= FaintTogether) break;
                    int drop = Mathf.Max(1, off.Count / 4);
                    off.RemoveRange(off.Count - drop, drop); // the strongest quarter stays on
                }
                faint.AddRange(off);
            }
            finally
            {
                foreach (Renderer r in all) if (r != null && r.enabled != wasOn[r]) r.enabled = wasOn[r];
                foreach (KeyValuePair<Light, bool> p in lightOn) if (p.Key != null) p.Key.enabled = p.Value;
                RenderSettings.ambientMode = ambMode;
                RenderSettings.ambientLight = ambLight;
                RenderTexture.active = null;
            }
            return result.OrderByDescending(x => x.score).ToList();
        }

        private static bool Reaches(Light l, List<Vector3> points)
        {
            Vector3 o = l.transform.position;
            float range = l.range + 0.5f, cone = l.type == LightType.Spot ? Mathf.Cos(Mathf.Min(179f, l.spotAngle * 0.5f + 10f) * Mathf.Deg2Rad) : -2f;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - o;
                float m = d.magnitude;
                if (m > range) continue;
                if (cone > -1.5f && m > 0.3f && Vector3.Dot(d / m, l.transform.forward) < cone) continue;
                return true;
            }
            return false;
        }

        /// <summary>The level of a channel value; a value more than 3 of 255 from any level counts as off.</summary>
        private static int Level(byte v, bool srgb, ref int off)
        {
            float x = srgb ? Mathf.GammaToLinearSpace(v / 255f) * 255f : v;
            float step = 255f / (Levels - 1f);
            int k = Mathf.Clamp(Mathf.RoundToInt(x / step), 0, Levels - 1);
            if (Mathf.Abs(x - k * step) > 3f) off++;
            return k;
        }

        private static bool Touches(Light l, Bounds b) => b.SqrDistance(l.transform.position) <= (l.range + 0.5f) * (l.range + 0.5f);

        private static long Tris(Renderer r)
        {
            MeshFilter f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) return 0;
            long n = 0;
            for (int s = 0; s < f.sharedMesh.subMeshCount; s++) n += f.sharedMesh.GetIndexCount(s) / 3;
            return n;
        }
    }
}
#endif
