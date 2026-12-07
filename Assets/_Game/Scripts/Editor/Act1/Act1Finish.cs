#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The finishing pass of the level (rounds 399 and 400, Bruno's walk of 2026-11-25). Rooms runs on each floor after its art and before
    /// its colliders and camera passes: the final screens, the sinks, the sheets, the fire, the desk's solid, the kitchen G19, the gap
    /// room G16. World runs when every room is at its place, before the last NavMesh bake: the chairs and tables she can move, the
    /// alarms and the sprinklers, the hand truck, the cameras that are off in combat.
    /// </summary>
    public static class Act1Finish
    {
        // ── Meshes (a model's mesh is not readable: the read-only data is) ──

        private struct Tri { public Vector3 a, b, c; public Vector3 N => Vector3.Cross(b - a, c - a); }

        /// <summary>The triangles of a model in world metres, all materials or the ones whose name ends so.</summary>
        private static List<Tri> Triangles(GameObject model, string materialEnd = null)
        {
            var list = new List<Tri>();
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(f.sharedMesh);
                Mesh.MeshData d = data[0];
                using var verts = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
                d.GetVertices(verts);
                for (int s = 0; s < d.subMeshCount; s++)
                {
                    Material m = s < r.sharedMaterials.Length ? r.sharedMaterials[s] : null;
                    if (materialEnd != null && (m == null || !m.name.EndsWith(materialEnd))) continue;
                    if (d.GetSubMesh(s).topology != MeshTopology.Triangles) continue;
                    using var idx = new Unity.Collections.NativeArray<int>(d.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp);
                    d.GetIndices(idx, s);
                    for (int i = 0; i + 2 < idx.Length; i += 3)
                        list.Add(new Tri { a = r.transform.TransformPoint(verts[idx[i]]), b = r.transform.TransformPoint(verts[idx[i + 1]]), c = r.transform.TransformPoint(verts[idx[i + 2]]) });
                }
            }
            return list;
        }

        private static Bounds Shown(GameObject g) => Act1Audit.Bounds(g);

        // ── Each floor, after its art ─────────────────────────────────

        public static void Rooms(Dictionary<string, DemoRoom> rooms)
        {
            int screens = 0, sinks = 0, sheets = 0, fires = 0;
            foreach (KeyValuePair<string, DemoRoom> p in rooms)
            {
                screens += Screens(p.Key, p.Value);
                if (p.Key != "W15") sinks += Sinks(p.Key, p.Value);
                fires += Fires(p.Key, p.Value);
            }
            rooms.TryGetValue("W15", out DemoRoom w15);
            if (w15 != null) sinks += BreakRoomSink(w15);
            if (rooms.TryGetValue("W4", out DemoRoom w4)) { sheets += ShowerCurtain(w4); Shower(w4); }
            if (rooms.TryGetValue("W3", out DemoRoom w3)) sheets += W3Curtain(w3.Props); // round 593
            foreach (string id in new[] { "U1", "G14", "U0" })
                if (rooms.TryGetValue(id, out DemoRoom r)) sheets += Sheets(id, r);
            foreach (KeyValuePair<string, DemoRoom> p in rooms) DeskSolids(p.Key, p.Value);
            if (rooms.TryGetValue("G16", out DemoRoom g16)) Gap(g16);
            if (w15 != null) Party(w15);
            if (rooms.TryGetValue("G19", out DemoRoom g19)) Kitchen(g19);
            Debug.Log($"[Act1Finish] rooms: {screens} screens, {sinks} sinks, {sheets} sheets, {fires} fires");
        }

        // ── The screens: flat TVs (round 219: flat screens, not CRTs) ──

        private static int Screens(string id, DemoRoom r)
        {
            int n = 0;
            foreach (InWorldScreen screen in r.Props.GetComponentsInChildren<InWorldScreen>(true))
            {
                List<Renderer> faces = screen.faces.Where(f => f != null && f.name.StartsWith("CrtFace_")).ToList();
                if (faces.Count == 0) continue;
                bool wall = faces.Count > 1;
                string thing = id == "G9" ? "monitor" : "flat_tv";
                Vector3 front = -screen.transform.forward;
                Bounds all = new Bounds(faces[0].transform.position, Vector3.zero);
                foreach (Renderer face in faces)
                {
                    Transform box = screen.transform.Find(face.name.Replace("CrtFace_", "Crt_"));
                    Renderer br = box != null ? box.GetComponent<Renderer>() : null;
                    if (br == null) continue;
                    br.enabled = false; // the greybox tube: its collider stays (a wall of screens is solid)
                    Vector3 foot = new Vector3(br.bounds.center.x, br.bounds.min.y, br.bounds.center.z);
                    Transform table = r.Props.transform.Find(screen.name + "_Table_Model");
                    if (table == null) table = r.Props.transform.Find(screen.name + "_Table/Intact/" + screen.name + "_Table_Model");
                    if (!wall && table != null) foot.y = Shown(table.gameObject).max.y;
                    GameObject tv = Act1Details.Stock(screen.gameObject, thing, face.name.Replace("CrtFace_", "Tv_") + "_Model", foot, Quaternion.LookRotation(front), 0f);
                    if (tv == null) continue;
                    if (wall)
                    {
                        Bounds tb = Shown(tv);
                        float across = Mathf.Abs(Vector3.Dot(tb.size, new Vector3(Mathf.Abs(front.z), 0f, Mathf.Abs(front.x))));
                        float k = Mathf.Min(0.53f / Mathf.Max(0.01f, across), 0.44f / Mathf.Max(0.01f, tb.size.y)); // one cell of the wall is 0.55 x 0.48 m
                        tv.transform.localScale *= k;
                        tb = Shown(tv);
                        tv.transform.position += new Vector3(foot.x - tb.center.x, foot.y - 0.02f - tb.min.y, foot.z - tb.center.z);
                    }
                    if (ScreenRect(tv, front, out Vector3 centre, out float w, out float h))
                    {
                        face.transform.SetPositionAndRotation(centre + front * 0.004f, Quaternion.LookRotation(-front));
                        Vector3 s = face.transform.parent.lossyScale;
                        face.transform.localScale = new Vector3(w * 0.95f / s.x, h * 0.9f / s.y, 1f);
                        // Off, it is dark glass (the greybox face was flat green). InWorldScreen puts its picture on it when it plays.
                        if (id != "G9") face.sharedMaterial = Act1Art.LitColour("tv_glass_off", new Color(0.012f, 0.013f, 0.016f), 0.88f);
                    }
                    all.Encapsulate(face.bounds);
                    n++;
                }
                if (wall) Rack(r, screen, faces, front, all);
                Act1Art.Changes.Add($"{id}\t{screen.name}\tthe greybox tubes -> {faces.Count} x {thing} (the final screens, round 399)");
            }
            return n;
        }

        /// <summary>The picture of a screen model: the largest flat part that looks to the front, its middle and size.</summary>
        private static bool ScreenRect(GameObject model, Vector3 front, out Vector3 centre, out float width, out float height)
        {
            centre = Vector3.zero; width = height = 0f;
            Vector3 across = Vector3.Cross(Vector3.up, front).normalized;
            var planes = new Dictionary<int, (float area, float x0, float x1, float y0, float y1, float d)>();
            foreach (Tri t in Triangles(model))
            {
                Vector3 nn = t.N;
                float area = nn.magnitude * 0.5f;
                if (area < 1e-7f || Vector3.Dot(nn.normalized, front) < 0.97f) continue;
                float d = Vector3.Dot((t.a + t.b + t.c) / 3f, front);
                int key = Mathf.RoundToInt(d / 0.012f);
                if (!planes.TryGetValue(key, out var p)) p = (0f, float.MaxValue, float.MinValue, float.MaxValue, float.MinValue, d);
                foreach (Vector3 v in new[] { t.a, t.b, t.c })
                {
                    float x = Vector3.Dot(v, across), y = v.y;
                    p.x0 = Mathf.Min(p.x0, x); p.x1 = Mathf.Max(p.x1, x); p.y0 = Mathf.Min(p.y0, y); p.y1 = Mathf.Max(p.y1, y);
                }
                p.area += area;
                p.d = Mathf.Max(p.d, d);
                planes[key] = p;
            }
            if (planes.Count == 0) return false;
            var best = planes.Values.OrderByDescending(p => p.area).First();
            width = (best.x1 - best.x0) * 0.96f;
            height = (best.y1 - best.y0) * 0.94f;
            centre = across * (best.x0 + best.x1) * 0.5f + front * best.d;
            centre.y = 0f;
            centre += Vector3.up * (best.y0 + best.y1) * 0.5f;
            return width > 0.1f && height > 0.08f;
        }

        /// <summary>The steel rack a wall of screens stands in: a board under each row, an upright at each end.</summary>
        private static void Rack(DemoRoom r, InWorldScreen screen, List<Renderer> faces, Vector3 front, Bounds all)
        {
            Material steel = Act1Art.LitColour("tv_rack", new Color(0.09f, 0.09f, 0.1f), 0.45f, 0.6f);
            Vector3 across = Vector3.Cross(Vector3.up, front).normalized;
            float half = faces.Max(f => Mathf.Abs(Vector3.Dot(f.transform.position - screen.transform.position, across))) + 0.31f;
            List<float> rows = faces.Select(f => Mathf.Round(screen.transform.Find(f.name.Replace("CrtFace_", "Crt_")).GetComponent<Renderer>().bounds.min.y * 100f) / 100f).Distinct().OrderBy(y => y).ToList();
            float depth = 0.34f, bottom = r.Root.transform.position.y, top = rows.Last() + 0.52f;
            void Bar(string name, Vector3 at, Vector3 size)
            {
                GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(screen.transform, true);
                b.transform.SetPositionAndRotation(at, Quaternion.LookRotation(front));
                b.transform.localScale = size;
                b.GetComponent<Renderer>().sharedMaterial = steel;
            }
            Vector3 c = screen.transform.position;
            foreach (float y in rows) Bar($"Rack_Board_{y:0.00}", new Vector3(c.x, y - 0.035f, c.z), new Vector3(half * 2f, 0.025f, depth));
            foreach (float s in new[] { -1f, 1f })
                Bar($"Rack_Post_{s:0}", new Vector3(c.x, (bottom + top) * 0.5f, c.z) + across * half * s, new Vector3(0.03f, top - bottom, depth));
        }

        // ── The sinks: the water falls from the end of the tap ────────

        private static int Sinks(string id, DemoRoom r)
        {
            int n = 0;
            List<Fixture> taps = r.Props.GetComponentsInChildren<Fixture>(true).Where(f => f.kind == Fixture.Kind.Faucet).ToList();
            if (taps.Count == 0) return 0;
            foreach (GameObject model in Models(r, "sink"))
            {
                if (!Spout(model, out Vector3 spout, out float bottom, out Vector3 outward)) continue;
                Fixture tap = taps.OrderBy(f => (f.transform.position - model.transform.position).sqrMagnitude).First();
                if ((tap.transform.position - Shown(model).center).magnitude > 2.2f) continue;
                tap.transform.SetPositionAndRotation(new Vector3(spout.x, bottom + 0.3f, spout.z), Quaternion.LookRotation(outward, Vector3.up));
                foreach (string part in new[] { "Basin", "Tap", "Spout", "Handle" })
                {
                    Renderer pr = tap.transform.Find(part) != null ? tap.transform.Find(part).GetComponent<Renderer>() : null;
                    if (pr != null) pr.enabled = false;
                }
                if (tap.point != null) tap.point.position = spout;
                Act1Art.StreamBetween(tap, spout, bottom);
                Act1Art.Changes.Add($"{id}\t{tap.name}\tthe water falls from the end of the tap of the sink model ({spout.x:0.00} {spout.y:0.00} {spout.z:0.00}) into its trough (round 399)".Replace(',', '.'));
                taps.Remove(tap);
                n++;
                if (taps.Count == 0) break;
            }
            return n;
        }

        /// <summary>The instances of a stock model in the room.</summary>
        private static List<GameObject> Models(DemoRoom r, string thing)
        {
            string path = $"{Act1Art.PropsFolder}/{thing}/PF_Shared_{thing}.prefab";
            var list = new List<GameObject>();
            foreach (Transform t in r.Props.GetComponentsInChildren<Transform>(true))
                if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == path) list.Add(t.gameObject);
            return list;
        }

        /// <summary>
        /// The end of the tap of a sink model: the tallest piece of its tap metal (pieces that touch are one), its end furthest out over
        /// the trough, the lowest point there. And the bottom of the trough under it.
        /// </summary>
        private static bool Spout(GameObject model, out Vector3 spout, out float bottom, out Vector3 outward)
        {
            spout = Vector3.zero; bottom = 0f; outward = model.transform.forward;
            List<Tri> metal = Triangles(model, "material_001");
            if (metal.Count == 0) { Debug.LogWarning("[Act1Finish] no tap metal on " + model.name); return false; }
            // The pieces: corners within 2 mm are one point.
            var id = new Dictionary<Vector3Int, int>();
            var parent = new List<int>();
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            int Of(Vector3 v)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v.x * 500f), Mathf.RoundToInt(v.y * 500f), Mathf.RoundToInt(v.z * 500f));
                if (!id.TryGetValue(k, out int i)) { i = parent.Count; parent.Add(i); id[k] = i; }
                return i;
            }
            foreach (Tri t in metal) { int a = Of(t.a), b = Of(t.b), c = Of(t.c); parent[Find(a)] = Find(b); parent[Find(b)] = Find(c); }
            var pieces = new Dictionary<int, List<Vector3>>();
            foreach (Tri t in metal)
                foreach (Vector3 v in new[] { t.a, t.b, t.c })
                {
                    int k = Find(Of(v));
                    if (!pieces.TryGetValue(k, out List<Vector3> l)) pieces[k] = l = new List<Vector3>();
                    l.Add(v);
                }
            List<Vector3> neck = pieces.Values.OrderByDescending(l => l.Max(v => v.y)).First();
            // Out: from the foot of the neck (its lowest points) to its furthest end, level. Not the model's own front.
            float low = neck.Min(v => v.y);
            Vector3 foot = Mean(neck.Where(v => v.y < low + 0.03f));
            Vector3 far = neck.OrderByDescending(v => new Vector2(v.x - foot.x, v.z - foot.z).sqrMagnitude).First();
            Vector3 o = new Vector3(far.x - foot.x, 0f, far.z - foot.z);
            if (o.magnitude < 0.04f) { Debug.LogWarning($"[Act1Finish] {model.name}: the tap has no arm ({o.magnitude:0.00} m)"); return false; }
            outward = o.normalized;
            Vector3 way = outward;
            float reach = neck.Max(v => Vector3.Dot(v, way));
            List<Vector3> end = neck.Where(v => Vector3.Dot(v, way) > reach - 0.03f).ToList();
            Vector3 m = Mean(end);
            spout = new Vector3(m.x, end.Min(v => v.y), m.z);
            List<Tri> inside = Triangles(model, "sink_inside");
            bottom = inside.Count > 0 ? inside.Min(t => Mathf.Min(t.a.y, Mathf.Min(t.b.y, t.c.y))) + 0.02f : spout.y - 0.35f;
            Debug.Log($"[Act1Finish] {model.name}: the tap ends at {spout:F2}, {o.magnitude:0.00} m from its foot, the trough at {bottom:0.00}");
            return spout.y > bottom + 0.05f;
        }

        private static Vector3 Mean(IEnumerable<Vector3> points)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Vector3 p in points) { sum += p; n++; }
            return n > 0 ? sum / n : sum;
        }

        /// <summary>W15: a real sink in the run of the counter, in the place of the prep table under the faucet.</summary>
        private static int BreakRoomSink(DemoRoom r)
        {
            Fixture tap = r.Props.GetComponentsInChildren<Fixture>(true).FirstOrDefault(f => f.kind == Fixture.Kind.Faucet);
            if (tap == null) return 0;
            GameObject bench = Models(r, "prep_table").Where(m => Shown(m).min.y < r.Root.transform.position.y + 0.2f).OrderBy(m => Mathf.Abs(Shown(m).center.x - tap.transform.position.x)).FirstOrDefault();
            if (bench == null) { Debug.LogWarning("[Act1Finish] W15: no bench under the faucet"); return 0; }
            Bounds b = Shown(bench);
            GameObject sink = Act1Details.Stock(r.Props, "sink", "Sink_Unit", new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.Euler(0f, 180f, 0f), 0f);
            if (sink == null) return 0;
            Bounds s = Shown(sink);
            sink.transform.position += new Vector3(0f, 0f, b.max.z - s.max.z); // its back on the wall, as the bench
            Object.DestroyImmediate(bench);
            return Sinks("W15", r);
        }

        // ── The sheets and the curtain: they hang and move ────────────

        private static int Sheets(string id, DemoRoom r)
        {
            int n = 0;
            foreach (Transform t in r.Props.transform.Cast<Transform>().Where(x => x.name.StartsWith("Sheeting")).ToList())
            {
                Renderer old = t.GetComponent<Renderer>();
                if (old == null) continue;
                Bounds b = old.bounds;
                bool alongX = b.size.x >= b.size.z;
                string name = t.name;
                Material film = old.sharedMaterial;
                Object.DestroyImmediate(t.gameObject); // first: Hang makes a child of the same name
                Hang(r, name, new Vector3(b.center.x, b.max.y, b.center.z), alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f), Mathf.Max(b.size.x, b.size.z), b.size.y - 0.04f, film, split: true, 13, 17);
                n++;
            }
            if (n > 0) Act1Art.Changes.Add($"{id}\tSheeting ({n})\tsolid boxes -> hanging sheets that she walks through (HangingSheet, round 399)");
            return n;
        }

        private static HangingSheet Hang(DemoRoom r, string name, Vector3 top, Quaternion turn, float width, float height, Material material, bool split, int cols, int rows) =>
            Hang(r.Props, name, top, turn, width, height, material, split, cols, rows, rail: true);

        /// <param name="rail">false: the cloth hangs from a rail of the room (the W3 rail of round 593), and no rail of its own is made.</param>
        internal static HangingSheet Hang(GameObject props, string name, Vector3 top, Quaternion turn, float width, float height, Material material, bool split, int cols, int rows, bool rail)
        {
            GameObject go = MenuLoopSetup.EnsureChild(props, name);
            go.transform.SetPositionAndRotation(top, turn);
            MenuLoopSetup.EnsureComponent<MeshFilter>(go);
            MeshRenderer mr = MenuLoopSetup.EnsureComponent<MeshRenderer>(go);
            mr.sharedMaterial = material;
            HangingSheet sheet = MenuLoopSetup.EnsureComponent<HangingSheet>(go);
            sheet.width = width;
            sheet.height = height;
            sheet.columns = cols;
            sheet.rows = rows;
            sheet.split = split;
            go.isStatic = false;
            if (rail)
            {
                // The rail it hangs from.
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bar.name = name + "_Rail";
                Object.DestroyImmediate(bar.GetComponent<Collider>());
                bar.transform.SetParent(props.transform, true);
                bar.transform.SetPositionAndRotation(top + Vector3.up * 0.02f, turn * Quaternion.Euler(0f, 0f, 90f));
                bar.transform.localScale = new Vector3(0.03f, width * 0.5f + 0.04f, 0.03f);
                bar.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("rail_steel", new Color(0.62f, 0.64f, 0.66f), 0.6f, 0.8f);
            }
            sheet.Build(); // the picture of the room in the editor (the stills, the frame rule); it builds again at Awake
            EditorUtility.SetDirty(sheet);
            return sheet;
        }

        /// <summary>The cloth of the W4 shower curtain (round 399), shared with the W3 curtain (round 593).</summary>
        internal static Material CurtainCloth()
        {
            Material cloth = Act1Art.LitColour("curtain_cloth", new Color(0.78f, 0.83f, 0.86f), 0.12f);
            cloth.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            EditorUtility.SetDirty(cloth);
            return cloth;
        }

        public const string W3CurtainName = "Curtain_W3";

        /// <summary>
        /// Round 593 (Bruno: "Use your picks"; shapes_list row 10): the W4 curtain cloth hangs on the W3 rail. The rail (2.4 m along z, 2.2 m
        /// up, by the head of the bed) keeps its box; the cloth is drawn back to its north end, 1 m wide and gathered, so the bed and the
        /// patient stay in view. PROPOSED: drawn back, not drawn across. Returns 1 when it hangs.
        /// </summary>
        public static int W3Curtain(GameObject props)
        {
            Transform rail = props != null ? props.transform.Find("Curtain_Rail") : null;
            Renderer box = rail != null ? rail.GetComponent<Renderer>() : null;
            if (box == null) return 0;
            Bounds b = box.bounds;
            bool alongZ = b.size.z >= b.size.x;
            float length = Mathf.Max(b.size.x, b.size.z), width = 1.0f;
            Room room = props.GetComponentInParent<Room>(true);
            float floor = room != null ? room.BaseY : props.transform.position.y;
            // The north (or east) end of the rail, where the cloth is drawn back.
            Vector3 end = alongZ ? new Vector3(b.center.x, b.min.y, b.max.z - width * 0.5f - 0.04f) : new Vector3(b.max.x - width * 0.5f - 0.04f, b.min.y, b.center.z);
            HangingSheet s = Hang(props, W3CurtainName, end, alongZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity, width, b.min.y - floor - 0.22f, CurtainCloth(), split: false, 11, 15, rail: false);
            s.gather = 1.5f;
            EditorUtility.SetDirty(s);
            Act1Art.Changes.Add($"W3\tCurtain_Rail\tthe W4 cloth hangs on it, drawn back to its end, {width:0.0} m of {length:0.0} m (round 593)");
            return 1;
        }

        private static int ShowerCurtain(DemoRoom r)
        {
            Transform flat = r.Props.transform.Find("Curtain_Drawn");
            if (flat == null) return 0;
            Vector3 c = flat.position;
            Object.DestroyImmediate(flat.gameObject);
            // The stall walls are 2 m high: the rail at their top, the hem 0.2 m over the floor (the flat box hung from 1.15 m to 2.95 m).
            float floor = r.Root.transform.position.y;
            Material cloth = CurtainCloth();
            HangingSheet s = Hang(r, "Curtain_Drawn", new Vector3(c.x, floor + 2f, c.z), Quaternion.identity, 1.4f, 1.78f, cloth, split: false, 15, 15);
            s.gather = 1.3f;
            Act1Art.Changes.Add("W4\tCurtain_Drawn\ta flat box at the ceiling -> a cloth on a rail at 2 m (round 399)");
            return 1;
        }

        /// <summary>The running shower of W4 (round 290) becomes a shower she turns on and off: its loop was heard in the whole level.</summary>
        private static void Shower(DemoRoom r)
        {
            Transform t = r.Props.transform.Find("Shower_1_Model") ?? r.Props.transform.Find("Shower_1");
            if (t == null) return;
            GlorifiedBody.Audio.AmbientLoop loop = t.GetComponent<GlorifiedBody.Audio.AmbientLoop>();
            if (loop != null) Object.DestroyImmediate(loop);
            Bounds b = Shown(t.gameObject);
            // The head: the part of the top 0.35 m furthest from the wall the shower hangs on.
            Vector3 wall = new Vector3(r.Root.transform.position.x + r.Spec.X1, 0f, b.center.z);
            List<Vector3> top = Triangles(t.gameObject).SelectMany(x => new[] { x.a, x.b, x.c }).Where(v => v.y > b.max.y - 0.35f).ToList();
            if (top.Count == 0) return;
            Vector3 far = top.OrderByDescending(v => Mathf.Abs(v.x - wall.x)).First();
            List<Vector3> head = top.Where(v => Mathf.Abs(v.x - far.x) < 0.22f).ToList();
            Vector3 at = Mean(head);
            at.y = head.Min(v => v.y);
            float floor = r.Root.transform.position.y;
            GameObject holder = MenuLoopSetup.EnsureChild(r.Props, "Shower_Tap");
            holder.transform.position = new Vector3(at.x, floor + 1.1f, at.z);
            GameObject water = MenuLoopSetup.EnsureChild(holder, "Water");
            water.transform.position = at;
            ParticleSystem p = MenuLoopSetup.EnsureComponent<ParticleSystem>(water);
            ParticleSystem.MainModule m = p.main;
            m.loop = true; m.playOnAwake = true; m.startSpeed = 2.4f; m.gravityModifier = 1f; m.maxParticles = 260; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = Mathf.Max(0.3f, (Mathf.Sqrt(2.4f * 2.4f + 2f * 9.81f * (at.y - floor)) - 2.4f) / 9.81f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.012f);
            m.startColor = new Color(0.85f, 0.92f, 1f, 0.4f);
            ParticleSystem.EmissionModule e = p.emission;
            e.rateOverTime = 380f;
            ParticleSystem.ShapeModule s = p.shape;
            s.shapeType = ParticleSystemShapeType.Cone; s.angle = 9f; s.radius = 0.08f; s.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystemRenderer pr = p.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.03f; pr.lengthScale = 2f;
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FxAssets.Folder + "/M_Fx_streak.mat");
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            water.SetActive(false);
            Fixture f = MenuLoopSetup.EnsureComponent<Fixture>(holder);
            f.kind = Fixture.Kind.Faucet;
            f.thing = "the shower";
            f.shown = water;
            f.point = holder.transform;
            f.range = 1.6f;
            EditorUtility.SetDirty(f);
            Act1Art.Changes.Add("W4\tShower_Tap\tthe shower that ran for ever -> a shower she turns on and off (round 399)");
        }

        // ── The fire ──────────────────────────────────────────────────

        private static int Fires(string id, DemoRoom r)
        {
            int n = 0;
            foreach (string name in new[] { "Drape_Flames", "Box_Flames" })
            {
                Transform f = r.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
                if (f == null) continue;
                var boxes = f.Cast<Transform>().Where(t => t.name.StartsWith("Flame_") && t.GetComponent<Renderer>() != null).ToList();
                if (boxes.Count == 0) continue;
                Bounds b = boxes[0].GetComponent<Renderer>().bounds;
                foreach (Transform t in boxes) b.Encapsulate(t.GetComponent<Renderer>().bounds);
                // The greybox tongues stay as empty objects (a script may hold them); they draw nothing.
                foreach (Transform t in boxes) t.GetComponent<Renderer>().enabled = false;
                GameObject go = MenuLoopSetup.EnsureChild(f.gameObject, "Fire");
                go.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                FireFx fx = MenuLoopSetup.EnsureComponent<FireFx>(go);
                fx.size = new Vector3(Mathf.Max(0.5f, b.size.x), b.size.y * 0.55f, Mathf.Max(0.3f, b.size.z));
                fx.flameHeight = Mathf.Clamp(b.size.y * 0.8f, 0.7f, 1.5f);
                fx.rate = 26f + 14f * b.size.x;
                fx.light = f.GetComponentInChildren<Light>(true) == null;
                EditorUtility.SetDirty(fx);
                if (name == "Drape_Flames") f.gameObject.SetActive(false); // FireAlarm shows it
                Act1Art.Changes.Add($"{id}\t{name}\t{boxes.Count} flat boxes -> FireFx (round 399)");
                n++;
            }
            return n;
        }

        // ── The cubicle desk: solid where it is, open in its corner ───

        private static void DeskSolids(string id, DemoRoom r)
        {
            foreach (GameObject model in Models(r, "office_desk"))
            {
                Transform intact = model.transform.parent;
                Transform body = intact != null ? intact.Find("Body") : null;
                BoxCollider box = body != null ? body.GetComponent<BoxCollider>() : null;
                if (box == null) continue;
                box.enabled = false;
                int parts = 0;
                foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    MeshCollider mc = MenuLoopSetup.EnsureComponent<MeshCollider>(f.gameObject);
                    mc.sharedMesh = f.sharedMesh;
                    mc.convex = false;
                    mc.enabled = true;
                    parts++;
                }
                Act1Art.Changes.Add($"{id}\t{model.name}\tthe solid box of the whole cubicle -> the desk's own shape ({parts} meshes): she can stand in its corner (round 399)");
            }
        }

        // ── G16: the gap shows, the crates are crates ─────────────────

        private static void Gap(DemoRoom r)
        {
            RoomSpec s = r.Spec;
            float x0 = DemoV2.GapX0, x1 = DemoV2.GapX1, cz = (s.Z0 + s.Z1) * 0.5f, depth = s.Z1 - s.Z0;
            // The floor face of the art lay over the gap: the shaft did not show, and she fell through a floor she could see. Two faces now.
            Transform face = r.Room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Face_Floor");
            if (face != null)
            {
                Material m = face.GetComponent<Renderer>().sharedMaterial;
                Transform parent = face.parent;
                Vector3 p = face.position;
                RoomFace old = face.GetComponent<RoomFace>();
                foreach ((string n, float a, float b) in new[] { ("Face_Floor", s.X0 + DemoRoom.Wall * 0.5f, x0), ("Face_Floor_E", x1, s.X1 - DemoRoom.Wall * 0.5f) })
                {
                    GameObject part = n == "Face_Floor" ? face.gameObject : Object.Instantiate(face.gameObject, parent);
                    part.name = n;
                    part.transform.position = new Vector3((a + b) * 0.5f, p.y, p.z);
                    Vector3 k = face.localScale;
                    part.transform.localScale = new Vector3(Scale(old, k.x, s.X1 - s.X0 - DemoRoom.Wall, b - a), k.y, k.z);
                    RoomFace rf = part.GetComponent<RoomFace>();
                    if (rf != null) Act1Finish.Resize(rf, b - a, depth - DemoRoom.Wall);
                }
            }
            // The shaft: concrete sides, a dark bottom with a grid of pipes, a hazard edge on both lips.
            Material side = Act1Art.Surface("panel_concrete", "G16", new Color(0.32f, 0.32f, 0.34f), null, "shaft");
            foreach (string n in new[] { "Pit_Base", "Pit_Side_W", "Pit_Side_E" })
            {
                Transform t = r.Room.transform.Find(n);
                if (t != null && t.GetComponent<Renderer>() != null) t.GetComponent<Renderer>().sharedMaterial = n == "Pit_Base" ? Act1Art.LitColour("shaft_bottom", new Color(0.05f, 0.05f, 0.055f), 0.2f) : side;
            }
            foreach (Transform t in r.Room.transform.Cast<Transform>().Where(t => t.name.StartsWith("Pit_End_"))) t.GetComponent<Renderer>().sharedMaterial = side;
            Material hazard = Act1Art.LitColour("hazard_yellow", new Color(0.85f, 0.65f, 0.08f), 0.35f), black = Act1Art.LitColour("hazard_black", new Color(0.04f, 0.04f, 0.04f), 0.35f);
            foreach ((string tag, float x) in new[] { ("W", x0 - 0.09f), ("E", x1 + 0.09f) })
                for (int i = 0; i < 16; i++)
                {
                    float z = s.Z0 + DemoRoom.Wall * 0.5f + (i + 0.5f) * (depth - DemoRoom.Wall) / 16f;
                    Box(r.Room, $"Gap_Edge_{tag}_{i}", new Vector3(x, 0.006f, z), new Vector3(0.18f, 0.006f, (depth - DemoRoom.Wall) / 16f), i % 2 == 0 ? hazard : black);
                }
            // Riser pipes that pass down the shaft along the north end (they name the room).
            Material pipe = Act1Art.LitColour("riser_pipe", new Color(0.5f, 0.52f, 0.55f), 0.55f, 0.7f);
            foreach ((float dx, float w) in new[] { (0.22f, 0.16f), (0.55f, 0.24f), (0.92f, 0.14f) })
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = "Riser_Pipe_" + dx.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(r.Room.transform, true);
                c.transform.position = new Vector3(x0 + dx, s.Height * 0.5f - DemoV2.CrateEdge * 0.5f, s.Z1 - DemoRoom.Wall * 0.5f - w * 0.55f);
                c.transform.localScale = new Vector3(w, (s.Height + DemoV2.CrateEdge) * 0.5f, w);
                c.GetComponent<Renderer>().sharedMaterial = pipe;
            }
            // The crates: the stock plastic crate, stacked to the 1.1 m cube that fills the gap.
            foreach (string n in new[] { "Riser_Crate_A", "Riser_Crate_B" })
            {
                Transform crate = r.Props.transform.Find(n);
                if (crate == null) continue;
                crate.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("shipping_crate", new Color(0.42f, 0.31f, 0.2f), 0.18f);
                Slats(crate, DemoV2.CrateEdge);
            }
            // The zones of its cameras reach down into the shaft (the fall of 0.35 m before PitReturn lifts her).
            foreach (CameraZone z in r.Root.GetComponentsInChildren<CameraZone>(true))
            {
                BoxCollider b = z.GetComponent<BoxCollider>();
                if (b == null) continue;
                b.center += Vector3.down * 0.75f;
                b.size += Vector3.up * 1.5f;
            }
            Act1Art.Changes.Add("G16\tGap\tthe gap shows: two floor faces, concrete shaft, hazard lips, riser pipes, wooden crates; the camera zones reach into the shaft (round 399)");
        }

        private static float Scale(RoomFace face, float scale, float oldLength, float newLength) => face != null ? scale : scale * newLength / oldLength;

        /// <summary>A face that builds its own mesh takes a new size; one that does not keeps its scale.</summary>
        internal static void Resize(RoomFace f, float width, float height)
        {
            var so = new SerializedObject(f);
            SerializedProperty w = so.FindProperty("width"), h = so.FindProperty("height"), size = so.FindProperty("size");
            if (w != null && h != null) { w.floatValue = width; h.floatValue = height; }
            else if (size != null && size.propertyType == SerializedPropertyType.Vector2) size.vector2Value = new Vector2(width, height);
            so.ApplyModifiedPropertiesWithoutUndo();
            System.Reflection.MethodInfo build = typeof(RoomFace).GetMethod("Build", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
            build?.Invoke(f, null);
        }

        private static void Slats(Transform crate, float edge)
        {
            Material frame = Act1Art.LitColour("crate_frame", new Color(0.5f, 0.38f, 0.25f), 0.2f);
            Vector3 s = crate.lossyScale;
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                Quaternion q = Quaternion.LookRotation(side);
                foreach ((Vector3 at, Vector3 size) in new[]
                {
                    (new Vector3(0f, edge * 0.45f, 0f), new Vector3(edge, 0.1f, 0.03f)), (new Vector3(0f, -edge * 0.45f, 0f), new Vector3(edge, 0.1f, 0.03f)),
                    (new Vector3(edge * 0.45f, 0f, 0f), new Vector3(0.1f, edge, 0.03f)), (new Vector3(-edge * 0.45f, 0f, 0f), new Vector3(0.1f, edge, 0.03f)), (Vector3.zero, new Vector3(0.1f, edge, 0.028f)),
                })
                {
                    GameObject g = Box(crate.parent.gameObject, "Slat", crate.position + q * (at + Vector3.forward * (edge * 0.5f - 0.005f)), size, frame);
                    g.transform.rotation = q;
                    g.transform.SetParent(crate, true);
                }
            }
        }

        private static GameObject Box(GameObject parent, string name, Vector3 at, Vector3 size, Material m)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent.transform, true);
            b.transform.position = at;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m;
            return b;
        }

        // ── W15: Gene's party (round 399) ─────────────────────────────

        private static void Party(DemoRoom r)
        {
            Transform cake = r.Props.transform.Find("Cake");
            GameObject table = Models(r, "staff_table").Concat(Models(r, "cafeteria_table")).Concat(Models(r, "plain_desk")).OrderBy(m => cake != null ? (Shown(m).center - cake.position).sqrMagnitude : 0f).FirstOrDefault();
            float top = table != null ? Shown(table).max.y : r.Root.transform.position.y + 0.75f;
            if (cake != null)
            {
                GameObject m = Act1Details.Stock(r.Props, "birthday_cake", "Cake_Model", new Vector3(cake.position.x, top, cake.position.z), Quaternion.identity, 0f);
                if (m != null) cake.GetComponent<Renderer>().enabled = false;
                Vector3 c = cake.position;
                Act1Details.Stock(r.Props, "champagne_bottle", "Party_Bottle", new Vector3(c.x + 0.42f, top, c.z + 0.12f), Quaternion.identity, 0f);
                foreach ((float dx, float dz) in new[] { (0.3f, -0.15f), (0.5f, -0.1f), (-0.32f, 0.14f) })
                    Act1Details.Stock(r.Props, "champagne_glass", "Party_Glass", new Vector3(c.x + dx, top, c.z + dz), Quaternion.identity, 0f);
            }
            GameObject bench = Models(r, "prep_table").OrderBy(m => Mathf.Abs(Shown(m).center.x - (r.Root.transform.position.x + 28.8f))).FirstOrDefault();
            if (bench != null)
            {
                Bounds b = Shown(bench);
                Act1Details.Stock(r.Props, "roast", "Party_Turkey", new Vector3(b.center.x, b.max.y, b.center.z), Quaternion.Euler(0f, 15f, 0f), 0f);
            }
            Act1Art.Changes.Add("W15\tGene's party\tthe tree, the lights, the banner, the leftovers, the email from G10; the cake, the bottle, the glasses, the turkey (round 399)");
        }

        // ── G19: the kitchen ──────────────────────────────────────────

        private static void Kitchen(DemoRoom r)
        {
            // The walk-in freezers (the greybox boxes were plain painted boxes).
            foreach (string n in new[] { "Walk_In_1", "Walk_In_2" })
            {
                Transform box = r.Props.transform.Find(n);
                Renderer br = box != null ? box.GetComponentInChildren<Renderer>() : null;
                if (br == null) continue;
                Bounds b = br.bounds;
                GameObject m = Act1Details.Stock(r.Props, "walk_in_freezer", n + "_Model", new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.Euler(0f, -90f, 0f), 0f);
                if (m != null) foreach (Renderer x in box.GetComponentsInChildren<Renderer>()) x.enabled = x.transform.IsChildOf(m.transform);
            }
            Transform sign = r.Props.transform.Find("Sign_Walk_In_1");
            if (sign != null) sign.position += Vector3.up * 0.28f;
            // The range island with its hood, the pass with heat lamps, plates and trays, a wash-up sink, a steel island, the pots.
            GameObject range = Models(r, "range").FirstOrDefault();
            if (range != null)
            {
                Bounds b = Shown(range);
                Act1Details.Stock(r.Props, "range_hood", "Range_Hood", new Vector3(b.center.x, r.Root.transform.position.y + 1.95f, b.center.z), range.transform.rotation, 0f);
                // The rack of pots hangs on the west wall, south of the range.
                Act1Details.Stock(r.Props, "pot_set", "Pot_Rack", new Vector3(r.Root.transform.position.x + 38.32f, r.Root.transform.position.y + 1.45f, b.min.z - 0.9f), Quaternion.Euler(0f, 90f, 0f), 0f);
            }
            GameObject pass = Models(r, "prep_table").FirstOrDefault();
            if (pass != null)
            {
                Bounds b = Shown(pass);
                for (int i = 0; i < 3; i++)
                    Act1Details.Stock(r.Props, "heat_lamp", $"Heat_Lamp_{i}", new Vector3(Mathf.Lerp(b.min.x, b.max.x, (i + 0.5f) / 3f), b.max.y + 0.55f, b.center.z), Quaternion.identity, 0f);
                // The lamps hang from a rail on two rods.
                Material rail = Act1Art.LitColour("rail_steel", new Color(0.62f, 0.64f, 0.66f), 0.6f, 0.8f);
                float railY = b.max.y + 1.16f, roof = r.Root.transform.position.y + r.Spec.Height;
                Box(r.Props, "Lamp_Rail", new Vector3(b.center.x, railY, b.center.z), new Vector3(b.size.x * 0.9f, 0.03f, 0.03f), rail);
                foreach (float k in new[] { 0.12f, 0.88f })
                    Box(r.Props, "Lamp_Rail_Rod", new Vector3(Mathf.Lerp(b.min.x, b.max.x, k), (railY + roof) * 0.5f, b.center.z), new Vector3(0.018f, roof - railY, 0.018f), rail);
                string tray = "buffet/PF_Shared_chafing_dish", plates = "buffet/PF_Shared_plate_stack";
                Prefab(r, tray, "Pass_Tray_A", new Vector3(b.min.x + 0.45f, b.max.y, b.center.z), 0f);
                Prefab(r, tray, "Pass_Tray_B", new Vector3(b.center.x, b.max.y, b.center.z), 0f);
                Prefab(r, plates, "Pass_Plates", new Vector3(b.max.x - 0.35f, b.max.y, b.center.z), 20f);
            }
            float f0 = r.Root.transform.position.y;
            Vector3 root = r.Root.transform.position;
            Act1Details.Stock(r.Props, "prep_table", "Prep_Island", new Vector3(root.x + 40.9f, f0, root.z - 8.9f), Quaternion.identity, 0f);
            Act1Details.Stock(r.Props, "sink", "Sink_Unit", new Vector3(root.x + 38.62f, f0, root.z - 3.4f), Quaternion.Euler(0f, 90f, 0f), 0f);
            Act1Details.Stock(r.Props, "fire_extinguisher", "Kitchen_Extinguisher", new Vector3(root.x + 43.8f, f0, root.z - 3.4f), Quaternion.Euler(0f, -90f, 0f), 0f);
            Act1Details.Stock(r.Props, "wet_floor_sign", "Wet_Floor", new Vector3(root.x + 39.9f, f0, root.z - 4.4f), Quaternion.Euler(0f, 30f, 0f), 0f);
            Prefab(r, "cleaning_set/PF_Shared_mop", "Mop", new Vector3(root.x + 39.2f, f0, root.z - 11.7f), 90f); // clear of the lever of the service exit
            // The key board of the office.
            Transform board = r.Props.transform.Find("Key_Board");
            if (board != null && board.GetComponent<Renderer>() != null)
            {
                Bounds b = board.GetComponent<Renderer>().bounds;
                GameObject m = Act1Details.Stock(r.Props, "key_board", "Key_Board_Model", new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.identity, 0f);
                if (m != null)
                {
                    Bounds mb = Shown(m);
                    m.transform.position += new Vector3(0f, b.center.y - mb.center.y, b.min.z - mb.min.z);
                    board.GetComponent<Renderer>().enabled = false;
                }
            }
            Act1Art.Changes.Add("G19\tKitchen\tthe walk-in freezers, the hood, pots, heat lamps, trays, plates, sink, steel island, extinguisher, mop, key board (round 399)");
        }

        private static GameObject Prefab(DemoRoom r, string file, string name, Vector3 foot, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/{file}.prefab");
            if (prefab == null) { Debug.LogWarning("[Act1Finish] no prefab " + file); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            g.name = name;
            g.transform.SetParent(r.Props.transform, false);
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Bounds b = Shown(g);
            g.transform.position += new Vector3(foot.x - b.center.x, foot.y - b.min.y, foot.z - b.center.z);
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            return g;
        }

        /// <summary>The sheets of the saved scenes take their mesh again (a change of HangingSheet with no level build). Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Finish.RebuildSheets</summary>
        public static void RebuildSheets()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                int n = 0;
                foreach (HangingSheet h in Object.FindObjectsByType<HangingSheet>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { h.Build(); EditorUtility.SetDirty(h); n++; }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Act1Finish] {path}: {n} sheets built again");
            }
        }

        // ── The whole level, at its place ─────────────────────────────

        public static void World(Dictionary<string, DemoRoom> all)
        {
            int moved = 0, alarms = 0, heads = 0, off = 0, loads = 0;
            foreach (KeyValuePair<string, DemoRoom> p in all)
            {
                moved += Movable(p.Key, p.Value);
                alarms += Levers(p.Value);
                heads += Water(p.Key, p.Value);
                foreach (FixedCamera c in p.Value.Root.GetComponentsInChildren<FixedCamera>(true))
                    if (p.Key == "G5" && (c.cameraName.EndsWith("low_north") || c.cameraName.EndsWith("low_south"))) { c.notInCombat = true; EditorUtility.SetDirty(c); off++; }
                foreach (Transform t in p.Value.Props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Copy_") && t.GetComponent<LockOnTargetable>() != null))
                {
                    HandTruckLoad load = MenuLoopSetup.EnsureComponent<HandTruckLoad>(t.gameObject);
                    load.Radius = t.name == "Copy_Veiled_Christ" ? 0.45f : 0.36f;
                    EditorUtility.SetDirty(load);
                    loads++;
                }
            }
            if (all.TryGetValue("U0", out DemoRoom u0)) Truck(u0.Props, u0.Root.GetComponent<Room>()); // round 598: in U0, in front of the steel door
            if (all.TryGetValue("HT", out DemoRoom ht)) TubeDeck(ht);
            Physics.SyncTransforms();
            Debug.Log($"[Act1Finish] world: {moved} chairs and tables to move, {alarms} alarm models on door levers, {heads} sprinkler heads, {off} cameras off in combat, {loads} loads for the hand truck");
        }

        private static readonly string[] MovableTypes = { "Chair", "Dining_Chair", "Empty_Chair", "Small_Chair", "Stool", "Dining_Table", "Small_Table" };

        /// <summary>
        /// The chairs of every room and the dining tables are props she can move (round 399, Bruno: "tables and chairs here should be
        /// interactle objects"): one root with the model under it, one box, mk_orzabal lifts, carries and throws it, the save keeps its place.
        /// A table with other things on it (a computer, a log) stays fixed, but for the Dining Hall.
        /// </summary>
        private static int Movable(string id, DemoRoom r)
        {
            int n = 0;
            foreach (Transform t in r.Props.transform.Cast<Transform>().ToList())
            {
                if (t.name.EndsWith("_Model") || t.GetComponent<LockOnTargetable>() != null) continue;
                bool chair = MovableTypes.Any(m => t.name == m || t.name.StartsWith(m + "_"));
                bool table = id == "G18" && t.name.StartsWith("Dining_Table");
                if (!chair && !table) continue;
                Transform model = t.Find("Intact/" + t.name + "_Model");
                if (model == null) model = r.Props.transform.Find(t.name + "_Model");
                if (model == null) continue;
                Bounds b = Shown(model.gameObject);
                if (b.size.y < 0.2f || b.size.x > 2.4f || b.size.z > 2.4f) continue;
                string name = t.name;
                Examinable look = t.GetComponent<Examinable>();
                string thing = look != null ? look.thing : "the " + (table ? "table" : "chair"), words = look != null ? look.comment : "";
                model.SetParent(r.Props.transform, true);
                var root = new GameObject(name + " (prop)");
                root.transform.SetParent(r.Props.transform, false);
                root.transform.position = b.center;
                model.SetParent(root.transform, true);
                Object.DestroyImmediate(t.gameObject);
                root.name = name;
                Dynamic(root, b.size, table ? 22f : 6f);
                if (look != null || words.Length > 0)
                {
                    Examinable e = MenuLoopSetup.EnsureComponent<Examinable>(root);
                    e.thing = thing;
                    e.comment = words;
                    e.range = Mathf.Max(b.size.x, b.size.z) * 0.5f + 1f;
                    EditorUtility.SetDirty(e);
                }
                n++;
            }
            if (n > 0) Act1Art.Changes.Add($"{id}\tchairs and tables\t{n} are props mk_orzabal moves (round 399)");
            return n;
        }

        /// <summary>A thing that moves: the box, the body, the lock point in its middle, the save, out of the NavMesh bake.</summary>
        internal static void Dynamic(GameObject root, Vector3 size, float mass)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            root.layer = LayerMask.NameToLayer("Default");
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(Mathf.Max(0.1f, size.x * 0.94f), size.y, Mathf.Max(0.1f, size.z * 0.94f));
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            LockOnTargetable target = root.AddComponent<LockOnTargetable>();
            var so = new SerializedObject(target);
            so.FindProperty("fallbackHeight").floatValue = 0f;
            so.FindProperty("isProp").boolValue = true;
            so.FindProperty("heavy").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<MovableProp>();
            PropAssets.OutOfTheBake(root, Vector3.zero, box.size);
        }

        /// <summary>The levers of the fire doors: the final alarm model P40a in the place of the plate and the red stick (round 399).</summary>
        private static int Levers(DemoRoom r)
        {
            int n = 0;
            foreach (DoorLever lever in r.Root.GetComponentsInChildren<DoorLever>(true))
                if (Alarm(lever)) n++;
            return n;
        }

        /// <summary>One lever: the alarm model P40a in the place of the plate and the red stick. False when it has one, or no prefab.</summary>
        public static bool Alarm(DoorLever lever)
        {
            if (lever.transform.Find("Alarm_Model") != null) return false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Act1Art.PropsFolder}/fire_alarm/PF_Shared_fire_alarm.prefab");
            if (prefab == null) return false;
            var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            m.name = "Alarm_Model";
            m.transform.SetParent(lever.transform, false);
            m.transform.localScale = Vector3.one * 1.9f; // 0.19 x 0.27 m: it reads from a fixed camera (PROPOSED; the model is 0.10 x 0.14 m)
            m.transform.rotation = lever.transform.rotation;
            Bounds b = Shown(m);
            Vector3 front = lever.transform.forward;
            float back = Vector3.Dot(b.center, front) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z))));
            m.transform.position += lever.transform.position - b.center + front * (Vector3.Dot(b.center, front) - back + 0.002f);
            foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (string part in new[] { "Plate", "Handle/Stick", "Handle/Knob" })
            {
                Renderer pr = lever.transform.Find(part) != null ? lever.transform.Find(part).GetComponent<Renderer>() : null;
                if (pr != null) pr.enabled = false;
            }
            return true;
        }

        /// <summary>The rooms with no sprinklers: the Hold's hall and tube, the cold room, the halon rooms, the building site, outside, the brain, the stair.</summary>
        private static readonly HashSet<string> Dry = new HashSet<string> { "H1", "HT", "W16", "G17", "G17b", "G9b", "U1", "G14", "X1", "R1", "R2", "R3", "B1", "B2", "S1", "G16", "U0" };

        private static int Water(string id, DemoRoom r)
        {
            if (Dry.Contains(id)) return 0;
            Room room = r.Root.GetComponent<Room>();
            if (room == null) return 0;
            float w = room.rect.z - room.rect.x, d = room.rect.w - room.rect.y;
            int nx = Mathf.Clamp(Mathf.RoundToInt(w / 3.4f), 1, 7), nz = Mathf.Clamp(Mathf.RoundToInt(d / 3.4f), 1, 4);
            GameObject holder = MenuLoopSetup.EnsureChild(r.Props, "[Sprinklers]");
            holder.transform.position = room.Centre;
            var heads = new List<Transform>();
            Material chrome = Act1Art.LitColour("sprinkler_chrome", new Color(0.75f, 0.76f, 0.78f), 0.75f, 0.9f);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector3 at = r.Root.transform.position + new Vector3(room.rect.x + (i + 0.5f) * w / nx, room.height - 0.03f, room.rect.y + (j + 0.5f) * d / nz);
                    GameObject head = MenuLoopSetup.EnsureChild(holder, $"Head_{i}_{j}");
                    head.transform.position = at;
                    foreach ((string part, float y, float wide, float tall) in new[] { ("Rose", 0.02f, 0.1f, 0.006f), ("Stem", -0.02f, 0.03f, 0.03f), ("Deflector", -0.06f, 0.07f, 0.004f) })
                    {
                        GameObject c = MenuLoopSetup.EnsureChildPrimitive(head, part, PrimitiveType.Cylinder, new Vector3(0f, y, 0f), new Vector3(wide, tall, wide));
                        Object.DestroyImmediate(c.GetComponent<Collider>());
                        Renderer cr = c.GetComponent<Renderer>();
                        cr.sharedMaterial = chrome;
                        cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    heads.Add(head.transform);
                }
            Sprinklers s = MenuLoopSetup.EnsureComponent<Sprinklers>(holder);
            s.heads = heads.ToArray();
            s.fall = room.height - 0.1f;
            FireAlarm alarm = r.Root.GetComponentInChildren<FireAlarm>(true);
            s.strobes = alarm != null && alarm.lamps != null ? new GameObject[0] : new GameObject[0];
            EditorUtility.SetDirty(s);
            return heads.Count;
        }

        /// <summary>The tube shows no floor (CANON, round 402): the slab draws no more, it stays as her unseen floor and as the flag of EXTEND (HoldTests).</summary>
        private static void TubeDeck(DemoRoom r)
        {
            Transform floor = r.Story.transform.Find("Gate_Tube/Tube_Floor");
            Renderer fr = floor != null ? floor.GetComponent<Renderer>() : null;
            if (fr == null) { Debug.LogWarning("[Act1Finish] HT: no Tube_Floor"); return; }
            fr.enabled = false;
            Act1Art.Changes.Add("HT\tTube_Floor\tno floor shows in the tube; its collider stays (round 402)");
        }

        public const string TruckName = "Hand_Truck";

        /// <summary>
        /// The hand truck of the construction site (round 400). Round 598 (Bruno, 2026-12-07: "Move it to U0"): in the dust tunnel U0, in
        /// front of the steel door to U1, 1.6 m back from the doorway and to the side with more room, so it does not block the door. Before the
        /// puzzle the door is shut, so she must reach the truck on this side.
        /// </summary>
        public static void Truck(GameObject props, Room u0)
        {
            GameObject t = MenuLoopSetup.EnsureChild(props, TruckName);
            (Vector3 at, Quaternion turn) = TruckPlace(u0);
            t.transform.SetPositionAndRotation(at, turn);
            Transform old = t.transform.Find("Hand_Truck_Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject model = Act1Details.Stock(t, "hand_truck", "Hand_Truck_Model", t.transform.position, t.transform.rotation, 0f);
            BoxCollider box = MenuLoopSetup.EnsureComponent<BoxCollider>(t);
            box.center = new Vector3(0f, 0.6f, 0f);
            box.size = new Vector3(0.5f, 1.2f, 0.45f);
            HandTruck truck = MenuLoopSetup.EnsureComponent<HandTruck>(t);
            truck.range = 1.6f;
            GameObject point = MenuLoopSetup.EnsureChild(t, "Point");
            point.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            truck.point = point.transform;
            MenuLoopSetup.EnsureComponent<MovableProp>(t);
            foreach (Transform x in t.GetComponentsInChildren<Transform>(true)) x.gameObject.isStatic = false;
            MenuLoopSetup.EnsureComponent<Unity.AI.Navigation.NavMeshModifier>(t).ignoreFromBuild = true;
            EditorUtility.SetDirty(truck);
            Act1Art.Changes.Add("U0\tHand_Truck\tthe hand truck that carries the statue copies with no MK (round 400), in front of the steel door (round 598)" + (model == null ? " NO MODEL" : ""));
        }

        /// <summary>The truck's place in U0: 1.6 m back from the doorway to U1, to the side with more room (0.45 m clear of the wall), its handle to the room.</summary>
        public static (Vector3 at, Quaternion turn) TruckPlace(Room u0)
        {
            Room.Exit exit = u0 != null ? u0.exits.FirstOrDefault(e => e.to == "U1") : default;
            if (u0 == null || string.IsNullOrEmpty(exit.to)) return (u0 != null ? u0.transform.position : Vector3.zero, Quaternion.identity);
            Vector3 outward = new Vector3(exit.outward.x, 0f, exit.outward.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3 local = exit.mouth - outward * 1.6f;
            float Space(Vector3 dir)
            {
                // The distance from the point to the rect's edge along dir (local frame of the room root).
                float best = 99f;
                if (Mathf.Abs(dir.x) > 0.01f) best = Mathf.Min(best, ((dir.x > 0 ? u0.rect.z : u0.rect.x) - local.x) / dir.x);
                if (Mathf.Abs(dir.z) > 0.01f) best = Mathf.Min(best, ((dir.z > 0 ? u0.rect.w : u0.rect.y) - local.z) / dir.z);
                return best;
            }
            float right = Space(side), left = Space(-side);
            float off = Mathf.Max(0f, Mathf.Min(0.8f, Mathf.Max(right, left) - 0.45f));
            local += (right >= left ? side : -side) * off;
            Vector3 at = u0.transform.TransformPoint(local);
            return (at, Quaternion.LookRotation(-u0.transform.TransformDirection(outward), Vector3.up));
        }
    }
}
#endif
