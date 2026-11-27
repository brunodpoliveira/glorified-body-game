using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Destruction;
using GlorifiedBody.Spectacle;

namespace GlorifiedBody.Combat
{
    /// <summary>
    /// The fire of a laser stream (round 445, Bruno: "the laser will set things on fire, sharing the logic and radius of the
    /// warpsite shockwave"). The shockwave of mk_warspite reaches out to the sides of her line (WaveSides, T64): out to
    /// WaveSides.SideRadius on both sides of the line seen from above, from the floor to WaveSides.SideTop, full at the line and
    /// a third at the edge. The laser uses that place test and that fall-off: each tick, every thing in that zone of the beam
    /// takes heat (HeatPerSecond times the fall-off). At a heat of 1 a thing that burns catches fire (ThingFire): a breakable of
    /// wood or plastic, a prop (a crate, a box), a thing on a table (Greeble). A thing of metal, glass or plaster does not burn.
    /// The debris of a broken thing does not catch fire: a fire ends at the break, and each piece would take a light.
    /// Heat goes down again when the beam leaves (CoolPerSecond). The living are not in it (as the wave: the stream is for its
    /// target): the person the beam strikes burns by LaserStream. The radius is the wave's constant, so the two stay equal.
    /// Numbers PROPOSED.
    /// </summary>
    public static class LaserFire
    {
        public const float HeatPerSecond = 2f;   // at the line: fire after 0.5 s; at the edge (a third): after 1.5 s, PROPOSED
        public const float CoolPerSecond = 0.5f;
        public const int MaxFires = 24;          // fires of things at once (the GTX 1050), PROPOSED

        public static float Radius => WaveSides.SideRadius;
        public static float Top => WaveSides.SideTop;

        private sealed class Warm { public float heat; public float at; }
        private static readonly Dictionary<int, Warm> heat = new Dictionary<int, Warm>();

        /// <summary>Things that caught fire from a laser (the tests and the bots read it).</summary>
        public static int Ignited { get; private set; }
        /// <summary>The names of the last things that caught fire (the bot logs them).</summary>
        public static readonly List<string> IgnitedNames = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            heat.Clear();
            Ignited = 0;
            IgnitedNames.Clear();
        }

        /// <summary>The place test of the shockwave (WaveSides.Apply): true when the point is in the zone of the line.</summary>
        public static bool Place(Vector3 at, Vector3 from, Vector3 dir, float length, float floorY, out Vector3 aside)
        {
            Vector3 rel = Vector3.ProjectOnPlane(at - from, Vector3.up);
            float along = Vector3.Dot(rel, dir);
            aside = rel - dir * along;
            return along >= 0.2f && along <= length + 0.6f && aside.magnitude <= Radius && at.y >= floorY - 0.3f && at.y <= floorY + Top;
        }

        /// <summary>The fall-off of the shockwave: 1 at the line, a third at the edge.</summary>
        public static float Fall(Vector3 aside) => Mathf.Lerp(1f, 0.33f, Mathf.Clamp01(aside.magnitude / Radius));

