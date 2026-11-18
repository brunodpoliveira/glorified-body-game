#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Interaction;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The dressing of a stretched room (round 276). The greybox builders place their things in world metres of the
    /// greybox plan; the warp moves each thing to its place in the stretched room, after the room's dressing ran:
    ///   1. A thing within WallKeep of a wall keeps its distance to that wall (furniture stays against the wall); the rest
    ///      of the room scales between those strips (by the layout's warp, made continuous at the strips).
    ///   2. A thing at a doorway (DoorAlong along the wall, DoorAcross from it) keeps its offset to the doorway: a card
    ///      reader, a sign, a door leaf, the gap notice, the yard behind the W9 window.
    ///   3. Things that belong together move as one: a holder whose things fit in SmallGroup metres (the restraint frame,
    ///      a van), and loose things within Cluster metres of each other (a table and its chairs, a counter and its monitors).
    ///   4. Sizes and turns stay. Areas grow with the room: trigger boxes, camera zones, the fire alarm, the pit, a checkpoint.
    ///      A box as long as Span of the room stretches with it (the booth glass, the mirror, the control window).
    /// A point outside the room is placed in the frame of the room that holds it (a camera's aim into the next room), or
    /// keeps its offset to the nearest wall (the yard, the hall).
    /// </summary>
    public sealed class Act1Warp : IRoomWarp
    {
        public const float WallKeep = 1.5f, DoorAlong = 2.0f, DoorAcross = 1.0f, Cluster = 1.0f, SmallGroup = 2.5f, Span = 0.5f, MaxSet = 3.5f;

        private readonly Act1Layout layout;
        private readonly Dictionary<string, RoomSpec> stretched;
        private Vector3 lucyBefore;
        /// <summary>How far each moved thing went (the restraint's fallen cage follows its frame).</summary>
        private readonly Dictionary<Transform, Vector3> moved = new Dictionary<Transform, Vector3>();
        public readonly List<string> Notes = new List<string>();

        public Act1Warp(Act1Layout layout, Dictionary<string, RoomSpec> stretched)
        {
            this.layout = layout;
            this.stretched = stretched;
        }

        public RoomSpec Greybox(string id) => layout.Greybox(id);

        public void BeforeDress(DemoRoom room)
        {
            lucyBefore = DemoRoom.Lucy != null ? DemoRoom.Lucy.transform.position : Vector3.zero;
        }

        // ── Points ───────────────────────────────────────────────────

        private static bool Inside(RoomSpec g, Vector3 p, float margin = 0.001f) =>
            p.x >= g.X0 - margin && p.x <= g.X1 + margin && p.z >= g.Z0 - margin && p.z <= g.Z1 + margin;

        /// <summary>The room whose frame places the point: the calling room if it holds it, else the room that holds it, else the calling room.</summary>
        private RoomSpec FrameOf(string id, Vector3 p)
        {
            RoomSpec own = layout.Greybox(id);
            if (Inside(own, p)) return own;
            RoomSpec other = layout.Rooms.FirstOrDefault(r => Inside(r, p, -0.001f));
            return other ?? own;
        }

        private float Axis(float v, float g0, float g1, float s0, float s1, System.Func<float, float> f)
        {
            if (v <= g0) return s0 - (g0 - v);
            if (v >= g1) return s1 + (v - g1);
            float keep = Mathf.Min(WallKeep, (g1 - g0) / 3f);
            if (v - g0 <= keep) return s0 + (v - g0);
            if (g1 - v <= keep) return s1 - (g1 - v);
            float a = f(g0 + keep), b = f(g1 - keep);
            float t = (f(v) - a) / (b - a);
            return s0 + keep + t * (s1 - s0 - 2f * keep);
        }

        private Vector3 InRoom(RoomSpec g, Vector3 p)
        {
            RoomSpec s = stretched[g.Id];
            return new Vector3(Axis(p.x, g.X0, g.X1, s.X0, s.X1, layout.X), p.y, Axis(p.z, g.Z0, g.Z1, s.Z0, s.Z1, layout.Z));
        }

        public Vector3 Point(string id, Vector3 p) => InRoom(FrameOf(id, p), p);

        /// <summary>An area that grows with the room (a trigger, the fire alarm, the pit): its corners to their stretched places.</summary>
        public Bounds Corners(string id, Vector3 centre, Vector3 size)
        {
            Vector3 a = Point(id, centre - size * 0.5f), b = Point(id, centre + size * 0.5f);
            var bounds = new Bounds();
            bounds.SetMinMax(Vector3.Min(a, b), Vector3.Max(a, b));
            return bounds;
        }

        /// <summary>
        /// The zone of a camera placed by hand: its greybox size around its stretched middle, and it reaches a wall only where it
        /// reached that wall in the greybox. A zone that grew with the room held floor its camera does not frame (the talk of
        /// H2, round 276: five points of the south strip); the cells cover what it leaves.
        /// </summary>
        public Bounds Area(string id, Vector3 centre, Vector3 size)
        {
            RoomSpec g = FrameOf(id, centre), s = stretched[g.Id];
            if (g.Id == "HT") return Corners(id, centre, size); // the crossing in three shots: the side and the front zones meet half way, as in the greybox
            Vector3 c = InRoom(g, centre);
            Vector3 min = c - size * 0.5f, max = c + size * 0.5f;
            const float touch = 0.35f;
            if (centre.x - size.x * 0.5f <= g.X0 + touch) min.x = Mathf.Min(min.x, s.X0 + (centre.x - size.x * 0.5f - g.X0));
            if (centre.x + size.x * 0.5f >= g.X1 - touch) max.x = Mathf.Max(max.x, s.X1 + (centre.x + size.x * 0.5f - g.X1));
            if (centre.z - size.z * 0.5f <= g.Z0 + touch) min.z = Mathf.Min(min.z, s.Z0 + (centre.z - size.z * 0.5f - g.Z0));
            if (centre.z + size.z * 0.5f >= g.Z1 - touch) max.z = Mathf.Max(max.z, s.Z1 + (centre.z + size.z * 0.5f - g.Z1));
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }

        private static Vector3 Mouth(RoomSpec s, Door d)
        {
            switch (d.Side)
            {
                case 'N': return new Vector3(d.At, 0f, s.Z1);
                case 'S': return new Vector3(d.At, 0f, s.Z0);
                case 'E': return new Vector3(s.X1, 0f, d.At);
                default: return new Vector3(s.X0, 0f, d.At);
            }
        }

        /// <summary>The doorway a point stands at (its offset to the doorway stays), or -1.</summary>
        private static int DoorAt(RoomSpec g, Vector3 p, out float distance)
        {
            int best = -1;
            distance = float.MaxValue;
            for (int i = 0; i < g.Doors.Count; i++)
            {
                Door d = g.Doors[i];
                Vector3 m = Mouth(g, d);
                bool alongX = d.Side == 'N' || d.Side == 'S';
                float along = alongX ? p.x - m.x : p.z - m.z, across = alongX ? Mathf.Abs(p.z - m.z) : Mathf.Abs(p.x - m.x);
                if (Mathf.Abs(along) > Mathf.Max(DoorAlong, d.Width * 0.5f + 1.2f) || across > DoorAcross) continue;
                float dist = along * along + across * across;
                if (dist < distance) { distance = dist; best = i; }
            }
            return best;
        }

        // ── The remap ────────────────────────────────────────────────

        public void AfterDress(DemoRoom room, List<Transform> made)
        {
            string id = room.Spec.Id;
            RoomSpec g = layout.Greybox(id), s = stretched[id];
            var mine = new HashSet<Transform>(made);
            var original = new Dictionary<Transform, Vector3>();
            foreach (Transform t in made) original[t] = t.position;
            // Things the dressing made under an older thing, and older things under a new one: the old ones stay where they are.
            var keepOld = new Dictionary<Transform, Vector3>();
            foreach (Transform t in made)
                foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                    if (!mine.Contains(c) && !keepOld.ContainsKey(c)) keepOld[c] = c.position;

            // 1. The units: holders at the origin hold units; a small holder (or one outside the room) is one rigid group.
            var groups = new List<List<Transform>>();
            var loose = new List<Transform>();
            bool AtOrigin(Transform t) => t.position.sqrMagnitude < 1e-6f && Quaternion.Angle(t.rotation, Quaternion.identity) < 0.01f;
            void Leaves(Transform t, List<Transform> into)
            {
                foreach (Transform c in t)
                {
                    if (!mine.Contains(c)) continue;
                    if (AtOrigin(c)) Leaves(c, into); else into.Add(c);
                }
            }
            void Collect(Transform t)
            {
                if (!AtOrigin(t)) { loose.Add(t); return; }
                var leaves = new List<Transform>();
                Leaves(t, leaves);
                if (leaves.Count == 0) return; // a holder with nothing placed (a sequence): it stays
                Bounds plan = new Bounds(Flat(leaves[0].position), Vector3.zero);
                foreach (Transform l in leaves) plan.Encapsulate(Flat(l.position));
                bool outside = !Inside(g, plan.center);
                if (Mathf.Max(plan.size.x, plan.size.z) <= SmallGroup || outside) { groups.Add(leaves); return; }
                foreach (Transform c in t)
                    if (mine.Contains(c)) Collect(c);
            }
            foreach (Transform t in made)
                if (t.parent == null || !mine.Contains(t.parent)) Collect(t);
            // Lucy, placed by the room (H1): she moves with the frame she stands in.
            Transform lucy = DemoRoom.Lucy != null ? DemoRoom.Lucy.transform : null;
            if (lucy != null && (lucy.position - lucyBefore).sqrMagnitude > 1e-4f)
            {
                original[lucy] = lucy.position;
                loose.Add(lucy);
            }

            // 2. Loose things near each other, or near a group, move as one (union find).
            int n = loose.Count + groups.Count;
            var parent = Enumerable.Range(0, n).ToArray();
            // The plan extent of each set: a row of things 0.6 m apart (the ribs of the tube) must not chain into one long rigid set.
            var extent = new Bounds[n];
            for (int i = 0; i < n; i++)
            {
                List<Transform> items = i < loose.Count ? new List<Transform> { loose[i] } : groups[i - loose.Count];
                extent[i] = new Bounds(Flat(original[items[0]]), Vector3.zero);
                foreach (Transform m in items) extent[i].Encapsulate(Flat(original[m]));
            }
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            void Join(int a, int b)
            {
                a = Find(a); b = Find(b);
                if (a == b) return;
                Bounds both = extent[a];
                both.Encapsulate(extent[b]);
                if (Mathf.Max(both.size.x, both.size.z) > MaxSet) return;
                parent[a] = b;
                extent[b] = both;
            }
            for (int i = 0; i < loose.Count; i++)
            {
                Vector3 pi = Flat(original[loose[i]]);
                for (int j = i + 1; j < loose.Count; j++)
                    if (Vector3.Distance(pi, Flat(original[loose[j]])) <= Cluster) Join(i, j);
                for (int k = 0; k < groups.Count; k++)
                    if (groups[k].Any(l => Vector3.Distance(pi, Flat(original[l])) <= Cluster)) Join(i, loose.Count + k);
            }
            var clusters = new Dictionary<int, List<Transform>>();
            for (int i = 0; i < n; i++)
            {
                int root = Find(i);
                if (!clusters.TryGetValue(root, out List<Transform> list)) clusters[root] = list = new List<Transform>();
                if (i < loose.Count) list.Add(loose[i]); else list.AddRange(groups[i - loose.Count]);
            }

            // 3. Each cluster: the delta of its doorway, else of its middle.
            foreach (List<Transform> members in clusters.Values)
            {
                Vector3 delta = Delta(id, g, s, members, original, out string why);
                foreach (Transform m in members)
                {
                    m.position = original[m] + delta;
                    moved[m] = delta;
                }
                Bounds plan = new Bounds(Flat(original[members[0]]), Vector3.zero);
                foreach (Transform m in members) plan.Encapsulate(Flat(original[m]));
                if (Mathf.Max(plan.size.x, plan.size.z) > 4f)
                    Notes.Add($"{id}: {members.Count} things move as one over {plan.size.x:0.0} x {plan.size.z:0.0} m ({why}): {string.Join(", ", members.Take(6).Select(m => m.name))}");
            }

            // 4. Long boxes stretch with the room, areas grow with it.
            foreach (Transform t in made)
            {
                if (t == null) continue;
                Stretch(id, g, t, original);
                foreach (BoxCollider box in t.GetComponents<BoxCollider>())
                    if (box.isTrigger) Area(id, t, box, original);
            }
            foreach (Transform t in made)
            {
                foreach (ScriptedSequence seq in t.GetComponents<ScriptedSequence>())
                {
                    if (seq.steps == null) continue;
                    foreach (ScriptStep step in seq.steps)
                        if (step != null && step.point != Vector3.zero) step.point = Point(id, step.point);
                    EditorUtility.SetDirty(seq);
                }
                foreach (FireAlarm alarm in t.GetComponents<FireAlarm>())
                {
                    Bounds b = Corners(id, original[t], alarm.size);
                    alarm.transform.position = new Vector3(b.center.x, alarm.transform.position.y, b.center.z);
                    alarm.size = new Vector3(b.size.x, alarm.size.y, b.size.z);
                    EditorUtility.SetDirty(alarm);
                }
                foreach (PitReturn pit in t.GetComponents<PitReturn>())
                {
                    Bounds b = Corners(id, original[t], new Vector3(pit.size.x, 0f, pit.size.y));
                    pit.transform.position = new Vector3(b.center.x, pit.transform.position.y, b.center.z);
                    pit.size = new Vector2(b.size.x, b.size.z);
                    EditorUtility.SetDirty(pit);
                }
                foreach (CheckpointPoint point in t.GetComponents<CheckpointPoint>())
                {
                    Bounds b = Corners(id, original[t], point.size);
                    point.size = new Vector3(b.size.x, point.size.y, b.size.z);
                    EditorUtility.SetDirty(point);
                }
                foreach (UprightRestraint restraint in t.GetComponents<UprightRestraint>())
                {
                    Vector3 d = restraint.point != null && moved.TryGetValue(restraint.point, out Vector3 v) ? v : Point(id, restraint.cageFallen) - restraint.cageFallen;
                    restraint.cageFallen += d;
                    EditorUtility.SetDirty(restraint);
                }
            }
            foreach (KeyValuePair<Transform, Vector3> old in keepOld)
                if (old.Key != null) old.Key.position = old.Value;
            foreach (Transform t in made) if (t != null) EditorUtility.SetDirty(t);
        }

        private static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);

        private Vector3 Delta(string id, RoomSpec g, RoomSpec s, List<Transform> members, Dictionary<Transform, Vector3> original, out string why)
        {
            // At a doorway: the doorway's own move.
            int door = -1;
            float best = float.MaxValue;
            foreach (Transform m in members)
            {
                int d = DoorAt(g, original[m], out float dist);
                if (d >= 0 && dist < best) { best = dist; door = d; }
            }
            if (door >= 0)
            {
                why = "at the doorway to " + (string.IsNullOrEmpty(g.Doors[door].To) ? "the window" : g.Doors[door].To);
                return Mouth(s, s.Doors[door]) - Mouth(g, g.Doors[door]);
            }
            Vector3 c = Vector3.zero;
            foreach (Transform m in members) c += original[m];
            c /= members.Count;
            // The extent of the set (its renderers and colliders at their greybox place): a thing that reaches near a wall keeps
            // its edge's distance to that wall (a stall wall that stands from a wall stays against it, round 276 review).
            Bounds b = new Bounds(c, Vector3.zero);
            foreach (Transform m in members)
            {
                foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
                foreach (Collider k in m.GetComponentsInChildren<Collider>(true)) if (!k.isTrigger) b.Encapsulate(k.bounds);
            }
            if (Inside(g, c) && Mathf.Max(b.size.x, b.size.z) < 0.6f * Mathf.Min(g.Width, g.Depth) + 2f)
            {
                why = "the room's warp, by its edges";
                Vector3 centre = InRoom(g, c) - c;
                float keepX = Mathf.Min(WallKeep, g.Width / 3f), keepZ = Mathf.Min(WallKeep, g.Depth / 3f);
                float dx = b.min.x - g.X0 <= keepX ? s.X0 - g.X0 : g.X1 - b.max.x <= keepX ? s.X1 - g.X1 : centre.x;
                float dz = b.min.z - g.Z0 <= keepZ ? s.Z0 - g.Z0 : g.Z1 - b.max.z <= keepZ ? s.Z1 - g.Z1 : centre.z;
                if (b.min.x - g.X0 <= keepX && g.X1 - b.max.x <= keepX) dx = centre.x; // it spans the room: its middle
                if (b.min.z - g.Z0 <= keepZ && g.Z1 - b.max.z <= keepZ) dz = centre.z;
                return new Vector3(dx, 0f, dz);
            }
            if (!Inside(g, c))
            {
                // Outside the room: the doorway nearest to it carries it (the yard behind the W9 window), else the frame of the room it is in.
                RoomSpec other = layout.Rooms.FirstOrDefault(r => Inside(r, c, -0.001f));
                if (other == null && g.Doors.Count > 0)
                {
                    int near = 0;
                    for (int i = 1; i < g.Doors.Count; i++)
                        if (Vector3.Distance(Flat(Mouth(g, g.Doors[i])), Flat(c)) < Vector3.Distance(Flat(Mouth(g, g.Doors[near])), Flat(c))) near = i;
                    why = "outside, by the doorway to " + (string.IsNullOrEmpty(g.Doors[near].To) ? "the window" : g.Doors[near].To);
                    return Mouth(s, s.Doors[near]) - Mouth(g, g.Doors[near]);
                }
                why = "outside, in " + (other != null ? other.Id : "no room");
                return Point(id, c) - c;
            }
            why = "the room's warp";
            return InRoom(g, c) - c;
        }

        /// <summary>A box as long as Span of the room along an axis stretches with the room along it (a scaled primitive, no turn).</summary>
        private void Stretch(string id, RoomSpec g, Transform t, Dictionary<Transform, Vector3> original)
        {
            if (t.GetComponent<MeshFilter>() == null || t.GetComponent<GlorifiedBody.Destruction.Breakable>() != null) return;
            for (Transform p = t; p != null; p = p.parent) if (p.name.StartsWith("Sign_")) return; // a sign keeps its size
            if (Quaternion.Angle(t.rotation, Quaternion.identity) > 0.01f || t.parent == null) return;
            if ((t.parent.lossyScale - Vector3.one).sqrMagnitude > 1e-6f) return;
            Vector3 size = t.localScale, at = original[t];
            if (!Inside(g, at)) return;
            Vector3 pos = t.position, scale = size;
            bool changed = false;
            if (size.x >= Span * g.Width && size.x > size.z)
            {
                float a = Axis(at.x - size.x * 0.5f, g.X0, g.X1, stretched[id].X0, stretched[id].X1, layout.X), b = Axis(at.x + size.x * 0.5f, g.X0, g.X1, stretched[id].X0, stretched[id].X1, layout.X);
                pos.x = (a + b) * 0.5f; scale.x = b - a; changed = true;
            }
            if (size.z >= Span * g.Depth && size.z > size.x)
            {
                float a = Axis(at.z - size.z * 0.5f, g.Z0, g.Z1, stretched[id].Z0, stretched[id].Z1, layout.Z), b = Axis(at.z + size.z * 0.5f, g.Z0, g.Z1, stretched[id].Z0, stretched[id].Z1, layout.Z);
                pos.z = (a + b) * 0.5f; scale.z = b - a; changed = true;
            }
            if (!changed) return;
            Notes.Add($"{id}: {t.name} stretches {size.x:0.0} x {size.z:0.0} m to {scale.x:0.0} x {scale.z:0.0} m");
            t.position = pos;
            t.localScale = scale;
        }

        /// <summary>A trigger box grows with the room: its greybox corners to their stretched places.</summary>
        private void Area(string id, Transform t, BoxCollider box, Dictionary<Transform, Vector3> original)
        {
            if (Quaternion.Angle(t.rotation, Quaternion.identity) > 0.01f || (t.lossyScale - Vector3.one).sqrMagnitude > 1e-6f) return;
            Vector3 centre = original[t] + box.center;
            Bounds b = Corners(id, centre, box.size);
            t.position = b.center - box.center;
            box.size = new Vector3(b.size.x, box.size.y, b.size.z);
        }
    }
}
#endif
