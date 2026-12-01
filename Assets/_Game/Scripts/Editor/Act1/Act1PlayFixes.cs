#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The faults of Bruno's play of 2026-11-30 in the level (round 553):
    ///   1. The W14 show did not start: its trigger stood 1.1 m north of the W2 doorway (the room grew in round 294 and the trigger grew
    ///      with it). Now it covers the east strip of the room, both doorways (W2 and W6).
    ///   2. "The tv should also be mounted onto the wall": the flat TV hangs on the north wall (the wall all the W14 cameras look at), in
    ///      the bay west of the crayon code, its screen centre at 1.7 m, on a bracket; its legs are cut off (a wall copy of the mesh); no
    ///      table.
    ///   3. "Microwave still shows placeholder microwave when interacted with": the greybox light panel and lunch box go, and the stock
    ///      microwave gets a warm lit window and a small warm lamp in front of it while it runs (W15, G10, G11).
    ///   4. "Notes on wall should also be readable ... and then it is saved like a note": the paper notes are log pickups that hold their
    ///      paper (WallNotes). Signs with real reading text are ReadableSigns: Interact reads them, nothing is saved (ReadableSigns).
    ///   5. "We need to add some short pills through the level": five SHORT capsules on the way (ShortCapsules; the places PROPOSED).
    /// Rooms runs on floor 2 after Act1Finish.Rooms (the TV, before the last NavMesh bake); World runs after Act1Signs.Finish (the signs are
    /// dressed). Patch applies all of it to the saved scenes (Act1 and the ward slice) with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlayFixes.Patch
    /// </summary>
    public static class Act1PlayFixes
    {
        // ── Helpers ──────────────────────────────────────────────────

        private static Bounds Shown(Transform t, bool all = false)
        {
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (!all && (!r.enabled || !r.gameObject.activeInHierarchy)) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(t.position, Vector3.zero);
            return b;
        }

        private static Transform Props(Room r) => r != null ? r.transform.Find("[Props]") : null;

        /// <summary>Takes the renderers out of every camera's baked sight lists (CameraSight): a moved or new thing must never be hidden by an old bake.</summary>
        private static void Unhide(IEnumerable<Renderer> renderers)
        {
            var set = new HashSet<Renderer>(renderers.Where(r => r != null));
            foreach (CameraSight sight in Object.FindObjectsByType<CameraSight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int before = sight.hidden.Length + sight.shadowOnly.Length;
                sight.hidden = sight.hidden.Where(r => r != null && !set.Contains(r)).ToArray();
                sight.shadowOnly = sight.shadowOnly.Where(r => r != null && !set.Contains(r)).ToArray();
                if (sight.hidden.Length + sight.shadowOnly.Length != before) EditorUtility.SetDirty(sight);
            }
        }

        // ── 1. The W14 show starts at the doorways ────────────────────

        /// <summary>How far into W14 from its east wall the trigger of the show reaches (the W2 doorway is on the east wall, the W6 doorway on the south wall at x -1.5).</summary>
        public const float ShowEntryDepth = 3.2f;

        /// <summary>The trigger of the show: the east strip of the room, wall to wall, so she enters it as she comes through either doorway.</summary>
        public static bool DayRoomTrigger(Room w14)
        {
            Transform trig = w14.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Trigger_W14_TV");
            BoxCollider box = trig != null ? trig.GetComponent<BoxCollider>() : null;
            if (box == null) { Debug.LogWarning("[Act1PlayFixes] W14: no Trigger_W14_TV"); return false; }
            Vector4 r = w14.rect;
            float x0 = r.z - ShowEntryDepth, x1 = r.z - 0.05f, z0 = r.y + 0.05f, z1 = r.w - 0.05f;
            trig.SetPositionAndRotation(w14.transform.position + new Vector3((x0 + x1) * 0.5f, 1f, (z0 + z1) * 0.5f), Quaternion.identity);
            box.center = Vector3.zero;
            box.size = new Vector3(x1 - x0, 2f, z1 - z0);
            EditorUtility.SetDirty(box);
            EditorUtility.SetDirty(trig);
            Act1Art.Changes.Add($"W14\tTrigger_W14_TV\tthe east strip of the room, {x1 - x0:0.0} x {z1 - z0:0.0} m: both doorways (round 553)".Replace(',', '.'));
            return true;
        }

        // ── 2. The W14 TV on the wall ─────────────────────────────────

        public const float TvScreenCentre = 1.7f, TvWallGap = 0.05f;
        public const string WallTvMeshPath = Act1Details.MeshRoot + "/SM_flat_tv_wall.asset";

        /// <summary>
        /// The flat TV on the north wall of W14, in the bay of the roof frames west of the crayon code (the frame rule of Act1Art.DayRoom:
        /// one each 1.75 m; Act1Details.DayRoomCode puts the code between two ribs). Every W14 camera looks north at that wall, and the
        /// low camera (her place in front of the TV is in its zone) sees the screen square on. The table goes. Safe to run again.
        /// </summary>
        public static bool DayRoomTv(Room w14)
        {
            Transform props = Props(w14);
            Transform tv = props != null ? props.Find("TV") : null;
            InWorldScreen screen = tv != null ? tv.GetComponent<InWorldScreen>() : null;
            Transform model = tv != null ? tv.Find("Tv_0_0_Model") : null;
            Transform face = tv != null ? tv.Find("CrtFace_0_0") : null;
            if (screen == null || model == null || face == null) { Debug.LogWarning("[Act1PlayFixes] W14: no TV with its stock model and face"); return false; }
            var gone = new List<Renderer>();
            foreach (string n in new[] { "TV_Table", "TV_Table_Model" })
            {
                Transform t = props.Find(n);
                if (t == null) continue;
                gone.AddRange(t.GetComponentsInChildren<Renderer>(true));
                Object.DestroyImmediate(t.gameObject);
            }
            MeshFilter mf = model.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) mf.sharedMesh = WallTvMesh(mf.sharedMesh); // made once; a run again fits its box again

            // The bay: between the two roof ribs west of the code (the rib places of Act1Art.DayRoom).
            Vector4 r = w14.rect;
            Vector3 o = w14.transform.position;
            float width = r.z - r.x;
            int frames = Mathf.Max(4, Mathf.RoundToInt(width / 1.75f));
            var ribs = Enumerable.Range(0, frames).Select(i => r.x + width * (i + 0.5f) / frames).ToList();
            Transform code = props.Find("Sign_Code");
            float codeX = code != null ? code.position.x - o.x : (r.x + r.z) * 0.5f;
            int east = ribs.FindIndex(x => x > codeX); // the rib east of the code
            int west = Mathf.Max(1, (east < 0 ? ribs.Count : east) - 1); // the rib west of the code
            float bayX = (ribs[west - 1] + ribs[west]) * 0.5f;
            float wallZ = r.w - DemoRoom.Wall * 0.5f;
            Vector3 front = Vector3.back;

            tv.rotation = Quaternion.LookRotation(-front); // the screen root looks into the wall: its children keep their poses (DemoRoom.CrtWall)
            Physics.SyncTransforms();
            Bounds m = Shown(model, all: true);
            Vector3 shift = new Vector3(o.x + bayX - m.center.x, o.y + TvScreenCentre - face.position.y, o.z + wallZ - TvWallGap - m.max.z);
            tv.position += shift;
            m.center += shift;
            // The greybox tube's collider (the renderer is off) fits the flat TV now; a bracket holds it off the wall.
            Transform tube = tv.Find("Crt_0_0");
            if (tube != null)
            {
                tube.SetPositionAndRotation(m.center, tv.rotation);
                tube.localScale = new Vector3(m.size.x, m.size.y, m.size.z);
            }
            Transform bracket = tv.Find("Tv_Bracket");
            if (bracket == null)
            {
                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = "Tv_Bracket";
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(tv, false);
                b.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("tv_bracket", new Color(0.07f, 0.07f, 0.075f), 0.4f, 0.6f);
                bracket = b.transform;
            }
            bracket.SetPositionAndRotation(new Vector3(m.center.x, face.position.y, m.max.z + TvWallGap * 0.5f + 0.003f), tv.rotation);
            bracket.localScale = new Vector3(0.35f, 0.25f, TvWallGap);
            Transform point = tv.Find("Point");
            if (point != null) point.position = new Vector3(face.position.x, o.y + 1f, face.position.z) + front * 0.6f;
            screen.range = 3.2f;
            EditorUtility.SetDirty(screen);
            foreach (Transform t in tv.GetComponentsInChildren<Transform>(true)) { t.gameObject.isStatic = false; EditorUtility.SetDirty(t); }
            Unhide(tv.GetComponentsInChildren<Renderer>(true).Concat(gone));
            Act1Art.Changes.Add($"W14\tTV\ton the north wall in the bay x {o.x + bayX:0.00}, the screen centre at {TvScreenCentre:0.0} m, on a bracket; no table (round 553)".Replace(',', '.'));
            return true;
        }

        /// <summary>The flat TV with no legs (the triangles under the bottom edge of its frame), for the wall. Made once, in the Act1 mesh folder.</summary>
        private static Mesh WallTvMesh(Mesh source)
        {
            var kept = AssetDatabase.LoadAssetAtPath<Mesh>(WallTvMeshPath);
            if (kept != null)
            {
                Bounds used = UsedBounds(kept);
                if (kept.bounds != used) { kept.bounds = used; EditorUtility.SetDirty(kept); AssetDatabase.SaveAssets(); }
                return kept;
            }
            using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(source);
            Mesh.MeshData d = data[0];
            int n = d.vertexCount;
            var v = new Unity.Collections.NativeArray<Vector3>(n, Unity.Collections.Allocator.Temp);
            var nr = new Unity.Collections.NativeArray<Vector3>(n, Unity.Collections.Allocator.Temp);
            var tg = new Unity.Collections.NativeArray<Vector4>(n, Unity.Collections.Allocator.Temp);
            var uv = new Unity.Collections.NativeArray<Vector2>(n, Unity.Collections.Allocator.Temp);
            d.GetVertices(v);
            if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) d.GetNormals(nr);
            if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)) d.GetTangents(tg);
            if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) d.GetUVs(0, uv);
            var subs = new List<int[]>();
            for (int s = 0; s < d.subMeshCount; s++)
            {
                var idx = new Unity.Collections.NativeArray<int>(d.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp);
                d.GetIndices(idx, s);
                subs.Add(idx.ToArray());
                idx.Dispose();
            }
            // The screen: the largest flat part that looks to the model's front (+z). Its bottom edge less 2 cm is the cut (the frame stays).
            var planes = new Dictionary<int, (float area, float y0)>();
            foreach (int[] t in subs)
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], cr = Vector3.Cross(b - a, c - a);
                    if (cr.sqrMagnitude < 1e-12f || Vector3.Dot(cr.normalized, Vector3.forward) < 0.97f) continue;
                    int key = Mathf.RoundToInt((a.z + b.z + c.z) / 3f * 1000f);
                    float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    planes[key] = planes.TryGetValue(key, out var p) ? (p.area + cr.magnitude * 0.5f, Mathf.Min(p.y0, y0)) : (cr.magnitude * 0.5f, y0);
                }
            float cut = planes.Count > 0 ? planes.OrderByDescending(p => p.Value.area).First().Value.y0 - 0.02f : float.MinValue;
            var mesh = new Mesh { name = source.name + "_wall" };
            mesh.indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v);
            if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) mesh.SetNormals(nr);
            if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)) mesh.SetTangents(tg);
            if (d.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Count;
            int dropped = 0;
            for (int s = 0; s < subs.Count; s++)
            {
                var keep = new List<int>();
                int[] t = subs[s];
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    if ((v[t[i]].y + v[t[i + 1]].y + v[t[i + 2]].y) / 3f < cut) { dropped++; continue; }
                    keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
                }
                mesh.SetTriangles(keep, s);
            }
            mesh.bounds = UsedBounds(mesh); // the legs' vertices stay in the buffer: the box of the kept triangles only (the TV goes flat on the wall)
            v.Dispose(); nr.Dispose(); tg.Dispose(); uv.Dispose();
            System.IO.Directory.CreateDirectory(Act1Details.MeshRoot);
            AssetDatabase.CreateAsset(mesh, WallTvMeshPath);
            Debug.Log($"[Act1PlayFixes] the wall TV mesh: {dropped} triangles under y {cut:0.000} (the legs) cut off");
            return mesh;
        }

        /// <summary>The box of the vertices that the triangles of a readable mesh use.</summary>
        private static Bounds UsedBounds(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            bool any = false;
            Bounds b = default;
            for (int s = 0; s < mesh.subMeshCount; s++)
                foreach (int i in mesh.GetTriangles(s))
                {
                    if (!any) { b = new Bounds(v[i], Vector3.zero); any = true; } else b.Encapsulate(v[i]);
                }
            return any ? b : mesh.bounds;
        }

        // ── 3. The microwave's lit window ─────────────────────────────

        public const string GlowWindow = "Window_Glow", GlowLamp = "Window_Lamp";
        /// <summary>The lit part of the door glass (a share of each side): the glass keeps a dark border, as a real oven window.</summary>
        public const float WindowInset = 0.8f;

        /// <summary>
        /// The window of the stock microwave P31a in the frame of its mesh (its front is +z). The model has no hole: its window is dark glass
        /// in the door, the dark part of its base colour map. A grid of the front, 5 mm a cell: each cell takes the front-most triangle, and
        /// is dark when the texel under it is dark (luminance under WindowDark) and it lies on the front (within 6 cm of the front-most face).
        /// The largest connected dark part is the glass front; the bright handle cuts it into the door and the control panel, and the widest
        /// run of dark columns is the door glass. Returns its middle (on the glass) and its size. False when no dark part covers 15 to 80 %
        /// of the front.
        /// </summary>
        public const float WindowDark = 0.16f;

        public static bool FindWindow(Mesh mesh, Texture baseMap, out Vector3 centre, out Vector2 size, out string report)
        {
            if (windows.TryGetValue(mesh, out var w)) { centre = w.centre; size = w.size; report = w.report; return w.found; }
            bool found = FindWindowOnce(mesh, baseMap, out centre, out size, out report);
            windows[mesh] = (found, centre, size, report);
            return found;
        }

        private static readonly Dictionary<Mesh, (bool found, Vector3 centre, Vector2 size, string report)> windows = new Dictionary<Mesh, (bool, Vector3, Vector2, string)>();

        private static bool FindWindowOnce(Mesh mesh, Texture baseMap, out Vector3 centre, out Vector2 size, out string report)
        {
            centre = Vector3.zero; size = Vector2.zero; report = "";
            // The base colour map as pixels: the file itself (the imported texture is not readable).
            string texPath = baseMap != null ? AssetDatabase.GetAssetPath(baseMap) : "";
            if (string.IsNullOrEmpty(texPath) || !System.IO.File.Exists(texPath)) { report = "no base colour map"; return false; }
            var img = new Texture2D(2, 2);
            if (!img.LoadImage(System.IO.File.ReadAllBytes(texPath))) { Object.DestroyImmediate(img); report = "the map does not load"; return false; }
            var tris = new List<(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)>();
            using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                Mesh.MeshData d = data[0];
                using var v = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
                using var uv = new Unity.Collections.NativeArray<Vector2>(d.vertexCount, Unity.Collections.Allocator.Temp);
                d.GetVertices(v);
                d.GetUVs(0, uv);
                for (int s = 0; s < d.subMeshCount; s++)
                {
                    using var idx = new Unity.Collections.NativeArray<int>(d.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp);
                    d.GetIndices(idx, s);
                    for (int i = 0; i + 2 < idx.Length; i += 3) tris.Add((v[idx[i]], v[idx[i + 1]], v[idx[i + 2]], uv[idx[i]], uv[idx[i + 1]], uv[idx[i + 2]]));
                }
            }
            Bounds mb = mesh.bounds;
            const float cell = 0.005f;
            int nx = Mathf.CeilToInt(mb.size.x / cell), ny = Mathf.CeilToInt(mb.size.y / cell);
            var depth = new float[nx, ny];
            var dark = new bool[nx, ny];
            float front = float.MinValue;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    float x = mb.min.x + (i + 0.5f) * cell, y = mb.min.y + (j + 0.5f) * cell, best = float.MinValue;
                    Vector2 bestUv = Vector2.zero;
                    foreach (var t in tris)
                    {
                        // The z where the line (x, y) meets the triangle, if it does (barycentric in the xy plane).
                        float den = (t.b.y - t.c.y) * (t.a.x - t.c.x) + (t.c.x - t.b.x) * (t.a.y - t.c.y);
                        if (Mathf.Abs(den) < 1e-12f) continue;
                        float l1 = ((t.b.y - t.c.y) * (x - t.c.x) + (t.c.x - t.b.x) * (y - t.c.y)) / den, l2 = ((t.c.y - t.a.y) * (x - t.c.x) + (t.a.x - t.c.x) * (y - t.c.y)) / den, l3 = 1f - l1 - l2;
                        if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
                        float z = l1 * t.a.z + l2 * t.b.z + l3 * t.c.z;
                        if (z <= best) continue;
                        best = z;
                        bestUv = l1 * t.ua + l2 * t.ub + l3 * t.uc;
                    }
                    depth[i, j] = best;
                    if (best <= float.MinValue) continue;
                    front = Mathf.Max(front, best);
                    Color c = img.GetPixelBilinear(bestUv.x, bestUv.y);
                    dark[i, j] = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b < WindowDark;
                }
            Object.DestroyImmediate(img);
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) dark[i, j] &= depth[i, j] > front - 0.06f;
            var seen = new bool[nx, ny];
            List<(int, int)> bestPart = null;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    if (!dark[i, j] || seen[i, j]) continue;
                    var part = new List<(int, int)>();
                    var stack = new Stack<(int, int)>();
                    stack.Push((i, j));
                    seen[i, j] = true;
                    while (stack.Count > 0)
                    {
                        (int ci, int cj) = stack.Pop();
                        part.Add((ci, cj));
                        foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int a = ci + di, b = cj + dj;
                            if (a < 0 || b < 0 || a >= nx || b >= ny || seen[a, b] || !dark[a, b]) continue;
                            seen[a, b] = true;
                            stack.Push((a, b));
                        }
                    }
                    if (bestPart == null || part.Count > bestPart.Count) bestPart = part;
                }
            int cells = nx * ny;
            if (bestPart == null || bestPart.Count < cells * 0.15f || bestPart.Count > cells * 0.8f)
            {
                report = $"no dark part of 15 to 80 % of the front ({(bestPart == null ? 0 : bestPart.Count)} of {cells} cells)";
                return false;
            }
            // The rectangle of the window: the rows and columns that are mostly dark (a stray dark cell on the frame does not widen it).
            int i0 = bestPart.Min(c => c.Item1), i1 = bestPart.Max(c => c.Item1), j0 = bestPart.Min(c => c.Item2), j1 = bestPart.Max(c => c.Item2);
            var inPart = new HashSet<(int, int)>(bestPart);
            bool Col(int i) => Enumerable.Range(j0, j1 - j0 + 1).Count(j => inPart.Contains((i, j))) > (j1 - j0 + 1) / 2;
            bool Row(int j) => Enumerable.Range(i0, i1 - i0 + 1).Count(i => inPart.Contains((i, j))) > (i1 - i0 + 1) / 2;
            // The door glass and the control panel are one dark sheet, cut by the bright handle: the widest run of dark columns is the door.
            (int a0, int a1) Longest(int from, int to, System.Func<int, bool> dark)
            {
                (int, int) best = (from, from - 1);
                for (int k = from; k <= to; k++)
                {
                    if (!dark(k)) continue;
                    int e = k;
                    while (e + 1 <= to && dark(e + 1)) e++;
                    if (e - k > best.Item2 - best.Item1) best = (k, e);
                    k = e;
                }
                return best;
            }
            (i0, i1) = Longest(i0, i1, Col);
            (j0, j1) = Longest(j0, j1, Row);
            if (i1 < i0 || j1 < j0) { report = "no dark run"; return false; }
            List<float> zs = bestPart.Where(c => c.Item1 >= i0 && c.Item1 <= i1 && c.Item2 >= j0 && c.Item2 <= j1).Select(c => depth[c.Item1, c.Item2]).OrderBy(z => z).ToList();
            float zWindow = zs.Count > 0 ? zs[zs.Count / 2] : front;
            size = new Vector2((i1 - i0 + 1) * cell, (j1 - j0 + 1) * cell);
            centre = new Vector3(mb.min.x + (i0 + i1 + 1) * 0.5f * cell, mb.min.y + (j0 + j1 + 1) * 0.5f * cell, zWindow);
            report = $"dark glass {size.x:0.000} x {size.y:0.000} m at ({centre.x:0.000}, {centre.y:0.000}), {front - zWindow:0.000} m behind the front, {bestPart.Count} of {cells} cells";
            return true;
        }

        /// <summary>
        /// A microwave fixture with the stock model: the greybox light panel and lunch box under its Glow go, and Glow holds a warm lit quad on
        /// the model's window and a small warm lamp in front of it (the lit inside spills on the counter). The Fixture shows Glow while it runs.
        /// Safe to run again. False when the holder has no stock model.
        /// </summary>
        public static bool MicrowaveGlow(Transform holder)
        {
            Fixture fx = holder.GetComponent<Fixture>();
            Transform model = holder.Find("microwave_Model");
            Transform glow = fx != null && fx.shown != null ? fx.shown.transform : holder.Find("Glow");
            if (model == null || glow == null) return false;
            foreach (string n in new[] { "Light", "Lunch_Box" })
            {
                Transform t = glow.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            Transform quad = glow.Find(GlowWindow);
            if (quad == null)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = GlowWindow;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(glow, false);
                quad = q.transform;
            }
            MeshFilter mf = model.GetComponentInChildren<MeshFilter>();
            Renderer mr0 = mf != null ? mf.GetComponent<Renderer>() : null;
            Texture map = mr0 != null && mr0.sharedMaterial != null && mr0.sharedMaterial.HasProperty("_BaseMap") ? mr0.sharedMaterial.GetTexture("_BaseMap") : null;
            string report = "";
            if (mf == null || mf.sharedMesh == null || !FindWindow(mf.sharedMesh, map, out Vector3 local, out Vector2 window, out report))
            {
                Debug.LogWarning($"[Act1PlayFixes] {holder.name}: no window on the microwave mesh: {report}");
                return false;
            }
            Vector3 front = mf.transform.forward, at = mf.transform.TransformPoint(local);
            quad.SetPositionAndRotation(at + front * 0.003f, Quaternion.LookRotation(-front)); // a quad is seen from its -z side
            quad.localScale = new Vector3(window.x * WindowInset, window.y * WindowInset, 1f); // the lit oven seen through the glass, a dark border round it
            MeshRenderer mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Act1Art.Emissive("microwave_window_lit", new Color(1f, 0.66f, 0.3f), 0.75f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Transform lampT = glow.Find(GlowLamp);
            if (lampT == null)
            {
                lampT = new GameObject(GlowLamp).transform;
                lampT.SetParent(glow, false);
            }
            lampT.position = at + front * 0.12f;
            if (!lampT.TryGetComponent(out Light lamp)) lamp = lampT.gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.74f, 0.4f);
            lamp.intensity = 0.7f;
            lamp.range = 1.1f;
            lamp.shadows = LightShadows.None;
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
            lamp.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
            foreach (Transform t in glow.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            EditorUtility.SetDirty(glow.gameObject);
            Act1Art.Changes.Add($"{holder.GetComponentInParent<Room>(true)?.id}\t{holder.name}\tthe greybox light and lunch box -> a lit window on the stock model ({report}) and a warm lamp (round 553)");
            return true;
        }

        // ── 4. The wall notes are logs ───────────────────────────────

        /// <summary>
        /// The paper notes on the walls that a person reads and keeps (Bruno, round 553: "notes on wall should also be readable ... and then it
        /// is saved like a note"; "signs like the halon warning should not be collectable"): the sign, the pickup that holds it, the log id and
        /// name (the names PROPOSED). The words of the log are the words on the paper (SignWords), so the CANON words of DEMO_PLAN §7 stay
        /// verbatim. Printed signs, plates, warnings, the banner and the crayon code on the W14 wall stay plain signs.
        /// </summary>
        public static readonly (string sign, string room, string pickup, string itemId, string name)[] Notes =
        {
            ("Sign_Handbook", "W15", "Note_W15_Handbook", "note_w15_handbook", "STAFF HANDBOOK PAGE"),
            ("Sign_Leftovers", "W15", "Note_W15_Pizza", "note_w15_pizza", "PIZZA BOX NOTES"),
            ("IT_Note", "G8", "Note_G8_IT", "note_g8_it", "IT NOTE"),
            ("Sign_Riser_Note", "G16", "Note_G16_Riser", "note_g16_riser", "RISER NOTE"),
        };

        /// <summary>
        /// Each note of Notes becomes a log pickup: a trigger box over the paper with an ItemPickup, and the paper (the dressed sign, its own
        /// texture and words) under it as its "Look", and its face or words as the page of the reader's closeup (ItemPickup.page). The paper
        /// stays where it is on the wall, also after the take (the reader of round 553, PageReread). Safe to run again. Returns the notes done.
        /// </summary>
        public static int WallNotes(IEnumerable<Room> rooms)
        {
            int n = 0;
            var byId = rooms.GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());
            foreach ((string sign, string roomId, string pickupName, string itemId, string name) in Notes)
            {
                if (!byId.TryGetValue(roomId, out Room room)) continue;
                Transform props = room.transform.Find("[Props]");
                if (props == null) continue;
                ItemPickup done = props.GetComponentsInChildren<ItemPickup>(true).FirstOrDefault(p => p.name == pickupName);
                if (done != null) { ClearOfTrim(done, room); n++; continue; } // done before: only the trim rule again
                SignWords paper = props.GetComponentsInChildren<SignWords>(true).FirstOrDefault(s => s.name == sign);
                if (paper == null) { Debug.LogWarning($"[Act1PlayFixes] {roomId}: no {sign}"); continue; }
                string words = paper.words;
                if (string.IsNullOrWhiteSpace(words))
                {
                    // The riser note: Act1Signs.SplitRiser cut the words of DEMO_PLAN at "By hand:"; the plan writes "(by hand)" now.
                    words = NoteWords(sign);
                    if (!string.IsNullOrEmpty(words)) { paper.words = words; EditorUtility.SetDirty(paper); }
                }
                if (string.IsNullOrWhiteSpace(words)) { Debug.LogWarning($"[Act1PlayFixes] {roomId}/{sign}: no words for the log"); continue; }
                ItemDefinition item = DemoItems.Log(itemId, name, words);
                Bounds b = Shown(paper.transform);
                Vector3 face = Vector3.ProjectOnPlane(paper.transform.forward, Vector3.up).normalized; // the side of the paper that looks into the room
                if (Vector3.Dot(face, room.Centre - b.center) < 0f) face = -face;
                float depth = 0.04f;
                Vector3 across = Vector3.Cross(Vector3.up, face).normalized;
                Vector3 size = new Vector3(Mathf.Max(0.1f, Mathf.Abs(Vector3.Dot(b.size, across))), Mathf.Max(0.1f, b.size.y), depth);
                var holder = new GameObject(pickupName);
                holder.transform.SetParent(paper.transform.parent, false);
                holder.transform.SetPositionAndRotation(b.center + face * (depth * 0.5f), Quaternion.LookRotation(face));
                holder.layer = LayerMask.NameToLayer("Default");
                BoxCollider box = holder.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = size;
                ItemPickup pickup = holder.AddComponent<ItemPickup>();
                pickup.item = item;
                pickup.range = 1.6f;
                pickup.needsSight = true; // not through the wall it hangs on
                var look = new GameObject("Look");
                look.transform.SetParent(holder.transform, false);
                paper.transform.SetParent(look.transform, true);
                // The closeup of the reader frames the page: the code words (a TextMeshPro), else the face with the words in its texture.
                Transform code = paper.transform.Find("Words"), faceQuad = paper.transform.Find("Face");
                pickup.page = code != null && code.GetComponent<TMPro.TextMeshPro>() != null ? code : faceQuad;
                foreach (Transform t in look.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false; // it leaves with the take
                EditorUtility.SetDirty(pickup);
                ClearOfTrim(pickup, room);
                Act1Art.Changes.Add($"{roomId}\t{sign}\tthe wall note -> the log pickup {pickupName} ({itemId}), the paper stays on the wall (round 553)");
                n++;
            }
            return n;
        }

        /// <summary>
        /// A note page whose edge a thing on the wall covers (a door casing stands 18 cm out from the wall: it hid 8 cm of the W15 handbook
        /// page) slides along the wall away from it, 2 cm clear, at most 0.4 m. The renderers that show (enabled), not of the note.
        /// </summary>
        private static void ClearOfTrim(ItemPickup note, Room room)
        {
            Transform look = note.transform.Find("Look");
            if (look == null) return;
            Bounds page = Shown(look);
            Vector3 face = note.transform.forward; // the holder looks into the room
            Vector3 across = Vector3.Cross(Vector3.up, face).normalized;
            Vector3 axis = new Vector3(Mathf.Abs(face.x), Mathf.Abs(face.y), Mathf.Abs(face.z));
            float half = Vector3.Dot(page.extents, axis);
            Vector3 size = page.size + Vector3.one * 0.02f;
            size = size - Vector3.Scale(size, axis) + axis * 0.1f;
            var slab = new Bounds(page.center + face * (half + 0.052f), size);
            float shift = 0f;
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r.transform.IsChildOf(note.transform) || r is ParticleSystemRenderer || !r.bounds.Intersects(slab)) continue;
                // Slide the page off the thing, along the wall, on the side of the page's middle.
                float pc = Vector3.Dot(page.center, across), rc = Vector3.Dot(r.bounds.center, across);
                float pHalf = Vector3.Dot(page.extents, new Vector3(Mathf.Abs(across.x), 0f, Mathf.Abs(across.z)));
                float rHalf = Vector3.Dot(r.bounds.extents, new Vector3(Mathf.Abs(across.x), 0f, Mathf.Abs(across.z)));
                float need = pHalf + rHalf + 0.02f - Mathf.Abs(pc - rc);
                if (need <= 0f) continue;
                float s = Mathf.Sign(pc - rc) * need;
                if (Mathf.Abs(s) > Mathf.Abs(shift)) shift = s;
            }
            if (Mathf.Abs(shift) < 0.001f || Mathf.Abs(shift) > 0.4f) return;
            note.transform.position += across * shift;
            EditorUtility.SetDirty(note.transform);
            Act1Art.Changes.Add($"{room.id}\t{note.name}\t{shift:0.00} m along the wall, clear of the trim in front of its page (round 553)".Replace(',', '.'));
        }

        /// <summary>The words of a note whose sign has none (the riser note): the "(by hand)" part of its DEMO_PLAN §7 row.</summary>
        private static string NoteWords(string sign)
        {
            if (sign != "Sign_Riser_Note") return "";
            string all = DemoPlan.Sign("G16, the riser room", "");
            int hand = all.IndexOf("(by hand)", System.StringComparison.OrdinalIgnoreCase);
            return hand >= 0 ? all.Substring(hand + "(by hand)".Length).Trim() : "";
        }

        // ── 4b. The signs she reads in place ──────────────────────────

        /// <summary>Signs with reading text a player who pays attention should be able to read (round 553), whatever their length.</summary>
        public static readonly Dictionary<string, string> ReadableTitles = new Dictionary<string, string>
        {
            { "Sign_Halon_Danger", "the halon warning" }, { "Sign_Lockout", "the lockout label" }, { "Sign_Halon_Abort", "the emergency stop panel" },
            { "Sign_Halon_Hand", "the note under the warning" }, { "Sign_Lodge_Closed", "the notice" },
        };

        /// <summary>A sign with at least this many characters of words is read in place too (several lines of text); shorter plates stay plain.</summary>
        public const int ReadableLength = 60;

        private static readonly HashSet<string> NeverRead = new HashSet<string> { "Sign_Code", "Sign_Name", "Sign_Banner", "Sign_Wash" };

        /// <summary>
        /// Every sign of the rooms with reading text gets a ReadableSign (Interact: the closeup, then the words; nothing saved): the signs of
        /// ReadableTitles, and every sign of ReadableLength characters or more but the screens, the coda, the notes and the plain plates.
        /// Returns the signs done.
        /// </summary>
        public static List<string> ReadableSigns(IEnumerable<Room> rooms)
        {
            var done = new List<string>();
            foreach (Room room in rooms)
            {
                Transform props = Props(room);
                if (props == null) continue;
                foreach (SignWords s in props.GetComponentsInChildren<SignWords>(true))
                {
                    if (NeverRead.Contains(s.name) || s.name.StartsWith("Label_") || s.GetComponentInParent<ItemPickup>(true) != null) continue;
                    if (s.group == "SCREEN" || s.group == "CODA") continue;
                    bool named = ReadableTitles.TryGetValue(s.name, out string title);
                    if (!named && (string.IsNullOrWhiteSpace(s.words) || s.words.Length < ReadableLength)) continue;
                    if (!s.TryGetComponent(out ReadableSign read)) read = s.gameObject.AddComponent<ReadableSign>();
                    read.title = named ? title : s.group == "HAND" ? "the note" : s.group == "NOTICE" ? "the notice" : "the sign";
                    read.words = s.words;
                    Transform words = s.transform.Find("Words"), face = s.transform.Find("Face");
                    read.page = words != null && words.GetComponent<TMPro.TextMeshPro>() != null ? words : face;
                    read.range = 1.6f;
                    read.needsSight = true;
                    read.point = ReadPoint(s.transform, room);
                    EditorUtility.SetDirty(read);
                    done.Add($"{room.id}/{s.name}");
                }
            }
            return done;
        }

        /// <summary>A point 5 cm in front of the face of a sign, on the side that looks into its room (the reach and the sight test go to it).</summary>
        private static Transform ReadPoint(Transform sign, Room room)
        {
            Transform p = sign.Find("Read_Point");
            if (p == null)
            {
                p = new GameObject("Read_Point").transform;
                p.SetParent(sign, false);
            }
            Bounds b = Shown(sign, all: true);
            Vector3 face = Vector3.ProjectOnPlane(sign.forward, Vector3.up).normalized;
            if (face.sqrMagnitude < 0.5f) face = Vector3.up; // a sign on the floor (the H5 drop sign)
            else if (Vector3.Dot(face, room.Centre - b.center) < 0f) face = -face;
            p.position = b.center + face * 0.05f;
            return p;
        }

        // ── 5. The SHORT capsules ─────────────────────────────────────

        /// <summary>
        /// The SHORT capsules on the way (round 553; PROPOSED places), none in the Hold (DEMO_PLAN §2.2): the room, the prop it lies on
        /// or beside, the offset from the middle of that prop (x, z metres), and on its top or on the floor. Act1Logs drops each one onto the
        /// mesh under it and gives it the capsule model.
        /// </summary>
        public static readonly (string name, string room, string prop, Vector2 offset, bool top)[] Shorts =
        {
            ("Capsule_Short_W9", "W9", "Counter_Tile", new Vector2(-1.2f, -0.5f), true),            // the nurses' station counter, by the monitors
            ("Capsule_Short_W11", "W11", "Bench_Model", new Vector2(-0.6f, 0f), true),             // the mapping lab bench, before the cold room
            ("Capsule_Short_G5", "G5", "Waiting_Chairs_1_Model", new Vector2(0f, 0.8f), false),    // the foyer floor by the waiting chairs, before the fight
            ("Capsule_Short_G19", "G19", "Pass_Model", new Vector2(0.7f, 0f), true),              // the kitchen pass, beside the dining hall
            ("Capsule_Short_U1", "U1", "Cement_Mixer_Model", new Vector2(0f, 0.9f), false),       // the unfinished wing floor by the mixer
        };

        /// <summary>Places the SHORT capsules of Shorts in the rooms (a capsule already there is made again). Returns the capsules placed now.</summary>
        public static List<ItemPickup> ShortCapsules(IEnumerable<Room> rooms)
        {
            var made = new List<ItemPickup>();
            var byId = rooms.GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());
            ItemDefinition item = ItemAssets.Drug(DrugType.Red);
            foreach ((string name, string roomId, string propName, Vector2 offset, bool top) in Shorts)
            {
                if (!byId.TryGetValue(roomId, out Room room)) continue;
                Transform props = Props(room);
                if (props == null) continue;
                Transform old = props.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject); // made again: its place follows the rule of now
                Transform prop = props.Find(propName);
                if (prop == null) { Debug.LogWarning($"[Act1PlayFixes] {roomId}: no {propName} for {name}"); continue; }
                Bounds b = Shown(prop);
                Vector3 at = new Vector3(b.center.x + offset.x, top ? b.max.y + 0.15f : room.BaseY + 0.15f, b.center.z + offset.y);
                GameObject obj = ItemAssets.Pickup(props.gameObject, name, item, PrimitiveType.Capsule, at, Vector3.one * 0.3f, Quaternion.Euler(0f, 0f, 90f));
                obj.transform.position = at; // ItemAssets.Pickup places in the frame of [Props]: the rooms of floor 1 stand 4 m down and away
                made.Add(obj.GetComponent<ItemPickup>());
                Act1Art.Changes.Add($"{roomId}\t{name}\ta SHORT capsule {(top ? "on" : "by")} {propName} (round 553, PROPOSED)");
            }
            return made;
        }

        // ── The build and the patch ───────────────────────────────────

        /// <summary>Floor 2, after Act1Finish.Rooms and before the last NavMesh bake (Act1World.Build): the W14 trigger and TV.</summary>
        public static void Rooms(Dictionary<string, DemoRoom> rooms)
        {
            if (!rooms.TryGetValue("W14", out DemoRoom w14) || w14.Root == null) return;
            Room room = w14.Root.GetComponent<Room>();
            Debug.Log($"[Act1PlayFixes] W14: trigger {DayRoomTrigger(room)}, TV on the wall {DayRoomTv(room)}");
        }

        /// <summary>The whole level after Act1Signs.Finish (the signs are dressed): the notes, the readable signs, the SHORT capsules and their look.</summary>
        public static void World(Dictionary<string, DemoRoom> rooms)
        {
            List<Room> all = rooms.Values.Where(r => r.Root != null).Select(r => r.Root.GetComponent<Room>()).Where(r => r != null).ToList();
            int notes = WallNotes(all);
            List<string> read = ReadableSigns(all);
            List<ItemPickup> shorts = ShortCapsules(all);
            int dressed = Act1Logs.Build(all, shorts);
            Debug.Log($"[Act1PlayFixes] {notes} wall notes are logs; {read.Count} readable signs: {string.Join(", ", read)}; {shorts.Count} SHORT capsules ({dressed} pickups dressed)");
        }

        /// <summary>
        /// The saved scenes (Act1, then the ward slice) with all of it, no rebuild. Then the NavMesh of each scene again (the TV table was
        /// a prop of the bake). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlayFixes.Patch
        /// </summary>
        public static void Patch()
        {
            foreach ((string path, string nav) in new[] { (Act1World.ScenePath, Act1World.NavPath), (Act1World.WardScenePath, Act1World.WardNavPath) })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Act1Art.Changes.Clear();
                List<Room> rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
                Room w14 = rooms.FirstOrDefault(r => r.id == "W14");
                bool trigger = w14 != null && DayRoomTrigger(w14), tv = w14 != null && DayRoomTv(w14);
                int micro = 0;
                foreach (Fixture f in Object.FindObjectsByType<Fixture>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(f => f.kind == Fixture.Kind.Microwave))
                    if (MicrowaveGlow(f.transform)) micro++;
                int notes = WallNotes(rooms);
                List<string> read = ReadableSigns(rooms);
                List<ItemPickup> shorts = ShortCapsules(rooms);
                int dressed = Act1Logs.Build(rooms, shorts);
                Unhide(shorts.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)));
                Physics.SyncTransforms();
                GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
                if (navRoot != null && tv)
                {
                    Act1NavProps.OutOfTheBake(navRoot);
                    Physics.SyncTransforms();
                    RoomKit.BakeNavMesh(navRoot, nav);
                }
                foreach (string c in Act1Art.Changes) Debug.Log("[Act1PlayFixes] change\t" + c);
                Debug.Log($"[Act1PlayFixes] {scene.name}: W14 trigger {trigger}, TV {tv}; {micro} microwaves lit; {notes} wall notes; {read.Count} readable signs: {string.Join(", ", read)}; {shorts.Count} SHORT capsules; {dressed} pickups dressed");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The patch, the log pages (Act1Logs.RefreshPages) and the stills in one run.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlayFixes.PatchAll
        /// </summary>
        public static void PatchAll()
        {
            Patch();
            Act1Logs.RefreshPages();
            Stills();
        }

        /// <summary>
        /// The microwaves only, in the saved scenes (the window search again, no NavMesh bake), then the stills.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlayFixes.MicrowavesAndStills
        /// </summary>
        public static void MicrowavesAndStills()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Act1Art.Changes.Clear();
                int micro = Object.FindObjectsByType<Fixture>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(f => f.kind == Fixture.Kind.Microwave).Count(f => MicrowaveGlow(f.transform));
                foreach (string c in Act1Art.Changes) Debug.Log("[Act1PlayFixes] change\t" + c);
                Debug.Log($"[Act1PlayFixes] {scene.name}: {micro} microwaves lit");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Stills();
        }

        /// <summary>
        /// The stills of the fixes for Bruno (never saves): the W14 TV on the wall from its cameras and close, the screen showing the show's
        /// still; each microwave running, close and from the counter. Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1PlayFixes.Stills
        /// </summary>
        public static void Stills()
        {
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/act1_slice/fixes_2026-11-30");
            System.IO.Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            List<Room> rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
            Room w14 = rooms.First(r => r.id == "W14");
            InWorldScreen tv = w14.GetComponentsInChildren<InWorldScreen>(true).First();
            if (tv.watchStill != null && tv.faces.Length > 0)
            {
                var on = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                on.SetTexture("_BaseMap", tv.watchStill);
                on.SetColor("_BaseColor", new Color(1.3f, 1.3f, 1.3f));
                foreach (Renderer f in tv.faces) if (f != null) f.sharedMaterial = on; // as InWorldScreen shows it while it plays
            }
            int n = 0;
            Camera cam = new GameObject("Still_Camera").AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            foreach (FixedCamera fc in w14.GetComponentsInChildren<FixedCamera>(true))
            {
                // A fixed camera is a pose: the director's one camera takes it in play.
                cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
                cam.fieldOfView = fc.fieldOfView;
                if (GlorifiedBody.Automation.ShotRenderer.Render(cam, System.IO.Path.Combine(dir, $"w14_tv_{fc.name}.png"), 1920, 1080, useTargetTexture: true)) n++;
            }
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 50f;
            Vector3 c0 = tv.faces[0].bounds.center, fr = -tv.transform.forward;
            cam.transform.position = c0 + fr * 3.2f + Vector3.left * 1.2f - Vector3.up * 0.5f;
            cam.transform.LookAt(c0 - Vector3.up * 0.3f);
            GlorifiedBody.Automation.ShotRenderer.Render(cam, System.IO.Path.Combine(dir, "w14_tv_close.png"), 1920, 1080, useTargetTexture: true);
            foreach (Fixture fx in Object.FindObjectsByType<Fixture>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(f => f.kind == Fixture.Kind.Microwave))
            {
                string id = fx.GetComponentInParent<Room>(true)?.id ?? "room";
                Transform model = fx.transform.Find("microwave_Model");
                if (model == null) continue;
                Transform glowQuad = fx.shown != null ? fx.shown.transform.Find(GlowWindow) : null;
                Vector3 w = glowQuad != null ? glowQuad.position : Shown(model).center, f = model.forward;
                foreach (bool lit in new[] { false, true })
                {
                    if (fx.shown != null) fx.shown.SetActive(lit);
                    cam.fieldOfView = 45f;
                    cam.transform.position = w + f * 0.75f + Vector3.up * 0.25f + Vector3.Cross(Vector3.up, f) * 0.25f;
                    cam.transform.LookAt(w);
                    GlorifiedBody.Automation.ShotRenderer.Render(cam, System.IO.Path.Combine(dir, $"microwave_{id}_{(lit ? "running" : "off")}_close.png"), 1280, 720, useTargetTexture: true);
                    cam.transform.position = w + f * 1.9f + Vector3.up * 0.7f;
                    cam.transform.LookAt(w - Vector3.up * 0.1f);
                    GlorifiedBody.Automation.ShotRenderer.Render(cam, System.IO.Path.Combine(dir, $"microwave_{id}_{(lit ? "running" : "off")}_counter.png"), 1280, 720, useTargetTexture: true);
                }
                if (fx.shown != null) fx.shown.SetActive(false);
            }
            Debug.Log($"[Act1PlayFixes] stills in {dir}: {n} W14 camera frames, the close TV, the microwaves");
        }
    }
}
#endif
