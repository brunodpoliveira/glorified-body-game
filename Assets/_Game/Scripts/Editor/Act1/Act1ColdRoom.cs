#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// W16, the cold room v3: a ROUND room (round 294, CANON: "the cold room should be circular, with a large circular metal machine
    /// as its piece de resistance; that's where the hybrid comes out of. other patients (use the patient with gown one) are in the
    /// other pods"). DEMO_PLAN §5.1 W16 and §10.5c item 3.
    ///   The room rect stays 14 x 13 m (Act1Layout.Grow). Inside it: a round wall (radius ColdRadius about ColdCentre), the corners
    ///   behind it are solid (convex colliders, no renderer), the ceiling is 5 m (Act1Layout.Heights). A short entry from the
    ///   W11 door (the fire door stays) opens into the ring at the north-east.
    ///   The machine at the centre: a heavy early-2000s cryo machine of steel (a stepped plinth, a drum with bands and ribs, a dome,
    ///   pipes to the ceiling, panels, view ports, frost). Its hatch faces the entry: the hybrid comes out of it (the hybrid is not
    ///   imported; the floor in front of the hatch is kept clear).
    ///   The pods (stock P104a) stand in niches round the wall, their window made glass, each with a patient in the gown (the T53
    ///   patient model, posed still in its idle). The freezers, the steel racks, the sample racks and boxes, the log of
    ///   temperatures, the statue copy, the vent valve at the far side past the pods.
    ///   The cameras (Act1Cameras.Round): eight, round the ring, each looking along the ring the same way round (the 180 rule).
    /// STAND-INS (built, no model exists): the machine, the vent valve, the coolant vents, the statue copy.
    /// </summary>
    public static partial class Act1Details
    {
        /// <summary>The centre of the round room (x, z) and the radius of its wall (round 294).</summary>
        public static readonly Vector2 ColdCentre = new Vector2(1f, -24f);
        public const float ColdRadius = 5.8f;
        private const float NicheDepth = 1.0f, NicheWidth = 1.4f, NicheTop = 2.95f;
        /// <summary>The radii of the machine against its first build (drum 1.62 m, plinth 1.89 m).</summary>
        public const float MachineScale = 0.82f;

        /// <summary>The angles (degrees, from +x toward +z, about ColdCentre) of the pods. The entry is at about 50, the valve at 225.</summary>
        private static readonly float[] PodAngles = { 25f, 110f, 130f, 155f, 175f, 199f, 263f, 288f }; // between the cameras (Act1Cameras.Round: 7.5 + 45 k)
        public const float HatchAngle = 50f, ValveAngle = 225f;

        private static Vector3 Ring(float angle, float radius, float y = 0f)
        {
            float a = angle * Mathf.Deg2Rad;
            return new Vector3(ColdCentre.x + radius * Mathf.Cos(a), y, ColdCentre.y + radius * Mathf.Sin(a));
        }

        private static Vector3 Inward(float angle) { float a = angle * Mathf.Deg2Rad; return new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a)); }

        private static float AngleOf(Vector3 p) => Mathf.Repeat(Mathf.Atan2(p.z - ColdCentre.y, p.x - ColdCentre.x) * Mathf.Rad2Deg, 360f);

        /// <summary>The entry from the W11 door to the ring: (west x, east x at the door, the ring angle of its east side).</summary>
        private static (float west, float east, float eastAngle) Entry(RoomSpec s)
        {
            Door door = s.Doors.FirstOrDefault(d => d.To == "W11");
            float at = door != null ? door.At : 5.25f, half = door != null ? door.Width * 0.5f : 0.8f;
            // The east side meets the ring at 36 degrees (it was 42): the entry is 1.5 m across at its narrowest, so the NavMesh of a 0.5 m agent
            // runs through it (the Act1 faults of 2026-11-21, item 1: at 42 it was 1.26 m and the bake cut W16 off from the W11 door).
            return (at - half - 0.1f, at + half + 0.1f, 36f);
        }

        private static void ColdRoom(DemoRoom r, RoomSpec s, DemoRoom w11)
        {
            const float w = DemoRoom.Wall * 0.5f;
            float h = s.Height;
            linerMesh = null;
            foreach (string old in new[] { "Look_Cryo_Pod_W_0", "Look_Cryo_Pod_Hybrid", "Hybrid_Pod_Status", "Look_Middle_Rack_A", "Look_Middle_Rack_B", "Look_Middle_Bench", "Look_Middle_Bench_B", "Look_Middle_Cart", "Coolant_Pipes", "Vent_Valve", "Statue_Copy", "Sign_Vent_Valve" })
            {
                Transform t = r.Props.transform.Find(old);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            GameObject round = MenuLoopSetup.EnsureChild(r.Room, "[Round]");
            (float west, float east, float eastAngle) = Entry(s);
            // The entry: its west side runs straight south from the door to the ring, its east side slants to the ring at eastAngle.
            float westZ = ColdCentre.y + Mathf.Sqrt(ColdRadius * ColdRadius - (west - ColdCentre.x) * (west - ColdCentre.x));
            float westAngle = AngleOf(new Vector3(west, 0f, westZ));
            Vector3 eastRing = Ring(eastAngle, ColdRadius);
            // The cut of the solid follows the two walls of the entry and runs on 0.6 m past the ring (so no sliver of solid stays at the mouth).
            Vector2 eastDoor = new Vector2(east, s.Z1), eastIn = new Vector2(eastRing.x, eastRing.z);
            Vector2 eastPast = eastIn + (eastIn - eastDoor).normalized * 0.6f;
            var entry = new List<Vector2> { new Vector2(west, s.Z1 + 0.5f), new Vector2(west, westZ - 0.6f), eastPast, eastDoor + (eastDoor - eastIn).normalized * 0.5f };

            // Round 294, item 2 (the cold shows): frost on the walls (N25), on the steel of the niches (N27).
            Material wall = Act1Art.Surface("frost_panel", "W16", new Color(0.92f, 0.97f, 1f), null, "ring");
            Material niche = Act1Art.Surface("frost_steel", "W16", new Color(0.88f, 0.93f, 1f), null, "niche");
            Walls(round, s, h, westAngle, eastAngle, west, westZ, east, eastRing, wall, niche);
            Fill(round, s, h, entry);
            FloorInlay(round, s);
            Machine(r, s);
            int pods = Pods(r);
            Furniture(r, s, w);
            ColdLights(r, s);
            ColdAir(r);
            // The reflection probe stood at the middle of the rect, inside the machine now: it goes onto the walkway.
            Transform probe = r.Root.transform.Find("[Reflection]");
            if (probe != null) probe.position = Ring(230f, 4.0f, 1.6f);
            // The fire door's control panel (round 293: P107f) on the W11 face, by the doorway: she locks the door from outside.
            Door door = s.Doors.FirstOrDefault(d => d.To == "W11");
            if (door != null && w11 != null)
                Stock(w11.Props, "door_keypad", "Look_Fire_Door_Panel", new Vector3(door.At + door.Width * 0.5f + 0.45f, 1.25f, s.Z1 + w + 0.025f), Quaternion.identity, 0f);
            Act1Art.Changes.Add($"W16\tCold_Room_v3\tthe cold room is round (round 294): a round wall of radius {ColdRadius} m, the machine at the centre (built), {pods} pods P104a in niches with a patient in each, the freezers P105a, the racks P106b and P106c, the vent valve and the statue copy (built), the old rect pods and middle benches taken out");
        }

        // ── The shell: the round wall, its niches, the entry, the solid corners ─────────────

        private static void Walls(GameObject root, RoomSpec s, float h, float westAngle, float eastAngle, float west, float westZ, float east, Vector3 eastRing, Material wall, Material niche)
        {
            float half = Mathf.Asin(NicheWidth * 0.5f / ColdRadius) * Mathf.Rad2Deg;
            // The cuts of the wall: every few degrees, and at each niche edge. The wall runs from the west side of the entry round to its east side.
            float start = westAngle, end = eastAngle + 360f;
            var cuts = new List<float>();
            for (float a = start; a < end; a += 3f) cuts.Add(a);
            cuts.Add(end);
            foreach (float p in PodAngles) { cuts.Add(p - half); cuts.Add(p + half); }
            cuts = cuts.Select(c => c < start ? c + 360f : c).Where(c => c >= start - 0.01f && c <= end + 0.01f).OrderBy(c => c).ToList();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int k = v.Count;
                v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud });
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); // a b bottom, c d top; faces the centre
            }
            const float tile = 2.4f;
            float arc = 0f;
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float a0 = cuts[i], a1 = cuts[i + 1];
                if (a1 - a0 < 0.01f) continue;
                float mid = Mathf.Repeat((a0 + a1) * 0.5f, 360f);
                bool inNiche = PodAngles.Any(p => Mathf.Abs(Mathf.DeltaAngle(mid, p)) < half);
                float len = ColdRadius * (a1 - a0) * Mathf.Deg2Rad, y0 = inNiche ? NicheTop : 0f;
                // Seen from the centre, a0 is on the right: the quad runs from a1 (left) to a0 (right) so it faces in.
                Vector3 p0 = Ring(a1, ColdRadius), p1 = Ring(a0, ColdRadius);
                Quad(p0 + Vector3.up * y0, p1 + Vector3.up * y0, p0 + Vector3.up * h, p1 + Vector3.up * h,
                    new Vector2(arc / tile, y0 / tile), new Vector2((arc + len) / tile, y0 / tile), new Vector2(arc / tile, h / tile), new Vector2((arc + len) / tile, h / tile));
                arc += len;
            }
            // The entry: its two side walls, facing into the entry.
            Vector3 wa = new Vector3(west, 0f, s.Z1 - DemoRoom.Wall * 0.5f), wb = new Vector3(west, 0f, westZ);
            Quad(wb, wa, wb + Vector3.up * h, wa + Vector3.up * h, Vector2.zero, new Vector2((wa - wb).magnitude / tile, 0f), new Vector2(0f, h / tile), new Vector2((wa - wb).magnitude / tile, h / tile));
            Vector3 ea = new Vector3(east, 0f, s.Z1 - DemoRoom.Wall * 0.5f), eb = eastRing;
            Quad(ea, eb, ea + Vector3.up * h, eb + Vector3.up * h, Vector2.zero, new Vector2((ea - eb).magnitude / tile, 0f), new Vector2(0f, h / tile), new Vector2((ea - eb).magnitude / tile, h / tile));
            // Their backs too: a ring camera east of the entry sees the back of its east wall (behind it there is nothing to draw).
            Quad(eb, ea, eb + Vector3.up * h, ea + Vector3.up * h, Vector2.zero, new Vector2((ea - eb).magnitude / tile, 0f), new Vector2(0f, h / tile), new Vector2((ea - eb).magnitude / tile, h / tile));
            Quad(wa, wb, wa + Vector3.up * h, wb + Vector3.up * h, Vector2.zero, new Vector2((wa - wb).magnitude / tile, 0f), new Vector2(0f, h / tile), new Vector2((wa - wb).magnitude / tile, h / tile));
            MeshObject(root, "Round_Wall", Save(Build("SM_Act1_W16_round_wall", v, uv, t)), wall);

            // The niches of the pods: a back, two sides and a top, steel.
            v.Clear(); uv.Clear(); t.Clear();
            foreach (float p in PodAngles)
            {
                Vector3 n = -Inward(p), side = Vector3.Cross(n, Vector3.up).normalized; // side: to the left, seen from the room
                float inner = Mathf.Sqrt(ColdRadius * ColdRadius - NicheWidth * NicheWidth * 0.25f), back = ColdRadius + NicheDepth;
                Vector3 c = new Vector3(ColdCentre.x, 0f, ColdCentre.y);
                Vector3 bl = c + n * back + side * NicheWidth * 0.5f, br = c + n * back - side * NicheWidth * 0.5f;
                Vector3 fl = c + n * inner + side * NicheWidth * 0.5f, fr = c + n * inner - side * NicheWidth * 0.5f;
                Vector3 top = Vector3.up * NicheTop;
                Quad(bl, br, bl + top, br + top, Vector2.zero, new Vector2(NicheWidth / tile, 0f), new Vector2(0f, NicheTop / tile), new Vector2(NicheWidth / tile, NicheTop / tile)); // the back
                Quad(br, fr, br + top, fr + top, Vector2.zero, new Vector2(NicheDepth / tile, 0f), new Vector2(0f, NicheTop / tile), new Vector2(NicheDepth / tile, NicheTop / tile)); // the right side
                Quad(fl, bl, fl + top, bl + top, Vector2.zero, new Vector2(NicheDepth / tile, 0f), new Vector2(0f, NicheTop / tile), new Vector2(NicheDepth / tile, NicheTop / tile)); // the left side
                Quad(fr + top, fl + top, br + top, bl + top, Vector2.zero, new Vector2(NicheWidth / tile, 0f), new Vector2(0f, NicheDepth / tile), new Vector2(NicheWidth / tile, NicheDepth / tile)); // the top, facing down
                Vector3 lift = Vector3.up * 0.002f;
                Quad(fl + lift, fr + lift, bl + lift, br + lift, Vector2.zero, new Vector2(NicheWidth / tile, 0f), new Vector2(0f, NicheDepth / tile), new Vector2(NicheWidth / tile, NicheDepth / tile)); // the floor
            }
            MeshObject(root, "Pod_Niches", Save(Build("SM_Act1_W16_niches", v, uv, t)), niche);
        }

        /// <summary>
        /// The solid between the round wall and the rect: convex pieces (one per few degrees, cut by the rect, less the entry and the
        /// niches), colliders only. The camera tests skip the floor points inside them, and the NavMesh stops at the round wall.
        /// </summary>
        private static void Fill(GameObject root, RoomSpec s, float h, List<Vector2> entry)
        {
            GameObject fill = MenuLoopSetup.EnsureChild(root, "Round_Solid");
            var cut = new List<List<Vector2>> { entry };
            float half = Mathf.Asin(NicheWidth * 0.5f / ColdRadius) * Mathf.Rad2Deg;
            foreach (float p in PodAngles)
            {
                Vector2 nd = new Vector2(Mathf.Cos(p * Mathf.Deg2Rad), Mathf.Sin(p * Mathf.Deg2Rad)), side = new Vector2(-nd.y, nd.x);
                float inner = ColdRadius - 0.3f, back = ColdRadius + NicheDepth;
                cut.Add(new List<Vector2> { ColdCentre + nd * inner - side * NicheWidth * 0.5f, ColdCentre + nd * back - side * NicheWidth * 0.5f, ColdCentre + nd * back + side * NicheWidth * 0.5f, ColdCentre + nd * inner + side * NicheWidth * 0.5f });
            }
            string path = $"{MeshFolder}/SM_Act1_W16_solid.asset";
            AssetDatabase.DeleteAsset(path);
            Mesh first = null;
            int n = 0;
            for (float a = 0f; a < 360f - 0.01f; a += 4f)
            {
                var poly = Segment(s, a, a + 4f);
                var pieces = new List<List<Vector2>> { poly };
                foreach (List<Vector2> c in cut)
                {
                    var next = new List<List<Vector2>>();
                    foreach (List<Vector2> piece in pieces) next.AddRange(Subtract(piece, c));
                    pieces = next;
                }
                foreach (List<Vector2> piece in pieces)
                {
                    if (Area(piece) < 0.01f) continue;
                    Mesh m = Prism(piece, h, $"W16_solid_{n}");
                    if (first == null) { first = m; AssetDatabase.CreateAsset(m, path); }
                    else AssetDatabase.AddObjectToAsset(m, first);
                    var go = new GameObject($"Solid_{n++}");
                    go.transform.SetParent(fill.transform, false);
                    go.isStatic = true;
                    MeshCollider mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = m;
                    mc.convex = true;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Act1Details] W16: {n} solid pieces round the wall");
        }

        /// <summary>The polygon from the round wall out to the rect between two angles (counter-clockwise).</summary>
        private static List<Vector2> Segment(RoomSpec s, float a0, float a1)
        {
            Vector2 Dir(float a) => new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            Vector2 Out(float a)
            {
                Vector2 d = Dir(a);
                float tx = d.x > 0 ? (s.X1 - ColdCentre.x) / d.x : d.x < 0 ? (s.X0 - ColdCentre.x) / d.x : float.MaxValue;
                float tz = d.y > 0 ? (s.Z1 - ColdCentre.y) / d.y : d.y < 0 ? (s.Z0 - ColdCentre.y) / d.y : float.MaxValue;
                return ColdCentre + d * Mathf.Min(tx, tz);
            }
            var poly = new List<Vector2> { ColdCentre + Dir(a0) * ColdRadius, Out(a0) };
            foreach (Vector2 corner in new[] { new Vector2(s.X1, s.Z1), new Vector2(s.X0, s.Z1), new Vector2(s.X0, s.Z0), new Vector2(s.X1, s.Z0) })
            {
                float ca = Mathf.Repeat(Mathf.Atan2(corner.y - ColdCentre.y, corner.x - ColdCentre.x) * Mathf.Rad2Deg, 360f);
                if (ca > a0 && ca < a1) poly.Add(corner);
            }
            poly.Add(Out(a1));
            poly.Add(ColdCentre + Dir(a1) * ColdRadius);
            return poly; // counter-clockwise in (x, z)
        }

        /// <summary>The part of the convex polygon that is not in the convex region c, as convex pieces.</summary>
        private static List<List<Vector2>> Subtract(List<Vector2> poly, List<Vector2> c)
        {
            var result = new List<List<Vector2>>();
            List<Vector2> rest = poly;
            bool ccw = Area(c, signed: true) > 0f;
            for (int i = 0; i < c.Count && rest.Count >= 3; i++)
            {
                Vector2 a = c[i], b = c[(i + 1) % c.Count], e = b - a;
                Vector2 outward = ccw ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x); // the normal out of c
                float d = Vector2.Dot(outward, a);
                List<Vector2> outside = Clip(rest, -outward, -d); // keep outward·p >= d
                if (outside.Count >= 3 && Area(outside) > 1e-4f) result.Add(outside);
                rest = Clip(rest, outward, d); // keep outward·p <= d
            }
            return result;
        }

        /// <summary>Sutherland-Hodgman: the part of the polygon where n·p is at most d.</summary>
        private static List<Vector2> Clip(List<Vector2> poly, Vector2 n, float d)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
                float dp = Vector2.Dot(n, p) - d, dq = Vector2.Dot(n, q) - d;
                if (dp <= 0f) o.Add(p);
                if (dp * dq < 0f) o.Add(p + (q - p) * (dp / (dp - dq)));
            }
            return o;
        }

        private static float Area(List<Vector2> p, bool signed = false)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++) { Vector2 u = p[i], w = p[(i + 1) % p.Count]; a += u.x * w.y - w.x * u.y; }
            return signed ? a * 0.5f : Mathf.Abs(a) * 0.5f;
        }

        /// <summary>A prism from y 0 to h over a convex polygon (x, z): the mesh of one convex collider.</summary>
        private static Mesh Prism(List<Vector2> poly, float h, string name)
        {
            var v = new List<Vector3>();
            foreach (Vector2 p in poly) { v.Add(new Vector3(p.x, 0f, p.y)); v.Add(new Vector3(p.x, h, p.y)); }
            var t = new List<int>();
            for (int i = 1; i + 1 < poly.Count; i++) { t.AddRange(new[] { 0, (i + 1) * 2, i * 2 }); t.AddRange(new[] { 1, i * 2 + 1, (i + 1) * 2 + 1 }); }
            for (int i = 0; i < poly.Count; i++) { int a = i * 2, b = ((i + 1) % poly.Count) * 2; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh Build(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        private static Mesh Save(Mesh m)
        {
            string path = $"{MeshFolder}/{m.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static GameObject MeshObject(GameObject parent, string name, Mesh mesh, Material m, bool shadows = true)
        {
            Transform old = parent.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            obj.isStatic = true;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return obj;
        }

        /// <summary>The round floor: a steel gutter ring round the machine and a disc of the floor in its own tint (the rect floor stays under it).</summary>
        private static void FloorInlay(GameObject root, RoomSpec s)
        {
            Material floor = Act1Art.Surface("frost_floor", "W16", new Color(0.9f, 0.95f, 1f), null, "disc"); // N26: frost on the floor (round 294)
            Material gutter = Act1Art.Surface("steel_grating", "W16", new Color(0.7f, 0.75f, 0.8f), null, "gutter");
            MeshObject(root, "Disc_Inlay", Save(Annulus("SM_Act1_W16_disc", 2.3f, ColdRadius + 0.02f, 0.003f, 3.0f)), floor, false);
            MeshObject(root, "Gutter_Inlay", Save(Annulus("SM_Act1_W16_gutter", 1.95f, 2.3f, 0.004f, 1.2f)), gutter, false);
        }

        /// <summary>A flat ring in the floor (y up), planar UV in metres over tile.</summary>
        private static Mesh Annulus(string name, float r0, float r1, float y, float tile)
        {
            const int n = 96;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * 360f / n;
                foreach (float r in new[] { r0, r1 })
                {
                    Vector3 p = Ring(a, r, y);
                    v.Add(p); uv.Add(new Vector2(p.x / tile, p.z / tile));
                }
            }
            for (int i = 0; i < n; i++) { int k = i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            return Build(name, v, uv, t);
        }

        // ── The machine ──────────────────────────────────────────────

        /// <summary>
        /// A solid of revolution about the room centre from a profile of (radius, height) points, bottom to top. Each step of the
        /// profile has its own vertices (a hard edge at each corner of the profile, smooth round the axis). UV: round x height in metres.
        /// </summary>
        /// <summary>The opening of the hatch bay in the drum (round 294: the hybrid stands in it): degrees each side of HatchAngle, and its heights.</summary>
        public const float BayHalf = 32f, BayY0 = 0.92f, BayY1 = 3.22f;

        private static Mesh Lathe(string name, Vector2[] profile, int sides = 64, float tile = 1.2f, bool bay = false)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int k = 0; k + 1 < profile.Length; k++)
            {
                Vector2 p = profile[k], q = profile[k + 1];
                float along = 0f;
                for (int j = 0; j < k; j++) along += (profile[j + 1] - profile[j]).magnitude;
                int start = v.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(dir * p.x + Vector3.up * p.y); v.Add(dir * q.x + Vector3.up * q.y);
                    float u = a * Mathf.Max(p.x, q.x, 0.3f) / tile;
                    uv.Add(new Vector2(u, along / tile)); uv.Add(new Vector2(u, (along + (q - p).magnitude) / tile));
                }
                bool inBayRows = bay && Mathf.Min(p.y, q.y) >= BayY0 - 0.001f && Mathf.Max(p.y, q.y) <= BayY1 + 0.001f;
                for (int i = 0; i < sides; i++)
                {
                    float mid = (i + 0.5f) * 360f / sides;
                    if (inBayRows && Mathf.Abs(Mathf.DeltaAngle(mid, HatchAngle)) < BayHalf) continue; // the hatch bay: no wall here
                    int a = start + i * 2;
                    t.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
            return Build(name, v, uv, t);
        }

        private static Material Hazard()
        {
            string png = $"{Act1Art.ArtFolder}/W16/T_W16_hazard_stripes.png";
            if (!File.Exists(png))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(png));
                var tex = new Texture2D(256, 64, TextureFormat.RGB24, false);
                for (int x = 0; x < 256; x++)
                    for (int y = 0; y < 64; y++)
                        tex.SetPixel(x, y, ((x + y) / 32) % 2 == 0 ? new Color(0.86f, 0.66f, 0.08f) : new Color(0.07f, 0.07f, 0.075f));
                File.WriteAllBytes(png, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png);
            }
            Material m = Lit("w16_hazard", Color.white, 0.35f, 0.1f);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            m.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The machine at the centre of W16 (round 294: "a large circular metal machine as its piece de resistance"): built, heavy,
        /// industrial (a stepped steel plinth with a hazard band, a skirt, a drum of painted steel with three steel bands and
        /// sixteen ribs, a flange and a dome, a collar, six pipes to the ceiling and a ring header, four view ports with a cold
        /// glow, two control panels, the HATCH that faces the entry (the hybrid comes out of it), frost on its lower body).
        /// Its colliders: the plinth and the drum (convex cylinders).
        /// </summary>
        private static void Machine(DemoRoom r, RoomSpec s)
        {
            const float K = MachineScale; // the radii of the machine (round 294 check: at full size it filled a third of each ring camera)
            float h = s.Height;
            var root = new GameObject("Cryo_Machine");
            root.transform.SetParent(r.Props.transform, false);
            root.transform.position = new Vector3(ColdCentre.x, 0f, ColdCentre.y);
            root.isStatic = true;
            Material enamel = Act1Art.Surface("painted_steel", "W16", new Color(0.8f, 0.84f, 0.86f), null, "machine");
            Material steel = Lit("w16_steel", new Color(0.56f, 0.59f, 0.62f), 0.62f, 0.85f);
            Material plateFrost = Act1Art.Surface("frost_steel", "W16", new Color(0.8f, 0.86f, 0.92f), null, "plinth_frost");
            Material dark = Lit("w16_dark_steel", new Color(0.2f, 0.22f, 0.25f), 0.45f, 0.7f);
            Material plate = Act1Art.Surface("frost_steel", "W16", new Color(0.62f, 0.66f, 0.7f), null, "plinth");
            Material lagging = Lit("w16_pipe_lagging", new Color(0.86f, 0.88f, 0.9f), 0.2f);
            Material frost = Act1Art.Surface("frost_steel", "W16", new Color(0.92f, 0.96f, 1f), null, "machine_frost"); // N27: frost on the metal (round 294)
            Material port = Glow("w16_port_glow", new Color(0.45f, 0.75f, 1f), 1.6f);
            Material hazard = Hazard();
            GameObject Part(string n, Mesh m, Material mat) { GameObject o = MeshObject(root, n, m, mat); o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; return o; }
            Vector3 Local(float angle, float radius, float y) => Ring(angle, radius, y) - new Vector3(ColdCentre.x, 0f, ColdCentre.y);

            // The plinth: two steel steps, a hazard band on the riser of the lower step.
            Part("Plinth", Save(Lathe("SM_Act1_W16_plinth", new[] { new Vector2(K * 2.3f, 0f), new Vector2(K * 2.3f, 0.16f), new Vector2(K * 2.05f, 0.16f), new Vector2(K * 2.05f, 0.3f), new Vector2(K * 0f, 0.3f) }, 72, 1.6f)), plateFrost);
            Part("Plinth_Hazard", Save(Lathe("SM_Act1_W16_plinth_band", new[] { new Vector2(K * 2.305f, 0.02f), new Vector2(K * 2.305f, 0.15f) }, 72, 0.13f)), hazard);
            // The skirt and the drum, the flange and the dome.
            Part("Body", Save(Lathe("SM_Act1_W16_body", new[] {
                new Vector2(K * 1.9f, 0.3f), new Vector2(K * 1.9f, 0.62f), new Vector2(K * 1.98f, 0.66f), new Vector2(K * 1.98f, 0.8f), new Vector2(K * 1.75f, 0.84f),
                new Vector2(K * 1.75f, BayY0), new Vector2(K * 1.75f, BayY1), new Vector2(K * 1.75f, 3.38f), new Vector2(K * 1.92f, 3.42f), new Vector2(K * 1.92f, 3.6f), new Vector2(K * 1.62f, 3.64f),
                new Vector2(K * 1.5f, 3.86f), new Vector2(K * 1.25f, 4.04f), new Vector2(K * 0.9f, 4.16f), new Vector2(K * 0.6f, 4.2f) }, 64, 1.2f, bay: true)), enamel);
            // The steel bands round the drum, and the collar on the dome.
            int band = 0;
            foreach (float y in new[] { 1.35f, 2.15f, 2.95f })
                Part($"Band_{band}", Save(Lathe($"SM_Act1_W16_band_{band++}", new[] { new Vector2(K * 1.75f, y - 0.09f), new Vector2(K * 1.83f, y - 0.07f), new Vector2(K * 1.83f, y + 0.07f), new Vector2(K * 1.75f, y + 0.09f) }, 64, 0.6f, bay: true)), steel);
            Part("Collar", Save(Lathe("SM_Act1_W16_collar", new[] { new Vector2(K * 0.6f, 4.2f), new Vector2(K * 0.62f, 4.2f), new Vector2(K * 0.62f, 4.42f), new Vector2(K * 0.75f, 4.44f), new Vector2(K * 0.75f, 4.56f), new Vector2(K * 0.45f, 4.6f), new Vector2(K * 0.45f, h), }, 48, 0.6f)), steel);
            Part("Ceiling_Ring", Save(Lathe("SM_Act1_W16_ceiling_ring", new[] { new Vector2(K * 1.45f, h - 0.001f), new Vector2(K * 1.45f, h - 0.16f), new Vector2(K * 1.25f, h - 0.2f), new Vector2(K * 0.45f, h - 0.2f) }, 48, 0.6f)), dark);
            // Frost on the skirt and the foot of the drum (round 294: the cold shows).
            Part("Skirt_Band", Save(Lathe("SM_Act1_W16_frost_skirt", new[] { new Vector2(K * 2.07f, 0.3f), new Vector2(K * 1.995f, 0.62f), new Vector2(K * 2.0f, 0.82f), new Vector2(K * 1.77f, 0.9f), new Vector2(K * 1.77f, BayY0), new Vector2(K * 1.765f, 1.15f) }, 64, 1.0f, bay: true)), frost);
            // The ribs: sixteen on the drum, none on the hatch.
            int ribs = 0;
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f + 11.25f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, HatchAngle)) < BayHalf + 4f) continue;
                GameObject rib = Piece(root, $"Rib_{ribs++}", PrimitiveType.Cube, root.transform.position + Local(a, K * 1.8f, 2.11f), new Vector3(0.12f, 2.5f, 0.14f), Quaternion.LookRotation(Inward(a)), dark);
                rib.isStatic = true;
            }
            // The view ports: a steel rim and a glowing cold pane, at chest height, four round the drum (not on the hatch).
            int ports = 0;
            foreach (float a in new[] { HatchAngle + 90f, HatchAngle + 180f, HatchAngle - 90f, HatchAngle + 135f })
            {
                Vector3 at = root.transform.position + Local(a, K * 1.79f, 2.55f);
                Quaternion face = Quaternion.LookRotation(-Inward(a));
                MeshPiece(root, $"Port_Rim_{ports}", TorusMesh(0.18f), at, face, Vector3.one * 0.24f, steel);
                Piece(root, $"Port_Glass_{ports++}", PrimitiveType.Cylinder, at - (-Inward(a)) * 0.01f, new Vector3(0.42f, 0.01f, 0.42f), face * Quaternion.Euler(90f, 0f, 0f), port);
            }
            // The control panels: a steel box on the drum, a dark face with lit gauges and a small green screen.
            Material screen = Glow("w16_screen_green", new Color(0.35f, 1f, 0.55f), 1.4f), amber = Glow("w16_lamp_amber", new Color(1f, 0.6f, 0.15f), 2f);
            int panels = 0;
            foreach (float a in new[] { HatchAngle + 40f, HatchAngle - 40f })
            {
                Vector3 n = -Inward(a);
                Vector3 at = root.transform.position + Local(a, K * 1.86f, 1.55f);
                Quaternion face = Quaternion.LookRotation(n);
                Piece(root, $"Panel_{panels}", PrimitiveType.Cube, at, new Vector3(0.7f, 0.55f, 0.24f), face, steel);
                Piece(root, $"Panel_Face_{panels}", PrimitiveType.Cube, at + n * 0.121f, new Vector3(0.6f, 0.45f, 0.01f), face, dark);
                Piece(root, $"Panel_Screen_{panels}", PrimitiveType.Cube, at + n * 0.127f + Vector3.up * 0.08f + Vector3.Cross(Vector3.up, n) * 0.12f, new Vector3(0.22f, 0.16f, 0.01f), face, screen);
                for (int g = 0; g < 3; g++)
                    Piece(root, $"Panel_Lamp_{panels}_{g}", PrimitiveType.Cylinder, at + n * 0.13f - Vector3.up * 0.12f + Vector3.Cross(Vector3.up, n) * (-0.18f + g * 0.1f), new Vector3(0.05f, 0.005f, 0.05f), face * Quaternion.Euler(90f, 0f, 0f), g == 1 ? amber : screen);
                panels++;
            }
            // The hatch that faces the entry (round 294: the hybrid comes out of the machine here): a bay in the drum, a heavy frame in
            // hazard stripes, and the steel door with its hand wheel and four dogs, open (the leaf waits, off, for the trap). Inside: a dark steel bay
            // with a cold glow (a liner, faces turned in), and the hybrid in it, still, in its idle (HybridInBay).
            {
                Vector3 n = -Inward(HatchAngle), side = Vector3.Cross(Vector3.up, n);
                Quaternion face = Quaternion.LookRotation(n);
                float plane = K * 1.78f, bayH = BayY1 - BayY0;
                Vector3 c = root.transform.position + Local(HatchAngle, plane, (BayY0 + BayY1) * 0.5f);
                GameObject hatch = new GameObject("Hatch");
                hatch.transform.SetParent(root.transform, false);
                hatch.transform.SetPositionAndRotation(c, face);
                const float postX = 0.84f;
                Piece(hatch, "Hatch_Frame_L", PrimitiveType.Cube, c + side * postX - n * 0.1f, new Vector3(0.18f, bayH + 0.2f, 0.5f), face, hazard);
                Piece(hatch, "Hatch_Frame_R", PrimitiveType.Cube, c - side * postX - n * 0.1f, new Vector3(0.18f, bayH + 0.2f, 0.5f), face, hazard);
                Piece(hatch, "Hatch_Frame_T", PrimitiveType.Cube, c + Vector3.up * (bayH * 0.5f + 0.02f) - n * 0.1f, new Vector3(postX * 2f + 0.18f, 0.2f, 0.5f), face, hazard);
                Piece(hatch, "Hatch_Sill", PrimitiveType.Cube, c - Vector3.up * (bayH * 0.5f + 0.04f) - n * 0.1f, new Vector3(postX * 2f + 0.18f, 0.12f, 0.5f), face, steel);
                // The bay: an open box, faces turned in, from the hatch plane 1.25 m into the drum.
                Material bayMat = Lit("w16_bay_inside", new Color(0.2f, 0.23f, 0.27f), 0.5f, 0.6f);
                bayMat.SetColor("_EmissionColor", new Color(0.025f, 0.06f, 0.11f));
                bayMat.EnableKeyword("_EMISSION");
                bayMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                GameObject bayBox = MeshPiece(root, "Hatch_Bay", Liner(), root.transform.position + Local(HatchAngle, plane - 0.02f, BayY0), face, Vector3.one, bayMat);
                SetWorldScale(bayBox.transform, new Vector3(postX * 2f - 0.05f, bayH, 1.25f));
                Piece(root, "Hatch_Bay_Glow", PrimitiveType.Cube, root.transform.position + Local(HatchAngle, plane - 0.6f, BayY1 - 0.04f), new Vector3(1.2f, 0.02f, 0.25f), face, Glow("w16_niche_glow", new Color(0.55f, 0.8f, 1f), 1.8f));
                // The door, open: its parts under a leaf on the hinge at the left post, turned 100 degrees out.
                var leaf = new GameObject("Hatch_Door_Leaf");
                leaf.transform.SetParent(hatch.transform, false);
                Vector3 hinge = c + side * (postX - 0.09f) + n * 0.16f;
                leaf.transform.SetPositionAndRotation(hinge, Quaternion.identity);
                Vector3 dc = c + n * 0.16f + side * (postX - 0.09f - 0.75f); // the door centre, shut
                Piece(leaf, "Hatch_Door", PrimitiveType.Cube, dc, new Vector3(1.5f, bayH - 0.1f, 0.14f), face, steel);
                for (int i = 0; i < 3; i++) Piece(leaf, $"Hatch_Strap_{i}", PrimitiveType.Cube, dc + n * 0.08f + Vector3.up * (-0.7f + i * 0.7f), new Vector3(1.4f, 0.09f, 0.03f), face, dark);
                MeshPiece(leaf, "Hatch_Wheel", TorusMesh(0.1f), dc + n * 0.18f, face, Vector3.one * 0.3f, Lit("valve_red", new Color(0.8f, 0.1f, 0.08f), 0.45f));
                Rod(leaf, "Hatch_Wheel_Hub", dc + n * 0.07f, dc + n * 0.2f, 0.08f, steel);
                for (int i = 0; i < 4; i++)
                {
                    float sy = i < 2 ? 0.8f : -0.8f, sx = i % 2 == 0 ? 0.62f : -0.62f;
                    Piece(leaf, $"Hatch_Dog_{i}", PrimitiveType.Cube, dc + n * 0.1f + Vector3.up * sy + side * sx, new Vector3(0.16f, 0.1f, 0.08f), face, dark);
                }
                // The door is off now: open on its hinge it stood 1.5 m into the walkway, in the frame of the entry camera (round 294 check).
                // The trap of §10.5c (for later) shuts it and opens it; the bay stays open until then.
                leaf.SetActive(false);
                HybridInBay(root, n, plane);
            }
            // The pipes: six lagged risers from the dome to the ceiling ring, and a header ring under the ceiling.
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + 30f;
                Vector3 foot = root.transform.position + Local(a, K * 1.05f, 4.05f), top = root.transform.position + Local(a, K * 1.05f, h - 0.2f);
                Rod(root, $"Riser_{i}", foot, top, 0.2f, lagging);
                MeshPiece(root, $"Riser_Flange_{i}", TorusMesh(0.25f), foot + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f), Vector3.one * 0.13f, steel);
            }
            // Four feed pipes from the skirt down into the plinth (steel, with flanges).
            for (int i = 0; i < 4; i++)
            {
                float a = HatchAngle + 45f + i * 90f;
                Vector3 p0 = root.transform.position + Local(a, K * 1.99f, 0.74f), p1 = root.transform.position + Local(a, K * 2.18f, 0.74f), p2 = root.transform.position + Local(a, K * 2.18f, 0.3f);
                Rod(root, $"Feed_{i}_A", p0, p1, 0.16f, steel);
                Rod(root, $"Feed_{i}_B", p1, p2, 0.16f, steel);
                MeshPiece(root, $"Feed_Flange_{i}", TorusMesh(0.3f), p2 + Vector3.up * 0.03f, Quaternion.Euler(90f, 0f, 0f), Vector3.one * 0.11f, dark);
            }
            // The colliders: the plinth and the drum (convex cylinders). The art adds no box (Act1Art.Colliders skips a thing with its own).
            GameObject solid = new GameObject("Solid");
            solid.transform.SetParent(root.transform, false);
            solid.transform.localPosition = Vector3.zero;
            foreach ((string n, float rad, float y0, float y1) in new[] { ("Plinth", K * 2.3f, 0f, 0.3f), ("Drum", K * 1.98f, 0.3f, 4.25f), ("Hatch", 1.98f, 0.3f, 3.2f) })
            {
                var poly = new List<Vector2>();
                if (n == "Hatch")
                {
                    Vector2 d = new Vector2(Mathf.Cos(HatchAngle * Mathf.Deg2Rad), Mathf.Sin(HatchAngle * Mathf.Deg2Rad)), sd = new Vector2(-d.y, d.x);
                    poly.AddRange(new[] { d * 0.2f - sd * 0.95f, d * (K * 2.1f) - sd * 0.95f, d * (K * 2.1f) + sd * 0.95f, d * 0.2f + sd * 0.95f }); // the bay and its apron: she cannot walk in
                }
                else for (int i = 0; i < 24; i++) { float a = i * 15f * Mathf.Deg2Rad; poly.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad); }
                Mesh m = Prism(poly.Select(p => p).ToList(), y1 - y0, "W16_machine_" + n);
                Vector3[] verts = m.vertices;
                for (int i = 0; i < verts.Length; i++) verts[i].y += y0;
                m.vertices = verts; m.RecalculateBounds();
                Save(Rename(m, "SM_Act1_W16_machine_solid_" + n.ToLowerInvariant()));
                var go = new GameObject("Solid_" + n);
                go.transform.SetParent(solid.transform, false);
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = m;
                mc.convex = true;
            }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        }

        public const string HybridPrefab = "Assets/_Game/Characters/Prefabs/cryo_hybrid.prefab";

        /// <summary>
        /// The cryo hybrid (round 294, Bruno: "import the hybrid model into Unity and put it in"; DEMO_PLAN §10.5c: it comes out of the
        /// machine) in the hatch bay: still, in its idle (its Animator plays the idle of its controller), facing out of the bay, its
        /// feet on the bay floor. No AI and no trap: the trap of §10.5c is for later. A capsule collider (she cannot walk through it;
        /// the bay is behind the machine's own solid, so the floor coverage and the walk do not change). On the Default layer.
        /// </summary>
        private static void HybridInBay(GameObject machine, Vector3 n, float plane)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HybridPrefab);
            if (prefab == null) { Debug.LogWarning("[Act1Details] W16: no hybrid prefab " + HybridPrefab + " (CreateCharacterAssets.BuildHybrid)"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "Cryo_Hybrid";
            go.transform.SetParent(machine.transform, false);
            Vector3 centre = Ring(HatchAngle, plane - 0.62f, BayY0);
            go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(n));
            // Its facing from its bones (the head ahead of the hips), then its middle over the bay floor.
            Animator an = go.GetComponentInChildren<Animator>();
            Transform head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null, hips = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (head != null && hips != null)
            {
                Vector3 look = Vector3.ProjectOnPlane(head.position - hips.position, Vector3.up);
                if (look.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.FromToRotation(look.normalized, n) * go.transform.rotation;
            }
            Bounds b = Act1Audit.Bounds(go);
            go.transform.position += new Vector3(centre.x - b.center.x, 0f, centre.z - b.center.z);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            b = Act1Audit.Bounds(go);
            CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
            cap.center = go.transform.InverseTransformPoint(b.center);
            cap.height = b.size.y;
            cap.radius = Mathf.Min(0.5f, Mathf.Min(b.size.x, b.size.z) * 0.5f);
            Debug.Log($"[Act1Details] W16: the hybrid in the hatch bay at {go.transform.position}, {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m (the bay is {0.84f * 2f - 0.05f:0.00} m wide, {BayY1 - BayY0:0.00} m high)");
        }

        private static Mesh Rename(Mesh m, string name) { m.name = name; return m; }

        // ── The pods and the patients ────────────────────────────────

        /// <summary>
        /// The pod P104a with its window as glass (round 294: a patient in each pod). The stock mesh is one material; its window is the
        /// blue panel of the texture (u under 0.135, v 0.38 to 0.66). Those triangles become a second submesh with a clear cold glass.
        /// The mesh is saved once (SM_Act1_cryo_pod_glass). Returns the mesh and the mean normal of the window, in the model's space.
        /// </summary>
        private static (Mesh mesh, Vector3 front, Bounds window) PodGlassMesh(Mesh src)
        {
            string path = $"{MeshFolder}/SM_Act1_cryo_pod_glass.asset";
            Vector3[] v = src.vertices; Vector2[] uv = src.uv; int[] tri = src.triangles;
            var keep = new List<int>(); var glass = new List<int>();
            Vector3 normal = Vector3.zero;
            Bounds wb = new Bounds();
            bool any = false;
            int beds = 0;
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector2 c = (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3f;
                bool win = c.x < 0.135f && c.y > 0.38f && c.y < 0.66f;
                // The padded bed 7 cm behind the glass (u 0.478 to 0.6): no room for a body. It goes; the liner is the inside.
                bool bed = c.x > 0.478f && c.x < 0.6f && c.y > 0.36f && c.y < 0.663f;
                if (bed) { beds++; continue; }
                (win ? glass : keep).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                if (!win) continue;
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], d = v[tri[i + 2]];
                normal += Vector3.Cross(b - a, d - a);
                foreach (Vector3 p in new[] { a, b, d }) { if (!any) { wb = new Bounds(p, Vector3.zero); any = true; } else wb.Encapsulate(p); }
            }
            var mesh = Object.Instantiate(src);
            mesh.name = "SM_Act1_cryo_pod_glass";
            mesh.subMeshCount = 2;
            mesh.SetTriangles(keep, 0);
            mesh.SetTriangles(glass, 1);
            mesh.RecalculateBounds();
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"[Act1Details] W16 pod glass: {glass.Count / 3} window triangles, {beds} bed triangles taken out, of {tri.Length / 3}, the window normal {normal.normalized}, its bounds {wb}");
            return (mesh, normal.normalized, wb);
        }

        private static Material PodGlass()
        {
            string path = $"{Act1Art.LitFolder}/M_Act1_w16_pod_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.7f, 0.85f, 0.95f, 0.16f));
            m.SetFloat("_Smoothness", 0.93f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>An open box with its faces turned in (no front): the inside of a pod behind the glass. From outside it does not draw.</summary>
        private static Mesh linerMesh;

        private static Mesh Liner()
        {
            if (linerMesh != null) return linerMesh; // once a build: the pods and the hatch bay share it
            string path = $"{MeshFolder}/SM_Act1_pod_liner.asset";
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) // a b c d counter-clockwise seen from inside (the triangles below turn them)
            {
                int k = v.Count; v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); // clockwise seen from inside: the face looks in
            }
            // A unit box from x -0.5..0.5, y 0..1, z -1..0 (the front at z 0 is open; +z is the front, toward the glass).
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            Quad(P(-0.5f, 0f, -1f), P(-0.5f, 1f, -1f), P(0.5f, 1f, -1f), P(0.5f, 0f, -1f)); // the back
            Quad(P(-0.5f, 0f, 0f), P(-0.5f, 1f, 0f), P(-0.5f, 1f, -1f), P(-0.5f, 0f, -1f)); // the left
            Quad(P(0.5f, 0f, -1f), P(0.5f, 1f, -1f), P(0.5f, 1f, 0f), P(0.5f, 0f, 0f)); // the right
            Quad(P(-0.5f, 1f, -1f), P(-0.5f, 1f, 0f), P(0.5f, 1f, 0f), P(0.5f, 1f, -1f)); // the top
            Quad(P(-0.5f, 0f, 0f), P(-0.5f, 0f, -1f), P(0.5f, 0f, -1f), P(0.5f, 0f, 0f)); // the floor
            Mesh m = Build("SM_Act1_pod_liner", v, uv, t);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return linerMesh = m;
        }

        /// <summary>The patient in the gown (the T53 model), posed still: the idle at a set time, then no Animator (nothing moves it in play).</summary>
        private static GameObject Patient(Transform parent, string name, Vector3 foot, Quaternion turn, float time)
        {
            const string prefabPath = "Assets/_Game/Characters/Prefabs/patient.prefab", fbx = "Assets/_Game/Characters/Models/patient.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogWarning("[Act1Details] no patient prefab " + prefabPath); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(foot, turn);
            AnimationClip idle = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == "idle");
            Animator animator = go.GetComponentInChildren<Animator>();
            if (idle != null) idle.SampleAnimation(animator != null ? animator.gameObject : go, time);
            // The head bows a little: a sleeper.
            Transform head = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("Head"));
            if (head != null) head.localRotation *= Quaternion.Euler(14f, 0f, 0f);
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            if (animator != null) Object.DestroyImmediate(animator);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            return go;
        }

        /// <summary>The pods in their niches, each with a patient behind its glass (round 294). Returns how many stand.</summary>
        private static int Pods(DemoRoom r)
        {
            GameObject probe = Stock(r.Props, "cryo_pod", "Pod_Probe", Vector3.zero, Quaternion.identity, 0f);
            if (probe == null) return 0;
            MeshFilter mf = probe.GetComponentInChildren<MeshFilter>();
            (Mesh mesh, Vector3 frontLocal, Bounds window) = PodGlassMesh(mf.sharedMesh);
            Object.DestroyImmediate(probe);
            Material glass = PodGlass();
            Material liner = Lit("w16_pod_liner", new Color(0.32f, 0.42f, 0.52f), 0.5f, 0.3f);
            liner.SetColor("_EmissionColor", new Color(0.12f, 0.24f, 0.4f));
            liner.EnableKeyword("_EMISSION");
            liner.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            Mesh linerMesh = Liner();
            Material vent = Lit("w16_vent_grille", new Color(0.16f, 0.18f, 0.2f), 0.4f, 0.6f);
            int made = 0;
            foreach (float a in PodAngles)
            {
                GameObject pod = Stock(r.Props, "cryo_pod", $"Look_Cryo_Pod_{made}", Vector3.zero, Quaternion.identity, 0f);
                if (pod == null) continue;
                MeshFilter f = pod.GetComponentInChildren<MeshFilter>();
                MeshRenderer mr = f.GetComponent<MeshRenderer>();
                Material body = mr.sharedMaterial;
                f.sharedMesh = mesh;
                mr.sharedMaterials = new[] { body, glass };
                // Turn the pod so its window faces the room centre, then stand it in its niche, its front at the round wall.
                Vector3 frontWorld = Vector3.ProjectOnPlane(f.transform.TransformDirection(frontLocal), Vector3.up).normalized;
                pod.transform.rotation = Quaternion.FromToRotation(frontWorld, Inward(a)) * pod.transform.rotation;
                Bounds b = Act1Audit.Bounds(pod);
                Vector3 n = -Inward(a);
                float depth = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z)))); // about the depth along n for a pod turned near an axis
                Vector3 target = Ring(a, ColdRadius + NicheDepth - 0.05f) - n * 0.5f; // first guess, refined below
                pod.transform.position += new Vector3(target.x - b.center.x, -b.min.y, target.z - b.center.z);
                // The back of the pod against the back of the niche: push it out until its farthest point is at the niche back.
                b = Act1Audit.Bounds(pod);
                float far = MaxAlong(pod, n) - Vector3.Dot(new Vector3(ColdCentre.x, 0f, ColdCentre.y), n);
                pod.transform.position += n * (ColdRadius + NicheDepth - 0.04f - far);
                // Its collider, turned with it (Act1Art.Colliders would give a turned pod a box on the world axes, out into the walkway).
                float podDepth = MaxAlong(pod, n) + MaxAlong(pod, -n);
                Vector3 tangent = Vector3.Cross(Vector3.up, n).normalized;
                float podWidth = MaxAlong(pod, tangent) + MaxAlong(pod, -tangent);
                Bounds mb = mr.bounds;
                var podSolid = new GameObject("Solid");
                podSolid.transform.SetParent(pod.transform, false);
                podSolid.transform.SetPositionAndRotation(new Vector3(mb.center.x, mb.size.y * 0.5f, mb.center.z), Quaternion.LookRotation(-n));
                SetWorldScale(podSolid.transform, Vector3.one);
                podSolid.AddComponent<BoxCollider>().size = new Vector3(podWidth, mb.size.y, podDepth);
                // The inside behind the glass: a liner box, the patient in it.
                Transform mesht = f.transform;
                Vector3 wc = mesht.TransformPoint(window.center), wmin = mesht.TransformPoint(window.min), wmax = mesht.TransformPoint(window.max);
                float wy0 = Mathf.Min(wmin.y, wmax.y), wy1 = Mathf.Max(wmin.y, wmax.y);
                float width = Mathf.Abs(Vector3.Dot(mesht.TransformVector(window.size), Vector3.Cross(Vector3.up, n).normalized));
                Vector3 front = new Vector3(wc.x, 0f, wc.z);
                GameObject inside = MeshPiece(pod, "Pod_Inside", linerMesh, front + n * 0.02f + Vector3.up * (wy0 + 0.02f), Quaternion.LookRotation(-n), Vector3.one, liner);
                inside.transform.localScale = Vector3.one;
                inside.transform.SetPositionAndRotation(front + n * 0.02f + Vector3.up * (wy0 + 0.02f), Quaternion.LookRotation(-n));
                SetWorldScale(inside.transform, new Vector3(Mathf.Max(0.6f, width * 0.92f), Mathf.Max(1.8f, wy1 - wy0 - 0.04f), 0.62f));
                Patient(pod.transform, $"Patient_{made}", front + n * 0.36f + Vector3.up * (wy0 + 0.04f), Quaternion.LookRotation(-n), 0.7f + made * 1.3f);
                // The coolant vent of the pod (the cold blast, §10.5c): a grille low on the left side of its niche.
                Vector3 side = Vector3.Cross(Vector3.up, n).normalized;
                Vector3 vat = Ring(a, ColdRadius + 0.45f, 0.35f) + side * (NicheWidth * 0.5f - 0.02f);
                GameObject grille = new GameObject($"Coolant_Vent_{made}");
                grille.transform.SetParent(r.Props.transform, false);
                grille.transform.SetPositionAndRotation(vat, Quaternion.LookRotation(-side));
                Piece(grille, "Vent_Frame", PrimitiveType.Cube, vat, new Vector3(0.6f, 0.3f, 0.03f), Quaternion.LookRotation(-side), vent);
                for (int k = 0; k < 5; k++)
                    Piece(grille, $"Vent_Slat_{k}", PrimitiveType.Cube, vat - side * 0.02f + Vector3.up * (-0.1f + k * 0.05f), new Vector3(0.56f, 0.015f, 0.04f), Quaternion.LookRotation(-side) * Quaternion.Euler(-30f, 0f, 0f), Chrome);
                GlorifiedBody.Editor.Destruction.GlassPanes.PodWindow(pod, new Vector3(ColdCentre.x, 0f, ColdCentre.y)); // round 492: the pod window on the window helper
                made++;
            }
            Debug.Log($"[Act1Details] W16: {made} pods in their niches, a patient in each");
            return made;
        }

        private static float MaxAlong(GameObject obj, Vector3 dir)
        {
            float best = float.MinValue;
            foreach (MeshFilter f in obj.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                foreach (Vector3 v in f.sharedMesh.vertices) best = Mathf.Max(best, Vector3.Dot(f.transform.TransformPoint(v), dir));
            }
            return best;
        }

        private static void SetWorldScale(Transform t, Vector3 world)
        {
            Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / p.x, world.y / p.y, world.z / p.z);
        }

        // ── The furniture of the ring ────────────────────────────────

        /// <summary>A model (stock or greybox box with its model) stood against the round wall at an angle, facing the centre, with its own turned collider.</summary>
        private static void AgainstWall(GameObject model, float angle, float gap = 0.03f, bool longTangent = true)
        {
            if (model == null) return;
            model.transform.rotation = Quaternion.identity * Quaternion.Euler(0f, Mathf.Round(model.transform.eulerAngles.y / 90f) * 90f, 0f);
            Bounds b = Act1Audit.Bounds(model);
            bool longX = b.size.x >= b.size.z;
            // Turn about the centre of what shows so the long side runs along the wall (or the front, local +z of a freezer, faces in).
            Vector3 pivot = b.center;
            Quaternion want = Quaternion.LookRotation(Inward(angle)) * (longTangent && !longX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
            Quaternion delta = want * Quaternion.Inverse(Quaternion.Euler(0f, 0f, 0f));
            Vector3 offset = model.transform.position - pivot;
            model.transform.rotation = delta * model.transform.rotation;
            model.transform.position = pivot + delta * offset;
            float depth = longTangent ? Mathf.Min(b.size.x, b.size.z) : b.size.z; // a front-facing thing: its local +z turns in
            float lengthAlong = longTangent ? Mathf.Max(b.size.x, b.size.z) : b.size.x;
            // The back corners touch the curve: the centre stands in by the sagitta of the half length.
            float sag = ColdRadius - Mathf.Sqrt(ColdRadius * ColdRadius - lengthAlong * lengthAlong * 0.25f);
            Vector3 at = Ring(angle, ColdRadius - sag - depth * 0.5f - gap);
            Bounds nb = Act1Audit.Bounds(model);
            model.transform.position += new Vector3(at.x - nb.center.x, 0f, at.z - nb.center.z);
        }

        /// <summary>A turned box collider (child Solid) over what shows of a model turned to the wall at an angle.</summary>
        private static void TurnedSolid(GameObject model, float angle, Vector3 size, float y0)
        {
            Transform old = model.transform.Find("Solid");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Bounds b = Act1Audit.Bounds(model);
            var solid = new GameObject("Solid");
            solid.transform.SetParent(model.transform, false);
            solid.transform.SetPositionAndRotation(new Vector3(b.center.x, y0 + size.y * 0.5f, b.center.z), Quaternion.LookRotation(Inward(angle)));
            SetWorldScale(solid.transform, Vector3.one);
            solid.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>The model's size along its own frame at the wall (tangent, height, radial), measured before it turns.</summary>
        private static Vector3 WallSize(GameObject model)
        {
            Quaternion keep = model.transform.rotation;
            model.transform.rotation = Quaternion.Euler(0f, Mathf.Round(keep.eulerAngles.y / 90f) * 90f, 0f);
            Bounds b = Act1Audit.Bounds(model);
            model.transform.rotation = keep;
            return new Vector3(Mathf.Max(b.size.x, b.size.z), b.size.y, Mathf.Min(b.size.x, b.size.z));
        }

        private static void Furniture(DemoRoom r, RoomSpec s, float w)
        {
            Transform props = r.Props.transform;
            Material steel = Chrome;
            // The steel racks of the greybox (Rack_W, Rack_S, Rack_E: Examinable boxes, each with its true-size model Rack_X_Model). The
            // model stands against the wall; the box takes the model's place, turn and size (round 290 lesson: a model stood 2.5 m off its box).
            var racks = new[] { ("Rack_S", 246f), ("Rack_W", 336f), ("Rack_E", 308f) }; // nothing tall between the entry camera and the entry (round 294 check: Rack_E at 26 hid it) // never under a camera (7.5 + 45 k)
            int box = 0;
            foreach ((string name, float angle) in racks)
            {
                Transform t = props.Find(name), model = props.Find(name + "_Model");
                for (int k = 1; props.Find($"{name}_Model_{k}") != null; k++) Object.DestroyImmediate(props.Find($"{name}_Model_{k}").gameObject); // a row of models: one rack stands
                if (model == null) { Debug.LogWarning("[Act1Details] W16: no model " + name + "_Model"); continue; }
                Vector3 size = WallSize(model.gameObject);
                AgainstWall(model.gameObject, angle);
                if (t != null)
                {
                    // The box takes the model's place, turn and size; its collider (fitted by the art in the old frame) fills the box again.
                    Bounds b = Act1Audit.Bounds(model.gameObject);
                    t.SetPositionAndRotation(b.center, Quaternion.LookRotation(Inward(angle)));
                    SetWorldScale(t, size);
                    BoxCollider col = t.GetComponent<BoxCollider>();
                    if (col != null) { col.center = Vector3.zero; col.size = Vector3.one; }
                }
                // Two sample boxes on its shelves.
                Bounds mb = Act1Audit.Bounds(model.gameObject);
                Vector3 along = Vector3.Cross(Vector3.up, -Inward(angle)).normalized;
                foreach ((float off, float y) in new[] { (-0.45f, 0.8f), (0.4f, 1.5f) })
                {
                    Transform sb = props.Find($"Sample_Box_{box++}");
                    if (sb != null) sb.SetPositionAndRotation(new Vector3(mb.center.x, y, mb.center.z) + along * off, Quaternion.LookRotation(Inward(angle)));
                }
            }
            // The two freezers P105a (a solid door), facing the centre, north of the entry.
            Vector3 frontDir = Vector3.forward; // the stock freezer's front is its local +z (round 290: turned 90 it faced +x)
            int fz = 0;
            foreach (float angle in new[] { 64f, 74f })
            {
                GameObject fr = Stock(r.Props, "blood_freezer", fz == 0 ? "Look_Freezer_A" : "Look_Freezer_B", Vector3.zero, Quaternion.identity, 0f);
                if (fr == null) continue;
                Vector3 size = WallSize(fr);
                AgainstWall(fr, angle, 0.04f, longTangent: false);
                TurnedSolid(fr, angle, new Vector3(size.x, size.y, size.z), 0f);
                GlorifiedBody.Audio.AmbientLoop hum = MenuLoopSetup.EnsureComponent<GlorifiedBody.Audio.AmbientLoop>(fr); // the freezer hum (the manifest)
                hum.volume = 0.25f;
                fz++;
            }
            // The open leaf of the v1 freezer (an Examinable box): it becomes the door of freezer A, its look hidden (the model shows a door).
            Transform leaf = props.Find("Freezer_Leaf"), fa = props.Find("Look_Freezer_A");
            if (leaf != null && fa != null)
            {
                Bounds b = Act1Audit.Bounds(fa.gameObject);
                leaf.SetPositionAndRotation(new Vector3(b.center.x, leaf.position.y, b.center.z) + Inward(64f) * 0.3f, Quaternion.LookRotation(Inward(64f)));
                SetWorldScale(leaf, new Vector3(0.7f, leaf.lossyScale.y, 0.06f));
                foreach (Renderer x in leaf.GetComponentsInChildren<Renderer>()) x.enabled = false;
            }
            // The sample racks P106b (round 293) flank the vent valve at the far side.
            foreach ((string n, float angle) in new[] { ("Look_Sample_Rack_A", 214f), ("Look_Sample_Rack_B", 86f) })
            {
                GameObject sr = Stock(r.Props, "sample_shelf_blue", n, Vector3.zero, Quaternion.identity, 0f);
                if (sr == null) continue;
                Vector3 size = WallSize(sr);
                AgainstWall(sr, angle);
                TurnedSolid(sr, angle, size, 0f);
            }
            // The signs and the log of temperatures by the entry, on the round wall, facing in.
            void OnWall(string n, float angle, float y)
            {
                Transform t = props.Find(n);
                if (t == null) return;
                t.SetPositionAndRotation(Ring(angle, ColdRadius - 0.02f, y), Quaternion.LookRotation(-Inward(angle)));
            }
            OnWall("Sign_Name", 69f, 2.6f);          // over the freezers
            OnWall("Sign_Temperature", 74f, 2.25f);  // over freezer B
            OnWall("Temperature_Log", 86f, 1.55f);   // over the sample rack by the freezers
            // The vent valve on the far wall past the pods (§10.5c: she crosses the room among the sleepers): a pipe from the floor
            // into the wall and up to the roof, a red hand wheel, the sign over it.
            {
                Vector3 n = Inward(ValveAngle);
                Vector3 valve = Ring(ValveAngle, ColdRadius - 0.25f, 1.15f);
                GameObject root = new GameObject("Vent_Valve");
                root.transform.SetParent(r.Props.transform, false);
                root.transform.position = new Vector3(valve.x, 0f, valve.z);
                Rod(root, "Vent_Pipe_Up", new Vector3(valve.x, 0f, valve.z), new Vector3(valve.x, s.Height, valve.z), 0.18f, steel);
                Rod(root, "Vent_Pipe_Stub", valve, valve + n * 0.3f, 0.14f, steel);
                MeshPiece(root, "Vent_Valve_Wheel", TorusMesh(0.12f), valve + n * 0.32f, Quaternion.LookRotation(n), Vector3.one * 0.22f, Lit("valve_red", new Color(0.8f, 0.1f, 0.08f), 0.45f));
                Piece(root, "Vent_Pipe_Foot", PrimitiveType.Cylinder, new Vector3(valve.x, 0.04f, valve.z), new Vector3(0.32f, 0.04f, 0.32f), Quaternion.identity, Chrome);
                GlorifiedBody.Editor.RoomKit.Sign(r.Props, "Sign_Vent_Valve", "COOLANT VENT", valve + Vector3.up * 0.55f + n * 0.12f, n, new Vector2(0.7f, 0.16f), 32);
            }
            // The statue copy (normal size, §10.5c item 3) on a steel cart on the walkway, in front of the racks: a veiled figure in white marble.
            {
                Vector3 cart = Ring(0f, 4.3f);
                GameObject root = new GameObject("Statue_Copy");
                root.transform.SetParent(r.Props.transform, false);
                root.transform.position = cart;
                Piece(root, "Statue_Cart", PrimitiveType.Cube, cart + Vector3.up * 0.4f, new Vector3(0.7f, 0.08f, 0.7f), Quaternion.identity, steel);
                foreach (float dx in new[] { -0.3f, 0.3f }) foreach (float dz in new[] { -0.3f, 0.3f })
                    Rod(root, "Statue_Cart_Leg", cart + new Vector3(dx, 0.05f, dz), cart + new Vector3(dx, 0.4f, dz), 0.04f, steel);
                // The T62 Modesty (CANON round 372) at her real size on the cart's top, her face to the room's centre. Act1Trap puts the
                // puzzle's own copy (Copy_Modesty) here in the whole slice and removes this figure (a Statue_Copy_ name).
                GameObject figure = GlorifiedBody.Editor.Props.Statues.Place(root.transform, "modesty", "Statue_Copy_Figure", cart + Vector3.up * 0.44f, Quaternion.LookRotation(Inward(0f)), 1f);
                if (figure == null)
                {
                    Material marble = Lit("statue_marble", new Color(0.93f, 0.92f, 0.9f), 0.6f);
                    Piece(root, "Statue_Copy_Plinth", PrimitiveType.Cube, cart + Vector3.up * 0.55f, new Vector3(0.36f, 0.22f, 0.36f), Quaternion.identity, marble);
                    Piece(root, "Statue_Copy_Body", PrimitiveType.Capsule, cart + Vector3.up * 1.05f, new Vector3(0.3f, 0.4f, 0.24f), Quaternion.LookRotation(Inward(0f)), marble);
                    Piece(root, "Statue_Copy_Head", PrimitiveType.Sphere, cart + Vector3.up * 1.55f, new Vector3(0.16f, 0.19f, 0.17f), Quaternion.identity, marble);
                }
            }
            // The coolant lines on the ceiling: from the machine's header out to each pod.
            {
                GameObject root = new GameObject("Coolant_Pipes");
                root.transform.SetParent(r.Props.transform, false);
                Material lag = Lit("w16_pipe_lagging", new Color(0.86f, 0.88f, 0.9f), 0.2f);
                foreach (float a in PodAngles)
                    Rod(root, $"Coolant_Line_{Mathf.RoundToInt(a)}", Ring(a, 1.45f, s.Height - 0.14f), Ring(a, ColdRadius, s.Height - 0.14f), 0.11f, lag);
                MeshPiece(root, "Coolant_Header", TorusMesh(0.08f), new Vector3(ColdCentre.x, s.Height - 0.14f, ColdCentre.y), Quaternion.Euler(90f, 0f, 0f), Vector3.one * 1.45f, lag);
            }
        }

        /// <summary>
        /// The light of the round room (round 290 item 11, round 294: a clean bright base light, cold blue, not a horror-movie room):
        /// eight breakable ceiling panels over the walkway, between the cameras, and a cold glow line in each niche top.
        /// </summary>
        /// <summary>
        /// The cold air (round 294, item 2: "fog effects to properly sell the cold"): a haze of cold blue while she is in the room
        /// (Rendering/RoomFog), and a low mist on the floor: slow flat puffs that drift round the walkway, under knee height
        /// (a particle system, horizontal billboards, a soft texture made here). No collider, no effect on play.
        /// </summary>
        private static void ColdAir(DemoRoom r)
        {
            GlorifiedBody.Rendering.RoomFog fog = MenuLoopSetup.EnsureComponent<GlorifiedBody.Rendering.RoomFog>(r.Root);
            fog.roomId = r.Spec.Id;
            fog.colour = new Color(0.7f, 0.8f, 0.9f);
            fog.density = 0.035f;
            string png = $"{Act1Art.ArtFolder}/W16/T_W16_mist.png";
            if (!File.Exists(png))
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int x = 0; x < n; x++)
                    for (int y = 0; y < n; y++)
                    {
                        float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f), d = Mathf.Sqrt(dx * dx + dy * dy);
                        float nz = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.17f + 9f, y * 0.17f) * 0.4f;
                        float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * Mathf.Lerp(0.4f, 1f, nz);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                File.WriteAllBytes(png, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png);
                if (AssetImporter.GetAtPath(png) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            string matPath = $"{Act1Art.LitFolder}/M_Act1_w16_mist.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            m.SetColor("_BaseColor", new Color(0.86f, 0.93f, 1f, 1f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            Transform old = r.Props.transform.Find("Cold_Mist");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Cold_Mist");
            go.transform.SetParent(r.Props.transform, false);
            go.transform.SetPositionAndRotation(new Vector3(ColdCentre.x, 0.12f, ColdCentre.y), Quaternion.Euler(-90f, 0f, 0f));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.86f, 0.93f, 1f, 0.22f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var emission = ps.emission; emission.rateOverTime = 7f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Donut; shape.radius = 4.0f; shape.donutRadius = 1.4f; shape.arc = 360f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.15f; noise.scrollSpeed = 0.05f;
            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            pr.sharedMaterial = m;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.sortingFudge = 10f;
            Act1Art.Changes.Add("W16\tCold_Mist\ta low mist on the floor (particles) and a cold blue haze in the room (RoomFog), round 294 item 2");
        }

        private static void ColdLights(DemoRoom r, RoomSpec s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            foreach (Transform t in root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Lamp_W16_")).ToList()) Object.DestroyImmediate(t.gameObject);
            Color cold = new Color(0.82f, 0.9f, 1f);
            Material panel = Act1Art.Emissive("light_panel_w16_cold", cold, 2.4f);
            for (int k = 0; k < 8; k++)
            {
                float a = Act1Cameras.RoundOffset + 22.5f + 45f * k;
                GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, $"Lamp_W16_ring_{k}", Ring(a, 3.0f, s.Height),
                    cold, 16f, 120f, s.Height + 4f, null, new Vector3(0.9f, 0.025f, 0.9f), panel, null);
                Medium(lamp.Lamp);
            }
            // The entry from W11 had no lamp of its own (a dark passage in the frame of the entry camera, round 294 check).
            Door door = s.Doors.FirstOrDefault(d => d.To == "W11");
            if (door != null)
            {
                GlorifiedBody.Destruction.BreakableLight entryLamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, "Lamp_W16_entry", new Vector3(door.At, s.Height, s.Z1 - 1.0f),
                    cold, 10f, 120f, s.Height + 3f, null, new Vector3(0.6f, 0.025f, 0.6f), panel, null);
                Medium(entryLamp.Lamp);
            }
            Material glow = Glow("w16_niche_glow", new Color(0.55f, 0.8f, 1f), 1.8f);
            foreach (float a in PodAngles)
            {
                Piece(r.Props, $"Niche_Glow_{Mathf.RoundToInt(a)}", PrimitiveType.Cube, Ring(a, ColdRadius + NicheDepth * 0.35f, NicheTop - 0.03f), new Vector3(NicheWidth * 0.8f, 0.02f, 0.12f), Quaternion.LookRotation(Inward(a)), glow);
                // The niche light: a soft cold spot from the glow line down onto the pod and the patient (the lintel shades the
                // niche from the ring lamps; without it the niche read as a black hole). No shadows.
                var go = new GameObject($"Niche_Light_{Mathf.RoundToInt(a)}");
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(Ring(a, ColdRadius - 0.35f, NicheTop - 0.1f), Quaternion.LookRotation(-Inward(a) * 0.6f + Vector3.down));
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot; l.spotAngle = 95f; l.range = 3.6f; l.intensity = 3.2f; l.color = new Color(0.72f, 0.86f, 1f); l.shadows = LightShadows.None;
                l.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
            }
            ColdMood(r.Root.TryGetComponent(out Room own) ? own : r.Root.GetComponentInChildren<Room>());
        }

        /// <summary>
        /// The light of W16 (CANON, rounds 452 and 454, the light pass set teal_b and broken4). Lit: the ring, the entry and the niche lamps
        /// teal at 55 % of their power, a hard cold key spot from above the machine, a local volume (saturation, a cold filter and white
        /// balance, a bloom that takes only the lamps, a vignette), the glowing parts at 30 %. Broken (RoomLightMood, when 75 % of the
        /// breakable lamps are dark): the key and the niche lamps out, a red emergency lamp by the door with a hard red pool, the light of the
        /// corridor through the door as a hard white wedge, the glowing parts at 3 %, a dark teal ambient. It runs again on a built room
        /// (ApplyColdMood): every value is set, nothing is scaled from what is there.
        /// </summary>
        public static void ColdMood(Room room)
        {
            if (room == null) { Debug.LogError("[ColdMood] no W16 room"); return; }
            Transform lights = room.transform.Find("[Lights]");
            if (lights == null) { Debug.LogError("[ColdMood] W16 has no [Lights]"); return; }
            // The lights are found by name and kept when they exist: the camera bake (CameraSight) points at them.
            GameObject Named(string name, Transform parent)
            {
                Transform t = parent.Find(name);
                if (t != null) return t.gameObject;
                var go = new GameObject(name);
                go.transform.SetParent(parent, true);
                return go;
            }
            // TryGetComponent: a missing component in the editor is a fake null, which ?? does not see.
            Light LightOn(GameObject go) => go.TryGetComponent(out Light l) ? l : go.AddComponent<Light>();
            Color teal = new Color(0.32f, 0.78f, 0.88f);
            var lamps = lights.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true).Where(b => b.name.StartsWith("Lamp_W16_")).ToArray();
            foreach (GlorifiedBody.Destruction.BreakableLight b in lamps)
            {
                float power = b.name == "Lamp_W16_entry" ? 10f : 16f; // ColdLights
                if (b.Lamp != null) { b.Lamp.color = teal; b.Lamp.intensity = power * 0.55f; }
                if (b.Bounce != null) { b.Bounce.color = teal; b.Bounce.intensity = power * 0.08f * 0.55f; }
            }
            var niches = lights.GetComponentsInChildren<Light>(true).Where(l => l.name.StartsWith("Niche_Light")).ToArray();
            foreach (Light l in niches) { l.color = teal; l.intensity = 3.2f * 0.55f; l.range = 3.6f; }

            Vector3 centre = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, 0f, (room.rect.y + room.rect.w) * 0.5f);
            GameObject keyGo = Named("Key_W16", lights);
            keyGo.transform.SetPositionAndRotation(new Vector3(centre.x, room.BaseY + room.height - 0.25f, centre.z), Quaternion.LookRotation(Vector3.down));
            Light key = LightOn(keyGo);
            key.type = LightType.Spot; key.spotAngle = 72f; key.innerSpotAngle = 30f; key.range = room.height + 3f; key.intensity = 26f;
            key.color = new Color(0.78f, 0.96f, 1f); key.shadows = LightShadows.Soft;
            key.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;

            // The broken lights stand at the entry lamp: the red lamp in the room by the door, the corridor's light in the doorway.
            GlorifiedBody.Destruction.BreakableLight entryLamp = lamps.FirstOrDefault(b => b.name == "Lamp_W16_entry");
            Vector3 at = entryLamp != null && entryLamp.Lamp != null ? entryLamp.Lamp.transform.position : centre + Vector3.up * (room.height - 0.3f);
            Vector3 inward = centre - at;
            inward.y = 0f;
            inward = inward.normalized;
            GameObject redGo = Named("Emergency_W16", lights);
            redGo.transform.SetPositionAndRotation(at + inward * 0.5f + Vector3.down * 0.2f, Quaternion.LookRotation((inward + Vector3.down * 1.1f).normalized));
            Light red = LightOn(redGo);
            red.type = LightType.Spot; red.spotAngle = 125f; red.innerSpotAngle = 60f; red.range = 11f; red.intensity = 32f;
            red.color = new Color(1f, 0.1f, 0.06f); red.shadows = LightShadows.Soft; red.enabled = false;
            red.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
            GameObject housing = Named("Emergency_W16_housing", lights);
            housing.transform.SetPositionAndRotation(redGo.transform.position + Vector3.up * 0.12f, Quaternion.LookRotation(inward));
            foreach (string part in new[] { "Body", "Lens" }) { Transform t = housing.transform.Find(part); if (t != null) Object.DestroyImmediate(t.gameObject); }
            Piece(housing, "Body", PrimitiveType.Cube, housing.transform.position, new Vector3(0.28f, 0.12f, 0.16f), housing.transform.rotation, Act1Art.Emissive("emergency_body_w16", Color.black, 0f));
            GameObject lens = Piece(housing, "Lens", PrimitiveType.Cube, housing.transform.position + inward * 0.081f, new Vector3(0.22f, 0.08f, 0.01f), housing.transform.rotation, Act1Art.Emissive("emergency_lens_w16", new Color(1f, 0.05f, 0.025f), 1.2f));
            foreach (Collider c in housing.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            GameObject spillGo = Named("Corridor_W16", lights);
            spillGo.transform.SetPositionAndRotation(at + inward * 0.15f + Vector3.down * 0.35f, Quaternion.LookRotation((inward + Vector3.down * 0.45f).normalized));
            Light spill = LightOn(spillGo);
            spill.type = LightType.Spot; spill.spotAngle = 48f; spill.innerSpotAngle = 30f; spill.range = 16f; spill.intensity = 45f;
            spill.color = new Color(0.82f, 0.92f, 1f); spill.shadows = LightShadows.Hard; spill.enabled = false;
            spill.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;

            ColdVolume(room);
            RoomLightMood mood = lights.TryGetComponent(out RoomLightMood m) ? m : lights.gameObject.AddComponent<RoomLightMood>();
            mood.room = room;
            mood.lamps = lamps;
            mood.brokenShare = 0.75f;
            mood.litOnly = new[] { key }.Concat(niches).ToArray();
            mood.brokenOnly = new[] { red, spill };
            mood.brokenObjects = new[] { lens };
            mood.litGlow = 0.3f;
            mood.brokenGlow = 0.03f;
            mood.brokenAmbient = new Color(0.012f, 0.035f, 0.042f);
            // The floor mist and the haze take no light: in the dark room they glowed (the play check of 2026-11-27).
            Transform mist = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Cold_Mist");
            mood.litObjects = mist != null ? new[] { mist.gameObject } : new GameObject[0];
            mood.fog = room.TryGetComponent(out GlorifiedBody.Rendering.RoomFog f) ? f : room.GetComponentInChildren<GlorifiedBody.Rendering.RoomFog>(true);
            mood.brokenFogColour = new Color(0.02f, 0.05f, 0.06f);
            if (mist == null || mood.fog == null) Debug.LogWarning($"[ColdMood] W16: mist {(mist != null)}, fog {(mood.fog != null)}");
            EditorUtility.SetDirty(mood);
            Act1Art.Changes.Add($"W16\tColdMood\tthe light of rounds 452 and 454: {lamps.Length} lamps and {niches.Length} niche lamps teal, the key spot, the local volume; broken: the red lamp and the corridor light");
        }

        /// <summary>The local volume of W16 (teal_b): a box on the Default layer (the cameras read volumes there only), its profile an asset.</summary>
        private static void ColdVolume(Room room)
        {
            string path = $"{Act1Art.ArtFolder}/W16/VP_W16_teal.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent { T c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }
            var adj = Add<UnityEngine.Rendering.Universal.ColorAdjustments>();
            adj.saturation.value = 35f; // the global grade takes 45 off: the teal stays teal here
            adj.colorFilter.value = new Color(0.86f, 1f, 1f);
            Add<UnityEngine.Rendering.Universal.WhiteBalance>().temperature.value = -28f;
            var bloom = Add<UnityEngine.Rendering.Universal.Bloom>();
            bloom.threshold.value = 1.1f; bloom.intensity.value = 0.7f; bloom.scatter.value = 0.7f; bloom.tint.value = new Color(0.7f, 0.95f, 1f);
            var v = Add<UnityEngine.Rendering.Universal.Vignette>();
            v.intensity.value = 0.3f; v.smoothness.value = 0.5f;
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            Transform old = room.transform.Find("Grade_W16");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Grade_W16");
            go.transform.SetParent(room.transform, false);
            go.transform.position = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, room.BaseY + room.height * 0.5f, (room.rect.y + room.rect.w) * 0.5f);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(room.rect.z - room.rect.x, room.height + 1f, room.rect.w - room.rect.y);
            go.layer = 0; // the cameras read volumes on the Default layer only (volumeLayerMask = 1)
            Volume vol = go.AddComponent<Volume>();
            vol.isGlobal = false;
            vol.priority = 2f;
            vol.blendDistance = 0.5f;
            vol.sharedProfile = p;
        }

        /// <summary>
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Details.ApplyColdMood (the W16 light on the built scenes, saved: Act1
        /// and the ward slice, which has its own copy of W16).
        /// </summary>
        public static void ApplyColdMood()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room room = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "W16");
                if (room == null) { Debug.Log($"[ColdMood] {scene.name}: no W16"); continue; }
                ColdMood(room);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[ColdMood] {scene.name}: W16 applied and saved");
            }
        }
    }
}
#endif