        /// <summary>
        /// One tick of heat along the beam from "from" to "to" (dt seconds). Things under "except" take no heat (the shooter and
        /// his gun; her, for her own bent stream). Returns the things that caught fire in this tick.
        /// </summary>
        public static int Heat(Vector3 from, Vector3 to, float floorY, float dt, Transform except = null, Transform except2 = null)
        {
            Vector3 flat = Vector3.ProjectOnPlane(to - from, Vector3.up);
            float length = flat.magnitude;
            if (length < 0.3f || dt <= 0f) return 0;
            Vector3 dir = flat / length;
            int lit = 0;
            var seen = new HashSet<int>();

            bool Excluded(Transform t) => t == null || (except != null && t.IsChildOf(except)) || (except2 != null && t.IsChildOf(except2));

            // 1. The breakables (the imported props are breakables too, PropBreakables).
            foreach (Breakable b in new List<Breakable>(Breakable.All))
            {
                if (b == null || b.IsBroken || !b.isActiveAndEnabled || Excluded(b.transform)) continue;
                Vector3 closest = b.Bounds.ClosestPoint(ClosestOnLine(b.Bounds.center, from, to));
                if (!Place(closest, from, dir, length, floorY, out Vector3 aside)) continue;
                seen.Add(b.gameObject.GetInstanceID());
                if (!Burns(b.Material)) continue;
                if (Warmed(b.gameObject, Fall(aside) * HeatPerSecond * dt) && ThingFire.Start(b.gameObject, b.Bounds) != null) lit++;
            }

            // 2. The props: a crate, a box (a lock target that is a prop).
            Vector3 centre = from + dir * (length * 0.5f);
            centre.y = floorY + Top * 0.5f;
            var half = new Vector3(Radius, Top * 0.5f, length * 0.5f + 0.6f);
            foreach (Collider c in Physics.OverlapBox(centre, half, Quaternion.LookRotation(dir), ~LayerMask.GetMask("Player"), QueryTriggerInteraction.Ignore))
            {
                if (Excluded(c.transform)) continue;
                Health health = c.GetComponentInParent<Health>();
                if (health != null) continue; // the living and the dead: the stream burns its target only (LaserStream)
                GameObject thing = null;
                LockOnTargetable prop = c.GetComponentInParent<LockOnTargetable>();
                if (prop != null && prop.IsProp && c.GetComponentInParent<DebrisPiece>() == null) thing = prop.gameObject;
                if (thing == null || !seen.Add(thing.GetInstanceID())) continue;
                if (c.GetComponentInParent<Breakable>() is Breakable owner && !owner.IsBroken) continue; // done above
                if (!Place(c.bounds.center, from, dir, length, floorY, out Vector3 aside)) continue;
                if (Warmed(thing, Fall(aside) * HeatPerSecond * dt) && ThingFire.Start(thing, c.bounds) != null) lit++;
            }

            // 3. The things on the tables: they rest with no collider, so they are found by where they are.
            foreach (Greeble g in new List<Greeble>(Greeble.All))
            {
                if (g == null || Excluded(g.transform)) continue;
                if (!Place(g.transform.position, from, dir, length, floorY, out Vector3 aside)) continue;
                Renderer r = g.GetComponentInChildren<Renderer>();
                Bounds bounds = r != null ? r.bounds : new Bounds(g.transform.position, Vector3.one * 0.2f);
                if (Warmed(g.gameObject, Fall(aside) * HeatPerSecond * dt) && ThingFire.Start(g.gameObject, bounds) != null) lit++;
            }

            Cool();
            return lit;
        }

        /// <summary>
        /// Heat on the burnable things round a point (the spread of a fire in a paper room, ThingFire; round 483, DEMO_PLAN §3.5 rule 4:
        /// "Fire spreads in paper rooms (G8)"). The same three kinds of thing as the beam, the same heat and cool. "add" at the centre,
        /// a third at the edge. Returns the things that caught fire.
        /// </summary>
        public static int HeatAround(Vector3 at, float radius, float add, GameObject except = null)
        {
            if (add <= 0f || radius <= 0f) return 0;
            int lit = 0;
            var seen = new HashSet<int>();
            bool Out(Transform t) => t == null || (except != null && t.IsChildOf(except.transform));
            float Near(Vector3 p) => Mathf.Lerp(1f, 0.33f, Mathf.Clamp01(Vector3.Distance(p, at) / radius));

            foreach (Breakable b in new List<Breakable>(Breakable.All))
            {
                if (b == null || b.IsBroken || !b.isActiveAndEnabled || Out(b.transform)) continue;
                Vector3 closest = b.Bounds.ClosestPoint(at);
                if ((closest - at).sqrMagnitude > radius * radius) continue;
                seen.Add(b.gameObject.GetInstanceID());
                if (!Burns(b.Material)) continue;
                if (Warmed(b.gameObject, Near(closest) * add) && ThingFire.Start(b.gameObject, b.Bounds) != null) lit++;
            }
            foreach (Collider c in Physics.OverlapSphere(at, radius, ~LayerMask.GetMask("Player"), QueryTriggerInteraction.Ignore))
            {
                if (Out(c.transform) || c.GetComponentInParent<Health>() != null) continue;
                LockOnTargetable prop = c.GetComponentInParent<LockOnTargetable>();
                if (prop == null || !prop.IsProp || c.GetComponentInParent<DebrisPiece>() != null) continue;
                if (!seen.Add(prop.gameObject.GetInstanceID())) continue;
                if (c.GetComponentInParent<Breakable>() is Breakable owner && !owner.IsBroken) continue; // done above
                if (Warmed(prop.gameObject, Near(c.bounds.center) * add) && ThingFire.Start(prop.gameObject, c.bounds) != null) lit++;
            }
            foreach (Greeble g in new List<Greeble>(Greeble.All))
            {
                if (g == null || Out(g.transform) || (g.transform.position - at).sqrMagnitude > radius * radius) continue;
                Renderer r = g.GetComponentInChildren<Renderer>();
                Bounds bounds = r != null ? r.bounds : new Bounds(g.transform.position, Vector3.one * 0.2f);
                if (Warmed(g.gameObject, Near(g.transform.position) * add) && ThingFire.Start(g.gameObject, bounds) != null) lit++;
            }
            Cool();
            return lit;
        }

        /// <summary>
        /// True when her fire sets this thing alight (round 483): a breakable of wood or plastic, or a prop with no breakable (a crate, a
        /// box, the linen). Not the living, not metal, glass or plaster.
        /// </summary>
        public static bool Burnable(GameObject thing)
        {
            if (thing == null || thing.GetComponentInParent<Health>() != null) return false;
            Breakable b = thing.GetComponentInParent<Breakable>();
            if (b != null) return !b.IsBroken && Burns(b.Material);
            LockOnTargetable prop = thing.GetComponentInParent<LockOnTargetable>();
            return prop != null && prop.IsProp && thing.GetComponentInParent<DebrisPiece>() == null;
        }

        /// <summary>Wood and plastic burn. Metal, glass and plaster do not.</summary>
        public static bool Burns(Breakable.Kind kind) => kind == Breakable.Kind.Wood || kind == Breakable.Kind.Plastic;

        /// <summary>The heat of a thing now (0 to 1 and over), for the tests.</summary>
        public static float HeatOf(GameObject thing) => thing != null && heat.TryGetValue(thing.GetInstanceID(), out Warm w) ? w.heat : 0f;

        // Adds heat; true when the thing reaches 1 and is not on fire yet.
        private static bool Warmed(GameObject thing, float add)
        {
            int id = thing.GetInstanceID();
            if (!heat.TryGetValue(id, out Warm w)) heat[id] = w = new Warm();
            w.heat = Mathf.Max(0f, w.heat - Mathf.Max(0f, Time.time - w.at - 0.15f) * CoolPerSecond) + add;
            w.at = Time.time;
            if (w.heat < 1f || ThingFire.IsBurning(thing)) return false;
            return true;
        }

        private static float lastCool;

        private static void Cool()
        {
            if (Time.time - lastCool < 1f) return;
            lastCool = Time.time;
            var gone = new List<int>();
            foreach (KeyValuePair<int, Warm> kv in heat)
                if (Time.time - kv.Value.at > 4f) gone.Add(kv.Key);
            foreach (int id in gone) heat.Remove(id);
        }

        internal static void NoteIgnited(GameObject thing)
        {
            Ignited++;
            IgnitedNames.Add(thing.name);
            if (IgnitedNames.Count > 40) IgnitedNames.RemoveAt(0);
            RunTelemetry.Event("laser_fire", thing.name);
        }

        public static Vector3 ClosestOnLine(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return a + ab * t;
        }
    }
}
